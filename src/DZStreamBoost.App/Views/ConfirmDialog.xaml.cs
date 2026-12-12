using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using DZStreamBoost.App.ViewModels;

namespace DZStreamBoost.App.Views;

/// <summary>Preview/confirm dialog shown before any batch apply, listing every change.</summary>
public partial class ConfirmDialog : Window
{
    public ConfirmDialog(MainViewModel vm, string title, IEnumerable<string> items,
                         bool dangerous = false, bool showBackupNotice = true)
    {
        InitializeComponent();
        FlowDirection = vm.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        TitleText.Text = title;
        CancelButton.Content = vm.L("Cancel");
        ConfirmButton.Content = vm.L("Confirm");
        if (dangerous)
        {
            DangerBanner.Visibility = Visibility.Visible;
            DangerText.Text = "⚠ " + vm.L("ConfirmDangerous");
            ConfirmButton.Style = Ui.Style("DzDangerButton");
        }
        BackupText.Text = "🛡 " + vm.L("BackupNotice");
        if (!showBackupNotice)
            ((Border)BackupText.Parent).Visibility = Visibility.Collapsed;
        foreach (var item in items)
        {
            ItemsPanel.Children.Add(new TextBlock
            {
                Text = "•  " + item, Style = Ui.Style("DzText"),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6)
            });
        }
        Loaded += (_, _) =>
        {
            if (vm.ReducedMotion) return;
            Opacity = 0;
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1,
                new Duration(TimeSpan.FromMilliseconds(200))));
        };
    }

    public static bool Ask(MainViewModel vm, string title, IEnumerable<string> items,
                           bool dangerous = false, bool showBackupNotice = true)
    {
        var dlg = new ConfirmDialog(vm, title, items, dangerous, showBackupNotice)
        {
            Owner = Application.Current?.MainWindow
        };
        return dlg.ShowDialog() == true;
    }

    private void OnConfirm(object sender, RoutedEventArgs e) { DialogResult = true; Close(); }
    private void OnCancel(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
}
