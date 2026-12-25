# DropFetch

**Native Windows Media Downloader & Clip Studio**

DropFetch is a lightweight, dark-themed native Windows desktop application built with WinForms and zero NuGet dependencies. It wraps `yt-dlp` and `FFmpeg` in a fast, self-contained GUI with 1-click engine setup, concurrent download queues, smart presets (including Discord <10 MB auto-compression), clipboard detection, and an offline local clip studio.

## Features

- **Multi-Platform Media Downloads:** Supports YouTube (videos, Shorts, playlists), TikTok, X / Twitter, Twitch, Instagram, Reddit, SoundCloud, Kick, and generic `yt-dlp` URLs.
- **1-Click Engine Setup:** Automatically downloads and updates `yt-dlp` and `FFmpeg` into `%LOCALAPPDATA%\DropFetch\bin` from the **Settings** tab — no manual PATH configuration required.
- **Smart Presets:** Quick presets for Best/4K MP4, 1080p MP4, MP3 320k, WAV, M4A, Discord <10 MB (calculated video bitrate targeting Discord's file limit), and GIF export.
- **Power Options:** Timestamp trimming (`--download-sections`), SponsorBlock removal, browser cookie import (Chrome, Edge, Brave, Firefox), embedded subtitles, chapter splitting, playlist range selection, and MB/s speed limits.
- **Queue & Desktop Workflow:** 1–4 concurrent downloads, live progress/speed/ETA tracking, platform subfolder auto-sorting, clipboard auto-detect banner, optional copy-file-to-clipboard on completion, and minimize-to-tray notifications.
- **Local Clip Studio:** Offline FFmpeg tools for existing local files — Discord <10 MB re-encode, lossless trim, MP3/WAV audio extraction, MP4 conversion, and GIF generation.
- **Download History:** Persistent local history with instant search, platform filters, file reveal, and one-click re-download.

## 1-Click Engine Setup

1. Launch `DropFetch.exe`.
2. Open the **Settings** tab in the left sidebar.
3. Click **Install / Update yt-dlp** and **Install FFmpeg** in the **Media Engine Manager** card.
4. Watch live download progress until both badges turn green (**Engine Ready**).

DropFetch stores engines locally under `%LOCALAPPDATA%\DropFetch\bin` and also detects existing `yt-dlp` or `ffmpeg` installations already available on your system `PATH`.

## Architecture

```text
DropFetch/
├── src/
│   ├── Program.cs                  # DPI-aware [STAThread] entry point
│   ├── Core/
│   │   ├── Models.cs               # Domain models, enums, settings, metadata
│   │   ├── PlatformDetector.cs     # URL validation, 9 platforms, timestamps, batch parsing
│   │   ├── YtDlpArgBuilder.cs      # Safe argument quoting, yt-dlp & FFmpeg CLI builders
│   │   ├── JsonHelper.cs           # Zero-dependency JSON parser & serializer
│   │   └── PresetCatalog.cs        # Built-in download presets
│   ├── Services/
│   │   ├── SettingsStore.cs        # JSON settings & history persistence
│   │   ├── EngineManager.cs        # yt-dlp / FFmpeg inspection & 1-click installer
│   │   ├── MetadataService.cs      # Async yt-dlp metadata & thumbnail fetcher
│   │   ├── OutputParser.cs         # Real-time yt-dlp / FFmpeg stdout & error parser
│   │   ├── DownloadQueueManager.cs # Concurrent download scheduler & process runner
│   │   ├── LocalMediaService.cs    # Offline FFmpeg clip processing service
│   │   └── ClipboardWatcher.cs     # Native Win32 WM_CLIPBOARDUPDATE listener
│   └── UI/
│       ├── Theme.cs                # Dark palette, fonts, Win32 dark title bar
│       ├── CustomControls.cs       # Rounded cards, accent buttons, progress bar, toggles
│       ├── MainForm.cs             # Sidebar shell, tray icon, clipboard banner
│       ├── DownloadView.cs         # URL preview, presets, advanced options
│       ├── QueueView.cs            # Live queue monitor & job controls
│       ├── LocalToolsView.cs       # Local Clip Studio UI
│       ├── HistoryView.cs          # Searchable history browser
│       └── SettingsView.cs         # Engine Manager & application settings UI
├── tests/
│   └── DropFetchTests.cs           # Automated unit & headless UI smoke test runner
├── build.ps1                       # Zero-SDK native Windows build via csc.exe
├── test.ps1                        # Compile & run automated test suite
├── DropFetch.csproj                # .NET 8.0-windows SDK project file
└── .github/workflows/ci.yml        # GitHub Actions Windows CI workflow
```

## Build & Test

DropFetch compiles cleanly with both the **built-in Windows C# 5.0 compiler** (`.NET Framework 4.x`, no SDK install needed) and the **.NET 8 SDK**.

### Build Standalone `.exe` (Built-in Windows `csc.exe`)

```powershell
.\build.ps1
```

Outputs `dist\DropFetch.exe`.

### Run Automated Tests

```powershell
.\test.ps1
```

Compiles and executes `dist\test\DropFetchTests.exe`, covering URL/platform detection, CLI argument building, JSON roundtrip/error handling, presets, settings/history persistence, output parsing, metadata parsing, local tool paths, and headless `MainForm(false)` UI smoke testing.

### Build with .NET 8 SDK

```powershell
dotnet build DropFetch.csproj -c Release
```

## License

Licensed under the [MIT License](LICENSE).
