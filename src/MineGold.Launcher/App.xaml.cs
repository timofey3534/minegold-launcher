using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace MineGold.Launcher;

public partial class App : Application
{
    private static readonly string LogFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        "minegold-crash.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            WriteLog("UnhandledException", args.ExceptionObject?.ToString() ?? "unknown");

        DispatcherUnhandledException += (_, args) =>
        {
            WriteLog("DispatcherUnhandledException", args.Exception.ToString());
            MessageBox.Show(args.Exception.Message, "MineGold — Ошибка запуска",
                MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
            Shutdown(1);
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            WriteLog("UnobservedTaskException", args.Exception.ToString());
            args.SetObserved();
        };

        base.OnStartup(e);
    }

    private static void WriteLog(string kind, string message)
    {
        try
        {
            var text = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {kind}\n{message}\n\n";
            File.AppendAllText(LogFile, text);
        }
        catch { }
    }
}
