# FocusTrace · 专注实录

[简体中文](README.md) · [Privacy](PRIVACY.md#english) · [MPL-2.0](LICENSE)

You set a 50-minute timer to write a paper. Eight minutes go to messages and another seven to a break. FocusTrace puts those interruptions on a timeline so you can see when you switched away from writing. For reading on paper or sketching, log focus time manually.

FocusTrace is a personal **Windows x64** desktop app with English and Chinese interfaces. It works locally without an account. All screenshots use simulated data.

![Today with focused time, four activity states and the activity timeline](docs/images/focustrace-today.png)

## First session

1. Extract the complete app package to a private, writable folder and open `FocusTrace.exe`. If you downloaded the source, follow the build instructions below.
2. Open **Settings → Work profiles**. For architectural research, select both **Research** and **Design & architecture** to recognize Zotero, Rhino and Photoshop as work apps.
3. **Automatic tracking is off by default.** Add any private apps to the exclusion list under **Privacy & data**. Go to **Today** and select **Start tracking**. Work in another app for a while, then select a block on the timeline to review the app and the reason for its classification.
4. Closing the window leaves FocusTrace running in the system tray. Use **Pause tracking** to stop collection or **Quit** to exit. The app remembers your tracking preference.

## Reading the numbers

| Feature | What it tells you |
| --- | --- |
| Today | Focused time is the sum of deep and quiet focus. Distractions and time away appear separately. These are estimates. Reading a still page may look like time away. |
| Log offline focus | Start a log when reading or taking notes by hand. Finish to save a session of at least 10 seconds. It works with tracking paused. Overlapping time counts once. |
| Focus timer | Set a task and a duration, even with tracking paused. The distraction-free percentage subtracts distractions from automatically tracked time. Time away can still count toward that percentage. |
| Insights and Planner | Review daily app usage and weekly, monthly or yearly trends. Drag on the calendar to schedule work and set up recurring plans. |

### Give an app the right context

Combine Research, Design & architecture, Development, Writing and Office. Choose **General** to clear the specialties, or **My rules only** to turn off built-in classifications. Activity in unmatched windows still contributes to the estimate.

In **Focus rules**, search by executable name or window title, or start with a recent window. For example, classify “course replay” as work and “game livestream” as a distraction in the same browser. Changing rules updates how retained history is classified while preserving the original samples.

![Work profiles with multiple selections and example apps](docs/images/focustrace-profiles.png)

### Appearance and audio

Choose Mint, Sand, Pine or Midnight in **Settings → Theme & sound**. Audio is off by default. No music is bundled. Loop a local track or play a folder in filename order. Preview for 15 seconds, adjust the volume or skip tracks. Playback stops with the timer. MP3, WAV, M4A and FLAC support depends on your Windows codecs.

![Theme previews and local audio settings](docs/images/focustrace-sound.png)

## Local data

- Tracking saves app names, window titles, input counts, visual change metrics and available media information. **Titles can include filenames, web page titles and email subjects.** FocusTrace saves no screenshots, keystroke contents or pointer coordinates.
- The default data folder is `本地数据/` beside `FocusTrace.exe`. The database is unencrypted. By default, history is kept indefinitely. Enable a retention period for automatic samples in **Privacy & data** if desired. Daily CSV files go to `本地数据/导出/`.
- Before updating, quit from the tray and back up the entire data folder. The app does not automatically import history from older versions. Exclude personal data, exports and logs before sharing a build or committing code. See [Privacy](PRIVACY.md#english).

## Build from source

Use Windows 10 version 2004 (build 19041) or newer on x64 with the .NET 8 SDK. The first restore may require NuGet access. The solution and project names still use `FocusLedger`. Run these commands in PowerShell from the repository root containing `FocusLedger.sln`.

```powershell
dotnet build .\FocusLedger.sln -c Release
dotnet test .\FocusLedger.sln -c Release --no-build
dotnet run --project .\src\FocusLedger.App\FocusLedger.App.csproj -c Release --no-build
```

## Package a Windows build for sharing

Quit the app from the tray. In a clean source checkout, run the following command to produce a self-contained Windows x64 build.

```powershell
.\tools\dev.ps1 publish
```

The script creates `dist/FocusTrace-win-x64/` and appends a timestamp to the new folder name if needed. **Package only the new folder printed by this command.** Keep all of its runtime files together. The parent `dist/` folder can contain older builds and private data.

- Check the new folder and archive contents for personal data before sharing. Exclude `本地数据/`, databases, settings, exports, logs and personal audio. The build can copy WAV and MP3 files from `src/FocusLedger.App/Audio/` even when Git ignores them.
- To test the build, copy the entire new folder to another private location and run `FocusTrace.exe` there. The app stores data next to the executable. Keep the original output unused for distribution.
- Review staged files before committing source. See [Security](SECURITY.md#english) for private reporting guidance. Source code is licensed under the [Mozilla Public License 2.0](LICENSE).
