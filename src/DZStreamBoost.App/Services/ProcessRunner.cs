using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text;

namespace DZStreamBoost.App.Services;

public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr, bool TimedOut)
{
    public bool Success => ExitCode == 0 && !TimedOut;
    public string Combined => (StdOut + "\n" + StdErr).Trim();
}

/// <summary>
/// Runs external tools with an explicit argument list (no shell, no string interpolation
/// into a command line => no shell injection), captured output and a hard timeout.
/// </summary>
public static class ProcessRunner
{
    public static async Task<ProcessResult> RunAsync(string fileName, IEnumerable<string> args,
        TimeSpan? timeout = null, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        proc.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (stdout) stdout.AppendLine(e.Data); progress?.Report(e.Data); } };
        proc.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (stderr) stderr.AppendLine(e.Data); progress?.Report(e.Data); } };

        try { proc.Start(); }
        catch (Exception ex) { return new ProcessResult(-1, "", ex.Message, false); }
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        var limit = timeout ?? TimeSpan.FromMinutes(5);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(limit);
        var timedOut = false;
        try { await proc.WaitForExitAsync(linked.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            timedOut = !ct.IsCancellationRequested;
            try { proc.Kill(entireProcessTree: true); } catch { /* already gone */ }
            if (ct.IsCancellationRequested) throw;
        }
        return new ProcessResult(timedOut ? -2 : proc.ExitCode, stdout.ToString(), stderr.ToString(), timedOut);
    }

    /// <summary>PowerShell with -NoProfile and a fixed script passed as one argument (never user text).</summary>
    public static Task<ProcessResult> PowerShellAsync(string script, TimeSpan? timeout = null,
        IProgress<string>? progress = null, CancellationToken ct = default) =>
        RunAsync("powershell.exe",
            new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", script },
            timeout, progress, ct);
}
