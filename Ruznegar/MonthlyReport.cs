using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using System.Globalization;
using System.Text;
using Windows.Storage.Pickers;

namespace Ruznegar;

public sealed partial class MainWindow
{
    async Task MonthlyReport()
    {
        var panel = new StackPanel { Width = 424, Spacing = 12 };
        var dialog = Dialog("Monthly report", panel, "Save PDF");
        var calendar = new ComboBox { Header = "Calendar", ItemsSource = new[] { "Iranian", "Gregorian" },
            SelectedIndex = vm.Global ? 1 : 0, Width = 128 };
        var month = new ComboBox { Header = "Month", Width = 162 };
        var year = new ComboBox { Header = "Year", Width = 112 };
        var controls = Row(10);
        controls.Children.Add(calendar);
        controls.Children.Add(month);
        controls.Children.Add(year);
        panel.Children.Add(controls);
        var summary = new StackPanel { Background = SelectedFill, Padding = new(15, 11, 15, 13),
            CornerRadius = new(17), Spacing = 7 };
        var summaryTop = new Grid();
        Columns(summaryTop, -1, 0);
        var period = Place(summaryTop, Label("", 18, TextColor, true));
        var percent = Place(summaryTop, Label("", 18, Accent, true), 1);
        summary.Children.Add(summaryTop);
        var progress = new ProgressBar { Height = 5, Foreground = Accent, Background = Line };
        summary.Children.Add(progress);
        var totals = Label("", 13, TextColor);
        summary.Children.Add(totals);
        panel.Children.Add(summary);
        var groups = new StackPanel { Spacing = 5 };
        var hint = Label("Numbered titles like Edit 1 and Edit 2 count as one group.", 13, Muted);
        hint.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(hint);
        Grid LineItem(string name, string done, string open, string total, bool heading)
        {
            var line = new Grid { Padding = new(11, 7, 11, 7), CornerRadius = new(11), Background = heading ? null : Tile };
            Columns(line, -1, 65, 65, 52);
            var text = Label(name, 13, heading ? Muted : TextColor, true);
            ToolTipService.SetToolTip(text, name);
            Place(line, text);
            int i = 0;
            foreach (var value in new[] { done, open, total })
            {
                var cell = Label(value, 13, heading ? Muted : i == 0 ? Accent : TextColor, !heading);
                cell.HorizontalAlignment = HorizontalAlignment.Center;
                Place(line, cell, ++i);
            }
            return line;
        }
        panel.Children.Add(LineItem("Task group", "Done", "Open", "Total", true));
        panel.Children.Add(new ScrollViewer { Content = groups, MaxHeight = 178, HorizontalScrollMode = ScrollMode.Disabled });
        var output = Row(11);
        var format = new ComboBox { ItemsSource = new[] { "PDF", "CSV", "HTML" }, SelectedIndex = 0, Width = 109 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(format, "Report format");
        var details = new CheckBox { Content = "Include individual tasks", IsChecked = true };
        output.Children.Add(format);
        output.Children.Add(details);
        panel.Children.Add(output);
        format.SelectionChanged += (_, _) => dialog.PrimaryButtonText = $"Save {format.SelectedItem}";
        MonthReport? report = null;
        bool loading = false;
        void Calculate()
        {
            if (loading || year.SelectedItem is not int y || month.SelectedIndex < 0) return;
            bool ir = calendar.SelectedIndex == 0;
            var first = MonthReport.FirstDay(y, month.SelectedIndex + 1, ir);
            report = new MonthReport(vm.Plans, first, ir);
            period.FontFamily = month.FontFamily = ir ? PersianFont : DefaultFont;
            period.Text = report.Name;
            progress.Value = report.Percent;
            percent.Text = report.Percent + "%";
            totals.Text = $"{report.Done} done    ·    {report.Total - report.Done} open    ·    {report.Total} total";
            groups.Children.Clear();
            if (report.Total == 0) groups.Children.Add(Label("No tasks scheduled for this month.", 14, Muted));
            foreach (var g in report.Groups) groups.Children.Add(LineItem(g.Title,
                g.Done.ToString(), (g.Total - g.Done).ToString(), g.Total.ToString(), false));
        }
        void Populate()
        {
            loading = true;
            bool ir = calendar.SelectedIndex == 0;
            var anchor = report == null ? vm.Selected : report.First.AddDays(14);
            var y = MonthReport.YearOf(anchor, ir);
            var years = vm.Plans.Select(p => MonthReport.YearOf(p.Start, ir)).Append(y).Append(MonthReport.YearOf(today, ir)).ToList();
            int low = Math.Max(1, years.Min() - 10), high = Math.Min(ir ? 9376 : 9998, years.Max() + 10);
            year.ItemsSource = Enumerable.Range(low, high - low + 1).Reverse().ToArray();
            year.SelectedIndex = high - y;
            month.ItemsSource = ir ? MonthReport.IranianMonths :
                DateTimeFormatInfo.InvariantInfo.MonthNames.Take(12).ToArray();
            month.SelectedIndex = MonthReport.MonthOf(anchor, ir) - 1;
            loading = false;
            Calculate();
        }
        calendar.SelectionChanged += (_, _) => Populate();
        year.SelectionChanged += (_, _) => Calculate();
        month.SelectionChanged += (_, _) => Calculate();
        Populate();
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && report != null)
            await SaveReport(report, format.SelectedItem.ToString()!, details.IsChecked == true);
    }

