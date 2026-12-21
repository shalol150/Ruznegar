using System.Globalization;

namespace Ruznegar;

public enum Period { Month, Week, Day }
public enum CalendarMode { Dual, Iranian, Global }

public static class Dates
{
    static readonly PersianCalendar Persian = new();
    static readonly string[] Months = ["Farvardin", "Ordibehesht", "Khordad", "Tir", "Mordad", "Shahrivar",
        "Mehr", "Aban", "Azar", "Dey", "Bahman", "Esfand"];
    public static readonly string[] Weekdays = ["شنبه", "یکشنبه", "دوشنبه", "سه‌شنبه", "چهارشنبه", "پنجشنبه", "جمعه"];
    public static int JDay(this DateTime d) => Persian.GetDayOfMonth(d);
    public static string JMonth(this DateTime d) => Months[Persian.GetMonth(d) - 1];
    public static string Jalali(this DateTime d) => $"{d.JDay()} {d.JMonth()} {Persian.GetYear(d)}";
    public static string Global(this DateTime d, string format = "dddd, MMMM d, yyyy") =>
        d.ToString(format, CultureInfo.InvariantCulture);
    public static DateTime Saturday(this DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 1) % 7));
    public static DateTime MonthStart(this DateTime d, bool global) => d.Date.AddDays(1 - (global ? d.Day : d.JDay()));
    public static DateTime Move(this DateTime d, Period period, int delta, bool global) => period switch
    {
        Period.Week => d.AddDays(delta * 7),
        Period.Day => d.AddDays(delta),
        _ => global ? d.AddMonths(delta) : Persian.AddMonths(d, delta)
    };
    public static DateTime[] Range(this DateTime start, int days) =>
        Enumerable.Range(0, days).Select(i => start.AddDays(i)).ToArray();

    public static DateTime? Parse(string query)
    {
        var pieces = query.Trim().Replace('/', '-').Split('-');
        if (pieces.Length != 3 || !int.TryParse(pieces[0], out int year) ||
            !int.TryParse(pieces[1], out int month) || !int.TryParse(pieces[2], out int day)) return null;
        try
        {
            return year switch
            {
                >= 1200 and <= 1600 => Persian.ToDateTime(year, month, day, 0, 0, 0, 0),
                >= 1800 and <= 2299 => new DateTime(year, month, day),
                _ => null
            };
        }
        catch (ArgumentOutOfRangeException) { return null; }
    }
}
