using System;
using System.IO;

namespace DropFetch.Core
{
    public enum MediaPlatform
    {
        YouTube,
        TikTok,
        TwitterX,
        Twitch,
        Instagram,
        Reddit,
        SoundCloud,
        Kick,
        Generic
    }

    public enum DownloadMode
    {
        VideoMp4,
        AudioMp3,
        AudioWav,
        AudioM4a,
        Discord20Mb,
        Gif
    }

    public enum VideoQuality
    {
        Best,
        Q2160p,
        Q1440p,
        Q1080p,
        Q720p,
        Q480p
    }

    public enum JobStatus
    {
        Queued,
        FetchingInfo,
        Downloading,
        PostProcessing,
        Completed,
        Failed,
        Cancelled
    }

    public enum BrowserCookieSource
    {
        None,
        Chrome,
        Edge,
        Brave,
        Firefox
    }

    public enum LocalToolAction
    {
        Discord20Mb,
        LosslessTrim,
        ExtractMp3,
        ExtractWav,
        ConvertMp4,
        MakeGif
    }

    public sealed class MediaInfo
    {
        public string Url { get; set; }
        public MediaPlatform Platform { get; set; }
        public string Title { get; set; }
        public string Uploader { get; set; }
        public double DurationSeconds { get; set; }
        public string ThumbnailUrl { get; set; }
        public int MaxHeight { get; set; }
        public long EstimatedBytes { get; set; }
        public bool IsPlaylist { get; set; }
        public int PlaylistCount { get; set; }
        public string WebpageUrl { get; set; }

        public MediaInfo()
        {
            Url = "";
            Platform = MediaPlatform.Generic;
            Title = "";
            Uploader = "";
            DurationSeconds = 0.0;
            ThumbnailUrl = "";
            MaxHeight = 0;
            EstimatedBytes = 0L;
            IsPlaylist = false;
            PlaylistCount = 0;
            WebpageUrl = "";
        }
    }

    public sealed class DownloadOptions
    {
        public DownloadMode Mode { get; set; }
        public VideoQuality Quality { get; set; }
        public string OutputDirectory { get; set; }
        public bool AutoSortByPlatform { get; set; }
        public string FilenameTemplate { get; set; }
        public string TrimStart { get; set; }
        public string TrimEnd { get; set; }
        public bool EmbedSubtitles { get; set; }
        public string SubtitleLangs { get; set; }
        public bool SplitChapters { get; set; }
        public bool SponsorBlockRemove { get; set; }
        public BrowserCookieSource CookiesFrom { get; set; }
        public bool AllowPlaylist { get; set; }
        public string PlaylistRange { get; set; }
        public double SpeedLimitMBps { get; set; }
        public bool CopyFileOnComplete { get; set; }
        public double DiscordTargetMb { get; set; }
        public bool PreferHardwareEncoding { get; set; }

        public DownloadOptions()
        {
            Mode = DownloadMode.VideoMp4;
            Quality = VideoQuality.Q1080p;
            OutputDirectory = "";
            AutoSortByPlatform = false;
            FilenameTemplate = "%(title)s.%(ext)s";
            TrimStart = "";
            TrimEnd = "";
            EmbedSubtitles = false;
            SubtitleLangs = "en,ar";
            SplitChapters = false;
            SponsorBlockRemove = false;
            CookiesFrom = BrowserCookieSource.None;
            AllowPlaylist = false;
            PlaylistRange = "";
            SpeedLimitMBps = 0.0;
            CopyFileOnComplete = false;
            DiscordTargetMb = AppMeta.DefaultDiscordTargetMb;
            PreferHardwareEncoding = true;
        }

