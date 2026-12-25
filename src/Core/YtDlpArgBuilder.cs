using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DropFetch.Core
{
    public static class YtDlpArgBuilder
    {
        public static string QuoteArg(string arg)
        {
            if (arg == null || arg.Length == 0)
            {
                return "\"\"";
            }

            bool needsQuotes = false;
            for (int i = 0; i < arg.Length; i++)
            {
                char c = arg[i];
                if (c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '"')
                {
                    needsQuotes = true;
                    break;
                }
            }

            if (!needsQuotes)
            {
                return arg;
            }

            StringBuilder sb = new StringBuilder(arg.Length + 8);
            sb.Append('"');

            int backslashCount = 0;
            for (int i = 0; i < arg.Length; i++)
            {
                char c = arg[i];
                if (c == '\\')
                {
                    backslashCount++;
                }
                else if (c == '"')
                {
                    if (backslashCount > 0)
                    {
                        sb.Append('\\', backslashCount * 2);
                        backslashCount = 0;
                    }
                    sb.Append("\\\"");
                }
                else
                {
                    if (backslashCount > 0)
                    {
                        sb.Append('\\', backslashCount);
                        backslashCount = 0;
                    }
                    sb.Append(c);
                }
            }

            if (backslashCount > 0)
            {
                sb.Append('\\', backslashCount * 2);
            }

            sb.Append('"');
            return sb.ToString();
        }

        public static string JoinArgs(IList<string> args)
        {
            if (args == null || args.Count == 0)
            {
                return "";
            }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < args.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(' ');
                }
                sb.Append(QuoteArg(args[i]));
            }
            return sb.ToString();
        }

        public static string BuildFormatSelector(DownloadMode mode, VideoQuality quality)
        {
            return BuildFormatSelector(mode, quality, AppMeta.DefaultDiscordTargetMb);
        }

        public static string BuildFormatSelector(DownloadMode mode, VideoQuality quality, double discordTargetMb)
        {
            int maxHeight = GetMaxHeight(quality);

            switch (mode)
            {
                case DownloadMode.AudioMp3:
                case DownloadMode.AudioWav:
                    return "bestaudio/best";

                case DownloadMode.AudioM4a:
                    return "bestaudio[ext=m4a]/bestaudio/best";

                case DownloadMode.Discord20Mb:
                    {
                        double safeTargetMb = SanitizeDiscordTargetMb(discordTargetMb);
                        int defaultCap = safeTargetMb >= 15.0 ? 1080 : 720;
                        int discordCap = (maxHeight > 0 && maxHeight < defaultCap) ? maxHeight : defaultCap;
                        return string.Format(
                            CultureInfo.InvariantCulture,
                            "best[filesize<{0:0.#}M][ext=mp4]/best[filesize_approx<{0:0.#}M][ext=mp4]/bestvideo[height<={1}][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<={1}]+bestaudio/best[height<={1}]/best",
                            safeTargetMb,
                            discordCap);
                    }

                case DownloadMode.Gif:
                    {
                        int gifCap = (maxHeight > 0 && maxHeight < 720) ? maxHeight : 720;
                        return string.Format(
                            CultureInfo.InvariantCulture,
                            "bestvideo[height<={0}][ext=mp4]+bestaudio[ext=m4a]/best[height<={0}][ext=mp4]/best[height<={0}]/best",
                            gifCap);
                    }

                case DownloadMode.VideoMp4:
                default:
                    if (maxHeight > 0)
                    {
                        return string.Format(
                            CultureInfo.InvariantCulture,
                            "bestvideo[height<={0}][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<={0}]+bestaudio/best[height<={0}]/best",
                            maxHeight);
                    }
                    return "bestvideo[ext=mp4]+bestaudio[ext=m4a]/bestvideo+bestaudio/best";
            }
        }

        public static List<string> BuildDownloadArgs(string url, DownloadOptions options, string resolvedOutputDir, string ffmpegDir)
        {
            DownloadOptions opts = options != null ? options : new DownloadOptions();
            List<string> args = new List<string>();

            args.Add("--newline");
            args.Add("--progress");
            args.Add("--no-color");
            args.Add("--no-simulate");
            args.Add("--print");
            args.Add("after_move:filepath");

            if (!string.IsNullOrWhiteSpace(ffmpegDir))
            {
                args.Add("--ffmpeg-location");
                args.Add(ffmpegDir.Trim());
            }

            if (!string.IsNullOrWhiteSpace(resolvedOutputDir))
            {
                args.Add("-P");
                args.Add(resolvedOutputDir.Trim());
            }

            string template = string.IsNullOrWhiteSpace(opts.FilenameTemplate)
                ? "%(title)s.%(ext)s"
                : opts.FilenameTemplate.Trim();
            args.Add("-o");
            args.Add(template);

            string formatSelector = BuildFormatSelector(opts.Mode, opts.Quality, opts.DiscordTargetMb);
            args.Add("-f");
            args.Add(formatSelector);

            AppendModeSpecificArgs(args, opts.Mode, opts.Quality, opts.DiscordTargetMb);
            AppendTrimArgs(args, opts.TrimStart, opts.TrimEnd);

            if (opts.EmbedSubtitles &&
                (opts.Mode == DownloadMode.VideoMp4 || opts.Mode == DownloadMode.Discord20Mb))
            {
                string subLangs = string.IsNullOrWhiteSpace(opts.SubtitleLangs)
                    ? "en,ar"
                    : opts.SubtitleLangs.Trim();
                args.Add("--write-subs");
                args.Add("--write-auto-subs");
                args.Add("--embed-subs");
                args.Add("--sub-langs");
                args.Add(subLangs);
            }

            if (opts.SplitChapters)
            {
                args.Add("--split-chapters");
            }

            if (opts.SponsorBlockRemove)
            {
                args.Add("--sponsorblock-remove");
                args.Add("sponsor,intro,outro");
            }

            string cookieBrowser = GetCookieBrowserName(opts.CookiesFrom);
            if (!string.IsNullOrEmpty(cookieBrowser))
            {
                args.Add("--cookies-from-browser");
                args.Add(cookieBrowser);
            }

            if (opts.SpeedLimitMBps > 0.0 && !double.IsNaN(opts.SpeedLimitMBps) && !double.IsInfinity(opts.SpeedLimitMBps))
            {
                args.Add("--limit-rate");
                args.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.##}M", opts.SpeedLimitMBps));
            }

            if (opts.AllowPlaylist)
            {
                args.Add("--yes-playlist");
                if (!string.IsNullOrWhiteSpace(opts.PlaylistRange))
                {
                    args.Add("--playlist-items");
                    args.Add(opts.PlaylistRange.Trim());
                }
            }
            else
            {
                args.Add("--no-playlist");
            }

            if (!string.IsNullOrWhiteSpace(url))
            {
                args.Add("--");
                args.Add(url.Trim());
            }

            return args;
        }

        public static List<string> BuildMetadataArgs(string url, BrowserCookieSource cookies, bool allowPlaylist)
        {
            List<string> args = new List<string>();
            args.Add("--dump-single-json");
            args.Add("--skip-download");
            args.Add("--no-warnings");
            args.Add("--no-color");

            if (allowPlaylist)
            {
                args.Add("--yes-playlist");
                args.Add("--flat-playlist");
            }
            else
            {
                args.Add("--no-playlist");
            }

            string cookieBrowser = GetCookieBrowserName(cookies);
            if (!string.IsNullOrEmpty(cookieBrowser))
            {
                args.Add("--cookies-from-browser");
                args.Add(cookieBrowser);
            }

            if (!string.IsNullOrWhiteSpace(url))
            {
                args.Add("--");
                args.Add(url.Trim());
            }

            return args;
        }

        public static int ComputeTargetVideoBitrateKbps(double durationSeconds, double targetMaxMb, int audioBitrateKbps)
        {
            double safeDuration = (double.IsNaN(durationSeconds) || double.IsInfinity(durationSeconds) || durationSeconds < 1.0)
                ? 1.0
                : durationSeconds;
            double safeTargetMb = SanitizeDiscordTargetMb(targetMaxMb);
            int safeAudioKbps = audioBitrateKbps < 0 ? 0 : audioBitrateKbps;

            // 1 MiB = 8192 kilobits; keep 5% safety headroom for MP4 muxing overhead.
            double usableKilobits = safeTargetMb * 8192.0 * 0.95;
            double totalKbps = usableKilobits / safeDuration;
            int videoKbps = (int)Math.Floor(totalKbps) - safeAudioKbps;

            if (videoKbps < 180)
            {
                videoKbps = 180;
            }
            else if (videoKbps > 25000)
            {
                videoKbps = 25000;
            }

            return videoKbps;
        }

        public static List<string> BuildDiscordCompressFfmpegArgs(string inputPath, string outputPath, double durationSeconds, double targetMaxMb)
        {
            return BuildDiscordCompressFfmpegArgs(inputPath, outputPath, durationSeconds, targetMaxMb, "libx264");
        }

        public static List<string> BuildDiscordCompressFfmpegArgs(string inputPath, string outputPath, double durationSeconds, double targetMaxMb, string videoEncoder)
        {
            double safeDuration = (double.IsNaN(durationSeconds) || double.IsInfinity(durationSeconds) || durationSeconds < 1.0)
                ? 30.0
                : durationSeconds;
            double safeTargetMb = SanitizeDiscordTargetMb(targetMaxMb);

            int audioKbps;
            if (safeDuration > 180.0)
            {
                audioKbps = 64;
            }
            else if (safeDuration > 60.0)
            {
                audioKbps = 96;
            }
            else
            {
                audioKbps = 128;
            }

            int videoKbps = ComputeTargetVideoBitrateKbps(safeDuration, safeTargetMb, audioKbps);
            int bufSizeKbps = videoKbps * 2;
            int targetHeight = videoKbps < 500 ? 480 : (videoKbps < 1800 ? 720 : 1080);

            string vf = string.Format(
                CultureInfo.InvariantCulture,
                "scale=-2:'min({0},ih)',scale=trunc(iw/2)*2:trunc(ih/2)*2",
                targetHeight);

            string encoder = string.IsNullOrWhiteSpace(videoEncoder) ? "libx264" : videoEncoder.Trim();

            List<string> args = new List<string>();
            args.Add("-y");
            args.Add("-i");
            args.Add(inputPath != null ? inputPath : "");

            if (string.Equals(encoder, "h264_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-c:v");
                args.Add("h264_nvenc");
                args.Add("-preset");
                args.Add("p4");
                args.Add("-rc");
                args.Add("vbr");
            }
            else if (string.Equals(encoder, "h264_amf", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-c:v");
                args.Add("h264_amf");
                args.Add("-rc");
                args.Add("vbr_peak");
            }
            else if (string.Equals(encoder, "h264_qsv", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-c:v");
                args.Add("h264_qsv");
                args.Add("-preset");
                args.Add("faster");
            }
            else
            {
                args.Add("-c:v");
                args.Add("libx264");
                args.Add("-preset");
                args.Add("veryfast");
            }

            args.Add("-b:v");
            args.Add(string.Format(CultureInfo.InvariantCulture, "{0}k", videoKbps));
            args.Add("-maxrate");
            args.Add(string.Format(CultureInfo.InvariantCulture, "{0}k", videoKbps));
            args.Add("-bufsize");
            args.Add(string.Format(CultureInfo.InvariantCulture, "{0}k", bufSizeKbps));
            args.Add("-vf");
            args.Add(vf);
            args.Add("-pix_fmt");
            args.Add("yuv420p");
            args.Add("-c:a");
            args.Add("aac");
            args.Add("-b:a");
            args.Add(string.Format(CultureInfo.InvariantCulture, "{0}k", audioKbps));
            args.Add("-ac");
            args.Add("2");
            args.Add("-movflags");
            args.Add("+faststart");
            args.Add(outputPath != null ? outputPath : "");

            return args;
        }

        private static double SanitizeDiscordTargetMb(double targetMaxMb)
        {
            if (double.IsNaN(targetMaxMb) || double.IsInfinity(targetMaxMb) || targetMaxMb <= 0.5)
            {
                return AppMeta.DefaultDiscordTargetMb;
            }
            return targetMaxMb;
        }

        private static void AppendModeSpecificArgs(List<string> args, DownloadMode mode, VideoQuality quality, double discordTargetMb)
        {
            switch (mode)
            {
                case DownloadMode.VideoMp4:
                    args.Add("-S");
                    args.Add("res,vcodec:h264,ext:mp4:m4a");
                    args.Add("--merge-output-format");
                    args.Add("mp4");
                    args.Add("--remux-video");
                    args.Add("mp4");
                    break;

                case DownloadMode.AudioMp3:
                    args.Add("-x");
                    args.Add("--audio-format");
                    args.Add("mp3");
                    args.Add("--audio-quality");
                    args.Add("320K");
                    args.Add("--embed-thumbnail");
                    args.Add("--add-metadata");
                    break;

                case DownloadMode.AudioWav:
                    args.Add("-x");
                    args.Add("--audio-format");
                    args.Add("wav");
                    args.Add("--add-metadata");
                    break;

                case DownloadMode.AudioM4a:
                    args.Add("-x");
                    args.Add("--audio-format");
                    args.Add("m4a");
                    args.Add("--audio-quality");
                    args.Add("0");
                    args.Add("--embed-thumbnail");
                    args.Add("--add-metadata");
                    break;

                case DownloadMode.Discord20Mb:
                    {
                        double safeTargetMb = SanitizeDiscordTargetMb(discordTargetMb);
                        int defaultCap = safeTargetMb >= 15.0 ? 1080 : 720;
                        int cap = GetMaxHeight(quality);
                        int discordCap = (cap > 0 && cap < defaultCap) ? cap : defaultCap;
                        args.Add("-S");
                        args.Add(string.Format(CultureInfo.InvariantCulture, "res:{0},vcodec:h264,ext:mp4:m4a", discordCap));
                        args.Add("--merge-output-format");
                        args.Add("mp4");
                        args.Add("--remux-video");
                        args.Add("mp4");
                    }
                    break;

                case DownloadMode.Gif:
                    args.Add("--recode-video");
                    args.Add("gif");
                    args.Add("--postprocessor-args");
                    args.Add("VideoConvertor:-vf fps=15,scale=480:-1:flags=lanczos -loop 0");
                    break;
            }
        }

        private static void AppendTrimArgs(List<string> args, string trimStart, string trimEnd)
        {
            bool hasStart = !string.IsNullOrWhiteSpace(trimStart);
            bool hasEnd = !string.IsNullOrWhiteSpace(trimEnd);

            if (!hasStart && !hasEnd)
            {
                return;
            }

            double startSec;
            string startErr;
            if (!PlatformDetector.TryParseTimestamp(trimStart, out startSec, out startErr))
            {
                return;
            }

            double endSec;
            string endErr;
            if (!PlatformDetector.TryParseTimestamp(trimEnd, out endSec, out endErr))
            {
                return;
            }

            if (hasStart && hasEnd && endSec <= startSec)
            {
                return;
            }

            string startToken = hasStart ? trimStart.Trim() : "0";
            string endToken = hasEnd ? trimEnd.Trim() : "inf";
            string section = string.Format(CultureInfo.InvariantCulture, "*{0}-{1}", startToken, endToken);

            args.Add("--download-sections");
            args.Add(section);
            args.Add("--force-keyframes-at-cuts");
        }

        private static int GetMaxHeight(VideoQuality quality)
        {
            switch (quality)
            {
                case VideoQuality.Q2160p:
                    return 2160;
                case VideoQuality.Q1440p:
                    return 1440;
                case VideoQuality.Q1080p:
                    return 1080;
                case VideoQuality.Q720p:
                    return 720;
                case VideoQuality.Q480p:
                    return 480;
                case VideoQuality.Best:
                default:
                    return 0;
            }
        }

        private static string GetCookieBrowserName(BrowserCookieSource source)
        {
            switch (source)
            {
                case BrowserCookieSource.Chrome:
                    return "chrome";
                case BrowserCookieSource.Edge:
                    return "edge";
                case BrowserCookieSource.Brave:
                    return "brave";
                case BrowserCookieSource.Firefox:
                    return "firefox";
                case BrowserCookieSource.None:
                default:
                    return "";
            }
        }
    }
}
