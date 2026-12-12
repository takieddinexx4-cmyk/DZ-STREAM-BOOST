using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DZStreamBoost.App.Services;
using DZStreamBoost.App.ViewModels;

namespace DZStreamBoost.App.Views;

/// <summary>Local-only operation history. The source log remains on disk and is never uploaded.</summary>
public sealed class HistoryView : UserControl
{
    private readonly MainViewModel _vm;
    private readonly StackPanel _entries = new();
    private readonly TextBlock _summary = new();

    public HistoryView(MainViewModel vm)
    {
        _vm = vm;
        var root = new StackPanel();
        root.Children.Add(Ui.Header(vm, IsAr ? "سجل العمليات" : IsFr ? "Historique des opérations" : "Operation history"));
        _summary.Style = Ui.Style("DzMutedText");
        _summary.Margin = new Thickness(0, 0, 0, 14);
        root.Children.Add(_summary);
        root.Children.Add(Ui.Wrap(
            Ui.Btn(IsAr ? "⟳ تحديث" : IsFr ? "⟳ Actualiser" : "⟳ Refresh", "DzGlassButton", (_, _) => Refresh()),
            Ui.Btn(IsAr ? "فتح مجلد السجلات" : IsFr ? "Ouvrir le dossier" : "Open log folder", "DzGlassButton", (_, _) => OpenFolder()),
            Ui.Btn(IsAr ? "تصدير السجل" : IsFr ? "Exporter le journal" : "Export log", "DzPrimaryButton", (_, _) => Export())));
        root.Children.Add(Ui.Card(_entries));
        Content = Ui.Page(root);
        Loaded += (_, _) => Refresh();
    }

    private bool IsAr => _vm.Language == "ar";
    private bool IsFr => _vm.Language == "fr";

    private void Refresh()
    {
        _entries.Children.Clear();
        try
        {
            var files = Directory.Exists(AppPaths.LogDir)
                ? Directory.GetFiles(AppPaths.LogDir, "dz-*.log").OrderByDescending(File.GetLastWriteTimeUtc).Take(14).ToArray()
                : Array.Empty<string>();
            var lines = files.SelectMany(f => File.ReadLines(f).Select(line => (File: f, Line: line)))
                .OrderByDescending(x => x.Line, StringComparer.Ordinal).Take(500).ToList();
            int success = lines.Count(x => x.Line.Contains("[INFO]") && (x.Line.Contains("OPERATION|SUCCESS") || x.Line.Contains("VERIFICATION|SUCCESS")));
            int failed = lines.Count(x => x.Line.Contains("[ERROR]") || x.Line.Contains("OPERATION|FAILED") || x.Line.Contains("VERIFICATION|FAILED"));
            _summary.Text = (IsAr ? $"نجاح: {success}   •   فشل/أخطاء: {failed}   •   آخر {lines.Count} سجل" :
                IsFr ? $"Réussites : {success}   •   Échecs/erreurs : {failed}   •   {lines.Count} entrées récentes" :
                $"Successful operations: {success}   •   Failures/errors: {failed}   •   {lines.Count} recent entries");
            if (lines.Count == 0)
            {
                _entries.Children.Add(Ui.Text(IsAr ? "لا توجد عمليات مسجلة بعد." : IsFr ? "Aucune opération enregistrée." : "No operations recorded yet.", "DzMutedText"));
                return;
            }
            foreach (var item in lines)
            {
                bool isError = item.Line.Contains("[ERROR]") || item.Line.Contains("OPERATION|FAILED") || item.Line.Contains("VERIFICATION|FAILED");
                bool isSuccess = item.Line.Contains("OPERATION|SUCCESS") || item.Line.Contains("VERIFICATION|SUCCESS");
                var text = new TextBlock
                {
                    Text = item.Line,
                    TextWrapping = TextWrapping.Wrap,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 11.5,
                    Foreground = Ui.Brush(isError ? "DzDanger" : isSuccess ? "DzAccent" : "DzTextBrush"),
                    Margin = new Thickness(0, 3, 0, 3)
                };
                _entries.Children.Add(text);
                _entries.Children.Add(new Border { Height = 1, Background = Ui.Brush("DzBorder"), Margin = new Thickness(0, 4, 0, 4) });
            }
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }

    private void OpenFolder()
    {
        try { Directory.CreateDirectory(AppPaths.LogDir); Process.Start(new ProcessStartInfo("explorer.exe", AppPaths.LogDir) { UseShellExecute = true }); }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }

    private void Export()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.LogDir);
            var target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), $"DZ-STREAM-BOOST-log-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            var files = Directory.GetFiles(AppPaths.LogDir, "dz-*.log").OrderBy(File.GetLastWriteTimeUtc);
            File.WriteAllLines(target, files.SelectMany(File.ReadLines));
            _vm.Toast((IsAr ? "تم التصدير: " : IsFr ? "Exporté : " : "Exported: ") + target);
        }
        catch (Exception ex) { _vm.Toast(ex.Message, isError: true); }
    }
}
