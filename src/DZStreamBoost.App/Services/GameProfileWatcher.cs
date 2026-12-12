using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Services;

/// <summary>Per-game profile: process name + tweaks + priority/affinity applied only while the game runs.</summary>
public sealed record GameProfile(
    string ProcessName,
    IReadOnlyList<string> TweakIds,
    ProcessPriorityClass Priority = ProcessPriorityClass.High,
    long? AffinityMask = null);

/// <summary>
/// Watches for a game process; on start applies priority/affinity and the profile's
/// tweaks through the engine (mandatory restore point + backup still apply),
/// and reverts everything automatically when the game exits.
/// </summary>
public sealed class GameProfileWatcher : IDisposable
{
    private readonly TweakEngine _engine = new();
    private readonly System.Timers.Timer _timer = new(3000);
    private GameProfile? _profile;
    private int? _activePid;
    private ProcessPriorityClass? _originalPriority;
    private IntPtr _originalAffinity;
    private bool _busy;

    public event Action<string>? StatusChanged;
    public bool IsActive => _activePid is not null;

    public void Start(GameProfile profile)
    {
        _profile = profile;
        _timer.Elapsed += OnTick;
        _timer.AutoReset = true;
        _timer.Start();
        StatusChanged?.Invoke($"Watching for {profile.ProcessName}…");
        AppLog.Info($"Game profile watcher started for {profile.ProcessName}");
    }

    public void Stop()
    {
        _timer.Stop();
        _timer.Elapsed -= OnTick;
        if (_activePid is not null) _ = RevertAsync("watcher stopped");
    }

    private async void OnTick(object? sender, System.Timers.ElapsedEventArgs e)
    {
        if (_busy || _profile is null) return;
        _busy = true;
        try
        {
            if (_activePid is null)
            {
                var proc = Process.GetProcessesByName(_profile.ProcessName).FirstOrDefault();
                if (proc is not null) await ApplyAsync(proc).ConfigureAwait(false);
            }
            else
            {
                try { using var p = Process.GetProcessById(_activePid.Value); if (p.HasExited) await RevertAsync("game exited").ConfigureAwait(false); }
                catch { await RevertAsync("game exited").ConfigureAwait(false); }
            }
        }
        catch (Exception ex) { AppLog.Warn($"GameProfileWatcher: {ex.Message}"); }
        finally { _busy = false; }
    }

    private async Task ApplyAsync(Process proc)
    {
        _activePid = proc.Id;
        try
        {
            _originalPriority = proc.PriorityClass;
            _originalAffinity = proc.ProcessorAffinity;
            proc.PriorityClass = _profile!.Priority;
            if (_profile.AffinityMask is long mask)
                proc.ProcessorAffinity = (IntPtr)mask;
        }
        catch (Exception ex) { AppLog.Warn($"Priority/affinity for {proc.ProcessName}: {ex.Message}"); }

        var tweaks = _profile!.TweakIds
            .Select(id => Catalog.GetTweak(id)).Where(t => t is not null).Cast<TweakDefinition>().ToList();
        if (tweaks.Count > 0)
        {
            var result = await _engine.ApplyAsync(tweaks, revert: false).ConfigureAwait(false);
            StatusChanged?.Invoke(result.Message);
        }
        StatusChanged?.Invoke($"Game profile active for {_profile.ProcessName} (pid {_activePid}).");
        AppLog.Info($"Game profile applied: {_profile.ProcessName} pid={_activePid}");
    }

    private async Task RevertAsync(string reason)
    {
        var pid = _activePid;
        _activePid = null;
        if (pid is int id && _originalPriority is ProcessPriorityClass priority)
        {
            try
            {
                using var p = Process.GetProcessById(id);
                p.PriorityClass = priority;
                if (_originalAffinity != IntPtr.Zero) p.ProcessorAffinity = _originalAffinity;
            }
            catch { /* process already gone — priority dies with it */ }
        }
        var tweaks = _profile?.TweakIds
            .Select(tid => Catalog.GetTweak(tid)).Where(t => t is not null).Cast<TweakDefinition>().ToList()
            ?? new List<TweakDefinition>();
        if (tweaks.Count > 0)
        {
            var result = await _engine.ApplyAsync(tweaks, revert: true).ConfigureAwait(false);
            StatusChanged?.Invoke(result.Message);
        }
        StatusChanged?.Invoke($"Game profile reverted ({reason}).");
        AppLog.Info($"Game profile reverted ({reason}).");
    }

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }
}
