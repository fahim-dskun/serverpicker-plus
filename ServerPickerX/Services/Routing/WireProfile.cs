using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace ServerPickerX.Services.Routing;

internal sealed class WireProfile
{
    public required string Name { get; init; }
    public required string Address { get; init; }
    public required string Endpoint { get; init; }
    public required string PrivateKey { private get; init; }
    public required string PublicKey { private get; init; }
    public string? Psk { private get; init; }

    public static WireProfile Parse(string name, string text)
    {
        if (text.Length > 32768) throw new InvalidDataException();
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string section = "";
        int peers = 0;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Split('#')[0].Trim();
            if (line.StartsWith('['))
            {
                section = line.ToLowerInvariant();
                if (section == "[peer]") peers++;
            }
            else if (line.Split('=', 2) is [var k, var v])
                fields[section + k.Trim()] = v.Trim();
        }

        string Key(string path)
        {
            var bytes = Convert.FromBase64String(fields[path]);
            if (bytes.Length != 32 || bytes.All(b => b == 0)) throw new InvalidDataException();
            return Convert.ToBase64String(bytes);
        }
        string address = fields["[interface]Address"].Split(',')[0].Split('/')[0].Trim();
        string endpoint = fields["[peer]Endpoint"];
        if (peers != 1 || !IPAddress.TryParse(address, out var ip) || ip.GetAddressBytes().Length != 4 ||
            ip.ToString() != address || ip.Equals(IPAddress.Any) || IPAddress.IsLoopback(ip) ||
            endpoint.Split(':') is not [var host, var port] ||
            Uri.CheckHostName(host) is not (UriHostNameType.Dns or UriHostNameType.IPv4) ||
            !ushort.TryParse(port, out var number) || number == 0) throw new InvalidDataException();
        return new WireProfile { Name = name, Address = address, Endpoint = $"{host}:{number}",
            PrivateKey = Key("[interface]PrivateKey"), PublicKey = Key("[peer]PublicKey"),
            Psk = fields.ContainsKey("[peer]PresharedKey") ? Key("[peer]PresharedKey") : null };
    }

    internal string Configuration(string[] ips)
    {
        if (ips.Length == 0 || !ips.All(Pop.IsPublic) || ips.Contains(Endpoint.Split(':')[0])) throw new InvalidDataException();
        return $"[Interface]\nPrivateKey = {PrivateKey}\n[Peer]\nPublicKey = {PublicKey}\n" +
            (Psk == null ? "" : $"PresharedKey = {Psk}\n") +
            $"Endpoint = {Endpoint}\nAllowedIPs = {string.Join(", ", ips.Select(x => x + "/32"))}\n";
    }
}

internal sealed class SplitRoutes
{
    private const string Ip = "/usr/sbin/ip";
    private const string Alias = "ServerPickerPlus.SDR.v1";
    private readonly HashSet<string> _owned = [];
    public readonly Dictionary<string, WireProfile> Active = [];

    public async Task Connect(WireProfile profile, int slot, Pop[] pops)
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("Windows driver certification has not been verified.");
        string device = $"sppwg{slot}";
        var ips = pops.SelectMany(p => p.Addresses).Distinct().ToArray();
        string config = profile.Configuration(ips);
        var resolved = await Dns.GetHostAddressesAsync(profile.Endpoint.Split(':')[0], System.Net.Sockets.AddressFamily.InterNetwork);
        if (!resolved.Any() || resolved.Any(a => ips.Contains(a.ToString()))) throw new InvalidDataException();
        await RouteTools.Run(Ip, ["link", "add", "dev", device, "type", "wireguard"]);
        _owned.Add(device);
        await RouteTools.Run(Ip, ["link", "set", "dev", device, "alias", Alias]);
        await RouteTools.Run("/usr/bin/wg", ["setconf", device, "/dev/stdin"], config);
        await RouteTools.Run(Ip, ["address", "add", profile.Address + "/32", "dev", device, "noprefixroute"]);
        await RouteTools.Run(Ip, ["link", "set", "dev", device, "mtu", "1380", "up"]);
        foreach (string ip in ips)
        {
            await RouteTools.Run(Ip, ["route", "add", ip + "/32", "dev", device]);
            var lookup = await RouteTools.Run(Ip, ["-4", "route", "get", ip]);
            if (!lookup.Contains($" dev {device} ", StringComparison.Ordinal))
                throw new IOException("Route verification failed.");
        }
        foreach (var pop in pops) Active[pop.Id] = profile;
    }

    public async Task Clear(bool recover = false)
    {
        if (recover && OperatingSystem.IsLinux())
            for (int i = 0; i < 6; i++)
            {
                var marker = $"/sys/class/net/sppwg{i}/ifalias";
                if (File.Exists(marker) && (await File.ReadAllTextAsync(marker)).Trim() == Alias)
                    _owned.Add($"sppwg{i}");
            }
        foreach (var dev in _owned.ToArray())
        {
            if (Directory.Exists("/sys/class/net/" + dev))
            {
                string marker = $"/sys/class/net/{dev}/ifalias";
                if (!File.Exists(marker) || (await File.ReadAllTextAsync(marker)).Trim() != Alias)
                    throw new IOException("Cannot confirm adapter ownership.");
                await RouteTools.Run(Ip, ["link", "del", "dev", dev, "type", "wireguard"]);
            }
            _owned.Remove(dev);
        }
        Active.Clear();
    }
}
