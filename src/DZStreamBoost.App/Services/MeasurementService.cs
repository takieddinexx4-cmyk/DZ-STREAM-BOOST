using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using DZStreamBoost.Core;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace DZStreamBoost.App.Services;

/// <summary>
/// Real FPS measurement from ETW present events (Microsoft-Windows-DXGI provider,
/// PresentStart events filtered by process id) via TraceEvent.
/// Requires administrator rights (ETW session). No fake numbers: if no frames are
/// captured, Success=false and the FPS fields are null.
/// </summary>
public sealed class MeasurementService : IMeasurementService
{
    // Microsoft-Windows-DXGI
    private static readonly Guid DxgiProvider = new("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9");

    public async Task<MeasurementResult> MeasureProcessAsync(int pid, TimeSpan duration,
        CancellationToken ct = default)
    {
        var info = new SystemInfoService();
        MeasurementResult Fail(string msg) =>
            new(false, msg, null, null, null, info.GetSnapshot().CpuPercent,
                info.GetSnapshot().RamUsedGb, 0);

        if (!ElevationHelper.IsAdmin())
            return Fail("FPS measurement needs administrator rights (ETW tracing session). " +
                        "Restart DZ STREAM BOOST as administrator and try again. No numbers were invented.");
        try { using var p = Process.GetProcessById(pid); }
        catch { return Fail($"Process {pid} is not running."); }
        if (duration < TimeSpan.FromSeconds(1)) duration = TimeSpan.FromSeconds(1);

        var timestamps = new List<double>();
        var sessionName = "DZStreamBoost-Measure-" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            var captured = await Task.Run(() =>
            {
                using var session = new TraceEventSession(sessionName);
                session.EnableProvider(DxgiProvider, TraceEventLevel.Informational);
                session.Source.Dynamic.All += data =>
                {
                    if (data.ProcessID == pid &&
                        data.EventName.Contains("Present", StringComparison.OrdinalIgnoreCase) &&
                        !data.EventName.Contains("Stop", StringComparison.OrdinalIgnoreCase))
                    {
                        lock (timestamps) timestamps.Add(data.TimeStampRelativeMSec);
                    }
                };
                var processing = Task.Run(() => session.Source.Process(), ct);
                var until = DateTime.UtcNow + duration;
                while (DateTime.UtcNow < until && !ct.IsCancellationRequested)
                    Thread.Sleep(100);
                session.Stop();
                processing.Wait(TimeSpan.FromSeconds(5));
                lock (timestamps) return timestamps.OrderBy(t => t).ToList();
            }, ct).ConfigureAwait(false);

            if (captured.Count < 2)
                return Fail($"No present frames captured for process {pid} in {duration.TotalSeconds:0}s. " +
                            "The game may use a capture path ETW cannot see, or it was not rendering. No fake FPS shown.");

            var frameTimes = new List<double>();
            for (var i = 1; i < captured.Count; i++)
            {
                var dt = captured[i] - captured[i - 1];
                if (dt > 0 && dt < 1000) frameTimes.Add(dt);
            }
            if (frameTimes.Count == 0)
                return Fail("Frames were captured but frame times were unusable. No fake FPS shown.");

            var avgFrameMs = frameTimes.Average();
            var avgFps = 1000.0 / avgFrameMs;
            // 1% low: average FPS of the slowest 1% of frames.
            var slowest = frameTimes.OrderByDescending(t => t)
                .Take(Math.Max(1, (int)Math.Ceiling(frameTimes.Count * 0.01))).ToList();
            var onePercentLow = 1000.0 / slowest.Average();
            var snap = info.GetSnapshot();
            AppLog.Info($"Measure pid={pid}: frames={captured.Count} avgFps={avgFps:0.0} 1%low={onePercentLow:0.0}");
            return new MeasurementResult(true,
                $"Measured {captured.Count} real present frames over {duration.TotalSeconds:0}s (ETW/DXGI).",
                avgFps, onePercentLow, avgFrameMs, snap.CpuPercent, snap.RamUsedGb, captured.Count);
        }
        catch (OperationCanceledException)
        {
            return Fail("Measurement cancelled.");
        }
        catch (Exception ex)
        {
            AppLog.Error($"Measurement failed: {ex}");
            return Fail($"Measurement failed: {ex.Message}. No fake numbers shown.");
        }
    }
}
