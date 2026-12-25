using System.Text.Json;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace Ruznegar;

public sealed partial class MainWindow
{
    // Window placement is local to this desktop and independent of planner edits.
    sealed record MiniState(bool Open = false, bool Pinned = false, int? X = null, int? Y = null);
    static string MiniFile => Path.Combine(App.ProfileFolder, "mini-panel.json");
    static MiniState LoadMiniState()
    {
        try
        {
            if (File.Exists(MiniFile))
                return JsonSerializer.Deserialize<MiniState>(File.ReadAllText(MiniFile)) ?? new();
        }
        catch (Exception ex) { App.Log(ex); }
        return new();
    }

    MiniState miniState = LoadMiniState();
    Window? miniWindow;
    ScrollViewer? miniScroll;
    bool miniMoved;
    int miniRows;
    const int MiniWidth = 336;
    const int MiniHeader = 64;

    void SaveMiniState()
    {
        miniMoved = false;
        if (miniWindow != null)
        {
            var point = miniWindow.AppWindow.Position;
            miniState = miniState with { X = point.X, Y = point.Y };
        }
        try
        {
            File.WriteAllText(MiniFile + ".tmp", JsonSerializer.Serialize(miniState));
            File.Move(MiniFile + ".tmp", MiniFile, true);
        }
        catch (Exception ex) { App.Log(ex); }
    }

    void OpenMiniPanel(object sender, RoutedEventArgs args) => ShowMiniPanel();

    void ShowMiniPanel(bool activate = true)
    {
        if (exiting) return;
        if (miniWindow != null)
        {
            FitMiniPanel();
            miniWindow.Activate();
            TrayIcon.SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(miniWindow));
            return;
        }

