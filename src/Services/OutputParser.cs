using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DropFetch.Services
{
    public sealed class ParsedLineUpdate
    {
        public bool HasProgress { get; set; }
        public double ProgressPercent { get; set; }
        public string SizeText { get; set; }
        public string SpeedText { get; set; }
        public string EtaText { get; set; }
        public string DestinationPath { get; set; }
        public bool IsPostProcessing { get; set; }
        public string StatusMessage { get; set; }
        public string ErrorHint { get; set; }

        public ParsedLineUpdate()
        {
            SizeText = string.Empty;
            SpeedText = string.Empty;
            EtaText = string.Empty;
            DestinationPath = string.Empty;
            StatusMessage = string.Empty;
            ErrorHint = string.Empty;
        }
    }

    public static class OutputParser
    {
        private static readonly Regex AnsiEscapeRegex = new Regex(
            @"\x1B\[[0-9;]*[A-Za-z]",
            RegexOptions.Compiled);

        private static readonly Regex DownloadPercentRegex = new Regex(
            @"^\[download\]\s+(?<pct>\d+(?:\.\d+)?)%",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex DownloadSizeRegex = new Regex(
            @"\bof\s+~?\s*(?<size>Unknown(?:\s+size)?|N/A|\d+(?:\.\d+)?\s*[KMGTPE]?i?B|\S+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex DownloadSpeedRegex = new Regex(
            @"\bat\s+(?<speed>Unknown(?:\s+(?:B/s|speed))?|N/A|\d+(?:\.\d+)?\s*[KMGTPE]?i?B/s|\S+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex DownloadEtaRegex = new Regex(
            @"\bETA\s+(?<eta>Unknown|N/A|\d+:\d{2}(?::\d{2})?|\S+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex DownloadFragRegex = new Regex(
            @"\(frag\s+(?<frag>\d+/\d+)\)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex DownloadDestinationRegex = new Regex(
            @"^\[download\]\s+Destination:\s*(?<path>.+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex AlreadyDownloadedRegex = new Regex(
            @"^\[download\]\s+(?<path>.+?)\s+has already been downloaded\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex MergerIntoRegex = new Regex(
            @"^\[(?:Merger|FFmpegMerger)\]\s+Merging formats into\s+(?<path>.+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ExtractAudioDestRegex = new Regex(
            @"^\[(?:ExtractAudio|FFmpegExtractAudio)\]\s+Destination:\s*(?<path>.+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ExtractAudioAlreadyRegex = new Regex(
            @"^\[(?:ExtractAudio|FFmpegExtractAudio)\]\s+Not converting audio\s+(?<path>.+?);",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex PostProcessorDestRegex = new Regex(
            @"^\[(?:VideoConvertor|VideoRemuxer|FFmpegVideoConvertor|FFmpegVideoRemuxer|ModifyChapters|SplitChapters)\].*?Destination:\s*(?<path>.+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex MoveFilesRegex = new Regex(
            @"^\[MoveFiles\]\s+Moving file\s+"".+?""\s+to\s+""(?<path>.+)""$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex BracketTagRegex = new Regex(
            @"^\[(?<tag>[A-Za-z0-9_.-]+)\]\s*(?<rest>.*)$",
            RegexOptions.Compiled);

        private static readonly Regex FfmpegTimeRegex = new Regex(
            @"(?:^|[\s_])time\s*=\s*(?<h>\d+):(?<m>\d{2}):(?<s>\d{2}(?:\.\d+)?)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex FfmpegOutTimeUsRegex = new Regex(
            @"(?:^|\s)out_time_us\s*=\s*(?<us>\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex ExtractorPrefixRegex = new Regex(
            @"^\[[^\]]+\]\s*(?:[A-Za-z0-9_-]{4,24}:\s*)?",
            RegexOptions.Compiled);

        public static ParsedLineUpdate ParseYtDlpLine(string line)
        {
            ParsedLineUpdate update = new ParsedLineUpdate();
            if (string.IsNullOrEmpty(line))
            {
                return update;
            }

            string cleaned = AnsiEscapeRegex.Replace(line, string.Empty).Trim();
            if (cleaned.Length == 0)
            {
                return update;
            }

            if (cleaned.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
            {
                string friendly = ExtractFriendlyError(cleaned);
                update.ErrorHint = friendly;
                update.StatusMessage = friendly;
                return update;
            }

            if (cleaned.StartsWith("WARNING:", StringComparison.OrdinalIgnoreCase))
            {
                return update;
            }

            Match pctMatch = DownloadPercentRegex.Match(cleaned);
            if (pctMatch.Success)
            {
                double pct;
                if (double.TryParse(
                    pctMatch.Groups["pct"].Value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out pct))
                {
                    if (pct < 0.0) pct = 0.0;
                    if (pct > 100.0) pct = 100.0;
                    update.HasProgress = true;
                    update.ProgressPercent = pct;
                }

                Match sizeMatch = DownloadSizeRegex.Match(cleaned);
                if (sizeMatch.Success)
                {
                    update.SizeText = sizeMatch.Groups["size"].Value.Trim();
                }

                Match speedMatch = DownloadSpeedRegex.Match(cleaned);
                if (speedMatch.Success)
                {
                    update.SpeedText = speedMatch.Groups["speed"].Value.Trim();
                }

                Match etaMatch = DownloadEtaRegex.Match(cleaned);
                if (etaMatch.Success)
                {
                    update.EtaText = etaMatch.Groups["eta"].Value.Trim();
                }

                Match fragMatch = DownloadFragRegex.Match(cleaned);
                if (fragMatch.Success)
                {
                    update.StatusMessage = string.Format(
                        CultureInfo.InvariantCulture,
                        "Downloading (frag {0})...",
                        fragMatch.Groups["frag"].Value);
                }
                else if (update.HasProgress && update.ProgressPercent >= 100.0)
                {
                    update.StatusMessage = "Download complete";
                }
                else
                {
                    update.StatusMessage = "Downloading...";
                }

                return update;
            }

            Match dlDestMatch = DownloadDestinationRegex.Match(cleaned);
            if (dlDestMatch.Success)
            {
                update.DestinationPath = StripSurroundingQuotes(dlDestMatch.Groups["path"].Value);
                update.StatusMessage = "Downloading...";
                return update;
            }

            Match alreadyMatch = AlreadyDownloadedRegex.Match(cleaned);
            if (alreadyMatch.Success)
            {
                update.DestinationPath = StripSurroundingQuotes(alreadyMatch.Groups["path"].Value);
                update.HasProgress = true;
                update.ProgressPercent = 100.0;
                update.StatusMessage = "Already downloaded";
                return update;
            }

            Match mergerMatch = MergerIntoRegex.Match(cleaned);
            if (mergerMatch.Success)
            {
                update.DestinationPath = StripSurroundingQuotes(mergerMatch.Groups["path"].Value);
                update.IsPostProcessing = true;
                update.StatusMessage = "Merging formats...";
                return update;
            }

            Match extractMatch = ExtractAudioDestRegex.Match(cleaned);
            if (extractMatch.Success)
            {
                update.DestinationPath = StripSurroundingQuotes(extractMatch.Groups["path"].Value);
                update.IsPostProcessing = true;
                update.StatusMessage = "Extracting audio...";
                return update;
            }

            Match extractAlreadyMatch = ExtractAudioAlreadyRegex.Match(cleaned);
            if (extractAlreadyMatch.Success)
            {
                update.DestinationPath = StripSurroundingQuotes(extractAlreadyMatch.Groups["path"].Value);
                update.IsPostProcessing = true;
                update.StatusMessage = "Audio already in target format";
                return update;
            }

            Match ppDestMatch = PostProcessorDestRegex.Match(cleaned);
            if (ppDestMatch.Success)
            {
                update.DestinationPath = StripSurroundingQuotes(ppDestMatch.Groups["path"].Value);
                update.IsPostProcessing = true;
                update.StatusMessage = "Post-processing media...";
                return update;
            }

            Match moveMatch = MoveFilesRegex.Match(cleaned);
            if (moveMatch.Success)
            {
                update.DestinationPath = StripSurroundingQuotes(moveMatch.Groups["path"].Value);
                update.IsPostProcessing = true;
                update.StatusMessage = "Finalizing output file...";
                return update;
            }

            Match tagMatch = BracketTagRegex.Match(cleaned);
            if (tagMatch.Success)
            {
                string tag = tagMatch.Groups["tag"].Value;
                string rest = tagMatch.Groups["rest"].Value.Trim();
                string postStatus = MapPostProcessorTag(tag);
                if (!string.IsNullOrEmpty(postStatus))
                {
                    update.IsPostProcessing = true;
                    update.StatusMessage = postStatus;
                    return update;
                }

                if (string.Equals(tag, "download", StringComparison.OrdinalIgnoreCase))
                {
                    if (rest.StartsWith("Downloading item ", StringComparison.OrdinalIgnoreCase) ||
                        rest.StartsWith("Downloading playlist", StringComparison.OrdinalIgnoreCase) ||
                        rest.StartsWith("Sleeping ", StringComparison.OrdinalIgnoreCase))
                    {
                        update.StatusMessage = rest;
                    }
                    return update;
                }

                if (string.Equals(tag, "info", StringComparison.OrdinalIgnoreCase))
                {
                    update.StatusMessage = "Preparing download...";
                    return update;
                }

                if (ContainsIgnoreCase(rest, "Downloading webpage") ||
                    ContainsIgnoreCase(rest, "Extracting URL") ||
                    ContainsIgnoreCase(rest, "Downloading API") ||
                    ContainsIgnoreCase(rest, "Downloading player"))
                {
                    update.StatusMessage = "Fetching video info...";
                }

                return update;
            }

            string rawPathCandidate = cleaned;
            if (rawPathCandidate.StartsWith("DROPFETCH_FILE:", StringComparison.OrdinalIgnoreCase))
            {
                rawPathCandidate = rawPathCandidate.Substring("DROPFETCH_FILE:".Length).Trim();
            }

            string strippedPath = StripSurroundingQuotes(rawPathCandidate);
            if (LooksLikeWindowsFilePath(strippedPath))
            {
                update.DestinationPath = strippedPath;
            }

            return update;
        }

        public static double ParseFfmpegTimeSeconds(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return -1.0;
            }

            Match match = FfmpegTimeRegex.Match(line);
            if (match.Success)
            {
                int hours;
                int minutes;
                double seconds;

                if (int.TryParse(match.Groups["h"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out hours) &&
                    int.TryParse(match.Groups["m"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes) &&
                    double.TryParse(match.Groups["s"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
                {
                    if (hours >= 0 && minutes >= 0 && seconds >= 0.0)
                    {
                        return (hours * 3600.0) + (minutes * 60.0) + seconds;
                    }
                }
            }

            Match usMatch = FfmpegOutTimeUsRegex.Match(line);
            if (usMatch.Success)
            {
                long microseconds;
                if (long.TryParse(usMatch.Groups["us"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out microseconds) &&
                    microseconds >= 0L)
                {
                    return microseconds / 1000000.0;
                }
            }

            return -1.0;
        }

        public static string ExtractFriendlyError(string stderrText)
        {
            if (string.IsNullOrEmpty(stderrText) || stderrText.Trim().Length == 0)
            {
                return "Download failed with an unknown error.";
            }

            string text = AnsiEscapeRegex.Replace(stderrText, string.Empty);

            if (ContainsAnyIgnoreCase(text,
                "ffmpeg is not installed",
                "ffmpeg not found",
                "ffprobe and ffmpeg not found",
                "you have requested merging",
                "postprocessing: ffprobe",
                "cannot find ffmpeg",
                "ffmpeg or avconv",
                "executable \"ffmpeg\""))
            {
                return "FFmpeg is required for this format or post-processing step; install FFmpeg from Settings > Engines.";
            }

            if (ContainsAnyIgnoreCase(text,
                "could not copy chrome cookie",
                "could not copy edge cookie",
                "could not copy brave cookie",
                "failed to decrypt with dpapi",
                "could not find firefox cookies",
                "cookie database"))
            {
                return "Could not read browser cookies; close the selected browser completely or switch cookie source in Download options.";
            }

            if (ContainsAnyIgnoreCase(text,
                "private video",
                "this video is private",
                "account is private",
                "protected tweets",
                "post is private",
                "private account"))
            {
                return "This video is private; select Chrome, Edge, or Firefox cookies for an account with access and retry.";
            }

            if (ContainsAnyIgnoreCase(text,
                "not available in your country",
                "geo-restricted",
                "geo restricted",
                "geoblocked",
                "geo-blocked",
                "blocked it in your country",
                "available in your country",
                "not available in your region"))
            {
                return "This media is geo-blocked in your region; try again using a VPN or supported region.";
            }

            if (ContainsAnyIgnoreCase(text,
                "sign in to confirm your age",
                "age-restricted",
                "age restricted",
                "sign in to confirm you",
                "not a bot",
                "login required",
                "requires authentication",
                "must be logged in",
                "log in to view",
                "use --cookies",
                "cookies-from-browser",
                "members-only",
                "members only",
                "join this channel",
                "channel's members",
                "subscribers only",
                "subscriber-only",
                "confirm your age"))
            {
                return "This video requires sign-in or age verification; select Chrome, Edge, or Firefox cookies in Download options and retry.";
            }

            if (ContainsAnyIgnoreCase(text,
                "premieres in",
                "live event will begin",
                "is offline",
                "upcoming live"))
            {
                return "This stream or premiere has not started yet or is currently offline.";
            }

            if (ContainsAnyIgnoreCase(text,
                "video unavailable",
                "this video is unavailable",
                "video has been removed",
                "video has been deleted",
                "no longer available",
                "account associated with this video has been terminated",
                "copyright claim",
                "removed by the uploader",
                "tweet has been deleted",
                "http error 404",
                "404: not found"))
            {
                return "This media is unavailable, deleted, or has been removed by the platform.";
            }

            if (ContainsAnyIgnoreCase(text,
                "requested format is not available",
                "no video formats found",
                "only images are available"))
            {
                return "The requested quality or format is not available for this link; try Best quality or a different preset.";
            }

            if (ContainsAnyIgnoreCase(text,
                "unsupported url",
                "is not a valid url",
                "invalid url",
                "no suitable extractor",
                "unable to recognize"))
            {
                return "This URL is invalid or not supported by yt-dlp; verify the link and try again.";
            }

            if (ContainsAnyIgnoreCase(text,
                "http error 429",
                "too many requests",
                "rate limit",
                "rate-limit"))
            {
                return "The site is rate-limiting requests (HTTP 429); wait a moment or try enabling browser cookies.";
            }

            if (ContainsAnyIgnoreCase(text,
                "http error 403",
                "403: forbidden"))
            {
                return "Access was denied by the server (HTTP 403); update yt-dlp in Settings > Engines or try browser cookies.";
            }

            if (ContainsAnyIgnoreCase(text,
                "no space left on device",
                "disk full",
                "errno 28"))
            {
                return "There is not enough free disk space in the output folder to save this download.";
            }

            if (ContainsAnyIgnoreCase(text,
                "permission denied",
                "access is denied",
                "errno 13",
                "winerror 5"))
            {
                return "Permission denied while writing to the output folder; choose a writable folder in Settings.";
            }

            if (ContainsAnyIgnoreCase(text,
                "unable to download webpage",
                "getaddrinfo failed",
                "name or service not known",
                "failed to resolve",
                "connection refused",
                "connection reset",
                "timed out",
                "timeout",
                "network is unreachable",
                "nodename nor servname",
                "certificate verify failed",
                "urlopen error",
                "transport error",
                "proxyerror",
                "no route to host",
                "ssl:"))
            {
                return "Network error while contacting the site; check your internet connection and retry.";
            }

            return ExtractFallbackErrorLine(text);
        }

        private static string MapPostProcessorTag(string tag)
        {
            if (string.IsNullOrEmpty(tag))
            {
                return string.Empty;
            }

            if (string.Equals(tag, "Merger", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "FFmpegMerger", StringComparison.OrdinalIgnoreCase))
            {
                return "Merging formats...";
            }

            if (string.Equals(tag, "ExtractAudio", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "FFmpegExtractAudio", StringComparison.OrdinalIgnoreCase))
            {
                return "Extracting audio...";
            }

            if (tag.StartsWith("Fixup", StringComparison.OrdinalIgnoreCase) ||
                tag.StartsWith("FFmpegFixup", StringComparison.OrdinalIgnoreCase))
            {
                return "Fixing media container...";
            }

            if (string.Equals(tag, "SponsorBlock", StringComparison.OrdinalIgnoreCase))
            {
                return "Removing SponsorBlock segments...";
            }

            if (string.Equals(tag, "ModifyChapters", StringComparison.OrdinalIgnoreCase))
            {
                return "Applying chapter & SponsorBlock edits...";
            }

            if (string.Equals(tag, "SplitChapters", StringComparison.OrdinalIgnoreCase))
            {
                return "Splitting chapters...";
            }

            if (string.Equals(tag, "Metadata", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "FFmpegMetadata", StringComparison.OrdinalIgnoreCase))
            {
                return "Writing metadata...";
            }

            if (string.Equals(tag, "EmbedThumbnail", StringComparison.OrdinalIgnoreCase))
            {
                return "Embedding thumbnail...";
            }

            if (string.Equals(tag, "EmbedSubtitle", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "FFmpegEmbedSubtitle", StringComparison.OrdinalIgnoreCase))
            {
                return "Embedding subtitles...";
            }

            if (string.Equals(tag, "SubtitlesConvertor", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "FFmpegSubtitlesConvertor", StringComparison.OrdinalIgnoreCase))
            {
                return "Converting subtitles...";
            }

            if (string.Equals(tag, "ThumbnailsConvertor", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "FFmpegThumbnailsConvertor", StringComparison.OrdinalIgnoreCase))
            {
                return "Converting thumbnail...";
            }

            if (string.Equals(tag, "VideoConvertor", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "FFmpegVideoConvertor", StringComparison.OrdinalIgnoreCase))
            {
                return "Converting video...";
            }

            if (string.Equals(tag, "VideoRemuxer", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "FFmpegVideoRemuxer", StringComparison.OrdinalIgnoreCase))
            {
                return "Remuxing video...";
            }

            if (string.Equals(tag, "MoveFiles", StringComparison.OrdinalIgnoreCase))
            {
                return "Finalizing output file...";
            }

            if (string.Equals(tag, "ffmpeg", StringComparison.OrdinalIgnoreCase) ||
                tag.StartsWith("FFmpeg", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "Exec", StringComparison.OrdinalIgnoreCase))
            {
                return "Post-processing media...";
            }

            return string.Empty;
        }

        private static string StripSurroundingQuotes(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            string trimmed = value.Trim();
            if (trimmed.Length >= 2)
            {
                char first = trimmed[0];
                char last = trimmed[trimmed.Length - 1];
                if ((first == '"' && last == '"') || (first == '\'' && last == '\''))
                {
                    trimmed = trimmed.Substring(1, trimmed.Length - 2).Trim();
                }
            }

            return trimmed;
        }

        private static bool LooksLikeWindowsFilePath(string candidate)
        {
            if (string.IsNullOrEmpty(candidate) || candidate.Length < 4)
            {
                return false;
            }

            bool isDrivePath = char.IsLetter(candidate[0]) &&
                               candidate[1] == ':' &&
                               (candidate[2] == '\\' || candidate[2] == '/');
            bool isUncPath = candidate.StartsWith("\\\\", StringComparison.Ordinal) &&
                             candidate.Length > 5 &&
                             candidate.IndexOf('\\', 2) > 2;

            if (!isDrivePath && !isUncPath)
            {
                return false;
            }

            char lastChar = candidate[candidate.Length - 1];
            if (lastChar == '\\' || lastChar == '/')
            {
                return false;
            }

            for (int i = 2; i < candidate.Length; i++)
            {
                char ch = candidate[i];
                if (ch == ':' || ch == '<' || ch == '>' || ch == '"' ||
                    ch == '|' || ch == '?' || ch == '*' || ch == '\t' ||
                    ch == '\r' || ch == '\n')
                {
                    return false;
                }
            }

            return true;
        }

        private static string ExtractFallbackErrorLine(string text)
        {
            string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string chosen = string.Empty;

            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                if (trimmed.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
                {
                    chosen = trimmed.Substring("ERROR:".Length).Trim();
                    break;
                }

                if (chosen.Length == 0 && !trimmed.StartsWith("WARNING:", StringComparison.OrdinalIgnoreCase))
                {
                    chosen = trimmed;
                }
            }

            if (chosen.Length == 0)
            {
                return "Download failed with an unknown error.";
            }

            chosen = ExtractorPrefixRegex.Replace(chosen, string.Empty).Trim();
            chosen = CollapseWhitespace(chosen);

            if (chosen.Length == 0)
            {
                return "Download failed with an unknown error.";
            }

            if (chosen.Length > 180)
            {
                chosen = chosen.Substring(0, 177).TrimEnd() + "...";
            }
            else if (!chosen.EndsWith(".", StringComparison.Ordinal) &&
                     !chosen.EndsWith("!", StringComparison.Ordinal) &&
                     !chosen.EndsWith("?", StringComparison.Ordinal))
            {
                chosen = chosen + ".";
            }

            return chosen;
        }

        private static string CollapseWhitespace(string input)
        {
            StringBuilder sb = new StringBuilder(input.Length);
            bool prevSpace = false;
            for (int i = 0; i < input.Length; i++)
            {
                char ch = input[i];
                if (char.IsWhiteSpace(ch))
                {
                    if (!prevSpace)
                    {
                        sb.Append(' ');
                        prevSpace = true;
                    }
                }
                else
                {
                    sb.Append(ch);
                    prevSpace = false;
                }
            }
            return sb.ToString().Trim();
        }

        private static bool ContainsIgnoreCase(string source, string value)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(value))
            {
                return false;
            }
            return source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ContainsAnyIgnoreCase(string source, params string[] needles)
        {
            if (string.IsNullOrEmpty(source) || needles == null)
            {
                return false;
            }

            for (int i = 0; i < needles.Length; i++)
            {
                if (source.IndexOf(needles[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
