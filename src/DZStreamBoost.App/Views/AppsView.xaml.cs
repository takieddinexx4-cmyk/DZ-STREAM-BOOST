using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.Core;
using Microsoft.Win32;

namespace DZStreamBoost.App.Views;

public partial class AppsView : UserControl
{
    private readonly MainViewModel _vm;
    private readonly Dictionary<string, CheckBox> _boxes = new();
    private TextBlock _wingetStatus = null!;
    private TextBox _log = null!;

    public AppsView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
        Loaded += async (_, _) => await CheckWingetAsync();
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavApps", "AppsSub"));
        _wingetStatus = Ui.Text("…", "DzMutedText");
        Root.Children.Add(Ui.Wrap(
            _wingetStatus,
            Ui.Btn("⬇  " + _vm.L("InstallSelected"), "DzPrimaryButton", async (_, _) => await InstallAsync()),
            Ui.Btn("⬆  " + _vm.L("UpgradeAll"), "DzGlassButton", async (_, _) => await UpgradeAsync()),
            Ui.Btn(_vm.L("ExportList"), "DzGlassButton", (_, _) => ExportList()),
            Ui.Btn(_vm.L("ImportList"), "DzGlassButton", (_, _) => ImportList())));

        foreach (var group in _vm.AppInstall.Catalog.GroupBy(a => a.Category))
        {
            Root.Children.Add(new TextBlock
            {
                Text = group.Key, Style = Ui.Style("DzH2"), Margin = new Thickness(0, 10, 0, 8)
            });
            var wrap = new WrapPanel();
            foreach (var app in group)
            {
                var box = new CheckBox
                {
                    Style = Ui.Style("DzCheckBox"),
                    Content = new TextBlock
                    {
                        Text = $"{app.Name}\n{app.DescriptionEn}",
                        TextWrapping = TextWrapping.Wrap, MaxWidth = 260
                    }
                };
                _boxes[app.WingetId] = box;
                var card = Ui.Card(Ui.Stack(box, Ui.Badge(app.WingetId, "DzMuted")));
                card.Width = 310;
                card.Margin = new Thickness(0, 0, 12, 12);
                wrap.Children.Add(card);
            }
            Root.Children.Add(wrap);
        }

        _log = new TextBox
        {
            Style = Ui.Style("DzTextBox"), IsReadOnly = true, AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap, MinHeight = 110,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Root.Children.Add(Ui.Card(Ui.Stack(Ui.Text(_vm.L("Log"), "DzH3"), _log)));
        Ui.StaggerIn(_vm, Root);
    }

    private async Task CheckWingetAsync()
    {
        try
        {
            bool ok = await _vm.AppInstall.IsWingetAvailableAsync();
            _wingetStatus.Text = ok ? "✓ " + _vm.L("WingetOk") : "⚠ " + _vm.L("WingetMissing");
        }
        catch (Exception ex) { _wingetStatus.Text = "⚠ " + ex.Message; }
    }

    private List<AppPackage> Selected() => _vm.AppInstall.Catalog
        .Where(a => _boxes.TryGetValue(a.WingetId, out var b) && b.IsChecked == true).ToList();

    private async Task InstallAsync()
    {
        var selected = Selected();
        if (selected.Count == 0) { _vm.Toast(_vm.L("SelectSomething"), isError: true); return; }
        if (!ConfirmDialog.Ask(_vm, _vm.L("InstallSelected"),
                selected.Select(a => $"{a.Name}  ({a.WingetId})"), showBackupNotice: false)) return;
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            foreach (var app in selected)
            {
                var output = await _vm.AppInstall.InstallAsync(app, _vm.ProgressReporter);
                _log.AppendText($"{app.Name}: {output}\n");
                _log.ScrollToEnd();
            }
            _vm.Toast(_vm.L("Done"));
        });
    }

    private async Task UpgradeAsync()
    {
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var output = await _vm.AppInstall.UpgradeAllAsync(_vm.ProgressReporter);
            _log.AppendText(output + "\n");
            _log.ScrollToEnd();
            _vm.Toast(_vm.L("Done"));
        });
    }

    private void ExportList()
    {
        var dlg = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "dz-apps.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(
                Selected().Select(a => a.WingetId).ToList(),
                new JsonSerializerOptions { WriteIndented = true }));
            _vm.Toast(_vm.L("Saved"));
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }

    private void ImportList()
    {
        var dlg = new OpenFileDialog { Filter = "JSON (*.json)|*.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var ids = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(dlg.FileName))
                      ?? new List<string>();
            foreach (var (id, box) in _boxes) box.IsChecked = ids.Contains(id);
            _vm.Toast(_vm.L("Done") + $": {ids.Count}");
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }
}
