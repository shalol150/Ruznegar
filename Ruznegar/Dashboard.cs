using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Ruznegar;

public sealed partial class MainWindow
{
    sealed record Result(DateTime Date, string Name)
    {
        public override string ToString() => Name;
    }

    IEnumerable<Result> Results(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) yield break;
        if (Dates.Parse(text) is DateTime day) yield return new(day, $"{PersianText(day.Jalali())} · {day.Global()}");
        bool Matches(string value) => value.Contains(text.Trim(), StringComparison.OrdinalIgnoreCase);
        foreach (var p in vm.Plans.Where(p => Matches(p.Title) || Matches(p.Tag) || Matches(p.Project))
            .OrderBy(p => Math.Abs((p.Next(today) - today).Days)))
        {
            var date = p.Next(today);
            yield return new(date, date.Global("d MMM yy") + "   " + p.Title);
        }
        foreach (var c in vm.Covers.Where(c => Matches(c.Caption)))
            yield return new(c.Date, c.Date.Global("d MMM yy") + "   " + c.Caption);
    }

    void SearchChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
            sender.ItemsSource = Results(sender.Text).Take(12).ToArray();
    }

    void SearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var result = args.ChosenSuggestion as Result ?? Results(args.QueryText).FirstOrDefault();
        if (result == null) { Inform("No matching plans. Try a date like 1405-09-27 or 2026-12-18."); return; }
        vm.Selected = result.Date;
        sender.Text = "";
        Notice.IsOpen = false;
    }

    async void Dashboard(object sender, RoutedEventArgs args)
    {
        var panel = new StackPanel { Width = 420, Spacing = 10 };
        var dialog = Dialog("Dashboard", panel, "");
        dialog.PrimaryButtonText = "Monthly report";
        void Group(string name)
        {
            var heading = Label(name, 16, TextColor, true);
            heading.Margin = new(0, 8, 0, 0);
            panel.Children.Add(heading);
        }
        void Summary(string name, int done, int total)
        {
            var line = new Grid();
            Columns(line, -1, 0);
            Place(line, Label(name, 14, TextColor, true));
            Place(line, Label($"{done} / {total}", 13, Accent, true), 1);
            panel.Children.Add(line);
            panel.Children.Add(new ProgressBar { Height = 5, Value = total == 0 ? 0 : 100d * done / total, Foreground = Accent });
        }
        void Link(Plan p, DateTime d)
        {
            var entry = new Grid { ColumnSpacing = 12 };
            Columns(entry, 0, -1);
            Place(entry, Label(d.Global("MMM d") + "   " + p.Time, 13, p.Done(d) ? Muted : TagColor(p.Tag), true));
            Place(entry, Label((p.Done(d) ? "✓  " : "") + p.Title), 1);
            var button = ActionButton(entry, p.Title, () => { dialog.Hide(); vm.Selected = d; });
            button.Background = Tile;
            button.HorizontalAlignment = button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            panel.Children.Add(button);
        }
        var saturday = today.Saturday();
        var week = saturday.Range(7).SelectMany(d => vm.For(d).Select(p => p.Done(d))).ToList();
        Summary($"This week   ·   {saturday.Global("MMM d")} – {saturday.AddDays(6).Global("MMM d")}",
            week.Count(x => x), week.Count);
        Group("Today");
        var daily = vm.For(today);
        foreach (var p in daily) Link(p, today);
        if (daily.Length == 0) panel.Children.Add(Label("No plans today", 13, Muted));
        Group("Open deadlines");
        var deadlines = vm.Plans.Where(p => p.Deadline).Select(p =>
        {
            var next = p.Next(today);
            if (p.Weekly && p.Done(next)) next = next.AddDays(7);
            return (Plan: p, Date: next);
        }).Where(pair => !pair.Plan.Done(pair.Date)).OrderBy(pair => pair.Date + pair.Plan.Start.TimeOfDay).ToArray();
        foreach (var pair in deadlines) Link(pair.Plan, pair.Date);
        if (deadlines.Length == 0) panel.Children.Add(Label("No outstanding deadlines", 13, Muted));
        Group("Projects");
        var groups = vm.Plans.Where(p => p.Project.Length > 0).GroupBy(p => p.Project, StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var group in groups)
            Summary(group.Key, group.Count(p => p.Done(p.Next(today))), group.Count());
        if (groups.Length == 0) panel.Children.Add(Label("Assign a project when adding a plan.", 13, Muted));
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) await MonthlyReport();
    }
}
