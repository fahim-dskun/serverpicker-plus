global using AppLog = ServerPickerX.Services.Loggers.AppLog;
using ServerPickerX.Helpers;
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ServerPickerX.Services.Loggers;

internal static class AppLog
{
    internal static FileLoggerService? Sink { get; set; }
    internal static void Info(string area, string message) => Sink?.Write("INFO", area, message);
    internal static void Warn(string area, string message) => Sink?.Write("WARN", area, message);
    internal static void Error(string area, string message) => Sink?.Write("ERROR", area, message);
    internal static void Failure(string area, Exception e) => Error(area, $"{e.GetType().Name} (0x{e.HResult:X8})");
}

public sealed class FileLoggerService : ILoggerService
{
    private static readonly object Gate = new();
    private readonly string? _path;
    private readonly long _limit = 5 * 1024 * 1024;
    public FileLoggerService() { }
    internal FileLoggerService(string path, long limit) { _path = path; _limit = limit; }
    public string LogFilePath => _path ?? AppPaths.GetLogFilePath();

    // Drop the entire record if it contains a credential field. Never serialize request objects.
    private static readonly Regex Secrets = new(
        @"private[\s_-]*key|pre[\s_-]*shared[\s_-]*key|bearer|authorization|token|secret|password|api[\s_-]*key|serverpickerplus://|[a-z0-9+/_=-]{40,}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal static string Clean(string message)
    {
        if (message.Length > 8192 || Secrets.IsMatch(message)) return "[redacted]";
        return Regex.Replace(message, @"[\p{Cc}\p{Zl}\p{Zp}]+", " ").Trim();
    }

    internal void Write(string level, string component, string message)
    {
        try
        {
            var line = Encoding.UTF8.GetBytes($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] [{Clean(component)}] {Clean(message)}{Environment.NewLine}");
            lock (Gate)
            {
                var path = LogFilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var mutex = new Mutex(false, "ServerPickerPlus.Log." +
                    Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..24]);
                try { if (!mutex.WaitOne(1500)) return; }
                catch (AbandonedMutexException) { }
                try
                {
                    if (File.Exists(path) && new FileInfo(path).Length + line.Length > _limit)
                    {
                        for (int i = 4; i >= 1; --i)
                        {
                            var from = i == 1 ? path : path + "." + (i - 1);
                            if (File.Exists(from)) File.Move(from, path + "." + i, true);
                        }
                    }
                    using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                    stream.Write(line);
                    stream.Flush(true);
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine($"Log write failed ({e.GetType().Name})"); }
    }

    public Task LogErrorAsync(string message, string? details = null)
        => Emit("ERROR", message + (string.IsNullOrEmpty(details) ? "" : " | " + details));
    public Task LogInfoAsync(string message) => Emit("INFO", message);
    public Task LogWarningAsync(string message) => Emit("WARN", message);
    private Task Emit(string level, string message)
    {
        var match = Regex.Match(message, @"^\[([A-Za-z]+)\] ");
        Write(level, match.Success ? match.Groups[1].Value : "App", message[match.Length..]);
        return Task.CompletedTask;
    }
}
