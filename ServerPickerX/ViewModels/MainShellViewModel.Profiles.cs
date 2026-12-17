using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ServerPickerX.Models;
using ServerPickerX.Services.Routing;
using ServerPickerX.Services.SystemFirewalls;

namespace ServerPickerX.ViewModels;

public sealed record ProfileRow(string Label, string Status, bool Connected);

public partial class MainShellViewModel
{
    [ObservableProperty] private IReadOnlyList<ProfileRow> routeProfiles = [];
    [ObservableProperty] private bool tunnelAvailable;
    [ObservableProperty] private bool offerWireGuard;
    [ObservableProperty] private bool showWarpConsent;
    [ObservableProperty] private bool addingWarp;
    [ObservableProperty] private bool canForgetWarp;
    [ObservableProperty] private bool hasRouteProfiles;
    [ObservableProperty] private string providerStatus = "Checking WireGuard…";
    [ObservableProperty] private string recoveryHint = "Remove ServerPicker+ tunnels and temporary relay blocks. Other WireGuard profiles stay in place.";
    public string ProfileHint => OperatingSystem.IsWindows()
        ? "WARP keys are protected by Windows. Imported profiles stay in memory until you close the app."
        : "Profiles stay in memory for this session. Install wireguard-tools and iproute2 to compare paths.";

    private async Task InitializeRoutingAsync()
    {
        if (IsPreviewMode || _firewallService is MockFirewallService)
        {
            ProviderStatus = "WireGuard · Preview";
            TunnelAvailable = true;
            return;
        }
        await CheckWireGuardAsync();
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            if (_routes.Leftovers())
            {
                RecoveryHint = "A previous split route needs cleanup. Reset it before comparing paths.";
                AddToast("Previous tunnel detected", "Open Settings → Recovery → Reset Split-Route Tunnel.", ToastSeverity.Warning);
                RouteStatus = RecoveryHint;
            }
            if (WindowsSecurity.Load() is { } saved)
            {
                _profiles.Add(saved);
                UpdateProfiles();
            }
        }
        catch (Exception)
        {
            RouteStatus = "Couldn't verify the saved profile or service. Check Settings → Recovery.";
            CanForgetWarp = File.Exists(WindowsSecurity.Saved);
        }
    }

    [RelayCommand]
    private async Task CheckWireGuardAsync()
    {
        bool windows = OperatingSystem.IsWindows();
        TunnelAvailable = windows ? await Task.Run(WindowsWireGuardTunnelService.IsAvailable) :
            OperatingSystem.IsLinux() && File.Exists("/usr/bin/wg") && File.Exists("/usr/sbin/ip");
        OfferWireGuard = windows && !TunnelAvailable;
        ProviderStatus = TunnelAvailable ? "WireGuard ready" : windows ?
            "Install the official WireGuard for Windows app, then choose Re-check." : "WireGuard tools missing";
    }

    [RelayCommand]
    private async Task InstallWireGuardAsync()
    {
        if (!OperatingSystem.IsWindows() || !OfferWireGuard || IsPreviewMode) return;
        ProviderStatus = "Waiting for WireGuard installation…";
        try
        {
            var alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft", "WindowsApps", "winget.exe");
            if (WindowsSecurity.SignedBy(alias, "Microsoft Corporation"))
            {
                using var process = Process.Start(new ProcessStartInfo(alias)
                {
                    UseShellExecute = false,
                    ArgumentList = { "install", "--id", "WireGuard.WireGuard", "-e", "--source", "winget" }
                });
                if (process != null) await process.WaitForExitAsync();
            }
        }
        catch (Exception) { /* The official download page also works without App Installer. */ }
        await CheckWireGuardAsync();
        if (!TunnelAvailable) await _processService.OpenUrl("https://www.wireguard.com/install/");
    }

    private void UpdateProfiles()
    {
        HasRouteProfiles = _profiles.Count > 0;
        CanForgetWarp = _profiles.Any(p => p.Name == WarpProfileGenerator.Name);
        RouteProfiles = _profiles.Select(p =>
        {
            int count = _routes.Active.Values.Count(v => v == p);
            return new ProfileRow(p.Name, count > 0 ? $"Connected · {count} POPs" : "Ready", count > 0);
        }).ToArray();
    }

    [RelayCommand]
    private void ShowWarp()
    {
        if (CanForgetWarp) { RouteStatus = "WARP is already in your profiles."; return; }
        ShowWarpConsent = true;
    }

    [RelayCommand] private void CancelWarp() => ShowWarpConsent = false;
    [RelayCommand] private async Task WarpTermsAsync() => await _processService.OpenUrl("https://www.cloudflare.com/application/terms/");

    [RelayCommand]
    private async Task RegisterWarpAsync()
    {
        if (!ShowWarpConsent || IsPreviewMode || CanForgetWarp || Benchmarking || _profiles.Count >= 6) return;
        ShowWarpConsent = false;
        AddingWarp = true;
        RouteStatus = "Registering a public key with Cloudflare…";
        try
        {
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            {
                Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 65536
            };
            var profile = await new WarpProfileGenerator(http).RegisterAsync(true);
            if (OperatingSystem.IsWindows())
                WindowsSecurity.Write(WindowsSecurity.Saved, WindowsSecurity.Protect(profile));
            _profiles.Add(profile);
            UpdateProfiles();
            RouteStatus = "WARP added. Compare paths between matches.";
        }
        catch (RouteError ex) { RouteStatus = ex.Message; }
        catch (Exception) { RouteStatus = "Couldn't protect the profile. Check permissions or import a WireGuard .conf."; }
        finally { AddingWarp = false; }
    }

    [RelayCommand]
    private async Task ForgetWarpAsync()
    {
        if (Benchmarking || AddingWarp || IsPreviewMode) return;
        await DisconnectRoutes(false);
        try
        {
            if (OperatingSystem.IsWindows()) WindowsSecurity.Delete(WindowsSecurity.Saved);
            _profiles.RemoveAll(p => p.Name == WarpProfileGenerator.Name);
            UpdateProfiles();
            RouteStatus = "Removed the local WARP profile.";
        }
        catch (Exception) { RouteStatus = "Couldn't remove the saved WARP profile. Check administrator access."; }
    }
}
