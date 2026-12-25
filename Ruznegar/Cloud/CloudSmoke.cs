#if DESKTOP_SMOKE
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Responses;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Ruznegar;

public sealed partial class MainWindow
{
    // Test the production HTTP client entirely in memory. Never contact an external account.
    sealed class FakeDrive : HttpMessageHandler
    {
        readonly Dictionary<string, (string name, byte[] data, int version)> files = new();
        public int Writes;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            if (req.Headers.Authorization?.Parameter != "dummy") throw new Exception("Test authentication");
            string id = req.RequestUri!.Segments.Last();
            HttpResponseMessage Result(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
            if (req.Method == HttpMethod.Get)
            {
                if (id != "files") return Result(files[id].data);
                if (!req.RequestUri.Query.Contains("spaces=appDataFolder")) throw new Exception("Wrong space");
                return Result(JsonSerializer.SerializeToUtf8Bytes(new
                {
                    files = files.Select(f => new { id = f.Key, f.Value.name, version = f.Value.version.ToString() })
                }));
            }
            if (req.Method == HttpMethod.Post)
            {
                var parts = (MultipartContent)req.Content!;
                var meta = JsonDocument.Parse(await parts.First().ReadAsByteArrayAsync(ct)).RootElement;
                if (meta.GetProperty("parents")[0].GetString() != "appDataFolder") throw new Exception("Wrong parent");
                files.Add(Guid.NewGuid().ToString("N"), (meta.GetProperty("name").GetString()!,
                    await parts.Last().ReadAsByteArrayAsync(ct), 1));
            }
            else if (req.Method == HttpMethod.Patch)
                files[id] = (files[id].name, await req.Content!.ReadAsByteArrayAsync(ct), files[id].version + 1);
            else throw new Exception("Unexpected request");
            Writes++;
            return Result("{}"u8.ToArray());
        }
    }

