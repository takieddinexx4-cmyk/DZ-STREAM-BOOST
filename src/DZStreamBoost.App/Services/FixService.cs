using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Services;

/// <summary>One-click repair actions. Each is logged; admin-gated ones refuse honestly without elevation.</summary>
public sealed class FixService : IFixService
{
    public IReadOnlyList<FixAction> Actions { get; } = new[]
    {
        new FixAction("sfc", "System File Checker (SFC)", "Scans and repairs protected Windows files (sfc /scannow).", true, false),
        new FixAction("dism", "DISM RestoreHealth", "Repairs the Windows component store (DISM /RestoreHealth).", true, false),
        new FixAction("wu-repair", "Windows Update repair", "Stops update services and renames SoftwareDistribution (kept as backup), then restarts services.", true, false),
        new FixAction("winget-repair", "winget repair/reset", "Resets winget sources and settings (winget source reset --force).", false, false),
        new FixAction("network-reset", "Network reset", "Resets Winsock and TCP/IP stack. Requires restart; VPN/filter drivers may need reinstall.", true, true),
        new FixAction("dns-flush", "Flush DNS cache", "Clears the DNS resolver cache (ipconfig /flushdns).", false, false),
        new FixAction("time-sync", "Time sync", "Forces Windows Time resync (w32tm /resync).", true, false),
        new FixAction("icon-cache", "Icon cache rebuild", "Deletes the icon cache database and restarts Explorer.", false, false),
        new FixAction("store-reset", "Microsoft Store reset", "Resets the Store cache (wsreset).", false, false),
    };

    public async Task<string> RunAsync(FixAction action, IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        if (action.RequiresAdmin && !ElevationHelper.IsAdmin())
            return $"'{action.TitleEn}' requires administrator rights. Restart DZ STREAM BOOST as administrator; nothing was run.";
        AppLog.Info($"Fix started: {action.Id}");
        progress?.Report($"Running {action.TitleEn}…");
        try
        {
            var output = action.Id switch
            {
                "sfc" => await Run("sfc.exe", new[] { "/scannow" }, 60, progress, ct).ConfigureAwait(false),
                "dism" => await Run("DISM.exe", new[] { "/Online", "/Cleanup-Image", "/RestoreHealth" }, 60, progress, ct).ConfigureAwait(false),
                "wu-repair" => await WindowsUpdateRepairAsync(progress, ct).ConfigureAwait(false),
                "winget-repair" => await Run("winget.exe", new[] { "source", "reset", "--force" }, 5, progress, ct).ConfigureAwait(false),
                "network-reset" => await NetworkResetAsync(progress, ct).ConfigureAwait(false),
                "dns-flush" => await Run("ipconfig.exe", new[] { "/flushdns" }, 1, progress, ct).ConfigureAwait(false),
                "time-sync" => await Run("w32tm.exe", new[] { "/resync", "/force" }, 2, progress, ct).ConfigureAwait(false),
                "icon-cache" => await IconCacheAsync(progress, ct).ConfigureAwait(false),
                "store-reset" => await Run("wsreset.exe", Array.Empty<string>(), 5, progress, ct).ConfigureAwait(false),
                _ => $"Unknown fix action '{action.Id}'.",
            };
            AppLog.Info($"Fix finished: {action.Id}");
            return output;
        }
        catch (Exception ex)
        {
            AppLog.Error($"Fix {action.Id} failed: {ex.Message}");
            return $"'{action.TitleEn}' failed: {ex.Message}";
        }
    }

    private static async Task<string> Run(string exe, string[] args, int timeoutMinutes,
        IProgress<string>? progress, CancellationToken ct)
    {
        var r = await ProcessRunner.RunAsync(exe, args, TimeSpan.FromMinutes(timeoutMinutes), progress, ct)
            .ConfigureAwait(false);
        return $"{exe} {string.Join(' ', args)} finished with exit code {r.ExitCode}" +
               (r.TimedOut ? " (timed out)" : "") + ":\n" + r.Combined;
    }

    private static async Task<string> WindowsUpdateRepairAsync(IProgress<string>? progress, CancellationToken ct)
    {
        var log = new List<string>();
        foreach (var svc in new[] { "wuauserv", "bits", "cryptsvc" })
            log.Add(await Run("net.exe", new[] { "stop", svc }, 2, progress, ct).ConfigureAwait(false));

        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var sd = Path.Combine(windows, "SoftwareDistribution");
        var backup = Path.Combine(windows, $"SoftwareDistribution.dz-backup-{DateTime.Now:yyyyMMdd-HHmmss}");
        if (Directory.Exists(sd))
        {
            Directory.Move(sd, backup); // renamed, never deleted — full backup
            log.Add($"SoftwareDistribution renamed to backup: {backup}");
            AppLog.Info($"WU repair backup: {backup}");
        }
        foreach (var svc in new[] { "cryptsvc", "bits", "wuauserv" })
            log.Add(await Run("net.exe", new[] { "start", svc }, 2, progress, ct).ConfigureAwait(false));
        return string.Join("\n", log);
    }

    private static async Task<string> NetworkResetAsync(IProgress<string>? progress, CancellationToken ct)
    {
        var a = await Run("netsh.exe", new[] { "winsock", "reset" }, 2, progress, ct).ConfigureAwait(false);
        var b = await Run("netsh.exe", new[] { "int", "ip", "reset" }, 2, progress, ct).ConfigureAwait(false);
        return a + "\n" + b + "\nRestart Windows to finish the network reset.";
    }

    private static async Task<string> IconCacheAsync(IProgress<string>? progress, CancellationToken ct)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var cache = Path.Combine(local, @"Microsoft\Windows\Explorer");
        var deleted = 0;
        if (Directory.Exists(cache))
            foreach (var file in Directory.EnumerateFiles(cache, "iconcache*.db"))
            {
                try { File.Delete(file); deleted++; } catch { /* in use; Explorer restart below helps */ }
            }
        progress?.Report($"Deleted {deleted} icon cache file(s); restarting Explorer…");
        await Run("taskkill.exe", new[] { "/f", "/im", "explorer.exe" }, 1, progress, ct).ConfigureAwait(false);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe")
            { UseShellExecute = true });
        return $"Icon cache rebuild: {deleted} file(s) deleted, Explorer restarted.";
    }
}
