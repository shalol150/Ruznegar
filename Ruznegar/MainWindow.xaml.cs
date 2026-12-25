using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Windows.AppNotifications;
using Windows.UI;
using Windows.Graphics;
using System.Diagnostics;

namespace Ruznegar;

public sealed partial class MainWindow : Window
{
#if GOOGLE_EDITION
    PlannerViewModel vm = new(Path.Combine(App.Folder, "guest.db"));
#elif DEBUG
    readonly PlannerViewModel vm = new(Path.Combine(App.Folder, "development.db"));
#else
    readonly PlannerViewModel vm = new(Path.Combine(App.Folder, "planner.db"));
#endif
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly TrayIcon tray;
    bool exiting;
    DateTime today = DateTime.Today;
    bool registered;
    bool compact;
    bool shortWindow;
    bool Light => vm.Options.Light;
    static readonly string[] Accents = ["Sky", "Lilac", "Mint", "Peach"];
    static readonly uint[] DarkColors = [0x91BEFF, 0xC3AAFF, 0x72DDC1, 0xFFBA8C];
    static readonly uint[] LightColors = [0x155EB9, 0x6E43B9, 0x006F5D, 0xA34506];

    static SolidColorBrush Ink(uint rgb, byte opacity = 255) =>
        new(Color.FromArgb(opacity, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
    SolidColorBrush Tone(uint dark, uint light) => Ink(Light ? light : dark);
    SolidColorBrush Tile => Light ? Ink(0xFFFFFF, 140) : Ink(0xFFFFFF, 17);
    SolidColorBrush Line => Light ? Ink(0x223956, 36) : Ink(0xFFFFFF, 38);
    SolidColorBrush Muted => Tone(0xC0CFE3, 0x455973);
    SolidColorBrush TextColor => Tone(0xF3F5FB, 0x1A2030);
    SolidColorBrush Accent => Ink((Light ? LightColors : DarkColors)[vm.Options.Accent]);
    SolidColorBrush Gold => Tone(0xFFBD79, 0xA54E06);
    SolidColorBrush Contrast => Tone(0x10203A, 0xFFFFFF);
    static SolidColorBrush Tint(SolidColorBrush brush, byte opacity = 32)
    {
        var color = brush.Color;
        color.A = opacity;
        return new(color);
    }
    SolidColorBrush TagColor(string tag) => tag switch
    {
        "Wellness" => Tone(0x6BDEC1, 0x00745C),
        "Creative" => Tone(0xC4A5FF, 0x7940B5),
        "Personal" => Tone(0xFFAAAC, 0xA1324A),
        "Family" or "Cultural" => Gold,
        _ => Accent
    };

    public MainWindow()
    {
        InitializeComponent();
#if GOOGLE_EDITION
        InitializeCloud();
#endif
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Ruznegar.ico"));
        Logo.Source = Picture("Ruznegar.png");
        Root.DataContext = vm;
        ExtendsContentIntoTitleBar = true;
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        SetTitleBar(DragRegion);
        SystemBackdrop = new DesktopAcrylicBackdrop();
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        double scale = Win32.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96d;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(960 * scale);
            presenter.PreferredMinimumHeight = (int)(610 * scale);
        }
        int w = Math.Min(area.Width - 24, (int)(1430 * scale));
        int h = Math.Min(area.Height - 28, (int)(910 * scale));
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width-w)/2, area.Y + (area.Height-h)/2, w, h));
        Mode.SelectedIndex = (int)vm.Options.Mode;
        Root.SizeChanged += (_, e) =>
        {
            bool wasCompact = compact, wasShort = shortWindow;
            compact = e.NewSize.Width < 1160;
            shortWindow = e.NewSize.Height < 755;
            Workspace.ColumnDefinitions[1].Width = new(Math.Clamp(e.NewSize.Width * .265, 292, 388));
            Workspace.Padding = new(compact ? 12 : 20, shortWindow ? 10 : 18, compact ? 12 : 20, shortWindow ? 9 : 16);
            Workspace.ColumnSpacing = compact ? 12 : 18;
            Toolbar.ColumnSpacing = compact ? 7 : 12;
            DashboardLabel.Visibility = Show(!compact);
            MiniLabel.Visibility = Show(!compact);
            Search.Width = compact ? 208 : 276;
#if GOOGLE_EDITION
            AppBrand.Text = compact ? "Ruznegar" : "Ruznegar Cloud";
            Search.Width = compact ? 180 : 240;
#endif
            SizeHero(e.NewSize.Height);
            Heading.FontSize = compact ? 21 : 26;
            if (e.PreviousSize.Width == 0 || compact != wasCompact || shortWindow != wasShort ||
                (e.NewSize.Height < 824) != (e.PreviousSize.Height < 824) ||
                (e.NewSize.Height < 850) != (e.PreviousSize.Height < 850)) Render();
        };
        vm.PropertyChanged += RefreshPlanner;
        tray = new TrayIcon(WinRT.Interop.WindowNative.GetWindowHandle(this),
            Path.Combine(AppContext.BaseDirectory, "Assets", "Ruznegar.ico"),
            () => DispatcherQueue.TryEnqueue(ShowPlanner),
            () => DispatcherQueue.TryEnqueue(() => ShowMiniPanel()),
            () => DispatcherQueue.TryEnqueue(Quit));
        AppWindow.Closing += (_, e) =>
        {
            if (exiting || !vm.Options.CloseToTray || !tray.Available || tray.EndingSession) return;
            e.Cancel = true;
            AppWindow.Hide();
        };
        try
        {
            AppNotificationManager.Default.NotificationInvoked += OnNotification;
            AppNotificationManager.Default.Register("Ruznegar", new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "Ruznegar.png")));
            registered = true;
        }
        catch (Exception ex) { App.Log(ex); }
        clock.Tick += (_, _) => Tick();
        Closed += (_, _) =>
        {
            exiting = true;
            clock.Stop();
#if GOOGLE_EDITION
            cloudLifetime.Cancel();
#endif
            miniWindow?.Close();
            tray.Dispose();
            ClosePopups();
            AppNotificationManager.Default.NotificationInvoked -= OnNotification;
            if (registered)
            {
                try { AppNotificationManager.Default.Unregister(); }
                catch (Exception ex) { App.Log(ex); }
            }
            vm.Dispose();
        };
        Render();
    }

    public void Start(bool background)
    {
        if (!background || !tray.Available) Activate();
        if (!tray.Available) Inform("System tray unavailable. Closing the window will exit Ruznegar.");
        clock.Start();
        Tick();
        if (miniState.Open) ShowMiniPanel(false);
#if GOOGLE_EDITION
        StartCloud(background);
#endif
    }

    public void ShowPlanner()
    {
        if (exiting) return;
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        AppWindow.Show();
        Activate();
        TrayIcon.SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
    }

    void Quit()
    {
        exiting = true;
        Close();
    }

    static class Win32
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr window);
    }

    void Tick()
    {
#if GOOGLE_EDITION
        CloudTick();
#endif
        if (miniMoved) SaveMiniState();
        var now = DateTime.Now;
        if (today != now.Date)
        {
            bool follow = vm.Selected == today;
            today = now.Date;
            if (follow) vm.Selected = today;
            else Render();
        }
        foreach (var plan in vm.Due(now))
            Deliver(plan.Title, $"{plan.Time}   ·   {plan.Tag}", plan.LastReminder!.Value.Date,
                plan.EnabledAlerts(vm.Options), vm.Options.PopupCorner);
    }

    void Inform(string message)
    {
        Notice.Message = message;
        Notice.IsOpen = true;
    }

    static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
    static TextBlock Label(string text, double size = 14, Brush? color = null, bool bold = false)
    {
        var block = new TextBlock { Text = text, FontSize = size, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis };
        if (bold) block.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        if (color != null) block.Foreground = color;
        return block;
    }

    static T Place<T>(Grid grid, T child, int col = 0, int row = 0) where T : FrameworkElement
    {
        Grid.SetColumn(child, col);
        Grid.SetRow(child, row);
        grid.Children.Add(child);
        return child;
    }

    static void Columns(Grid grid, params double[] widths)
    {
        foreach (double width in widths)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width == 0 ? GridLength.Auto :
                width < 0 ? new GridLength(-width, GridUnitType.Star) : new GridLength(width) });
    }

    static StackPanel Row(double gap = 8) => new() { Orientation = Orientation.Horizontal,
        VerticalAlignment = VerticalAlignment.Center, Spacing = gap };
    static FontIcon Symbol(string glyph, double size = 14, Brush? color = null)
    {
        var icon = new FontIcon { Glyph = glyph, FontSize = size };
        if (color != null) icon.Foreground = color;
        return icon;
    }

    static Button ActionButton(object content, string tooltip, Action action)
    {
        var button = new Button { Content = content, Style = (Style)Application.Current.Resources["Tool"] };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, tooltip);
        ToolTipService.SetToolTip(button, tooltip);
        button.Click += (_, _) => action();
        return button;
    }

    static BitmapImage? Picture(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var path = Path.IsPathRooted(name) ? name : Path.Combine(AppContext.BaseDirectory, "Assets", name);
        return File.Exists(path) ? new BitmapImage(new Uri(path)) { DecodePixelWidth = 960 } : null;
    }

    void RefreshPlanner(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        Render();
#if GOOGLE_EDITION
        if (string.IsNullOrEmpty(args.PropertyName)) ScheduleSync();
#endif
    }

    void Render()
    {
        Root.RequestedTheme = Light ? ElementTheme.Light : ElementTheme.Dark;
        ApplyGlass();
        AppWindow.TitleBar.ButtonForegroundColor = TextColor.Color;
        AppWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent;
        AppWindow.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        Tabs.Children.Clear();
        foreach (var view in Enum.GetValues<Period>())
        {
            var button = ActionButton(Label(view.ToString(), 13, view == vm.View ? Accent : Muted, true),
                $"{view} view", () => vm.View = view);
            button.Padding = new(compact ? 8 : 15, 4, compact ? 8 : 15, 4);
            if (view == vm.View)
            {
                button.Background = SelectedFill;
                button.BorderThickness = new(1);
                button.BorderBrush = Tabs.BorderBrush;
            }
            Tabs.Children.Add(button);
        }
        Legend.Children.Clear();
        var tags = vm.Days.SelectMany(vm.For).Select(p => p.Tag).Distinct().Order().ToArray();
        Legend.Visibility = Show(tags.Length > 0 && !shortWindow);
        foreach (var name in tags)
        {
            var color = TagColor(name);
            var row = Row(6);
            row.Children.Add(new Border { CornerRadius = new(5), Background = color, Width = 7, Height = 7 });
            row.Children.Add(Label(name, 12, Muted));
            Legend.Children.Add(row);
        }
        DrawCalendar();
        DrawInspector();
        DrawMiniPanel();
#if GOOGLE_EDITION
        UpdateAccount();
#endif
    }

    void SizeHero(double height) =>
        Hero.Height = CoverPhoto.Source == null ? 146 : Math.Clamp(height * .245, 146, 245);

    void DrawInspector()
    {
        var d = vm.Selected;
        var photo = vm.Photo(d);
        var plans = vm.For(d);
        CoverPhoto.Source = Picture(photo?.Image ?? "");
        bool hasPhoto = CoverPhoto.Source != null;
        SizeHero(Root.ActualHeight);
        PhotoShade.Visibility = Show(hasPhoto);
        Badge.Background = hasPhoto ? Ink(0x0C1423, 175) : Tint(Accent, 40);
        DateBadge.Foreground = hasPhoto ? Ink(0xFFFFFF) : Accent;
        Customize.Background = hasPhoto ? Badge.Background : Tile;
        Customize.Foreground = DateTitle.Foreground = hasPhoto ? Ink(0xFFFFFF) : TextColor;
        DateSubtitle.Foreground = hasPhoto ? Ink(0xEBEBF2) : Muted;
        DateBadge.Text = (d == today ? "Today" : d.Global("dddd")) + (photo?.Icon.Length > 0 ? "  " + photo.Icon : "");
        DateTitle.Text = vm.Global ? d.Global("d MMMM yyyy") : PersianText(d.Jalali());
        DateSubtitle.Text = vm.Global ? d.Global("dddd") + ", " + PersianText(d.Jalali()) : d.Global();
        DateTitle.FontFamily = vm.Global ? DefaultFont : PersianFont;
        DateSubtitle.FontFamily = vm.Global ? PersianFont : DefaultFont;
        var holiday = d.Holiday(vm.Options);
        Caption.Text = string.Join("  ·  ", new[] { holiday, photo?.Caption }.Where(s => !string.IsNullOrWhiteSpace(s)));
        ToolTipService.SetToolTip(Caption, Caption.Text);
        CopyPlans.IsEnabled = DeletePlans.IsEnabled = plans.Length > 0;
        RefreshPaste();
        Caption.Visibility = Show(Caption.Text.Length > 0 && (!shortWindow || holiday.Length > 0));
        int count = plans.Count(p => p.Done(d));
        Counts.Text = $"{count} of {plans.Length} done";
        Counts.Foreground = Accent;
        Progress.Foreground = Accent;
        Progress.Value = plans.Length == 0 ? 0 : count * 100d / plans.Length;
        EmptyState.Visibility = Show(plans.Length == 0);
        PlanHeading.Visibility = Progress.Visibility = PlanScroll.Visibility = Show(plans.Length != 0);
        PlanList.Children.Clear();
        for (int i = 0; i < plans.Length; i++) PlanList.Children.Add(PlanCard(plans, i, d));
    }

    Grid PlanCard(Plan[] plans, int index, DateTime d)
    {
        var plan = plans[index];
        var card = new Grid { Background = Tile, BorderBrush = CellRim, BorderThickness = new(1), CornerRadius = new(16), Padding = new(7, 6, 5, 6) };
        Columns(card, 32, -1, 0, 0);
        bool done = plan.Done(d);
        var check = ActionButton(Symbol(done ? "\uE73E" : "\uEA3A", 20, done ? TagColor("Wellness") : Muted),
            done ? "Mark incomplete" : "Complete plan", () => vm.Toggle(plan, d));
        check.Padding = new(4);
        Place(card, check);
        var details = new StackPanel { Spacing = 5 };
        var title = Label(plan.Title, 14, done ? Muted : TextColor, true);
        title.TextWrapping = TextWrapping.Wrap;
        title.MaxLines = 2;
        if (done) title.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
        details.Children.Add(title);
        var meta = Row(8);
        if (!plan.Untimed) meta.Children.Add(Label(plan.Time, 12, Muted, true));
        meta.Children.Add(Label(plan.Tag, 12, TagColor(plan.Tag), true));
        if (plan.Weekly) meta.Children.Add(Symbol("\uE8EE", 12, Muted));
        if (plan.SelectedAlerts != ReminderChannels.None)
        {
            var bell = Symbol("\uEA8F", 12, Muted);
            ToolTipService.SetToolTip(bell, "At start: " + AlertNames(plan.SelectedAlerts));
            meta.Children.Add(bell);
        }
        if (plan.Deadline) meta.Children.Add(Symbol("\uE7C1", 12, Gold));
        details.Children.Add(meta);
        if (plan.Project.Length != 0) details.Children.Add(Label(plan.Project, 12, Muted));
        var edit = ActionButton(details, "Edit " + plan.Title, () => EditPlan(plan, d));
        edit.HorizontalAlignment = HorizontalAlignment.Stretch;
        edit.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        edit.Padding = new(6);
        Draggable(edit, plan, d);
        Place(card, edit, 1);
        if (plan.Application.Length > 0)
            Place(card, ActionButton(Symbol("\uE768", 15, Accent), "Launch " + plan.Application,
                () => Launch(plan.Application)), 2);
        if (plans.Length > 1)
        {
            var buttons = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            foreach (int delta in new[] { -1, 1 })
            {
                int to = index + delta;
                var arrow = ActionButton(Symbol(delta < 0 ? "\uE70E" : "\uE70D", 11, Muted),
                    delta < 0 ? "Move up" : "Move down", () => vm.Reorder(d, plan, plans[to]));
                arrow.IsEnabled = to >= 0 && to < plans.Length;
                arrow.Padding = new(6, 4, 6, 4);
                arrow.MinHeight = 0;
                arrow.Height = 25;
                buttons.Children.Add(arrow);
            }
            Place(card, buttons, 3);
            OrderTarget(card, plan, d);
        }
        return card;
    }

    void Launch(string path)
    {
        if (!File.Exists(path) || !Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
        {
            Inform("Application not found. Edit this plan to choose another executable.");
            return;
        }
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! }); }
        catch (Exception ex) { Inform(ex.Message); }
    }

    void Previous(object sender, RoutedEventArgs args) => vm.Navigate(-1);
    void Next(object sender, RoutedEventArgs args) => vm.Navigate(1);
    void GoToday(object sender, RoutedEventArgs args) => vm.Selected = DateTime.Today;
    void ModeChanged(object sender, SelectionChangedEventArgs args)
    {
        if (Mode.SelectedIndex < 0 || (int)vm.Options.Mode == Mode.SelectedIndex) return;
        vm.Options.Mode = (CalendarMode)Mode.SelectedIndex;
        vm.ChangeSettings(vm.Options);
    }
}
