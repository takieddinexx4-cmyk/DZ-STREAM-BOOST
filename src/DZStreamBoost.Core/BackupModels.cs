namespace DZStreamBoost.Core;

/// <summary>Original state of one target captured before a tweak changed it, so it can be restored exactly.</summary>
public class BackupEntry
{
    public string TweakId { get; set; } = "";
    /// <summary>Operation kind: Registry, Service, PowerScheme or Special.</summary>
    public string Kind { get; set; } = "";
    /// <summary>Human/machine readable target, e.g. "HKCU\...\GameBar:AllowAutoGameMode" or a service name.</summary>
    public string Target { get; set; } = "";
    /// <summary>Value before the change; null when it did not exist or was not readable.</summary>
    public string? OriginalValue { get; set; }
    /// <summary>False when the target did not exist before (restore = delete).</summary>
    public bool Existed { get; set; }
}

/// <summary>One backup file: everything needed to undo one apply/revert operation.</summary>
public class BackupRecord
{
    public string Id { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public string Description { get; set; } = "";
    public List<BackupEntry> Entries { get; set; } = new();
    public List<string> TweakIds { get; set; } = new();
    /// <summary>True when this backup was taken before a revert (so undo re-applies).</summary>
    public bool WasRevert { get; set; }
}
