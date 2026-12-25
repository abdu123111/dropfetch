using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace DropFetch.Core
{
    public static class PlatformDetector
    {
        private static readonly char[] WhitespaceChars = new char[] { ' ', '\t', '\r', '\n' };
        private static readonly Regex UrlExtractRegex = new Regex(
            @"https?://[^\s<>""']+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static bool IsValidHttpUrl(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return false;
            }

            string trimmed = input.Trim();
            if (trimmed.IndexOfAny(WhitespaceChars) >= 0)
            {
                return false;
            }

            Uri uri;
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out uri))
            {
                return false;
            }

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string host = uri.Host;
            if (string.IsNullOrWhiteSpace(host))
            {
                return false;
            }

            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                uri.HostNameType == UriHostNameType.IPv4 ||
                uri.HostNameType == UriHostNameType.IPv6)
            {
                return true;
            }

            int dotIndex = host.IndexOf('.');
            if (dotIndex <= 0 || host.StartsWith(".", StringComparison.Ordinal) || host.EndsWith(".", StringComparison.Ordinal))
            {
                return false;
            }

            return true;
        }

        public static MediaPlatform Detect(string url)
        {
            if (!IsValidHttpUrl(url))
            {
                return MediaPlatform.Generic;
            }

            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
            {
                return MediaPlatform.Generic;
            }

            string host = uri.Host.ToLowerInvariant();

            if (HostMatches(host, "youtube.com") ||
                HostMatches(host, "youtu.be") ||
                HostMatches(host, "youtube-nocookie.com"))
            {
                return MediaPlatform.YouTube;
            }

            if (HostMatches(host, "tiktok.com"))
            {
                return MediaPlatform.TikTok;
            }

            if (HostMatches(host, "x.com") ||
                HostMatches(host, "twitter.com") ||
                HostMatches(host, "fxtwitter.com") ||
                HostMatches(host, "vxtwitter.com") ||
                HostMatches(host, "fixupx.com"))
            {
                return MediaPlatform.TwitterX;
            }

            if (HostMatches(host, "twitch.tv"))
            {
                return MediaPlatform.Twitch;
            }

            if (HostMatches(host, "instagram.com") ||
                HostMatches(host, "instagr.am"))
            {
                return MediaPlatform.Instagram;
            }

            if (HostMatches(host, "reddit.com") ||
                HostMatches(host, "redd.it"))
            {
                return MediaPlatform.Reddit;
            }

            if (HostMatches(host, "soundcloud.com") ||
                HostMatches(host, "snd.sc"))
            {
                return MediaPlatform.SoundCloud;
            }

            if (HostMatches(host, "kick.com"))
            {
                return MediaPlatform.Kick;
            }

            return MediaPlatform.Generic;
        }

        public static string GetPlatformDisplayName(MediaPlatform platform)
        {
            switch (platform)
            {
                case MediaPlatform.YouTube:
                    return "YouTube";
                case MediaPlatform.TikTok:
                    return "TikTok";
                case MediaPlatform.TwitterX:
                    return "X / Twitter";
                case MediaPlatform.Twitch:
                    return "Twitch";
                case MediaPlatform.Instagram:
                    return "Instagram";
                case MediaPlatform.Reddit:
                    return "Reddit";
                case MediaPlatform.SoundCloud:
                    return "SoundCloud";
                case MediaPlatform.Kick:
                    return "Kick";
                default:
                    return "Web / Generic";
            }
        }

        public static string GetPlatformFolderName(MediaPlatform platform)
        {
            switch (platform)
            {
                case MediaPlatform.YouTube:
                    return "YouTube";
                case MediaPlatform.TikTok:
                    return "TikTok";
                case MediaPlatform.TwitterX:
                    return "X-Twitter";
                case MediaPlatform.Twitch:
                    return "Twitch";
                case MediaPlatform.Instagram:
                    return "Instagram";
                case MediaPlatform.Reddit:
                    return "Reddit";
                case MediaPlatform.SoundCloud:
                    return "SoundCloud";
                case MediaPlatform.Kick:
                    return "Kick";
                default:
                    return "Other";
            }
        }

        public static bool LooksLikePlaylist(string url)
        {
            if (!IsValidHttpUrl(url))
            {
                return false;
            }

            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
            {
                return false;
            }

            string path = uri.AbsolutePath.ToLowerInvariant();
            string query = uri.Query.ToLowerInvariant();

            if (query.IndexOf("?list=", StringComparison.Ordinal) >= 0 ||
                query.IndexOf("&list=", StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            if (path.Equals("/playlist", StringComparison.Ordinal) ||
                path.StartsWith("/playlist/", StringComparison.Ordinal) ||
                path.IndexOf("/playlists/", StringComparison.Ordinal) >= 0 ||
                path.EndsWith("/playlists", StringComparison.Ordinal))
            {
                return true;
            }

            if (path.IndexOf("/sets/", StringComparison.Ordinal) >= 0 ||
                path.IndexOf("/collections/", StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            return false;
        }

        public static bool IsSupportedClipboardUrl(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string trimmed = text.Trim();
            if (!IsValidHttpUrl(trimmed))
            {
                return false;
            }

            MediaPlatform platform = Detect(trimmed);
            return platform != MediaPlatform.Generic;
        }

        public static bool TryParseTimestamp(string input, out double seconds, out string error)
        {
            seconds = 0.0;
            error = "";

            if (string.IsNullOrWhiteSpace(input))
            {
                return true;
            }

            string trimmed = input.Trim();
            if (trimmed.StartsWith("-", StringComparison.Ordinal) ||
                trimmed.StartsWith("+", StringComparison.Ordinal))
            {
                error = "Timestamp cannot be negative or signed.";
                return false;
            }

            string[] parts = trimmed.Split(':');
            if (parts.Length < 1 || parts.Length > 3)
            {
                error = "Invalid timestamp format. Use SS, MM:SS, or HH:MM:SS.";
                return false;
            }

            for (int i = 0; i < parts.Length; i++)
            {
                if (string.IsNullOrEmpty(parts[i]) ||
                    parts[i].Trim().Length != parts[i].Length ||
                    parts[i].StartsWith("-", StringComparison.Ordinal) ||
                    parts[i].StartsWith("+", StringComparison.Ordinal))
                {
                    error = "Invalid timestamp component.";
                    return false;
                }
            }

            if (parts.Length == 1)
            {
                double secOnly;
                if (!double.TryParse(parts[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out secOnly) ||
                    double.IsNaN(secOnly) || double.IsInfinity(secOnly) || secOnly < 0.0)
                {
                    error = "Invalid seconds value.";
                    return false;
                }

                seconds = secOnly;
                return true;
            }

            if (parts.Length == 2)
            {
                int mins;
                double secs;
                if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out mins) || mins < 0)
                {
                    error = "Invalid minutes value.";
                    return false;
                }

                if (!double.TryParse(parts[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out secs) ||
                    double.IsNaN(secs) || double.IsInfinity(secs) || secs < 0.0 || secs >= 60.0)
                {
                    error = "Seconds must be between 0 and 59.999.";
                    return false;
                }

                seconds = (mins * 60.0) + secs;
                return true;
            }

            int hours;
            int minutes;
            double secVal;
            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out hours) || hours < 0)
            {
                error = "Invalid hours value.";
                return false;
            }

            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minutes) ||
                minutes < 0 || minutes >= 60)
            {
                error = "Minutes must be between 0 and 59.";
                return false;
            }

            if (!double.TryParse(parts[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out secVal) ||
                double.IsNaN(secVal) || double.IsInfinity(secVal) || secVal < 0.0 || secVal >= 60.0)
            {
                error = "Seconds must be between 0 and 59.999.";
                return false;
            }

            seconds = (hours * 3600.0) + (minutes * 60.0) + secVal;
            return true;
        }

        public static string FormatTimestamp(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0)
            {
                seconds = 0.0;
            }

            long totalSeconds = (long)Math.Floor(seconds + 0.000001);
            long hours = totalSeconds / 3600L;
            long minutes = (totalSeconds % 3600L) / 60L;
            long secs = totalSeconds % 60L;

            if (hours > 0L)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", hours, minutes, secs);
            }

            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", minutes, secs);
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0L)
            {
                return "0 B";
            }

            if (bytes < 1024L)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0} B", bytes);
            }

            string[] units = new string[] { "KB", "MB", "GB", "TB" };
            double value = bytes / 1024.0;
            int unitIndex = 0;

            while (value >= 1024.0 && unitIndex < units.Length - 1)
            {
                value /= 1024.0;
                unitIndex++;
            }

            return string.Format(CultureInfo.InvariantCulture, "{0:0.0} {1}", value, units[unitIndex]);
        }

        public static List<string> ExtractUrlsFromText(string multilineText)
        {
            List<string> results = new List<string>();
            if (string.IsNullOrWhiteSpace(multilineText))
            {
                return results;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            MatchCollection matches = UrlExtractRegex.Matches(multilineText);

            for (int i = 0; i < matches.Count; i++)
            {
                string candidate = CleanExtractedUrl(matches[i].Value);
                if (IsValidHttpUrl(candidate) && seen.Add(candidate))
                {
                    results.Add(candidate);
                }
            }

            return results;
        }

        private static bool HostMatches(string host, string domain)
        {
            if (string.Equals(host, domain, StringComparison.Ordinal))
            {
                return true;
            }

            return host.EndsWith("." + domain, StringComparison.Ordinal);
        }

        private static string CleanExtractedUrl(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "";
            }

            string result = raw.Trim();
            while (result.Length > 0)
            {
                char last = result[result.Length - 1];
                if (last == '.' || last == ',' || last == ';' || last == '!' || last == '?' || last == ':')
                {
                    result = result.Substring(0, result.Length - 1);
                }
                else if (last == ')' && CountChar(result, ')') > CountChar(result, '('))
                {
                    result = result.Substring(0, result.Length - 1);
                }
                else if (last == ']' && CountChar(result, ']') > CountChar(result, '['))
                {
                    result = result.Substring(0, result.Length - 1);
                }
                else if (last == '}' && CountChar(result, '}') > CountChar(result, '{'))
                {
                    result = result.Substring(0, result.Length - 1);
                }
                else
                {
                    break;
                }
            }

            return result;
        }

        private static int CountChar(string text, char target)
        {
            int count = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == target)
                {
                    count++;
                }
            }
            return count;
        }
    }
}
