using System.Windows;
using System.Windows.Controls;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Views;

public partial class StartupServicesView : UserControl
{
    private readonly MainViewModel _vm;
    private StackPanel _startupList = null!, _serviceList = null!;

    public StartupServicesView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
        Loaded += (_, _) => Refresh();
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavStartup"));
        Root.Children.Add(Ui.Wrap(
            Ui.Btn("⟳  " + _vm.L("Refresh"), "DzGlassButton", (_, _) => Refresh())));
        Root.Children.Add(Ui.Text(_vm.L("StartupTitle"), "DzH2"));
        _startupList = new StackPanel { Margin = new Thickness(0, 8, 0, 18) };
        Root.Children.Add(_startupList);
        Root.Children.Add(Ui.Text(_vm.L("ServicesTitle"), "DzH2"));
        _serviceList = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        Root.Children.Add(_serviceList);
        Ui.StaggerIn(_vm, Root);
    }

    private void Refresh()
    {
        _startupList.Children.Clear();
        _serviceList.Children.Clear();
        try
        {
            foreach (var entry in _vm.Startup.ListStartup())
            {
                var e = entry;
                var toggle = new CheckBox
                {
                    Style = Ui.Style("DzToggle"), IsChecked = e.Enabled,
                    Margin = new Thickness(14, 0, 0, 0)
                };
                toggle.Checked += async (_, _) => await SetStartupAsync(e, true, toggle);
                toggle.Unchecked += async (_, _) => await SetStartupAsync(e, false, toggle);
                var row = Row(Ui.Stack(
                    Ui.Text(Ui.Fmt(e.Name), "DzH3"),
                    Ui.Text(Ui.Fmt(e.Command), "DzMutedText"),
                    Ui.Wrap(Ui.Badge(Ui.Fmt(e.Location), "DzViolet"),
                            Ui.Badge(e.Enabled ? _vm.L("Enabled") : _vm.L("Disabled"),
                                     e.Enabled ? "DzAccent" : "DzMuted"))), toggle);
                _startupList.Children.Add(Ui.Card(row));
            }
            if (_startupList.Children.Count == 0)
                _startupList.Children.Add(Ui.Text("—", "DzMutedText"));

            foreach (var svc in _vm.Startup.ListCuratedServices())
            {
                var s = svc;
                var combo = new ComboBox
                {
                    Style = Ui.Style("DzComboBox"), MinWidth = 150,
                    ItemsSource = new[] { "Automatic", "Manual", "Disabled" },
                    SelectedItem = new[] { "Automatic", "Manual", "Disabled" }
                        .FirstOrDefault(m => string.Equals(m, s.StartMode,
                            StringComparison.OrdinalIgnoreCase)) ?? "Manual"
                };
                var apply = Ui.Btn(_vm.L("Apply"), "DzPrimaryButton", async (_, _) =>
                {
                    await _vm.RunBusyAsync(_vm.L("Working"), async () =>
                    {
                        await _vm.Startup.SetServiceStartModeAsync(s.Name, combo.SelectedItem?.ToString() ?? "Manual");
                        _vm.Toast(_vm.L("Done") + ": " + s.Name);
                    });
                    Refresh();
                });
                var controls = Ui.Wrap(Ui.Text(_vm.L("StartMode"), "DzMutedText"), combo, apply);
                var row = Row(Ui.Stack(
                    Ui.Text(Ui.Fmt(s.DisplayName), "DzH3"),
                    Ui.Text(Ui.Fmt(s.Name), "DzMutedText"),
                    Ui.Wrap(Ui.Badge(Ui.Fmt(s.StartMode), "DzAccent2"),
                            Ui.Badge(Ui.Fmt(s.Status), "DzMuted"))), controls);
                _serviceList.Children.Add(Ui.Card(row));
            }
            if (_serviceList.Children.Count == 0)
                _serviceList.Children.Add(Ui.Text("—", "DzMutedText"));
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }

    private static Grid Row(UIElement left, UIElement right)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(left, 0); Grid.SetColumn(right, 1);
        g.Children.Add(left); g.Children.Add(right);
        return g;
    }

    private async Task SetStartupAsync(StartupEntry entry, bool enabled, CheckBox toggle)
    {
        bool ok = await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            await _vm.Startup.SetStartupEnabledAsync(entry, enabled);
            _vm.Toast(_vm.L("Done") + ": " + entry.Name);
        });
        if (!ok) toggle.IsChecked = !enabled; // honest revert of the switch
    }
}
