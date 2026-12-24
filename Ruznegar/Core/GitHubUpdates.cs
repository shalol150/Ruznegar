using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ruznegar;

public sealed record WindowsUpdate(Version Version, string Name, long Size, string Digest, Uri Installer, Uri? Signature);

public static class GitHubUpdates
{
    const string Repository = "shalol150/Ruznegar";
    const string Prefix = "https://github.com/" + Repository + "/releases/download/";
    const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEYCpYGbRdE8e/tDBwZR2k4qgzbb9Gd0y3SaybJutOCI/KAJoDtghR1qymO54Tkr44WDlZahviVAhveslfhJoj/w==";
    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(45), MaxResponseContentBufferSize = 8 * 1024 * 1024 };

    public static WindowsUpdate? Select(JsonElement releases, bool cloud)
    {
        string prefix = cloud ? "Ruznegar-Google-Setup-" : "Ruznegar-Setup-";
        WindowsUpdate? best = null;
        foreach (var r in releases.EnumerateArray())
        {
            if (r.GetProperty("draft").GetBoolean() || r.GetProperty("prerelease").GetBoolean() ||
                r.GetProperty("published_at").ValueKind != JsonValueKind.String) continue;
            string tag = r.GetProperty("tag_name").GetString()!;
            if (!Regex.IsMatch(tag, @"^[a-zA-Z0-9][a-zA-Z0-9._-]*$")) continue;
            var files = r.GetProperty("assets").EnumerateArray()
                .Where(a => a.GetProperty("state").GetString() == "uploaded").ToArray();
            foreach (var a in files)
            {
                var name = a.GetProperty("name").GetString()!;
                var match = Regex.Match(name, "^" + prefix + @"(\d{1,6}\.\d{1,6}\.\d{1,6})-x64\.exe\z");
                if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var version) ||
                    (best != null && best.Version >= version)) continue;
                string link = Prefix + tag + "/" + name;
                if (a.GetProperty("browser_download_url").GetString() != link) continue;
                string hash = a.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
                var signed = files.Any(f => f.GetProperty("name").GetString() == name + ".sig" &&
                    f.GetProperty("browser_download_url").GetString() == link + ".sig" &&
                    f.GetProperty("size").GetInt64() == 64);
                best = new(version, name, a.GetProperty("size").GetInt64(), hash, new(link),
                    signed ? new Uri(link + ".sig") : null);
            }
        }
        return best;
    }

    static async Task<HttpResponseMessage> Open(Uri url, CancellationToken token)
    {
        for (int i = 0; i < 5; i++)
        {
            if (url.Scheme != "https" || !url.IsDefaultPort || url.Host is not
                ("api.github.com" or "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                throw new InvalidDataException("Unexpected host.");
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("Ruznegar-Windows/1.0");
            var result = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (result.StatusCode == HttpStatusCode.OK) return result;
            using (result)
            {
                if ((int)result.StatusCode is not (301 or 302 or 303 or 307 or 308) || result.Headers.Location == null)
                    throw new HttpRequestException("GitHub did not return the requested file.", null, result.StatusCode);
                url = new Uri(url, result.Headers.Location);
            }
        }
        throw new InvalidDataException("Too many redirects.");
    }

    public static async Task<WindowsUpdate> Latest(bool cloud, CancellationToken token)
    {
        for (int page = 1; page <= 10; page++)
        {
            using var response = await Open(new($"https://api.github.com/repos/{Repository}/releases?per_page=100&page={page}"), token);
            await response.Content.LoadIntoBufferAsync(8 * 1024 * 1024, token);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
            if (Select(doc.RootElement, cloud) is { } item) return item;
            if (doc.RootElement.GetArrayLength() < 100) break;
        }
        throw new FileNotFoundException("No release for this edition.");
    }

    public static bool Verified(string filename, byte[] hash, byte[] signature)
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey), out _);
        return key.VerifyData(Encoding.UTF8.GetBytes(filename + "\n" + Convert.ToHexString(hash)),
            signature, HashAlgorithmName.SHA256);
    }

    public static async Task<string> Download(WindowsUpdate item, string folder, IProgress<int> progress, CancellationToken token)
    {
        if (item.Signature == null || item.Size is <= 0 or > 400_000_000 ||
            !Regex.IsMatch(item.Digest, @"^sha256:[0-9a-f]{64}\z") || Path.GetFileName(item.Name) != item.Name)
            throw new InvalidDataException("Missing update verification data.");
        using var signed = await Open(item.Signature, token);
        await signed.Content.LoadIntoBufferAsync(64, token);
        byte[] signature = await signed.Content.ReadAsByteArrayAsync(token);
        if (!Verified(item.Name, Convert.FromHexString(item.Digest[7..]), signature))
            throw new InvalidDataException("Invalid signature.");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".exe");
        using var response = await Open(item.Installer, token);
        try
        {
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using var input = await response.Content.ReadAsStreamAsync(token);
            await using var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
            byte[] buffer = new byte[65536];
            long total = 0;
            int last = -1;
            while (await input.ReadAsync(buffer, token) is int count && count > 0)
            {
                total += count;
                if (total > item.Size) throw new InvalidDataException("File too large.");
                digest.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), token);
                int percent = (int)(100 * total / item.Size);
                if (last != percent) progress.Report(last = percent);
            }
            if (total != item.Size || !Verified(item.Name, digest.GetHashAndReset(), signature))
                throw new InvalidDataException("File does not match signature.");
            return file;
        }
        catch { File.Delete(file); throw; }
    }
}
