using System.Windows.Controls;
using DZStreamBoost.App.ViewModels;

namespace DZStreamBoost.App.Views;

public partial class AboutView : UserControl
{
    private readonly MainViewModel _vm;

    public AboutView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavAbout"));
        Root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text("⚡ DZ STREAM BOOST", "DzH1"),
            Ui.Text(_vm.L("AppTagline"), "DzMutedText"),
            Ui.Wrap(Ui.Badge($"{_vm.L("AboutVersion")}: 1.0.0-beta.1", "DzAccent"),
                    Ui.Badge("GPL-3.0", "DzAccent2"),
                    Ui.Badge("Windows 10 / 11", "DzViolet")))));
        Root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text(_vm.L("AboutLicense")),
            Ui.Text(_vm.L("AboutPrivacy")),
            Ui.Text(_vm.L("AboutCredits")))));
        Ui.StaggerIn(_vm, Root);
    }
}
