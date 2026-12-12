namespace DZStreamBoost.Core;

/// <summary>One concrete change a tweak performs. <see cref="Kind"/> selects which fields apply:
/// Registry (Hive/Path/Name/ValueKind/AppliedValue/RevertedValue; a null RevertedValue means
/// "delete the value on revert"), Service (ServiceName/AppliedStartMode/RevertedStartMode),
/// PowerScheme (SchemeGuid), or Special (SpecialId, handled by the App engine).</summary>
public class TweakOperation
{
    public string Kind { get; set; } = "";
    public string? Hive { get; set; }
    public string? Path { get; set; }
    public string? Name { get; set; }
    public string? ValueKind { get; set; }
    public string? AppliedValue { get; set; }
    public string? RevertedValue { get; set; }
    public string? ServiceName { get; set; }
    public string? AppliedStartMode { get; set; }
    public string? RevertedStartMode { get; set; }
    public string? SchemeGuid { get; set; }
    public string? SpecialId { get; set; }
}

public class TweakDefinition
{
    public string Id { get; set; } = "";
    public TweakCategory Category { get; set; }
    public RiskLevel Risk { get; set; }
    public string TitleAr { get; set; } = "";
    public string TitleEn { get; set; } = "";
    public string TitleFr { get; set; } = "";
    public string DescAr { get; set; } = "";
    public string DescEn { get; set; } = "";
    public string DescFr { get; set; } = "";
    /// <summary>Minimum Windows build (e.g. 10240 = Win10 RTM, 22000 = Win11, 26100 = Win11 24H2).</summary>
    public int MinBuild { get; set; } = 10240;
    public int? MaxBuild { get; set; }
    public bool RequiresAdmin { get; set; }
    public bool RequiresReboot { get; set; }
    public List<TweakOperation> Operations { get; set; } = new();

    public string Title(string lang) => lang?.ToLowerInvariant() switch
    {
        "ar" => TitleAr,
        "fr" => TitleFr,
        _ => TitleEn
    };

    public string Description(string lang) => lang?.ToLowerInvariant() switch
    {
        "ar" => DescAr,
        "fr" => DescFr,
        _ => DescEn
    };

    public bool IsSupportedOnBuild(int build) =>
        build >= MinBuild && (MaxBuild is null || build <= MaxBuild.Value);
}

public class ProfileDefinition
{
    public string Id { get; set; } = "";
    public string TitleAr { get; set; } = "";
    public string TitleEn { get; set; } = "";
    public string TitleFr { get; set; } = "";
    public string DescAr { get; set; } = "";
    public string DescEn { get; set; } = "";
    public string DescFr { get; set; } = "";
    public List<string> TweakIds { get; set; } = new();
    public bool IsDefault { get; set; }

    public string Title(string lang) => lang?.ToLowerInvariant() switch
    {
        "ar" => TitleAr,
        "fr" => TitleFr,
        _ => TitleEn
    };

    public string Description(string lang) => lang?.ToLowerInvariant() switch
    {
        "ar" => DescAr,
        "fr" => DescFr,
        _ => DescEn
    };
}
