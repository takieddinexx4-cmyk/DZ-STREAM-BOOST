using System.Windows;
using System.Windows.Controls;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Views;

public partial class TweaksView : UserControl
{
    private readonly MainViewModel _vm;
    private readonly Dictionary<string, TweakState> _states = new();
    private readonly Dictionary<string, bool> _desired = new(); // tweakId -> want applied
    private TextBox _search = null!;
    private ComboBox _cat = null!, _risk = null!, _state = null!;
    private StackPanel _list = null!;
    private TextBlock _pending = null!;
    private bool _loading;

    public TweaksView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
        Loaded += async (_, _) => await LoadStatesAsync();
    }

    private IEnumerable<TweakDefinition> VisibleTweaks =>
        Catalog.Tweaks.Where(t => !_vm.SimpleMode || t.Risk != RiskLevel.Dangerous);

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavTweaks", "TweaksSub"));

        var banner = new Border
        {
            CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 14, 10),
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x2B, 0x1E, 0x08)),
            BorderBrush = Ui.Brush("DzWarning"), BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 14),
            Child = Ui.Text("⚠  " + _vm.L("DangerBanner"))
        };
        Root.Children.Add(banner);

        _search = new TextBox
        {
            Style = Ui.Style("DzTextBox"), MinWidth = 240,
            ToolTip = _vm.L("Search")
        };
        _search.TextChanged += (_, _) => RenderList();
        _cat = FilterCombo(new[] { _vm.L("All") }.Concat(
            Enum.GetValues<TweakCategory>().Select(c => _vm.L(Ui.CategoryKey(c)))));
        _risk = FilterCombo(new[] { _vm.L("All") }.Concat(
            Enum.GetValues<RiskLevel>().Select(r => _vm.L(Ui.RiskKey(r)))));
        _state = FilterCombo(new[] { _vm.L("All") }.Concat(
            Enum.GetValues<TweakState>().Select(s => _vm.L(Ui.StateKey(s)))));
        _pending = Ui.Text("", "DzMutedText");

        Root.Children.Add(Ui.Wrap(
            _search,
            Ui.Text(_vm.L("FilterCategory"), "DzMutedText"), _cat,
            Ui.Text(_vm.L("FilterRisk"), "DzMutedText"), _risk,
            Ui.Text(_vm.L("FilterState"), "DzMutedText"), _state,
            Ui.Btn("⟳  " + _vm.L("Refresh"), "DzGlassButton", async (_, _) => await LoadStatesAsync()),
            Ui.Btn("▶  " + _vm.L("ApplySelected"), "DzPrimaryButton", async (_, _) => await ApplyPendingAsync()),
            _pending));

        _list = new StackPanel();
        Root.Children.Add(_list);
        RenderList();
        Ui.StaggerIn(_vm, Root);
    }

    private ComboBox FilterCombo(IEnumerable<string> items)
    {
        var c = new ComboBox { Style = Ui.Style("DzComboBox"), ItemsSource = items.ToList(), SelectedIndex = 0 };
        c.SelectionChanged += (_, _) => RenderList();
        return c;
    }

    private async Task LoadStatesAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            foreach (var t in VisibleTweaks)
            {
                try { _states[t.Id] = await _vm.Engine.GetStateAsync(t); }
                catch { _states[t.Id] = TweakState.Unknown; }
            }
        }
        finally { _loading = false; RenderList(); }
    }

    private bool Matches(TweakDefinition t)
    {
        var q = _search.Text?.Trim() ?? "";
        if (q.Length > 0 &&
            !t.Title(_vm.Language).Contains(q, StringComparison.OrdinalIgnoreCase) &&
            !t.Description(_vm.Language).Contains(q, StringComparison.OrdinalIgnoreCase) &&
            !t.Id.Contains(q, StringComparison.OrdinalIgnoreCase))
            return false;
        if (_cat.SelectedIndex > 0 && (int)t.Category != _cat.SelectedIndex - 1) return false;
        if (_risk.SelectedIndex > 0 && (int)t.Risk != _risk.SelectedIndex - 1) return false;
        if (_state.SelectedIndex > 0)
        {
            var st = _states.TryGetValue(t.Id, out var s) ? s : TweakState.Unknown;
            if ((int)st != _state.SelectedIndex - 1) return false;
        }
        return true;
    }

    private void RenderList()
    {
        if (_list is null) return;
        _list.Children.Clear();
        foreach (var t in VisibleTweaks.Where(Matches))
        {
            var tweak = t;
            var state = _states.TryGetValue(t.Id, out var s) ? s : TweakState.Unknown;
            bool applied = state == TweakState.Applied;
            bool desired = _desired.TryGetValue(t.Id, out var d) ? d : applied;

            var badges = Ui.Wrap(Ui.Badge(_vm.L(Ui.CategoryKey(t.Category)), "DzViolet"),
                                 Ui.Badge(_vm.L(Ui.RiskKey(t.Risk)), Ui.RiskBrush(t.Risk)),
                                 Ui.Badge(_vm.L(Ui.StateKey(state)),
                                     applied ? "DzAccent" : "DzMuted"));
            if (t.RequiresAdmin) badges.Children.Add(Ui.Badge(_vm.L("RequiresAdmin"), "DzWarning"));
            if (t.RequiresReboot) badges.Children.Add(Ui.Badge(_vm.L("RequiresReboot"), "DzWarning"));

            var toggle = new CheckBox
            {
                Style = Ui.Style("DzToggle"), IsChecked = desired,
                IsEnabled = state != TweakState.Unsupported,
                Margin = new Thickness(14, 0, 0, 0)
            };
            toggle.Checked += (_, _) => SetDesired(tweak, true);
            toggle.Unchecked += (_, _) => SetDesired(tweak, false);

            var textCol = Ui.Stack(Ui.Text(t.Title(_vm.Language), "DzH3"),
                                   Ui.Text(t.Description(_vm.Language), "DzMutedText"), badges);
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(textCol, 0); Grid.SetColumn(toggle, 1);
            row.Children.Add(textCol); row.Children.Add(toggle);
            var card = Ui.Card(row);
            if (t.Risk == RiskLevel.Dangerous)
                card.BorderBrush = Ui.Brush("DzDanger");
            _list.Children.Add(card);
        }
        UpdatePending();
    }

    private void SetDesired(TweakDefinition t, bool want)
    {
        var state = _states.TryGetValue(t.Id, out var s) ? s : TweakState.Unknown;
        bool applied = state == TweakState.Applied;
        if (want == applied) _desired.Remove(t.Id);
        else _desired[t.Id] = want;
        UpdatePending();
    }

    private void UpdatePending() =>
        _pending.Text = _desired.Count == 0 ? "" : $"{_desired.Count} {_vm.L("PendingChanges")}";

    private async Task ApplyPendingAsync()
    {
        if (_desired.Count == 0) { _vm.Toast(_vm.L("SelectSomething"), isError: true); return; }
        var toApply = _desired.Where(kv => kv.Value)
            .Select(kv => Catalog.GetTweak(kv.Key)).Where(t => t is not null)
            .Cast<TweakDefinition>().ToList();
        var toRevert = _desired.Where(kv => !kv.Value)
            .Select(kv => Catalog.GetTweak(kv.Key)).Where(t => t is not null)
            .Cast<TweakDefinition>().ToList();
        var lines = toApply.Select(t => "＋ " + t.Title(_vm.Language))
            .Concat(toRevert.Select(t => "－ " + t.Title(_vm.Language)));
        bool dangerous = toApply.Concat(toRevert).Any(t => t.Risk == RiskLevel.Dangerous);
        if (!ConfirmDialog.Ask(_vm, _vm.L("PreviewTitle"), lines, dangerous)) return;

        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            if (toApply.Count > 0)
            {
                var r = await _vm.Engine.ApplyAsync(toApply, revert: false, _vm.ProgressReporter);
                _vm.ShowApplyResult(r);
            }
            if (toRevert.Count > 0)
            {
                var r = await _vm.Engine.ApplyAsync(toRevert, revert: true, _vm.ProgressReporter);
                _vm.ShowApplyResult(r);
            }
            _desired.Clear();
        });
        await LoadStatesAsync();
    }
}
