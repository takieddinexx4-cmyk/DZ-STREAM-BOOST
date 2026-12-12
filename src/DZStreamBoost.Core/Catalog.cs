using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DZStreamBoost.Core;

/// <summary>The embedded tweak/profile catalog (tweaks.json), loaded once from the assembly.</summary>
public static class Catalog
{
    private sealed class CatalogFile
    {
        public List<TweakDefinition> Tweaks { get; set; } = new();
        public List<ProfileDefinition> Profiles { get; set; } = new();
    }

    private static readonly Lazy<CatalogFile> Data = new(Load);

    public static IReadOnlyList<TweakDefinition> Tweaks => Data.Value.Tweaks;
    public static IReadOnlyList<ProfileDefinition> Profiles => Data.Value.Profiles;

    public static TweakDefinition? GetTweak(string id) =>
        Data.Value.Tweaks.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    public static ProfileDefinition? GetProfile(string id) =>
        Data.Value.Profiles.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    private static CatalogFile Load()
    {
        var assembly = typeof(Catalog).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("tweaks.json", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Embedded tweaks.json resource not found in DZStreamBoost.Core.");
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Could not open embedded resource '{resourceName}'.");
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };
        return JsonSerializer.Deserialize<CatalogFile>(stream, options)
            ?? throw new InvalidOperationException("Embedded tweaks.json deserialized to null.");
    }
}
