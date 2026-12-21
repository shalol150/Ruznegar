using Google.Apis.Auth.OAuth2;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Ruznegar;

internal sealed record DriveEntry(string Name, string Id, string Version);

internal interface ICloudFiles
{
    Task<List<DriveEntry>> List(CancellationToken ct);
    Task<byte[]> Get(DriveEntry file, CancellationToken ct);
    Task Put(string name, string? id, byte[] bytes, CancellationToken ct);
}

internal sealed class DriveFiles(UserCredential credential, HttpClient http) : ICloudFiles
{
    const string Files = "https://www.googleapis.com/drive/v3/files";
    const string Upload = "https://www.googleapis.com/upload/drive/v3/files";
    internal static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(75), MaxResponseContentBufferSize = 64 * 1024 * 1024 };

    async Task<byte[]> Send(HttpMethod method, string uri, CancellationToken ct, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, uri) { Content = content };
        var access = await credential.GetAccessTokenForRequestAsync(cancellationToken: ct);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException("Drive request failed", null, response.StatusCode);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    public async Task<List<DriveEntry>> List(CancellationToken ct)
    {
        var result = new List<DriveEntry>();
        string? next = null;
        do
        {
            string query = "?spaces=appDataFolder&pageSize=1000&fields=nextPageToken,files(id,name,version)&q=" +
                Uri.EscapeDataString("trashed = false and name contains 'ruz-v1-'");
            if (next != null) query += "&pageToken=" + Uri.EscapeDataString(next);
            using var doc = JsonDocument.Parse(await Send(HttpMethod.Get, Files + query, ct));
            foreach (var item in doc.RootElement.GetProperty("files").EnumerateArray())
                result.Add(new(item.GetProperty("name").GetString()!, item.GetProperty("id").GetString()!,
                    item.GetProperty("version").GetString()!));
            next = doc.RootElement.TryGetProperty("nextPageToken", out var value) ? value.GetString() : null;
        } while (!string.IsNullOrEmpty(next));
        return result;
    }

    public Task<byte[]> Get(DriveEntry file, CancellationToken ct) =>
        Send(HttpMethod.Get, Files + "/" + Uri.EscapeDataString(file.Id) + "?alt=media", ct);

    public async Task Put(string name, string? id, byte[] bytes, CancellationToken ct)
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        if (id != null)
        {
            await Send(HttpMethod.Patch, Upload + "/" + Uri.EscapeDataString(id) + "?uploadType=media", ct, content);
            return;
        }
        var meta = JsonSerializer.Serialize(new { name, parents = new[] { "appDataFolder" } });
        var parts = new MultipartContent("related") { new StringContent(meta, Encoding.UTF8, "application/json"), content };
        await Send(HttpMethod.Post, Upload + "?uploadType=multipart", ct, parts);
    }
}

// Each device writes only its own journal. Fetching the other journals is read-only,
// so two PCs can edit different tasks offline without overwriting one another's files.
internal sealed class CloudDrive(ICloudFiles files, string folder)
{
    readonly Dictionary<string, (string Version, CloudRow[] Rows)> cache = new();
    const string Prefix = "ruz-v1-journal-";
    const string ImagePrefix = "ruz-v1-photo-";

    internal static string PhotoPath(string folder, string name)
    {
        if (name != Path.GetFileName(name) || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _) ||
            Path.GetExtension(name).ToLowerInvariant() is not (".jpg" or ".jpeg" or ".png" or ".webp" or ".bmp"))
            throw new InvalidDataException("Invalid image name.");
        return Path.Combine(folder, name);
    }

    internal async Task Sync(PlannerViewModel vm, Func<bool> canApply, CancellationToken ct)
    {
        string device = vm.Device ?? throw new InvalidOperationException();
        var index = await files.List(ct);
        var merged = new Dictionary<string, CloudRow>();
        var ownName = Prefix + device;
        DriveEntry? own = null;
        CloudRow[]? uploaded = null;
        foreach (var entry in index.Where(f => f.Name.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            if (!cache.TryGetValue(entry.Id, out var saved) || saved.Version != entry.Version)
            {
                var rows = JsonSerializer.Deserialize<CloudRow[]>(await files.Get(entry, ct)) ?? throw new InvalidDataException();
                saved = (entry.Version, rows);
                cache[entry.Id] = saved;
            }
            if (entry.Name == ownName)
            {
                own = entry;
                uploaded = saved.Rows;
            }
            foreach (var row in saved.Rows)
            {
                if (entry.Name != Prefix + row.Source || !Guid.TryParseExact(row.Source, "N", out _) ||
                    row.Stamp <= 0 || row.Stamp > DateTime.MaxValue.Ticks) throw new InvalidDataException();
                if (row.Beats(merged.GetValueOrDefault(row.Id))) merged[row.Id] = row;
            }
        }
        ct.ThrowIfCancellationRequested();
        var local = vm.Journal().ToDictionary(r => r.Id);
        foreach (var row in local.Values)
            if (row.Beats(merged.GetValueOrDefault(row.Id))) merged[row.Id] = row;

        foreach (var photo in merged.Values.Select(r => r.Photo).OfType<string>().Distinct())
        {
            string path = PhotoPath(folder, photo);
            string name = ImagePrefix + photo;
            var remote = index.FirstOrDefault(e => e.Name == name);
            if (remote == null && File.Exists(path))
                await files.Put(name, null, await File.ReadAllBytesAsync(path, ct), ct);
            else if (!File.Exists(path))
            {
                if (remote == null) throw new InvalidDataException("Missing image");
                byte[] data = await files.Get(remote, ct);
                await File.WriteAllBytesAsync(path + ".tmp", data, ct);
                File.Move(path + ".tmp", path);
            }
        }
        var mine = merged.Values.Where(r => r.Source == device).OrderBy(r => r.Id, StringComparer.Ordinal).ToArray();
        if (mine.Length != 0 && (uploaded == null || !mine.SequenceEqual(uploaded)))
            await files.Put(ownName, own?.Id, JsonSerializer.SerializeToUtf8Bytes(mine), ct);
        ct.ThrowIfCancellationRequested();
        if (!canApply()) throw new OperationCanceledException();
        vm.MergeCloud(merged.Values, folder);
    }
}
