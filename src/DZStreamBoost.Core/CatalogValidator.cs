namespace DZStreamBoost.Core;

/// <summary>Structural validation of the catalog. Returns human-readable errors; empty = valid.</summary>
public static class CatalogValidator
{
    private static readonly string[] OperationKinds = { "Registry", "Service", "PowerScheme", "Special" };
    private static readonly string[] Hives = { "HKCU", "HKLM" };
    private static readonly string[] ValueKinds = { "DWord", "QWord", "String", "ExpandString" };
    private static readonly string[] StartModes = { "Automatic", "Manual", "Disabled" };

    public static IReadOnlyList<string> Validate(
        IReadOnlyList<TweakDefinition> tweaks,
        IReadOnlyList<ProfileDefinition> profiles)
    {
        var errors = new List<string>();

        foreach (var dup in tweaks.GroupBy(t => t.Id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            errors.Add($"Duplicate tweak id: {dup.Key}");
        foreach (var dup in profiles.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            errors.Add($"Duplicate profile id: {dup.Key}");

        foreach (var t in tweaks)
        {
            if (string.IsNullOrWhiteSpace(t.Id)) errors.Add("Tweak with empty id.");
            CheckTrilingual(errors, $"Tweak '{t.Id}'", t.TitleAr, t.TitleEn, t.TitleFr, t.DescAr, t.DescEn, t.DescFr);

            if (t.MinBuild < 10240 || t.MinBuild > 99999)
                errors.Add($"Tweak '{t.Id}': MinBuild {t.MinBuild} is not a sane Windows 10/11 build.");
            if (t.MaxBuild is { } max && max < t.MinBuild)
                errors.Add($"Tweak '{t.Id}': MaxBuild {max} is below MinBuild {t.MinBuild}.");

            if (t.Operations is null || t.Operations.Count == 0)
            {
                errors.Add($"Tweak '{t.Id}': no operations.");
                continue;
            }
            foreach (var op in t.Operations) ValidateOperation(errors, t.Id, op);
        }

        if (profiles.Count != 6)
            errors.Add($"Expected exactly 6 profiles, found {profiles.Count}.");
        var defaults = profiles.Count(p => p.IsDefault);
        if (defaults != 1)
            errors.Add($"Expected exactly one default profile, found {defaults}.");

        var byId = new Dictionary<string, TweakDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in tweaks) byId.TryAdd(t.Id, t);

        foreach (var p in profiles)
        {
            if (string.IsNullOrWhiteSpace(p.Id)) errors.Add("Profile with empty id.");
            CheckTrilingual(errors, $"Profile '{p.Id}'", p.TitleAr, p.TitleEn, p.TitleFr, p.DescAr, p.DescEn, p.DescFr);
            if (p.TweakIds is null || p.TweakIds.Count == 0)
                errors.Add($"Profile '{p.Id}': no tweaks.");
            foreach (var id in p.TweakIds ?? new List<string>())
            {
                if (!byId.TryGetValue(id, out var tweak))
                    errors.Add($"Profile '{p.Id}' references unknown tweak '{id}'.");
                else if (tweak.Risk == RiskLevel.Dangerous)
                    errors.Add($"Profile '{p.Id}' contains Dangerous tweak '{id}' (forbidden).");
            }
            foreach (var dup in (p.TweakIds ?? new List<string>()).GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                errors.Add($"Profile '{p.Id}' lists tweak '{dup.Key}' more than once.");
        }

        return errors;
    }

    private static void CheckTrilingual(List<string> errors, string owner,
        string titleAr, string titleEn, string titleFr, string descAr, string descEn, string descFr)
    {
        if (string.IsNullOrWhiteSpace(titleAr)) errors.Add($"{owner}: TitleAr is empty.");
        if (string.IsNullOrWhiteSpace(titleEn)) errors.Add($"{owner}: TitleEn is empty.");
        if (string.IsNullOrWhiteSpace(titleFr)) errors.Add($"{owner}: TitleFr is empty.");
        if (string.IsNullOrWhiteSpace(descAr)) errors.Add($"{owner}: DescAr is empty.");
        if (string.IsNullOrWhiteSpace(descEn)) errors.Add($"{owner}: DescEn is empty.");
        if (string.IsNullOrWhiteSpace(descFr)) errors.Add($"{owner}: DescFr is empty.");
    }

    private static void ValidateOperation(List<string> errors, string tweakId, TweakOperation op)
    {
        if (!OperationKinds.Contains(op.Kind))
        {
            errors.Add($"Tweak '{tweakId}': unknown operation kind '{op.Kind}'.");
            return;
        }
        switch (op.Kind)
        {
            case "Registry":
                if (op.Hive is null || !Hives.Contains(op.Hive))
                    errors.Add($"Tweak '{tweakId}': Registry op has invalid hive '{op.Hive}'.");
                if (string.IsNullOrWhiteSpace(op.Path))
                    errors.Add($"Tweak '{tweakId}': Registry op has empty path.");
                if (op.Name is null)
                    errors.Add($"Tweak '{tweakId}': Registry op has null name (use \"\" for the default value).");
                if (op.ValueKind is null || !ValueKinds.Contains(op.ValueKind))
                    errors.Add($"Tweak '{tweakId}': Registry op has invalid value kind '{op.ValueKind}'.");
                if (op.AppliedValue is null)
                    errors.Add($"Tweak '{tweakId}': Registry op has null AppliedValue.");
                else if ((op.ValueKind is "DWord" or "QWord") && !long.TryParse(op.AppliedValue, out _)
                         && !ulong.TryParse(op.AppliedValue, out _))
                    errors.Add($"Tweak '{tweakId}': Registry op AppliedValue '{op.AppliedValue}' is not numeric for {op.ValueKind}.");
                if (op.RevertedValue is not null && (op.ValueKind is "DWord" or "QWord")
                    && !long.TryParse(op.RevertedValue, out _) && !ulong.TryParse(op.RevertedValue, out _))
                    errors.Add($"Tweak '{tweakId}': Registry op RevertedValue '{op.RevertedValue}' is not numeric for {op.ValueKind}.");
                break;
            case "Service":
                if (string.IsNullOrWhiteSpace(op.ServiceName))
                    errors.Add($"Tweak '{tweakId}': Service op has empty service name.");
                if (op.AppliedStartMode is null || !StartModes.Contains(op.AppliedStartMode))
                    errors.Add($"Tweak '{tweakId}': Service op has invalid AppliedStartMode '{op.AppliedStartMode}'.");
                if (op.RevertedStartMode is null || !StartModes.Contains(op.RevertedStartMode))
                    errors.Add($"Tweak '{tweakId}': Service op has invalid RevertedStartMode '{op.RevertedStartMode}'.");
                break;
            case "PowerScheme":
                if (op.SchemeGuid is null || !Guid.TryParse(op.SchemeGuid, out _))
                    errors.Add($"Tweak '{tweakId}': PowerScheme op has invalid scheme GUID '{op.SchemeGuid}'.");
                break;
            case "Special":
                if (string.IsNullOrWhiteSpace(op.SpecialId))
                    errors.Add($"Tweak '{tweakId}': Special op has empty SpecialId.");
                break;
        }
    }
}
