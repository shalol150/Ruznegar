#if DESKTOP_SMOKE
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.AppNotifications;

namespace Ruznegar;

public sealed partial class MainWindow
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool PostMessage(nint hwnd, uint message, nuint w, nint l);

    public async void TestDesktop()
    {
        string report = Path.Combine(App.Folder, "smoke.txt");
        void Check(string test, bool ok)
        {
            File.AppendAllText(report, (ok ? "PASS " : "FAIL ") + test + "\n");
            if (!ok) throw new Exception(test);
        }
        try
        {
            await Task.Delay(800);
            Check("system tray registered", tray.Available);
            Check("hidden background launch", !AppWindow.IsVisible);
            if (Environment.GetCommandLineArgs().Contains("--report-test"))
            {
                await TestProductivity(Check);
                File.AppendAllText(report, "DONE\n");
                return;
            }
#if GOOGLE_EDITION
            if (Environment.GetCommandLineArgs().Contains("--cloud-test"))
            {
                await TestCloud(Check);
                File.AppendAllText(report, "DONE\n");
                return;
            }
#endif
            if (Environment.GetCommandLineArgs().Contains("--mini-test"))
            {
                await TestMiniPanel(Check);
                File.AppendAllText(report, "DONE\n");
                return;
            }
            if (Environment.GetCommandLineArgs().Contains("--glass-test"))
            {
                await TestReminderSurface(Check);
                File.AppendAllText(report, "DONE\n");
                return;
            }
            File.AppendAllText(report, $"registered={registered} enabled={CanNotify()}\n");
            vm.Options.PopupCorner = PopupCorner.TopRight;
            vm.Options.Alerts = ReminderChannels.All;
            var sample = new Plan { Title = "Ruznegar test reminder", Remind = true,
                Channels = ReminderChannels.Both, Start = DateTime.Now.AddSeconds(-1) };
            vm.Put(sample);
            Tick();
            await Task.Delay(1000);
            Check("popup displayed with main window hidden", reminderWindow?.AppWindow.IsVisible == true && !AppWindow.IsVisible);
            var app = reminderWindow!.AppWindow;
            var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(app.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
            Check("top-right popup", app.Position.X > area.X + area.Width / 2 && app.Position.Y < area.Y + area.Height / 2);
            if (registered)
            {
                var history = await AppNotificationManager.Default.GetAllAsync();
                var testAlerts = history.Where(n => n.Payload.Contains("Ruznegar test reminder")).ToList();
                File.AppendAllText(report, $"Test notification in Windows history: {testAlerts.Count > 0}\n");
                Check("Windows alert has no automatic sound", testAlerts.Any(n => n.Payload.Contains("silent", StringComparison.OrdinalIgnoreCase)));
                foreach (var alert in testAlerts) await AppNotificationManager.Default.RemoveByIdAsync(alert.Id);
            }
            Tick();
            Check("reminder delivered once", pending.Count == 0 && sample.LastReminder != null);
            vm.Delete(sample);
            ClosePopups();
            foreach (var corner in Enum.GetValues<PopupCorner>())
            {
                TestReminder(ReminderChannels.Popup, corner);
                await Task.Delay(180);
                var test = reminderWindow!.AppWindow;
                bool right = test.Position.X > area.X + area.Width / 2;
                bool top = test.Position.Y < area.Y + area.Height / 2;
                Check($"preview at {corner}", right == (corner is PopupCorner.TopRight or PopupCorner.BottomRight)
                    && top == (corner is PopupCorner.TopLeft or PopupCorner.TopRight));
            }
            ClosePopups();
            Check("no bell for visual previews", ReminderBell.LastPlayback == null);
            var soundOnly = new Plan { Title = "Bell only", Remind = true, Channels = ReminderChannels.Bell,
                Start = DateTime.Now.AddSeconds(-1) };
            vm.Put(soundOnly);
            Tick();
            Check("sound-only delivery", reminderWindow == null && ReminderBell.LastPlayback is { } play && await play);
            vm.Delete(soundOnly);
            ShowPlanner();
            await Task.Delay(500);
            Check("restore main window", AppWindow.IsVisible && reminderWindow == null);
            PostMessage(WinRT.Interop.WindowNative.GetWindowHandle(this), 0x10, 0, 0);
            await Task.Delay(700);
            Check("window close hides to tray", !AppWindow.IsVisible && tray.Available && clock.IsEnabled);
            using var second = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                Environment.ProcessPath!) { UseShellExecute = false });
            await second!.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(12));
            Check("second process exits", second.ExitCode == 0);
            await Task.Delay(400);
            Check("relaunch restores existing window", AppWindow.IsVisible);
            EditPlan(new Plan { Title = "Edit test", Start = DateTime.Today.AddHours(12),
                Remind = true, Channels = ReminderChannels.Bell | ReminderChannels.Popup }, DateTime.Today);
            await Task.Delay(500);
            var editor = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot)
                .Select(p => p.Child).SelectMany(Descendants)
                .OfType<Microsoft.UI.Xaml.Controls.ContentDialog>().FirstOrDefault();
            if (editor != null)
            {
                var boxes = Descendants(editor).OfType<Microsoft.UI.Xaml.Controls.CheckBox>()
                    .ToDictionary(b => b.Content.ToString()!, b => b.IsChecked);
                Check("plan editor loads the three independent choices",
                    boxes["Bell sound"] == true && boxes["Pop-up"] == true && boxes["Notification"] == false);
                editor.Hide();
                await Task.Delay(350);
            }
            else Check("plan editor opened", false);
            ReminderSettings(this, new RoutedEventArgs());
            await Task.Delay(500);
            var dialogs = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot);
            Check("settings dialog opens", dialogs.Count > 0);
            File.AppendAllText(report, "DONE\n");
        }
        catch (Exception ex) { App.Log(ex); }
        finally { Quit(); }
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern nint HitTestMessage(nint hwnd, uint message, nuint w, nint l);

    async Task TestMiniPanel(Action<string, bool> check)
    {
        if (miniState.Open)
            check("startup restores panel without opening planner", miniWindow?.AppWindow.IsVisible == true && !AppWindow.IsVisible);
        foreach (var old in vm.Plans.ToArray()) vm.Delete(old);
        vm.Selected = today.AddDays(1);
        ShowMiniPanel();
        await Task.Delay(500);
        var panel = miniWindow!;
        var app = panel.AppWindow;
        var presenter = (Microsoft.UI.Windowing.OverlappedPresenter)app.Presenter;
        IEnumerable<T> Find<T>() => Descendants(panel.Content).OfType<T>();
        bool Has(string text) => Find<TextBlock>().Any(label => label.Text == text);
        async Task Press(string text)
        {
            var button = Find<Button>().First(b => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(b) == text);
            ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
            await Task.Delay(300);
        }
        check("standalone empty panel with planner hidden", app.IsVisible && !AppWindow.IsVisible && Has("No plans for today"));
        ShowMiniPanel();
        check("single instance", miniWindow == panel);
        if (presenter.IsAlwaysOnTop) ToggleMiniPin();
        var plan = new Plan { Title = "Daily task", Start = today.AddHours(11) };
        var routine = new Plan { Title = "Weekly task", Weekly = true, Start = today.AddDays(-7).AddHours(9) };
        vm.Put(new Plan { Title = "Other day", Start = vm.Selected });
        vm.Put(plan);
        vm.Put(routine);
        await Task.Delay(300);
        check("today and weekly occurrence only", Has(plan.Title) && Has(routine.Title) && !Has("Other day") && Has("0 of 2 done"));
        check("sorted by time", Find<TextBlock>().Where(b => b.Text.EndsWith(" task")).Select(b => b.Text)
            .SequenceEqual(new[] { routine.Title, plan.Title }));
        await Press("Complete · Weekly task");
        check("completion sync to calendar", routine.Done(today) && !routine.Done(today.AddDays(-7)) && Has("1 of 2 done"));
        vm.Toggle(routine, today);
        var updated = vm.Options.Copy();
        updated.Light = !updated.Light;
        updated.Accent = (updated.Accent + 1) % 4;
        updated.BackgroundPreset = updated.Light ? "fern" : "iris";
        vm.ChangeSettings(updated);
        await Task.Delay(250);
        check("calendar completion and appearance sync", Has("0 of 2 done") &&
            ((Grid)panel.Content).Background == Root.Background && Find<ProgressBar>().Single().Foreground is
            Microsoft.UI.Xaml.Media.SolidColorBrush brush && brush.Color == Accent.Color &&
            Find<TextBlock>().First(b => b.Text == "Today").ActualTheme == Root.RequestedTheme);
        await Press("Pin on top");
        check("pin", presenter.IsAlwaysOnTop);
        var input = Microsoft.UI.Input.InputNonClientPointerSource.GetForWindowId(app.Id);
        var caption = input.GetRegionRects(Microsoft.UI.Input.NonClientRegionKind.Caption);
        check("native draggable header excludes controls", caption.Length == 1 && caption[0].Width > app.Size.Width / 2 &&
            caption[0].Width < app.Size.Width - 65 && caption[0].Height >= 55);
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(app.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        app.Move(new Windows.Graphics.PointInt32(area.X + 73, area.Y + 82));
        await Task.Delay(250);
        var pos = app.Position;
        var handle = WinRT.Interop.WindowNative.GetWindowHandle(panel);
        nint Hit(int x, int y) => HitTestMessage(handle, 0x84, 0, ((pos.Y + y) << 16) | ((pos.X + x) & 0xFFFF));
        check("Windows hit testing separates drag area, list and buttons", Hit(60, 33) == 2 &&
            Hit(60, caption[0].Height + 20) == 1 && Hit(app.Size.Width - 40, 30) == 1);
        check("move and no border", pos.X == area.X + 73 && pos.Y == area.Y + 82 && app.Size.Width == app.ClientSize.Width);
        for (int i = 0; i < 6; i++) vm.Put(new Plan { Title = "More " + i, Start = today.AddHours(14 + i) });
        await Task.Delay(250);
        var scroll = Find<ScrollViewer>().First();
        check("long list scrolls", scroll.ScrollableHeight > 0);
        scroll.ChangeView(null, scroll.ScrollableHeight, null, true);
        await Task.Delay(200);
        vm.Toggle(plan, today);
        await Task.Delay(250);
        check("scroll position retained", Find<ScrollViewer>().First().VerticalOffset > 0);
        await Press("Open today's calendar");
        check("calendar link", AppWindow.IsVisible && vm.Selected == today);
        PostMessage(WinRT.Interop.WindowNative.GetWindowHandle(this), 0x10, 0, 0);
        await Task.Delay(400);
        check("panel stays open in tray", !AppWindow.IsVisible && app.IsVisible && presenter.IsAlwaysOnTop);
        await Press("Close mini panel");
        var state = LoadMiniState();
        check("manual close preserves position and pin", miniWindow == null && !state.Open && state.Pinned &&
            state.X == pos.X && state.Y == pos.Y && clock.IsEnabled);
        OpenMiniPanel(MiniButton, new RoutedEventArgs());
        await Task.Delay(350);
        var reopened = miniWindow!.AppWindow;
        check("manual reopen restores panel", reopened.IsVisible && reopened.Position.X == pos.X &&
            reopened.Position.Y == pos.Y && ((Microsoft.UI.Windowing.OverlappedPresenter)reopened.Presenter).IsAlwaysOnTop);
        ToggleMiniPin();
        check("unpin", !((Microsoft.UI.Windowing.OverlappedPresenter)reopened.Presenter).IsAlwaysOnTop);
        foreach (var row in vm.Plans.ToArray()) vm.Delete(row);
        check("empty state after deletes", Descendants(miniWindow.Content).OfType<TextBlock>()
            .Any(b => b.Text == "No plans for today"));
        check("save open on exit", LoadMiniState().Open);
    }

    [DllImport("user32.dll")] static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(nint dc, int x, int y);

    // Sample the test card over two known fills. No screen images or user content are saved.
    async Task TestReminderSurface(Action<string, bool> check)
    {
        var fill = new Microsoft.UI.Xaml.Controls.Grid { Background = Ink(0x151515) };
        var behind = new Window { Content = fill, Title = "Glass test surface" };
        var panel = behind.AppWindow;
        panel.IsShownInSwitchers = false;
        var presenter = (Microsoft.UI.Windowing.OverlappedPresenter)panel.Presenter;
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsAlwaysOnTop = true;
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(panel.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        double scale = Win32.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(behind)) / 96d;
        int width = (int)(430 * scale), height = (int)(176 * scale);
        panel.MoveAndResize(new Windows.Graphics.RectInt32(area.X + area.Width - width, area.Y, width, height));
        panel.Show(false);
        try
        {
            foreach (bool light in new[] { false, true })
            {
                vm.Options.Light = light;
                Render();
                fill.Background = Ink(0x151515);
                TestReminder(ReminderChannels.Popup, PopupCorner.TopRight);
                await Task.Delay(600);
                check("glass popup shown", reminderWindow?.AppWindow.IsVisible == true);
                var app = reminderWindow!.AppWindow;
                check("no non-client border", app.ClientSize.Width == app.Size.Width && app.ClientSize.Height == app.Size.Height);
                check("open and dismiss controls remain available", Descendants(reminderWindow.Content)
                    .OfType<Microsoft.UI.Xaml.Controls.Button>().Count(b => b.IsEnabled) == 2);
                int[] Samples()
                {
                    var dc = GetDC(0);
                    try
                    {
                        int Read(int dx, int dy) => (int)(GetPixel(dc, app.Position.X + dx, app.Position.Y + dy) & 255);
                        int w = app.Size.Width, h = app.Size.Height;
                        return [Read(1, 1), Read((int)(56 * scale), (int)(28 * scale)),
                            Read(w/2, 0), Read(w/2, 1), Read(w/2, 2), Read(w/2, 4),
                            Read(0, h/2), Read(1, h/2), Read(w-1, h/2), Read(w-2, h/2),
                            Read(w/2, h-1), Read(w/2, h-2)];
                    }
                    finally { ReleaseDC(0, dc); }
                }
                var dark = Samples();
                fill.Background = Ink(0xEEEEEE);
                await Task.Delay(400);
                var bright = Samples();
                File.AppendAllText(Path.Combine(App.Folder, "smoke.txt"),
                    $"Light={light} {app.Size.Width}x{app.Size.Height}, client {app.ClientSize.Width}x{app.ClientSize.Height}: {string.Join(',', dark)} -> {string.Join(',', bright)}\n");
                check("clear outside rounded corners", bright[0] - dark[0] > 170);
                check("visible background through tinted card", bright[1] - dark[1] is > 32 and < 175);
                check("no white frame", dark.Skip(2).All(channel => channel < 235));
                ClosePopups();
                await Task.Delay(150);
            }
        }
        finally { behind.Close(); }
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Descendants(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i)))
                yield return child;
    }
}
#endif
