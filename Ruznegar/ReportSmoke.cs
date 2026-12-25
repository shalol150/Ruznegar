#if DESKTOP_SMOKE
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Media;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Ruznegar;

public sealed partial class MainWindow
{
    async Task TestProductivity(Action<string,bool> check)
    {
        ShowPlanner();
        await Task.Delay(500);
        foreach (var old in vm.Plans.ToArray()) vm.Delete(old);
        vm.Options.Mode = CalendarMode.Iranian;
        var day = MonthReport.FirstDay(1405, 9, true);
        vm.Selected = day;
        ContentDialog CurrentDialog() => VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot)
            .Select(p => p.Child).SelectMany(Descendants).OfType<ContentDialog>().Single();
        async Task Press(Button button)
        {
            ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
            await Task.Delay(550);
        }
        Settings(this, new RoutedEventArgs());
        await Task.Delay(550);
        var settings = CurrentDialog();
        var update = Descendants(settings).OfType<Button>().Single(b => b.Content?.ToString() == "Check for updates");
        check("update button in settings", update.IsEnabled);
        if (Environment.GetCommandLineArgs().Contains("--check-github"))
        {
            await Press(update);
            for (int i = 0; i < 100 && !update.IsEnabled; i++) await Task.Delay(250);
            check("GitHub rejects downgrade", Descendants(settings).OfType<TextBlock>().Any(t=>t.Text=="You’re up to date."));
        }
        settings.Hide();
        await Task.Delay(500);
        EditPlan(null, day.AddHours(9));
        await Task.Delay(500);
        var editor = CurrentDialog();
        IEnumerable<T> Fields<T>() => Descendants(editor).OfType<T>();
        Fields<TextBox>().First(t => t.Header?.ToString() == "Plan title").Text = "Edit";
        var daily = Fields<CheckBox>().Single(b => b.Content?.ToString() == "Repeat for consecutive days");
        daily.IsChecked = true;
        await Task.Delay(250);
        var dayCount = Fields<TextBox>().Single(t => t.Header?.ToString() == "Number of days");
        dayCount.Text = "0";
        await Task.Delay(150);
        check("empty range disabled", !editor.IsPrimaryButtonEnabled);
        dayCount.Text = "۳";
        await Task.Delay(200);
        check("inclusive daily preview", editor.PrimaryButtonText == "Add 3 plans" &&
            Fields<TextBlock>().Any(t => t.Text.Contains(day.AddDays(2).Jalali())));
        daily.IsChecked = false;
        Fields<CheckBox>().Single(b => b.Content?.ToString() == "Create a batch").IsChecked = true;
        await Task.Delay(250);
        check("batch preview", editor.IsPrimaryButtonEnabled && editor.PrimaryButtonText == "Add 6 plans" &&
            Fields<TextBlock>().Any(t => t.Text.Contains("Edit 6") && t.Text.Contains("14:00")));
        var gap = Fields<TextBox>().Single(t => t.Header?.ToString() == "Minutes apart");
        gap.Text = "240";
        await Task.Delay(200);
        check("cross-midnight blocked", !editor.IsPrimaryButtonEnabled);
        var untimed = Fields<CheckBox>().Single(b => b.Content?.ToString() == "No time");
        untimed.IsChecked = true;
        var names = Fields<CheckBox>().Single(b => b.Content?.ToString() == "Custom suffixes");
        names.IsChecked = true;
        await Task.Delay(250);
        check("suffix count enforced", !editor.IsPrimaryButtonEnabled);
        Fields<TextBox>().Single(t => t.PlaceholderText == "A, B, C").Text = "A،B,C,D,E,F";
        await Task.Delay(250);
        check("custom anytime batch", editor.IsPrimaryButtonEnabled && Fields<TextBlock>().Any(t => t.Text.Contains("EditF")));
        names.IsChecked = untimed.IsChecked = false;
        gap.Text = "45";
        await Task.Delay(150);
        Fields<ComboBox>().Single(t => t.Header?.ToString() == "Schedule").SelectedIndex = 1;
        await Task.Delay(250);
        var boxes = Fields<TextBox>().Where(t => t.PlaceholderText == "HH:mm").ToArray();
        check("five additional custom time inputs", boxes.Length == 5);
        boxes[4].Text = "09:00";
        await Task.Delay(200);
        check("duplicate blocked", !editor.IsPrimaryButtonEnabled);
        boxes[4].Text = "۱۶:۳۵";
        await Task.Delay(200);
        check("valid time enables add", editor.IsPrimaryButtonEnabled);
        await Press(Fields<Button>().Single(b => b.Name == "PrimaryButton"));
        var tasks = vm.For(day);
        check("save six independent tasks", tasks.Length == 6 && tasks[^1].Time == "16:35" && tasks[^1].Title == "Edit 6");
#if GOOGLE_EDITION
        check("distinct identities for sync", tasks.Select(t => t.CloudId).Distinct().Count() == 6);
#endif
        vm.Toggle(tasks[1], day);
        check("one independent tick", vm.For(day).Count(p => p.Done(day)) == 1);
        Dashboard(this, new RoutedEventArgs());
        await Task.Delay(450);
        var dash = CurrentDialog();
        check("dashboard report button", dash.PrimaryButtonText == "Monthly report");
        await Press(Descendants(dash).OfType<Button>().Single(b => b.Name == "PrimaryButton"));
        await Task.Delay(450);
        var report = CurrentDialog();
        bool Text(string value) => Descendants(report).OfType<TextBlock>().Any(t => t.Text == value);
        check("month summary shown", Text("آذر 1405") && Text("Edit") && Text("1 done    ·    5 open    ·    6 total"));
        var picks = Descendants(report).OfType<ComboBox>().ToList();
        picks.First(t => t.Header?.ToString() == "Month").SelectedIndex = 9;
        await Task.Delay(250);
        check("month changed and empty", Text("دی 1405") && Text("No tasks scheduled for this month."));
        picks.First(t => t.Header?.ToString() == "Calendar").SelectedIndex = 1;
        await Task.Delay(250);
        check("switched calendar", Text("January 2027"));
        picks.First(t => t.SelectedItem?.ToString() == "PDF").SelectedIndex = 1;
        await Task.Delay(250);
        check("CSV export choice", report.PrimaryButtonText == "Save CSV");
        report.Hide();
        await Task.Delay(550);
        await Press(CopyPlans);
        await Press(Descendants(CurrentDialog()).OfType<Button>().Single(b => b.Name == "PrimaryButton"));
        check("copy day button", copiedPlans.Length == 6 && PastePlans.IsEnabled);
        vm.Selected = day.AddDays(1);
        await Press(PastePlans);
        var paste = CurrentDialog();
        Descendants(paste).OfType<Microsoft.UI.Xaml.Controls.CalendarView>().First().SelectedDates.Add(day.AddDays(2));
        await Press(Descendants(paste).OfType<Button>().Single(b => b.Name == "PrimaryButton"));
        check("paste into two days", vm.For(day.AddDays(1)).Length == 6 && vm.For(day.AddDays(2)).Length == 6 &&
            vm.Plans.SelectMany(p=>p.Completed).Count()==1);
#if GOOGLE_EDITION
        check("copies keep unique cloud IDs", vm.Plans.Select(p=>p.CloudId).Distinct().Count()==18);
#endif
        await Task.Delay(450);
        var selectedDay = vm.Selected;
        var before = vm.For(selectedDay);
        await Press(Descendants(PlanList).OfType<Button>().First(b =>
            Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(b) == "Move down"));
        check("move task down", vm.For(selectedDay)[1] == before[0]);
        await Press(DeletePlans);
        var removal = CurrentDialog();
        check("delete starts unselected", !removal.IsPrimaryButtonEnabled);
        var selectAll = Descendants(removal).OfType<CheckBox>().First(b => b.Content?.ToString()=="Select all");
        ((IToggleProvider)new CheckBoxAutomationPeer(selectAll).GetPattern(PatternInterface.Toggle)).Toggle();
        await Task.Delay(300);
        check("delete all selection", removal.PrimaryButtonText=="Delete (6)");
        await Press(Descendants(removal).OfType<Button>().Single(b=>b.Name=="PrimaryButton"));
        var confirmation = CurrentDialog();
        check("delete requires confirmation", vm.For(selectedDay).Length==6 && confirmation.PrimaryButtonText=="Delete");
        await Press(Descendants(confirmation).OfType<Button>().Single(b=>b.Name=="PrimaryButton"));
        check("only selected day removed", vm.For(selectedDay).Length==0 && vm.For(day).Length==6);
        var samples = new List<Plan>();
        for (int i = 0; i < 10; i++)
        {
            var d = day.AddDays(i * 3);
            var batch = PlanBatch.Create(new Plan { Title = "Edit", Start = d, Project = "پروژهٔ نمونه" },
                PlanBatch.Interval(TimeSpan.FromHours(9), 6, 75));
            foreach (var p in batch.Take(i < 9 ? 6 : 2)) p.Completed.Add(d);
            samples.AddRange(batch);
        }
        string[] labels = ["اصلاح رنگ", "صداگذاری", "Motion design", "بازبینی نهایی"];
        for (int i = 0; i < 12; i++)
        {
            var d = day.AddDays(i * 2 + 1);
            samples.Add(new Plan { Title = labels[i % 4] + " " + (i / 4 + 1), Start = d.AddHours(18),
                Project = "Studio", Completed = i == 7 ? [] : [d] });
        }
        var result = new MonthReport(samples, day, true);
        var bytes = await ReportPdf(result.Html(true));
        string path = Path.Combine(App.Folder, "Sample.pdf");
        await File.WriteAllBytesAsync(path, bytes);
        await File.WriteAllTextAsync(Path.Combine(App.Folder, "Sample.csv"), "\uFEFF" + result.Csv(true));
        var doc = await PdfDocument.LoadFromFileAsync(await StorageFile.GetFileFromPathAsync(path));
        check($"readable PDF with {doc.PageCount} pages", doc.PageCount >= 2);
        for (uint i = 0; i < doc.PageCount; i++)
        {
            using var page = doc.GetPage(i);
            using var image = new InMemoryRandomAccessStream();
            await page.RenderToStreamAsync(image, new PdfPageRenderOptions { DestinationWidth = 740 });
            image.Seek(0);
            using var file = File.Create(Path.Combine(App.Folder, $"Page-{i}.png"));
            await image.AsStreamForRead().CopyToAsync(file);
        }
    }
}
#endif
