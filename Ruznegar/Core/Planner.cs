using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.EntityFrameworkCore;

namespace Ruznegar;

public sealed class Plan
{
#if GOOGLE_EDITION
    public Guid CloudId { get; set; } = Guid.NewGuid();
#endif
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public bool Untimed { get; set; }
    public string BatchBase { get; set; } = "";
    public DateTime Start { get; set; }
    public string Tag { get; set; } = "Work";
    public string Project { get; set; } = "";
    public string Application { get; set; } = "";
    public bool Weekly { get; set; }
    public bool Deadline { get; set; }
    public bool Remind { get; set; }
    public ReminderChannels Channels { get; set; } = ReminderChannels.Both;
    public ReminderChannels SelectedAlerts => !Untimed && Remind ? Channels : ReminderChannels.None;
    public ReminderChannels EnabledAlerts(Preferences options) => SelectedAlerts & options.Alerts;
    public bool Example { get; set; }
    public List<DateTime> Skipped { get; set; } = [];
    public List<DateTime> Completed { get; set; } = [];
    public DateTime? LastReminder { get; set; }

    public bool On(DateTime day) => !Skipped.Contains(day.Date) && (day.Date == Start.Date ||
        Weekly && day.Date > Start.Date && day.DayOfWeek == Start.DayOfWeek);
    public DateTime Next(DateTime from)
    {
        if (!Weekly) return Start.Date;
        var day = Start.Date >= from.Date ? Start.Date :
            from.Date.AddDays(((int)Start.DayOfWeek - (int)from.DayOfWeek + 7) % 7);
        while (Skipped.Contains(day)) day = day.AddDays(7);
        return day;
    }
    public bool Done(DateTime day) => Completed.Contains(day);
    public string Time => Untimed ? "" : Start.Global("HH:mm");
    public Plan Copy() => (Plan)MemberwiseClone();
}

public sealed class Cover
{
    public DateTime Date { get; set; }
    public string Image { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Caption { get; set; } = "";
    // Ordering belongs to the day, independent of the schedule of any weekly series.
    public string TaskOrder { get; set; } = "";
    public bool Example { get; set; }
}

[Flags]
public enum ReminderChannels
{
    None = 0, Windows = 1, Popup = 2, Bell = 4,
    Both = Windows | Popup, All = Both | Bell
}

public enum PopupCorner { BottomLeft, BottomRight, TopLeft, TopRight }

public sealed class Preferences
{
    public int Id { get; set; } = 1;
    public bool Light { get; set; }
    public int HolidayColor { get; set; }
    public string ExtraHolidays { get; set; } = "";
    public int Accent { get; set; }
    public CalendarMode Mode { get; set; }
    public string Wallpaper { get; set; } = "";
    // Empty selects the user's photo, or the default glass if there is no photo.
    public string BackgroundPreset { get; set; } = "";
    public ReminderChannels Alerts { get; set; } = ReminderChannels.All;
    public PopupCorner PopupCorner { get; set; } = PopupCorner.BottomLeft;
    public bool CloseToTray { get; set; } = true;
    public Preferences Copy() => (Preferences)MemberwiseClone();
}

public sealed class PlannerDb(string file) : DbContext
{
#if GOOGLE_EDITION
    public DbSet<CloudRow> CloudRows => Set<CloudRow>();
#endif
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Cover> Covers => Set<Cover>();
    public DbSet<Preferences> Settings => Set<Preferences>();
    protected override void OnConfiguring(DbContextOptionsBuilder builder) =>
        builder.UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = file }.ToString());
    protected override void OnModelCreating(ModelBuilder model) => model.Entity<Cover>().HasKey(c => c.Date);
}

public sealed partial class PlannerViewModel : ObservableObject, IDisposable
{
    readonly PlannerDb db;
    public Preferences Options { get; }
    public IEnumerable<Plan> Plans => db.Plans.Local;
    public IEnumerable<Cover> Covers => db.Covers.Local;
    public bool Global => Options.Mode == CalendarMode.Global;
    DateTime selected = DateTime.Today;
    Period view;
    public DateTime Selected
    {
        get => selected;
        set => SetProperty(ref selected, value.Date);
    }
    public Period View
    {
        get => view;
        set => SetProperty(ref view, value);
    }
    public DateTime First => View switch
    {
        Period.Month => Selected.MonthStart(Global),
        Period.Week => Selected.Saturday(),
        _ => Selected
    };
    public DateTime End => First.Move(View, 1, Global);
    public DateTime[] Days
    {
        get
        {
            if (View != Period.Month) return First.Range((End - First).Days);
            var start = First.Saturday();
            return start.Range(((End - start).Days + 6) / 7 * 7);
        }
    }

