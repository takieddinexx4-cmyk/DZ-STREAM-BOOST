using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Services;

/// <summary>
/// Command-line interface. Backup is mandatory for every mutating command
/// (the engine enforces restore point + backup; there is no bypass flag).
/// Exit codes: 0 ok, 1 failure, 2 usage error.
/// </summary>
public static class CliHandler
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static bool TryHandle(string[] args)
    {
        if (args.Length == 0 || !args[0].StartsWith("--", StringComparison.Ordinal))
            return false;

        var code = RunAsync(args).GetAwaiter().GetResult();
        Environment.ExitCode = code;
        return true;
    }

    private static async Task<int> RunAsync(string[] args)
    {
        var progress = new Progress<string>(m => Console.WriteLine(m));
        try
        {
            switch (args[0])
            {
                case "--smoke-test":
                    // CI launch smoke test: build the real main window so XAML
                    // resource/style errors fail CI instead of the user's PC.
                    var vm = new ViewModels.MainViewModel();
                    vm.ApplyLanguageDictionary();
                    var window = new MainWindow(vm);
                    window.Show();
                    window.Close();
                    Console.WriteLine("DZ STREAM BOOST smoke test OK");
                    AppLog.Info("Smoke test run.");
                    return 0;

                case "--list-tweaks":
                    foreach (var t in Catalog.Tweaks)
                        Console.WriteLine($"{t.Id}\t{t.Category}\t{t.Risk}\t{t.Title("en")}");
                    return 0;

                case "--apply-profile":
                {
                    if (args.Length < 2) return Usage("--apply-profile <profile-id>");
                    var profile = Catalog.GetProfile(args[1]);
                    if (profile is null) { Console.Error.WriteLine($"Unknown profile '{args[1]}'."); return 2; }
                    var tweaks = profile.TweakIds
                        .Select(id => Catalog.GetTweak(id)).Where(t => t is not null)
                        .Cast<TweakDefinition>().ToList();
                    var result = await new TweakEngine().ApplyAsync(tweaks, revert: false, progress)
                        .ConfigureAwait(false);
                    Console.WriteLine(result.Message);
                    foreach (var e in result.Details) Console.Error.WriteLine(e);
                    return result.Success ? 0 : 1;
                }

                case "--apply-tweaks":
                {
                    if (args.Length < 2) return Usage("--apply-tweaks id1,id2,…");
                    var ids = args[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    var tweaks = new List<TweakDefinition>();
                    foreach (var id in ids)
                    {
                        var t = Catalog.GetTweak(id);
                        if (t is null) { Console.Error.WriteLine($"Unknown tweak '{id}'."); return 2; }
                        tweaks.Add(t);
                    }
                    var result = await new TweakEngine().ApplyAsync(tweaks, revert: false, progress)
                        .ConfigureAwait(false);
                    Console.WriteLine(result.Message);
                    foreach (var e in result.Details) Console.Error.WriteLine(e);
                    return result.Success ? 0 : 1;
                }

                case "--revert-last":
                {
                    var result = await new TweakEngine().UndoLastAsync(progress).ConfigureAwait(false);
                    Console.WriteLine(result.Message);
                    foreach (var e in result.Details) Console.Error.WriteLine(e);
                    return result.Success ? 0 : 1;
                }

                case "--export-profile":
                {
                    if (args.Length < 2) return Usage("--export-profile <path>");
                    var export = new ProfileExport
                    {
                        App = "DZ STREAM BOOST",
                        Version = UpdateService.CurrentVersion,
                        TweakIds = Catalog.Tweaks
                            .Where(t => new TweakEngine().GetStateAsync(t).GetAwaiter().GetResult() == TweakState.Applied)
                            .Select(t => t.Id).ToList(),
                        AppWingetIds = new List<string>(),
                        Settings = SettingsStore.Load(),
                    };
                    await File.WriteAllTextAsync(args[1], JsonSerializer.Serialize(export, Json))
                        .ConfigureAwait(false);
                    Console.WriteLine($"Exported {export.TweakIds.Count} applied tweak(s) to {args[1]}");
                    return 0;
                }

                case "--import-profile":
                {
                    if (args.Length < 2) return Usage("--import-profile <path>");
                    var export = JsonSerializer.Deserialize<ProfileExport>(
                        await File.ReadAllTextAsync(args[1]).ConfigureAwait(false));
                    if (export is null || export.App != "DZ STREAM BOOST")
                    { Console.Error.WriteLine("Not a DZ STREAM BOOST profile export."); return 2; }
                    var tweaks = export.TweakIds
                        .Select(id => Catalog.GetTweak(id)).Where(t => t is not null)
                        .Cast<TweakDefinition>().ToList();
                    // Import applies through the engine: mandatory restore point + backup, no bypass.
                    var result = await new TweakEngine().ApplyAsync(tweaks, revert: false, progress)
                        .ConfigureAwait(false);
                    Console.WriteLine(result.Message);
                    if (export.Settings is not null) SettingsStore.Save(export.Settings);
                    return result.Success ? 0 : 1;
                }

                default:
                    return Usage("--smoke-test | --list-tweaks | --apply-profile <id> | " +
                                 "--apply-tweaks id,id | --revert-last | " +
                                 "--export-profile <path> | --import-profile <path>");
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            AppLog.Error($"CLI {args[0]} failed: {ex}");
            return 1;
        }
    }

    private static int Usage(string usage)
    {
        Console.Error.WriteLine("Usage: DZStreamBoost " + usage);
        return 2;
    }
}