        public DownloadOptions Clone()
        {
            DownloadOptions copy = new DownloadOptions();
            copy.Mode = Mode;
            copy.Quality = Quality;
            copy.OutputDirectory = OutputDirectory;
            copy.AutoSortByPlatform = AutoSortByPlatform;
            copy.FilenameTemplate = FilenameTemplate;
            copy.TrimStart = TrimStart;
            copy.TrimEnd = TrimEnd;
            copy.EmbedSubtitles = EmbedSubtitles;
            copy.SubtitleLangs = SubtitleLangs;
            copy.SplitChapters = SplitChapters;
            copy.SponsorBlockRemove = SponsorBlockRemove;
            copy.CookiesFrom = CookiesFrom;
            copy.AllowPlaylist = AllowPlaylist;
            copy.PlaylistRange = PlaylistRange;
            copy.SpeedLimitMBps = SpeedLimitMBps;
            copy.CopyFileOnComplete = CopyFileOnComplete;
            copy.DiscordTargetMb = DiscordTargetMb;
            copy.PreferHardwareEncoding = PreferHardwareEncoding;
            return copy;
        }
    }

    public sealed class DownloadJob
    {
        public string Id { get; set; }
        public string Url { get; set; }
        public MediaPlatform Platform { get; set; }
        public string Title { get; set; }
        public string Uploader { get; set; }
        public double DurationSeconds { get; set; }
        public DownloadOptions Options { get; set; }
        public JobStatus Status { get; set; }
        public double ProgressPercent { get; set; }
        public string SpeedText { get; set; }
        public string EtaText { get; set; }
        public string SizeText { get; set; }
        public string StatusMessage { get; set; }
        public string OutputFilePath { get; set; }
        public string ErrorMessage { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? CompletedAtUtc { get; set; }

        public DownloadJob()
        {
            Id = Guid.NewGuid().ToString("N");
            Url = "";
            Platform = MediaPlatform.Generic;
            Title = "";
            Uploader = "";
            DurationSeconds = 0.0;
            Options = new DownloadOptions();
            Status = JobStatus.Queued;
            ProgressPercent = 0.0;
            SpeedText = "";
            EtaText = "";
            SizeText = "";
            StatusMessage = "";
            OutputFilePath = "";
            ErrorMessage = "";
            CreatedAtUtc = DateTime.UtcNow;
            CompletedAtUtc = null;
        }
    }

    public sealed class PresetDefinition
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string ShortBadge { get; set; }
        public string Description { get; set; }
        public DownloadMode Mode { get; set; }
        public VideoQuality Quality { get; set; }
        public bool SponsorBlockDefault { get; set; }

        public PresetDefinition()
        {
            Id = "";
            Name = "";
            ShortBadge = "";
            Description = "";
            Mode = DownloadMode.VideoMp4;
            Quality = VideoQuality.Best;
            SponsorBlockDefault = false;
        }
    }

    public sealed class AppSettings
    {
        public string OutputDirectory { get; set; }
        public bool AutoSortByPlatform { get; set; }
        public string FilenameTemplate { get; set; }
        public int MaxConcurrentDownloads { get; set; }
        public double SpeedLimitMBps { get; set; }
        public BrowserCookieSource DefaultCookies { get; set; }
        public bool DefaultSponsorBlock { get; set; }
        public bool ClipboardWatcherEnabled { get; set; }
        public bool CopyFileOnComplete { get; set; }
        public bool OpenFolderOnQueueFinish { get; set; }
        public bool MinimizeToTray { get; set; }
        public bool TrayNotifications { get; set; }
        public string LastPresetId { get; set; }
        public double DefaultDiscordTargetMb { get; set; }
        public bool PreferHardwareEncoding { get; set; }

