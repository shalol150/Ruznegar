using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Ruznegar;

// The per-device journal and the corresponding calendar edit commit in one SQLite transaction.
// Deleted items keep a marker so an offline machine cannot bring them back on its next sync.
public sealed record CloudRow(string Id, long Stamp, string Source, string? Body, string? Photo)
{
    internal bool Beats(CloudRow? other) => other == null || Stamp > other.Stamp ||
        (Stamp == other.Stamp && string.CompareOrdinal(Source, other.Source) > 0);
}

public sealed partial class PlannerViewModel
{
    internal string? Device { get; set; }
    internal CloudRow[] Journal() => db.CloudRows.AsNoTracking().ToArray();

    void CaptureChanges()
    {
        if (Device == null) return;
        var changes = db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added
            or EntityState.Modified or EntityState.Deleted)
            // Replacing a cover removes and adds the same date within this save.
            .OrderBy(e => e.State == EntityState.Deleted ? 0 : 1).ToArray();
        foreach (var e in changes)
        {
            string key;
            string? photo = null;
            object value;
            switch (e.Entity)
            {
                case Plan p:
                    key = "task/" + p.CloudId.ToString("N");
                    var task = p.Copy();
                    task.Id = 0;
                    task.Application = "";
                    task.LastReminder = null;
                    value = task;
                    break;
                case Cover c:
                    key = "cover/" + c.Date.Global("yyyy-MM-dd");
                    photo = Path.GetFileName(c.Image);
                    value = new Cover { Date = c.Date, Caption = c.Caption, Icon = c.Icon, TaskOrder = c.TaskOrder };
                    break;
                case Preferences pref:
                    key = "settings";
                    photo = Path.GetFileName(pref.Wallpaper);
                    var settings = pref.Copy();
                    settings.Wallpaper = "";
                    settings.CloseToTray = true;
                    value = settings;
                    break;
                default: continue;
            }
            var prev = db.CloudRows.Find(key);
            var stamp = Math.Max(DateTime.UtcNow.Ticks, (prev?.Stamp ?? 0) + 1);
            bool deleted = e.State == EntityState.Deleted;
            var row = new CloudRow(key, stamp, Device, deleted ? null : JsonSerializer.Serialize(value),
                deleted || string.IsNullOrEmpty(photo) ? null : photo);
            SetRow(row, prev);
        }
    }

    void SetRow(CloudRow row, CloudRow? prev)
    {
        // EF updates tracked objects in place. Never attach the Drive cache's own instance.
        if (prev == null) db.CloudRows.Add(row with { });
        else db.Entry(prev).CurrentValues.SetValues(row);
    }

    // Decode and validate the whole incoming batch before modifying tracked entities.
    internal bool MergeCloud(IEnumerable<CloudRow> remote, string folder)
    {
        var updates = new List<Action>();
        foreach (var row in remote)
        {
            var prev = db.CloudRows.Find(row.Id);
            if (!row.Beats(prev)) continue;
            string photo = row.Photo == null ? "" : CloudDrive.PhotoPath(folder, row.Photo);
            if (row.Id.StartsWith("task/", StringComparison.Ordinal))
            {
                var id = Guid.ParseExact(row.Id[5..], "N");
                var current = Plans.SingleOrDefault(p => p.CloudId == id);
                if (row.Body == null)
                {
                    if (current != null) updates.Add(() => db.Plans.Remove(current));
                }
                else
                {
                    var p = JsonSerializer.Deserialize<Plan>(row.Body)!;
                    if (string.IsNullOrWhiteSpace(p.Title) || p.Title.Length > 180 ||
                        p.Start.Year is < 1000 or > 9998 || p.Completed == null || p.Skipped == null ||
                        p.Tag == null || p.Project == null || p.BatchBase == null) throw new InvalidDataException();
                    p.CloudId = id;
                    p.Example = false;
                    p.Id = current?.Id ?? 0;
                    p.Application = current?.Application ?? "";
                    p.LastReminder = p.Start == current?.Start ? current.LastReminder : null;
                    updates.Add(() =>
                    {
                        if (current == null) db.Plans.Add(p);
                        else db.Entry(current).CurrentValues.SetValues(p);
                    });
                }
            }
            else if (row.Id == "settings" && row.Body != null)
            {
                var opt = JsonSerializer.Deserialize<Preferences>(row.Body)!;
                if (opt.Accent is < 0 or > 3 || !Enum.IsDefined(opt.Mode) || !Enum.IsDefined(opt.PopupCorner) ||
                    opt.BackgroundPreset == null || opt.ExtraHolidays == null) throw new InvalidDataException();
                opt.Id = Options.Id;
                opt.Wallpaper = photo;
                opt.CloseToTray = Options.CloseToTray;
                updates.Add(() => db.Entry(Options).CurrentValues.SetValues(opt));
            }
            else if (row.Id.StartsWith("cover/", StringComparison.Ordinal))
            {
                var day = DateTime.ParseExact(row.Id[6..], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                var current = Photo(day);
                if (row.Body == null)
                {
                    if (current != null) updates.Add(() => db.Covers.Remove(current));
                }
                else
                {
                    var c = JsonSerializer.Deserialize<Cover>(row.Body)!;
                    if (c.TaskOrder == null || c.Caption == null || c.Icon == null) throw new InvalidDataException();
                    c.Example = false;
                    c.Date = day;
                    c.Image = photo;
                    updates.Add(() =>
                    {
                        if (current == null) db.Covers.Add(c);
                        else db.Entry(current).CurrentValues.SetValues(c);
                    });
                }
            }
            else throw new InvalidDataException();
            updates.Add(() => SetRow(row, prev));
        }
        if (updates.Count == 0) return false;
        foreach (var update in updates) update();
        db.SaveChanges();
        OnPropertyChanged(string.Empty);
        return true;
    }
}
