using Ruznegar;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

void Check(bool test, string label)
{
    if (!test) throw new InvalidOperationException(label);
    Console.WriteLine("PASS  " + label);
}

var file = Path.Combine(Path.GetTempPath(), $"ruz-{Guid.NewGuid():N}.db");
using (var releases = System.Text.Json.JsonDocument.Parse("""
    [
      {"draft":false,"prerelease":true,"published_at":"2026","tag_name":"preview","assets":[]},
      {"draft":true,"prerelease":false,"published_at":"2026","tag_name":"pending","assets":[]},
      {"draft":false,"prerelease":false,"published_at":"2026","tag_name":"v2","assets":[
        {"state":"uploaded","name":"Ruznegar-1.9.0.apk"},
        {"state":"uploaded","name":"Ruznegar-Google-Setup-4.0.0-x64.exe","browser_download_url":"https://example.com/update.exe"},
        {"state":"uploaded","name":"Ruznegar-Google-Setup-1.10.0-x64.exe","size":10,"browser_download_url":"https://github.com/shalol150/Ruznegar/releases/download/v2/Ruznegar-Google-Setup-1.10.0-x64.exe"},
        {"state":"uploaded","name":"Ruznegar-Google-Setup-1.10.0-x64.exe.sig","size":64,"browser_download_url":"https://github.com/shalol150/Ruznegar/releases/download/v2/Ruznegar-Google-Setup-1.10.0-x64.exe.sig"},
        {"state":"uploaded","name":"Ruznegar-Google-Setup-1.9.0-x64.exe","size":20,"browser_download_url":"https://github.com/shalol150/Ruznegar/releases/download/v2/Ruznegar-Google-Setup-1.9.0-x64.exe"}
      ]}
    ]
    """))
{
    var update = GitHubUpdates.Select(releases.RootElement,true);
    Check(update?.Version == new Version(1,10,0) && update.Signature != null &&
        GitHubUpdates.Select(releases.RootElement,false) == null, "Update matches the right edition, host and numeric version");
}
if (args is ["--verify-update", var package])
{
    var digest = System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(package));
    var signature = File.ReadAllBytes(package + ".sig");
    var name = Path.GetFileName(package);
    Check(GitHubUpdates.Verified(name,digest,signature), "Release signature is valid");
    digest[0] ^= 1;
    Check(!GitHubUpdates.Verified(name,digest,signature), "Modified update rejected");
}
var date = new DateTime(2026,12,18);
Check(date.Jalali() == "27 آذر 1405" && date.Saturday().Day == 12, "Dual date and Saturday week start");
Check(Dates.Parse("1405/09/27") == date && Dates.Parse("2026-12-18") == date &&
    Dates.Parse("1405/13/33") == null, "Search both calendars and reject invalid dates");
