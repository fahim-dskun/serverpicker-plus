using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ServerPickerX.Constants;
using ServerPickerX.Models;
using ServerPickerX.Services.Audio;
using ServerPickerX.Services.Versions;

namespace ServerPickerX.ViewModels;

public partial class MainShellViewModel
{
    private bool _canInstall;
    private int _checkGeneration;
    [ObservableProperty] private bool includeBetaUpdates;

    partial void OnIncludeBetaUpdatesChanged(bool value)
    {
        PersistToggleSetting(settings => settings.IncludeBetaUpdates = value);
        ++_checkGeneration;
        UpdateAvailable = _canInstall = false;
        VersionCheckStatusMessage = "";
    }
    private string _releaseUrl = AppMetadata.ReleasesUrl;

    [ObservableProperty] private bool updateAvailable;
    [ObservableProperty] private string updateBanner = "";
    [ObservableProperty] private string updateAction = "";

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task CheckUpdatesNowAsync() => CheckUpdatesAsync(true);

    private async Task CheckUpdatesAsync(bool manual)
    {
        if (!manual && !VersionCheckOnStartup) return;
        var generation = ++_checkGeneration;
        VersionCheckStatusMessage = "Checking GitHub releases…";
        try
        {
            AppLog.Info("Updates", $"Checking GitHub, beta={IncludeBetaUpdates}, manual={manual}");
            var result = await _versionService.CheckForUpdatesAsync(isManual: manual);
            AppLog.Info("Updates", $"Result {result.Status}, current={result.CurrentVersion}, latest={result.LatestVersion}");
            if (generation != _checkGeneration) return;
            VersionCheckStatusMessage = result.Message;
            if (manual)
                _audioService.Play(result.Status == VersionCheckStatus.NetworkError ? TactileSoundKind.Error : TactileSoundKind.Confirm);
            UpdateAvailable = false;
            if (result.Status != VersionCheckStatus.UpdateAvailable) return;

            string? package = null;
            try { package = await WindowsUpdater.AvailableAsync(IncludeBetaUpdates); }
            catch (Exception ex) { await _logger.LogWarningAsync($"Could not read the Windows update feed: {ex.Message}"); }
            if (generation != _checkGeneration) return;
            AppLog.Info("Updates", $"Velopack target {package ?? "unavailable"}.");
            _canInstall = package == result.LatestVersion;
            _releaseUrl = result.ReleaseUrl.StartsWith(AppMetadata.ReleasesUrl + "/tag/", StringComparison.Ordinal)
                ? result.ReleaseUrl : AppMetadata.ReleasesUrl;
            UpdateBanner = $"Update v{result.LatestVersion} available";
            UpdateAction = _canInstall ? "Download & Restart" : "Open Releases";
            UpdateAvailable = true;
        }
        catch (Exception ex)
        {
            if (generation != _checkGeneration) return;
            VersionCheckStatusMessage = "Couldn't check for updates. Try again later.";
            await _logger.LogWarningAsync($"Update check failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task AcceptUpdateAsync()
    {
        if (!_canInstall)
        {
            await _processService.OpenUrl(_releaseUrl);
            return;
        }
        if (IsBusyOperation || IsResettingApp) return;
        if (!await HandleCloseRequestAsync(forceExit: true)) return;
        WindowsUpdater.RequestInstall(IncludeBetaUpdates);
        RequestForceApplicationExit?.Invoke();
    }
}
