using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Responses;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Ruznegar;

public sealed partial class MainWindow
{
    readonly CancellationTokenSource cloudLifetime = new();
    CloudAccount? account;
    CloudDrive? cloud;
    bool syncing, accountDialog, connecting, reconnect;
    DateTime nextSync = DateTime.MaxValue;
    string syncMessage = "";
    string LastSyncFile => Path.Combine(App.ProfileFolder, "last-sync.txt");

    void InitializeCloud()
    {
        Title = "Ruznegar Cloud";
        AppBrand.Text = "Ruznegar Cloud";
        AccountButton.Visibility = Visibility.Visible;
        AccountButton.Click += (_, _) => AccountMenu();
        try
        {
            if (GoogleLogin.Load() is CloudAccount saved)
                SwitchAccount(saved, GoogleLogin.Restore(saved), true);
        }
        catch (Exception) { syncMessage = "Could not restore this session. Please sign in again."; }
    }

    void StartCloud(bool background)
    {
        UpdateAccount();
        if (!background && account == null && !File.Exists(Path.Combine(App.Folder, "welcome-seen")))
            DispatcherQueue.TryEnqueue(AccountMenu);
    }

    void SwitchAccount(CloudAccount? next, UserCredential? credential, bool startup = false)
    {
        copiedPlans = [];
        string folder = next?.DirectoryPath ?? App.Folder;
        Directory.CreateDirectory(folder);
        var replacement = new PlannerViewModel(Path.Combine(folder, next == null ? "guest.db" : "planner.db"));
        try
        {
            if (next != null)
            {
                string key = Path.Combine(folder, "device.txt");
                if (!File.Exists(key)) File.WriteAllText(key, Guid.NewGuid().ToString("N"));
                replacement.Device = Guid.ParseExact(File.ReadAllText(key), "N").ToString("N");
                if (!startup) GoogleLogin.Save(next);
            }
            else GoogleLogin.Forget();
        }
        catch { replacement.Dispose(); throw; }
        miniWindow?.Close();
        ClosePopups();
        Search.Text = "";
        Search.ItemsSource = null;
        Notice.IsOpen = false;
        vm.PropertyChanged -= RefreshPlanner;
        vm.Dispose();
        vm = replacement;
        account = next;
        App.ProfileFolder = folder;
        miniState = LoadMiniState();
        cloud = credential == null ? null : new CloudDrive(new DriveFiles(credential, DriveFiles.Client), folder);
        reconnect = false;
        syncMessage = "";
        nextSync = account == null ? DateTime.MaxValue : DateTime.UtcNow;
        if (startup) return;
        vm.PropertyChanged += RefreshPlanner;
        Root.DataContext = vm;
        Mode.SelectedIndex = (int)vm.Options.Mode;
        appearance = null;
        Render();
        UpdateAccount();
        if (miniState.Open) ShowMiniPanel(false);
    }

    void UpdateAccount()
    {
        string name = account == null ? "Sign in with Google" : account.Email;
        string status = syncing ? "Syncing…" : syncMessage;
        AccountIcon.Glyph = account == null ? "\uE77B" : syncing ? "\uE895" : status.Length > 0 ? "\uE7BA" : "\uE753";
        AccountIcon.Foreground = account == null ? TextColor : status.Length > 0 && !syncing ? Gold : Accent;
        AccountButton.Background = account == null ? Tile : SelectedFill;
        ToolTipService.SetToolTip(AccountButton, name + (status.Length == 0 ? "" : "\n" + status));
    }

    void ScheduleSync()
    {
        if (account == null || reconnect) return;
        var soon = DateTime.UtcNow.AddSeconds(5);
        if (nextSync > soon) nextSync = soon;
    }

