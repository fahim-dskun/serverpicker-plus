using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using ServerPickerX.Constants;
using ServerPickerX.Services.Party;
using Velopack;
using Velopack.Sources;

namespace ServerPickerX.Services.Versions;

internal static class WindowsUpdater
{
    private const int InstallStable = 41, InstallBeta = 42;
    private const string ChildFlag = "--firewall-ui";
    internal static bool HasLauncher { get; private set; }
    internal static bool Failed { get; private set; }
    internal static int ExitCode { get; private set; }

    internal static GithubSource Source(bool beta, IFileDownloader? downloader = null) =>
        new GithubSource(AppMetadata.RepositoryUrl, null, prerelease: beta, downloader);

    private static UpdateManager? Manager(bool beta)
    {
        if (!OperatingSystem.IsWindows()) return null;
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppMetadata.ExecutableName, "current");
        if (!Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory).Equals(root, StringComparison.OrdinalIgnoreCase))
            return null;
        var manager = new UpdateManager(Source(beta));
        return manager.IsInstalled && !manager.IsPortable ? manager : null;
    }

    internal static bool Installed
    {
        get
        {
            try { return Manager(false) != null; }
            catch (Exception ex) { AppLog.Failure("Updates", ex); return false; }
        }
    }

    public static async Task<string?> AvailableAsync(bool beta)
    {
        if (!HasLauncher) return null;
        var manager = Manager(beta);
        if (manager?.IsInstalled != true) return null;
        var update = await manager.CheckForUpdatesAsync();
        return update?.TargetFullRelease.Version.ToString();
    }

    public static void RequestInstall(bool beta) => ExitCode = beta ? InstallBeta : InstallStable;

    // The original desktop process owns installation. Only the firewall UI needs UAC.
    public static bool Launch(ref string[] args)
    {
        if (OperatingSystem.IsWindows() && Environment.IsPrivilegedProcess && args is [ChildFlag, ..])
        {
            Failed = args is [ChildFlag, "--update-failed"];
            HasLauncher = !Failed;
            args = args[1..];
            return false;
        }

        InviteRegistration.Register();
        if (!OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess || Environment.ProcessPath == null)
            return false;

        var start = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = true, Verb = "runas" };
        start.ArgumentList.Add(ChildFlag);
        if (args is [string input] && PartyProtocol.Normalize(input) is { } code)
            start.ArgumentList.Add(PartyProtocol.LinkPrefix + code);
        try
        {
            using var child = Process.Start(start);
            if (child == null) return true;
            child.WaitForExit();
            if (child.ExitCode is InstallStable or InstallBeta)
            {
                try
                {
                    InstallAsync(child.ExitCode == InstallBeta).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    AppLog.Failure("Updates", ex);
                    start.ArgumentList.Clear();
                    start.ArgumentList.Add(ChildFlag);
                    start.ArgumentList.Add("--update-failed");
                    using var retry = Process.Start(start);
                    retry?.WaitForExit();
                }
            }
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { } // UAC cancelled
        return true;
    }

    private static async Task InstallAsync(bool beta)
    {
        var manager = Manager(beta);
        if (Environment.IsPrivilegedProcess || manager?.IsInstalled != true)
            throw new InvalidOperationException("Start ServerPicker+ from the installed shortcut.");
        var update = await manager.CheckForUpdatesAsync() ?? throw new IOException("No update available.");
        AppLog.Info("Updates", $"Downloading {update.TargetFullRelease.Version}, beta={beta}");
        await manager.DownloadUpdatesAsync(update);
        AppLog.Info("Updates", "Applying downloaded package and restarting.");
        if (manager.IsInstalled) manager.ApplyUpdatesAndRestart(update.TargetFullRelease);
    }
}
