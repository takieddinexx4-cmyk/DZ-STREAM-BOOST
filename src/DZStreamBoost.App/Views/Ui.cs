using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DZStreamBoost.App.ViewModels;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.Views;

/// <summary>Small factory so every page shares the same glass cards, buttons and badges.</summary>
public static class Ui
{
    public static Style Style(string key) => (Style)Application.Current.FindResource(key);
    public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);

    public static TextBlock Text(string text, string style = "DzText", double? size = null)
    {
        var t = new TextBlock { Text = text, Style = Style(style), TextWrapping = TextWrapping.Wrap };
        if (size is double s) t.FontSize = s;
        return t;
    }

    public static Button Btn(string text, string style, RoutedEventHandler onClick)
    {
        var b = new Button { Content = text, Style = Style(style) };
        b.Click += onClick;
        return b;
    }

    public static Border Card(UIElement content)
    {
        var b = new Border { Style = Style("DzCard"), Child = content };
        return b;
    }

    public static StackPanel Stack(params UIElement[] children)
    {
        var p = new StackPanel();
        foreach (var c in children) p.Children.Add(c);
        return p;
    }

    public static WrapPanel Wrap(params UIElement[] children)
    {
        var p = new WrapPanel();
        foreach (var c in children) p.Children.Add(c);
        return p;
    }

    /// <summary>Page header: big title + muted subtitle.</summary>
    public static UIElement Header(MainViewModel vm, string titleKey, string? subKey = null)
    {
        var p = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        p.Children.Add(Text(vm.L(titleKey), "DzH1"));
        if (subKey is not null)
            p.Children.Add(new TextBlock
            {
                Text = vm.L(subKey), Style = Style("DzMutedText"),
                Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap
            });
        return p;
    }

    /// <summary>Staggered fade+rise entrance for page cards (skipped when reduced motion).</summary>
    public static void StaggerIn(MainViewModel vm, Panel root)
    {
        if (vm.ReducedMotion) return;
        int i = 0;
        foreach (UIElement child in root.Children)
        {
            if (child is not Border && child is not StackPanel) continue;
            var slide = new TranslateTransform(0, 14);
            child.RenderTransform = slide;
            child.Opacity = 0;
            var delay = TimeSpan.FromMilliseconds(45 * i++);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            child.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1,
                new Duration(TimeSpan.FromMilliseconds(260))) { BeginTime = delay, EasingFunction = ease });
            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0,
                new Duration(TimeSpan.FromMilliseconds(260))) { BeginTime = delay, EasingFunction = ease });
        }
    }

    public static Border Badge(string text, string brushKey)
    {
        var brush = Brush(brushKey);
        return new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x26,
                ((SolidColorBrush)brush).Color.R, ((SolidColorBrush)brush).Color.G,
                ((SolidColorBrush)brush).Color.B)),
            BorderBrush = brush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(999), Padding = new Thickness(9, 2, 9, 3),
            Margin = new Thickness(0, 0, 6, 6), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text, Foreground = brush, FontSize = 11.5,
                FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap
            }
        };
    }

    public static string RiskKey(RiskLevel r) => r switch
    {
        RiskLevel.Safe => "RiskSafe",
        RiskLevel.Moderate => "RiskModerate",
        RiskLevel.Advanced => "RiskAdvanced",
        _ => "RiskDangerous"
    };
    public static string RiskBrush(RiskLevel r) => r switch
    {
        RiskLevel.Safe => "DzAccent",
        RiskLevel.Moderate => "DzAccent2",
        RiskLevel.Advanced => "DzWarning",
        _ => "DzDanger"
    };
    public static string StateKey(TweakState s) => s switch
    {
        TweakState.Applied => "StateApplied",
        TweakState.NotApplied => "StateNotApplied",
        TweakState.Unsupported => "StateUnsupported",
        _ => "StateUnknown"
    };
    public static string CategoryKey(TweakCategory c) => "Cat" + c;

    /// <summary>Honest value formatting: null/NaN becomes an em dash, never invented.</summary>
    public static string Fmt(object? value, string format = "0.#", string suffix = "")
    {
        switch (value)
        {
            case null: return "—";
            case double d when double.IsNaN(d) || double.IsInfinity(d): return "—";
            case double d: return d.ToString(format) + suffix;
            case float f when float.IsNaN(f): return "—";
            case float f: return f.ToString(format) + suffix;
            case string s: return string.IsNullOrWhiteSpace(s) ? "—" : s;
            default: return value.ToString() ?? "—";
        }
    }

    public static ScrollViewer Page(Panel content)
    {
        content.Margin = new Thickness(26, 22, 26, 26);
        return new ScrollViewer { Content = content };
    }
}
