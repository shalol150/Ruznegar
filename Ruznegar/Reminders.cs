using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Microsoft.Win32;
using Windows.Graphics;

namespace Ruznegar;

public sealed partial class MainWindow
{
    const string LoginKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
#if GOOGLE_EDITION
    const string LoginName = "RuznegarCloud";
#else
    const string LoginName = "Ruznegar";
#endif
    static string LoginCommand => $"\"{Environment.ProcessPath}\" --background";

    static bool StartsAtLogin()
    {
        using var key = Registry.CurrentUser.OpenSubKey(LoginKey);
        return key?.GetValue(LoginName) is string command && command.EndsWith(" --background", StringComparison.OrdinalIgnoreCase);
    }

    static void SetLogin(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(LoginKey);
        if (enabled) key.SetValue(LoginName, LoginCommand);
        else key.DeleteValue(LoginName, false);
    }

    bool CanNotify()
    {
        try { return registered && AppNotificationManager.Default.Setting == AppNotificationSetting.Enabled; }
        catch (Exception ex) { App.Log(ex); return false; }
    }

    static ReminderChannels ChannelsFor(bool windows, bool popup, bool bell) =>
        (windows ? ReminderChannels.Windows : 0) | (popup ? ReminderChannels.Popup : 0) |
        (bell ? ReminderChannels.Bell : 0);

    static string AlertNames(ReminderChannels channels)
    {
        var names = new List<string>();
        if (channels.HasFlag(ReminderChannels.Windows)) names.Add("Notification");
        if (channels.HasFlag(ReminderChannels.Popup)) names.Add("Pop-up");
        if (channels.HasFlag(ReminderChannels.Bell)) names.Add("Bell sound");
        return string.Join(", ", names);
    }

    void TestReminder(ReminderChannels channels, PopupCorner corner) =>
        Deliver("Test reminder", DateTime.Now.Global("HH:mm") + "   ·   Ruznegar",
            DateTime.Today, channels, corner, preview: true);