    public PlannerViewModel(string file)
    {
        db = new(file);
        db.Database.EnsureCreated();
        // EnsureCreated doesn't update existing SQLite tables.
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Settings') WHERE name = 'BackgroundPreset'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Settings ADD COLUMN BackgroundPreset TEXT NOT NULL DEFAULT ''");
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Settings') WHERE name = 'Alerts'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Settings ADD COLUMN Alerts INTEGER NOT NULL DEFAULT 3");
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Settings') WHERE name = 'CloseToTray'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Settings ADD COLUMN CloseToTray INTEGER NOT NULL DEFAULT 1");
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Plans') WHERE name = 'Channels'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Plans ADD COLUMN Channels INTEGER NOT NULL DEFAULT 3");
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Settings') WHERE name = 'PopupCorner'").Any())
        {
            using var upgrade = db.Database.BeginTransaction();
            db.Database.ExecuteSqlRaw("ALTER TABLE Settings ADD COLUMN PopupCorner INTEGER NOT NULL DEFAULT 0");
            // Allow the new channel globally. No existing plan opts into the bell.
            db.Database.ExecuteSqlRaw("UPDATE Settings SET Alerts = Alerts | 4");
            upgrade.Commit();
        }
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Plans') WHERE name = 'Untimed'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Plans ADD COLUMN Untimed INTEGER NOT NULL DEFAULT 0");
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Plans') WHERE name = 'BatchBase'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Plans ADD COLUMN BatchBase TEXT NOT NULL DEFAULT ''");
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Settings') WHERE name = 'HolidayColor'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Settings ADD COLUMN HolidayColor INTEGER NOT NULL DEFAULT 0");
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Settings') WHERE name = 'ExtraHolidays'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Settings ADD COLUMN ExtraHolidays TEXT NOT NULL DEFAULT ''");
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Plans') WHERE name = 'Skipped'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Plans ADD COLUMN Skipped TEXT NOT NULL DEFAULT '[]'");
        if (!db.Database.SqlQueryRaw<int>(
            "SELECT 1 AS Value FROM pragma_table_info('Covers') WHERE name = 'TaskOrder'").Any())
            db.Database.ExecuteSqlRaw("ALTER TABLE Covers ADD COLUMN TaskOrder TEXT NOT NULL DEFAULT ''");
        db.Plans.Load();
        db.Covers.Load();
        Options = db.Settings.SingleOrDefault() ?? new();
        if (db.Entry(Options).State == EntityState.Detached) db.Settings.Add(Options);

        // Older versions also let users pick bundled pictures independently of the sample dates.
        static bool Preset(string path) => path is "image_1.png" or "image_2.png" or "image_3.png";
        db.Plans.RemoveRange(Plans.Where(p => p.Example).ToArray());
        foreach (var cover in Covers.ToArray())
        {
            if (cover.Example) db.Covers.Remove(cover);
            else if (Preset(cover.Image))
            {
                cover.Image = "";
                if (cover.Icon.Length == 0 && cover.Caption.Length == 0) db.Covers.Remove(cover);
            }
        }
        if (Preset(Options.Wallpaper)) Options.Wallpaper = "";
        db.SaveChanges();
    }

    static string OrderKey(Plan p) =>
#if GOOGLE_EDITION
        p.CloudId.ToString("N");
#else
        p.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
#endif

    public Plan[] For(DateTime day)
    {
        var scheduled = Plans.Where(p => p.On(day)).OrderByDescending(p => p.Untimed).ThenBy(p => p.Start.TimeOfDay);
        var order = Photo(day)?.TaskOrder;
        if (string.IsNullOrEmpty(order)) return scheduled.ToArray();
        var ranks = new Dictionary<string,int>();
        foreach (var key in order.Split(',')) ranks.TryAdd(key, ranks.Count);
        return scheduled.OrderBy(p => ranks.GetValueOrDefault(OrderKey(p), int.MaxValue)).ToArray();
    }