    bool CanSync() => !exiting && !accountDialog && !connecting &&
        (Root.XamlRoot == null || !VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot)
            .Any(p => p.IsOpen && p.Child is not ToolTip));

    void CloudTick()
    {
        if (cloud != null && !syncing && DateTime.UtcNow >= nextSync && CanSync()) _ = SyncNow();
    }

    async Task SyncNow(bool manual = false)
    {
        if (cloud == null || syncing || exiting) return;
        syncing = true;
        nextSync = DateTime.UtcNow.AddMinutes(2);
        UpdateAccount();
        try
        {
            await cloud.Sync(vm, CanSync, cloudLifetime.Token);
            Mode.SelectedIndex = (int)vm.Options.Mode;
            File.WriteAllText(LastSyncFile, DateTime.UtcNow.ToString("O"));
            reconnect = false;
            syncMessage = "";
            if (manual) Inform("Synced with your private Google Drive folder.");
        }
        catch (OperationCanceledException) when (!exiting)
        {
            nextSync = DateTime.UtcNow.AddSeconds(10);
            syncMessage = "Sync paused. Retrying shortly.";
        }
        catch (Exception e)
        {
            reconnect = e is TokenResponseException or HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized };
            if (reconnect) nextSync = DateTime.MaxValue;
            syncMessage = reconnect ? "Google access expired. Sign out and sign in again."
                : e is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden }
                    ? "Drive access denied. Check Drive API and permissions."
                    : "Sync unavailable. Your changes are saved on this PC. Will retry.";
            if (!exiting && (manual || reconnect)) Inform(syncMessage);
        }
        finally
        {
            syncing = false;
            if (!exiting) UpdateAccount();
        }
    }

    async Task ConnectGoogle()
    {
        connecting = true;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cloudLifetime.Token);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        var pending = Dialog("Sign in with Google", Label("Finish signing in in your browser.", 14, TextColor), "");
        pending.CloseButtonText = "Cancel";
        pending.Closing += (_, _) => timeout.Cancel();
        var wait = pending.ShowAsync();
        try
        {
            var (user, token) = await GoogleLogin.Connect(timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            SwitchAccount(user, token);
            Inform("Signed in as " + user.Email + ". Syncing your calendar…");
        }
        catch (OperationCanceledException) { if (!exiting) Inform("Sign-in canceled or timed out. Guest data is unchanged."); }
        catch (UnauthorizedAccessException) { Inform("Allow Ruznegar to store its own data in Google Drive, then retry."); }
        catch (Exception) { if (!exiting) Inform("Could not sign in. Check your connection and Google desktop app settings."); }
        finally
        {
            connecting = false;
            if (!exiting) pending.Hide();
        }
        await wait;
    }

    async void AccountMenu()
    {
        if (accountDialog || connecting || exiting) return;
        accountDialog = true;
        try
        {
            var body = new StackPanel { Width = 370, Spacing = 13 };
            void Note(string message)
            {
                var text = Label(message, 14, Muted);
                text.TextWrapping = TextWrapping.Wrap;
                body.Children.Add(text);
            }
            var badge = Row(12);
            badge.Children.Add(new Border { Background = SelectedFill, CornerRadius = new(23), Width = 46, Height = 46,
                Child = Symbol(account == null ? "\uE77B" : "\uE753", 21, Accent) });
            badge.Children.Add(Label(account == null ? "Ruznegar Cloud" : "Google Drive", 19, TextColor, true));
            body.Children.Add(badge);
            if (account == null)
            {
                bool configured = GoogleLogin.Config() != null;
                Note("Sync your plans, progress, reminder choices, colors and photos across your PCs. Each Google account has its own calendar.");
                Note("Only this app’s private folder in your Drive is used. Guest plans stay on this PC and are kept separate.");
                if (!configured)
                {
                    Note("Developer preview · Google sign-in needs a desktop client. Place google-desktop.json beside the app and reopen this menu.");
                    var link = new HyperlinkButton { Content = "Google Cloud setup", NavigateUri =
                        new Uri("https://console.cloud.google.com/auth/clients") };
                    body.Children.Add(link);
                }
                if (syncMessage.Length != 0) Note(syncMessage);
                var dialog = Dialog("Your calendar", body, "Sign in with Google");
                dialog.IsPrimaryButtonEnabled = configured;
                dialog.CloseButtonText = "Continue as guest";
                var choice = await dialog.ShowAsync();
                File.WriteAllText(Path.Combine(App.Folder, "welcome-seen"), "1");
                if (choice == ContentDialogResult.Primary) await ConnectGoogle();
            }
            else
            {
                Note(account.Email);
                string last = File.Exists(LastSyncFile) && DateTime.TryParse(File.ReadAllText(LastSyncFile), out var stamp)
                    ? stamp.ToLocalTime().ToString("g") : "No completed sync yet";
                Note(syncing ? "Syncing…" : "Last sync · " + last);
                if (syncMessage.Length > 0) Note(syncMessage);
                Note("Changes sync automatically. When two PCs edit the same task, the latest edit wins. Linked apps and desktop positions stay on this PC.");
                Note("Signing out returns to guest mode. This account’s offline calendar stays in your Windows profile.");
                var dialog = Dialog("Account & sync", body, "Sync now");
                dialog.SecondaryButtonText = "Sign out";
                dialog.IsPrimaryButtonEnabled = !syncing && !reconnect;
                dialog.IsSecondaryButtonEnabled = !syncing;
                dialog.CloseButtonText = "Close";
                var choice = await dialog.ShowAsync();
                if (choice == ContentDialogResult.Secondary) SwitchAccount(null, null);
                if (choice == ContentDialogResult.Primary)
                {
                    accountDialog = false;
                    await SyncNow(true);
                }
            }
        }
        catch (Exception) { if (!exiting) Inform("Could not update the account. Please try again."); }
        finally { accountDialog = false; }
    }
}
