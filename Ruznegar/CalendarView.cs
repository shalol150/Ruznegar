using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Ruznegar;

public sealed partial class MainWindow
{
    (Plan Plan, DateTime Day)? dragging;
    static readonly Microsoft.UI.Xaml.Media.FontFamily PersianFont = new("ms-appx:///Assets/Vazirmatn-Bold.ttf#Vazirmatn");
    static readonly Microsoft.UI.Xaml.Media.FontFamily DefaultFont = new("Segoe UI Variable");
    Microsoft.UI.Xaml.Media.SolidColorBrush HolidayInk => vm.Options.HolidayColor switch
    {
        1 => Tone(0xFFCB70, 0x985000),
        2 => Tone(0x58DCCD, 0x006A60),
        3 => Tone(0xBFA7FF, 0x6741AB),
        4 => Tone(0x86C5FF, 0x165BA6),
        _ => Tone(0xFF939D, 0xAD2943)
    };
    static string PersianText(string value) => "\u2067" + value + "\u2069";
    Period lastView;
    int rows;
    void DrawCalendar()
    {
        var first = vm.First;
        var last = vm.End.AddDays(-1);
        var days = vm.Days;
        bool month = vm.View == Period.Month;
        bool daily = vm.View == Period.Day;
        var startMonth = first.Global("MMM");
        var endMonth = last.Global("MMM");
        var gregorian = startMonth == endMonth ? last.Global("MMMM yyyy") :
            first.Global(first.Year != last.Year ? "MMM yyyy" : "MMMM") + " – " + last.Global("MMMM yyyy");
        var jalali = first.JMonth() == last.JMonth() ? first.Jalali().Split(' ', 2)[1] :
            first.JMonth() + " – " + last.Jalali().Split(' ', 2)[1];
        if (daily)
        {
            gregorian = first.Global("ddd, d MMM yyyy");
            jalali = first.Jalali();
        }
        if (vm.View == Period.Week)
        {
            gregorian = first.Global("d MMM") + " – " + last.Global("d MMM yyyy");
            var start = first.JMonth() == last.JMonth() ? $"{first.JDay()}" : $"{first.JDay()} {first.JMonth()}";
            jalali = $"{start} – {last.Jalali()}";
        }
        jalali = PersianText(jalali);
        Heading.FontFamily = vm.Global ? DefaultFont : PersianFont;
        Subheading.FontFamily = vm.Global ? PersianFont : DefaultFont;
        Heading.Text = vm.Global ? gregorian : jalali;
        Subheading.Text = vm.Global ? jalali : gregorian;
        ToolTipService.SetToolTip(Heading, Heading.Text);
        MonthGrid.Visibility = Show(month);
        Timeline.Visibility = Show(!month);
        foreach (var grid in new[] { DaysHeader, MonthGrid, HoursGrid })
        {
            grid.Children.Clear();
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
        }
        DaysHeader.ColumnSpacing = month ? 7 : 4;
        var body = month ? MonthGrid : HoursGrid;
        var widths = Enumerable.Repeat(-1d, daily ? 1 : 7).ToList();
        if (!month) widths.Insert(0, 51);
        Columns(DaysHeader, widths.ToArray());
        Columns(body, widths.ToArray());
        for (int i = 0; i < (daily ? 1 : 7); i++)
        {
            var d = days[i];
            var color = d.DayOfWeek == DayOfWeek.Friday ? HolidayInk : Muted;
            var head = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Spacing = 1 };
            string name = d.Global("ddd");
            string secondary = Dates.Weekdays[((int)d.DayOfWeek + 1) % 7];
            if (!month)
            {
                name += "  " + (vm.Global ? d.Day : d.JDay());
                secondary = vm.Global ? PersianText($"{d.JDay()} {d.JMonth()}") : d.Global("MMM d");
                if (d.Holiday(vm.Options).Length > 0) color = HolidayInk;
                else if (d == vm.Selected) color = Accent;
            }
            var dayName = Label(name, 14, color, true);
            dayName.HorizontalAlignment = HorizontalAlignment.Center;
            head.Children.Add(dayName);
            if (!month || !shortWindow && vm.Options.Mode == CalendarMode.Dual)
            {
                var translation = Label(secondary, 12, color);
                if (month || vm.Global) translation.FontFamily = PersianFont;
                translation.Opacity = .82;
                translation.HorizontalAlignment = HorizontalAlignment.Center;
                head.Children.Add(translation);
            }
            if (month) Place(DaysHeader, head, i);
            else
            {
                var select = ActionButton(head, (d.Global() + "\n" + d.Holiday(vm.Options)).TrimEnd(), () => vm.Selected = d);
                select.HorizontalAlignment = HorizontalAlignment.Stretch;
                select.Padding = new(2);
                if (d == vm.Selected) select.Background = Tint(Accent);
                Place(DaysHeader, select, i + 1);
            }
        }
        if (month)
        {
            rows = days.Length / 7;
            for (int i = 0; i < rows; i++) MonthGrid.RowDefinitions.Add(new RowDefinition());
            for (int i = 0; i < days.Length; i++)
                Place(MonthGrid, Cell(days[i]), i % 7, i / 7);
        }
        else
        {
            DrawTimeline(days);
            if (lastView != vm.View)
            {
                int firstHour = days.SelectMany(vm.For).Select(p => p.Start.Hour).DefaultIfEmpty(9).Min();
                DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
                {
                    if (vm.View == Period.Month) return;
                    Timeline.UpdateLayout();
                    Timeline.ChangeView(null, Math.Max(0, (firstHour - 1) * 66), null, true);
                });
            }
        }
        lastView = vm.View;
    }

    Button Cell(DateTime d)
    {
        var active = vm.Selected == d;
        var current = d == today;
        var holiday = d.Holiday(vm.Options);
        var isHoliday = holiday.Length > 0;
        var image = vm.Photo(d);
        var plans = vm.For(d);
        bool outside = d < vm.First || d >= vm.End;
        bool small = shortWindow || rows == 6 && Root.ActualHeight < 850;
        var grid = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto },
            new RowDefinition(), new RowDefinition { Height = GridLength.Auto } } };
        var top = new Grid();
        Columns(top, 0, -1, 0);
        var number = Label((vm.Global ? d.Day : d.JDay()).ToString(), compact ? 15 : 17,
            isHoliday ? HolidayInk : current ? Contrast : active ? Accent : TextColor, true);
        number.HorizontalAlignment = HorizontalAlignment.Center;
        int size = small ? 24 : 28;
        Place(top, new Border { Child = number, CornerRadius = new(16), MinWidth = size, Height = size,
            Background = isHoliday ? Tint(HolidayInk, 42) : current ? Accent : null,
            BorderBrush = current && isHoliday ? Accent : null, BorderThickness = new(current && isHoliday ? 1 : 0) });
        if (image != null && image.Image.Length + image.Icon.Length + image.Caption.Length > 0)
        {
            var marker = image.Icon.Length > 0 ? (FrameworkElement)Label(image.Icon, 13) : Symbol("\uEB9F", 13, Accent);
            marker.HorizontalAlignment = HorizontalAlignment.Left;
            marker.Margin = new(3,0,0,0);
            Place(top, marker, 1);
        }
        if (vm.Options.Mode == CalendarMode.Dual)
            Place(top, Label(d.Global(compact ? "%d" : "MMM d"), 12, Muted), 2);
        Place(grid, top);
        int max = small || rows == 6 || Root.ActualHeight < 824 ? 1 : 2;
        var events = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Bottom };
        for (int n = 0; n < Math.Min(plans.Length, max); n++)
        {
            var plan = plans[n];
            var color = TagColor(plan.Tag);
            var title = Label((plan.Done(d) ? "✓ " : plan.Deadline ? "⚑ " : "") + plan.Title, 12, color, true);
            var strip = new Grid();
            Columns(strip, -1, 0);
            Place(strip, title);
            if (n == max - 1 && plans.Length > max) Place(strip, Label($" +{plans.Length-max}", 11, color, true), 1);
            events.Children.Add(new Border { Background = Tint(color, 32), CornerRadius = new(5),
                Padding = new(5, small ? 1 : 2, 5, small ? 1 : 2), Child = strip });
        }
        Place(grid, events, 0, 2);
        var hint = PersianText(d.Jalali()) + "  ·  " + d.Global("ddd, MMM d") +
            (isHoliday ? "\n" + holiday : "") +
            string.Concat(plans.Select(p => $"\n{p.Time}   {p.Title}"));
        var button = ActionButton(grid, hint, () => vm.Selected = d);
        button.HorizontalAlignment = button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.VerticalAlignment = button.VerticalContentAlignment = VerticalAlignment.Stretch;
        button.MinHeight = 0;
        button.Background = active ? SelectedFill : isHoliday ? HolidayFill : CellFill;
        button.CornerRadius = new(compact ? 12 : 17);
        button.BorderBrush = active ? Accent : CellRim;
        button.BorderThickness = new(active ? 2 : 1);
        button.Padding = new(compact ? 5 : 8, small ? 4 : 8, compact ? 5 : 8, small ? 4 : 8);
        if (outside) button.Opacity = .52;
        button.DoubleTapped += (_, _) => { vm.Selected = d; vm.View = Period.Day; };
        DropTarget(button, d, null);
        return button;
    }

    void DrawTimeline(DateTime[] days)
    {
        for (int hour = -1; hour < 24; hour++)
        {
            HoursGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 62 });
            var time = Label(hour < 0 ? "Anytime" : $"{hour:00}:00", 12, Muted);
            time.VerticalAlignment = VerticalAlignment.Top;
            Place(HoursGrid, time, 0, hour + 1);
            for (int i = 0; i < days.Length; i++)
            {
                var d = days[i];
                int slot = hour;
                var stack = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
                var plus = Symbol("\uE710", 14, Accent);
                var add = ActionButton(plus, slot < 0 ? "Add without a time" : $"Add at {slot:00}:00", () =>
                {
                    vm.Selected = d;
                    EditPlan(null, d.AddHours(Math.Max(slot, 0)), slot < 0);
                });
                add.HorizontalAlignment = HorizontalAlignment.Stretch;
                add.Padding = new(0);
                add.MinHeight = 22;
                var box = new Grid { Background = d == vm.Selected ? SelectedFill : CellFill,
                    CornerRadius = new(12), Padding = new(2) };
                foreach (var plan in vm.For(d).Where(p => (p.Untimed ? -1 : p.Start.Hour) == slot))
                {
                    var color = TagColor(plan.Tag);
                    var label = Label(plan.Time + (plan.Done(d) ? "  ✓" : "") + "  " + plan.Title, 12, color, true);
                    label.TextWrapping = TextWrapping.Wrap;
                    label.MaxLines = 3;
                    var chip = ActionButton(label, plan.Title, () => { vm.Selected = d; EditPlan(plan, d); });
                    chip.Background = Tint(color);
                    chip.HorizontalAlignment = HorizontalAlignment.Stretch;
                    chip.HorizontalContentAlignment = HorizontalAlignment.Left;
                    chip.Padding = new(5);
                    Draggable(chip, plan, d);
                    stack.Children.Add(chip);
                }
                if (stack.Children.Count == 0)
                {
                    add.VerticalAlignment = VerticalAlignment.Stretch;
                    add.CornerRadius = new(10);
                    plus.Opacity = 0;
                    add.PointerEntered += (_, _) => plus.Opacity = 1;
                    add.PointerExited += (_, _) => plus.Opacity = add.FocusState == FocusState.Keyboard ? 1 : 0;
                    add.GotFocus += (_, _) => plus.Opacity = 1;
                    add.LostFocus += (_, _) => plus.Opacity = 0;
                    Place(box, add);
                }
                else
                {
                    stack.Children.Add(add);
                    Place(box, stack);
                }
                Place(HoursGrid, box, i + 1, hour + 1);
                DropTarget(box, d, slot);
            }
        }
    }

    void Draggable(Button button, Plan plan, DateTime day)
    {
        button.CanDrag = true;
        button.DragStarting += (_, e) =>
        {
            dragging = (plan, day);
            e.Data.RequestedOperation = DataPackageOperation.Move;
            e.Data.Properties.Title = plan.Weekly ? "Move weekly series" : "Move plan";
            e.Data.SetText(plan.Title);
        };
        button.DropCompleted += (_, _) => dragging = null;
    }

    void OrderTarget(Grid card, Plan target, DateTime day)
    {
        card.AllowDrop = true;
        var rim = card.BorderBrush;
        card.DragOver += (_, e) =>
        {
            if (dragging is not { } source || source.Day != day || source.Plan == target) return;
            e.AcceptedOperation = DataPackageOperation.Move;
            e.DragUIOverride.Caption = "Reorder on this day";
            card.BorderBrush = Accent;
            e.Handled = true;
        };
        card.DragLeave += (_, _) => card.BorderBrush = rim;
        card.Drop += (_, e) =>
        {
            card.BorderBrush = rim;
            if (dragging is not { } source || source.Day != day) return;
            e.Handled = true;
            dragging = null;
            vm.Reorder(day, source.Plan, target);
        };
    }

    void DropTarget(FrameworkElement surface, DateTime day, int? hour)
    {
        surface.AllowDrop = true;
        surface.DragOver += (_, e) =>
        {
            if (dragging == null) return;
            e.AcceptedOperation = DataPackageOperation.Move;
            e.DragUIOverride.Caption = dragging.Value.Plan.Weekly ? "Move weekly series" : "Move plan";
            e.Handled = true;
        };
        surface.Drop += async (_, e) =>
        {
            if (dragging is not { } source) return;
            e.Handled = true;
            dragging = null;
            var target = hour == -1 ? day : day.AddHours(hour ?? source.Plan.Start.Hour).AddMinutes(source.Plan.Start.Minute);
            if (source.Plan.Weekly && !await Confirm("Move weekly routine?",
                "This changes every occurrence, including past dates.", "Move series")) return;
            vm.Move(source.Plan, source.Day, target, hour == null ? null : hour == -1);
        };
    }
}