    async Task TestCloud(Action<string, bool> check)
    {
        var config = new ClientSecrets { ClientId = "test.apps.googleusercontent.com", ClientSecret = "dummy" };
        var flow = GoogleLogin.Flow(config);
        var request = flow.CreateAuthorizationCodeRequest("http://127.0.0.1:12345/", out var verifier);
        string url = Uri.UnescapeDataString(request.Build().AbsoluteUri);
        check("Google PKCE, offline access and limited scopes", verifier.Length >= 43 &&
            url.Contains("code_challenge_method=S256") && url.Contains("access_type=offline") &&
            url.Contains(GoogleLogin.DriveScope) && !url.Contains("drive.file"));
        var credential = new UserCredential(flow, "user", new TokenResponse { AccessToken = "dummy",
            IssuedUtc = DateTime.UtcNow, ExpiresInSeconds = 3600 });
        var server = new FakeDrive();
        var api = new DriveFiles(credential, new HttpClient(server));
        string Folder() => Directory.CreateDirectory(Path.Combine(App.Folder, Guid.NewGuid().ToString("N"))).FullName;
        var a = Folder();
        var b = Folder();
        using var left = new PlannerViewModel(Path.Combine(a, "test.db")) { Device = Guid.NewGuid().ToString("N") };
        using var right = new PlannerViewModel(Path.Combine(b, "test.db")) { Device = Guid.NewGuid().ToString("N") };
        var first = new CloudDrive(api, a);
        var second = new CloudDrive(api, b);
        Task SyncA() => first.Sync(left, () => true, default);
        Task SyncB() => second.Sync(right, () => true, default);
        var task = new Plan { Title = "جلسه", Start = today.AddHours(11), Weekly = true,
            Application = "private-path.exe", Remind = true, Channels = ReminderChannels.Bell };
        left.Put(task);
        left.Toggle(task, today);
        string photo = Path.Combine(a, Guid.NewGuid().ToString("N") + ".png");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Assets", "Ruznegar.png"), photo);
        left.SetCover(new Cover { Date = today, Image = photo, Caption = "Test" });
        var pref = left.Options.Copy();
        pref.Accent = 3;
        pref.Light = true;
        pref.Wallpaper = photo;
        pref.CloseToTray = false;
        left.ChangeSettings(pref);
        await SyncA();
        await SyncB();
        var remote = right.Plans.Single();
        check("calendar restore including alerts and completion", remote.Weekly && remote.Title == task.Title &&
            remote.Done(today) && remote.SelectedAlerts == ReminderChannels.Bell);
        check("device-only fields never uploaded", remote.Application == "" && right.Options.CloseToTray &&
            !JsonSerializer.Serialize(left.Journal()).Contains("private-path"));
        check("wallpaper and cover on second PC", right.Options.Light && right.Options.Accent == 3 &&
            right.Photo(today)!.Image == right.Options.Wallpaper && File.Exists(right.Options.Wallpaper) &&
            Path.GetDirectoryName(right.Options.Wallpaper) == b);
        var calls = server.Writes;
        await SyncA();
        await SyncB();
        check("unchanged calendar has no further writes", calls == server.Writes);
        right.Toggle(remote, today);
        left.Put(new Plan { Title = "New offline", Start = today });
        left.SetCover(new Cover { Date = today, Caption = "Changed" });
        await SyncB();
        await SyncA();
        await SyncB();
        check("offline edits merge without duplicate tasks", !task.Done(today) && right.Plans.Count() == 2 &&
            right.Photo(today)!.Caption == "Changed" && task.Application == "private-path.exe");
        left.Delete(task);
        left.SetCover(new Cover { Date = today });
        await SyncA();
        await SyncB();
        check("deleted items stay deleted", right.Plans.Single().Title == "New offline" && right.Photo(today) == null);
        left.AddBatch(new Plan { Title = "Edit", Start = today }, PlanBatch.Interval(TimeSpan.FromHours(9), 6, 45));
        left.Toggle(left.Plans.Single(p => p.Title == "Edit 3"), today);
        await SyncA();
        await SyncB();
        check("batch sync preserves independent completion and totals",
            right.Plans.Single(p => p.Title == "Edit 3").Done(today) &&
            new MonthReport(right.Plans, today, true).Groups.Contains(new WorkGroup("Edit", 1, 6)));
        var recurring = new Plan { Title="Weekly", Weekly=true, Start=today.AddHours(20) };
        left.Put(recurring);
        left.Reorder(today, recurring, left.For(today).First());
        await SyncA();
        await SyncB();
        check("day order sync", right.For(today).First().Title=="Weekly");
        right.DeleteDay(today, right.For(today).Take(2));
        await SyncB();
        await SyncA();
        check("only this occurrence removed after sync", !recurring.On(today) && recurring.On(today.AddDays(7))
            && left.For(today).Length==6);
        try { CloudDrive.PhotoPath(b, @"..\secret.png"); check("path validation", false); }
        catch (InvalidDataException) { check("path validation", true); }
        var guest = new Plan { Start = today, Title = "Guest " + Guid.NewGuid() };
        vm.Put(guest);
        var user = new CloudAccount(Guid.NewGuid().ToString(), "test@example.invalid", "fake-refresh",
            GoogleLogin.Config()?.ClientId ?? config.ClientId);
        SwitchAccount(user, credential);
        nextSync = DateTime.MaxValue;
        check("guest and account isolation", !vm.Plans.Any() && !Encoding.UTF8.GetString(
            File.ReadAllBytes(Path.Combine(App.Folder, "account.dat"))).Contains(user.Refresh));
        if (GoogleLogin.Config() != null)
            check("protected session round trip", GoogleLogin.Load() == user &&
                GoogleLogin.Restore(user).Token.RefreshToken == user.Refresh);
        SwitchAccount(null, null);
        check("sign out clears session and restores guest", !File.Exists(Path.Combine(App.Folder, "account.dat"))
            && vm.Plans.Any(t => t.Title == guest.Title));
        vm.Delete(vm.Plans.Single(t => t.Title == guest.Title));
        ShowPlanner();
        await Task.Delay(500);
        AccountMenu();
        await Task.Delay(500);
        var dialog = VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot).Select(p => p.Child)
            .SelectMany(Descendants).OfType<ContentDialog>().Single();
        check("sign-in and guest UI matches configuration", dialog.PrimaryButtonText == "Sign in with Google" &&
            dialog.IsPrimaryButtonEnabled == (GoogleLogin.Config() != null) && dialog.CloseButtonText == "Continue as guest");
        dialog.Hide();
        await Task.Delay(300);
    }
}
#endif