    async Task SaveReport(MonthReport report, string format, bool details)
    {
        try
        {
            byte[] data;
            if (format == "PDF")
            {
                Inform("Preparing your PDF…");
                data = await ReportPdf(report.Html(details));
                Notice.IsOpen = false;
            }
            else data = Encoding.UTF8.GetBytes("\uFEFF" + (format == "CSV" ? report.Csv(details) : report.Html(details)));
            var picker = new FileSavePicker { SuggestedFileName = report.FileName,
                SuggestedStartLocation = PickerLocationId.Downloads };
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            picker.FileTypeChoices.Add(format, new List<string> { "." + format.ToLowerInvariant() });
            var file = await picker.PickSaveFileAsync();
            if (file == null) return;
            await Windows.Storage.FileIO.WriteBytesAsync(file, data);
            Inform("Report saved · " + file.Path);
        }
        catch (Exception ex)
        {
            App.Log(ex);
            Inform(format == "PDF" ? "Could not save the PDF. Check WebView2 or choose HTML or CSV." :
                "Could not save the report. Choose a writable folder.");
        }
    }

    async Task<byte[]> ReportPdf(string html)
    {
        // Render local, escaped HTML using Windows' text shaping for both scripts.
        var env = await CoreWebView2Environment.CreateWithOptionsAsync(null, Path.Combine(App.Folder, "ReportsWebView"), null);
        var parent = CoreWebView2ControllerWindowReference.CreateFromWindowHandle(
            (ulong)WinRT.Interop.WindowNative.GetWindowHandle(this));
        var controller = await env.CreateCoreWebView2ControllerAsync(parent);
        try
        {
            controller.IsVisible = false;
            var web = controller.CoreWebView2;
            web.Settings.IsScriptEnabled = false;
            var loaded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            web.NavigationCompleted += (_, e) => loaded.TrySetResult(e.IsSuccess);
            web.NavigateToString(html);
            if (!await loaded.Task.WaitAsync(TimeSpan.FromSeconds(25))) throw new IOException("Report layout failed");
            var print = env.CreatePrintSettings();
            print.ShouldPrintBackgrounds = true;
            print.ShouldPrintHeaderAndFooter = false;
            print.PageWidth = 210d / 25.4;
            print.PageHeight = 297d / 25.4;
            using var stream = await web.PrintToPdfStreamAsync(print);
            using var output = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(output);
            return output.ToArray();
        }
        finally { controller.Close(); }
    }
}
