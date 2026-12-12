using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using DZStreamBoost.App.Services;
using DZStreamBoost.Core;

namespace DZStreamBoost.App.ViewModels;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value; Raise(name); return true;
    }
}

public sealed class RelayCommand(Action<object?> run, Func<object?, bool>? can = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? p) => can?.Invoke(p) ?? true;
    public void Execute(object? p) => run(p);
    public void Notify() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// Composition root + shell state. Services are instantiated here (implementations live in
/// DZStreamBoost.App.Services); views consume only the interfaces and Core DTOs.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    public ITweakEngine Engine { get; }
    public ISystemInfoService SystemInfo { get; }
    public IMeasurementService Measurement { get; }
    public INetworkService Network { get; }
    public IAppInstallService AppInstall { get; }
    public IFixService Fixes { get; }
    public IRamService Ram { get; }
    public IStartupService Startup { get; }
    public IScriptService Scripts { get; }
    public StreamSessionService StreamSession { get; }
    public GameProfileWatcher GameWatcher { get; }
    public IUpdateService Updates { get; }

    public AppSettings Settings { get; private set; }

    public MainViewModel()
    {
        Settings = SettingsStore.Load();
        Engine = new TweakEngine();
        SystemInfo = new SystemInfoService();
        Measurement = new MeasurementService();
        Network = new NetworkService();
        AppInstall = new AppInstallService();
        Fixes = new FixService();
        Ram = new RamService();
        Startup = new StartupService();
        Scripts = new ScriptService();
        StreamSession = new StreamSessionService();
        GameWatcher = new GameProfileWatcher();
        Updates = new UpdateService();
    }

    private string _page = "dashboard";
    public string Page { get => _page; set => Set(ref _page, value); }

    /// <summary>Normalized UI language: "ar" (default, RTL), "en", or "fr".</summary>
    public string Language
    {
        get
        {
            var l = (Settings.Language ?? "ar").Trim().ToLowerInvariant();
            return l.StartsWith("en") ? "en" : l.StartsWith("fr") ? "fr" : "ar";
        }
    }
    public bool IsRtl => Language == "ar";
    public bool SimpleMode => Settings.SimpleMode;

    /// <summary>Honors the user setting and the Windows animation setting.</summary>
    public bool ReducedMotion =>
        Settings.ReducedMotion || !SystemParameters.ClientAreaAnimation;

    public bool IsAdmin
    {
        get { try { return ElevationHelper.IsAdmin(); } catch { return false; } }
    }

    /// <summary>Localized string lookup from the active Strings.*.xaml dictionary.</summary>
    public string L(string key) =>
        Application.Current?.TryFindResource(key) as string ?? key;

    public event Action? LanguageChanged;
    public event Action? ModeChanged;
    public event Action<string, bool>? ToastRequested;
    public event Action<bool, string?>? ProgressChanged;

    public void Toast(string message, bool isError = false) =>
        ToastRequested?.Invoke(message, isError);

    /// <summary>Shows an engine result; antivirus conflicts get the explicit
    /// temporary-disable / exclusion prompt with re-enable reminder.</summary>
    public void ShowApplyResult(ApplyResult result)
    {
        var all = result.Message + "\n" + string.Join("\n", result.Details);
        if (all.Contains("[AV_PROMPT_NEEDED]", StringComparison.Ordinal))
        {
            var clean = all.Replace("[AV_PROMPT_NEEDED]", "").Trim();
            MessageBox.Show(L("AvPromptBody") + "\n\n" + clean, L("AvPromptTitle"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        Toast(result.Message.Replace("[AV_PROMPT_NEEDED]", "").Trim(), isError: !result.Success);
    }

    public void ShowProgress(string? message) => ProgressChanged?.Invoke(true, message);
    public void HideProgress() => ProgressChanged?.Invoke(false, null);
    public IProgress<string> ProgressReporter =>
        new Progress<string>(m => ProgressChanged?.Invoke(true, m));

    public void SetLanguage(string lang)
    {
        Settings.Language = lang;
        SaveSettings();
        ApplyLanguageDictionary();
        Raise(nameof(Language)); Raise(nameof(IsRtl));
        LanguageChanged?.Invoke();
    }

    public void SetSimpleMode(bool simple)
    {
        Settings.SimpleMode = simple;
        SaveSettings();
        Raise(nameof(SimpleMode));
        ModeChanged?.Invoke();
    }

    public void SaveSettings()
    {
        try { SettingsStore.Save(Settings); }
        catch (Exception ex) { Toast(ex.Message, isError: true); }
    }

    /// <summary>Swaps the merged Strings dictionary at runtime (live language switch).</summary>
    public void ApplyLanguageDictionary()
    {
        var app = Application.Current;
        if (app is null) return;
        var dicts = app.Resources.MergedDictionaries;
        for (int i = dicts.Count - 1; i >= 0; i--)
        {
            var src = dicts[i].Source?.OriginalString ?? "";
            if (src.Contains("Strings.", StringComparison.OrdinalIgnoreCase))
                dicts.RemoveAt(i);
        }
        dicts.Add(new ResourceDictionary
        {
            Source = new Uri($"Localization/Strings.{Language}.xaml", UriKind.Relative)
        });
    }

    /// <summary>Runs work with the progress overlay + honest toast on failure.</summary>
    public async Task<bool> RunBusyAsync(string message, Func<Task> work)
    {
        ShowProgress(message);
        try { await work(); return true; }
        catch (Exception ex)
        {
            Toast($"{L("Error")}: {ex.Message}", isError: true);
            return false;
        }
        finally { HideProgress(); }
    }
}