Check(Dates.Parse("1404/01/01") == new DateTime(2025,3,21) && Dates.Parse("1403/12/30") != null, "Nowruz after leap Esfand");
using (var vm = new PlannerViewModel(file))
{
    Check(!vm.Plans.Any() && !vm.Covers.Any() && vm.Options.Wallpaper == "", "First launch is empty");
}
using (var old = new PlannerDb(file))
{
    old.Plans.Add(new Plan { Title = "Demo", Start = date, Example = true, Completed = [date] });
    old.Plans.Add(new Plan { Title = "Edited", Start = date, Remind = true });
    old.Covers.AddRange(
        new Cover { Date = date, Image = "image_1.png", Caption = "Demo", Example = true },
        new Cover { Date = date.AddDays(1), Image = "image_2.png" },
        new Cover { Date = date.AddDays(2), Image = "image_3.png", Icon = "★", Caption = "Mine" },
        new Cover { Date = date.AddDays(3), Image = "/photos/image_1.png" });
    old.Settings.Single().Wallpaper = "image_2.png";
    old.SaveChanges();
    old.Database.ExecuteSqlRaw("ALTER TABLE Settings DROP COLUMN Alerts");
    old.Database.ExecuteSqlRaw("ALTER TABLE Settings DROP COLUMN PopupCorner");
    old.Database.ExecuteSqlRaw("ALTER TABLE Plans DROP COLUMN Channels");
    old.Database.ExecuteSqlRaw("ALTER TABLE Settings DROP COLUMN CloseToTray");
    old.Database.ExecuteSqlRaw("ALTER TABLE Settings DROP COLUMN BackgroundPreset");
}
using (var vm = new PlannerViewModel(file))
{
    Check(vm.Plans.Single().Title == "Edited" && vm.Covers.Count() == 2 &&
        vm.Photo(date.AddDays(2)) is { Icon: "★", Caption: "Mine", Image: "" } &&
        vm.Photo(date.AddDays(3))?.Image == "/photos/image_1.png" && vm.Options.Wallpaper == "",
        "Upgrade clears samples and bundled images while retaining custom data");
    Check(vm.Options.CloseToTray && vm.Options.Alerts == ReminderChannels.All &&
        vm.Plans.Single().EnabledAlerts(vm.Options) == ReminderChannels.Both &&
        vm.Options.PopupCorner == PopupCorner.BottomLeft, "Upgrade retains visual reminders without adding a bell");
    var changed = vm.Options.Copy();
    changed.Alerts = ReminderChannels.Popup;
    changed.PopupCorner = PopupCorner.TopRight;
    changed.CloseToTray = false;
    vm.ChangeSettings(changed);
    vm.Delete(vm.Plans.Single());
    foreach (var cover in vm.Covers.ToArray()) vm.SetCover(new Cover { Date = cover.Date });
    vm.Options.Wallpaper = "/photos/background.png";
    vm.ChangeSettings(vm.Options);
}
using (var old = new PlannerDb(file))
    old.Database.ExecuteSqlRaw("ALTER TABLE Settings DROP COLUMN BackgroundPreset");
