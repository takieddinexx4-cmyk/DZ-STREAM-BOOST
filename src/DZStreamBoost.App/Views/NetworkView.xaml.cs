using System.Windows;
using System.Windows.Controls;
using DZStreamBoost.App.ViewModels;

namespace DZStreamBoost.App.Views;

public partial class NetworkView : UserControl
{
    private readonly MainViewModel _vm;
    private StackPanel _dnsList = null!;
    private TextBox _host = null!, _hosts = null!;
    private TextBlock _pingResult = null!;

    public NetworkView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavNetwork", "NetworkSub"));

        _dnsList = new StackPanel();
        Root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text("DNS", "DzH2"),
            Ui.Wrap(
                Ui.Btn("📶  " + _vm.L("TestDns"), "DzPrimaryButton", async (_, _) => await TestDnsAsync()),
                Ui.Btn(_vm.L("ResetDns"), "DzGlassButton", async (_, _) => await ResetDnsAsync()),
                Ui.Btn(_vm.L("FlushDns"), "DzGlassButton", async (_, _) => await FlushDnsAsync())),
            _dnsList)));

        _host = new TextBox { Style = Ui.Style("DzTextBox"), Text = "1.1.1.1", MinWidth = 220 };
        _pingResult = Ui.Text("—", "DzText");
        Root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text(_vm.L("PingTest"), "DzH2"),
            Ui.Wrap(Ui.Text(_vm.L("Host"), "DzMutedText"), _host,
                Ui.Btn("▶  " + _vm.L("Run"), "DzPrimaryButton", async (_, _) => await PingAsync())),
            _pingResult)));

        _hosts = new TextBox
        {
            Style = Ui.Style("DzTextBox"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            MinHeight = 160, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new System.Windows.Media.FontFamily("Consolas, Cascadia Mono")
        };
        Root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text(_vm.L("HostsTitle"), "DzH2"),
            Ui.Text(_vm.L("HostsSub"), "DzMutedText"),
            Ui.Wrap(
                Ui.Btn(_vm.L("Load"), "DzGlassButton", (_, _) => LoadHosts()),
                Ui.Btn("💾  " + _vm.L("Save"), "DzPrimaryButton", async (_, _) => await SaveHostsAsync())),
            _hosts)));
        Ui.StaggerIn(_vm, Root);
    }

    private async Task TestDnsAsync()
    {
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var results = await _vm.Network.PingDnsServersAsync();
            _dnsList.Children.Clear();
            foreach (var r in results.OrderBy(r => r.Reachable ? r.AvgMs : double.MaxValue))
            {
                var dns = r;
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var info = Ui.Stack(
                    Ui.Text(Ui.Fmt(dns.Name), "DzH3"),
                    Ui.Text($"{dns.Primary}  •  {dns.Secondary}", "DzMutedText"),
                    Ui.Wrap(dns.Reachable
                        ? Ui.Badge($"{Ui.Fmt(dns.AvgMs, "0")} ms", "DzAccent")
                        : Ui.Badge("—", "DzDanger")));
                var set = Ui.Btn(_vm.L("SetDns"), "DzPrimaryButton", async (_, _) =>
                {
                    await _vm.RunBusyAsync(_vm.L("Working"), async () =>
                    {
                        await _vm.Network.SetDnsAsync(dns.Primary, dns.Secondary);
                        _vm.Toast(_vm.L("Done") + ": " + dns.Name);
                    });
                });
                Grid.SetColumn(info, 0); Grid.SetColumn(set, 1);
                row.Children.Add(info); row.Children.Add(set);
                var card = Ui.Card(row);
                card.Margin = new Thickness(0, 0, 0, 10);
                _dnsList.Children.Add(card);
            }
        });
    }

    private async Task ResetDnsAsync() =>
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            await _vm.Network.ResetDnsAsync();
            _vm.Toast(_vm.L("Done"));
        });

    private async Task FlushDnsAsync() =>
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            await _vm.Network.FlushDnsAsync();
            _vm.Toast(_vm.L("Done"));
        });

    private async Task PingAsync()
    {
        var host = _host.Text?.Trim() ?? "";
        if (host.Length == 0) { _vm.Toast(_vm.L("SelectSomething"), isError: true); return; }
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var s = await _vm.Network.PingAsync(host, 10);
            _pingResult.Text =
                $"{s.Host}:  {Ui.Fmt(s.AvgMs, "0.0")} ms  •  jitter {Ui.Fmt(s.JitterMs, "0.0")} ms  •  " +
                $"loss {Ui.Fmt(s.LossPercent, "0.#")}%  ({s.Received}/{s.Sent})";
        });
    }

    private void LoadHosts()
    {
        try { _hosts.Text = _vm.Network.ReadHosts(); }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }

    private async Task SaveHostsAsync()
    {
        if (!ConfirmDialog.Ask(_vm, _vm.L("HostsTitle"),
                new[] { _vm.L("HostsSub") }, showBackupNotice: false)) return;
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            await _vm.Network.WriteHostsAsync(_hosts.Text);
            _vm.Toast(_vm.L("Saved"));
        });
    }
}
