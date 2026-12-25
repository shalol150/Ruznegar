using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;

namespace Ruznegar;

public sealed partial class MainWindow
{
    ContentDialog Dialog(string title, FrameworkElement body, string primary = "Save") => new()
    {
        Title = title, CornerRadius = new(24), Background = Frost(), XamlRoot = Root.XamlRoot, RequestedTheme = Root.RequestedTheme,
        PrimaryButtonText = primary, CloseButtonText = primary == "" ? "Close" : "Cancel",
        DefaultButton = primary == "" ? ContentDialogButton.Close : ContentDialogButton.Primary,
        Content = new ScrollViewer { Content = body, MaxHeight = Math.Max(250, Root.ActualHeight - 240),
            Padding = new(0, 0, 12, 4), HorizontalScrollMode = ScrollMode.Disabled }
    };

    async Task<bool> Confirm(string title, string message, string action)
    {
        var dialog = Dialog(title, new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }, action);
        dialog.DefaultButton = ContentDialogButton.Close;
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    async Task<string?> Pick(bool app = false)
    {
        try
        {
            var picker = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            foreach (var extension in app ? new[] { ".exe" } : [".jpg", ".jpeg", ".png", ".webp", ".bmp"])
                picker.FileTypeFilter.Add(extension);
            var file = await picker.PickSingleFileAsync();
            if (file == null) return null;
            if (!app)
            {
                using var stream = await file.OpenReadAsync();
                await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
            }
            return file.Path;
        }
        catch (Exception ex) { Inform("Could not open this file. " + ex.Message); return null; }
    }

    static string StorePhoto(string path)
    {
        if (!Path.IsPathRooted(path) || Path.GetDirectoryName(path) == App.ProfileFolder) return path;
        string copy = Path.Combine(App.ProfileFolder, Guid.NewGuid().ToString("N") + Path.GetExtension(path));
        File.Copy(path, copy);
        return copy;
    }

    void NewPlan(object sender, RoutedEventArgs args) => EditPlan(null,
        vm.Selected.AddHours(vm.Selected == today ? Math.Min(23, DateTime.Now.Hour + 1) : 9));