        public AppSettings()
        {
            OutputDirectory = GetDefaultOutputDirectory();
            AutoSortByPlatform = false;
            FilenameTemplate = "%(title)s.%(ext)s";
            MaxConcurrentDownloads = 2;
            SpeedLimitMBps = 0.0;
            DefaultCookies = BrowserCookieSource.None;
            DefaultSponsorBlock = false;
            ClipboardWatcherEnabled = true;
            CopyFileOnComplete = false;
            OpenFolderOnQueueFinish = false;
            MinimizeToTray = false;
            TrayNotifications = true;
            LastPresetId = "1080p-mp4";
            DefaultDiscordTargetMb = AppMeta.DefaultDiscordTargetMb;
            PreferHardwareEncoding = true;
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.OutputDirectory = OutputDirectory;
            copy.AutoSortByPlatform = AutoSortByPlatform;
            copy.FilenameTemplate = FilenameTemplate;
            copy.MaxConcurrentDownloads = MaxConcurrentDownloads;
            copy.SpeedLimitMBps = SpeedLimitMBps;
            copy.DefaultCookies = DefaultCookies;
            copy.DefaultSponsorBlock = DefaultSponsorBlock;
            copy.ClipboardWatcherEnabled = ClipboardWatcherEnabled;
            copy.CopyFileOnComplete = CopyFileOnComplete;
            copy.OpenFolderOnQueueFinish = OpenFolderOnQueueFinish;
            copy.MinimizeToTray = MinimizeToTray;
            copy.TrayNotifications = TrayNotifications;
            copy.LastPresetId = LastPresetId;
            copy.DefaultDiscordTargetMb = DefaultDiscordTargetMb;
            copy.PreferHardwareEncoding = PreferHardwareEncoding;
            return copy;
        }

        private static string GetDefaultOutputDirectory()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userProfile))
            {
                return Path.Combine(Path.Combine(userProfile, "Downloads"), "DropFetch");
            }

            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (!string.IsNullOrWhiteSpace(docs))
            {
                return Path.Combine(docs, "DropFetch");
            }

            return "DropFetch";
        }
    }

    public sealed class HistoryEntry
    {
        public string Id { get; set; }
        public string Url { get; set; }
        public MediaPlatform Platform { get; set; }
        public string Title { get; set; }
        public DownloadMode Mode { get; set; }
        public VideoQuality Quality { get; set; }
        public string OutputFilePath { get; set; }
        public long FileSizeBytes { get; set; }
        public string CompletedAtUtc { get; set; }

        public HistoryEntry()
        {
            Id = Guid.NewGuid().ToString("N");
            Url = "";
            Platform = MediaPlatform.Generic;
            Title = "";
            Mode = DownloadMode.VideoMp4;
            Quality = VideoQuality.Best;
            OutputFilePath = "";
            FileSizeBytes = 0L;
            CompletedAtUtc = DateTime.UtcNow.ToString("o");
        }
    }

    public sealed class EngineStatus
    {
        public bool HasYtDlp { get; set; }
        public string YtDlpPath { get; set; }
        public string YtDlpVersion { get; set; }
        public bool HasFfmpeg { get; set; }
        public string FfmpegPath { get; set; }
        public string FfprobePath { get; set; }
        public string FfmpegVersion { get; set; }

        public bool IsReady
        {
            get { return HasYtDlp && HasFfmpeg; }
        }

        public EngineStatus()
        {
            HasYtDlp = false;
            YtDlpPath = "";
            YtDlpVersion = "";
            HasFfmpeg = false;
            FfmpegPath = "";
            FfprobePath = "";
            FfmpegVersion = "";
        }
    }

    public sealed class LocalToolRequest
    {
        public string InputFilePath { get; set; }
        public string OutputFilePath { get; set; }
        public LocalToolAction Action { get; set; }
        public string TrimStart { get; set; }
        public string TrimEnd { get; set; }
        public double TargetMaxMegabytes { get; set; }
        public int GifFps { get; set; }
        public int GifWidth { get; set; }
        public bool PreferHardwareEncoding { get; set; }

        public LocalToolRequest()
        {
            InputFilePath = "";
            OutputFilePath = "";
            Action = LocalToolAction.Discord20Mb;
            TrimStart = "";
            TrimEnd = "";
            TargetMaxMegabytes = AppMeta.DefaultDiscordTargetMb;
            GifFps = 15;
            GifWidth = 480;
            PreferHardwareEncoding = true;
        }
    }

    public sealed class LocalToolProgress
    {
        public double Percent { get; set; }
        public string StatusText { get; set; }
        public string OutputPath { get; set; }

        public LocalToolProgress()
        {
            Percent = 0.0;
            StatusText = "";
            OutputPath = "";
        }
    }

    public static class AppMeta
    {
        public const string Name = "DropFetch";
        public const string Version = "1.1.0";
        public const string Tagline = "Native Windows Media Downloader & Clip Studio";
        public const double DefaultDiscordTargetMb = 19.5;
    }
}