    public void Reorder(DateTime day, Plan item, Plan target)
    {
        var plans = For(day).ToList();
        int index = plans.IndexOf(target);
        if (index < 0 || item == target || !plans.Remove(item)) return;
        plans.Insert(index, item);
        var cover = Photo(day);
        if (cover == null) db.Covers.Add(cover = new Cover { Date = day.Date });
        cover.TaskOrder = string.Join(",", plans.Select(OrderKey));
        Save();
    }

    public void DeleteDay(DateTime day, IEnumerable<Plan> selected)
    {
        var targets = For(day).Intersect(selected).ToArray();
        foreach (var plan in targets)
        {
            if (!plan.Weekly) db.Plans.Remove(plan);
            else
            {
                plan.Skipped.Add(day.Date);
                plan.Completed.Remove(day.Date);
            }
        }
        if (Photo(day) is { TaskOrder.Length: > 0 } cover)
        {
            cover.TaskOrder = string.Join(",", cover.TaskOrder.Split(',').Except(targets.Select(OrderKey)));
            if (cover.TaskOrder.Length + cover.Image.Length + cover.Icon.Length + cover.Caption.Length == 0)
                db.Covers.Remove(cover);
        }
        Save();
    }
    public Cover? Photo(DateTime day) => Covers.FirstOrDefault(c => c.Date == day);
    public void Navigate(int delta) => Selected = Selected.Move(View, delta, Global);

    void Save()
    {
#if GOOGLE_EDITION
        CaptureChanges();
#endif
        db.SaveChanges();
        OnPropertyChanged(string.Empty);
    }

    public void ChangeSettings(Preferences values)
    {
        db.Entry(Options).CurrentValues.SetValues(values);
        Save();
    }

    public void SetCover(Cover cover)
    {
        var existing = Photo(cover.Date);
        if (existing != null)
        {
            cover.TaskOrder = existing.TaskOrder;
            db.Covers.Remove(existing);
        }
        if (cover.TaskOrder.Length + cover.Image.Length + cover.Icon.Length + cover.Caption.Length > 0) db.Covers.Add(cover);
        Save();
    }

    public void Put(Plan draft)
    {
        draft.Title = draft.Title.Trim();
        if (draft.Title.Length == 0) throw new ArgumentException("Give the plan a title.");
        draft.Example = false;
        if (draft.Untimed)
        {
            draft.Start = draft.Start.Date;
            draft.Remind = false;
            draft.Channels = ReminderChannels.None;
        }
        if (draft.Id == 0) db.Plans.Add(draft);
        else
        {
            var current = Plans.Single(p => p.Id == draft.Id);
            if (current.Title != draft.Title) draft.BatchBase = "";
            var shift = draft.Start.Date - current.Start.Date;
            draft.Skipped = draft.Weekly ? current.Skipped.Select(d => d + shift).ToList() : [];
            draft.Completed = current.Completed.Select(d => d + shift)
                .Where(d => draft.Weekly || d == draft.Start.Date).ToList();
            // A reminder may have fired while the editor was open.
            draft.LastReminder = current.Start == draft.Start ? current.LastReminder : null;
            db.Entry(current).CurrentValues.SetValues(draft);
        }
        Save();
    }

    public void Move(Plan plan, DateTime occurrence, DateTime target, bool? untimed = null)
    {
        var draft = plan.Copy();
        draft.Untimed = untimed ?? plan.Untimed;
        draft.Start += target - occurrence.Add(plan.Start.TimeOfDay);
        Put(draft);
        Selected = target.Date;
    }

    public void Toggle(Plan plan, DateTime day)
    {
        if (!plan.Completed.Remove(day)) plan.Completed.Add(day);
        Save();
    }
    public void Delete(Plan plan) { db.Plans.Remove(plan); Save(); }

    public IEnumerable<Plan> Due(DateTime now)
    {
        foreach (var day in now.Date.AddDays(-1).Range(2))
        foreach (var p in For(day))
        {
            var due = day + p.Start.TimeOfDay;
            if (p.SelectedAlerts != ReminderChannels.None && !p.Done(day) &&
                due <= now && due > now.AddMinutes(-10) && p.LastReminder != due)
            {
                p.LastReminder = due;
                db.SaveChanges();
                yield return p;
            }
        }
    }

    public void Dispose() => db.Dispose();
}
