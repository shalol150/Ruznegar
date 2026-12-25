using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Ruznegar;

public sealed partial class MainWindow
{
    Plan[] copiedPlans = [];

    void RefreshPaste()
    {
        PastePlans.IsEnabled = copiedPlans.Length > 0;
        ToolTipService.SetToolTip(PastePlans, copiedPlans.Length == 0 ? "Copy plans first" : $"Paste {copiedPlans.Length} plans");
    }

    async void CopyDay(object sender, RoutedEventArgs args) => await SelectDayPlans(false);
    async void DeleteDay(object sender, RoutedEventArgs args) => await SelectDayPlans(true);

    async Task SelectDayPlans(bool deleting)
    {
        var day = vm.Selected;
        var plans = vm.For(day);
        string action = deleting ? "Delete" : "Copy";
        var panel = new StackPanel { Width = 378, Spacing = 6 };
        var all = new CheckBox { Content = "Select all", IsChecked = !deleting };
        panel.Children.Add(all);
        var dialog = Dialog(action + " plans", panel, action);
        if (deleting)
        {
            panel.Children.Add(Label(PersianText(day.Jalali()) + "  ·  " + day.Global("MMM d, yyyy"), 14, Accent));
            dialog.DefaultButton = ContentDialogButton.Close;
        }
        var checks = plans.Select(p => new CheckBox { Content = (p.Time + "   " + p.Title).Trim(),
            IsChecked = !deleting, MaxWidth = 374 }).ToArray();
        void Update()
        {
            int count = checks.Count(c => c.IsChecked == true);
            all.IsChecked = count == checks.Length;
            dialog.PrimaryButtonText = $"{action} ({count})";
            dialog.IsPrimaryButtonEnabled = count > 0 && (deleting || count <= PlanBatch.MaxPlans);
        }
        foreach (var check in checks)
        {
            panel.Children.Add(check);
            check.Click += (_, _) => Update();
        }
        all.Click += (_, _) =>
        {
            foreach (var check in checks) check.IsChecked = all.IsChecked;
            Update();
        };
        Update();
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        var selected = plans.Where((p,i) => checks[i].IsChecked == true).ToArray();
        if (deleting)
        {
            if (await Confirm($"Delete {selected.Length} from {day.Global("MMM d, yyyy")}?",
                PersianText(day.Jalali()) + "\nWeekly plans will be removed from this date only. This cannot be undone.", "Delete"))
                vm.DeleteDay(day, selected);
            return;
        }
        copiedPlans = selected.Select(p => p.Copy()).ToArray();
        RefreshPaste();
        Inform($"Copied {copiedPlans.Length}. Select a date and press Paste.");
    }

    async void PasteDay(object sender, RoutedEventArgs args)
    {
        var picker = new Microsoft.UI.Xaml.Controls.CalendarView {
            SelectionMode = CalendarViewSelectionMode.Multiple, MaxHeight = 365
        };
        picker.SetDisplayDate(vm.Selected);
        picker.SelectedDates.Add(vm.Selected);
        var panel = new StackPanel { Width = 370, Spacing = 8 };
        panel.Children.Add(Label("Choose dates for independent, unchecked copies.", 14, Muted));
        panel.Children.Add(picker);
        var dates = Label("", 14, Accent, true);
        dates.FontFamily = PersianFont;
        dates.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(dates);
        var dialog = Dialog("Paste plans", panel, "Paste");
        void Update()
        {
            var total = picker.SelectedDates.Count * copiedPlans.Length;
            dialog.PrimaryButtonText = $"Paste ({total})";
            dialog.IsPrimaryButtonEnabled = total is > 0 and <= PlanBatch.MaxPlans;
            dates.Text = total > PlanBatch.MaxPlans ? "Paste up to 1,000 plans at once." :
                string.Join("  ·  ", picker.SelectedDates.Order().Select(d => PersianText(d.Date.Jalali())));
        }
        picker.SelectedDatesChanged += (_, _) => Update();
        Update();
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        var days = picker.SelectedDates.Select(d => d.Date).Order().ToArray();
        vm.Paste(copiedPlans, days);
        vm.Selected = days[0];
        Inform($"Pasted {days.Length * copiedPlans.Length} plans.");
    }
}