    async void EditPlan(Plan? current, DateTime when, bool untimed = false)
    {
        var draft = current?.Copy() ?? new Plan { Start = when, Untimed = untimed };
        var panel = new StackPanel { Spacing = 12, Width = 416 };
        if (current?.Weekly == true) panel.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap,
            Text = "Changes apply to the whole routine. The date below is its first occurrence.", Foreground = Gold });
        var title = new TextBox { Header = "Plan title", Text = draft.Title, MaxLength = 180,
            PlaceholderText = "What are you planning?" };
        panel.Children.Add(title);
        var date = new CalendarDatePicker { Header = "Date", Date = draft.Start, MinWidth = 0, Width = 157 };
        var time = new TimePicker { Header = "Time", ClockIdentifier = "24HourClock", Time = draft.Start.TimeOfDay,
            MinWidth = 0, Width = 245 };
        var schedule = Row(12);
        schedule.Children.Add(date);
        schedule.Children.Add(time);
        panel.Children.Add(schedule);
        var jalali = Label(PersianText(draft.Start.Jalali()), 13, Accent, true);
        date.DateChanged += (_, _) => jalali.Text = date.Date is { } selected ? PersianText(selected.Date.Jalali()) : "Choose a date";
        jalali.FontFamily = PersianFont;
        panel.Children.Add(jalali);
        var noTime = new CheckBox { Content = "No time", IsChecked = draft.Untimed };
        panel.Children.Add(noTime);
        string[]? suffixes = null;
        var weekly = new CheckBox { Content = "Repeat weekly", IsChecked = draft.Weekly };
        var daily = new CheckBox { Content = "Repeat for consecutive days" };
        var dayCount = new TextBox { Header = "Number of days", Text = "7", MaxLength = 3, Width = 128 };
        var range = Label("", 13, Accent, true);
        range.Width = 245;
        range.TextWrapping = TextWrapping.Wrap;
        var dayFields = Row(12);
        dayFields.Children.Add(dayCount);
        dayFields.Children.Add(range);
        int Days() => daily.IsChecked != true ? 1 :
            int.TryParse(PlanBatch.Digits(dayCount.Text), out int value) ? value : 0;
        Func<TimeSpan[]?> batch = () => null;
        var dialog = Dialog(current == null ? "Add plan" : "Edit plan", panel, current == null ? "Add plan" : "Save changes");
        void Validate()
        {
            var times = batch();
            int days = Days();
            int total = days * (times?.Length ?? 1);
            bool validRange = days is >= 1 and <= PlanBatch.MaxDays && total <= PlanBatch.MaxPlans;
            if (daily.IsChecked == true)
            {
                range.Foreground = validRange ? Accent : Gold;
                if (!validRange) range.Text = days is < 1 or > PlanBatch.MaxDays
                    ? $"Enter 1 to {PlanBatch.MaxDays} days." : $"Add up to {PlanBatch.MaxPlans} plans at once.";
                else if (date.Date is { } start)
                {
                    var last = start.Date.AddDays(days - 1);
                    range.Text = $"Last day: {last:MMM d, yyyy}\n{PersianText(last.Jalali())}";
                }
                else range.Text = "Choose a start date.";
            }
            dialog.IsPrimaryButtonEnabled = date.Date.HasValue && !string.IsNullOrWhiteSpace(title.Text) &&
                times is not { Length: 0 } && validRange;
            if (current == null) dialog.PrimaryButtonText = !validRange || total == 0 ? "Add plans" :
                total == 1 ? "Add plan" : $"Add {total} plans";
        }
        if (current == null)
        {
            var dailyPanel = new StackPanel { Spacing = 6, Background = Tile, CornerRadius = new(15),
                Padding = new(12, 6, 12, 7) };
            var help = Label("Includes the start date. Each plan has its own checkmark.", 12, Muted);
            help.TextWrapping = TextWrapping.Wrap;
            dailyPanel.Children.Add(daily);
            dailyPanel.Children.Add(dayFields);
            dailyPanel.Children.Add(help);
            panel.Children.Add(dailyPanel);
            void RefreshDays()
            {
                bool on = daily.IsChecked == true;
                date.Header = on ? "Start date" : "Date";
                dayFields.Visibility = help.Visibility = Show(on);
                if (on) weekly.IsChecked = false;
                weekly.IsEnabled = !on;
                Validate();
            }
            daily.Checked += (_, _) => RefreshDays();
            daily.Unchecked += (_, _) => RefreshDays();
            dayCount.TextChanged += (_, _) => Validate();
            RefreshDays();
            batch = BatchOptions(panel, title, time, noTime, names => suffixes = names, Validate);
        }
        var fields = Row(12);
        var tag = new ComboBox { Header = "Category", ItemsSource = new[] { "Work", "Creative", "Personal",
            "Wellness", "Family", "Cultural" }, SelectedItem = draft.Tag, Width = 135 };
        var project = new AutoSuggestBox { Header = "Project", PlaceholderText = "Optional", Text = draft.Project, Width = 268 };
        project.TextChanged += (_, e) =>
        {
            if (e.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
                project.ItemsSource = vm.Plans.Select(p => p.Project).Where(p => p.Length > 0 &&
                    p.Contains(project.Text, StringComparison.OrdinalIgnoreCase)).Distinct().Take(6).ToArray();
        };
        fields.Children.Add(tag);
        fields.Children.Add(project);
        panel.Children.Add(fields);
        var deadline = new CheckBox { Content = "Deadline", IsChecked = draft.Deadline };
        var toggles = Row(24);
        toggles.Children.Add(weekly);
        toggles.Children.Add(deadline);
        panel.Children.Add(toggles);
        var alerts = new StackPanel { Spacing = 5, Padding = new(12, 8, 12, 10),
            CornerRadius = new(15), Background = Tile, BorderBrush = Line, BorderThickness = new(1) };
        var alertHeading = new Grid();
        Columns(alertHeading, -1, 0);
        Place(alertHeading, Label("Remind me at start", 14, TextColor, true));
        alerts.Children.Add(alertHeading);
        var choices = Row(14);
        CheckBox Choice(string name, ReminderChannels channel)
        {
            var box = new CheckBox { Content = name, MinWidth = 0, FontSize = 13,
                IsChecked = draft.SelectedAlerts.HasFlag(channel) };
            choices.Children.Add(box);
            return box;
        }
        var notification = Choice("Notification", ReminderChannels.Windows);
        var popup = Choice("Pop-up", ReminderChannels.Popup);
        var sound = Choice("Bell sound", ReminderChannels.Bell);
        ReminderChannels Selection() => ChannelsFor(notification.IsChecked == true,
            popup.IsChecked == true, sound.IsChecked == true);
        var preview = ActionButton("Test", "Test selected alerts", () =>
            TestReminder(Selection() & vm.Options.Alerts, vm.Options.PopupCorner));
        preview.Foreground = Accent;
        Place(alertHeading, preview, 1);
        alerts.Children.Add(choices);
        var status = Label("", 12, Muted);
        status.TextWrapping = TextWrapping.Wrap;
        alerts.Children.Add(status);
        void RefreshAlerts()
        {
            var selected = Selection();
            var muted = selected & ~vm.Options.Alerts;
            preview.IsEnabled = (selected & vm.Options.Alerts) != ReminderChannels.None;
            status.Text = muted != ReminderChannels.None ? $"Off in bell settings: {AlertNames(muted)}"
                : selected == ReminderChannels.None ? "No reminder for this plan."
                : "At the scheduled time, while Ruznegar is running.";
            status.Foreground = muted != ReminderChannels.None ? Gold : Muted;
        }
        foreach (var choice in new[] { notification, popup, sound })
            choice.Click += (_, _) => RefreshAlerts();
        RefreshAlerts();
        panel.Children.Add(alerts);
        void UpdateTime() => time.Visibility = alerts.Visibility = Show(noTime.IsChecked != true);
        noTime.Checked += (_, _) => UpdateTime();
        noTime.Unchecked += (_, _) => UpdateTime();
        UpdateTime();
        var appLine = Row(6);
        var file = Label(draft.Application == "" ? "No app selected" : Path.GetFileName(draft.Application), 13, Muted);
        file.Width = 170;
        appLine.Children.Add(ActionButton("Choose application", "Select a Windows executable", async () =>
        {
            if (await Pick(true) is string path) { draft.Application = path; file.Text = Path.GetFileName(path); }
        }));
        appLine.Children.Add(file);
        appLine.Children.Add(ActionButton(Symbol("\uE711"), "Remove application", () =>
        {
            draft.Application = ""; file.Text = "No app selected";
        }));
        panel.Children.Add(appLine);
        title.TextChanged += (_, _) => Validate();
        date.DateChanged += (_, _) => Validate();
        Validate();
        if (current != null) dialog.SecondaryButtonText = "Delete";
        dialog.Opened += (_, _) => title.Focus(FocusState.Programmatic);
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Secondary && current != null)
        {
            if (await Confirm(current.Weekly ? "Delete weekly series?" : "Delete plan?", current.Title, "Delete"))
                vm.Delete(current);
        }
        if (result != ContentDialogResult.Primary) return;
        draft.Title = title.Text;
        draft.Untimed = noTime.IsChecked == true;
        draft.Start = date.Date!.Value.Date + (draft.Untimed ? TimeSpan.Zero : time.Time);
        draft.Tag = tag.SelectedItem?.ToString() ?? draft.Tag;
        draft.Weekly = weekly.IsChecked == true;
        draft.Deadline = deadline.IsChecked == true;
        draft.Project = project.Text.Trim();
        draft.Channels = draft.Untimed ? ReminderChannels.None : Selection();
        draft.Remind = draft.Channels != ReminderChannels.None;
        var target = draft.Weekly && current != null ? when.Date + (draft.Start.Date - current.Start.Date) : draft.Start.Date;
        var times = batch();
        if (times != null || daily.IsChecked == true) vm.AddBatch(draft, times, Days(), suffixes);
        else vm.Put(draft);
        vm.Selected = target;
    }

    StackPanel PhotoPanel(string original, Action<string> update)
    {
        var stack = new StackPanel { Spacing = 10, Width = 408 };
        var preview = new Image { Stretch = Stretch.UniformToFill, Source = Picture(original) };
        var frame = new Border { Height = 166, CornerRadius = new(18), Background = Tile, Child = preview };
        stack.Children.Add(frame);
        var actions = Row();
        var remove = new Button { Content = "Remove image", Style = (Style)Application.Current.Resources["Tool"],
            Visibility = Show(original.Length != 0) };
        remove.Click += (_, _) => Choose("");
        frame.Visibility = Show(preview.Source != null);
        var choose = ActionButton("Choose from computer", "Choose an image", async () =>
        {
            if (await Pick() is string path) Choose(path);
        });
        choose.Background = Tile;
        void Choose(string path)
        {
            preview.Source = Picture(path);
            frame.Visibility = Show(preview.Source != null);
            remove.Visibility = Show(path.Length != 0);
            update(path);
        }
        actions.Children.Add(choose);
        actions.Children.Add(remove);
        stack.Children.Add(actions);
        return stack;
    }

    async void EditCover(object sender, RoutedEventArgs args)
    {
        var day = vm.Selected;
        var old = vm.Photo(day);
        string image = old?.Image ?? "";
        var panel = PhotoPanel(image, p => image = p);
        var caption = new TextBox { Header = "Caption", Text = old?.Caption ?? "", MaxLength = 90, Width = 300 };
        var icon = new TextBox { Header = "Icon", Text = old?.Icon ?? "", PlaceholderText = "★", MaxLength = 6, Width = 94 };
        var row = Row(12);
        row.Children.Add(caption);
        row.Children.Add(icon);
        panel.Children.Add(row);
        panel.Children.Add(Label(PersianText(day.Jalali()) + "   ·   " + day.Global(), 13, Muted));
        var dialog = Dialog("Customize date", panel);
        if (old != null) dialog.SecondaryButtonText = "Reset date";
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Secondary) vm.SetCover(new() { Date = day });
        if (result != ContentDialogResult.Primary) return;
        try
        {
            vm.SetCover(new Cover { Date = day, Image = StorePhoto(image), Icon = icon.Text.Trim(), Caption = caption.Text.Trim() });
        }
        catch (Exception ex) { Inform("Could not save the cover. " + ex.Message); }
    }
}
