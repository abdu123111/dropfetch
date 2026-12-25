# DropFetch v1.1.0

**Native Windows Media Downloader & Clip Studio**

DropFetch is a lightweight, dark-themed native Windows desktop application built with WinForms and zero NuGet dependencies. It wraps `yt-dlp` and `FFmpeg` in a fast, self-contained GUI featuring 1-click engine setup, concurrent download queues with pause/resume and auto-retry, smart presets (including Discord 20 MB smart compression with selectable 20/50/100/10 MB targets and GPU hardware encoding), clipboard detection, Copy CLI export, and an offline local clip studio.

## Download for Windows

**[Download DropFetch.exe](https://github.com/abdu123111/dropfetch/releases/latest/download/DropFetch.exe)**

Run `DropFetch.exe`, then open **Settings** and click **Install All Missing** to install both media engines in one click. On the [Releases page](https://github.com/abdu123111/dropfetch/releases/latest), choose `DropFetch.exe` under **Assets**. GitHub's **Source code (zip)** and **Code -> Download ZIP** downloads contain the project files.

## What's New in v1.1.0

- **Discord 20 MB Mode & Selectable Presets (20 / 50 / 100 / 10 MB):** Default Discord compression now targets under **20 MB** (`19.5 MB` default with adaptive `1080p` / `720p` / `480p` resolution scaling), with quick **20 MB**, **50 MB**, **100 MB**, and **10 MB** target chips in the Download tab, a configurable **Default Discord Limit** (`1.0–500.0 MB`) in Settings, and live preview fit indicators (`Fits target directly` vs. `Will smart-compress`).
- **Hardware GPU Encoding with CPU Fallback:** Automatically detects `h264_nvenc` (NVIDIA), `h264_amf` (AMD), and `h264_qsv` (Intel) for dramatically faster Discord compression and MP4 re-encodes, and transparently falls back to `libx264` CPU encoding if GPU encoding fails. Toggleable in **Settings** and **Local Clip Studio**.
- **1-Click Install All Engines:** A single **Install All Missing** CTA in Settings installs `yt-dlp` and `FFmpeg` back-to-back with unified progress, and switches to **Update Engines** once both engines are ready.
- **Queue Pause / Resume & Auto-Retry:** Pause or resume queue job dispatch at any time, retry all failed downloads in one click, and automatically retry once on transient network/connection/timeout errors.
- **Copy CLI & Quick Clear:** Copy the exact `yt-dlp` command for your current URL and options directly from the Download action dock with **Copy CLI**, or clear the URL box in one click.
- **Keyboard Shortcuts:** Switch tabs instantly with `Ctrl+1` through `Ctrl+5`, and press `Ctrl+V` anywhere on the Download tab to paste a media link directly into the URL bar.
- **Seamless v1.0 Migration:** Legacy `discord-10mb` presets and `Discord10Mb` history entries automatically migrate to `discord-20mb` / `Discord20Mb` on load.

## Features

- **Multi-Platform Media Downloads:** Supports YouTube (videos, Shorts, playlists), TikTok, X / Twitter, Twitch, Instagram, Reddit, SoundCloud, Kick, and generic `yt-dlp` URLs.
- **1-Click Engine Setup:** Automatically downloads and updates `yt-dlp` and `FFmpeg` into `%LOCALAPPDATA%\DropFetch\bin` from the **Settings** tab — no manual `PATH` configuration required.
- **Smart Presets & Discord Compression:** Quick presets for Best/4K MP4, 1080p MP4, 720p Fast MP4, MP3 320k, WAV, M4A, GIF export, and **Discord 20 MB** (adaptive bitrate + 1080p/720p/480p scaling, selectable 20/50/100/10 MB targets, and GPU acceleration with CPU fallback).
- **Power Options:** Timestamp trimming (`--download-sections`), SponsorBlock removal, browser cookie import (Chrome, Edge, Brave, Firefox), embedded subtitles, chapter splitting, playlist range selection, MB/s speed limits, and **Copy CLI** command export.
- **Queue & Desktop Workflow:** 1–4 concurrent downloads, Pause/Resume Queue, Retry Failed, transient error auto-retry, live progress/speed/ETA tracking, platform subfolder auto-sorting, clipboard auto-detect banner, optional copy-file-to-clipboard on completion, and minimize-to-tray notifications.
- **Local Clip Studio:** Offline FFmpeg tools for existing local files — Discord 20 MB re-encode (with `19.5 MB`, `48 MB`, `95 MB` quick chips and GPU Accel toggle), lossless trim, MP3/WAV audio extraction, MP4 conversion, GIF generation, exact before/after size savings, and one-click Open File / Copy for Discord.
- **Download History:** Persistent local history with instant search, platform filters, Discord 20MB badges, file reveal, clipboard copy, and one-click re-download.

## Keyboard Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+1` | Switch to **Download** tab |
| `Ctrl+2` | Switch to **Queue** tab |
| `Ctrl+3` | Switch to **Clip Studio** tab |
| `Ctrl+4` | Switch to **History** tab |
| `Ctrl+5` | Switch to **Settings** tab |
| `Ctrl+V` | Paste URL directly into the Download tab (even when URL input is not focused) |
| `Esc` | Clear search filter in **History** |

## 1-Click Engine Setup

1. Launch `DropFetch.exe`.
2. Open the **Settings** tab (`Ctrl+5`).
3. Click **Install All Missing** in the **Media Engines** card (or install/update `yt-dlp` and `FFmpeg` individually).
4. Watch live download progress until both badges turn green (**Ready**), and the primary button switches to **Update Engines**.

DropFetch stores engines locally under `%LOCALAPPDATA%\DropFetch\bin` and also detects existing `yt-dlp` or `ffmpeg` installations already available on your system `PATH`.

## Architecture

```text
DropFetch/
├── src/
│   ├── Program.cs                  # DPI-aware [STAThread] entry point
│   ├── Core/
│   │   ├── Models.cs               # Domain models, enums, v1.1.0 settings, metadata
│   │   ├── PlatformDetector.cs     # URL validation, 9 platforms, timestamps, batch parsing
│   │   ├── YtDlpArgBuilder.cs      # Safe argument quoting, yt-dlp & GPU/CPU FFmpeg CLI builders
│   │   ├── JsonHelper.cs           # Zero-dependency JSON parser & serializer
│   │   └── PresetCatalog.cs        # Built-in download presets & legacy discord-10mb mapping
│   ├── Services/
│   │   ├── SettingsStore.cs        # JSON settings & history persistence with legacy migration
│   │   ├── EngineManager.cs        # yt-dlp / FFmpeg inspection, GPU probe & 1-click Install All
│   │   ├── MetadataService.cs      # Async yt-dlp metadata & thumbnail fetcher
│   │   ├── OutputParser.cs         # Real-time yt-dlp / FFmpeg stdout & error parser
│   │   ├── DownloadQueueManager.cs # Concurrent queue, pause/resume, auto-retry & GPU/CPU compress
│   │   ├── LocalMediaService.cs    # Offline FFmpeg clip processing with GPU acceleration
│   │   └── ClipboardWatcher.cs     # Native Win32 WM_CLIPBOARDUPDATE listener
│   └── UI/
│       ├── Theme.cs                # Dark palette, fonts, vector glyphs, Win32 dark title bar
│       ├── CustomControls.cs       # Rounded cards, accent buttons, steppers, chips, toggles
│       ├── MainForm.cs             # Frameless shell, Ctrl+1..5 shortcuts, tray & clipboard banner
│       ├── DownloadView.cs         # URL preview, Discord size chips, Copy CLI, advanced options
│       ├── QueueView.cs            # Live queue monitor, Pause/Resume & Retry Failed controls
│       ├── LocalToolsView.cs       # Local Clip Studio UI with quick MB chips & GPU Accel toggle
│       ├── HistoryView.cs          # Searchable history browser
│       └── SettingsView.cs         # 1-click Engine Manager, Discord limit & GPU encoding settings
├── tests/
│   └── DropFetchTests.cs           # Automated unit, migration, queue & headless STA UI tests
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

Compiles and executes `dist\test\DropFetchTests.exe`, covering URL/platform detection, Discord 20 MB format selectors and adaptive 1080p/720p/480p scaling, GPU encoder (`h264_nvenc` / `h264_amf` / `h264_qsv`) FFmpeg args, JSON roundtrip/error handling, presets & legacy `discord-10mb`/`Discord10Mb` migration, queue Pause/Resume, output parsing, metadata parsing, local tool paths, and headless `MainForm(false)` + custom v2 control STA UI testing.

### Build with .NET 8 SDK

```powershell
dotnet build DropFetch.csproj -c Release
```

## License

Licensed under the [MIT License](LICENSE).