    async void ReminderSettings(object sender, RoutedEventArgs args)
    {
        var saved = vm.Options;
        var panel = new StackPanel { Width = 406, Spacing = 10 };
        ToggleSwitch Toggle(string name, bool enabled)
        {
            var line = new Grid { ColumnSpacing = 10 };
            Columns(line, -1, 0);
            Place(line, Label(name, 14, TextColor, true));
            var control = new ToggleSwitch { IsOn = enabled, OnContent = "", OffContent = "", MinWidth = 0 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(control, name);
            Place(line, control, 1);
            panel.Children.Add(line);
            return control;
        }
        void Hint(string text)
        {
            var hint = Label(text, 13, Muted);
            hint.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(hint);
        }
        Hint("Allow these alerts across all plans. Pick which ones to use when you add or edit a plan.");
        var toast = Toggle("Windows notifications", saved.Alerts.HasFlag(ReminderChannels.Windows));
        if (!CanNotify()) Hint("Windows notifications are unavailable. Enable desktop pop-ups to see reminders.");
        var popup = Toggle("Desktop pop-ups", saved.Alerts.HasFlag(ReminderChannels.Popup));
        var bell = Toggle("Bell sound", saved.Alerts.HasFlag(ReminderChannels.Bell));
        ReminderChannels Channels() => ChannelsFor(toast.IsOn, popup.IsOn, bell.IsOn);
        var corners = new[] { PopupCorner.TopLeft, PopupCorner.TopRight, PopupCorner.BottomLeft, PopupCorner.BottomRight };
        var position = new ComboBox { Header = "Desktop pop-up position", Width = 218,
            CornerRadius = new(12), ItemsSource = new[] { "Top left", "Top right", "Bottom left", "Bottom right" },
            SelectedIndex = Array.IndexOf(corners, saved.PopupCorner) };
        PopupCorner Corner() => position.SelectedIndex < 0 ? PopupCorner.BottomLeft : corners[position.SelectedIndex];
        var test = ActionButton("Test reminder", "Preview these alerts", () => TestReminder(Channels(), Corner()));
        test.Background = SelectedFill;
        test.VerticalAlignment = VerticalAlignment.Bottom;
        var controls = Row(14);
        controls.Children.Add(position);
        controls.Children.Add(test);
        void Update()
        {
            position.IsEnabled = popup.IsOn;
            test.IsEnabled = Channels() != ReminderChannels.None;
        }
        toast.Toggled += (_, _) => Update();
        popup.Toggled += (_, _) => Update();
        bell.Toggled += (_, _) => Update();
        Update();
        panel.Children.Add(controls);
        panel.Children.Add(new Border { Background = Line, Height = 1, Margin = new(0, 6, 0, 4) });
        var hide = Toggle("Close to system tray", saved.CloseToTray && tray.Available);
        hide.IsEnabled = tray.Available;
        bool login = false, writable = true;
        try { login = StartsAtLogin(); }
        catch (Exception ex) { App.Log(ex); writable = false; }
        var startup = Toggle("Start with Windows", login);
        startup.IsEnabled = writable;
        Hint("Starts in the system tray at sign-in. Right-click the calendar icon and choose Exit to quit.");
        var dialog = Dialog("Reminders and startup", panel);
        dialog.SecondaryButtonText = "Exit app";
        var answer = await dialog.ShowAsync();
        if (answer == ContentDialogResult.Secondary) { Quit(); return; }
        if (answer != ContentDialogResult.Primary) return;
        try
        {
            if (startup.IsOn != login) SetLogin(startup.IsOn);
            var draft = saved.Copy();
            draft.Alerts = Channels();
            draft.PopupCorner = Corner();
            if (tray.Available) draft.CloseToTray = hide.IsOn;
            vm.ChangeSettings(draft);
            if (!popup.IsOn) ClosePopups();
        }
        catch (Exception ex) { Inform("Could not save reminder settings. " + ex.Message); }
    }

    void OnNotification(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
    {
        var date = args.Arguments.TryGetValue("date", out var value) ? Dates.Parse(value) : null;
        DispatcherQueue.TryEnqueue(() => OpenReminder(date ?? DateTime.Today));
    }

    void OpenReminder(DateTime date)
    {
        if (exiting) return;
        vm.Selected = date;
        ShowPlanner();
    }

    void Deliver(string title, string detail, DateTime date, ReminderChannels channels,
        PopupCorner corner, bool preview = false)
    {
        if (channels == ReminderChannels.None) return;
        if (channels.HasFlag(ReminderChannels.Bell)) _ = ReminderBell.PlayAsync();
        bool sent = false;
        if (channels.HasFlag(ReminderChannels.Windows) && CanNotify())
        {
            try
            {
                var notification = new AppNotificationBuilder().AddArgument("date", date.Global("yyyy-MM-dd"))
                    .MuteAudio().AddText(title).AddText(detail).BuildNotification();
                AppNotificationManager.Default.Show(notification);
                sent = notification.Id != 0;
            }
            catch (Exception ex) { App.Log(ex); }
        }
        if (channels.HasFlag(ReminderChannels.Popup))
        {
            if (showingPreview) reminderWindow?.Close();
            pending.Enqueue((title, detail, date, corner, preview));
            NextPopup();
        }
        else if (!sent && channels.HasFlag(ReminderChannels.Windows)) Inform($"{detail}   {title}");
    }

    readonly Queue<(string Title, string Detail, DateTime Date, PopupCorner Corner, bool Preview)> pending = new();
    Window? reminderWindow;
    bool showingPreview;

    void ClosePopups()
    {
        pending.Clear();
        reminderWindow?.Close();
    }

    void NextPopup()
    {
        if (exiting || reminderWindow != null || !pending.TryDequeue(out var item)) return;
        var popup = new Window { Title = "Ruznegar reminder" };
        reminderWindow = popup;
        showingPreview = item.Preview;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(item.Preview ? 5 : 15) };
        popup.Closed += (_, _) =>
        {
            timer.Stop();
            showingPreview = false;
            reminderWindow = null;
            if (pending.Count > 0) DispatcherQueue.TryEnqueue(NextPopup);
        };
        try
        {
            popup.Content = ReminderCard(popup, item.Title, item.Detail, item.Date);
            var app = popup.AppWindow;
            app.IsShownInSwitchers = false;
            var presenter = (OverlappedPresenter)app.Presenter;
            presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsAlwaysOnTop = true;
            var area = DisplayArea.GetFromWindowId(app.Id, DisplayAreaFallback.Primary).WorkArea;
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(popup);
            ReminderBackdrop.RemoveNonClientFrame(hwnd);
            double scale = Win32.GetDpiForWindow(hwnd) / 96d;
            int width = (int)(384 * scale), height = (int)(132 * scale), gap = (int)(16 * scale);
            bool right = item.Corner is PopupCorner.TopRight or PopupCorner.BottomRight;
            bool top = item.Corner is PopupCorner.TopRight or PopupCorner.TopLeft;
            int x = area.X + (right ? area.Width - width - gap : gap);
            int y = area.Y + (top ? gap : area.Height - height - gap);
            app.MoveAndResize(new RectInt32(x, y, width, height));
            popup.SystemBackdrop = new ReminderBackdrop(hwnd);
            popup.Activated += (_, _) => ReminderBackdrop.HideFrame(hwnd);
            app.Show(false);
            ReminderBackdrop.HideFrame(hwnd);
            timer.Tick += (_, _) => popup.Close();
            timer.Start();
        }
        catch (Exception ex)
        {
            App.Log(ex);
            popup.Close();
            Inform($"{item.Detail}   {item.Title}");
        }
    }
}
