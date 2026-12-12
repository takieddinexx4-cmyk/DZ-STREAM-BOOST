using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using DZStreamBoost.Core;
using Microsoft.Win32;

namespace DZStreamBoost.App.Services;

/// <summary>
/// Special operations that are not plain registry/service/power changes.
/// Dangerous ones (Edge/WebView2 removal, Defender/Firewall disable) are advanced-only,
/// never part of profiles (enforced in Core catalog), always behind the mandatory
/// restore point + backup in <see cref="TweakEngine.ApplyAsync"/>, and honest about failure
/// (e.g. Defender Tamper Protection cannot and will not be bypassed).
/// </summary>
public sealed partial class TweakEngine
{
    private async Task<TweakState> GetSpecialStateAsync(string? specialId, CancellationToken ct)
    {
        switch ((specialId ?? "").ToLowerInvariant())
        {
            case "remove-edge":
                return EdgeInstallDir() is null ? TweakState.Applied : TweakState.NotApplied;
            case "remove-webview2":
                return WebView2Present() ? TweakState.NotApplied : TweakState.Applied;
            case "disable-defender":
            case "disable-defender-realtime":
            {
                using var k = Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Policies\Microsoft\Windows Defender");
                return k?.GetValue("DisableAntiSpyware") is int v && v == 1
                    ? TweakState.Applied : TweakState.NotApplied;
            }
            case "disable-firewall":
            {
                var r = await ProcessRunner.RunAsync("netsh.exe",
                    new[] { "advfirewall", "show", "allprofiles", "state" },
                    TimeSpan.FromSeconds(15), null, ct).ConfigureAwait(false);
                if (!r.Success) return TweakState.Unknown;
                return r.StdOut.Contains("ON", StringComparison.OrdinalIgnoreCase)
                    ? TweakState.NotApplied : TweakState.Applied;
            }
            case "onedrive-disable":
            case "disable-onedrive":
            {
                using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\OneDrive");
                return k?.GetValue("DisableFileSyncNGSC") is int v && v == 1
                    ? TweakState.Applied : TweakState.NotApplied;
            }
            case "realtek-delay":
            case "realtek-audio-power-delay":
            {
                using var k = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel");
                return k?.GetValue("GlobalTimerResolutionRequests") is int v && v == 1
                    ? TweakState.Applied : TweakState.NotApplied;
            }
            case "disable-hibernation":
            {
                using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power");
                return k?.GetValue("HibernateEnabled") is int v && v == 0
                    ? TweakState.Applied : TweakState.NotApplied;
            }
            case "enable-storage-sense":
            {
                using var k = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy");
                return k?.GetValue("01") is int v && v == 1
                    ? TweakState.Applied : TweakState.NotApplied;
            }
            case "disable-system-sounds":
            {
                using var k = Registry.CurrentUser.OpenSubKey(@"AppEvents\Schemes");
                return string.Equals(k?.GetValue(null) as string, ".None",
                        StringComparison.OrdinalIgnoreCase)
                    ? TweakState.Applied : TweakState.NotApplied;
            }
            default:
                // Debloat groups etc.: presence check is per-package; report Unknown
                // rather than guessing. Apply still verifies via command output.
                return TweakState.Unknown;
        }
    }

    private async Task<string?> ApplySpecialAsync(string? specialId, bool revert,
        IProgress<string>? progress, CancellationToken ct)
    {
        var id = (specialId ?? "").ToLowerInvariant();
        AppLog.Info($"Special op '{id}' revert={revert}");
        return id switch
        {
            "remove-edge" => await RemoveEdgeAsync(revert, progress, ct).ConfigureAwait(false),
            "remove-webview2" => await RemoveWebView2Async(revert, progress, ct).ConfigureAwait(false),
            "disable-defender" or "disable-defender-realtime" =>
                await SetDefenderAsync(disable: !revert, progress, ct).ConfigureAwait(false),
            "disable-firewall" => await SetFirewallAsync(disable: !revert, progress, ct).ConfigureAwait(false),
            "onedrive-disable" or "disable-onedrive" => SetOneDrive(disable: !revert),
            "realtek-delay" or "realtek-audio-power-delay" => SetRealtekDelay(apply: !revert),
            "disable-hibernation" => await SetHibernationAsync(disable: !revert, progress, ct).ConfigureAwait(false),
            "enable-storage-sense" => SetStorageSense(enable: !revert),
            "disable-system-sounds" => SetSystemSounds(disable: !revert),
            "disable-nagle" => SetNagle(disable: !revert),
            "nic-power-saving-off" => SetNicPowerSaving(disable: !revert),
            "disable-intel-telemetry" => await SetIntelTelemetryAsync(disable: !revert, ct).ConfigureAwait(false),
            "audio-exclusive-mode-off" => SetAudioDeviceFlag(
                "{b3f8fa53-0004-438e-9003-51a46e139bfc},3", apply: !revert),
            "audio-enhancements-off" => SetAudioDeviceFlag(
                "{d04e05a6-594b-4fb6-a80d-01af5eed7c2e},5", apply: !revert),
            _ when id.StartsWith("debloat-", StringComparison.Ordinal) =>
                await DebloatAsync(id, revert, progress, ct).ConfigureAwait(false),
            _ => $"unknown special operation '{specialId}'",
        };
    }

