using Microsoft.UI.Xaml;

namespace Ruznegar;

public partial class App : Application
{
#if DESKTOP_SMOKE
    public static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "test-data");
#elif GOOGLE_EDITION
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "RuznegarCloud");
#else
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Ruznegar");
#endif
    public static string ProfileFolder { get; internal set; } = Folder;
    MainWindow? window;
    EventWaitHandle? reopen;
    RegisteredWaitHandle? listener;

    public App()
    {
        Directory.CreateDirectory(Folder);
        UnhandledException += (_, e) => Log(e.Exception);
        InitializeComponent();
    }

    public static void Log(Exception e) => File.AppendAllText(Path.Combine(Folder, "errors.log"), $"{DateTime.Now} {e}\n");

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            bool background = Environment.GetCommandLineArgs().Contains("--background");
#if DESKTOP_SMOKE
            const string instanceKey = @"Local\Ruznegar.DesktopTest.Open";
#elif GOOGLE_EDITION
            const string instanceKey = @"Local\Ruznegar.Cloud.Open";
#elif DEBUG
            const string instanceKey = @"Local\Ruznegar.Development.Open";
#else
            const string instanceKey = @"Local\Ruznegar.Planner.Open";
#endif
            reopen = new EventWaitHandle(false, EventResetMode.AutoReset, instanceKey, out bool first);
            if (!first)
            {
                if (!background) reopen.Set();
                reopen.Dispose();
                Exit();
                return;
            }
            window = new MainWindow();
            var dispatcher = window.DispatcherQueue;
            listener = ThreadPool.RegisterWaitForSingleObject(reopen,
                (_, _) => dispatcher.TryEnqueue(() => window?.ShowPlanner()), null, Timeout.Infinite, false);
            window.Closed += (_, _) =>
            {
                listener.Unregister(null);
                reopen.Dispose();
                window = null;
            };
            window.Start(background);
#if DESKTOP_SMOKE
            if (Environment.GetCommandLineArgs().Contains("--smoke")) window.TestDesktop();
            else window.Close();
#endif
        }
        catch (Exception e) { Log(e); throw; }
    }
}
