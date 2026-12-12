using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.NetworkInformation;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Services;

/// <summary>Real network tools: DNS presets with measured ping, flush, set/reset, HOSTS, ping stats.</summary>
public sealed class NetworkService : INetworkService
{
    public static readonly IReadOnlyList<(string Name, string Primary, string Secondary)> Presets = new[]
    {
        ("Cloudflare", "1.1.1.1", "1.0.0.1"),
        ("Google", "8.8.8.8", "8.8.4.4"),
        ("Quad9", "9.9.9.9", "149.112.112.112"),
        ("OpenDNS", "208.67.222.222", "208.67.220.220"),
        ("AdGuard", "94.140.14.14", "94.140.15.15"),
    };

    public async Task<IReadOnlyList<DnsPingResult>> PingDnsServersAsync(CancellationToken ct = default)
    {
        var results = new List<DnsPingResult>();
        foreach (var (name, primary, secondary) in Presets)
        {
            var stats = await PingAsync(primary, 4, ct).ConfigureAwait(false);
            results.Add(new DnsPingResult(name, primary, secondary, stats.AvgMs, stats.Received > 0));
        }
        return results.OrderBy(r => r.AvgMs ?? double.MaxValue).ToList();
    }

    public async Task FlushDnsAsync()
    {
        var r = await ProcessRunner.RunAsync("ipconfig.exe", new[] { "/flushdns" },
            TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        AppLog.Info($"DNS flush: exit {r.ExitCode}");
        if (!r.Success) throw new InvalidOperationException("ipconfig /flushdns failed: " + TweakEngine.Trim(r.Combined));
    }

    public async Task SetDnsAsync(string primary, string secondary)
    {
        if (!IPAddress.TryParse(primary, out _) || !IPAddress.TryParse(secondary, out _))
            throw new ArgumentException("DNS addresses must be valid IP addresses.");
        if (!ElevationHelper.IsAdmin())
            throw new InvalidOperationException("Changing DNS requires administrator rights. Nothing was changed.");

        // Note previous settings in the log before changing (backup note).
        var before = await ProcessRunner.PowerShellAsync(
            "Get-DnsClientServerAddress -AddressFamily IPv4 | ForEach-Object { \"$($_.InterfaceAlias): $($_.ServerAddresses -join ',')\" }",
            TimeSpan.FromMinutes(1)).ConfigureAwait(false);
        AppLog.Info("DNS before change: " + before.Combined.Replace("\n", " | "));

        var script =
            "Get-NetAdapter -Physical | Where-Object Status -eq 'Up' | ForEach-Object { " +
            $"Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses ('{primary}','{secondary}') }}";
        var r = await ProcessRunner.PowerShellAsync(script, TimeSpan.FromMinutes(2)).ConfigureAwait(false);
        if (!r.Success)
            throw new InvalidOperationException("Set-DnsClientServerAddress failed: " + TweakEngine.Trim(r.Combined));
        AppLog.Info($"DNS set to {primary}, {secondary} on active physical adapters.");
    }

    public async Task ResetDnsAsync()
    {
        if (!ElevationHelper.IsAdmin())
            throw new InvalidOperationException("Resetting DNS requires administrator rights. Nothing was changed.");
        var script =
            "Get-NetAdapter -Physical | Where-Object Status -eq 'Up' | ForEach-Object { " +
            "Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ResetServerAddresses }";
        var r = await ProcessRunner.PowerShellAsync(script, TimeSpan.FromMinutes(2)).ConfigureAwait(false);
        if (!r.Success)
            throw new InvalidOperationException("DNS reset failed: " + TweakEngine.Trim(r.Combined));
        AppLog.Info("DNS reset to automatic (DHCP) on active physical adapters.");
    }

    private static string HostsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts");

    public string ReadHosts() => File.Exists(HostsPath) ? File.ReadAllText(HostsPath) : "";

    public async Task WriteHostsAsync(string content)
    {
        if (!ElevationHelper.IsAdmin())
            throw new InvalidOperationException("Editing the HOSTS file requires administrator rights. Nothing was changed.");
        // Timestamped backup copy before every write.
        var backup = Path.Combine(AppPaths.BackupDir, $"hosts-{DateTime.Now:yyyyMMdd-HHmmss}.bak");
        if (File.Exists(HostsPath)) File.Copy(HostsPath, backup, overwrite: false);
        await File.WriteAllTextAsync(HostsPath, content).ConfigureAwait(false);
        AppLog.Info($"HOSTS written; backup at {backup}");
    }

    public async Task<PingStats> PingAsync(string host, int count = 10, CancellationToken ct = default)
    {
        var times = new List<long>();
        using var ping = new Ping();
        for (var i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var reply = await ping.SendPingAsync(host, 2000).ConfigureAwait(false);
                if (reply.Status == IPStatus.Success) times.Add(reply.RoundtripTime);
            }
            catch { /* unreachable counts as loss, reported honestly */ }
            if (i < count - 1) await Task.Delay(120, ct).ConfigureAwait(false);
        }
        var loss = count == 0 ? 100.0 : 100.0 * (count - times.Count) / count;
        double? avg = times.Count > 0 ? times.Average() : null;
        double? jitter = null;
        if (times.Count > 1)
        {
            var diffs = new List<double>();
            for (var i = 1; i < times.Count; i++) diffs.Add(Math.Abs(times[i] - times[i - 1]));
            jitter = diffs.Average();
        }
        return new PingStats(host, avg, jitter, loss, count, times.Count);
    }
}
