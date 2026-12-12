using System.Windows;
using System.Windows.Controls;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Views;

public partial class ProfilesView : UserControl
{
    private readonly MainViewModel _vm;

    public ProfilesView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavProfiles", "ProfilesSub"));
        Root.Children.Add(Ui.Wrap(
            Ui.Btn("↩  " + _vm.L("UndoLast"), "DzGlassButton", async (_, _) => await UndoAsync())));

        var grid = new WrapPanel();
        foreach (var profile in Catalog.Profiles)
        {
            var p = profile;
            var tweaks = p.TweakIds.Select(Catalog.GetTweak).Where(t => t is not null)
                .Cast<TweakDefinition>().ToList();
            var dangerous = tweaks.Any(t => t.Risk == RiskLevel.Dangerous);
            var content = Ui.Stack(
                Ui.Text(p.Title(_vm.Language), "DzH2"),
                Ui.Text(p.Description(_vm.Language), "DzMutedText"),
                Ui.Wrap(
                    Ui.Badge($"{tweaks.Count} {_vm.L("TweaksCount")}", "DzAccent2"),
                    dangerous ? Ui.Badge("⚠ " + _vm.L("RiskDangerous"), "DzDanger")
                              : Ui.Badge(_vm.L("RiskSafe"), "DzAccent")),
                Ui.Wrap(
                    Ui.Btn(_vm.L("PreviewPlan"), "DzGlassButton", (_, _) => Preview(p, tweaks)),
                    Ui.Btn("▶  " + _vm.L("ApplyProfile"), "DzPrimaryButton",
                        async (_, _) => await ApplyAsync(p, tweaks))));
            var card = Ui.Card(content);
            card.Width = 340;
            card.Margin = new Thickness(0, 0, 14, 14);
            grid.Children.Add(card);
        }
        Root.Children.Add(grid);
        Ui.StaggerIn(_vm, Root);
    }

    private void Preview(ProfileDefinition p, List<TweakDefinition> tweaks) =>
        ConfirmDialog.Ask(_vm, p.Title(_vm.Language),
            tweaks.Select(t => $"{t.Title(_vm.Language)}  [{_vm.L(Ui.RiskKey(t.Risk))}]"),
            dangerous: tweaks.Any(t => t.Risk == RiskLevel.Dangerous));

    private async Task ApplyAsync(ProfileDefinition p, List<TweakDefinition> tweaks)
    {
        if (tweaks.Count == 0) { _vm.Toast(_vm.L("SelectSomething"), isError: true); return; }
        var ok = ConfirmDialog.Ask(_vm, _vm.L("PreviewTitle") + " — " + p.Title(_vm.Language),
            tweaks.Select(t => $"{t.Title(_vm.Language)}  [{_vm.L(Ui.RiskKey(t.Risk))}]"),
            dangerous: tweaks.Any(t => t.Risk == RiskLevel.Dangerous));
        if (!ok) return;
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var result = await _vm.Engine.ApplyAsync(tweaks, revert: false, _vm.ProgressReporter);
            _vm.Settings.LastProfileId = p.Id;
            _vm.SaveSettings();
            _vm.ShowApplyResult(result);
        });
    }

    private async Task UndoAsync()
    {
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var result = await _vm.Engine.UndoLastAsync(_vm.ProgressReporter);
            _vm.ShowApplyResult(result);
        });
    }
}
