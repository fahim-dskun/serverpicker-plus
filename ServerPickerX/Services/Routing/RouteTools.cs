using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using ServerPickerX.Services.SystemFirewalls;

namespace ServerPickerX.Services.Routing;

internal static class RouteTools
{
    internal static async Task<string> Run(string file, string[] args, string? input = null, CancellationToken token = default, int timeoutMs = 4000)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(timeoutMs);
        var start = new ProcessStartInfo(file)
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, CreateNoWindow = true
        };
        if (OperatingSystem.IsWindows()) start.WorkingDirectory = Path.GetDirectoryName(file)!;
        foreach (string arg in args) start.ArgumentList.Add(arg);
        using var child = Process.Start(start) ?? throw new IOException("Could not start " + file);
        using var stop = timeout.Token.Register(() => { try { child.Kill(); } catch (InvalidOperationException) { } });
        var output = child.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = child.StandardError.ReadToEndAsync(timeout.Token);
        if (input != null) await child.StandardInput.WriteAsync(input.AsMemory(), timeout.Token);
        child.StandardInput.Close();
        await child.WaitForExitAsync(timeout.Token);
        await error; // wg errors can include private material. Never forward them to the log.
        if (child.ExitCode != 0) throw new IOException($"{Path.GetFileName(file)} failed. Check permissions and network settings.");
        return await output;
    }

    private const string Marker = "SPPlus-Temporary-Relay";
    private const string Table = "/usr/sbin/iptables";

    public static async Task Block(Pop pop)
    {
        if (pop.Addresses.Length == 0 || !pop.Addresses.All(Pop.IsPublic)) throw new InvalidDataException();
        if (OperatingSystem.IsWindows())
        {
            var policy = new WindowsFirewallPolicyAdapter();
            if (policy.GetAllRules().Any(r => r.Name == Marker)) throw new IOException("Reset the temporary route first.");
            policy.AddOrReplaceOutboundBlockRule(new WindowsFirewallRuleEntry
            {
                Name = Marker, Grouping = Marker, Description = "Temporary ServerPicker+ relay failover",
                RemoteAddresses = string.Join(",", pop.Addresses), UdpOnly = true, Enabled = true
            });
        }
        else
            await Run(Table, ["-I", "OUTPUT", "-p", "udp", "-d", string.Join(",", pop.Addresses),
                "-m", "comment", "--comment", Marker, "-j", "DROP"]);
    }

    public static async Task ClearBlock()
    {
        if (OperatingSystem.IsWindows())
        {
            var policy = new WindowsFirewallPolicyAdapter();
            if (policy.GetAllRules().Any(r => r.Name == Marker && r.Grouping == Marker && r.IsOutboundBlock) &&
                !policy.RemoveRuleByName(Marker)) throw new IOException("Check the temporary rule in Windows Firewall.");
        }
        else
        {
            string rules = await Run(Table, ["-S", "OUTPUT"]);
            foreach (string line in rules.Split('\n'))
            {
                var parts = line.Replace("\"", "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts is ["-A", "OUTPUT", "-d", var cidr, "-p", "udp", "-m", "comment", "--comment", Marker, "-j", "DROP"]
                    && cidr.EndsWith("/32") && Pop.IsPublic(cidr[..^3])) await Run(Table, ["-D", .. parts.Skip(1)]);
            }
        }
    }
}

internal readonly record struct Quality(int Ms, double Loss, int Jitter = 0)
{
    public bool Healthy => Ms is >= 0 and <= 185 && Loss == 0;
    public bool Beats(Quality direct, int threshold) => Ms >= 0 && Ms <= direct.Ms && Loss <= direct.Loss &&
        (direct.Ms - Ms >= Math.Max(1, threshold) || direct.Loss - Loss >= 1);
    public override string ToString() => Ms < 0 ? "No reply" : $"{Ms} ms · {Loss:0.#}% loss";
}

internal sealed class FailoverGuard
{
    private long? _degradedSince;
    private int? _baseline;
    public bool Sustained(Quality sample, long now)
    {
        if (sample.Ms >= 0) _baseline ??= sample.Ms;
        if (sample.Loss > 2 || sample.Ms >= _baseline + 25)
        {
            _degradedSince ??= now;
            return now - _degradedSince >= 10000;
        }
        _degradedSince = null;
        return false;
    }

    public static bool Safe(Pop current, IEnumerable<(Pop Pop, Quality Sample)> unblocked) =>
        unblocked.Where(x => x.Pop.Id != current.Id && x.Sample.Healthy).Select(x => x.Pop.Id).Distinct().Count() >= 2;

    // The deadline runs independently of UI renders, ICMP and further flow reads.
    public static async Task Hold(Pop current, Func<Pop, Task> block, Func<Task> clear,
        Task<Pop> changed, CancellationToken stop, TimeProvider? clock = null)
    {
        try
        {
            await block(current);
            using var timer = new CancellationTokenSource(TimeSpan.FromSeconds(5), clock ?? TimeProvider.System);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, timer.Token);
            if (await changed.WaitAsync(linked.Token).ConfigureAwait(false) != current)
                await Task.Delay(Timeout.Infinite, stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { if (!stop.IsCancellationRequested) AppLog.Warn("Routing", "No replacement flow after 5 seconds. Rolling back."); }
        finally { await clear(); }
    }
}
