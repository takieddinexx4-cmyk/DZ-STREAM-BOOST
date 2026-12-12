using System.Windows;
using System.Windows.Controls;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.Core;
using Microsoft.Win32;

namespace DZStreamBoost.App.Views;

public partial class FixesView : UserControl
{
    private readonly MainViewModel _vm;
    private TextBox _log = null!;
    private TextBlock _scriptMeta = null!;
    private TextBox _scriptContent = null!;
    private ScriptInfo? _script;

    public FixesView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavFixes", "FixesSub"));

        var wrap = new WrapPanel();
        foreach (var action in _vm.Fixes.Actions)
        {
            var a = action;
            var badges = Ui.Wrap();
            if (a.RequiresAdmin) badges.Children.Add(Ui.Badge(_vm.L("RequiresAdmin"), "DzWarning"));
            if (a.Dangerous) badges.Children.Add(Ui.Badge("⚠ " + _vm.L("RiskDangerous"), "DzDanger"));
            var card = Ui.Card(Ui.Stack(
                Ui.Text(a.TitleEn, "DzH3"),
                Ui.Text(a.DescriptionEn, "DzMutedText"),
                badges,
                Ui.Wrap(Ui.Btn("▶  " + _vm.L("Run"),
                    a.Dangerous ? "DzDangerButton" : "DzPrimaryButton",
                    async (_, _) => await RunFixAsync(a)))));
            card.Width = 340;
            card.Margin = new Thickness(0, 0, 12, 12);
            wrap.Children.Add(card);
        }
        Root.Children.Add(wrap);

        // Fresh-Windows wizard checklist (ordered, honest guidance; actions live in their pages)
        var steps = new[]
        {
            "1. Windows Update — install all updates, then restart.",
            "2. GPU driver — install the latest driver from NVIDIA / AMD / Intel.",
            "3. Profiles — apply Gaming + Streaming (with mandatory backup).",
            "4. Apps — install OBS / streaming tools via winget.",
            "5. Startup & Services — disable unneeded startup programs.",
            "6. Network — test DNS and apply the fastest server.",
            "7. Dashboard — measure FPS before/after and export the report."
        };
        var wizard = Ui.Stack(Ui.Text(_vm.L("WizardTitle"), "DzH2"),
                              Ui.Text(_vm.L("WizardSub"), "DzMutedText"));
        foreach (var step in steps)
            wizard.Children.Add(new CheckBox
            {
                Style = Ui.Style("DzCheckBox"),
                Content = new TextBlock { Text = step, TextWrapping = TextWrapping.Wrap }
            });
        Root.Children.Add(Ui.Card(wizard));

        // Script runner
        _scriptMeta = Ui.Text("—", "DzMutedText");
        _scriptContent = new TextBox
        {
            Style = Ui.Style("DzTextBox"), IsReadOnly = true, AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap, MinHeight = 140, MaxHeight = 260,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new System.Windows.Media.FontFamily("Consolas, Cascadia Mono")
        };
        Root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text(_vm.L("ScriptTitle"), "DzH2"),
            Ui.Text(_vm.L("ScriptSub"), "DzMutedText"),
            Ui.Wrap(
                Ui.Btn(_vm.L("PickFile"), "DzGlassButton", (_, _) => PickScript()),
                Ui.Btn("▶  " + _vm.L("Run"), "DzDangerButton", async (_, _) => await RunScriptAsync())),
            _scriptMeta, _scriptContent)));

        _log = new TextBox
        {
            Style = Ui.Style("DzTextBox"), IsReadOnly = true, AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap, MinHeight = 110,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Root.Children.Add(Ui.Card(Ui.Stack(Ui.Text(_vm.L("Log"), "DzH3"), _log)));
        Ui.StaggerIn(_vm, Root);
    }

    private async Task RunFixAsync(FixAction action)
    {
        if (action.Dangerous &&
            !ConfirmDialog.Ask(_vm, action.TitleEn, new[] { action.DescriptionEn },
                dangerous: true))
            return;
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var output = await _vm.Fixes.RunAsync(action, _vm.ProgressReporter);
            _log.AppendText($"[{action.TitleEn}]\n{output}\n");
            _log.ScrollToEnd();
            _vm.Toast(_vm.L("Done") + ": " + action.TitleEn);
        });
    }

    private void PickScript()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Scripts (*.ps1;*.bat;*.cmd;*.reg)|*.ps1;*.bat;*.cmd;*.reg|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _script = _vm.Scripts.Inspect(dlg.FileName);
            _scriptMeta.Text = $"{_script.Path}\nSHA-256: {_script.Sha256}\n{_script.SizeBytes} bytes";
            _scriptContent.Text = _script.Content;
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }

    private async Task RunScriptAsync()
    {
        if (_script is null) { _vm.Toast(_vm.L("SelectSomething"), isError: true); return; }
        if (!ConfirmDialog.Ask(_vm, _vm.L("ScriptTitle"),
                new[] { _script.Path, "SHA-256: " + _script.Sha256 }, dangerous: true))
            return;
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var output = await _vm.Scripts.RunAsync(_script, _vm.ProgressReporter);
            _log.AppendText(output + "\n");
            _log.ScrollToEnd();
            _vm.Toast(_vm.L("Done"));
        });
    }
}
