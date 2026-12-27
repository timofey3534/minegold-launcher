using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace MineGold.Avalonia;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            WriteLog("UnhandledException", e.ExceptionObject.ToString() ?? "");

        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            WriteLog("DispatcherUnhandledException", e.Exception.ToString());
            e.Handled = true;
            Shutdown(1);
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            WriteLog("UnobservedTaskException", e.Exception.ToString());
            e.SetObserved();
        };

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();

        base.OnFrameworkInitializationCompleted();
    }

    public void Shutdown(int exitCode = 0)
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown(exitCode);
    }

    private static void WriteLog(string kind, string message)
    {
        try
        {
            var dir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                dir = Path.GetTempPath();
            File.AppendAllText(Path.Combine(dir, "minegold-crash.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {kind}\n{message}\n\n");
        }
        catch { }
    }
}
