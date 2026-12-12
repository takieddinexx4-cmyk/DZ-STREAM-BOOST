using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.App.Views;

namespace DZStreamBoost.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly Dictionary<string, Button> _navButtons = new();
    private readonly Dictionary<string, UserControl> _pages = new();
    private bool _firstNav = true;

    private sealed record NavItem(string Page, string LabelKey, string IconPath, bool AdvancedOnly);
    private sealed record NavGroup(string LabelKey, NavItem[] Items);

    private static readonly NavGroup[] Groups =
    {
        new("GrpMain", new[]
        {
            new NavItem("dashboard", "NavDashboard",
                "M2,9 L9,2 L16,9 M4.5,7.5 V16 H13.5 V7.5", false),
            new NavItem("profiles", "NavProfiles",
                "M9,2 L16,6 L9,10 L2,6 Z M2,10.5 L9,14.5 L16,10.5", false),
        }),
        new("GrpAdvanced", new[]
        {
            new NavItem("tweaks", "NavTweaks",
                "M3,5 H15 M3,9 H15 M3,13 H15 M6,3.5 V6.5 M12,7.5 V10.5 M8,11.5 V14.5", true),
            new NavItem("startup", "NavStartup",
                "M9,2 V9 M4.5,5 A6,6 0 1,0 13.5,5", true),
            new NavItem("apps", "NavApps",
                "M2,2 H8 V8 H2 Z M10,2 H16 V8 H10 Z M2,10 H8 V16 H2 Z M10,10 H16 V16 H10 Z", true),
            new NavItem("fixes", "NavFixes",
                "M9,2 L15,4 V9 C15,13 12,15.5 9,16.5 C6,15.5 3,13 3,9 V4 Z M6,9 L8,11 L12,6", true),
        }),
        new("GrpTools", new[]
        {
            new NavItem("cleanup", "NavCleanup",
                "M9,2 L10.5,7 L15,9 L10.5,11 L9,16 L7.5,11 L3,9 L7.5,7 Z", false),
            new NavItem("network", "NavNetwork",
                "M9,2 A7,7 0 1,0 9,16 A7,7 0 1,0 9,2 M2,9 H16 M9,2 C6,6 6,12 9,16 C12,12 12,6 9,2", true),
            new NavItem("backup", "NavBackup",
                "M9,2 V11 M5,7 L9,11 L13,7 M3,14 H15 V16.5 H3 Z", false),
            new NavItem("history", "NavHistory",
                "M9,2 A7,7 0 1,0 16,9 M9,5 V9 L12,11 M13,2 H17 V6", false),
        }),
        new("GrpSystem", new[]
        {
            new NavItem("settings", "NavSettings",
                "M9,6 A3,3 0 1,0 9,12 A3,3 0 1,0 9,6 M9,2 V4 M9,14 V16 M2,9 H4 M14,9 H16 M4,4 L5.5,5.5 M12.5,12.5 L14,14 M14,4 L12.5,5.5 M5.5,12.5 L4,14", false),
            new NavItem("about", "NavAbout",
                "M9,2 A7,7 0 1,0 9,16 A7,7 0 1,0 9,2 M9,8 V13 M9,5 V5.6", false),
        }),
    };

    public MainWindow(MainViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        DataContext = vm;
        ApplyFlowDirection();
        BuildNav();
        _vm.LanguageChanged += OnLanguageChanged;
        _vm.ModeChanged += OnModeChanged;
        _vm.ToastRequested += ShowToast;
        _vm.ProgressChanged += OnProgress;
        StateChanged += (_, _) =>
            MaxButton.Content = WindowState == WindowState.Maximized ? "❐" : "▢";
        Loaded += (_, _) => Navigate(_vm.Page, animate: false);
    }

    // ---------- shell chrome ----------
    private void OnTitleBarDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { OnMaximizeRestore(sender, e); return; }
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch { /* maximized */ }
        }
    }
    private void OnMinimize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;
    private void OnMaximizeRestore(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal : WindowState.Maximized;
    private void OnClose(object sender, RoutedEventArgs e) => Close();

    // ---------- navigation ----------
    private void ApplyFlowDirection() =>
        FlowDirection = _vm.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    private void BuildNav()
    {
        NavPanel.Children.Clear();
        _navButtons.Clear();
        AdminBadge.Text = _vm.IsAdmin ? "🛡 " + _vm.L("AdminYes") : _vm.L("AdminNo");
        ModeLabel.Text = _vm.SimpleMode ? _vm.L("ModeSimple") : _vm.L("ModeAdvanced");
        ModeToggle.IsChecked = !_vm.SimpleMode;

        foreach (var group in Groups)
        {
            var items = group.Items.Where(i => !_vm.SimpleMode || !i.AdvancedOnly).ToList();
            if (items.Count == 0) continue;
            NavPanel.Children.Add(new TextBlock
            {
                Text = _vm.L(group.LabelKey), Style = Ui.Style("DzGroupLabel")
            });
            foreach (var item in items)
            {
                var btn = MakeNavButton(item);
                _navButtons[item.Page] = btn;
                NavPanel.Children.Add(btn);
            }
        }
    }

    private Button MakeNavButton(NavItem item)
    {
        var icon = new Path
        {
            Data = Geometry.Parse(item.IconPath),
            Stroke = Ui.Brush("DzAccent"), StrokeThickness = 1.6,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Width = 18, Height = 18, Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center
        };
        var label = new TextBlock
        {
            Text = _vm.L(item.LabelKey), TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0)
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(icon);
        row.Children.Add(label);
        var btn = new Button
        {
            Content = row, Style = Ui.Style("DzNavButton"), Tag = item.Page,
            Height = 40
        };
        btn.Click += (_, _) => Navigate(item.Page, animate: true);
        return btn;
    }

    private UserControl CreatePage(string page) => page switch
    {
        "profiles" => new ProfilesView(_vm),
        "tweaks" => new TweaksView(_vm),
        "startup" => new StartupServicesView(_vm),
        "apps" => new AppsView(_vm),
        "fixes" => new FixesView(_vm),
        "cleanup" => new CleanupRamView(_vm),
        "network" => new NetworkView(_vm),
        "backup" => new BackupView(_vm),
        "history" => new HistoryView(_vm),
        "settings" => new SettingsView(_vm),
        "about" => new AboutView(_vm),
        _ => new DashboardView(_vm)
    };

    private void Navigate(string page, bool animate)
    {
        if (_vm.SimpleMode && Groups.SelectMany(g => g.Items)
                .Any(i => i.Page == page && i.AdvancedOnly))
            page = "dashboard";
        _vm.Page = page;
        if (!_pages.TryGetValue(page, out var view))
        {
            view = CreatePage(page);
            _pages[page] = view;
        }
        PageHost.Content = view;
        MoveIndicator(page, animate && !_firstNav);
        _firstNav = false;

        foreach (var (key, btn) in _navButtons)
            btn.Foreground = key == page ? Ui.Brush("DzTextBrush") : Ui.Brush("DzMuted");

        if (!animate || _vm.ReducedMotion)
        {
            PageHost.Opacity = 1;
            PageSlide.X = 0;
            return;
        }
        double from = _vm.IsRtl ? -26 : 26; // slide in from the reading direction
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var dur = new Duration(TimeSpan.FromMilliseconds(260));
        PageHost.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
        PageSlide.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(from, 0, dur) { EasingFunction = ease });
    }

    private void MoveIndicator(string page, bool animate)
    {
        if (!_navButtons.TryGetValue(page, out var btn)) return;
        btn.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            try
            {
                var pos = btn.TransformToAncestor(NavHost).Transform(new Point(0, 0));
                NavIndicator.Height = btn.ActualHeight;
                if (animate && !_vm.ReducedMotion)
                {
                    IndicatorMove.BeginAnimation(TranslateTransform.YProperty,
                        new DoubleAnimation(pos.Y, new Duration(TimeSpan.FromMilliseconds(260)))
                        {
                            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
                        });
                }
                else
                {
                    IndicatorMove.BeginAnimation(TranslateTransform.YProperty, null);
                    IndicatorMove.Y = pos.Y;
                }
            }
            catch { /* layout not ready yet; next navigation fixes it */ }
        });
    }

    private void OnLanguageChanged()
    {
        ApplyFlowDirection();
        _pages.Clear();          // rebuild pages so every string re-localizes
        BuildNav();
        Navigate(_vm.Page, animate: false);
    }

    private void OnModeChanged()
    {
        _pages.Clear();
        BuildNav();
        Navigate(_vm.Page, animate: false);
    }

    private void OnModeToggle(object sender, RoutedEventArgs e)
    {
        bool advanced = ModeToggle.IsChecked == true;
        if (advanced == !_vm.SimpleMode) return; // programmatic sync from BuildNav
        _vm.SetSimpleMode(!advanced);
    }

    // ---------- progress + toasts ----------
    private void OnProgress(bool show, string? message)
    {
        Dispatcher.Invoke(() =>
        {
            ProgressOverlay.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show && !string.IsNullOrWhiteSpace(message))
                ProgressText.Text = message;
        });
    }

    private void ShowToast(string message, bool isError)
    {
        Dispatcher.Invoke(() =>
        {
            var toast = new Border
            {
                MaxWidth = 420, CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 11, 16, 11), Margin = new Thickness(0, 8, 0, 0),
                Background = Ui.Brush("DzSurface"),
                BorderBrush = isError ? Ui.Brush("DzDanger") : Ui.Brush("DzAccent"),
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = (isError ? "⚠ " : "✓ ") + message,
                    Style = Ui.Style("DzText"), TextWrapping = TextWrapping.Wrap
                }
            };
            var slide = new TranslateTransform(_vm.IsRtl ? -40 : 40, 0);
            toast.RenderTransform = slide;
            ToastHost.Children.Add(toast);
            if (!_vm.ReducedMotion)
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                var dur = new Duration(TimeSpan.FromMilliseconds(260));
                toast.BeginAnimation(OpacityProperty,
                    new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
                slide.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(0, dur) { EasingFunction = ease });
            }
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.5) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                if (_vm.ReducedMotion) { ToastHost.Children.Remove(toast); return; }
                var fade = new DoubleAnimation(0, new Duration(TimeSpan.FromMilliseconds(220)));
                fade.Completed += (_, _) => ToastHost.Children.Remove(toast);
                toast.BeginAnimation(OpacityProperty, fade);
            };
            timer.Start();
        });
    }
}
