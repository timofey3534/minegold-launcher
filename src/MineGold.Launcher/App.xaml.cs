using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MineGold.Launcher;

public partial class App : Application
{
    private static readonly string LogFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
        "minegold-crash.log");

    public App()
    {
        // Force software rendering to avoid STATUS_FATAL_USER_CALLBACK_EXCEPTION
        // (0xc000041d) crash on machines with broken/missing GPU drivers.
        try { RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; }
        catch { }

        WriteLog("Startup", $"OS: {Environment.OSVersion}  CPU: {Environment.ProcessorCount}  x64: {Environment.Is64BitOperatingSystem}");
    }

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
