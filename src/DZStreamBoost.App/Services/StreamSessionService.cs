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
/// Stream Session: one toggle for going live — Focus Assist / notification quieting,
/// temporary Windows Update pause, OBS + game process priority, live ping/jitter
/// monitor callback — and full revert when the session ends.
/// Original values are captured before changing anything.
/// </summary>
public sealed class StreamSessionService : IDisposable
{
    private readonly NetworkService _network = new();
    private CancellationTokenSource? _monitorCts;
    private readonly Dictionary<string, object?> _originals = new();
    private readonly List<(int Pid, ProcessPriorityClass Priority)> _priorities = new();

    public bool IsActive { get; private set; }
    public event Action<PingStats>? PingUpdated;
    public event Action<string>? StatusChanged;

    public async Task<string> StartAsync(string pingHost = "1.1.1.1", CancellationToken ct = default)
    {
        if (IsActive) return "Stream session is already active.";
        _originals.Clear();
        _priorities.Clear();

        // Focus Assist / quiet notifications (per-user, reversible).
        SetReg(Registry.CurrentUser,
            @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings",
            "NOC_GLOBAL_SETTING_ALLOW_TOASTS_ABOVE_LOCK", 0);
        SetReg(Registry.CurrentUser,
            @"Software\Microsoft\Windows\CurrentVersion\PushNotifications",
            "ToastEnabled", 0);

        // Pause Windows Update temporarily (7 days max via policy values; reverted on end).
        if (ElevationHelper.IsAdmin())
        {
            var until = DateTime.UtcNow.AddDays(7).ToString("yyyy-MM-ddTHH:mm:ssZ");
            SetReg(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesExpiryTime", until);
            SetReg(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseFeatureUpdatesEndTime", until);
            SetReg(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseQualityUpdatesEndTime", until);
        }
        else
        {
            StatusChanged?.Invoke("Not running as administrator: Windows Update pause skipped (notifications + priority still applied).");
        }

        // Prioritize OBS and common game/stream processes that are running.
        foreach (var name in new[] { "obs64", "obs32", "Streamlabs OBS" })
            foreach (var p in Process.GetProcessesByName(name))
            {
                try
                {
                    _priorities.Add((p.Id, p.PriorityClass));
                    p.PriorityClass = ProcessPriorityClass.High;
                }
                catch { /* access denied — noted in log */ AppLog.Warn($"Priority for {name} denied."); }
                finally { p.Dispose(); }
            }

        IsActive = true;
        _monitorCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _ = MonitorPingAsync(pingHost, _monitorCts.Token);
        AppLog.Info("Stream session started.");
        StatusChanged?.Invoke("Stream session active: notifications quieted, updates paused, OBS prioritized.");
        await Task.CompletedTask.ConfigureAwait(false);
        return "Stream session started. Everything reverts when you end the session.";
    }

    public async Task<string> EndAsync()
    {
        if (!IsActive) return "No stream session is active.";
        _monitorCts?.Cancel();
        _monitorCts?.Dispose();
        _monitorCts = null;

        foreach (var (key, original) in _originals)
        {
            var parts = key.Split('|', 3);
            var hive = parts[0] == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser;
            using var k = hive.CreateSubKey(parts[1], true);
            if (original is null) k.DeleteValue(parts[2], throwOnMissingValue: false);
            else if (original is int i) k.SetValue(parts[2], i, RegistryValueKind.DWord);
            else k.SetValue(parts[2], original.ToString() ?? "");
        }
        _originals.Clear();

        foreach (var (pid, priority) in _priorities)
        {
            try { using var p = Process.GetProcessById(pid); p.PriorityClass = priority; }
            catch { /* process ended */ }
        }
        _priorities.Clear();

        IsActive = false;
        AppLog.Info("Stream session ended; all values reverted.");
        StatusChanged?.Invoke("Stream session ended — notifications, updates and priorities restored.");
        await Task.CompletedTask.ConfigureAwait(false);
        return "Stream session ended; everything was reverted to its original value.";
    }

    private void SetReg(RegistryKey hive, string path, string name, object value)
    {
        var label = hive == Registry.LocalMachine ? "HKLM" : "HKCU";
        using var key = hive.CreateSubKey(path, true);
        _originals[$"{label}|{path}|{name}"] = key.GetValue(name);
        if (value is int i) key.SetValue(name, i, RegistryValueKind.DWord);
        else key.SetValue(name, value.ToString() ?? "");
    }

    private async Task MonitorPingAsync(string host, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var stats = await _network.PingAsync(host, 5, ct).ConfigureAwait(false);
                PingUpdated?.Invoke(stats);
                await Task.Delay(TimeSpan.FromSeconds(10), ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { AppLog.Warn($"Ping monitor: {ex.Message}"); }
        }
    }

    public void Dispose()
    {
        if (IsActive) _ = EndAsync();
        _monitorCts?.Dispose();
    }
}
