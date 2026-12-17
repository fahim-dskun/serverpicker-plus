using Microsoft.Win32;
using NetFwTypeLib;
using ServerPickerX.Services.Routing;
using ServerPickerX.Services.SystemFirewalls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Diagnostics;
using System.ServiceProcess;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;

namespace ServerPickerX.Services.Network;

internal static class NetworkPolicyProbe
{
    // Route lookups do not send packets. Sample both halves of a split default route.
    private static readonly string[] Internet = ["1.1.1.1", "9.9.9.9", "208.67.222.222", "149.112.112.112"];
    internal static async Task<ConflictScan> Scan(string[] relays, CancellationToken token)
    {
        ConflictScan scan = new();
        HashSet<int> internet = [], game = [], hardware = [];
        if (relays.Length == 0) scan.Unavailable("Steam relay routes");
        if (OperatingSystem.IsWindows())
        {
            Windows(scan, hardware);
            foreach (var ip in Internet.Concat(relays))
            {
                token.ThrowIfCancellationRequested();
                if (GetBestInterface(BitConverter.ToUInt32(IPAddress.Parse(ip).GetAddressBytes()), out int index) == 0)
                    (Internet.Contains(ip) ? internet : game).Add(index);
                else scan.Unavailable("IPv4 routes");
            }
        }
        HashSet<string> linuxWireGuard = [];
        var adapters = NetworkInterface.GetAllNetworkInterfaces();
        if (OperatingSystem.IsLinux())
            await Linux(scan, relays, adapters, internet, game, linuxWireGuard, token);
        foreach (var nic in adapters.Where(n => n.OperationalStatus == OperationalStatus.Up &&
            n.NetworkInterfaceType != NetworkInterfaceType.Loopback))
        {
            try
            {
                var props = nic.GetIPProperties();
                int index = nic.Supports(NetworkInterfaceComponent.IPv4) ? props.GetIPv4Properties().Index : -1;
                bool addressed = props.UnicastAddresses.Any(a => !a.Address.IsIPv6LinkLocal && !IPAddress.IsLoopback(a.Address));
                bool tunnel = nic.NetworkInterfaceType is NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp;
                string description = nic.Description;
                if (OperatingSystem.IsLinux() && linuxWireGuard.Contains(nic.Name)) description = "WireGuard";
                if (OperatingSystem.IsLinux() && File.Exists("/sys/class/net/" + nic.Name + "/tun_flags")) tunnel = true;
                scan.Adapter(nic.Name, description, true, addressed, internet.Contains(index), game.Contains(index),
                    tunnel, hardware.Contains(index) || nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
            }
            catch (Exception e) { scan.Unavailable("Adapter details", e); }
        }
        return scan;
    }

    [DllImport("iphlpapi.dll")] private static extern uint GetBestInterface(uint address, out int index);
    [StructLayout(LayoutKind.Sequential)]
    private struct ProxyInfo { public uint Access; public IntPtr Server, Bypass; }
    [DllImport("winhttp.dll")] private static extern bool WinHttpGetDefaultProxyConfiguration(out ProxyInfo info);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr pointer);

