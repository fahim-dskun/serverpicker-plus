using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ServerPickerX.Services.Servers;

namespace ServerPickerX.Services.Routing;

// Data provenance is established when the app fetches Valve's catalog, never by a peer or profile.
internal sealed record Pop(string Id, string Name, string Flag, string[] Addresses)
{
    public static Pop[] From(ServerData data, string game)
    {
        if (data.ValveGame != game || game.Length == 0) return [];
        var rows = data.UnclusteredServers.Select(s => new Pop(s.Name, s.Description, s.Flag,
            s.RelayModels.Select(r => r.IPv4).Where(IsPublic).Distinct().ToArray())).Where(p => p.Addresses.Length > 0).ToArray();
        var shared = rows.SelectMany(p => p.Addresses).GroupBy(ip => ip).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        return rows.Where(p => !p.Addresses.Any(shared.Contains)).ToArray();
    }

    internal static bool IsPublic(string ip)
    {
        if (!IPAddress.TryParse(ip, out var address) || address.ToString() != ip) return false;
        var b = address.GetAddressBytes();
        return b.Length == 4 && b[0] is not (0 or 10 or 127 or >= 224)
            && !(b[0] == 169 && b[1] == 254 || b[0] == 172 && b[1] is >= 16 and <= 31 ||
                b[0] == 192 && b[1] is 0 or 168 || b[0] == 100 && b[1] is >= 64 and <= 127 ||
                b[0] == 198 && b[1] is 18 or 19 or 51 || b[0] == 203 && b[1] == 0 && b[2] == 113);
    }
}

internal sealed class RelayMonitor(string game, Pop[] pops)
{
    private int _lastPid;
    private readonly Dictionary<string, Pop> _index = pops.SelectMany(p => p.Addresses.Select(ip => (ip, p))).ToDictionary(x => x.ip, x => x.p);
    private readonly Dictionary<Pop, int> _traffic = [];
    private Dictionary<string, int> _timeouts = [];
    private string? _log;
    private long _offset;
    public string? Details { get; private set; }

    internal static bool Matches(string game, string exe) => (game, exe.ToLowerInvariant()) switch
    {
        ("cs2" or "cs2_perfect_world", "cs2.exe") or ("deadlock", "project8.exe" or "deadlock.exe") or
        ("the_finals", "discovery.exe" or "discovery-win64-shipping.exe" or "thefinals.exe") or
        ("marathon", "marathon.exe" or "marathon-win64-shipping.exe") => true,
        _ => false
    };

    internal static string? Remote(int id, ReadOnlySpan<byte> data) =>
        id is 42 or 43 && data.Length >= 20 ? new IPAddress(data.Slice(id == 42 ? 8 : 12, 4)).ToString() : null;

    public void Observe(int id, byte[] data, Func<int, string?> image)
    {
        if (Remote(id, data) is not { } remote || !_index.TryGetValue(remote, out var pop)) return;
        int pid = BitConverter.ToInt32(data);
        string? path = image(pid);
        if (path == null || !Matches(game, Path.GetFileName(path))) return;
        if (_lastPid != pid)
        {
            _lastPid = pid;
            AppLog.Info("ETW", $"Detected {Path.GetFileName(path)}, PID {pid}.");
        }
        lock (_traffic)
        {
            _traffic[pop] = _traffic.GetValueOrDefault(pop) + 1;
            if (game is "cs2" or "cs2_perfect_world" or "deadlock")
                _log ??= Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", game == "deadlock" ? "citadel" : "csgo", "console.log"));
        }
    }

    public static string? ParseLog(string line)
    {
        var matches = Regex.Matches(line, @"\b(game server|server pop|backup relay|backup|front|back)\s*[:=]?\s*([a-z]{3}\d?|\d{1,4}\s*ms)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return matches.Count == 0 ? null : string.Join(" · ", matches.Select(m => m.Groups[1].Value + " " + m.Groups[2].Value));
    }

    private void Tail()
    {
        if (_log == null || !File.Exists(_log)) return;
        try
        {
            using var file = File.Open(_log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (_offset == 0 || _offset > file.Length)
            {
                var head = new byte[Math.Min(32768, file.Length)];
                int n = file.Read(head);
                if (!Regex.IsMatch(System.Text.Encoding.UTF8.GetString(head, 0, n), @"(?im)^.*command line.*\s-condebug(\s|$)")) return;
                _offset = file.Length;
            }
            file.Position = Math.Max(_offset, file.Length - 16384);
            using var reader = new StreamReader(file);
            while (reader.ReadLine() is { } line)
                if (ParseLog(line) is { } detail) Details = detail;
            _offset = file.Position;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    internal Pop? Conntrack(IEnumerable<string> lines)
    {
        Dictionary<string, int> next = [];
        var busy = new List<Pop>();
        foreach (string line in lines)
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int i = Array.IndexOf(parts, "udp");
            if (i < 0 || parts.Length < i + 7 || !int.TryParse(parts[i + 2], out int ttl) ||
                !parts.Contains("[ASSURED]") || !parts[i + 4].StartsWith("dst=") ||
                !_index.TryGetValue(parts[i + 4][4..], out var pop)) continue;
            var key = string.Join(" ", parts, i + 3, 4);
            next[key] = ttl;
            // Never accept a lingering conntrack entry as evidence of a new flow.
            if (_timeouts.TryGetValue(key, out int last) && ttl >= last) busy.Add(pop);
        }
        _timeouts = next;
        return busy.Distinct().Count() == 1 ? busy[0] : null;
    }

    public async Task<Pop?> ReadAsync(CancellationToken token)
    {
        if (OperatingSystem.IsLinux())
        {
            const string path = "/proc/net/nf_conntrack";
            return Conntrack(File.Exists(path) ? await File.ReadAllLinesAsync(path, token)
                : (await RouteTools.Run("/usr/sbin/conntrack", ["-L", "-p", "udp"], token: token)).Split('\n'));
        }
        Tail();
        lock (_traffic)
        {
            var top = _traffic.OrderByDescending(x => x.Value).FirstOrDefault();
            _traffic.Clear();
            return top.Value >= 4 ? top.Key : null;
        }
    }
}
