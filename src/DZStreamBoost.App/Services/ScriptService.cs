using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Services;

/// <summary>
/// User script runner with hard guardrails: content + SHA-256 are inspected and shown
/// BEFORE running (UI responsibility), admin rights only (never TrustedInstaller),
/// mandatory restore point + backup snapshot first, full output logged.
/// </summary>
public sealed class ScriptService : IScriptService
{
    private const long MaxScriptBytes = 2 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = { ".ps1", ".bat", ".cmd", ".reg" };

    public ScriptInfo Inspect(string path)
    {
        var full = Path.GetFullPath(path);
        var ext = Path.GetExtension(full).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new InvalidOperationException(
                $"Only {string.Join(", ", AllowedExtensions)} scripts are supported (got '{ext}').");
        var info = new FileInfo(full);
        if (!info.Exists) throw new FileNotFoundException("Script not found.", full);
        if (info.Length > MaxScriptBytes)
            throw new InvalidOperationException(
                $"Script is {info.Length} bytes; the inspection limit is {MaxScriptBytes} bytes so the full content can be reviewed.");
        var bytes = File.ReadAllBytes(full);
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var content = System.Text.Encoding.UTF8.GetString(bytes);
        return new ScriptInfo(full, hash, content, info.Length);
    }

    public async Task<string> RunAsync(ScriptInfo script, IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        if (!ElevationHelper.IsAdmin())
            return "Scripts run as administrator only. Restart DZ STREAM BOOST as administrator; nothing was run. " +
                   "(TrustedInstaller is never used.)";

        // Re-verify the file still matches what the user reviewed.
        var current = Inspect(script.Path);
        if (!string.Equals(current.Sha256, script.Sha256, StringComparison.OrdinalIgnoreCase))
            return "STOPPED: the script changed since you reviewed it (SHA-256 mismatch). Review it again before running.";

        // Mandatory restore point + backup snapshot before ANY script runs.
        var engine = new TweakEngine();
        progress?.Report("Creating mandatory restore point before script…");
        var (rpOk, rpNote) = await engine.EnsureRestorePointAsync(progress, ct).ConfigureAwait(false);
        if (!rpOk)
            return "STOPPED: mandatory restore point failed, script NOT run. " + rpNote;

        var snapshotDir = Path.Combine(AppPaths.BackupDir,
            $"script-{DateTime.Now:yyyyMMdd-HHmmss}");
        Directory.CreateDirectory(snapshotDir);
        File.Copy(script.Path, Path.Combine(snapshotDir, Path.GetFileName(script.Path)), overwrite: true);
        await File.WriteAllTextAsync(Path.Combine(snapshotDir, "info.txt"),
            $"Script: {script.Path}\nSHA-256: {script.Sha256}\nSize: {script.SizeBytes}\nRun: {DateTime.Now:O}\n",
            ct).ConfigureAwait(false);
        AppLog.Info($"Script run: {script.Path} sha256={script.Sha256} snapshot={snapshotDir}");

        var ext = Path.GetExtension(script.Path).ToLowerInvariant();
        var (exe, args) = ext switch
        {
            ".ps1" => ("powershell.exe",
                new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script.Path }),
            ".bat" or ".cmd" => ("cmd.exe", new[] { "/c", script.Path }),
            ".reg" => ("reg.exe", new[] { "import", script.Path }),
            _ => throw new InvalidOperationException($"Unsupported script type '{ext}'."),
        };
        var r = await ProcessRunner.RunAsync(exe, args, TimeSpan.FromMinutes(30), progress, ct)
            .ConfigureAwait(false);
        var logPath = Path.Combine(snapshotDir, "output.log");
        await File.WriteAllTextAsync(logPath, r.Combined, ct).ConfigureAwait(false);
        AppLog.Info($"Script finished exit={r.ExitCode}; log {logPath}");
        return $"Script finished with exit code {r.ExitCode}. {rpNote} " +
               $"Snapshot + full log: {snapshotDir}\n{r.Combined}";
    }
}
