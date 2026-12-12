using System.Windows;
using System.Windows.Controls;
using DZStreamBoost.App.Services;
using DZStreamBoost.App.ViewModels;

namespace DZStreamBoost.App.Views;

public partial class SettingsView : UserControl
{
    private readonly MainViewModel _vm;

    public SettingsView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
    }

    private UIElement ToggleRow(string labelKey, bool value, Action<bool> onChange,
                                string? noteKey = null)
    {
        var toggle = new CheckBox { Style = Ui.Style("DzToggle"), IsChecked = value };
        toggle.Checked += (_, _) => onChange(true);
        toggle.Unchecked += (_, _) => onChange(false);
        var left = Ui.Stack(Ui.Text(_vm.L(labelKey), "DzH3"));
        if (noteKey is not null) left.Children.Add(Ui.Text(_vm.L(noteKey), "DzMutedText"));
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(left, 0); Grid.SetColumn(toggle, 1);
        g.Children.Add(left); g.Children.Add(toggle);
        return g;
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavSettings", "SettingsSub"));

        // Language (live switch, RTL for Arabic)
        var langRow = Ui.Wrap(
            LangButton("العربية", "ar"), LangButton("English", "en"), LangButton("Français", "fr"));
        Root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text(_vm.L("Language"), "DzH2"), langRow)));

        // Interface mode + motion + crash reports
        var prefs = Ui.Stack(Ui.Text(_vm.L("InterfaceMode"), "DzH2"));
        prefs.Children.Add(ToggleRow("ModeAdvanced", !_vm.SimpleMode, advanced =>
        {
            _vm.SetSimpleMode(!advanced);
            _vm.Toast(advanced ? _vm.L("ModeAdvanced") : _vm.L("ModeSimple"));
        }));
        prefs.Children.Add(new Separator { Margin = new Thickness(0, 12, 0, 12), Opacity = 0.25 });
        prefs.Children.Add(ToggleRow("ReducedMotion", _vm.Settings.ReducedMotion, v =>
        {
            _vm.Settings.ReducedMotion = v;
            _vm.SaveSettings();
        }));
        prefs.Children.Add(new Separator { Margin = new Thickness(0, 12, 0, 12), Opacity = 0.25 });
        prefs.Children.Add(ToggleRow("CrashReports", _vm.Settings.CrashReportsOptIn, v =>
        {
            _vm.Settings.CrashReportsOptIn = v;
            _vm.SaveSettings();
        }, noteKey: "CrashNote"));
        Root.Children.Add(Ui.Card(prefs));

        // Updates + elevation
        var system = Ui.Stack(
            Ui.Text(_vm.IsAdmin ? "🛡 " + _vm.L("AdminYes") : _vm.L("AdminNo"), "DzH3"),
            Ui.Wrap(
                Ui.Btn("⬆  " + _vm.L("CheckUpdates"), "DzGlassButton",
                    async (_, _) => await CheckUpdatesAsync()),
                Ui.Btn("🛡  " + _vm.L("RestartAdmin"), "DzPrimaryButton",
                    (_, _) => RestartAsAdmin())));
        Root.Children.Add(Ui.Card(system));
        Ui.StaggerIn(_vm, Root);
    }

    private Button LangButton(string label, string lang) =>
        Ui.Btn((_vm.Language == lang ? "● " : "○ ") + label,
            _vm.Language == lang ? "DzPrimaryButton" : "DzGlassButton",
            (_, _) => _vm.SetLanguage(lang));

    private async Task CheckUpdatesAsync()
    {
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var message = await _vm.Updates.CheckForUpdateAsync();
            _vm.Toast(message);
        });
    }

    private void RestartAsAdmin()
    {
        if (_vm.IsAdmin) { _vm.Toast(_vm.L("AlreadyAdmin")); return; }
        try
        {
            if (ElevationHelper.RestartAsAdmin())
                Application.Current.Shutdown();
            else
                _vm.Toast(_vm.L("Error"), isError: true);
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }
}
