using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Services;

/// <summary>All app data lives under %LOCALAPPDATA%\DZStreamBoost. Nothing is collected or sent anywhere.</summary>
public static class AppPaths
{
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DZStreamBoost");
    public static string BackupDir => Ensure(Path.Combine(DataDir, "backups"));
    public static string LogDir => Ensure(Path.Combine(DataDir, "logs"));
    public static string SettingsPath => Path.Combine(Ensure(DataDir), "settings.json");

    private static string Ensure(string dir) { Directory.CreateDirectory(dir); return dir; }
}

public static class ElevationHelper
{
    public static bool IsAdmin()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    /// <summary>Relaunches the current executable elevated. Returns false if the user declines UAC.</summary>
    public static bool RestartAsAdmin()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return false;
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" });
            return true;
        }
        catch { return false; } // UAC declined or unavailable — caller explains honestly.
    }
}

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsPath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsPath)) ?? new AppSettings();
        }
        catch (Exception ex) { AppLog.Warn($"Settings load failed, using defaults: {ex.Message}"); }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try { File.WriteAllText(AppPaths.SettingsPath, JsonSerializer.Serialize(settings, Json)); }
        catch (Exception ex) { AppLog.Error($"Settings save failed: {ex.Message}"); }
    }
}

/// <summary>Local file log only. Never transmitted.</summary>
public static class AppLog
{
    private static readonly object Gate = new();
    public static string LogPath => Path.Combine(AppPaths.LogDir, $"dz-{DateTime.Now:yyyyMMdd}.log");

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message) => Write("ERROR", message);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
                File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{Environment.NewLine}");
        }
        catch { /* logging must never crash the app */ }
    }
}

/// <summary>
/// Writes a local crash report file for the user to review. It NEVER sends anything;
/// sharing is a manual, user-initiated action in the UI (opt-in only).
/// </summary>
public static class CrashReporter
{
    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Write(e.ExceptionObject as Exception, "AppDomain.UnhandledException");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Write(e.Exception, "TaskScheduler.UnobservedTaskException");
            e.SetObserved();
        };
    }

    private static void Write(Exception? ex, string source)
    {
        try
        {
            var path = Path.Combine(AppPaths.LogDir, $"crash-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            File.WriteAllText(path,
                $"DZ STREAM BOOST crash report (local only, not sent)\nSource: {source}\n" +
                $"Time: {DateTime.Now:O}\nVersion: 1.0.0-beta.2\n\n{ex}\n");
            AppLog.Error($"Crash report written locally: {path}");
        }
        catch { /* never throw from a crash handler */ }
    }
}
