using ServerPickerX.Services.Loggers;
using ServerPickerX.Settings;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;

namespace ServerPickerX.Services.Audio
{
    public enum TactileSoundKind
    {
        ButtonClick,
        SelectionTick,
        Confirm,
        Error
    }

    public interface IAudioFeedbackService
    {
        void Play(TactileSoundKind sound);
        Task PlayPreviewAsync();
    }

    public sealed class AudioFeedbackService : IAudioFeedbackService
    {
        private readonly JsonSetting _jsonSetting;
        private readonly ILoggerService _logger;
        private readonly ConcurrentDictionary<TactileSoundKind, long> _lastPlayedTicks = new();
        private readonly SemaphoreSlim _playLock = new(1, 1);

        private const long MinIntervalMs = 55;

        public AudioFeedbackService(JsonSetting jsonSetting, ILoggerService logger)
        {
            _jsonSetting = jsonSetting;
            _logger = logger;
        }

        public void Play(TactileSoundKind sound)
        {
            if (!_jsonSetting.audio_feedback_enabled || _jsonSetting.audio_volume <= 0.005)
            {
                return;
            }

            long now = Environment.TickCount64;
            long last = _lastPlayedTicks.GetOrAdd(sound, 0);
            if (now - last < MinIntervalMs)
            {
                return;
            }

            _lastPlayedTicks[sound] = now;
            double volume = Math.Clamp(_jsonSetting.audio_volume, 0.0, 1.0);

            _ = Task.Run(() => PlayInternalAsync(sound, volume));
        }

        public Task PlayPreviewAsync()
        {
            double volume = Math.Clamp(_jsonSetting.audio_volume <= 0 ? 0.18 : _jsonSetting.audio_volume, 0.0, 1.0);
            return PlayInternalAsync(TactileSoundKind.Confirm, volume);
        }

        private async Task PlayInternalAsync(TactileSoundKind sound, double volume)
        {
            if (!await _playLock.WaitAsync(0))
            {
                return; // Prevent overlapping playback during rapid bulk actions
            }

            try
            {
                byte[] wavBytes = SynthesizeWav(sound, volume);
                if (OperatingSystem.IsWindows())
                {
                    PlayWindowsMemoryWav(wavBytes);
                }
                else if (OperatingSystem.IsLinux())
                {
                    await PlayLinuxWavAsync(wavBytes);
                }
            }
            catch (Exception ex)
            {
                await _logger.LogWarningAsync($"Interface audio skipped: {ex.Message}");
            }
            finally
            {
                _playLock.Release();
            }
        }

        public static byte[] SynthesizeWav(TactileSoundKind sound, double volume)
        {
            const int sampleRate = 44100;
            double clampedVol = Math.Clamp(volume, 0.0, 1.0) * 0.45; // Keep tactile UI audio naturally restrained

            int durationMs = sound switch
            {
                TactileSoundKind.SelectionTick => 16,
                TactileSoundKind.ButtonClick => 24,
                TactileSoundKind.Confirm => 85,
                TactileSoundKind.Error => 95,
                _ => 24
            };

            int sampleCount = (sampleRate * durationMs) / 1000;
            short[] samples = new short[sampleCount];

            for (int i = 0; i < sampleCount; i++)
            {
                double t = (double)i / sampleRate;
                double progress = (double)i / sampleCount;

                // Smooth attack + exponential decay envelope (no harsh clicks)
                double attack = Math.Min(1.0, progress / 0.08);
                double decay = Math.Exp(-progress * 5.2);
                double env = attack * decay;

                double wave = sound switch
                {
                    TactileSoundKind.SelectionTick =>
                        Math.Sin(2 * Math.PI * 980 * t) * 0.7 +
                        Math.Sin(2 * Math.PI * 1460 * t) * 0.3,
                    TactileSoundKind.ButtonClick =>
                        Math.Sin(2 * Math.PI * 620 * t) * 0.75 +
                        Math.Sin(2 * Math.PI * 310 * t) * 0.25,
                    TactileSoundKind.Confirm =>
                        progress < 0.48
                            ? Math.Sin(2 * Math.PI * 587.33 * t)
                            : Math.Sin(2 * Math.PI * 880.0 * t),
                    TactileSoundKind.Error =>
                        Math.Sin(2 * Math.PI * 240 * t) * 0.65 +
                        Math.Sin(2 * Math.PI * 180 * t) * 0.35,
                    _ => Math.Sin(2 * Math.PI * 620 * t)
                };

                double scaled = wave * env * clampedVol * short.MaxValue;
                samples[i] = (short)Math.Clamp(scaled, short.MinValue, short.MaxValue);
            }

            return EncodePcm16MonoWav(samples, sampleRate);
        }

        private static byte[] EncodePcm16MonoWav(short[] samples, int sampleRate)
        {
            int dataBytes = samples.Length * 2;
            using var ms = new MemoryStream(44 + dataBytes);
            using var writer = new BinaryWriter(ms);

            writer.Write("RIFF"u8);
            writer.Write(36 + dataBytes);
            writer.Write("WAVE"u8);
            writer.Write("fmt "u8);
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // Mono
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(dataBytes);

            foreach (short s in samples)
            {
                writer.Write(s);
            }

            return ms.ToArray();
        }

        [SupportedOSPlatform("windows")]
        private static void PlayWindowsMemoryWav(byte[] wavBytes)
        {
            const uint SND_ASYNC = 0x0001;
            const uint SND_NODEFAULT = 0x0002;
            const uint SND_MEMORY = 0x0004;

            GCHandle handle = GCHandle.Alloc(wavBytes, GCHandleType.Pinned);
            try
            {
                PlaySound(handle.AddrOfPinnedObject(), IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
            }
            finally
            {
                // Keep pinned briefly for async playback copy on WinMM, or call synchronously on tiny buffer
                Thread.Sleep(5);
                handle.Free();
            }
        }

        [DllImport("winmm.dll", SetLastError = false)]
        [SupportedOSPlatform("windows")]
        private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

        private static async Task PlayLinuxWavAsync(byte[] wavBytes)
        {
            string tempWav = Path.Combine(Path.GetTempPath(), $"spplus_ui_{Guid.NewGuid():N}.wav");
            try
            {
                await File.WriteAllBytesAsync(tempWav, wavBytes);

                using var proc = new Process();
                proc.StartInfo.FileName = "aplay";
                proc.StartInfo.ArgumentList.Add("-q");
                proc.StartInfo.ArgumentList.Add(tempWav);
                proc.StartInfo.UseShellExecute = false;
                proc.StartInfo.CreateNoWindow = true;
                proc.Start();
                await proc.WaitForExitAsync();
            }
            catch
            {
                // Audio players (aplay) may not be present in minimal Linux environments
            }
            finally
            {
                try
                {
                    if (File.Exists(tempWav))
                    {
                        File.Delete(tempWav);
                    }
                }
                catch
                {
                }
            }
        }
    }

    public sealed class NoOpAudioFeedbackService : IAudioFeedbackService
    {
        public void Play(TactileSoundKind sound) { }
        public Task PlayPreviewAsync() => Task.CompletedTask;
    }
}
