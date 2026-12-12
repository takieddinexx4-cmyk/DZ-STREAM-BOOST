using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using DZStreamBoost.Core;
using Microsoft.Win32;

namespace DZStreamBoost.App.Services;

/// <summary>
/// Real tweak engine. Safety contract (non-negotiable, no skip option):
/// 1) elevation check, 2) Windows restore point, 3) JSON backup of original values,
/// only then 4) apply + verify. If the restore point cannot be created (and no recent
/// DZ point exists), NOTHING is changed and the reason is explained.
/// </summary>
public sealed partial class TweakEngine : ITweakEngine
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    internal const string AvPromptFlag = "[AV_PROMPT_NEEDED]";

    // ---------- state reading (real values, never assumed) ----------

    public async Task<TweakState> GetStateAsync(TweakDefinition tweak, CancellationToken ct = default)
    {
        try
        {
            var results = new List<TweakState>();
            foreach (var op in tweak.Operations)
                results.Add(await GetOperationStateAsync(op, ct).ConfigureAwait(false));
            if (results.Count == 0) return TweakState.Unknown;
            if (results.All(r => r == TweakState.Applied)) return TweakState.Applied;
            if (results.All(r => r == TweakState.NotApplied)) return TweakState.NotApplied;
            if (results.Any(r => r == TweakState.Unsupported)) return TweakState.Unsupported;
            return TweakState.Unknown; // mixed / partially readable — say so honestly
        }
        catch (Exception ex) { AppLog.Warn($"GetState {tweak.Id}: {ex.Message}"); return TweakState.Unknown; }
    }

    private async Task<TweakState> GetOperationStateAsync(TweakOperation op, CancellationToken ct)
    {
        switch (op.Kind)
        {
            case "Registry":
            {
                using var key = OpenKey(op.Hive, op.Path, writable: false);
                var current = key?.GetValue(op.Name);
                if (current is null)
                    return op.AppliedValue is null ? TweakState.Applied : TweakState.NotApplied;
                return ValuesEqual(current, op.AppliedValue) ? TweakState.Applied : TweakState.NotApplied;
            }
            case "Service":
            {
                var mode = ReadServiceStartMode(op.ServiceName);
                if (mode is null) return TweakState.Unsupported;
                return string.Equals(mode, NormalizeStartMode(op.AppliedStartMode), StringComparison.OrdinalIgnoreCase)
                    ? TweakState.Applied : TweakState.NotApplied;
            }
            case "PowerScheme":
            {
                var active = await GetActivePowerSchemeAsync(ct).ConfigureAwait(false);
                if (active is null) return TweakState.Unknown;
                return string.Equals(active, op.SchemeGuid, StringComparison.OrdinalIgnoreCase)
                    ? TweakState.Applied : TweakState.NotApplied;
            }
            case "Special":
                return await GetSpecialStateAsync(op.SpecialId, ct).ConfigureAwait(false);
            default:
                return TweakState.Unknown;
        }
    }

    // ---------- apply / revert ----------

    public async Task<ApplyResult> ApplyAsync(IReadOnlyList<TweakDefinition> tweaks, bool revert,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        if (tweaks.Count == 0)
        {
            AppLog.Warn("APPLY|SKIPPED|No tweaks selected.");
            return new ApplyResult(false, "No tweaks selected.", null, Array.Empty<string>());
        }

        var build = Environment.OSVersion.Version.Build;
        var unsupported = tweaks.Where(t => !t.IsSupportedOnBuild(build)).ToList();
        if (unsupported.Count > 0)
        {
            var reason = $"Not supported on Windows build {build}: {string.Join(", ", unsupported.Select(t => t.Id))}. Nothing was changed.";
            AppLog.Error($"APPLY|BLOCKED|{reason}");
            return new ApplyResult(false, reason, null, Array.Empty<string>());
        }

        // The safety contract requires a Windows restore point before every change.
        // Check elevation before attempting it so HKCU-only tweaks do not fail later
        // with a confusing Checkpoint-Computer error.
        if (!ElevationHelper.IsAdmin())
        {
            const string reason = "Administrator rights are required to create the mandatory Windows restore point and backup before changes. Restart DZ STREAM BOOST as administrator; nothing was changed.";
            AppLog.Error("APPLY|BLOCKED|" + reason);
            return new ApplyResult(false, reason, null, Array.Empty<string>());
        }

        // MANDATORY restore point — no skip.
        progress?.Report("Creating Windows restore point (mandatory)…");
        var (rpOk, rpNote) = await EnsureRestorePointAsync(progress, ct).ConfigureAwait(false);
        if (!rpOk)
        {
            AppLog.Error("APPLY|BLOCKED|Restore point failed|" + rpNote);
            return new ApplyResult(false,
                "STOPPED: the mandatory restore point could not be created, so no changes were made. " + rpNote,
                null, Array.Empty<string>());
        }

        // MANDATORY backup of originals BEFORE any change.
        var record = new BackupRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            CreatedUtc = DateTime.UtcNow,
            Description = (revert ? "Revert: " : "Apply: ") + string.Join(", ", tweaks.Select(t => t.Id)),
            TweakIds = tweaks.Select(t => t.Id).ToList(),
            WasRevert = revert,
            Entries = tweaks.SelectMany(t => t.Operations.Select(op => CaptureOriginal(t.Id, op))).ToList(),
        };
        var backupPath = Path.Combine(AppPaths.BackupDir, $"backup-{record.CreatedUtc:yyyyMMdd-HHmmss}-{record.Id[..8]}.json");
        try { await File.WriteAllTextAsync(backupPath, JsonSerializer.Serialize(record, Json), ct).ConfigureAwait(false); }
        catch (Exception ex)
        {
            AppLog.Error($"APPLY|BLOCKED|Backup write failed|{ex}");
            return new ApplyResult(false,
                $"STOPPED: the mandatory backup could not be written ({ex.Message}), so no changes were made.",
                null, Array.Empty<string>());
        }
        AppLog.Info($"Backup written: {backupPath} ({record.Entries.Count} entries). {rpNote}");

        var errors = new List<string>();
        var avConflict = false;
        foreach (var tweak in tweaks)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"{(revert ? "Reverting" : "Applying")} {tweak.Id}…");
            foreach (var op in tweak.Operations)
            {
                try
                {
                    var err = await ApplyOperationAsync(op, revert, progress, ct).ConfigureAwait(false);
                    if (err is not null)
                    {
                        errors.Add($"{tweak.Id}: {err}");
                        avConflict |= LooksLikeAvBlock(err);
                        AppLog.Error($"OPERATION|FAILED|{(revert ? "REVERT" : "APPLY")}|{tweak.Id}|{op.Kind}|{op.SpecialId ?? op.Name ?? op.ServiceName ?? op.Path ?? "(unknown)"}|{err}");
                    }
                    else
                    {
                        AppLog.Info($"OPERATION|SUCCESS|{(revert ? "REVERT" : "APPLY")}|{tweak.Id}|{op.Kind}|{op.SpecialId ?? op.Name ?? op.ServiceName ?? op.Path ?? "(unknown)"}");
                    }
                }
                catch (UnauthorizedAccessException ex)
                {
                    errors.Add($"{tweak.Id}: access denied ({ex.Message})");
                    avConflict = true;
                    AppLog.Error($"OPERATION|FAILED|{(revert ? "REVERT" : "APPLY")}|{tweak.Id}|{op.Kind}|ACCESS_DENIED|{ex.Message}");
                }
                catch (Exception ex)
                {
                    errors.Add($"{tweak.Id}: {ex.Message}");
                    avConflict |= LooksLikeAvBlock(ex.Message);
                    AppLog.Error($"OPERATION|FAILED|{(revert ? "REVERT" : "APPLY")}|{tweak.Id}|{op.Kind}|EXCEPTION|{ex}");
                }
            }
            // Verify by re-reading real state.
            var state = await GetStateAsync(tweak, ct).ConfigureAwait(false);
            var expected = revert ? TweakState.NotApplied : TweakState.Applied;
            if (state != expected)
            {
                var verificationError = $"{tweak.Id}: verification read back '{state}' instead of '{expected}'.";
                errors.Add(verificationError);
                AppLog.Error($"VERIFICATION|FAILED|{tweak.Id}|expected={expected}|actual={state}");
            }
            else
            {
                AppLog.Info($"VERIFICATION|SUCCESS|{tweak.Id}|state={state}");
            }
        }

        var needsReboot = tweaks.Any(t => t.RequiresReboot);
        var ok = errors.Count == 0;
        var message = ok
            ? $"{(revert ? "Reverted" : "Applied")} {tweaks.Count} tweak(s). {rpNote}" +
              (needsReboot ? " A restart is required for full effect." : "")
            : $"Finished with {errors.Count} problem(s). Backup kept at {backupPath}. {rpNote}";
        if (avConflict)
            message += $" {AvPromptFlag} Access was denied — your antivirus (e.g. Windows Defender Tamper Protection) " +
                       "may be blocking changes. The app will ask before suggesting you temporarily disable it; " +
                       "never disable protection silently, and re-enable it afterwards.";
        return new ApplyResult(ok, message, backupPath, errors);
    }

    public async Task<ApplyResult> UndoLastAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var latest = ListBackupFiles().FirstOrDefault();
        if (latest is null)
        {
            AppLog.Warn("UNDO|BLOCKED|No backup found.");
            return new ApplyResult(false, "No backup found — there is nothing to undo.", null, Array.Empty<string>());
        }

        BackupRecord? record;
        try { record = JsonSerializer.Deserialize<BackupRecord>(await File.ReadAllTextAsync(latest, ct).ConfigureAwait(false)); }
        catch (Exception ex)
        {
            AppLog.Error($"UNDO|BLOCKED|Backup file unreadable|{ex}");
            return new ApplyResult(false, $"Backup file is unreadable: {ex.Message}", latest, Array.Empty<string>());
        }
        if (record is null)
        {
            AppLog.Error("UNDO|BLOCKED|Backup file is empty.");
            return new ApplyResult(false, "Backup file is empty.", latest, Array.Empty<string>());
        }

        if (!ElevationHelper.IsAdmin())
        {
            AppLog.Error("UNDO|BLOCKED|Administrator rights required.");
            return new ApplyResult(false, "Administrator rights are required to undo. Nothing was changed.", latest, Array.Empty<string>());
        }

        progress?.Report("Creating Windows restore point before undo (mandatory)…");
        var (rpOk, rpNote) = await EnsureRestorePointAsync(progress, ct).ConfigureAwait(false);
        if (!rpOk)
        {
            AppLog.Error("UNDO|BLOCKED|Restore point failed|" + rpNote);
            return new ApplyResult(false, "STOPPED: mandatory restore point failed, undo not performed. " + rpNote, latest, Array.Empty<string>());
        }

        var errors = new List<string>();
        foreach (var entry in record.Entries)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report($"Restoring {entry.Target}…");
            try
            {
                var err = await RestoreEntryAsync(entry, progress, ct).ConfigureAwait(false);
                if (err is not null)
                {
                    errors.Add($"{entry.TweakId}: {err}");
                    AppLog.Error($"OPERATION|FAILED|UNDO|{entry.TweakId}|{entry.Kind}|{entry.Target}|{err}");
                }
                else AppLog.Info($"OPERATION|SUCCESS|UNDO|{entry.TweakId}|{entry.Kind}|{entry.Target}");
            }
            catch (Exception ex)
            {
                errors.Add($"{entry.TweakId}: {ex.Message}");
                AppLog.Error($"OPERATION|FAILED|UNDO|{entry.TweakId}|{entry.Kind}|{entry.Target}|{ex}");
            }
        }
        AppLog.Info($"Undo of {latest}: {errors.Count} error(s).");
        return new ApplyResult(errors.Count == 0,
            errors.Count == 0
                ? $"Undo handlers completed for '{record.Description}'. Registry/service/power values are restored from captured originals; special operations may have documented limits (for example, removed Store apps may need reinstalling). {rpNote}"
                : $"Undo finished with {errors.Count} problem(s). {rpNote}",
            latest, errors);
    }

    public IReadOnlyList<BackupInfo> ListBackups()
    {
        var list = new List<BackupInfo>();
        foreach (var file in ListBackupFiles())
        {
            try
            {
                var r = JsonSerializer.Deserialize<BackupRecord>(File.ReadAllText(file));
                if (r is not null)
                    list.Add(new BackupInfo(r.Id, r.CreatedUtc, r.Description, file, r.TweakIds.Count));
            }
            catch { /* skip corrupt backup files, never crash listing */ }
        }
        return list;
    }

    private static IEnumerable<string> ListBackupFiles() =>
        Directory.Exists(AppPaths.BackupDir)
            ? Directory.EnumerateFiles(AppPaths.BackupDir, "backup-*.json")
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
            : Enumerable.Empty<string>();

    // ---------- restore point (mandatory) ----------

    internal async Task<(bool Ok, string Note)> EnsureRestorePointAsync(IProgress<string>? progress, CancellationToken ct)
    {
        if (!ElevationHelper.IsAdmin())
            return (false, "Restore points require administrator rights.");

        // Enable System Restore on C: if needed (no-op when already enabled).
        await ProcessRunner.PowerShellAsync(
            "try { Enable-ComputerRestore -Drive 'C:\\' -ErrorAction Stop } catch { }",
            TimeSpan.FromMinutes(2), progress, ct).ConfigureAwait(false);

        var desc = $"DZ STREAM BOOST {DateTime.Now:yyyy-MM-dd HH:mm}";
        var create = await ProcessRunner.PowerShellAsync(
            $"Checkpoint-Computer -Description '{desc}' -RestorePointType 'MODIFY_SETTINGS'",
            TimeSpan.FromMinutes(5), progress, ct).ConfigureAwait(false);
        if (create.Success)
            return (true, $"Restore point '{desc}' created.");

        // Windows allows one restore point per 24h by default. If a recent DZ point
        // already exists, that mandatory safety net is in place — note it honestly.
        var check = await ProcessRunner.PowerShellAsync(
            "Get-ComputerRestorePoint | Where-Object { $_.Description -like 'DZ STREAM BOOST*' } | " +
            "Sort-Object SequenceNumber -Descending | Select-Object -First 1 | " +
            "ForEach-Object { $_.CreationTime }",
            TimeSpan.FromMinutes(2), null, ct).ConfigureAwait(false);
        if (DateTime.TryParse(check.StdOut.Trim(), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal, out var created) &&
            DateTime.Now - created < TimeSpan.FromHours(24))
            return (true, $"A DZ restore point from {created:yyyy-MM-dd HH:mm} already exists " +
                          "(Windows limits restore points to one per 24 hours), so it is used as the safety net.");

        AppLog.Error($"Restore point failed: {create.Combined}");
        return (false, "Checkpoint-Computer failed: " + Trim(create.Combined) +
                       " Check that System Restore is enabled for drive C: and that enough disk space is free.");
    }

    // ---------- operation apply / capture / restore ----------

    private BackupEntry CaptureOriginal(string tweakId, TweakOperation op)
    {
        switch (op.Kind)
        {
            case "Registry":
            {
                using var key = OpenKey(op.Hive, op.Path, writable: false);
                var value = key?.GetValue(op.Name);
                return new BackupEntry
                {
                    TweakId = tweakId, Kind = op.Kind,
                    Target = $@"{op.Hive}\{op.Path}\{op.Name}",
                    OriginalValue = value is null ? null : FormatValue(value),
                    Existed = value is not null,
                };
            }
            case "Service":
            {
                var mode = ReadServiceStartMode(op.ServiceName);
                return new BackupEntry
                {
                    TweakId = tweakId, Kind = op.Kind, Target = op.ServiceName ?? "",
                    OriginalValue = mode, Existed = mode is not null,
                };
            }
            case "PowerScheme":
                return new BackupEntry
                {
                    TweakId = tweakId, Kind = op.Kind, Target = "ActivePowerScheme",
                    OriginalValue = GetActivePowerSchemeAsync(default).GetAwaiter().GetResult(),
                    Existed = true,
                };
            default: // Special: record intent; exact undo may be limited (documented per handler)
                return new BackupEntry
                {
                    TweakId = tweakId, Kind = op.Kind, Target = op.SpecialId ?? "",
                    OriginalValue = null, Existed = true,
                };
        }
    }

    private async Task<string?> ApplyOperationAsync(TweakOperation op, bool revert,
        IProgress<string>? progress, CancellationToken ct)
    {
        switch (op.Kind)
        {
            case "Registry":
            {
                var raw = revert ? op.RevertedValue : op.AppliedValue;
                using var key = OpenKey(op.Hive, op.Path, writable: true, create: true);
                if (key is null) return $"cannot open registry key {op.Hive}\\{op.Path}";
                if (raw is null) key.DeleteValue(op.Name ?? "", throwOnMissingValue: false);
                else key.SetValue(op.Name, ConvertValue(raw, op.ValueKind), ParseKind(op.ValueKind));
                return null;
            }
            case "Service":
                return await SetServiceStartModeAsync(op.ServiceName,
                    revert ? op.RevertedStartMode : op.AppliedStartMode, ct).ConfigureAwait(false);
            case "PowerScheme":
            {
                var guid = revert ? (op.RevertedValue ?? BalancedScheme) : op.SchemeGuid;
                if (string.IsNullOrWhiteSpace(guid)) return "missing power scheme GUID";
                var r = await ProcessRunner.RunAsync("powercfg.exe", new[] { "/setactive", guid },
                    TimeSpan.FromSeconds(30), progress, ct).ConfigureAwait(false);
                return r.Success ? null : $"powercfg /setactive failed: {Trim(r.Combined)}";
            }
            case "Special":
                return await ApplySpecialAsync(op.SpecialId, revert, progress, ct).ConfigureAwait(false);
            default:
                return $"unknown operation kind '{op.Kind}'";
        }
    }

    private async Task<string?> RestoreEntryAsync(BackupEntry entry, IProgress<string>? progress, CancellationToken ct)
    {
        switch (entry.Kind)
        {
            case "Registry":
            {
                var parts = entry.Target.Split('\\', 3);
                if (parts.Length < 3) return $"bad backup target '{entry.Target}'";
                var name = parts[2][(parts[2].LastIndexOf('\\') + 1)..];
                var path = parts[2][..parts[2].LastIndexOf('\\')];
                using var key = OpenKey(parts[0], path, writable: true, create: true);
                if (key is null) return $"cannot open {parts[0]}\\{path}";
                if (!entry.Existed || entry.OriginalValue is null)
                    key.DeleteValue(name, throwOnMissingValue: false);
                else
                {
                    var (kind, raw) = UnformatValue(entry.OriginalValue);
                    key.SetValue(name, ConvertValue(raw, kind), ParseKind(kind));
                }
                return null;
            }
            case "Service":
                return entry.OriginalValue is null ? null
                    : await SetServiceStartModeAsync(entry.Target, entry.OriginalValue, ct).ConfigureAwait(false);
            case "PowerScheme":
            {
                if (string.IsNullOrWhiteSpace(entry.OriginalValue)) return null;
                var r = await ProcessRunner.RunAsync("powercfg.exe",
                    new[] { "/setactive", entry.OriginalValue }, TimeSpan.FromSeconds(30), progress, ct).ConfigureAwait(false);
                return r.Success ? null : $"powercfg restore failed: {Trim(r.Combined)}";
            }
            case "Special":
                return await ApplySpecialAsync(entry.Target, revert: true, progress, ct).ConfigureAwait(false);
            default:
                return $"unknown backup kind '{entry.Kind}'";
        }
    }

    // ---------- helpers ----------

    internal const string BalancedScheme = "381b4222-f694-41f0-9685-ff5bb260df2e";

    internal static RegistryKey? OpenKey(string? hive, string? path, bool writable, bool create = false)
    {
        var root = (hive ?? "HKCU").ToUpperInvariant() switch
        {
            "HKLM" or "HKEY_LOCAL_MACHINE" => Registry.LocalMachine,
            "HKCU" or "HKEY_CURRENT_USER" => Registry.CurrentUser,
            "HKCR" or "HKEY_CLASSES_ROOT" => Registry.ClassesRoot,
            "HKU" or "HKEY_USERS" => Registry.Users,
            _ => Registry.CurrentUser,
        };
        if (string.IsNullOrWhiteSpace(path)) return root;
        return create && writable ? root.CreateSubKey(path, writable) : root.OpenSubKey(path, writable);
    }

    internal static RegistryValueKind ParseKind(string? kind) => (kind ?? "String").Trim().ToLowerInvariant() switch
    {
        "dword" => RegistryValueKind.DWord,
        "qword" => RegistryValueKind.QWord,
        "expandstring" => RegistryValueKind.ExpandString,
        "multistring" => RegistryValueKind.MultiString,
        "binary" => RegistryValueKind.Binary,
        _ => RegistryValueKind.String,
    };

    internal static object ConvertValue(string raw, string? kind) => ParseKind(kind) switch
    {
        RegistryValueKind.DWord => int.Parse(raw, CultureInfo.InvariantCulture),
        RegistryValueKind.QWord => long.Parse(raw, CultureInfo.InvariantCulture),
        RegistryValueKind.MultiString => raw.Split('\n'),
        RegistryValueKind.Binary => Convert.FromHexString(raw.Replace(" ", "").Replace("-", "")),
        _ => raw,
    };

    private static string FormatValue(object value) => value switch
    {
        int i => $"DWord:{i.ToString(CultureInfo.InvariantCulture)}",
        long l => $"QWord:{l.ToString(CultureInfo.InvariantCulture)}",
        string[] arr => "MultiString:" + string.Join("\n", arr),
        byte[] b => "Binary:" + Convert.ToHexString(b),
        _ => "String:" + value,
    };

    private static (string Kind, string Raw) UnformatValue(string formatted)
    {
        var i = formatted.IndexOf(':');
        return i > 0 ? (formatted[..i], formatted[(i + 1)..]) : ("String", formatted);
    }

    private static bool ValuesEqual(object current, string? expectedRaw)
    {
        if (expectedRaw is null) return false;
        return current switch
        {
            int i => int.TryParse(expectedRaw, out var e) && i == e,
            long l => long.TryParse(expectedRaw, out var e) && l == e,
            string s => string.Equals(s, expectedRaw, StringComparison.OrdinalIgnoreCase),
            string[] arr => string.Equals(string.Join("\n", arr), expectedRaw, StringComparison.OrdinalIgnoreCase),
            byte[] b => string.Equals(Convert.ToHexString(b),
                expectedRaw.Replace(" ", "").Replace("-", ""), StringComparison.OrdinalIgnoreCase),
            _ => string.Equals(current.ToString(), expectedRaw, StringComparison.OrdinalIgnoreCase),
        };
    }

    internal static string? ReadServiceStartMode(string? serviceName)
    {
        if (string.IsNullOrWhiteSpace(serviceName)) return null;
        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}");
        if (key?.GetValue("Start") is not int start) return null;
        var delayed = key.GetValue("DelayedAutoStart") is int d && d == 1;
        return start switch
        {
            0 => "Boot", 1 => "System",
            2 => delayed ? "AutomaticDelayedStart" : "Automatic",
            3 => "Manual", 4 => "Disabled",
            _ => "Unknown",
        };
    }

    internal static string NormalizeStartMode(string? mode) => (mode ?? "").Trim().ToLowerInvariant() switch
    {
        "auto" or "automatic" => "Automatic",
        "delayed-auto" or "automaticdelayedstart" or "delayed" => "AutomaticDelayedStart",
        "demand" or "manual" => "Manual",
        "disabled" or "disable" => "Disabled",
        _ => mode ?? "",
    };

    internal static async Task<string?> SetServiceStartModeAsync(string? serviceName, string? mode, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(serviceName) || string.IsNullOrWhiteSpace(mode))
            return "missing service name or start mode";
        var scMode = NormalizeStartMode(mode) switch
        {
            "Automatic" => "auto",
            "AutomaticDelayedStart" => "delayed-auto",
            "Manual" => "demand",
            "Disabled" => "disabled",
            _ => null,
        };
        if (scMode is null) return $"unknown start mode '{mode}'";
        // sc.exe requires a space after start= ; argument list keeps this injection-safe.
        var r = await ProcessRunner.RunAsync("sc.exe",
            new[] { "config", serviceName, "start=", scMode }, TimeSpan.FromSeconds(30), null, ct).ConfigureAwait(false);
        return r.Success ? null : $"sc config {serviceName} failed: {Trim(r.Combined)}";
    }

    internal static async Task<string?> GetActivePowerSchemeAsync(CancellationToken ct)
    {
        var r = await ProcessRunner.RunAsync("powercfg.exe", new[] { "/getactivescheme" },
            TimeSpan.FromSeconds(15), null, ct).ConfigureAwait(false);
        var m = Regex.Match(r.StdOut, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        return m.Success ? m.Value.ToLowerInvariant() : null;
    }

    internal static bool LooksLikeAvBlock(string text) =>
        text.Contains("access is denied", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("access denied", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("tamper", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("0x80070005", StringComparison.OrdinalIgnoreCase);

    internal static string Trim(string s) => s.Length <= 400 ? s.Trim() : s[..400].Trim() + "…";
}
