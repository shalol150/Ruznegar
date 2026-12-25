<p align="center">
  <a href="https://ruznegar.vercel.app/"><img src="https://raw.githubusercontent.com/shalol150/Ruznegar/main/Ruznegar/Assets/Ruznegar.png" width="108" height="108" alt="Ruznegar website"></a>
</p>
<h1 align="center"><a href="https://ruznegar.vercel.app/">Ruznegar · روزنگار</a></h1>

## About

A Persian and Gregorian planner for Windows and Android. Start with a local calendar, or connect Google Drive to sync a separate calendar across your devices.

[Website](https://ruznegar.vercel.app/) · [فارسی](https://ruznegar.vercel.app/fa/) · [GitHub Release](https://github.com/shalol150/Ruznegar/releases/latest) · [Privacy](https://ruznegar.vercel.app/privacy/)

## Downloads

| Platform | Version | Download |
| --- | --- | --- |
| Windows 10 (2004+) and 11, x64 | 1.8.1 | [Windows installer · EXE](https://github.com/shalol150/Ruznegar/releases/download/v1.8.1/Ruznegar-Google-Setup-1.8.1-x64.exe) |
| Android 8.0 and later | 1.3.1 | [Android app · APK](https://github.com/shalol150/Ruznegar/releases/download/v1.8.1/Ruznegar-1.3.1.apk) |

[SHA-256 checksums](https://github.com/shalol150/Ruznegar/releases/download/v1.8.1/SHA256SUMS.txt) · [Windows update signature](https://github.com/shalol150/Ruznegar/releases/download/v1.8.1/Ruznegar-Google-Setup-1.8.1-x64.exe.sig)

## Updating Ruznegar

Install this release once over your previous GitHub version. On Windows, exit Ruznegar Cloud from the tray and use the same installation directory. On Android, open the APK and choose **Update**. Keep the existing app installed to preserve local plans.

For future releases, open **Settings → App updates → Check for updates**. The check runs only when you request it. It skips drafts and prereleases and compares each platform's version separately.

- **Windows** — Choose **Update and restart** to download the installer. Ruznegar verifies the file hash and a detached release signature before launching setup. Windows may show a publisher warning because the installer has no Authenticode certificate.
- **Android** — Choose **Update**, allow installation from Ruznegar if Android requests it, and confirm the system prompt. The app checks the package, version code, SHA-256 and signing certificate. The separate Play bundle uses Google Play for updates.

## Daily tasks

- Choose **No time** for a task, batch or repeat without a clock or reminder. Midnight remains a valid scheduled time.
- Use the arrows beside a task to move it up or down for that date only. Windows also supports dragging a task onto another card in the daily list. Reordering keeps times and reminders unchanged.
- Select tasks with **Copy** and paste independent, unchecked copies on one or more dates. Use the trash icon to select specific tasks or all tasks for deletion. Confirming this action skips only that date for weekly tasks.
- With **Custom suffixes**, enter one suffix per task, separated by commas or new lines. For example, `Edit_` with `A, B, C` creates `Edit_A`, `Edit_B` and `Edit_C`.
- Iranian month names use Vazirmatn. Fixed holidays and Fridays repeat annually. The bundled calendar includes lunar holidays for 1404–1406. Select a date and open **Settings** to mark a special closure or choose a holiday color.

## Consecutive days

Choose a start date and optionally a time when adding a task, enable **Repeat for consecutive days**, and enter the number of days including the first day. A three-day plan starting on Monday ends on Wednesday. Each day has its own checkmark, reminders, and editable task. Use **Create a batch** as well to repeat several time slots each day. The limit is 366 days and 1,000 tasks per save.

![Ruznegar planner](docs/feature.jpg)

## Projects

| Directory | What it contains |
| --- | --- |
| [Ruznegar](Ruznegar/) | C# and WinUI 3 desktop app with a movable mini panel, reminders and dual calendars |
| [Checks](Checks/) | Windows planner regression tests |
| [Android](Android/) | Native Kotlin and Jetpack Compose app with English and Persian UI, offline storage and a widget |
| [Website](Website/) | Bilingual static site, interactive planner preview and SHA-256-linked VirusTotal report |
| [tools](tools/) | Windows icon, installer and cloud edition build scripts |

## Android

Open [Android](Android/) in Android Studio with SDK 36 and JDK 17. From that folder run `.\gradlew.bat testDebugUnitTest assembleDebug`. English is the default. Choose **Settings → Language → فارسی** to use the Persian interface.

<p><img src="docs/tasks.png" width="235" alt="Daily tasks in English"> <img src="docs/report.png" width="235" alt="Monthly report in Persian"> <img src="docs/settings.png" width="235" alt="Language and calendar settings"></p>

## Local development and sync

### Publishing an update

Keep versions in the form `major.minor.patch`. Raise the Android version code as well. For the GitHub APK run `Android/tools/Release.ps1` on the signing machine. The script builds the Play AAB separately, then builds the APK using `-PgithubApk=true`. The Play build omits the APK installer and its permission.

For Windows, run `tools/Build-Installer.ps1 -GoogleEdition` with PowerShell 7. The release machine also creates a detached ECDSA signature using its protected local key. Publish the installer and its matching `.exe.sig` together. The public verification key is pinned in `Ruznegar/Core/GitHubUpdates.cs`. Never publish a private key. A fork needs its own repository, keys and pinned verifier.

Attach the platform files to a stable GitHub release using the same naming pattern as the table above. GitHub supplies a SHA-256 digest for each uploaded asset. Publish `SHA256SUMS.txt` for manual verification. A release for a single platform leaves the other platform on its previous version.

### Cloud configuration

Offline builds need no Google credentials. For your own cloud build, use your own Google Cloud project. Enable the Drive API, configure OAuth and register the desktop client and Android package/signing certificate in the same project. Use your own desktop configuration locally as `google-desktop.json` and change the project ID check in `tools/Build-Cloud.ps1` for your fork. Never commit credentials, private signing keys, personal calendars or build outputs.

Google sync uses the private Drive application folder with `drive.appdata`. The Windows operating instructions below apply to the desktop app.

## Today's mini panel

Select **Mini panel** in the toolbar or right-click the tray icon and choose **Open mini panel**. Drag the header to move it. Use the pin to keep it above other windows. Click a task to mark it complete or undo completion. **Open calendar** takes you to today.

The panel follows the calendar's appearance and always shows today's tasks, including weekly occurrences. It stays visible when you send the calendar to the tray. It remembers its location and pin setting. If you quit with the panel open, it returns at the next launch. Close it with **×** to keep it hidden.

## Reminders and startup

- In **Add plan** or **Edit plan**, choose any combination of **Notification**, **Pop-up** and **Bell sound** under **Remind me at start**. Leave all three unchecked for a silent plan with no alerts. **Test** previews the currently selected options. Changes to a weekly plan apply to the series.
- The toolbar bell opens global controls. Switching a channel off here mutes it across all plans without changing each plan's selections. Choose any of the four corners under **Desktop pop-up position**. **Test reminder** previews the location before saving. Pop-ups last 15 seconds and previews last 5 seconds. Windows controls the native notification banner position.
- The app plays its own short chime only when **Bell sound** is enabled. Native banners are silent to avoid duplicate sounds. Existing plans retain their visual reminder settings. Reminders use local time, skip completed plans and check the previous ten minutes on startup.
- By default, closing the window leaves Ruznegar in the system tray. Click the tray icon or launch the app again to reopen the calendar. To stop reminders and fully close the app, right-click the tray icon and select **Exit**, or select **Exit app** in the bell dialog.
- The installer offers **Start Ruznegar in the system tray when I sign in**. Change this later using **Start with Windows** in the bell dialog. The setting is per Windows user. If you move the portable EXE, switch startup off and on again from its new location.

## Planning

Select **Add plan → Create a batch**, enter a base title and set the date and optional first time. Choose **Interval** for equal gaps in minutes, or **Custom times** for separate 24-hour times. Each numbered plan can be completed and edited independently. If you choose **Repeat weekly**, each new plan repeats on its own.

Open **Dashboard → Monthly report** to choose an Iranian or Gregorian month and year. The report counts checkmarks on the scheduled dates, including each weekly occurrence. Titles with trailing numbers share a group. Turn **Include individual tasks** off for just the summary. Save a PDF using the Windows WebView2 runtime, a UTF-8 CSV for spreadsheets, or a standalone HTML file. Exports are local and include only the current calendar.

The calendar starts empty. On upgrade, Ruznegar removes records marked as examples and detaches the three retired built-in images, including pictures chosen from the old preset gallery. It preserves edited plans, imported images, custom icons and captions.

The dark and light themes use translucent panels, soft lighting and Windows acrylic blur. If blur is unavailable, the panels use a solid tint.

- Select a date, then **Add plan**. Choose a category, schedule a time, enter a project name, or mark the plan as a deadline. Click a plan title to edit it. Use its circle to mark it complete.
- **Repeat weekly** repeats on the same weekday starting from the plan date. Completing a routine applies to one date. Editing a routine, deleting it in the editor or dragging it to a different date affects its whole series. The daily trash button only removes the selected occurrence.
- Drag a plan from the right panel onto a date to keep its time. In Week or Day view, drop a plan on another hour to keep its minutes and change its hour. Use the edit dialog to choose an exact minute.
- **Choose application** attaches a Windows executable. Click its play button in the right panel when ready. Launching is always manual.
- **Dashboard** shows this Saturday–Friday week's completed occurrences, today's plans, open deadlines and project totals. Each weekly series counts once toward project progress, based on its next occurrence including today.
- Search by title, project, category, cover caption or date. Try `1405-09-27` and `2026-12-18` for the same date. Dual and Iranian modes follow Jalali months. Global mode follows Gregorian months.
- Use the picture button to change the selected date's photo, caption and icon. The top gear controls theme, accent and background.
- In **Settings → Background**, select a gradient or solid color to preview it on the calendar. **Save** keeps it and **Cancel** restores the previous background. **Choose photo** imports an image. Switching to a color keeps that photo available under **My photo**.

## Local files

Ruznegar works offline. It stores the release database in `%LOCALAPPDATA%\Ruznegar\planner.db` and copies imported photos into that directory. Removing a cover detaches the photo and leaves the local copy in place. To back up your planner, close the app and copy the entire data directory. Debug builds use a separate `development.db`. There is no Google Calendar connection.

## Development

The solution uses C#, WinUI 3, XAML, CommunityToolkit.Mvvm, EF Core and SQLite. The calendar rules and database-backed view model are in `Ruznegar/Core`. The native window handles rendering, dialogs, drag and drop, notifications and application launching.

Use a Windows x64 machine with the .NET 9 SDK. Run these commands from the project folder. Exit the release app from the tray before republishing.

```powershell
dotnet restore Ruznegar.sln
dotnet build Ruznegar.sln --no-restore -c Release
dotnet run --project Checks -c Release --no-build
dotnet publish Ruznegar -c Release --no-restore -o Release
dotnet publish Ruznegar -c Release --no-restore -p:PublishSingleFile=true -o .local/portable
Copy-Item -LiteralPath .local/portable/Ruznegar.exe -Destination .\Ruznegar.exe
```

The application icon is checked into `Ruznegar/Assets`. To regenerate the ten Windows icon sizes and the matching title-bar PNG, run `.\tools\New-RuznegarIcon.ps1` on Windows before publishing.

To rebuild the installer, install Inno Setup 6, run `dotnet restore Ruznegar.sln`, then run `.\tools\Build-Installer.ps1`. The script runs the checks and packages a fresh self-contained release under `Installer`. For a file-only check, run the installer with `/EXTRACTONLY=1 /DIR="C:\path\to\an\empty\folder"` to skip registration and shortcuts.

The checks use a temporary SQLite database. They cover dual dates, leap years, grid bounds, recurrence, reminder deduplication, photo replacement, clean startup, upgrades from demo data and persistence.
