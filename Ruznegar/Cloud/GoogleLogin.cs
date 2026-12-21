using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Ruznegar;

internal sealed record CloudAccount(string Subject, string Email, string Refresh, string Client)
{
    internal string DirectoryPath => Path.Combine(App.Folder, "accounts",
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Subject))));
}

internal static class GoogleLogin
{
    internal const string DriveScope = "https://www.googleapis.com/auth/drive.appdata";
    static string Session => Path.Combine(App.Folder, "account.dat");
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };

    internal static ClientSecrets? Config()
    {
        try
        {
            const string file = "google-desktop.json";
            using var embedded = typeof(GoogleLogin).Assembly.GetManifestResourceStream(file);
            var path = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath!)!, file);
            using var external = embedded == null && File.Exists(path) ? File.OpenRead(path) : null;
            if (embedded == null && external == null) return null;
            using var doc = JsonDocument.Parse((embedded ?? external)!);
            var desktop = doc.RootElement.GetProperty("installed");
            var id = desktop.GetProperty("client_id").GetString();
            var secret = desktop.GetProperty("client_secret").GetString();
            if (id?.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal) != true ||
                string.IsNullOrWhiteSpace(secret)) return null;
            return new ClientSecrets { ClientId = id, ClientSecret = secret };
        }
        catch (Exception) { return null; }
    }

    internal static void Save(CloudAccount account)
    {
        byte[] bytes = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(account), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(Session + ".tmp", bytes);
        File.Move(Session + ".tmp", Session, true);
    }

    internal static CloudAccount? Load()
    {
        if (!File.Exists(Session)) return null;
        var data = ProtectedData.Unprotect(File.ReadAllBytes(Session), null, DataProtectionScope.CurrentUser);
        var account = JsonSerializer.Deserialize<CloudAccount>(data);
        return account?.Client == Config()?.ClientId ? account : null;
    }

    internal static void Forget() => File.Delete(Session);

    internal static PkceGoogleAuthorizationCodeFlow Flow(ClientSecrets config) => new(
        new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = config, Scopes = ["openid", "email", DriveScope],
            Prompt = "select_account consent"
        });

    internal static async Task<(CloudAccount, UserCredential)> Connect(CancellationToken ct)
    {
        var config = Config() ?? throw new InvalidOperationException();
        var flow = Flow(config);
        var receiver = new LocalServerCodeReceiver(
            "<html><title>Ruznegar Cloud</title><body>Return to Ruznegar Cloud to finish signing in. You may close this tab.</body></html>");
        string redirect = receiver.RedirectUri;
        var request = flow.CreateAuthorizationCodeRequest(redirect, out string verifier);
        string state = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        request.State = state;
        var reply = await receiver.ReceiveCodeAsync(request, ct);
        if (state != reply.State || string.IsNullOrEmpty(reply.Code) || !string.IsNullOrEmpty(reply.Error))
            throw new OperationCanceledException();
        var token = await flow.ExchangeCodeForTokenAsync("user", reply.Code, verifier, redirect, ct);
        if (string.IsNullOrWhiteSpace(token.RefreshToken) ||
            token.Scope?.Split(' ').Contains(DriveScope) != true)
            throw new UnauthorizedAccessException();
        using var get = new HttpRequestMessage(HttpMethod.Get, "https://openidconnect.googleapis.com/v1/userinfo");
        get.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var response = await Http.SendAsync(get, ct);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        var user = doc.RootElement;
        string? sub = user.GetProperty("sub").GetString(), email = user.GetProperty("email").GetString();
        if (string.IsNullOrWhiteSpace(sub) || string.IsNullOrWhiteSpace(email) ||
            !user.GetProperty("email_verified").GetBoolean()) throw new UnauthorizedAccessException();
        return (new(sub, email, token.RefreshToken, config.ClientId), new UserCredential(flow, "user", token));
    }

    internal static UserCredential Restore(CloudAccount account) =>
        new(Flow(Config()!), "user", new TokenResponse { RefreshToken = account.Refresh });
}