using (var vm = new PlannerViewModel(file))
{
    Check(!vm.Plans.Any() && !vm.Covers.Any() && vm.Options.Wallpaper == "/photos/background.png" &&
        vm.Options.BackgroundPreset == "",
        "No reseeding on reopen and custom wallpaper preserved");
    var plan = new Plan { Title = "Studio", Start = date.AddHours(14), Weekly = true, Remind = true };
    vm.Put(plan);
    vm.Toggle(plan, date);
    Check(!plan.On(date.AddDays(-7)) && plan.On(date.AddDays(7)) && !plan.Done(date.AddDays(7)), "Independent weekly completion");
    var next = date.AddDays(7).AddHours(14);
    Check(vm.Due(next).Count() == 1 && !vm.Due(next.AddMinutes(1)).Any(), "One reminder per occurrence");
    vm.Move(plan, date.AddDays(7), next.AddDays(1).AddHours(2));
    Check(plan.Start == date.AddDays(1).AddHours(16) && plan.Done(date.AddDays(1)), "Move a series and its history");
    vm.SetCover(new Cover { Date = date, Image = "first.png" });
    vm.SetCover(new Cover { Date = date, Icon = "★", Image = "second.png" });
    for (int i = 0; i < 60; i++)
    {
        vm.Selected = date.AddMonths(i);
        foreach (var mode in Enum.GetValues<CalendarMode>())
        {
            vm.Options.Mode = mode;
            var days = vm.Days;
            if (days[0].DayOfWeek != DayOfWeek.Saturday || days.Length % 7 != 0 ||
                days[0] > vm.First || days[^1] < vm.End.AddDays(-1) || !days.Contains(vm.Selected))
                throw new Exception("Invalid month");
        }
    }
    vm.Options.BackgroundPreset = "ocean";
    vm.ChangeSettings(vm.Options);
}
using (var vm = new PlannerViewModel(file))
{
    Check(vm.Options.BackgroundPreset == "ocean" && vm.Options.Wallpaper == "/photos/background.png",
        "Background preset persists independently of the photo");
    Check(vm.Options.Alerts == ReminderChannels.Popup && !vm.Options.CloseToTray && vm.Options.PopupCorner == PopupCorner.TopRight,
        "Alert and tray preferences survive appearance changes and restarts");
    Check(vm.Global && vm.Photo(date) is { Icon: "★", Image: "second.png" } && vm.Plans.Single().Done(date.AddDays(1)), "SQLite settings, images, completion and edits after reopen");
    vm.Delete(vm.Plans.Single());
    vm.SetCover(new Cover { Date = date });
    Check(!vm.Plans.Any() && !vm.Covers.Any(), "Remove plans and covers");
    var late = new Plan { Title = "Late", Start = date.AddHours(23).AddMinutes(58), Remind = true };
    vm.Put(late);
    vm.Put(new Plan { Title = "Too old", Start = date.AddHours(23).AddMinutes(40), Remind = true });
    vm.Put(new Plan { Title = "Silent", Start = date.AddDays(1) });
    Check(vm.Due(date.AddDays(1).AddMinutes(2)).Single() == late && late.LastReminder == late.Start,
        "Startup catch-up respects the reminder flag, time limit and original date across midnight");
    foreach (var item in vm.Plans.ToArray()) vm.Delete(item);
    vm.Options.BackgroundPreset = "";
    vm.ChangeSettings(vm.Options);
}
using (var vm = new PlannerViewModel(file))
{
    Check(vm.Options.BackgroundPreset == "" && vm.Options.Wallpaper == "/photos/background.png",
        "Switching back to the original photo survives restart");
    vm.Options.Alerts = ReminderChannels.All;
    vm.ChangeSettings(vm.Options);
    for (int mask = 0; mask <= 7; mask++)
        vm.Put(new Plan { Title = mask.ToString(), Start = date.AddHours(8), Weekly = true,
            Remind = mask != 0, Channels = (ReminderChannels)mask });
}
using (var vm = new PlannerViewModel(file))
{
    var at = date.AddHours(8);
    Check(!vm.Due(at.AddSeconds(-1)).Any(), "No premature alerts");
    var due = vm.Due(at).ToArray();
    Check(due.Length == 7 && due.All(p => p.EnabledAlerts(vm.Options) == (ReminderChannels)int.Parse(p.Title))
        && !vm.Due(at.AddSeconds(1)).Any(), "All seven alert combinations and the silent plan persist independently");
    var bell = due.Single(p => p.Channels == ReminderChannels.Bell);
    var edit = bell.Copy();
    edit.Channels = ReminderChannels.Popup;
    vm.Put(edit);
    Check(!vm.Due(at).Any() && vm.Due(at.AddDays(7)).Single(p => p.Id == bell.Id).Channels == ReminderChannels.Popup,
        "Editing delivery does not repeat the current alert and applies to the next weekly occurrence");
    var all = due.Single(p => p.Channels == ReminderChannels.All);
    vm.Options.Alerts = ReminderChannels.Windows | ReminderChannels.Bell;
    Check(all.EnabledAlerts(vm.Options) == vm.Options.Alerts && bell.EnabledAlerts(vm.Options) == ReminderChannels.None,
        "Global controls only mute channels selected by the plan");
}
using (var vm = new PlannerViewModel(file))
{
    foreach (var item in vm.Plans.ToArray()) vm.Delete(item);
    var month = MonthReport.FirstDay(1403, 12, true);
    var schedule = PlanBatch.Interval(TimeSpan.FromHours(9), 6, 45);
    Check(PlanBatch.ReadTime("۱۶:۰۵", out var custom) && schedule[^1] == new TimeSpan(12, 45, 0) &&
        custom == new TimeSpan(16, 5, 0) && !PlanBatch.ReadTime("24:15", out _), "Interval and custom Persian time entry");
    var template = new Plan { Title = "Edit", Start = month, Project = "A", Remind = true, Channels = ReminderChannels.Popup };
    try { vm.AddBatch(template, [custom, custom]); throw new Exception("Duplicate accepted"); } catch (ArgumentException) { }
    try { PlanBatch.Interval(TimeSpan.FromHours(23), 2, 60); throw new Exception("Midnight rollover"); } catch (ArgumentException) { }
    Check(!vm.Plans.Any(), "Invalid batch is not partially added");
    var start = new DateTime(2025,3,20,23,45,0);
    var daily = new Plan { Title = " Edit ", Start = start, Project = "A", Tag = "Creative", Deadline = true,
        Remind = true, Channels = ReminderChannels.Bell, Application = "example.exe" };
    foreach (int invalid in new[] { 0, -1, PlanBatch.MaxDays + 1 })
        try { vm.AddBatch(daily, null, invalid); throw new Exception("Invalid range accepted"); } catch (ArgumentException) { }
    try { vm.AddBatch(daily, schedule, 200); throw new Exception("Oversized batch accepted"); } catch (ArgumentException) { }
    Check(!vm.Plans.Any(), "Bad day counts never save a partial range");
    vm.AddBatch(daily, null, int.Parse(PlanBatch.Digits("۳")));
    var days = vm.Plans.OrderBy(p => p.Start).ToArray();
    Check(days.Length == 3 && days.Select(p => p.Id).Distinct().Count() == 3 &&
        days.Select(p => p.Start).SequenceEqual(Enumerable.Range(0,3).Select(i => start.AddDays(i))) &&
        days.All(p => p.Title == "Edit" && p.Application == daily.Application && p.Tag == daily.Tag && p.Deadline &&
            p.Project == "A" && !p.Weekly && p.SelectedAlerts == ReminderChannels.Bell),
        "Consecutive dates include the selected start and preserve time and settings across Nowruz");
    vm.Toggle(days[1],start.Date.AddDays(1));
    Check(days[0].Completed.Count == 0 && days[2].Completed.Count == 0 && !vm.For(start.Date.AddDays(7)).Any() &&
        new MonthReport(vm.Plans, start.Date, true).Total == 1 &&
        new MonthReport(vm.Plans, start.Date.AddDays(1), true).Groups.Single() == new WorkGroup("Edit",1,2),
        "Separate completion and correct month totals on either side of Nowruz");
    foreach (var item in days) vm.Delete(item);
    var repeated = PlanBatch.Create(template, schedule, 3);
    Check(repeated.Length == 18 && repeated[6].Title == "Edit 1" && repeated[17].Title == "Edit 6" &&
        repeated[17].Start == month.AddDays(2) + schedule[^1], "Batch numbering and time restart each day");
    vm.AddBatch(template, schedule);
    var items = vm.For(month);
    vm.Toggle(items[2], month);
    Check(items.Length == 6 && items[0].Title == "Edit 1" && items[^1].Title == "Edit 6" &&
        items.All(t => t.Project == "A" && t.SelectedAlerts == ReminderChannels.Popup) &&
        items.Count(t => t.Done(month)) == 1, "Independent numbered plans with the same project and alerts");
    foreach (var p in items.Where(p => !p.Done(month))) vm.Toggle(p, month);
    for (int i = 1; i < 10; i++)
    {
        template.Start = month.AddDays(i);
        vm.AddBatch(template, schedule);
        foreach (var p in vm.For(template.Start).Take(i == 9 ? 2 : 6)) vm.Toggle(p, template.Start);
    }
    vm.Put(new Plan { Title = "Outside", Start = month.AddDays(-1) });
    vm.Put(new Plan { Title = "New year", Start = month.AddDays(30) });
    vm.Put(new Plan { Title = "هفتگی", Start = month.AddDays(-7), Weekly = true, Completed = [month, month.AddDays(7)] });
    vm.Put(new Plan { Title = "تصویر ۱", Start = month.AddDays(29), Completed = [month.AddDays(29)] });
}
using (var vm = new PlannerViewModel(file))
{
    var report = new MonthReport(vm.Plans, new DateTime(2025,3,20), true);
    Check(report.Groups.First() == new WorkGroup("Edit", 56, 60) && report.Done == 59 &&
        report.Total == 66 && report.Groups.Contains(new WorkGroup("هفتگی", 2, 5)) &&
        report.Groups.Contains(new WorkGroup("تصویر", 1, 1)), "56 edits, leap Esfand boundaries and independent weekly counts");
    Check(report.First == new DateTime(2025,2,19) && report.End == new DateTime(2025,3,21) &&
        new MonthReport(vm.Plans, report.End, true).Groups.All(g => g.Title != "Edit") &&
        new MonthReport(vm.Plans, report.End, false).Groups.Any(g => g.Title == "New year"), "Independent Gregorian and Iranian months");
    Check(new[] { "Edit 1", "Edit ۳", "Edit٢", "Edit #8", "Edit (04)", "Edit-6" }.All(x =>
        MonthReport.GroupName(x) == "Edit") && MonthReport.GroupName("4K edit") == "4K edit" &&
        MonthReport.GroupName("123") == "123", "Only trailing numbering is grouped");
    Check(report.Csv(false).Contains("\"Edit\",\"56\",\"4\",\"60\"") && !report.Csv(false).Contains("Edit 6") &&
        report.Csv(true).Contains("Edit 6") && report.Html(true).Contains("1403/12/30") &&
        !report.Html(false).Contains("Edit 6"), "Summary and optional daily details");
    var literal = new MonthReport([new Plan { Title = "=1+2", Project = "<img>", Start = report.First }], report.First, false);
    Check(literal.Html(true).Contains("&lt;img&gt;") && literal.Csv(true).Contains("\"'=1+2\""),
        "Literal report text in HTML and CSV");
}
var privateDb = file + ".test";
var firstDay = MonthReport.FirstDay(1405, 3, true).AddDays(13);
using (var vm = new PlannerViewModel(privateDb))
{
    var extra = firstDay.AddDays(-1);
    vm.ChangeSettings(new Preferences { HolidayColor = 3, ExtraHolidays = extra.Global("yyyy-MM-dd") });
    Check(firstDay.Holiday(vm.Options).Contains("غدیر") && firstDay.Holiday(vm.Options).Contains("خمینی")
        && extra.Holiday(vm.Options).Contains("اعلام") &&
        MonthReport.FirstDay(1406, 2, true).AddDays(26).Holiday(vm.Options) == "عید قربان", "Iranian holidays and closures");
    vm.AddBatch(new Plan { Title = "Edit_", Start = firstDay, Untimed = true, Remind = true },
        new TimeSpan[3], 2, ["A","B","ج"]);
    var originals = vm.For(firstDay);
    Check(originals.Select(p => p.Title).SequenceEqual(new[]{"Edit_A","Edit_B","Edit_ج"}) &&
        !vm.Due(firstDay).Any() && originals.All(p => p.Time == ""), "Custom names, no midnight reminders");
    vm.Toggle(originals[0], firstDay);
    vm.Paste(originals, [firstDay.AddDays(2),firstDay.AddDays(3)]);
    Check(vm.Plans.Select(p => p.Id).Distinct().Count() == 12 &&
        vm.For(firstDay.AddDays(2)).All(p => !p.Weekly && p.Completed.Count == 0),
        "Paste many days without sharing completion");
    vm.Put(new Plan { Title="Midnight", Start=firstDay, Remind=true });
    Check(vm.Due(firstDay).Single().Time=="00:00", "Midnight remains a real time");
}
using (var vm = new PlannerViewModel(privateDb))
{
    Check(vm.Options.HolidayColor==3 && vm.Plans.Count(p=>p.Untimed)==12 &&
        new MonthReport(vm.Plans,firstDay,true).Groups.First()==new WorkGroup("Edit_",1,12),
        "Stored holidays, optional times and custom report group");
}
using (var vm = new PlannerViewModel(privateDb))
{
    var weekly = new Plan { Title="Weekly", Start=firstDay, Weekly=true, Remind=true };
    vm.Put(weekly);
    vm.Toggle(weekly, firstDay);
    var first = vm.For(firstDay)[0];
    vm.Reorder(firstDay, weekly, first);
    vm.SetCover(new Cover { Date=firstDay, Caption="Keep" });
    Check(vm.For(firstDay)[0]==weekly && weekly.Done(firstDay) && weekly.Start==firstDay,
        "Manual order survives cover updates without changing time or completion");
}
using (var vm = new PlannerViewModel(privateDb))
{
    var list = vm.For(firstDay);
    Check(list[0].Title=="Weekly" && vm.For(firstDay.AddDays(1))[0].Title=="Edit_A", "Independent order survives restart");
    vm.DeleteDay(firstDay, list.Take(2));
    Check(vm.For(firstDay).Length==3 && vm.Photo(firstDay)?.Caption=="Keep", "Delete selection keeps other tasks and cover");
}
using (var vm = new PlannerViewModel(privateDb))
{
    var weekly = vm.Plans.Single(p => p.Weekly);
    Check(!weekly.On(firstDay) && !weekly.Done(firstDay) && weekly.Next(firstDay)==firstDay.AddDays(7)
        && vm.Due(firstDay.AddDays(7)).Single()==weekly, "Skipped occurrence persists and future reminders continue");
    vm.DeleteDay(firstDay,vm.For(firstDay));
    Check(vm.For(firstDay).Length==0 && vm.For(firstDay.AddDays(1)).Length==3, "Delete all scoped to one day");
}
Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
File.Delete(privateDb);
File.Delete(file);
Console.WriteLine("PASS  180 calendar grids");
