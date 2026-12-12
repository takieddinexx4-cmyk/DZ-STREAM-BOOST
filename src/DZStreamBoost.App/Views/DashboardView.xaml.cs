using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.Core;
using Microsoft.Win32;

namespace DZStreamBoost.App.Views;

public partial class DashboardView : UserControl
{
    private readonly MainViewModel _vm;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private TextBlock _cpu = null!, _ram = null!, _gpu = null!, _disk = null!, _os = null!, _meta = null!;
    private ComboBox _process = null!;
    private TextBox _duration = null!;
    private TextBlock _result = null!, _compare = null!;
    private MeasurementResult? _last, _before, _after;

    public DashboardView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
        Loaded += (_, _) => { RefreshSnapshot(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) => RefreshSnapshot();
    }

    private Border StatCard(string labelKey, out TextBlock value, string? sub = null)
    {
        value = Ui.Text("—", "DzBigValue");
        var p = Ui.Stack(Ui.Text(_vm.L(labelKey), "DzMutedText"), value);
        if (sub is not null) p.Children.Add(Ui.Text(sub, "DzMutedText"));
        var card = Ui.Card(p);
        card.Margin = new Thickness(0, 0, 12, 12);
        card.MinWidth = 200;
        return card;
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavDashboard", "DashSub"));

        var stats = new WrapPanel();
        stats.Children.Add(StatCard("Cpu", out _cpu));
        stats.Children.Add(StatCard("Ram", out _ram));
        stats.Children.Add(StatCard("Gpu", out _gpu));
        stats.Children.Add(StatCard("Disk", out _disk));
        Root.Children.Add(stats);

        _os = Ui.Text("—", "DzH3");
        _meta = Ui.Text("—", "DzMutedText");
        var osCard = Ui.Stack(
            Ui.Text(_vm.L("Os"), "DzMutedText"), _os, _meta,
            Ui.Wrap(Ui.Btn("⟳  " + _vm.L("Refresh"), "DzGlassButton", (_, _) => RefreshSnapshot())));
        Root.Children.Add(Ui.Card(osCard));

        // FPS measurement
        _process = new ComboBox { Style = Ui.Style("DzComboBox"), MinWidth = 320, IsEditable = true };
        LoadProcesses();
        _duration = new TextBox { Text = "10", Style = Ui.Style("DzTextBox"), Width = 90 };
        _result = Ui.Text(_vm.L("NoMeasureYet"), "DzText");
        _compare = Ui.Text("", "DzMutedText");
        var fps = Ui.Stack(
            Ui.Text(_vm.L("FpsTitle"), "DzH2"),
            Ui.Text(_vm.L("FpsSub"), "DzMutedText"),
            Ui.Wrap(
                Ui.Text(_vm.L("Process"), "DzMutedText"), _process,
                Ui.Btn("⟳", "DzGlassButton", (_, _) => LoadProcesses()),
                Ui.Text(_vm.L("DurationSec"), "DzMutedText"), _duration),
            Ui.Wrap(
                Ui.Btn("▶  " + _vm.L("StartMeasure"), "DzPrimaryButton", async (_, _) => await MeasureAsync()),
                Ui.Btn(_vm.L("SaveBefore"), "DzGlassButton", (_, _) => SaveSlot(before: true)),
                Ui.Btn(_vm.L("SaveAfter"), "DzGlassButton", (_, _) => SaveSlot(before: false)),
                Ui.Btn(_vm.L("ExportReport"), "DzGlassButton", (_, _) => ExportReport())),
            _result, _compare);
        Root.Children.Add(Ui.Card(fps));

        // Stream Session + per-game automatic profile (auto-revert on end/close)
        var sessionStatus = Ui.Text("", "DzMutedText");
        var session = Ui.Stack(
            Ui.Text(_vm.L("StreamSession"), "DzH2"),
            Ui.Text(_vm.L("GameProfileAutoSub"), "DzMutedText"),
            Ui.Wrap(
                Ui.Btn("●  " + _vm.L("StartStreamSession"), "DzPrimaryButton", async (_, _) =>
                    await _vm.RunBusyAsync(_vm.L("Working"), async () =>
                    {
                        sessionStatus.Text = await _vm.StreamSession.StartAsync();
                        _vm.Toast(sessionStatus.Text);
                    })),
                Ui.Btn("■  " + _vm.L("EndStreamSession"), "DzGlassButton", async (_, _) =>
                    await _vm.RunBusyAsync(_vm.L("Working"), async () =>
                    {
                        sessionStatus.Text = await _vm.StreamSession.EndAsync();
                        _vm.Toast(sessionStatus.Text);
                    })),
                Ui.Btn(_vm.L("GameProfileAuto"), "DzGlassButton", (_, _) =>
                {
                    var name = (_process.Text ?? "").Split('(')[0].Trim();
                    if (name.Length == 0) { _vm.Toast(_vm.L("SelectSomething"), isError: true); return; }
                    var gaming = Catalog.GetProfile("gaming");
                    _vm.GameWatcher.Start(new DZStreamBoost.App.Services.GameProfile(
                        name, gaming?.TweakIds ?? new List<string>()));
                    sessionStatus.Text = name;
                    _vm.Toast(name);
                })),
            sessionStatus);
        Root.Children.Add(Ui.Card(session));
        Ui.StaggerIn(_vm, Root);
    }