        var panel = new Window { Title = "Ruznegar · Today" };
        miniWindow = panel;
        var app = panel.AppWindow;
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(panel);
        panel.Closed += (_, _) =>
        {
            // Exiting the whole app should restore the open panel on the next launch.
            miniState = miniState with { Open = exiting || tray.EndingSession };
            SaveMiniState();
            miniWindow = null;
            miniScroll = null;
            MiniButton.Background = Ink(0, 0);
        };
        try
        {
            app.IsShownInSwitchers = false;
            var presenter = (OverlappedPresenter)app.Presenter;
            presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsAlwaysOnTop = miniState.Pinned;
            ReminderBackdrop.RemoveNonClientFrame(hwnd);
            panel.SystemBackdrop = new ReminderBackdrop(hwnd);
            panel.Activated += (_, _) => ReminderBackdrop.HideFrame(hwnd);
            panel.Content = new Grid { RequestedTheme = ElementTheme.Dark, CornerRadius = new(25) };
            miniRows = 0;
            DrawMiniPanel();
            app.Changed += (_, e) =>
            {
                if (e.DidPositionChange && miniWindow == panel) miniMoved = true;
            };
            ((Grid)panel.Content).Loaded += (sender, _) =>
            {
                if (miniWindow != panel) return;
                var root = ((Grid)sender).XamlRoot;
                double scale = root.RasterizationScale;
                root.Changed += (_, _) =>
                {
                    if (miniWindow != panel || scale == root.RasterizationScale) return;
                    scale = root.RasterizationScale;
                    DispatcherQueue.TryEnqueue(() => { if (miniWindow == panel) FitMiniPanel(); });
                };
                FitMiniPanel();
            };
            app.Show(activate);
            ReminderBackdrop.HideFrame(hwnd);
            miniState = miniState with { Open = true };
            SaveMiniState();
        }
        catch (Exception ex)
        {
            App.Log(ex);
            panel.Close();
            Inform("Could not open the mini panel.");
        }
    }

    void FitMiniPanel(bool restore = false)
    {
        var panel = miniWindow!;
        var app = panel.AppWindow;
        double scale = Win32.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(panel)) / 96d;
        int Px(int units) => (int)Math.Round(units * scale);
        var position = app.Position;
        if (restore && miniState.X is int x && miniState.Y is int y)
            position = new PointInt32(x, y);
        bool first = restore && miniState.X == null;
        var area = (first ? DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary)
            : DisplayArea.GetFromPoint(position, DisplayAreaFallback.Nearest)).WorkArea;
        int w = Math.Min(Px(MiniWidth), area.Width);
        int h = Math.Min(Px(150 + miniRows * 60), area.Height);
        int right = area.X + area.Width - w;
        int left = Math.Clamp(first ? right - Px(24) : position.X, area.X, right);
        int top = Math.Clamp(first ? area.Y + Px(80) : position.Y, area.Y, area.Y + area.Height - h);
        app.MoveAndResize(new RectInt32(left, top, w, h));
        // Only the header is a Windows drag surface. Keep pin and close clickable.
        var input = InputNonClientPointerSource.GetForWindowId(app.Id);
        input.SetRegionRects(NonClientRegionKind.Caption,
            [new RectInt32(0, 0, w - Px(94), Px(MiniHeader))]);
    }

    void ToggleMiniPin()
    {
        if (miniWindow == null) return;
        var presenter = (OverlappedPresenter)miniWindow.AppWindow.Presenter;
        presenter.IsAlwaysOnTop = !presenter.IsAlwaysOnTop;
        miniState = miniState with { Pinned = presenter.IsAlwaysOnTop };
        SaveMiniState();
        DrawMiniPanel();
    }

    void DrawMiniPanel()
    {
        if (miniWindow is not Window panel) return;
        var day = today;
        var tasks = vm.For(day);
        int count = tasks.Count(t => t.Done(day));
        MiniButton.Background = SelectedFill;

        // Share the calendar's actual palette, accent lights and custom photo.
        var surface = (Grid)panel.Content;
        double offset = miniScroll?.VerticalOffset ?? 0;
        miniScroll = null;
        surface.Children.Clear();
        surface.Background = Root.Background;
        foreach (var light in new[] { SkyLight, PoolLight, EdgeLight })
            surface.Children.Add(new Border { Background = light.Background });
        if (Wallpaper.Source != null)
            surface.Children.Add(new Image { Source = Wallpaper.Source, Stretch = Stretch.UniformToFill,
                Opacity = Wallpaper.Opacity });
        surface.Children.Add(new Border { Background = InspectorShine.Background });

        var body = new Grid { RequestedTheme = Root.RequestedTheme, Padding = new(14, 0, 14, 10),
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(MiniHeader) },
                new RowDefinition { Height = new GridLength(28) },
                new RowDefinition(),
                new RowDefinition { Height = new GridLength(42) }
            }
        };
        surface.Children.Add(body);
        var header = new Grid { ColumnSpacing = 5 };
        Columns(header, 17, -1, 34, 34);
        var grip = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center };
        for (int i = 0; i < 3; i++)
        {
            var pair = Row(3);
            for (int j = 0; j < 2; j++)
                pair.Children.Add(new Border { Background = Muted, Width = 3, Height = 3, CornerRadius = new(2) });
            grip.Children.Add(pair);
        }
        Place(header, grip);
        var heading = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        heading.Children.Add(Label("Today", 20, TextColor, true));
        string persian = PersianText($"{day.JDay()} {day.JMonth()}");
        string date = vm.Options.Mode switch
        {
            CalendarMode.Global => day.Global("dddd, MMM d"),
            CalendarMode.Iranian => PersianText(day.Jalali()),
            _ => persian + "  ·  " + day.Global("ddd, MMM d")
        };
        var subtitle = Label(date, 12, Muted);
        if (!vm.Global) subtitle.FontFamily = PersianFont;
        heading.Children.Add(subtitle);
        Place(header, heading, 1);
        bool pinned = miniState.Pinned;
        var pin = ActionButton(Symbol(pinned ? "\uE77A" : "\uE718", 15, pinned ? Contrast : TextColor),
            pinned ? "Unpin from top" : "Pin on top", ToggleMiniPin);
        pin.Background = pinned ? Accent : Tile;
        var close = ActionButton(Symbol("\uE711", 13, TextColor), "Close mini panel", panel.Close);
        pin.Padding = close.Padding = new(0);
        pin.Width = close.Width = 34;
        Place(header, pin, 2);
        Place(header, close, 3);
        Place(body, header);

        var progress = new Grid { ColumnSpacing = 12, Margin = new(4, 0, 4, 9) };
        Columns(progress, 0, -1);
        Place(progress, Label($"{count} of {tasks.Length} done", 12, Accent, true));
        Place(progress, new ProgressBar { Height = 4, Background = Line, Foreground = Accent,
            VerticalAlignment = VerticalAlignment.Center, Maximum = Math.Max(1, tasks.Length), Value = count }, 1);
        Place(body, progress, 0, 1);

        if (tasks.Length == 0)
        {
            var empty = Row(9);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(Symbol("\uE787", 17, Accent));
            empty.Children.Add(Label("No plans for today", 14, Muted));
            Place(body, empty, 0, 2);
        }
        else
        {
            var list = new StackPanel { Spacing = 6, Padding = new(0, 0, 3, 0) };
            foreach (var task in tasks) list.Children.Add(MiniTask(task, day));
            var viewer = new ScrollViewer { Content = list, HorizontalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            if (offset > 0) viewer.Loaded += (_, _) => viewer.ChangeView(null, offset, null, true);
            miniScroll = Place(body, viewer, 0, 2);
        }

        var link = Row(7);
        link.Children.Add(Symbol("\uE787", 14, Accent));
        link.Children.Add(Label("Open calendar", 13, Accent, true));
        var open = ActionButton(link, "Open today's calendar", () => OpenReminder(DateTime.Today));
        open.HorizontalAlignment = HorizontalAlignment.Stretch;
        open.Background = SelectedFill;
        Place(body, open, 0, 3);
        int rows = Math.Clamp(tasks.Length, 1, 5);
        if (rows != miniRows)
        {
            bool first = miniRows == 0;
            miniRows = rows;
            FitMiniPanel(first);
        }
    }

    Button MiniTask(Plan task, DateTime day)
    {
        bool done = task.Done(day);
        var content = new Grid { ColumnSpacing = 9 };
        Columns(content, 22, -1, 0);
        var mark = new Border { Width = 21, Height = 21, CornerRadius = new(11),
            BorderBrush = done ? Accent : Muted, BorderThickness = new(1.5),
            Background = done ? Accent : null, Child = done ? Symbol("\uE73E", 11, Contrast) : null };
        Place(content, mark);
        var details = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var title = Label(task.Title, 14, done ? Muted : TextColor, true);
        if (done) title.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
        details.Children.Add(title);
        var meta = Row(6);
        meta.Children.Add(Label(task.Tag, 12, TagColor(task.Tag)));
        if (task.Weekly) meta.Children.Add(Symbol("\uE8EE", 11, Muted));
        if (task.Deadline) meta.Children.Add(Symbol("\uE7C1", 11, Gold));
        details.Children.Add(meta);
        Place(content, details, 1);
        Place(content, Label(task.Time, 13, done ? Muted : TextColor, true), 2);
        var button = ActionButton(content, (done ? "Mark incomplete · " : "Complete · ") + task.Title,
            () => vm.Toggle(task, day));
        button.Background = Tile;
        button.Height = 54;
        button.CornerRadius = new(15);
        button.Padding = new(11, 3, 13, 3);
        button.HorizontalAlignment = button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        return button;
    }
}
