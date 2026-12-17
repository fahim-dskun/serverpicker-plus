using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace ServerPickerX.Services.Routing;

internal sealed class RouteError(string message) : IOException(message);

internal interface IWindowsTunnelHost
{
    bool OwnedService(string name);
    bool HasConfig(string name);
    void DeleteConfig(string name);
    Task Install(string name, WireProfile profile, string[] ips, CancellationToken token);
    Task Uninstall(string name);
    Task<bool> Ready(string name, string key, string[] ips, CancellationToken token);
    int? Adapter(string name);
    bool Removed(int index);
}

internal sealed class WindowsWireGuardTunnelService(IWindowsTunnelHost host) : ISplitTunnel
{
    private readonly HashSet<string> _pending = [];
    internal static string Name(int slot) => slot switch
    {
        0 => "spplus-route", >= 1 and < 6 => $"spplus-route-{slot + 1}",
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };
    internal static readonly string[] Names = Enumerable.Range(0, 6).Select(Name).ToArray();

    internal static bool IsAvailable() => OperatingSystem.IsWindows() && WindowsTunnelHost.Find() != null;
    internal bool Leftovers() => Names.Any(n => host.HasConfig(n) || host.OwnedService(n));

    public async Task ConnectAsync(WireProfile profile, int slot, Pop[] pops, CancellationToken token)
    {
        string name = Name(slot);
        var ips = pops.SelectMany(p => p.Addresses).Distinct().ToArray();
        await Remove(name);
        if (host.Adapter(name) != null) throw new RouteError("Another adapter uses this name. Check WireGuard.");
        token.ThrowIfCancellationRequested();
        _pending.Add(name);
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(8));
            await host.Install(name, profile, ips, limit.Token);
            while (!await host.Ready(name, profile.PublicKey, ips, limit.Token))
                await Task.Delay(250, limit.Token);
            // The service keeps the running configuration in memory. Do not leave keys for a reboot.
            host.DeleteConfig(name);
        }
        catch (Exception ex)
        {
            await Remove(name);
            token.ThrowIfCancellationRequested();
            if (ex is RouteError) throw;
            throw new RouteError(ex is OperationCanceledException
                ? "WireGuard didn't confirm the handshake and relay routes within 8 seconds. Check the endpoint or import another profile."
                : "WireGuard couldn't start. Check the installation, profile and administrator permissions.");
        }
    }

    private async Task Remove(string name)
    {
        bool service = host.OwnedService(name);
        int? index = service || _pending.Contains(name) ? host.Adapter(name) : null;
        try { if (service) await host.Uninstall(name); }
        finally { host.DeleteConfig(name); }
        var start = Stopwatch.GetTimestamp();
        while (host.OwnedService(name) || index.HasValue && (host.Adapter(name) != null || !host.Removed(index.Value)))
        {
            if (Stopwatch.GetElapsedTime(start).TotalSeconds > 8)
                throw new RouteError("WireGuard is still active. Open Settings → Recovery and reset the split-route tunnel.");
            await Task.Delay(200);
        }
        _pending.Remove(name);
    }

    public async Task DisconnectAsync(bool recover)
    {
        bool failed = false;
        foreach (string name in recover ? Names : _pending.ToArray())
        {
            try { await Remove(name); }
            catch (Exception) { failed = true; }
        }
        if (failed) throw new RouteError("Some tunnels could not be removed. Check Settings → Recovery.");
    }
}

[SupportedOSPlatform("windows")]
internal sealed class WindowsTunnelHost : IWindowsTunnelHost
{
    internal sealed record Tools(string Manager, string Wg);

    internal static Tools? Find()
    {
        var standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WireGuard");
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Prepend(standard);
        foreach (var path in paths.Select(p => p.Trim().Trim('"')).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)) continue;
            string exe = Path.Combine(path, "wireguard.exe"), wg = Path.Combine(path, "wg.exe");
            if (!File.Exists(exe) || !File.Exists(wg)) continue;
            try
            {
                if (WindowsSecurity.SignedBy(exe, "WireGuard LLC") && WindowsSecurity.SignedBy(wg, "WireGuard LLC"))
                    return new(exe, wg);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return null;
    }

    private static string Config(string name) => WindowsWireGuardTunnelService.Names.Contains(name)
        ? Path.Combine(WindowsSecurity.Root, name + ".conf") : throw new ArgumentException(nameof(name));

    public bool HasConfig(string name) => File.Exists(Config(name));
    public void DeleteConfig(string name) => WindowsSecurity.Delete(Config(name));

