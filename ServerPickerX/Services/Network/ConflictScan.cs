using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ServerPickerX.Services.Network;

internal sealed class ConflictScan
{
    private readonly SortedDictionary<string, string> _warnings = new(StringComparer.OrdinalIgnoreCase);
    private readonly SortedDictionary<string, string> _notes = new(StringComparer.OrdinalIgnoreCase);
    internal string[] Warnings => _warnings.Values.ToArray();
    internal string[] Notes => _notes.Values.ToArray();
    internal bool Complete { get; private set; } = true;

    internal void Finding(string product, string detail, bool warning = true)
    {
        if (warning) _notes.Remove(product);
        else if (_warnings.ContainsKey(product)) return;
        (warning ? _warnings : _notes).TryAdd(product, $"{product} · {detail}");
    }

    internal void Unavailable(string check, Exception? error = null)
    {
        Complete = false;
        Finding(check, "Could not verify this setting on this system.", false);
        if (error != null) AppLog.Failure("Diagnostics", error);
    }

    private static readonly (string Label, string Pattern)[] Products =
    [
        ("ZeroTier", "zerotier"), ("Hamachi", "hamachi"), ("Radmin VPN", "radminvpn"),
        ("Tailscale", "tailscale"), ("NordVPN", "nordvpn|nordlynx|nordtun|nordwhisper"),
        ("Cloudflare WARP", "cloudflarewarp|^warp$"), ("Proton VPN", "protonvpn|protonwireguard|pvpn"),
        ("Mullvad", "mullvad"), ("Surfshark", "surfshark"), ("ExpressVPN", "expressvpn|lightway"),
        ("Private Internet Access", "privateinternetaccess|^pia(wg|vpn|wireguard)?[0-9]*$"),
        ("CyberGhost", "cyberghost"), ("Windscribe", "windscribe"), ("IVPN", "ivpn"),
        ("SoftEther", "softether"), ("Cisco Secure Client", "anyconnect|ciscosecureclient"),
        ("GlobalProtect", "globalprotect|pangp|^gpd[0-9]+$"), ("FortiClient", "forticlient|fortinet|fortissl"),
        ("Clash", "clash"), ("Mihomo", "mihomo"), ("sing-box", "singbox"), ("v2rayN", "v2ray"),
        ("Nekoray", "nekoray"), ("AmneziaVPN", "amnezia|^awg[0-9]+$"),
        ("OpenVPN", "openvpn|tapwindows|ovpndco"), ("WireGuard", "wireguard|^wg[0-9]+$"),
        ("Wintun", "wintun"), ("VPN / tunnel", "vpn|^tun[0-9]+$|^tap[0-9]+$")
    ];

    private static string Normalize(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");

    internal void Adapter(string name, string description, bool up, bool addressed, bool internet, bool relay,
        bool tunnel = false, bool physical = false)
    {
        if (!up || !(addressed || internet || relay)) return;
        var combined = name + " " + description;
        if (Regex.IsMatch(combined, @"light[\s-]*weight|firwall module|wfp (802\.3|native mac)|qos packet scheduler|npcap packet driver|filter driver|-\d{4}\b|\blwf\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return;
        if (Regex.IsMatch(name, @"^(?:WireGuardTunnel\$)?spplus-route(?:-[2-6])?$|^sppwg[0-5]$", RegexOptions.IgnoreCase))
        {
            Finding("ServerPicker+", "Own split-route tunnel. Only selected relay addresses use it.", false);
            return;
        }
        if (physical || Regex.IsMatch(combined, @"\b(Realtek|Intel|Killer|vEthernet|Hyper-V)\b", RegexOptions.IgnoreCase)) return;
        string device = Normalize(name), driver = Normalize(description);
        var label = Products.FirstOrDefault(p => Regex.IsMatch(device, p.Pattern)).Label;
        var desc = Products.FirstOrDefault(p => Regex.IsMatch(driver, p.Pattern)).Label;
        if (label is null or "VPN / tunnel" or "WireGuard" or "Wintun") label = desc ?? label;
        if (label == null && !tunnel) return;
        label ??= "VPN / tunnel";
        bool mesh = label is "ZeroTier" or "Hamachi" or "Radmin VPN" or "Tailscale";
        if (internet || relay)
            Finding(label, (internet ? (mesh ? "Exit route" : "Internet route") : "Valve relay route") +
                " is active. It may change game latency or bypass local relay rules.");
        else Finding(label, mesh ? "Virtual LAN / mesh. No exit or game route detected." :
            "Interface up. No internet or game route detected.", false);
    }

    private static readonly (string Product, string Aliases)[] Boosters =
    [
        ("ExitLag", "exitlag"), ("GearUP Booster", "gearup|gearupbooster|gubooster|guproxy"),
        ("WTFast", "wtfast"), ("NoPing", "noping|nopingtunnel"), ("LagoFast", "lagofast"),
        ("Mudfish", "mudrun|mudflow|mudfish|mudfishcore"), ("UU Booster", "uu|uubooster|uuaccelerator|uugamebooster"),
        ("Kill Ping", "killping"), ("Haste", "haste"), ("Pingless", "pingless"),
        ("OpenLag", "openlag"), ("Proxifier", "proxifier|prxdrv")
    ];

    internal void Running(string image)
    {
        var name = Normalize(Regex.Replace(image, @"\.(exe|service|sys)$", "", RegexOptions.IgnoreCase));
        if (name.StartsWith("windivert", StringComparison.Ordinal))
            Finding("WinDivert", "A running packet diversion driver may redirect game traffic.");
        foreach (var (product, aliases) in Boosters)
            if (Regex.IsMatch(name, $"^(?:{aliases})(?:desktop|client|core|engine|proxy|svc|service|daemon|app|driver|x64|64|32)*$"))
                Finding(product, "Running. It may route game traffic around local firewall rules.");
    }
}