    private void LoadProcesses()
    {
        try
        {
            var items = Process.GetProcesses()
                .Select(p => { try { return $"{p.ProcessName}  ({p.Id})"; } catch { return null; } })
                .Where(s => s is not null).Cast<string>()
                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();
            var current = _process.Text;
            _process.ItemsSource = items;
            _process.Text = current;
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }

    private void RefreshSnapshot()
    {
        try
        {
            var s = _vm.SystemInfo.GetSnapshot();
            _cpu.Text = Ui.Fmt(s.CpuPercent, "0", "%");
            _ram.Text = $"{Ui.Fmt(s.RamUsedGb)} / {Ui.Fmt(s.RamTotalGb)} GB";
            _gpu.Text = Ui.Fmt(s.GpuPercent, "0", "%");
            _disk.Text = $"{Ui.Fmt(s.DiskFreeGb, "0")} GB {_vm.L("Free")}";
            _os.Text = Ui.Fmt(s.OsName);
            _meta.Text =
                $"Build {Ui.Fmt(s.OsBuild)}  •  {Ui.Fmt(s.CpuName)}  •  " +
                $"{_vm.L("PowerScheme")}: {Ui.Fmt(s.PowerScheme)}  •  " +
                (s.IsAdmin ? _vm.L("AdminYes") : _vm.L("AdminNo")) +
                (s.CpuTempC is null ? "" : $"  •  CPU {Ui.Fmt(s.CpuTempC, "0")}°C");
        }
        catch (Exception ex)
        {
            _os.Text = "—";
            _meta.Text = $"{_vm.L("Error")}: {ex.Message}";
        }
    }

    private async Task MeasureAsync()
    {
        var text = _process.Text ?? "";
        int pid = 0;
        var open = text.LastIndexOf('(');
        var close = text.LastIndexOf(')');
        if (open >= 0 && close > open)
            int.TryParse(text[(open + 1)..close].Trim(), out pid);
        if (pid <= 0 && !int.TryParse(text.Trim(), out pid))
        {
            _vm.Toast(_vm.L("SelectSomething"), isError: true);
            return;
        }
        if (!double.TryParse(_duration.Text, out var secs) || secs < 1) secs = 10;
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            _last = await _vm.Measurement.MeasureProcessAsync(pid, TimeSpan.FromSeconds(secs));
            _result.Text = Describe(_last);
            if (!_last.Success) _vm.Toast(_last.Message, isError: true);
        });
    }

    private string Describe(MeasurementResult m) =>
        $"{_vm.L("AvgFps")}: {Ui.Fmt(m.AvgFps)}   •   {_vm.L("LowFps")}: {Ui.Fmt(m.OnePercentLowFps)}   •   " +
        $"{_vm.L("FrameTime")}: {Ui.Fmt(m.AvgFrameTimeMs, "0.00")} ms   •   " +
        $"CPU {Ui.Fmt(m.CpuPercent, "0")}%   •   RAM {Ui.Fmt(m.RamUsedGb)} GB   •   " +
        $"{_vm.L("Frames")}: {m.FramesCaptured}\n{m.Message}";

    private void SaveSlot(bool before)
    {
        if (_last is null) { _vm.Toast(_vm.L("NoMeasureYet"), isError: true); return; }
        if (before) _before = _last; else _after = _last;
        _vm.Toast(_vm.L("Saved"));
        if (_before is not null && _after is not null)
        {
            double? diff = _after.AvgFps - _before.AvgFps;
            _compare.Text =
                $"{_vm.L("Before")}: {Ui.Fmt(_before.AvgFps)} FPS  →  {_vm.L("After")}: {Ui.Fmt(_after.AvgFps)} FPS" +
                (diff is double d ? $"   ({(d >= 0 ? "+" : "")}{d:0.#} FPS)" : "");
        }
    }

    private void ExportReport()
    {
        if (_last is null && _before is null) { _vm.Toast(_vm.L("NoMeasureYet"), isError: true); return; }
        var dlg = new SaveFileDialog
        {
            Filter = "Text (*.txt)|*.txt", FileName = "dz-stream-boost-report.txt"
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var lines = new List<string>
            {
                "DZ STREAM BOOST — performance report", $"Date: {DateTime.Now:yyyy-MM-dd HH:mm:ss}", ""
            };
            if (_before is not null) lines.Add($"BEFORE  {Describe(_before)}");
            if (_after is not null) lines.Add($"AFTER   {Describe(_after)}");
            if (_last is not null) lines.Add($"LAST    {Describe(_last)}");
            File.WriteAllLines(dlg.FileName, lines);
            _vm.Toast(_vm.L("Saved") + ": " + dlg.FileName);
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }
}