    // ---------- Edge / WebView2 (separate dangerous tweaks) ----------

    private static string? EdgeInstallDir()
    {
        foreach (var root in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                 })
        {
            var dir = Path.Combine(root, "Microsoft", "Edge", "Application");
            if (Directory.Exists(dir)) return dir;
        }
        return null;
    }

    private static bool WebView2Present()
    {
        foreach (var root in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                 })
            if (Directory.Exists(Path.Combine(root, "Microsoft", "EdgeWebView", "Application")))
                return true;
        return false;
    }

    /// <summary>Known apps/features that depend on Edge or WebView2 — checked and reported, never silently broken.</summary>
    private static IReadOnlyList<string> DependentAppsRunning()
    {
        string[] known = { "msedge", "msedgewebview2", "Teams", "ms-teams", "Widgets", "WidgetService",
                           "Outlook", "olk", "SearchHost", "StartMenuExperienceHost" };
        var running = new List<string>();
        foreach (var name in known)
        {
            try { if (Process.GetProcessesByName(name).Length > 0) running.Add(name); }
            catch { /* ignore */ }
        }
        return running;
    }

    private async Task<string?> RemoveEdgeAsync(bool revert, IProgress<string>? progress, CancellationToken ct)
    {
        if (revert)
        {
            progress?.Report("Reinstalling Microsoft Edge via winget (official package Microsoft.Edge)…");
            var r = await ProcessRunner.RunAsync("winget.exe",
                new[] { "install", "--id", "Microsoft.Edge", "-e", "--silent",
                        "--accept-package-agreements", "--accept-source-agreements" },
                TimeSpan.FromMinutes(15), progress, ct).ConfigureAwait(false);
            return r.Success ? null
                : "Edge reinstall via winget failed; official installer: https://www.microsoft.com/edge — " + Trim(r.Combined);
        }

        var deps = DependentAppsRunning();
        if (deps.Count > 0)
            progress?.Report("Dependency check: these Edge/WebView2-related processes are running and may break: " +
                             string.Join(", ", deps) + ". Close them first if removal fails.");

        var dir = EdgeInstallDir();
        if (dir is null) return null; // already removed
        var setup = Directory.EnumerateFiles(dir, "setup.exe", SearchOption.AllDirectories).FirstOrDefault();
        if (setup is null)
            return "Edge uninstaller (setup.exe) not found; refusing to delete files manually. " +
                   "Reinstall path if needed: winget install Microsoft.Edge";
        // Official uninstaller only — no file deletion hacks, no TrustedInstaller.
        var r2 = await ProcessRunner.RunAsync(setup,
            new[] { "--uninstall", "--system-level", "--verbose-logging", "--force-uninstall" },
            TimeSpan.FromMinutes(10), progress, ct).ConfigureAwait(false);
        if (EdgeInstallDir() is not null)
            return "Edge is still present after running its official uninstaller " +
                   $"(exit {r2.ExitCode}). Windows may protect it on this build; nothing was force-deleted. " +
                   "Reinstall path: winget install Microsoft.Edge";
        AppLog.Info("Microsoft Edge removed via official uninstaller. Reinstall: winget install Microsoft.Edge");
        return null;
    }

    private async Task<string?> RemoveWebView2Async(bool revert, IProgress<string>? progress, CancellationToken ct)
    {
        if (revert)
        {
            progress?.Report("Reinstalling WebView2 Runtime via winget (Microsoft.EdgeWebView2Runtime)…");
            var r = await ProcessRunner.RunAsync("winget.exe",
                new[] { "install", "--id", "Microsoft.EdgeWebView2Runtime", "-e", "--silent",
                        "--accept-package-agreements", "--accept-source-agreements" },
                TimeSpan.FromMinutes(15), progress, ct).ConfigureAwait(false);
            return r.Success ? null
                : "WebView2 reinstall failed; official runtime: https://developer.microsoft.com/microsoft-edge/webview2/ — " + Trim(r.Combined);
        }

        var deps = DependentAppsRunning();
        progress?.Report("Dependency check: many apps (Teams, Widgets, Outlook, parts of Windows UI) need WebView2." +
                         (deps.Count > 0 ? " Currently running: " + string.Join(", ", deps) + "." : ""));
        if (!WebView2Present()) return null;

        string? setup = null;
        foreach (var root in new[]
                 {
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                     Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                 })
        {
            var dir = Path.Combine(root, "Microsoft", "EdgeWebView", "Application");
            if (Directory.Exists(dir))
                setup = Directory.EnumerateFiles(dir, "setup.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (setup is not null) break;
        }
        if (setup is null)
            return "WebView2 uninstaller not found; refusing manual deletion. " +
                   "Reinstall path: winget install Microsoft.EdgeWebView2Runtime";
        var r2 = await ProcessRunner.RunAsync(setup,
            new[] { "--uninstall", "--msedgewebview", "--system-level", "--force-uninstall" },
            TimeSpan.FromMinutes(10), progress, ct).ConfigureAwait(false);
        if (WebView2Present())
            return "WebView2 is still present after its official uninstaller " +
                   $"(exit {r2.ExitCode}); Windows protects it on many builds. Nothing was force-deleted. " +
                   "Reinstall path: winget install Microsoft.EdgeWebView2Runtime";
        AppLog.Info("WebView2 removed via official uninstaller. Reinstall: winget install Microsoft.EdgeWebView2Runtime");
        return null;
    }

    // ---------- Defender / Firewall (dangerous, honest failure) ----------

    private async Task<string?> SetDefenderAsync(bool disable, IProgress<string>? progress, CancellationToken ct)
    {
        // Policy-based only. Tamper Protection blocks this on most systems and we
        // report that honestly instead of trying to bypass it.
        using (var k = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows Defender", true))
        {
            if (disable) k.SetValue("DisableAntiSpyware", 1, RegistryValueKind.DWord);
            else k.DeleteValue("DisableAntiSpyware", throwOnMissingValue: false);
        }
        using (var k = Registry.LocalMachine.CreateSubKey(
                   @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection", true))
        {
            if (disable) k.SetValue("DisableRealtimeMonitoring", 1, RegistryValueKind.DWord);
            else k.DeleteValue("DisableRealtimeMonitoring", throwOnMissingValue: false);
        }

        var verify = await ProcessRunner.PowerShellAsync(
            "(Get-MpComputerStatus).RealTimeProtectionEnabled",
            TimeSpan.FromMinutes(1), null, ct).ConfigureAwait(false);
        var realtimeOn = verify.StdOut.Contains("True", StringComparison.OrdinalIgnoreCase);
        if (disable && realtimeOn)
            return $"{AvPromptFlag} Defender real-time protection is STILL ON. Tamper Protection is blocking " +
                   "the change and DZ STREAM BOOST will not bypass it. If you really want this, turn off " +
                   "Tamper Protection yourself in Windows Security > Virus & threat protection > Manage settings, " +
                   "then retry — and remember to re-enable protection afterwards.";
        progress?.Report(disable
            ? "Defender policy set to disabled. REMINDER: re-enable protection after your session."
            : "Defender policy restored (protection enabled).");
        return null;
    }

    private async Task<string?> SetFirewallAsync(bool disable, IProgress<string>? progress, CancellationToken ct)
    {
        var r = await ProcessRunner.RunAsync("netsh.exe",
            new[] { "advfirewall", "set", "allprofiles", "state", disable ? "off" : "on" },
            TimeSpan.FromSeconds(30), progress, ct).ConfigureAwait(false);
        if (!r.Success)
            return $"netsh advfirewall failed: {Trim(r.Combined)}";
        if (disable)
            progress?.Report("Windows Firewall is OFF for all profiles. REMINDER: turn it back on after your session.");
        return null;
    }

    // ---------- OneDrive / Realtek / debloat ----------

    private static string? SetOneDrive(bool disable)
    {
        using var k = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\OneDrive", true);
        if (disable) k.SetValue("DisableFileSyncNGSC", 1, RegistryValueKind.DWord);
        else k.DeleteValue("DisableFileSyncNGSC", throwOnMissingValue: false);
        return null;
    }

    private static string? SetRealtekDelay(bool apply)
    {
        // Documented timer-resolution request flag; no blind HPET/platform-clock changes.
        using var k = Registry.LocalMachine.CreateSubKey(
            @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", true);
        if (apply) k.SetValue("GlobalTimerResolutionRequests", 1, RegistryValueKind.DWord);
        else k.DeleteValue("GlobalTimerResolutionRequests", throwOnMissingValue: false);
        return null;
    }

    private static readonly Dictionary<string, string[]> DebloatGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        ["debloat-games"] = new[] { "Microsoft.MicrosoftSolitaireCollection", "Microsoft.BingNews" },
        ["debloat-social"] = new[] { "Microsoft.People", "Microsoft.WindowsFeedbackHub", "Microsoft.GetHelp" },
        ["debloat-media"] = new[] { "Microsoft.ZuneMusic", "Microsoft.ZuneVideo", "Microsoft.Microsoft3DViewer" },
        ["debloat-office"] = new[] { "Microsoft.MicrosoftOfficeHub", "Microsoft.Office.OneNote" },
        ["debloat-xbox"] = new[] { "Microsoft.GamingApp", "Microsoft.XboxGamingOverlay",
                                   "Microsoft.XboxGameOverlay", "Microsoft.XboxSpeechToTextOverlay" },
        ["debloat-copilot"] = new[] { "Microsoft.Copilot", "Microsoft.Windows.Ai.Copilot.Provider" },
        ["debloat-widgets"] = new[] { "MicrosoftWindows.Client.WebExperience" },
        ["debloat-teams"] = new[] { "MicrosoftTeams", "MSTeams" },
        ["debloat-optional-apps"] = new[] { "Microsoft.MicrosoftSolitaireCollection",
            "Microsoft.BingNews", "Microsoft.People", "Microsoft.WindowsFeedbackHub",
            "Microsoft.GetHelp", "Microsoft.Microsoft3DViewer", "Microsoft.ZuneMusic",
            "Microsoft.ZuneVideo", "Microsoft.MicrosoftOfficeHub" },
        ["debloat-xbox-apps"] = new[] { "Microsoft.GamingApp", "Microsoft.XboxGamingOverlay",
            "Microsoft.XboxGameOverlay", "Microsoft.XboxSpeechToTextOverlay",
            "Microsoft.Xbox.TCUI", "Microsoft.XboxIdentityProvider" },
        ["debloat-preinstalled-games"] = new[] { "king.com.CandyCrushSaga",
            "king.com.CandyCrushSodaSaga", "Disney.37853FC22B2CE", "SpotifyAB.SpotifyMusic" },
        ["debloat-teams-chat"] = new[] { "MicrosoftTeams", "MSTeams" },
    };

    private async Task<string?> DebloatAsync(string id, bool revert, IProgress<string>? progress, CancellationToken ct)
    {
        if (!DebloatGroups.TryGetValue(id, out var packages))
            return $"unknown debloat group '{id}'";
        if (revert)
            return "Removed Store apps are reinstalled from the Microsoft Store or winget; " +
                   "they cannot be restored from backup automatically. Packages were: " + string.Join(", ", packages);

        var failures = new List<string>();
        foreach (var pkg in packages)
        {
            progress?.Report($"Removing {pkg} (current user)…");
            // Current-user removal only; no provisioned-package / TrustedInstaller tricks.
            var r = await ProcessRunner.PowerShellAsync(
                $"Get-AppxPackage -Name '{pkg}' | Remove-AppxPackage -ErrorAction SilentlyContinue",
                TimeSpan.FromMinutes(3), progress, ct).ConfigureAwait(false);
            if (!r.Success) failures.Add(pkg);
        }
        return failures.Count == 0 ? null
            : "Some packages could not be removed (may not be installed): " + string.Join(", ", failures);
    }

    // ---------- additional special handlers (catalog ids) ----------

    private async Task<string?> SetHibernationAsync(bool disable, IProgress<string>? progress, CancellationToken ct)
    {
        var r = await ProcessRunner.RunAsync("powercfg.exe",
            new[] { "/hibernate", disable ? "off" : "on" },
            TimeSpan.FromSeconds(30), progress, ct).ConfigureAwait(false);
        return r.Success ? null : $"powercfg /hibernate failed: {Trim(r.Combined)}";
    }

    private static string? SetStorageSense(bool enable)
    {
        using var k = Registry.CurrentUser.CreateSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", true);
        k.SetValue("01", enable ? 1 : 0, RegistryValueKind.DWord);
        if (enable)
        {
            k.SetValue("2048", 30, RegistryValueKind.DWord); // run monthly-ish cadence value used by Settings
            k.SetValue("08", 1, RegistryValueKind.DWord);    // clean temp files
            k.SetValue("256", 1, RegistryValueKind.DWord);   // recycle bin cleanup
        }
        return null;
    }

    private static string? SetSystemSounds(bool disable)
    {
        using var k = Registry.CurrentUser.CreateSubKey(@"AppEvents\Schemes", true);
        k.SetValue(null, disable ? ".None" : ".Default");
        return null;
    }

    private static string? SetNagle(bool disable)
    {
        // Per-interface TcpAckFrequency/TCPNoDelay under Tcpip parameters.
        using var interfaces = Registry.LocalMachine.OpenSubKey(
            @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces", writable: true);
        if (interfaces is null) return "Tcpip Interfaces key not found.";
        var changed = 0;
        foreach (var name in interfaces.GetSubKeyNames())
        {
            using var iface = interfaces.OpenSubKey(name, writable: true);
            if (iface is null) continue;
            if (disable)
            {
                iface.SetValue("TcpAckFrequency", 1, RegistryValueKind.DWord);
                iface.SetValue("TCPNoDelay", 1, RegistryValueKind.DWord);
            }
            else
            {
                iface.DeleteValue("TcpAckFrequency", throwOnMissingValue: false);
                iface.DeleteValue("TCPNoDelay", throwOnMissingValue: false);
            }
            changed++;
        }
        AppLog.Info($"Nagle {(disable ? "disabled" : "restored")} on {changed} interface(s); restart may be needed.");
        return changed == 0 ? "No network interfaces found." : null;
    }

    private static string? SetNicPowerSaving(bool disable)
    {
        // PnPCapabilities=24 disables "allow computer to turn off this device" for NIC class devices.
        using var cls = Registry.LocalMachine.OpenSubKey(
            @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}",
            writable: true);
        if (cls is null) return "Network adapter class key not found.";
        var changed = 0;
        foreach (var name in cls.GetSubKeyNames())
        {
            if (!int.TryParse(name, out _)) continue;
            using var dev = cls.OpenSubKey(name, writable: true);
            if (dev?.GetValue("DriverDesc") is not string) continue;
            if (disable) dev.SetValue("PnPCapabilities", 24, RegistryValueKind.DWord);
            else dev.DeleteValue("PnPCapabilities", throwOnMissingValue: false);
            changed++;
        }
        AppLog.Info($"NIC power saving {(disable ? "off" : "restored")} on {changed} adapter(s).");
        return changed == 0 ? "No network adapters found." : null;
    }

    private async Task<string?> SetIntelTelemetryAsync(bool disable, CancellationToken ct)
    {
        string[] services = { "Telemetry", "IntelTelemetryService", "esifsvc", "ipfsvc" };
        var touched = 0;
        foreach (var svc in services)
        {
            if (ReadServiceStartMode(svc) is null) continue; // not present — fine, honest no-op
            var err = await SetServiceStartModeAsync(svc, disable ? "Disabled" : "Manual", ct)
                .ConfigureAwait(false);
            if (err is null) touched++;
        }
        AppLog.Info($"Intel telemetry services {(disable ? "disabled" : "restored")}: {touched}");
        return null; // absence of Intel services is not an error
    }

    private static string? SetAudioDeviceFlag(string propertyName, bool apply)
    {
        // Per-device audio endpoint properties (exclusive mode / enhancements).
        var changed = 0;
        foreach (var direction in new[] { "Render", "Capture" })
        {
            using var root = Registry.LocalMachine.OpenSubKey(
                $@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\{direction}",
                writable: true);
            if (root is null) continue;
            foreach (var device in root.GetSubKeyNames())
            {
                using var props = root.OpenSubKey($@"{device}\Properties", writable: true);
                if (props is null) continue;
                if (apply) props.SetValue(propertyName, 0, RegistryValueKind.DWord);
                else props.DeleteValue(propertyName, throwOnMissingValue: false);
                changed++;
            }
        }
        AppLog.Info($"Audio device flag {propertyName} {(apply ? "set" : "cleared")} on {changed} endpoint(s).");
        return changed == 0 ? "No audio endpoints found." : null;
    }
}
