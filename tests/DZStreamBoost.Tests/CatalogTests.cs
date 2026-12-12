using DZStreamBoost.Core;
using Xunit;

namespace DZStreamBoost.Tests;

public class CatalogTests
{
    [Fact]
    public void Catalog_Loads_AtLeast40Tweaks()
    {
        Assert.True(Catalog.Tweaks.Count >= 40, $"Only {Catalog.Tweaks.Count} tweaks loaded.");
    }

    [Fact]
    public void Catalog_CoversAllCategories()
    {
        foreach (var category in Enum.GetValues<TweakCategory>())
            Assert.Contains(Catalog.Tweaks, t => t.Category == category);
    }

    [Fact]
    public void Validator_PassesOnRealCatalog()
    {
        var errors = CatalogValidator.Validate(Catalog.Tweaks, Catalog.Profiles);
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    [Fact]
    public void Profiles_AreSix_WithExactlyOneDefault()
    {
        Assert.Equal(6, Catalog.Profiles.Count);
        Assert.Single(Catalog.Profiles, p => p.IsDefault);
        foreach (var id in new[] { "gaming", "streaming", "gaming-streaming", "daily", "privacy", "lite" })
            Assert.NotNull(Catalog.GetProfile(id));
    }

    [Fact]
    public void Profiles_ContainNoDangerousOrAdvancedTweaks()
    {
        foreach (var profile in Catalog.Profiles)
        foreach (var id in profile.TweakIds)
        {
            var tweak = Catalog.GetTweak(id);
            Assert.NotNull(tweak);
            Assert.True(tweak!.Risk is RiskLevel.Safe or RiskLevel.Moderate,
                $"Profile {profile.Id} contains {tweak.Risk} tweak {id}.");
        }
    }

    [Fact]
    public void TrilingualFields_AreComplete()
    {
        foreach (var t in Catalog.Tweaks)
        {
            Assert.False(string.IsNullOrWhiteSpace(t.TitleAr), $"{t.Id} TitleAr");
            Assert.False(string.IsNullOrWhiteSpace(t.TitleEn), $"{t.Id} TitleEn");
            Assert.False(string.IsNullOrWhiteSpace(t.TitleFr), $"{t.Id} TitleFr");
            Assert.False(string.IsNullOrWhiteSpace(t.DescAr), $"{t.Id} DescAr");
            Assert.False(string.IsNullOrWhiteSpace(t.DescEn), $"{t.Id} DescEn");
            Assert.False(string.IsNullOrWhiteSpace(t.DescFr), $"{t.Id} DescFr");
            Assert.Equal(t.TitleAr, t.Title("ar"));
            Assert.Equal(t.TitleFr, t.Title("fr"));
            Assert.Equal(t.TitleEn, t.Title("en"));
            Assert.Equal(t.TitleEn, t.Title("xx")); // unknown language falls back to English
        }
        foreach (var p in Catalog.Profiles)
        {
            Assert.False(string.IsNullOrWhiteSpace(p.TitleAr), $"{p.Id} TitleAr");
            Assert.False(string.IsNullOrWhiteSpace(p.TitleEn), $"{p.Id} TitleEn");
            Assert.False(string.IsNullOrWhiteSpace(p.TitleFr), $"{p.Id} TitleFr");
        }
    }

    [Fact]
    public void RequiredDangerousSpecials_Exist()
    {
        Assert.Contains(Catalog.Tweaks, t => t.Risk == RiskLevel.Dangerous
            && t.Operations.Any(o => o.SpecialId == "remove-edge"));
        Assert.Contains(Catalog.Tweaks, t => t.Risk == RiskLevel.Dangerous
            && t.Operations.Any(o => o.SpecialId == "remove-webview2"));
        var recall = Catalog.GetTweak("privacy-recall-off");
        Assert.NotNull(recall);
        Assert.Equal(26100, recall!.MinBuild);
        Assert.False(recall.IsSupportedOnBuild(22631));
        Assert.True(recall.IsSupportedOnBuild(26100));
    }

    private static TweakDefinition SampleTweak(string id, RiskLevel risk = RiskLevel.Safe) => new()
    {
        Id = id,
        Category = TweakCategory.Gaming,
        Risk = risk,
        TitleAr = "عنوان", TitleEn = "Title", TitleFr = "Titre",
        DescAr = "وصف", DescEn = "Description", DescFr = "Description",
        MinBuild = 10240,
        Operations = new List<TweakOperation>
        {
            new() { Kind = "Registry", Hive = "HKCU", Path = @"Software\Test", Name = "Value",
                    ValueKind = "DWord", AppliedValue = "1", RevertedValue = "0" }
        }
    };

    private static List<ProfileDefinition> SampleProfiles(params string[] firstProfileTweaks)
    {
        var profiles = new List<ProfileDefinition>();
        for (var i = 0; i < 6; i++)
        {
            profiles.Add(new ProfileDefinition
            {
                Id = $"profile-{i}",
                TitleAr = "ملف", TitleEn = "Profile", TitleFr = "Profil",
                DescAr = "وصف", DescEn = "Description", DescFr = "Description",
                TweakIds = i == 0 ? firstProfileTweaks.ToList() : new List<string> { "tweak-a" },
                IsDefault = i == 0
            });
        }
        return profiles;
    }

    [Fact]
    public void Validator_CatchesDuplicateTweakIds()
    {
        var tweaks = new List<TweakDefinition> { SampleTweak("tweak-a"), SampleTweak("tweak-a") };
        var errors = CatalogValidator.Validate(tweaks, SampleProfiles("tweak-a"));
        Assert.Contains(errors, e => e.Contains("Duplicate tweak id"));
    }

    [Fact]
    public void Validator_CatchesDangerousTweakInProfile()
    {
        var tweaks = new List<TweakDefinition>
        {
            SampleTweak("tweak-a"),
            SampleTweak("tweak-danger", RiskLevel.Dangerous)
        };
        var errors = CatalogValidator.Validate(tweaks, SampleProfiles("tweak-danger"));
        Assert.Contains(errors, e => e.Contains("Dangerous"));
    }

    [Fact]
    public void Validator_CatchesUnknownProfileReferenceAndBadOperation()
    {
        var bad = SampleTweak("tweak-a");
        bad.Operations[0].Hive = "HKXX";
        var errors = CatalogValidator.Validate(
            new List<TweakDefinition> { bad }, SampleProfiles("does-not-exist"));
        Assert.Contains(errors, e => e.Contains("unknown tweak"));
        Assert.Contains(errors, e => e.Contains("invalid hive"));
    }
}
