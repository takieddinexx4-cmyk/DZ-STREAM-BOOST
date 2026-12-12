using System.Windows;
using System.Windows.Threading;
using DZStreamBoost.App.Services;
using DZStreamBoost.App.ViewModels;

namespace DZStreamBoost.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (CliHandler.TryHandle(e.Args)) { Shutdown(Environment.ExitCode); return; }
        CrashReporter.Install(); // local file only; never sends anything
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var vm = new MainViewModel();       // composition root: instantiates all services
        vm.ApplyLanguageDictionary();       // honor saved language before first paint
        var window = new MainWindow(vm);
        MainWindow = window;
        window.Show();
    }

    private void OnDispatcherUnhandledException(object sender,
        DispatcherUnhandledExceptionEventArgs e)
    {
        // Keep the app alive and tell the user honestly instead of crashing silently.
        e.Handled = true;
        try
        {
            MessageBox.Show(e.Exception.Message, "DZ STREAM BOOST",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch { /* last resort: swallow so the shell survives */ }
    }
}