    [SupportedOSPlatform("windows")]
    private static void Windows(ConflictScan scan, HashSet<int> hardware)
    {
        void Query(string label, string query, Action<ManagementBaseObject> visit, string scope = @"root\CIMV2")
        {
            try
            {
                using var search = new ManagementObjectSearcher(scope, query);
                search.Options.Timeout = TimeSpan.FromSeconds(4);
                using var rows = search.Get();
                foreach (ManagementBaseObject row in rows)
                    using (row) visit(row);
            }
            catch (Exception e) { scan.Unavailable(label, e); }
        }
        // Process names come from the system snapshot. Don't open modules, command lines or game memory.
        try
        {
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try { scan.Running(process.ProcessName); }
                    catch (InvalidOperationException) { } // Process exited.
                }
            }
        }
        catch (Exception e) { scan.Unavailable("Running apps", e); }

        void RunningServices(bool drivers)
        {
            try
            {
                foreach (var service in drivers ? ServiceController.GetDevices() : ServiceController.GetServices())
                {
                    using (service)
                    {
                        if (service.Status != ServiceControllerStatus.Running) continue;
                        if (!drivers || service.ServiceName.StartsWith("WinDivert", StringComparison.OrdinalIgnoreCase))
                        {
                            scan.Running(service.ServiceName);
                            scan.Running(service.DisplayName);
                        }
                    }
                }
            }
            catch (Exception e) { scan.Unavailable(drivers ? "Drivers" : "Services", e); }
        }
        RunningServices(false);
        RunningServices(true);
        Query("Hardware interfaces", "SELECT InterfaceIndex FROM MSFT_NetAdapter WHERE HardwareInterface = TRUE AND Virtual = FALSE",
            row => hardware.Add(Convert.ToInt32(row["InterfaceIndex"])), @"root\StandardCimv2");
        Query("Security Center", "SELECT displayName, productState FROM FirewallProduct", row =>
        {
            var name = row["displayName"]?.ToString() ?? "Third-party firewall";
            if (name.Contains("Windows Firewall", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Windows Defender", StringComparison.OrdinalIgnoreCase)) return;
            if ((Convert.ToInt32(row["productState"]) & 0x1000) != 0)
                scan.Finding(name, "Security Center reports an active firewall. Its rules may override local blocks.");
            else scan.Finding(name, "Registered firewall. Active protection was not confirmed.", false);
        }, @"root\SecurityCenter2");
        try
        {
            var policy = WindowsFirewallPolicyAdapter.CreatePolicy();
            foreach (var (bit, profile) in new[] { (1, "Domain"), (2, "Private"), (4, "Public") })
            {
                if ((policy.CurrentProfileTypes & bit) == 0) continue;
                if (!policy.FirewallEnabled[(NET_FW_PROFILE_TYPE2_)bit])
                    scan.Finding("Windows Firewall " + profile, "Disabled on this active network. Local blocks may have no effect.");
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\WindowsFirewall\" + profile + "Profile");
                if (key?.GetValue("AllowLocalPolicyMerge") is 0)
                    scan.Finding("Group Policy", "Local firewall rules are ignored on the active network.");
                else if (key?.ValueCount > 0) scan.Finding("Group Policy", "Some firewall settings are managed.", false);
            }
            if ((int)policy.LocalPolicyModifyState == 1)
                scan.Finding("Group Policy", "Windows reports that policy overrides local firewall changes.");
        }
        catch (Exception e) { scan.Unavailable("Windows Firewall policy", e); }
        try
        {
            const string settings = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
            using var admin = Registry.LocalMachine.OpenSubKey(@"Software\Policies\Microsoft\Windows\CurrentVersion\Internet Settings");
            using var key = (admin?.GetValue("ProxySettingsPerUser") is 0 ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(settings);
            if (key?.GetValue("ProxyEnable") is 1 && !string.IsNullOrWhiteSpace(key.GetValue("ProxyServer") as string))
                scan.Finding("Windows proxy", "WinINET proxy enabled. It may affect Steam catalog or update requests.");
            else if (!string.IsNullOrWhiteSpace(key?.GetValue("AutoConfigURL") as string))
                scan.Finding("Proxy script", "Automatic configuration may proxy some requests.", false);
            if (WinHttpGetDefaultProxyConfiguration(out var proxy))
            {
                try
                {
                    if (proxy.Access == 3 && proxy.Server != IntPtr.Zero)
                        scan.Finding("Windows proxy", "WinHTTP proxy enabled. It may affect network requests.");
                }
                finally { GlobalFree(proxy.Server); GlobalFree(proxy.Bypass); }
            }
            else scan.Unavailable("WinHTTP proxy");
        }
        catch (Exception e) { scan.Unavailable("Windows proxy settings", e); }
    }

    private static async Task Linux(ConflictScan scan, string[] relays, NetworkInterface[] adapters,
        HashSet<int> internet, HashSet<int> game, HashSet<string> linuxWireGuard, CancellationToken token)
    {
        if (File.Exists("/usr/bin/wg"))
        {
            try
            {
                var devices = await RouteTools.Run("/usr/bin/wg", ["show", "interfaces"], token: token);
                linuxWireGuard.UnionWith(devices.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            }
            catch (Exception e) when (e is not OperationCanceledException) { scan.Unavailable("WireGuard interfaces", e); }
        }
        foreach (var dir in Directory.EnumerateDirectories("/proc").Where(path => int.TryParse(Path.GetFileName(path), out _)))
        {
            try { scan.Running(File.ReadAllText(Path.Combine(dir, "comm")).Trim()); }
            catch (IOException) { } // Process exited during enumeration.
            catch (UnauthorizedAccessException) { scan.Unavailable("Running apps"); }
        }
        if (new[] { "http_proxy", "https_proxy", "all_proxy", "socks_proxy" }.Any(n =>
            !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(n)) ||
            !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(n.ToUpperInvariant()))))
            scan.Finding("Proxy", "Environment proxy enabled. Web requests may use a different route.");
        try
        {
            var indices = adapters.Where(a => a.Supports(NetworkInterfaceComponent.IPv4))
                .ToDictionary(a => a.Name, a => a.GetIPProperties().GetIPv4Properties().Index);
            var commands = string.Concat(Internet.Concat(relays).Where(Pop.IsPublic).Select(ip => $"route get {ip}\n"));
            var routes = await RouteTools.Run("/usr/sbin/ip", ["-4", "-o", "-batch", "-"], commands, token);
            foreach (var line in routes.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                int dev = Array.IndexOf(fields, "dev");
                if (dev >= 0 && dev + 1 < fields.Length && indices.TryGetValue(fields[dev + 1], out int index))
                    (Internet.Contains(fields[0]) ? internet : game).Add(index);
            }
        }
        catch (Exception e) when (e is not OperationCanceledException) { scan.Unavailable("Linux routes", e); }
        if (File.Exists("/usr/bin/systemctl") && Directory.Exists("/run/systemd/system"))
        {
            try
            {
                var units = await RouteTools.Run("/usr/bin/systemctl",
                    ["list-units", "--type=service", "--state=active", "--no-legend", "--plain", "--no-pager"], token: token);
                foreach (var line in units.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    string unit = line.Trim().Split(' ')[0];
                    scan.Running(unit);
                    if (unit is "firewalld.service" or "nftables.service" or "ufw.service")
                        scan.Finding(unit.Split('.')[0], "Active firewall manager. Reloads may replace iptables rules.", unit == "firewalld.service");
                }
            }
            catch (Exception e) when (e is not OperationCanceledException) { scan.Unavailable("Linux services", e); }
        }
        if (File.Exists("/usr/sbin/ufw"))
        {
            try
            {
                if ((await RouteTools.Run("/usr/sbin/ufw", ["status"], token: token)).Contains("Status: active"))
                    scan.Finding("ufw", "Active firewall. Its policy can change relay access.");
            }
            catch (Exception e) when (e is not OperationCanceledException) { scan.Unavailable("ufw policy", e); }
        }
        if (File.Exists("/usr/sbin/nft"))
        {
            try
            {
                var rules = await RouteTools.Run("/usr/sbin/nft", ["list", "ruleset"], token: token);
                if (rules.Split('}').Any(chain => chain.Contains("hook output") && chain.Contains("policy drop")))
                    scan.Finding("nftables", "The outbound policy drops unmatched traffic. Check relay access.");
            }
            catch (Exception e) when (e is not OperationCanceledException) { scan.Unavailable("nftables policy", e); }
        }
    }
}
