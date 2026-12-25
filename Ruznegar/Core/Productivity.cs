using System.Globalization;
using System.Text.RegularExpressions;

namespace Ruznegar;

public static class PlanBatch
{
    public const int Limit = 99;
    public const int MaxDays = 366;
    public const int MaxPlans = 1000;
    public static string Digits(string text) => new(text.Select(c => c switch
    {
        >= '۰' and <= '۹' => (char)('0' + c - '۰'),
        >= '٠' and <= '٩' => (char)('0' + c - '٠'),
        _ => c
    }).ToArray());

    public static bool ReadTime(string text, out TimeSpan time) =>
        TimeSpan.TryParseExact(Digits(text.Trim()), [@"h\:mm", @"hh\:mm"],
            CultureInfo.InvariantCulture, out time) && time < TimeSpan.FromDays(1);

    public static TimeSpan[] Interval(TimeSpan first, int count, int minutes)
    {
        if (count is < 2 or > Limit || minutes is < 1 or > 1439 || first < TimeSpan.Zero ||
            first.TotalMinutes + (count - 1) * minutes >= 1440)
            throw new ArgumentException("Choose a shorter interval or an earlier start to stay on this day.");
        return Enumerable.Range(0, count).Select(i => first + TimeSpan.FromMinutes(i * minutes)).ToArray();
    }

    public static Plan[] Create(Plan template, IReadOnlyList<TimeSpan>? times, int days = 1, IReadOnlyList<string>? suffixes = null)
    {
        string title = template.Title.Trim();
        if (days is < 1 or > MaxDays || (days > 1 && template.Weekly) ||
            days * (times?.Count ?? 1) > MaxPlans)
            throw new ArgumentException("Check the day range and total number of plans.");
        bool numbered = times != null;
        if (suffixes != null && (suffixes.Count != times?.Count ||
            suffixes.Any(s => string.IsNullOrWhiteSpace(s) || title.Length + s.Trim().Length > 180)))
            throw new ArgumentException("Enter a suffix for every plan.");
        if (title.Length is 0 or > 180 || (times != null &&
            (times.Count is < 2 or > Limit || suffixes == null && $"{title} {times.Count}".Length > 180)))
            throw new ArgumentException("Check the batch size and title.");
        times ??= [template.Start.TimeOfDay];
        if (times.Any(t => t < TimeSpan.Zero || t.TotalDays >= 1) || !template.Untimed && times.Distinct().Count() != times.Count)
            throw new ArgumentException("Use a different time for each plan on the same day.");
        return Enumerable.Range(0, days).SelectMany(day => times.Select((t, i) => new Plan
        {
            BatchBase = suffixes != null ? title : "", Untimed = template.Untimed,
            Title = suffixes != null ? title + suffixes[i].Trim() : numbered ? $"{title} {i + 1}" : title, Start = template.Start.Date.AddDays(day) + (template.Untimed ? TimeSpan.Zero : t), Tag = template.Tag,
            Project = template.Project, Application = template.Application, Weekly = template.Weekly,
            Deadline = template.Deadline, Remind = !template.Untimed && template.Remind,
            Channels = template.Untimed ? ReminderChannels.None : template.Channels
        })).ToArray();
    }
}

public sealed partial class PlannerViewModel
{
    public void Paste(IEnumerable<Plan> items, IEnumerable<DateTime> targets)
    {
        var source = items.ToArray();
        var days = targets.Select(d => d.Date).Distinct().ToArray();
        if ((long)days.Length * source.Length is < 1 or > PlanBatch.MaxPlans)
            throw new ArgumentException("Paste between 1 and 1,000 plans.");
        foreach (var day in days)
        foreach (var original in source)
        {
            var copy = original.Copy();
            copy.Id = 0;
#if GOOGLE_EDITION
            copy.CloudId = Guid.NewGuid();
#endif
            copy.Start = day + original.Start.TimeOfDay;
            copy.Completed = [];
            copy.Skipped = [];
            copy.Weekly = false;
            copy.LastReminder = null;
            db.Plans.Add(copy);
        }
        Save();
    }

    public void AddBatch(Plan template, IReadOnlyList<TimeSpan>? times, int days = 1, IReadOnlyList<string>? suffixes = null)
    {
        var items = PlanBatch.Create(template, times, days, suffixes);
        db.Plans.AddRange(items);
        Save();
    }
}

public sealed record WorkEntry(DateTime Day, string Time, string Title, string Group, string Project, bool Done);
public sealed record WorkGroup(string Title, int Done, int Total);

public sealed partial class MonthReport
{
    static readonly PersianCalendar Persian = new();
    public static readonly string[] IranianMonths =
        ["فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"];
    public static int YearOf(DateTime day, bool iranian) => iranian ? Persian.GetYear(day) : day.Year;
    public static int MonthOf(DateTime day, bool iranian) => iranian ? Persian.GetMonth(day) : day.Month;
    public static DateTime FirstDay(int year, int month, bool iranian) => iranian
        ? Persian.ToDateTime(year, month, 1, 0, 0, 0, 0) : new DateTime(year, month, 1);

    public static string GroupName(string raw)
    {
        var title = Regex.Replace(raw.Trim(), @"\s+", " ");
        var stem = Regex.Replace(title, @"(?:[\s#._–—-]*\d+|\s*[\(\[]\d+[\)\]])\z", "",
            RegexOptions.NonBacktracking).TrimEnd();
        return stem.Length > 0 ? stem : title;
    }

    public bool Iranian { get; }
    public DateTime First { get; }
    public DateTime End { get; }
    public string Name { get; }
    public string FileName { get; }
    public WorkEntry[] Entries { get; }
    public WorkGroup[] Groups { get; }
    public int Done { get; }
    public int Total => Entries.Length;
    public int Percent => Total == 0 ? 0 : (int)Math.Round(Done * 100d / Total);
    public string DayText(DateTime day) => Iranian
        ? FormattableString.Invariant($"{Persian.GetYear(day):0000}/{Persian.GetMonth(day):00}/{day.JDay():00}")
        : day.Global("yyyy-MM-dd");

    public MonthReport(IEnumerable<Plan> plans, DateTime selected, bool iranian)
    {
        Iranian = iranian;
        First = selected.MonthStart(!iranian);
        End = First.Move(Period.Month, 1, !iranian);
        int year = YearOf(First, iranian), month = MonthOf(First, iranian);
        Name = iranian ? $"{IranianMonths[month - 1]} {year}" : First.Global("MMMM yyyy");
        FileName = FormattableString.Invariant($"Ruznegar-{(iranian ? "Jalali" : "Gregorian")}-{year:0000}-{month:00}");
        var source = plans.Select(p => (Plan: p, Group: string.IsNullOrEmpty(p.BatchBase) ? GroupName(p.Title) : p.BatchBase)).ToArray();
        Entries = First.Range((End - First).Days).SelectMany(day => source.Where(t => t.Plan.On(day))
            .OrderBy(t => t.Plan.Start.TimeOfDay).ThenBy(t => t.Plan.Title)
            .Select(t => new WorkEntry(day, t.Plan.Time, t.Plan.Title, t.Group, t.Plan.Project, t.Plan.Done(day)))).ToArray();
        Groups = Entries.GroupBy(e => e.Group, StringComparer.OrdinalIgnoreCase)
            .Select(g => new WorkGroup(g.Key, g.Count(e => e.Done), g.Count()))
            .OrderByDescending(g => g.Done).ThenByDescending(g => g.Total).ThenBy(g => g.Title).ToArray();
        Done = Groups.Sum(g => g.Done);
    }
}
