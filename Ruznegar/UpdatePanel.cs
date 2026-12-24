using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Diagnostics;
using System.Net;

namespace Ruznegar;

public sealed partial class MainWindow
{
    void AddUpdates(StackPanel panel, ContentDialog dialog)
    {
#if GOOGLE_EDITION
        const bool cloudEdition = true;
#else
        const bool cloudEdition = false;
#endif
        var current = typeof(MainWindow).Assembly.GetName().Version!;
        var box = new StackPanel { Background = Tile, CornerRadius = new(16), Padding = new(14), Spacing = 8 };
        var header = new Grid();
        Columns(header, -1, 0);
        Place(header, Label("App updates", 15, TextColor, true));
        Place(header, Label("v" + current.ToString(3), 13, Muted), 1);
        box.Children.Add(header);
        var status = Label("Get the latest stable release from GitHub.", 13, Muted);
        status.TextWrapping = TextWrapping.Wrap;
        box.Children.Add(status);
        var bar = new ProgressBar { Visibility = Visibility.Collapsed, Maximum = 100 };
        box.Children.Add(bar);
        var button = new Button { Content = "Check for updates", CornerRadius = new(12),
            HorizontalAlignment = HorizontalAlignment.Stretch };
        box.Children.Add(button);
        panel.Children.Add(box);
        WindowsUpdate? pending = null;
        CancellationTokenSource? active = null;
        bool closed = false;
        dialog.Closing += (_, _) => { closed = true; active?.Cancel(); };
        button.Click += async (_, _) =>
        {
            if (closed || active != null) return;
            button.IsEnabled = false;
            status.Foreground = Muted;
            bar.Visibility = Visibility.Visible;
            bar.IsIndeterminate = true;
            using var cancel = new CancellationTokenSource(TimeSpan.FromMinutes(pending == null ? 1 : 10));
            active = cancel;
            try
            {
                if (pending == null)
                {
                    status.Text = "Checking GitHub…";
                    var candidate = await GitHubUpdates.Latest(cloudEdition, cancel.Token);
                    if (closed || exiting) return;
                    if (candidate.Version <= current)
                        status.Text = "You’re up to date.";
                    else if (candidate.Signature == null)
                        status.Text = "A newer version is available but its update signature is missing. Try again later.";
                    else if (!string.Equals(Path.GetFileName(Environment.ProcessPath), "Ruznegar.exe", StringComparison.OrdinalIgnoreCase)
                        || !File.Exists(Path.Combine(AppContext.BaseDirectory, "Ruznegar.dll")))
                        status.Text = "This is a portable copy. Use the installed edition for in-place updates.";
                    else
                    {
                        pending = candidate;
                        status.Text = $"Version {candidate.Version} · {candidate.Size / 1e6:F1} MB. Ruznegar will close and restart. Save any appearance changes first.";
                        button.Content = "Update and restart";
                    }
                    return;
                }
#if GOOGLE_EDITION
                if (syncing || connecting) { status.Text = "Wait for Google sync to finish, then try again."; return; }
#endif
                status.Text = "Downloading and verifying the update…";
                var progress = new Progress<int>(value =>
                {
                    if (closed || exiting || active != cancel) return;
                    bar.IsIndeterminate = false;
                    bar.Value = value;
                });
                string folder = Path.Combine(App.Folder, "Updates");
                var file = await GitHubUpdates.Download(pending, folder, progress, cancel.Token);
                if (closed || exiting || cancel.IsCancellationRequested) { File.Delete(file); return; }
                // Keep Windows' normal Internet download checks when launching the signed update.
                File.WriteAllText(file + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
                var setup = new ProcessStartInfo(file) { UseShellExecute = true, WorkingDirectory = folder };
                setup.ArgumentList.Add("/SILENT");
                setup.ArgumentList.Add("/NORESTART");
                setup.ArgumentList.Add("/UPDATE=1");
                setup.ArgumentList.Add("/DIR=" + AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
                using var process = Process.Start(setup) ?? throw new IOException("Setup did not start.");
                dialog.Hide();
                Quit();
            }
            catch (Exception ex)
            {
                if (closed || exiting) return;
                pending = null;
                button.Content = "Check for updates";
                status.Foreground = Gold;
                status.Text = ex switch
                {
                    FileNotFoundException => "No compatible release was found for this edition.",
                    InvalidDataException or System.Security.Cryptography.CryptographicException => "Verification failed. Nothing was installed.",
                    OperationCanceledException => "The update timed out. Try again.",
                    HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests } =>
                        "GitHub temporarily limited requests. Try again later.",
                    System.ComponentModel.Win32Exception => "Setup was canceled or could not start.",
                    _ => "Could not update. Check your connection and disk space, then try again."
                };
            }
            finally
            {
                active = null;
                if (!closed && !exiting) { button.IsEnabled = true; bar.Visibility = Visibility.Collapsed; }
            }
        };
    }
}
