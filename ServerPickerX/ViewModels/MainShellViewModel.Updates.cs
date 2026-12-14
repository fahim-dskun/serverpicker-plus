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
    private bool _checkingUpdates;
    private string _releaseUrl = AppMetadata.ReleasesUrl;

    [ObservableProperty] private bool includeBetaUpdates;
    [ObservableProperty] private bool updateAvailable;
    [ObservableProperty] private string updateBanner = "";
    [ObservableProperty] private string updateAction = "";

    partial void OnIncludeBetaUpdatesChanged(bool value)
    {
        PersistToggleSetting(s => s.include_beta_updates = value);
        UpdateAvailable = false;
        VersionCheckStatusMessage = "";
    }

    [RelayCommand]
    private Task CheckUpdatesNowAsync() => CheckUpdatesAsync(true);

    private async Task CheckUpdatesAsync(bool manual)
    {
        if (_checkingUpdates || (!manual && !VersionCheckOnStartup)) return;
        _checkingUpdates = true;
        bool beta = IncludeBetaUpdates;
        VersionCheckStatusMessage = "Checking GitHub releases…";
        try
        {
            var result = await _versionService.CheckForUpdatesAsync(isManual: manual);
            if (beta != IncludeBetaUpdates) return;
            VersionCheckStatusMessage = result.Message;
            if (manual)
                _audioService.Play(result.Status == VersionCheckStatus.NetworkError ? TactileSoundKind.Error : TactileSoundKind.Confirm);
            UpdateAvailable = false;
            if (result.Status != VersionCheckStatus.UpdateAvailable) return;

            string? package = null;
            try { package = await WindowsUpdater.AvailableAsync(beta); }
            catch (Exception ex) { await _logger.LogWarningAsync($"Could not read the Windows update feed: {ex.Message}"); }
            if (beta != IncludeBetaUpdates) return;
            _canInstall = package == result.LatestVersion;
            _releaseUrl = result.ReleaseUrl.StartsWith(AppMetadata.ReleasesUrl + "/tag/", StringComparison.Ordinal)
                ? result.ReleaseUrl : AppMetadata.ReleasesUrl;
            UpdateBanner = $"Update v{result.LatestVersion} available";
            UpdateAction = _canInstall ? "Download & Restart" : "Open Releases";
            UpdateAvailable = true;
        }
        catch (Exception ex)
        {
            VersionCheckStatusMessage = "Couldn't check for updates. Try again later.";
            await _logger.LogWarningAsync($"Update check failed: {ex.Message}");
        }
        finally { _checkingUpdates = false; }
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
