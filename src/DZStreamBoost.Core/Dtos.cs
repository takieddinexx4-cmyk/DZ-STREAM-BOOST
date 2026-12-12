namespace DZStreamBoost.Core;

public record ApplyResult(bool Success, string Message, string? BackupPath, IReadOnlyList<string> Details);

public record BackupInfo(string Id, DateTime CreatedUtc, string Description, string Path, int TweakCount);

public record SystemSnapshot(
    string OsName, string OsBuild, string CpuName, double CpuPercent,
    double RamUsedGb, double RamTotalGb, double? GpuPercent, double? CpuTempC,
    double DiskFreeGb, double DiskTotalGb, bool IsAdmin, string PowerScheme);

public record MeasurementResult(
    bool Success, string Message, double? AvgFps, double? OnePercentLowFps,
    double? AvgFrameTimeMs, double CpuPercent, double RamUsedGb, int FramesCaptured);

public record DnsPingResult(string Name, string Primary, string Secondary, double? AvgMs, bool Reachable);

public record PingStats(string Host, double? AvgMs, double? JitterMs, double LossPercent, int Sent, int Received);

public record AppPackage(string Id, string Name, string WingetId, string Category, string DescriptionEn);

public record FixAction(string Id, string TitleEn, string DescriptionEn, bool RequiresAdmin, bool Dangerous);

public record RamSnapshot(double TotalGb, double UsedGb, double FreeGb, double StandbyGb, IReadOnlyList<ProcessRam> TopProcesses);

public record ProcessRam(int Pid, string Name, double WorkingSetMb);

public record RamCleanResult(bool Success, string Message, double BeforeUsedGb, double AfterUsedGb);

public record StartupEntry(string Name, string Command, string Location, bool Enabled);

public record ServiceEntry(string Name, string DisplayName, string StartMode, string Status);

public record ScriptInfo(string Path, string Sha256, string Content, long SizeBytes);

public class AppSettings
{
    public string Language { get; set; } = "ar";
    public bool ReducedMotion { get; set; }
    public bool SimpleMode { get; set; } = true;
    public string? LastProfileId { get; set; }
    public bool CrashReportsOptIn { get; set; }
}

/// <summary>Portable export of a user's selection (tweaks + apps + settings) as JSON.</summary>
public class ProfileExport
{
    public string App { get; set; } = "DZ STREAM BOOST";
    public string Version { get; set; } = "1.0.0-beta.2";
    public List<string> TweakIds { get; set; } = new();
    public List<string> AppWingetIds { get; set; } = new();
    public AppSettings? Settings { get; set; }
}
