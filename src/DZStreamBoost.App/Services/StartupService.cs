using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DZStreamBoost.Core;
using Microsoft.Win32;

namespace DZStreamBoost.App.Services;

/// <summary>
/// Startup entries (Run keys + Startup folders) with reversible disable:
/// registry entries move to a DZ backup key, folder shortcuts get a .disabled suffix.
/// Nothing is deleted. Curated services list with real start modes.
/// </summary>
public sealed class StartupService : IStartupService
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string BackupRunPath = @"Software\DZStreamBoost\DisabledStartup";

    public IReadOnlyList<StartupEntry> ListStartup()
    {
        var list = new List<StartupEntry>();
        foreach (var (hive, label) in new[] { (Registry.CurrentUser, "HKCU"), (Registry.LocalMachine, "HKLM") })
        {
            using var key = hive.OpenSubKey(RunPath);
            if (key is not null)
                foreach (var name in key.GetValueNames())
                    list.Add(new StartupEntry(name, key.GetValue(name)?.ToString() ?? "",
                        $"{label} Run", Enabled: true));
            using var backup = hive.OpenSubKey(BackupRunPath);
            if (backup is not null)
                foreach (var name in backup.GetValueNames())
                    list.Add(new StartupEntry(name, backup.GetValue(name)?.ToString() ?? "",
                        $"{label} Run", Enabled: false));
        }
        foreach (var (folder, label) in StartupFolders())
        {
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.EnumerateFiles(folder))
            {
                var disabled = file.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                list.Add(new StartupEntry(Path.GetFileNameWithoutExtension(
                        disabled ? file[..^".disabled".Length] : file),
                    file, label, Enabled: !disabled));
            }
        }
        return list.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public Task SetStartupEnabledAsync(StartupEntry entry, bool enabled)
    {
        if (entry.Location.EndsWith("Run", StringComparison.Ordinal))
        {
            var hive = entry.Location.StartsWith("HKLM", StringComparison.Ordinal)
                ? Registry.LocalMachine : Registry.CurrentUser;
            if (hive == Registry.LocalMachine && !ElevationHelper.IsAdmin())
                throw new InvalidOperationException(
                    "Changing HKLM startup entries requires administrator rights. Nothing was changed.");
            using var run = hive.CreateSubKey(RunPath, true);
            using var backup = hive.CreateSubKey(BackupRunPath, true);
            if (enabled)
            {
                var cmd = backup.GetValue(entry.Name)?.ToString() ?? entry.Command;
                run.SetValue(entry.Name, cmd);
                backup.DeleteValue(entry.Name, throwOnMissingValue: false);
            }
            else
            {
                var cmd = run.GetValue(entry.Name)?.ToString() ?? entry.Command;
                backup.SetValue(entry.Name, cmd); // moved, never deleted — fully reversible
                run.DeleteValue(entry.Name, throwOnMissingValue: false);
            }
            AppLog.Info($"Startup '{entry.Name}' {(enabled ? "enabled" : "disabled (moved to DZ backup key)")}");
            return Task.CompletedTask;
        }

        // Startup folder shortcut: rename with .disabled suffix (reversible).
        var path = entry.Command;
        if (enabled && path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
            File.Move(path, path[..^".disabled".Length]);
        else if (!enabled && File.Exists(path) &&
                 !path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
            File.Move(path, path + ".disabled");
        AppLog.Info($"Startup folder '{entry.Name}' {(enabled ? "enabled" : "disabled")}");
        return Task.CompletedTask;
    }

    private static IEnumerable<(string Folder, string Label)> StartupFolders()
    {
        yield return (Environment.GetFolderPath(Environment.SpecialFolder.Startup), "User Startup folder");
        yield return (Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "All-users Startup folder");
    }

    private static readonly (string Name, string Display)[] Curated =
    {
        ("DiagTrack", "Connected User Experiences and Telemetry"),
        ("dmwappushservice", "WAP Push Message Routing"),
        ("SysMain", "SysMain (Superfetch)"),
        ("WSearch", "Windows Search"),
        ("Fax", "Fax"),
        ("RemoteRegistry", "Remote Registry"),
        ("XboxGipSvc", "Xbox Accessory Management"),
        ("XblGameSave", "Xbox Live Game Save"),
        ("MapsBroker", "Downloaded Maps Manager"),
        ("RetailDemo", "Retail Demo Service"),
        ("WalletService", "Wallet Service"),
        ("PhoneSvc", "Phone Service"),
        ("Spooler", "Print Spooler"),
        ("WMPNetworkSvc", "Windows Media Player Network Sharing"),
        ("lfsvc", "Geolocation Service"),
        ("WerSvc", "Windows Error Reporting"),
        ("DoSvc", "Delivery Optimization"),
        ("BITS", "Background Intelligent Transfer Service"),
        ("wuauserv", "Windows Update"),
        ("W32Time", "Windows Time"),
    };

    public IReadOnlyList<ServiceEntry> ListCuratedServices()
    {
        var list = new List<ServiceEntry>();
        foreach (var (name, display) in Curated)
        {
            var mode = TweakEngine.ReadServiceStartMode(name);
            if (mode is null) continue; // service not present on this system
            list.Add(new ServiceEntry(name, display, mode, ReadServiceStatus(name)));
        }
        return list;
    }

    private static string ReadServiceStatus(string name)
    {
        try
        {
            var r = ProcessRunner.RunAsync("sc.exe", new[] { "query", name },
                TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
            if (r.StdOut.Contains("RUNNING", StringComparison.OrdinalIgnoreCase)) return "Running";
            if (r.StdOut.Contains("STOPPED", StringComparison.OrdinalIgnoreCase)) return "Stopped";
            return "Unknown";
        }
        catch { return "Unknown"; }
    }

    public async Task SetServiceStartModeAsync(string serviceName, string startMode)
    {
        if (!ElevationHelper.IsAdmin())
            throw new InvalidOperationException(
                "Changing service start modes requires administrator rights. Nothing was changed.");
        var err = await TweakEngine.SetServiceStartModeAsync(serviceName, startMode, default)
            .ConfigureAwait(false);
        if (err is not null) throw new InvalidOperationException(err);
        AppLog.Info($"Service {serviceName} start mode -> {startMode}");
    }
}
