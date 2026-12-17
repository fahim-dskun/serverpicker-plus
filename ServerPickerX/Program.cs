using Avalonia;
using Velopack;
using ServerPickerX.Services.Versions;
using ServerPickerX.Constants;
using ServerPickerX.Helpers;
using ServerPickerX.Settings;
using System;
using System.IO;
using System.Text.Json;

namespace ServerPickerX
{
    internal sealed class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            VelopackApp.Build().Run();
            AppLog.Sink = new Services.Loggers.FileLoggerService();
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception error) AppLog.Failure("Unhandled", error);
            };
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) => AppLog.Failure("Task", e.Exception);
            if (WindowsUpdater.Launch(ref args)) return;
            Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, e) => AppLog.Failure("UI", e.Exception);
#if DEBUG
            const string mode = "Dev";
#else
            string mode = WindowsUpdater.Installed ? "Velopack" : "Portable";
#endif
            AppLog.Info("Lifecycle", $"Starting {AppMetadata.ReleaseBrandLabel} on {Environment.OSVersion}, {mode}, elevated={Environment.IsPrivilegedProcess}");
            if (args.Length > 0 && Services.Party.PartyProtocol.Normalize(args[0]) != null) AppLog.Info("Invite", "Launch with invite.");
            try { Environment.ExitCode = BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
            finally { AppLog.Info("Lifecycle", $"Shutdown, code {Environment.ExitCode}."); }
        }

        public static AppBuilder BuildAvaloniaApp()
        {
            object platformOptions = OperatingSystem.IsWindows()
                ? new Win32PlatformOptions
                {
                    RenderingMode = ResolveWindowsRenderMode()
                }
                : new X11PlatformOptions
                {
                    RenderingMode = ResolveLinuxRenderMode()
                };

            return AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .With(platformOptions)
#if DEBUG
                .WithDeveloperTools()
#endif
                .WithInterFont()
                .LogToTrace();
        }

        private static string? ResolveRenderModeFromSettings()
        {
            try
            {
                string primaryPath = AppPaths.GetSettingsFilePath();
                string legacyPath = AppPaths.GetLegacySettingsFilePath();
                string? targetPath = File.Exists(primaryPath)
                    ? primaryPath
                    : (File.Exists(legacyPath) ? legacyPath : null);

                if (targetPath == null)
                {
                    return null;
                }

                using FileStream settingsFile = File.OpenRead(targetPath);
                JsonSetting? localSettings = JsonSerializer.Deserialize(
                    settingsFile,
                    SourceGenerationContext.Default.JsonSetting);

                return localSettings?.render_mode;
            }
            catch
            {
                return null;
            }
        }

        private static Win32RenderingMode[] ResolveWindowsRenderMode()
        {
            string? renderMode = ResolveRenderModeFromSettings();
            if (string.IsNullOrWhiteSpace(renderMode))
            {
                return [Win32RenderingMode.Software];
            }

            return [RenderModes.ResolveWindowsRenderMode(renderMode)];
        }

        private static X11RenderingMode[] ResolveLinuxRenderMode()
        {
            string? renderMode = ResolveRenderModeFromSettings();
            if (string.IsNullOrWhiteSpace(renderMode))
            {
                return [X11RenderingMode.Software];
            }

            return [RenderModes.ResolveLinuxRenderMode(renderMode)];
        }
    }
}
