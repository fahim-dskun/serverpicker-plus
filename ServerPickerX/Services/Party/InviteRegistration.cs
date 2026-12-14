using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace ServerPickerX.Services.Party;

internal static class InviteRegistration
{
    public static void Register()
    {
        string? exe = Environment.ProcessPath;
        if (exe == null || Path.GetFileNameWithoutExtension(exe) != "ServerPickerPlus") return;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // Velopack keeps the executable under the same current directory across upgrades.
                using var scheme = Registry.CurrentUser.CreateSubKey(@"Software\Classes\serverpickerplus");
                scheme.SetValue("", "URL:ServerPicker+ Party");
                scheme.SetValue("URL Protocol", "");
                using var command = scheme.CreateSubKey(@"shell\open\command");
                command.SetValue("", $"\"{exe}\" \"%1\"");
            }
            else if (OperatingSystem.IsLinux() && !Environment.IsPrivilegedProcess &&
                     (Environment.GetEnvironmentVariable("DISPLAY") != null ||
                      Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") != null))
            {
                string launcher = Path.Combine(AppContext.BaseDirectory, "RunServerPickerPlus.sh");
                if (!File.Exists(launcher)) launcher = exe;
                if (launcher.IndexOfAny(['\r', '\n', '"', '\\', '$', '\x60', '%']) >= 0) return;
                string applications = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "applications");
                Directory.CreateDirectory(applications);
                const string file = "serverpickerplus.desktop";
                string path = Path.Combine(applications, file);
                string entry = $"[Desktop Entry]\nName=ServerPicker+\nType=Application\nNoDisplay=true\n" +
                    $"Exec=\"{launcher}\" %u\nTerminal=true\nMimeType=x-scheme-handler/serverpickerplus;\n";
                if (File.Exists(path) && File.ReadAllText(path) == entry) return;
                File.WriteAllText(path, entry);
                using var process = Process.Start(new ProcessStartInfo("xdg-mime")
                {
                    UseShellExecute = false,
                    ArgumentList = { "default", file, "x-scheme-handler/serverpickerplus" }
                });
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or System.ComponentModel.Win32Exception)
        {
            Trace.TraceWarning($"Could not register party links: {ex.Message}");
        }
    }
}
