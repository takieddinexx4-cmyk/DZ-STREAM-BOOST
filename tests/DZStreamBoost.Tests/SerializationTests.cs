using System.Text.Json;
using DZStreamBoost.Core;
using Xunit;

namespace DZStreamBoost.Tests;

public class SerializationTests
{
    [Fact]
    public void BackupRecord_JsonRoundtrip()
    {
        var record = new BackupRecord
        {
            Id = "20261212-010000-abc",
            CreatedUtc = new DateTime(2026, 12, 12, 1, 0, 0, DateTimeKind.Utc),
            Description = "Apply gaming profile",
            WasRevert = false,
            TweakIds = new List<string> { "gaming-game-mode", "svc-sysmain" },
            Entries = new List<BackupEntry>
            {
                new() { TweakId = "gaming-game-mode", Kind = "Registry",
                        Target = @"HKCU\Software\Microsoft\GameBar:AllowAutoGameMode",
                        OriginalValue = "0", Existed = true },
                new() { TweakId = "svc-sysmain", Kind = "Service", Target = "SysMain",
                        OriginalValue = "Automatic", Existed = true },
                new() { TweakId = "gaming-game-mode", Kind = "Registry",
                        Target = @"HKCU\Software\New:Value", OriginalValue = null, Existed = false }
            }
        };

        var json = JsonSerializer.Serialize(record);
        var back = JsonSerializer.Deserialize<BackupRecord>(json);

        Assert.NotNull(back);
        Assert.Equal(record.Id, back!.Id);
        Assert.Equal(record.CreatedUtc, back.CreatedUtc);
        Assert.Equal(record.Description, back.Description);
        Assert.Equal(record.WasRevert, back.WasRevert);
        Assert.Equal(record.TweakIds, back.TweakIds);
        Assert.Equal(3, back.Entries.Count);
        Assert.Equal("0", back.Entries[0].OriginalValue);
        Assert.True(back.Entries[0].Existed);
        Assert.Null(back.Entries[2].OriginalValue);
        Assert.False(back.Entries[2].Existed);
    }

    [Fact]
    public void ProfileExport_JsonRoundtrip()
    {
        var export = new ProfileExport
        {
            TweakIds = new List<string> { "gaming-game-mode", "privacy-advertising-id" },
            AppWingetIds = new List<string> { "OBSProject.OBSStudio", "Valve.Steam" },
            Settings = new AppSettings
            {
                Language = "fr",
                ReducedMotion = true,
                SimpleMode = false,
                LastProfileId = "gaming-streaming",
                CrashReportsOptIn = true
            }
        };

        var json = JsonSerializer.Serialize(export);
        var back = JsonSerializer.Deserialize<ProfileExport>(json);

        Assert.NotNull(back);
        Assert.Equal("DZ STREAM BOOST", back!.App);
        Assert.Equal("1.0.0-beta.1", back.Version);
        Assert.Equal(export.TweakIds, back.TweakIds);
        Assert.Equal(export.AppWingetIds, back.AppWingetIds);
        Assert.NotNull(back.Settings);
        Assert.Equal("fr", back.Settings!.Language);
        Assert.True(back.Settings.ReducedMotion);
        Assert.False(back.Settings.SimpleMode);
        Assert.Equal("gaming-streaming", back.Settings.LastProfileId);
        Assert.True(back.Settings.CrashReportsOptIn);
    }

    [Fact]
    public void AppSettings_DefaultsAreArabicSimpleModeNoCrashReports()
    {
        var settings = new AppSettings();
        Assert.Equal("ar", settings.Language);
        Assert.True(settings.SimpleMode);
        Assert.False(settings.CrashReportsOptIn);
        Assert.False(settings.ReducedMotion);
        Assert.Null(settings.LastProfileId);
    }
}
