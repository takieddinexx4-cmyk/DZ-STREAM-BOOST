using System.IO;
using System.Windows;
using System.Windows.Controls;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Views;

public partial class CleanupRamView : UserControl
{
    private readonly MainViewModel _vm;
    private StackPanel _tempList = null!, _procList = null!;
    private TextBlock _ramSummary = null!, _ramResult = null!;
    private CheckBox _purge = null!, _trim = null!;
    private readonly Dictionary<int, (CheckBox Close, CheckBox Suspend)> _procBoxes = new();
    private List<(string Path, long Bytes)> _scanned = new();

    public CleanupRamView(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        Build();
        Loaded += (_, _) => RefreshRam();
    }

    private void Build()
    {
        Root.Children.Add(Ui.Header(_vm, "NavCleanup"));

        _tempList = new StackPanel();
        Root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text(_vm.L("CleanupTitle"), "DzH2"),
            Ui.Wrap(
                Ui.Btn("🔍  " + _vm.L("Scan"), "DzGlassButton", async (_, _) => await ScanAsync()),
                Ui.Btn("🧹  " + _vm.L("CleanNow"), "DzPrimaryButton", async (_, _) => await CleanTempAsync())),
            _tempList)));

        _ramSummary = Ui.Text("—", "DzText");
        _ramResult = Ui.Text("", "DzMutedText");
        _purge = new CheckBox { Style = Ui.Style("DzCheckBox"), Content = _vm.L("PurgeStandby") };
        _trim = new CheckBox { Style = Ui.Style("DzCheckBox"), Content = _vm.L("TrimWorkingSets") };
        _procList = new StackPanel();
        Root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text(_vm.L("RamTitle"), "DzH2"),
            Ui.Text(_vm.L("RamSub"), "DzMutedText"),
            _ramSummary,
            Ui.Text(_vm.L("TopProcesses"), "DzH3"),
            _procList,
            Ui.Wrap(_purge, _trim),
            Ui.Wrap(
                Ui.Btn("⟳  " + _vm.L("Refresh"), "DzGlassButton", (_, _) => RefreshRam()),
                Ui.Btn("▶  " + _vm.L("CleanRam"), "DzPrimaryButton", async (_, _) => await CleanRamAsync())),
            _ramResult)));
        Ui.StaggerIn(_vm, Root);
    }

    private static IEnumerable<string> TempDirs()
    {
        yield return Path.GetTempPath();
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrEmpty(win)) yield return Path.Combine(win, "Temp");
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrEmpty(local))
            yield return Path.Combine(local, "Microsoft", "Windows", "INetCache");
    }

    private async Task ScanAsync()
    {
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            _scanned = await Task.Run(() => TempDirs().Distinct()
                .Select(d => (Path: d, Bytes: DirSize(d))).ToList());
            _tempList.Children.Clear();
            foreach (var (path, bytes) in _scanned)
                _tempList.Children.Add(Ui.Text($"{path}   —   {bytes / 1024.0 / 1024.0:0.#} MB"));
            _tempList.Children.Add(Ui.Text(
                $"{_vm.L("Done")}: {_scanned.Sum(s => s.Bytes) / 1024.0 / 1024.0:0.#} MB", "DzH3"));
        });
    }

    private static long DirSize(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return 0;
            long total = 0;
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { total += new FileInfo(f).Length; } catch { /* locked file: skip honestly */ }
            }
            return total;
        }
        catch { return 0; }
    }

    private async Task CleanTempAsync()
    {
        if (_scanned.Count == 0) await ScanAsync();
        var lines = _scanned.Select(s => $"{s.Path}  ({s.Bytes / 1024.0 / 1024.0:0.#} MB)");
        if (!ConfirmDialog.Ask(_vm, _vm.L("CleanupTitle"), lines, showBackupNotice: false)) return;
        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            long freed = await Task.Run(() =>
            {
                long total = 0;
                foreach (var (dir, _) in _scanned)
                {
                    try
                    {
                        foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                        {
                            try
                            {
                                var len = new FileInfo(f).Length;
                                File.Delete(f);
                                total += len;
                            }
                            catch { /* in use: left alone, not counted */ }
                        }
                    }
                    catch { /* inaccessible folder: skip */ }
                }
                return total;
            });
            _vm.Toast($"{_vm.L("Done")}: {freed / 1024.0 / 1024.0:0.#} MB");
        });
        await ScanAsync();
    }

    private void RefreshRam()
    {
        try
        {
            var s = _vm.Ram.GetSnapshot();
            _ramSummary.Text =
                $"{_vm.L("Ram")}: {Ui.Fmt(s.UsedGb)} / {Ui.Fmt(s.TotalGb)} GB   •   " +
                $"{_vm.L("Free")}: {Ui.Fmt(s.FreeGb)} GB   •   {_vm.L("Standby")}: {Ui.Fmt(s.StandbyGb)} GB";
            _procList.Children.Clear();
            _procBoxes.Clear();
            foreach (var p in s.TopProcesses)
            {
                var close = new CheckBox { Style = Ui.Style("DzCheckBox"), Content = _vm.L("CloseSelected") };
                var suspend = new CheckBox { Style = Ui.Style("DzCheckBox"), Content = _vm.L("SuspendSelected") };
                _procBoxes[p.Pid] = (close, suspend);
                _procList.Children.Add(Ui.Wrap(
                    Ui.Text($"{p.Name}  ({p.Pid})  —  {Ui.Fmt(p.WorkingSetMb, "0")} MB"),
                    close, suspend));
            }
        }
        catch (Exception ex) { _ramSummary.Text = $"{_vm.L("Error")}: {ex.Message}"; }
    }

    private async Task CleanRamAsync()
    {
        var closePids = _procBoxes.Where(kv => kv.Value.Close.IsChecked == true)
            .Select(kv => kv.Key).ToList();
        var suspendPids = _procBoxes.Where(kv => kv.Value.Suspend.IsChecked == true)
            .Select(kv => kv.Key).ToList();
        bool purge = _purge.IsChecked == true, trim = _trim.IsChecked == true;
        if (!purge && !trim && closePids.Count == 0 && suspendPids.Count == 0)
        {
            _vm.Toast(_vm.L("SelectSomething"), isError: true);
            return;
        }
        var lines = new List<string>();
        if (purge) lines.Add(_vm.L("PurgeStandby"));
        if (trim) lines.Add(_vm.L("TrimWorkingSets"));
        lines.AddRange(closePids.Select(pid => $"{_vm.L("CloseSelected")}: {pid}"));
        lines.AddRange(suspendPids.Select(pid => $"{_vm.L("SuspendSelected")}: {pid}"));
        if (!ConfirmDialog.Ask(_vm, _vm.L("RamTitle"), lines, dangerous: closePids.Count > 0,
                showBackupNotice: false)) return;

        await _vm.RunBusyAsync(_vm.L("Working"), async () =>
        {
            var r = await _vm.Ram.CleanAsync(purge, trim, closePids, suspendPids);
            _ramResult.Text =
                $"{_vm.L("Before")}: {Ui.Fmt(r.BeforeUsedGb)} GB  →  {_vm.L("After")}: {Ui.Fmt(r.AfterUsedGb)} GB\n{r.Message}";
            _vm.Toast(r.Message, isError: !r.Success);
        });
        RefreshRam();
    }
}