    public bool OwnedService(string name)
    {
        string path = Config(name);
        using var service = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WireGuardTunnel$" + name);
        if (service == null) return false;
        string image = (service.GetValue("ImagePath") as string ?? "").Replace("\"", "");
        if (!image.EndsWith(@"\wireguard.exe /tunnelservice " + path, StringComparison.OrdinalIgnoreCase))
            throw new RouteError("A WireGuard service has the same name but a different configuration. It was left untouched.");
        return true;
    }

    private Tools? _tools;
    private Tools Verified() => Find() ?? throw new RouteError("Install the official WireGuard for Windows first.");
    public async Task Install(string name, WireProfile profile, string[] ips, CancellationToken token)
    {
        _tools = Verified();
        string config = profile.Configuration(ips, windows: true);
        string endpoint = profile.Endpoint.Split(':')[0];
        var addresses = await Dns.GetHostAddressesAsync(endpoint, AddressFamily.InterNetwork, token);
        if (addresses.Length == 0 || addresses.Any(ip => ips.Contains(ip.ToString()) || ip.ToString() == profile.Address))
            throw new RouteError("The endpoint conflicts with a tunnel address or cannot be resolved.");
        byte[] bytes = Encoding.UTF8.GetBytes(config);
        try { WindowsSecurity.Write(Config(name), bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
        await RouteTools.Run(_tools.Manager, ["/installtunnelservice", Config(name)], token: token, timeoutMs: 8000);
    }

    public async Task Uninstall(string name)
    {
        if (OwnedService(name))
            await RouteTools.Run(Verified().Manager, ["/uninstalltunnelservice", name], timeoutMs: 8000);
    }

    public int? Adapter(string name) => NetworkInterface.GetAllNetworkInterfaces()
        .FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?
        .GetIPProperties().GetIPv4Properties()?.Index;

    public async Task<bool> Ready(string name, string key, string[] ips, CancellationToken token)
    {
        if (!OwnedService(name) || Adapter(name) is not int index) return false;
        try
        {
            var output = await RouteTools.Run(_tools!.Wg, ["show", name, "latest-handshakes"], token: token);
            if (output.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is not [var peer, var timestamp] ||
                peer != key || !long.TryParse(timestamp, out var time) || time <= 0) return false;
            string allowed = await RouteTools.Run(_tools.Wg, ["show", name, "allowed-ips"], token: token);
            if (!ExactPeerRoutes(allowed, key, ips)) throw new RouteError("Unexpected WireGuard peer or relay addresses.");
            return Covers(index, ips);
        }
        catch (IOException ex) when (ex is not RouteError) { return false; }
    }

    internal static bool ExactPeerRoutes(string output, string key, string[] ips)
    {
        var fields = output.Split([' ', '\t', '\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries);
        return fields.Length == ips.Length + 1 && fields[0] == key &&
            ips.Select(ip => ip + "/32").ToHashSet().SetEquals(fields.Skip(1));
    }

    internal static bool Covers(int index, string[] ips)
    {
        var routes = Routes(index);
        // Windows also adds a link-local multicast entry to every IPv4 interface.
        if (routes.Any(r => r.Length != 32 && r != ("224.0.0.0", 4)))
            throw new RouteError("WireGuard created an unexpected route.");
        return ips.All(ip => routes.Contains((ip, 32)) &&
            GetBestInterface(BitConverter.ToUInt32(IPAddress.Parse(ip).GetAddressBytes()), out int best) == 0 && best == index);
    }

    public bool Removed(int index) => Routes(index).Count == 0;

    [DllImport("iphlpapi.dll")] private static extern uint GetIpForwardTable2(ushort family, out IntPtr table);
    [DllImport("iphlpapi.dll")] private static extern void FreeMibTable(IntPtr table);
    [DllImport("iphlpapi.dll")] private static extern uint GetBestInterface(uint address, out int index);

    private static HashSet<(string Ip, int Length)> Routes(int index)
    {
        // Windows SDK netioapi.h, MIB_IPFORWARD_TABLE2 and MIB_IPFORWARD_ROW2 (x64).
        if (IntPtr.Size != 8 || GetIpForwardTable2((ushort)AddressFamily.InterNetwork, out var table) != 0)
            throw new RouteError("Could not read the IPv4 route table.");
        try
        {
            HashSet<(string, int)> result = [];
            int count = Marshal.ReadInt32(table);
            for (int i = 0; i < count; i++)
            {
                var row = table + 8 + i * 104;
                if (Marshal.ReadInt32(row, 8) != index) continue;
                result.Add((new IPAddress((uint)Marshal.ReadInt32(row, 16)).ToString(), Marshal.ReadByte(row, 40)));
            }
            return result;
        }
        finally { FreeMibTable(table); }
    }
}
