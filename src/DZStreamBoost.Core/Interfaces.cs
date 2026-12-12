namespace DZStreamBoost.Core;

/// <summary>Applies/reverts tweaks. Implementations MUST create a restore point and a backup
/// before changing anything, and must never report success for work that did not happen.</summary>
public interface ITweakEngine
{
    Task<TweakState> GetStateAsync(TweakDefinition tweak, CancellationToken ct = default);
    Task<ApplyResult> ApplyAsync(IReadOnlyList<TweakDefinition> tweaks, bool revert, IProgress<string>? progress = null, CancellationToken ct = default);
    Task<ApplyResult> UndoLastAsync(IProgress<string>? progress = null, CancellationToken ct = default);
    IReadOnlyList<BackupInfo> ListBackups();
}

public interface ISystemInfoService
{
    SystemSnapshot GetSnapshot();
}

public interface IMeasurementService
{
    Task<MeasurementResult> MeasureProcessAsync(int pid, TimeSpan duration, CancellationToken ct = default);
}

public interface INetworkService
{
    Task<IReadOnlyList<DnsPingResult>> PingDnsServersAsync(CancellationToken ct = default);
    Task FlushDnsAsync();
    Task SetDnsAsync(string primary, string secondary);
    Task ResetDnsAsync();
    string ReadHosts();
    Task WriteHostsAsync(string content);
    Task<PingStats> PingAsync(string host, int count = 10, CancellationToken ct = default);
}

public interface IAppInstallService
{
    IReadOnlyList<AppPackage> Catalog { get; }
    Task<bool> IsWingetAvailableAsync();
    Task<string> InstallAsync(AppPackage package, IProgress<string>? progress = null, CancellationToken ct = default);
    Task<string> UpgradeAllAsync(IProgress<string>? progress = null, CancellationToken ct = default);
}

public interface IFixService
{
    IReadOnlyList<FixAction> Actions { get; }
    Task<string> RunAsync(FixAction action, IProgress<string>? progress = null, CancellationToken ct = default);
}

public interface IRamService
{
    RamSnapshot GetSnapshot();
    Task<RamCleanResult> CleanAsync(bool purgeStandby, bool trimWorkingSets, IEnumerable<int> closePids, IEnumerable<int> suspendPids, CancellationToken ct = default);
}

public interface IStartupService
{
    IReadOnlyList<StartupEntry> ListStartup();
    Task SetStartupEnabledAsync(StartupEntry entry, bool enabled);
    IReadOnlyList<ServiceEntry> ListCuratedServices();
    Task SetServiceStartModeAsync(string name, string mode);
}

public interface IScriptService
{
    ScriptInfo Inspect(string path);
    Task<string> RunAsync(ScriptInfo script, IProgress<string>? progress = null, CancellationToken ct = default);
}

public interface IUpdateService
{
    Task<string> CheckForUpdateAsync(CancellationToken ct = default);
}
