using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Ruznegar;

public sealed partial class MainWindow
{
    // One schedule feeds both the live preview and the final Save operation.
    Func<TimeSpan[]?> BatchOptions(StackPanel panel, TextBox title, TimePicker first, CheckBox noTime, Action<string[]?> names, Action changed)
    {
        var container = new StackPanel { Spacing = 8, Background = Tile, CornerRadius = new(15),
            Padding = new(12, 6, 12, 7) };
        var header = new Grid();
        Columns(header, -1, 0);
        var toggle = Place(header, new CheckBox { Content = "Create a batch" });
        Place(header, Label("2–99 plans", 12, Muted), 1);
        container.Children.Add(header);
        var options = new StackPanel { Spacing = 9, Visibility = Visibility.Collapsed };
        container.Children.Add(options);
        panel.Children.Add(container);
        var fields = Row(9);
        var count = new TextBox { Header = "Count", Text = "6", Width = 75, MaxLength = 2 };
        var mode = new ComboBox { Header = "Schedule", ItemsSource = new[] { "Interval", "Custom times" },
            Width = 155, SelectedIndex = 0 };
        var gap = new TextBox { Header = "Minutes apart", Text = "60", Width = 136, MaxLength = 4 };
        fields.Children.Add(count);
        fields.Children.Add(mode);
        fields.Children.Add(gap);
        options.Children.Add(fields);
        var tip = Label("Set the first time above. Enter the rest in 24-hour time.", 12, Muted);
        options.Children.Add(tip);
        var inputs = new Grid { RowSpacing = 7, ColumnSpacing = 10 };
        Columns(inputs, -1, -1, -1);
        var scroll = new ScrollViewer { Content = inputs, MaxHeight = 165, Padding = new(0, 0, 8, 0),
            HorizontalScrollMode = ScrollMode.Disabled };
        options.Children.Add(scroll);
        var customNames = new CheckBox { Content = "Custom suffixes" };
        var suffixes = new TextBox { Header = "One suffix per plan, separated by commas or new lines",
            PlaceholderText = "A, B, C", AcceptsReturn = true, MaxHeight = 110, TextWrapping = TextWrapping.Wrap };
        options.Children.Add(customNames);
        options.Children.Add(suffixes);
        var preview = Label("", 13, Accent, true);
        preview.TextWrapping = TextWrapping.Wrap;
        options.Children.Add(preview);
        var custom = new List<TextBox>();
        TimeSpan[]? schedule = null;
        static int Number(TextBox field) => int.TryParse(PlanBatch.Digits(field.Text), out int n) ? n : 0;
        bool enabled() => toggle.IsChecked == true;
        void Validate()
        {
            names(null);
            if (!enabled()) { schedule = null; changed(); return; }
            int n = Number(count);
            schedule = [];
            preview.Foreground = Gold;
            try
            {
                if (n is < 2 or > PlanBatch.Limit) throw new ArgumentException($"Choose 2 to {PlanBatch.Limit} plans.");
                var baseName = title.Text.Trim();
                if (baseName == "") baseName = "Plan";
                var labels = customNames.IsChecked == true
                    ? suffixes.Text.Replace("\r\n", "\n").Split(new[] { ',', '،', '\n', '\r' }, StringSplitOptions.TrimEntries)
                    : null;
                if (labels != null && (labels.Length != n || labels.Any(string.IsNullOrEmpty)))
                    throw new ArgumentException($"Enter exactly {n} suffixes.");
                string Name(int i) => labels == null ? $"{baseName} {i+1}" : baseName + labels[i];
                if (Enumerable.Range(0, n).Any(i => Name(i).Length > 180))
                    throw new ArgumentException("Shorten the title or suffixes.");
                names(labels);
                TimeSpan[] times;
                if (noTime.IsChecked == true) times = new TimeSpan[n];
                else if (mode.SelectedIndex == 0)
                {
                    if (Number(gap) <= 0) throw new ArgumentException("Enter a positive number of minutes.");
                    times = PlanBatch.Interval(first.Time, n, Number(gap));
                }
                else
                {
                    times = new TimeSpan[n];
                    times[0] = first.Time;
                    for (int i = 1; i < n; i++)
                        if (!PlanBatch.ReadTime(custom[i - 1].Text, out times[i]))
                            throw new ArgumentException($"Enter a time like 14:30 for plan {i + 1}.");
                    if (times.Distinct().Count() != n) throw new ArgumentException("Choose a different time for each plan.");
                }
                schedule = times;
                preview.Foreground = Accent;
                preview.Text = $"{Name(0)}  →  {Name(n-1)}" + (noTime.IsChecked == true ? "" : "\n" +
                    string.Join("   ·   ", times.Take(9).Select(t => t.ToString(@"hh\:mm"))) + (n > 9 ? $"   …   {times[^1]:hh\\:mm}" : ""));
            }
            catch (ArgumentException ex) { preview.Text = ex.Message; }
            changed();
        }
        void Layout()
        {
            bool timed = noTime.IsChecked != true;
            mode.Visibility = Show(timed);
            suffixes.Visibility = Show(customNames.IsChecked == true);
            bool manual = timed && mode.SelectedIndex == 1;
            options.Visibility = Show(enabled());
            tip.Visibility = scroll.Visibility = Show(manual);
            gap.Visibility = Show(timed && !manual);
            first.Header = enabled() ? "First time" : "Time";
            int n = Number(count);
            if (manual && n is >= 2 and <= PlanBatch.Limit)
            {
                while (custom.Count < n - 1)
                {
                    int i = custom.Count;
                    int step = Math.Clamp(Number(gap), 1, 1439);
                    var suggested = first.Time + TimeSpan.FromMinutes((i + 1) * step);
                    var box = new TextBox { Width = 76, MaxLength = 5, PlaceholderText = "HH:mm",
                        Text = suggested.TotalDays >= 1 ? "" : suggested.ToString(@"hh\:mm") };
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, $"Plan {i + 2} time");
                    box.TextChanged += (_, _) => Validate();
                    custom.Add(box);
                    if (i % 3 == 0) inputs.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var line = Row(5);
                    var number = Label($"{i + 2}", 12, Muted, true);
                    number.Width = 20;
                    line.Children.Add(number);
                    line.Children.Add(box);
                    Place(inputs, line, i % 3, i / 3);
                }
            }
            for (int i = 0; i < custom.Count; i++) inputs.Children[i].Visibility = Show(i < n - 1);
            Validate();
        }
        noTime.Checked += (_, _) => Layout();
        noTime.Unchecked += (_, _) => Layout();
        customNames.Checked += (_, _) => Layout();
        customNames.Unchecked += (_, _) => Layout();
        suffixes.TextChanged += (_, _) => Validate();
        toggle.Checked += (_, _) => Layout();
        toggle.Unchecked += (_, _) => Layout();
        mode.SelectionChanged += (_, _) => Layout();
        count.TextChanged += (_, _) => Layout();
        gap.TextChanged += (_, _) => Validate();
        first.TimeChanged += (_, _) => Validate();
        title.TextChanged += (_, _) => Validate();
        return () => schedule;
    }
}
