using Avalonia;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using Optris.Icons.Avalonia.MaterialDesign;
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
        public static void Main(string[] args) => BuildAvaloniaApp()
            .StartWithClassicDesktopLifetime(args);

        public static AppBuilder BuildAvaloniaApp()
        {
            IconProvider.Current
                .Register<FontAwesomeIconProvider>()
                .Register<MaterialDesignIconProvider>();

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
