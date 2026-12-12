using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.Core;
using Microsoft.Win32;

namespace DZStreamBoost.App.Views;

public partial class BackupView : UserControl
{
    private readonly MainViewModel _vm;
    private StackPanel _list = null!;

    public BackupView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
        Loaded += (_, _) => Refresh();
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavBackup", "BackupSub"));
        Root.Children.Add(Ui.Wrap(
            Ui.Btn("⟳  " + _vm.L("Refresh"), "DzGlassButton", (_, _) => Refresh()),
            Ui.Btn("↩  " + _vm.L("UndoLast"), "DzPrimaryButton", async (_, _) => await UndoAsync()),
            Ui.Btn(_vm.L("ExportProfile"), "DzGlassButton", async (_, _) => await ExportAsync()),
            Ui.Btn(_vm.L("ImportProfile"), "DzGlassButton", async (_, _) => await ImportAsync())));
        var note = new Border
        {
            CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 14, 10),
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x10, 0x25, 0x1C)),
            BorderBrush = Ui.Brush("DzAccent"), BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 14),
            Child = Ui.Text("🛡  " + _vm.L("RestorePointNote"))
        };
        Root.Children.Add(note);
        _list = new StackPanel();
        Root.Children.Add(_list);
        Ui.StaggerIn(_vm, Root);
    }

    private void Refresh()
    {
        _list.Children.Clear();
        try
        {
            var backups = _vm.Engine.ListBackups();
            if (backups.Count == 0)
            {
                _list.Children.Add(Ui.Text(_vm.L("NoBackups"), "DzMutedText"));
                return;
            }
            foreach (var b in backups)
            {
                _list.Children.Add(Ui.Card(Ui.Stack(
                    Ui.Text(Ui.Fmt(b.Description), "DzH3"),
                    Ui.Text(b.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), "DzMutedText"),
                    Ui.Wrap(
                        Ui.Badge($"{b.TweakCount} {_vm.L("TweaksCount")}", "DzAccent2"),
                        Ui.Badge(Ui.Fmt(b.Id), "DzMuted")),
                    Ui.Text(Ui.Fmt(b.Path), "DzMutedText"))));
            }
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }

    private async Task UndoAsync()
    {
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var r = await _vm.Engine.UndoLastAsync(_vm.ProgressReporter);
            _vm.ShowApplyResult(r);
        });
        Refresh();
    }

    private async Task ExportAsync()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "JSON (*.json)|*.json", FileName = "dz-stream-boost-profile.json"
        };
        if (dlg.ShowDialog() != true) return;
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var applied = new List<string>();
            foreach (var t in Catalog.Tweaks)
            {
                try
                {
                    if (await _vm.Engine.GetStateAsync(t) == TweakState.Applied)
                        applied.Add(t.Id);
                }
                catch { /* unknown state is not exported as applied */ }
            }
            var export = new ProfileExport
            {
                App = "DZ STREAM BOOST",
                Version = "1.0.0-beta.2",
                TweakIds = applied,
                AppWingetIds = new List<string>(),
                Settings = _vm.Settings
            };
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(export,
                new JsonSerializerOptions { WriteIndented = true }));
            _vm.Toast(_vm.L("Saved") + $": {applied.Count} {_vm.L("TweaksCount")}");
        });
    }

    private async Task ImportAsync()
    {
        var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
        if (dlg.ShowDialog() != true) return;
        ProfileExport? import;
        try
        {
            import = JsonSerializer.Deserialize<ProfileExport>(File.ReadAllText(dlg.FileName));
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); return; }
        if (import is null) { _vm.Toast(_vm.L("Error"), isError: true); return; }

        var tweaks = import.TweakIds.Select(Catalog.GetTweak).Where(t => t is not null)
            .Cast<TweakDefinition>().ToList();
        if (tweaks.Count == 0) { _vm.Toast(_vm.L("SelectSomething"), isError: true); return; }
        bool dangerous = tweaks.Any(t => t.Risk == RiskLevel.Dangerous);
        if (!ConfirmDialog.Ask(_vm, _vm.L("ImportProfile"),
                tweaks.Select(t => $"{t.Title(_vm.Language)}  [{_vm.L(Ui.RiskKey(t.Risk))}]"),
                dangerous)) return;
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var r = await _vm.Engine.ApplyAsync(tweaks, revert: false, _vm.ProgressReporter);
            _vm.ShowApplyResult(r);
        });
        Refresh();
    }
}
