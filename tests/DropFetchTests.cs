using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using DropFetch.Core;
using DropFetch.Services;
using DropFetch.UI;

namespace DropFetch.Tests
{
    internal static class DropFetchTests
    {
        private sealed class AssertionFailedException : Exception
        {
            public AssertionFailedException(string message)
                : base(message)
            {
            }
        }

        private static int _passedCount;
        private static int _failedCount;

        [STAThread]
        public static int Main(string[] args)
        {
            Console.WriteLine("==========================================");
            Console.WriteLine("  DropFetch Automated Test Suite");
            Console.WriteLine("==========================================");

            RunTest("1. PlatformDetector - all 9 platforms & names", TestPlatformDetectorPlatforms);
            RunTest("1b. PlatformDetector - URL validation, playlists & clipboard filter", TestPlatformDetectorValidationAndClipboard);
            RunTest("1c. PlatformDetector - timestamps, byte formatting & multiline URLs", TestPlatformDetectorTimestampsAndExtract);

            RunTest("2. YtDlpArgBuilder - MP4 quality cap & MP3 320k", TestYtDlpArgBuilderFormatsAndAudio);
            RunTest("2b. YtDlpArgBuilder - Discord 20MB selector, adaptive 1080p/720p/480p & NVENC args", TestYtDlpArgBuilderDiscord20Mb);
            RunTest("2c. YtDlpArgBuilder - trim, SponsorBlock, cookies, speed limit & quoting", TestYtDlpArgBuilderOptionsAndQuoting);

            RunTest("3. JsonHelper - nested objects, arrays, escapes, unicode & roundtrip", TestJsonHelperValid);
            RunTest("3b. JsonHelper - malformed JSON throws FormatException", TestJsonHelperMalformed);

            RunTest("4. PresetCatalog - v1.1.0 presets, legacy discord-10mb fallback & ApplyPreset", TestPresetCatalog);

            RunTest("5. SettingsStore - v1.1.0 settings roundtrip, legacy Discord10Mb migration & CRUD", TestSettingsStore);

            RunTest("6. OutputParser - yt-dlp progress, destination, merger, ffmpeg & errors", TestOutputParser);

            RunTest("7. MetadataService - single video & playlist JSON parsing", TestMetadataServiceParsing);

            RunTest("8. LocalMediaService.SuggestOutputPath & EngineManager.Inspect", TestLocalMediaAndEngineInspect);

            RunTest("8b. v1.1.0 Metadata, Models & DownloadQueueManager Pause/Resume", TestV11ModelsAndQueuePauseResume);

            RunTest("9. Headless UI Smoke Test - MainForm(false), SettingsView & HistoryView on STA", TestHeadlessUiSmoke);

            RunTest("10. UI v2 Custom Controls, Vector Glyphs & Frameless MainForm", TestCustomControlsV2);

            Console.WriteLine("------------------------------------------");
            Console.WriteLine(string.Format("Total: {0} passed, {1} failed", _passedCount, _failedCount));
            Console.WriteLine("==========================================");

            return _failedCount == 0 ? 0 : 1;
        }

        private static void RunTest(string name, Action testAction)
        {
            try
            {
                testAction();
                _passedCount++;
                Console.WriteLine(string.Format("[PASS] {0}", name));
            }
            catch (Exception ex)
            {
                _failedCount++;
                Console.WriteLine(string.Format("[FAIL] {0}", name));
                Console.WriteLine(string.Format("       {0}: {1}", ex.GetType().Name, ex.Message));
            }
        }

        // ------------------------------------------------------------
        // 1. PlatformDetector
        // ------------------------------------------------------------
        private static void TestPlatformDetectorPlatforms()
        {
            AssertEqual(MediaPlatform.YouTube, PlatformDetector.Detect("https://www.youtube.com/watch?v=dQw4w9WgXcQ"), "YouTube watch URL");
            AssertEqual(MediaPlatform.YouTube, PlatformDetector.Detect("https://youtu.be/dQw4w9WgXcQ"), "YouTube short URL");
            AssertEqual(MediaPlatform.YouTube, PlatformDetector.Detect("https://www.youtube.com/shorts/abc123XYZ"), "YouTube shorts URL");
            AssertEqual(MediaPlatform.TikTok, PlatformDetector.Detect("https://www.tiktok.com/@creator/video/7123456789012345678"), "TikTok URL");
            AssertEqual(MediaPlatform.TwitterX, PlatformDetector.Detect("https://x.com/user/status/1800000000000000000"), "X URL");
            AssertEqual(MediaPlatform.TwitterX, PlatformDetector.Detect("https://twitter.com/user/status/1800000000000000000"), "Twitter URL");
            AssertEqual(MediaPlatform.Twitch, PlatformDetector.Detect("https://www.twitch.tv/videos/2100000000"), "Twitch VOD URL");
            AssertEqual(MediaPlatform.Instagram, PlatformDetector.Detect("https://www.instagram.com/reel/Cx123456789/"), "Instagram reel URL");
            AssertEqual(MediaPlatform.Reddit, PlatformDetector.Detect("https://www.reddit.com/r/videos/comments/abc123/demo_clip/"), "Reddit URL");
            AssertEqual(MediaPlatform.SoundCloud, PlatformDetector.Detect("https://soundcloud.com/artist-name/track-name"), "SoundCloud URL");
            AssertEqual(MediaPlatform.Kick, PlatformDetector.Detect("https://kick.com/streamername"), "Kick URL");
            AssertEqual(MediaPlatform.Generic, PlatformDetector.Detect("https://vimeo.com/123456789"), "Generic URL");
            AssertEqual(MediaPlatform.Generic, PlatformDetector.Detect("https://example.org/clip.mp4"), "Generic direct URL");

            Array allPlatforms = Enum.GetValues(typeof(MediaPlatform));
            AssertEqual(9, allPlatforms.Length, "Expected exactly 9 MediaPlatform enum values");

            char[] invalidFileChars = Path.GetInvalidFileNameChars();
            for (int i = 0; i < allPlatforms.Length; i++)
            {
                MediaPlatform p = (MediaPlatform)allPlatforms.GetValue(i);
                string display = PlatformDetector.GetPlatformDisplayName(p);
                string folder = PlatformDetector.GetPlatformFolderName(p);
                AssertTrue(!string.IsNullOrWhiteSpace(display), "Display name non-empty for " + p);
                AssertTrue(!string.IsNullOrWhiteSpace(folder), "Folder name non-empty for " + p);
                AssertEqual(-1, folder.IndexOfAny(invalidFileChars), "Folder name valid path segment for " + p);
            }
        }

        private static void TestPlatformDetectorValidationAndClipboard()
        {
            AssertTrue(PlatformDetector.IsValidHttpUrl("https://www.youtube.com/watch?v=abc"), "Valid https URL");
            AssertTrue(PlatformDetector.IsValidHttpUrl("http://example.com/media.mp4"), "Valid http URL");
            AssertFalse(PlatformDetector.IsValidHttpUrl(null), "Null URL invalid");
            AssertFalse(PlatformDetector.IsValidHttpUrl(""), "Empty URL invalid");
            AssertFalse(PlatformDetector.IsValidHttpUrl("   "), "Whitespace URL invalid");
            AssertFalse(PlatformDetector.IsValidHttpUrl("not a url"), "Plain text invalid");
            AssertFalse(PlatformDetector.IsValidHttpUrl("ftp://files.example.com/video.mp4"), "FTP scheme invalid");
            AssertFalse(PlatformDetector.IsValidHttpUrl("C:\\Users\\kroom\\video.mp4"), "Local file path invalid");

            AssertTrue(PlatformDetector.LooksLikePlaylist("https://www.youtube.com/playlist?list=PL1234567890"), "Playlist URL detected");
            AssertTrue(PlatformDetector.LooksLikePlaylist("https://www.youtube.com/watch?v=abc123&list=PL1234567890"), "Watch+list URL detected as playlist");
            AssertFalse(PlatformDetector.LooksLikePlaylist("https://www.youtube.com/watch?v=dQw4w9WgXcQ"), "Single video not playlist");

            AssertTrue(PlatformDetector.IsSupportedClipboardUrl("https://www.youtube.com/watch?v=dQw4w9WgXcQ"), "Clipboard accepts YouTube");
            AssertTrue(PlatformDetector.IsSupportedClipboardUrl("https://www.tiktok.com/@demo/video/12345"), "Clipboard accepts TikTok");
            AssertTrue(PlatformDetector.IsSupportedClipboardUrl("https://x.com/demo/status/12345"), "Clipboard accepts X");
            AssertTrue(PlatformDetector.IsSupportedClipboardUrl("https://www.instagram.com/reel/ABC123/"), "Clipboard accepts Instagram");
            AssertFalse(PlatformDetector.IsSupportedClipboardUrl("https://www.google.com/search?q=dropfetch"), "Clipboard ignores Google search");
            AssertFalse(PlatformDetector.IsSupportedClipboardUrl("https://github.com/openai"), "Clipboard ignores random non-media site");
            AssertFalse(PlatformDetector.IsSupportedClipboardUrl("just copied text"), "Clipboard ignores non-URL text");
        }

        private static void TestPlatformDetectorTimestampsAndExtract()
        {
            double sec;
            string err;

            AssertTrue(PlatformDetector.TryParseTimestamp("", out sec, out err), "Empty timestamp accepted");
            AssertTrue(string.IsNullOrEmpty(err), "Empty timestamp has no error");

            AssertTrue(PlatformDetector.TryParseTimestamp("42", out sec, out err), "Seconds-only timestamp accepted");
            AssertApprox(42.0, sec, 0.01, "42 seconds");

            AssertTrue(PlatformDetector.TryParseTimestamp("1:23", out sec, out err), "MM:SS timestamp accepted");
            AssertApprox(83.0, sec, 0.01, "1:23 = 83 seconds");

            AssertTrue(PlatformDetector.TryParseTimestamp("01:02:03", out sec, out err), "HH:MM:SS timestamp accepted");
            AssertApprox(3723.0, sec, 0.01, "01:02:03 = 3723 seconds");

            AssertFalse(PlatformDetector.TryParseTimestamp("invalid", out sec, out err), "Garbage timestamp rejected");
            AssertTrue(!string.IsNullOrEmpty(err), "Garbage timestamp provides error message");

            AssertFalse(PlatformDetector.TryParseTimestamp("-10", out sec, out err), "Negative timestamp rejected");

            string fmtShort = PlatformDetector.FormatTimestamp(83);
            AssertTrue(fmtShort.EndsWith(":23") && fmtShort.Contains("1"), "FormatTimestamp(83) => " + fmtShort);

            string fmtLong = PlatformDetector.FormatTimestamp(3723);
            AssertTrue(fmtLong.Contains("02:03") && fmtLong.Contains("1"), "FormatTimestamp(3723) => " + fmtLong);

            string bytesStr = PlatformDetector.FormatBytes(10 * 1024 * 1024);
            AssertTrue(!string.IsNullOrWhiteSpace(bytesStr) && (bytesStr.Contains("MB") || bytesStr.Contains("MiB")), "FormatBytes 10MB => " + bytesStr);

            string multiline = "Check these clips:\r\n" +
                               "https://youtu.be/abc123\r\n" +
                               "   \r\n" +
                               "not-a-valid-link\r\n" +
                               "  https://x.com/test/status/999  \r\n" +
                               "https://www.tiktok.com/@u/video/42\r\n";

            List<string> urls = PlatformDetector.ExtractUrlsFromText(multiline);
            AssertNotNull(urls, "ExtractUrlsFromText returns list");
            AssertEqual(3, urls.Count, "Extracted exactly 3 HTTP URLs");
            AssertTrue(urls.Contains("https://youtu.be/abc123"), "Contains YouTube URL");
            AssertTrue(urls.Contains("https://x.com/test/status/999"), "Contains X URL");
            AssertTrue(urls.Contains("https://www.tiktok.com/@u/video/42"), "Contains TikTok URL");
        }

        // ------------------------------------------------------------
        // 2. YtDlpArgBuilder
        // ------------------------------------------------------------
        private static void TestYtDlpArgBuilderFormatsAndAudio()
        {
            string fmt1080 = YtDlpArgBuilder.BuildFormatSelector(DownloadMode.VideoMp4, VideoQuality.Q1080p);
            AssertContains(fmt1080, "1080", "1080p format selector caps height at 1080");

            string fmt720 = YtDlpArgBuilder.BuildFormatSelector(DownloadMode.VideoMp4, VideoQuality.Q720p);
            AssertContains(fmt720, "720", "720p format selector caps height at 720");

            string fmtAudio = YtDlpArgBuilder.BuildFormatSelector(DownloadMode.AudioMp3, VideoQuality.Best);
            AssertContainsIgnoreCase(fmtAudio, "bestaudio", "MP3 format selector targets bestaudio");

            DownloadOptions mp4Opts = new DownloadOptions();
            mp4Opts.Mode = DownloadMode.VideoMp4;
            mp4Opts.Quality = VideoQuality.Q1080p;
            mp4Opts.FilenameTemplate = "%(title)s.%(ext)s";

            List<string> mp4Args = YtDlpArgBuilder.BuildDownloadArgs(
                "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
                mp4Opts,
                "C:\\Media Out",
                "C:\\Tools\\ffmpeg");

            string mp4Joined = YtDlpArgBuilder.JoinArgs(mp4Args);
            AssertContains(mp4Joined, "1080", "MP4 args include 1080 height cap");
            AssertContainsIgnoreCase(mp4Joined, "mp4", "MP4 args specify mp4 output/merge");
            AssertContains(mp4Joined, "--ffmpeg-location", "MP4 args include ffmpeg location");
            AssertContains(mp4Joined, "https://www.youtube.com/watch?v=dQw4w9WgXcQ", "MP4 args include target URL");

            DownloadOptions mp3Opts = new DownloadOptions();
            mp3Opts.Mode = DownloadMode.AudioMp3;
            mp3Opts.Quality = VideoQuality.Best;
            mp3Opts.FilenameTemplate = "%(title)s.%(ext)s";

            List<string> mp3Args = YtDlpArgBuilder.BuildDownloadArgs(
                "https://soundcloud.com/artist/song",
                mp3Opts,
                "C:\\Music",
                "C:\\Tools\\ffmpeg");

            string mp3Joined = YtDlpArgBuilder.JoinArgs(mp3Args);
            AssertTrue(mp3Args.Contains("-x") || mp3Joined.Contains("--extract-audio"), "MP3 args enable audio extraction");
            AssertContainsIgnoreCase(mp3Joined, "mp3", "MP3 args set mp3 audio format");
            AssertTrue(mp3Joined.Contains("320") || mp3Joined.Contains("--audio-quality"), "MP3 args configure 320k/audio quality");
        }

        private static void TestYtDlpArgBuilderDiscord20Mb()
        {
            // Default 20MB (19.5 MB) format selector & custom size targets
            string fmtDefault = YtDlpArgBuilder.BuildFormatSelector(DownloadMode.Discord20Mb, VideoQuality.Q1080p);
            AssertContains(fmtDefault, "filesize<19.5M", "Default Discord20Mb format selector uses 19.5M filesize cap");
            AssertContains(fmtDefault, "filesize_approx<19.5M", "Default Discord20Mb format selector uses 19.5M approx cap");
            AssertContains(fmtDefault, "height<=1080", "Discord20Mb (>= 15MB) allows 1080p fallback height");

            string fmtExplicit720 = YtDlpArgBuilder.BuildFormatSelector(DownloadMode.Discord20Mb, VideoQuality.Q720p, 19.5);
            AssertContains(fmtExplicit720, "filesize<19.5M", "Discord20Mb with 720p cap retains 19.5M cap");
            AssertContains(fmtExplicit720, "height<=720", "Discord20Mb respects explicit 720p quality cap");

            string fmtSmall10Mb = YtDlpArgBuilder.BuildFormatSelector(DownloadMode.Discord20Mb, VideoQuality.Q1080p, 9.5);
            AssertContains(fmtSmall10Mb, "filesize<9.5M", "Custom 9.5MB Discord target formats 9.5M");
            AssertContains(fmtSmall10Mb, "height<=720", "Discord target < 15MB caps fallback height at 720p");

            string fmtLarge50Mb = YtDlpArgBuilder.BuildFormatSelector(DownloadMode.Discord20Mb, VideoQuality.Q1080p, 48.0);
            AssertContains(fmtLarge50Mb, "filesize<48M", "Custom 48MB Discord target formats 48M");
            AssertContains(fmtLarge50Mb, "height<=1080", "Custom 48MB Discord target allows 1080p");

            DownloadOptions discordOpts = new DownloadOptions();
            discordOpts.Mode = DownloadMode.Discord20Mb;
            discordOpts.Quality = VideoQuality.Q1080p;
            discordOpts.DiscordTargetMb = 48.0;
            List<string> dlArgs = YtDlpArgBuilder.BuildDownloadArgs(
                "https://www.youtube.com/watch?v=discordTest",
                discordOpts,
                "C:\\Clips",
                "");
            AssertContains(YtDlpArgBuilder.JoinArgs(dlArgs), "filesize<48M", "BuildDownloadArgs passes DiscordTargetMb to format selector");

            // Bitrate calculation with 19.5 MB default
            int bitrate60s = YtDlpArgBuilder.ComputeTargetVideoBitrateKbps(60.0, 19.5, 128);
            int bitrate30s = YtDlpArgBuilder.ComputeTargetVideoBitrateKbps(30.0, 19.5, 128);
            int bitrate300s = YtDlpArgBuilder.ComputeTargetVideoBitrateKbps(300.0, 19.5, 64);
            int bitrateFallback = YtDlpArgBuilder.ComputeTargetVideoBitrateKbps(60.0, 0.0, 128);

            AssertTrue(bitrate60s >= 1800 && bitrate60s <= 3000, "60s @ 19.5MB bitrate reasonable: " + bitrate60s);
            AssertEqual(bitrate60s, bitrateFallback, "Invalid targetMaxMb falls back to 19.5MB default");
            AssertTrue(bitrate30s > bitrate60s, "Shorter clip gets higher bitrate");
            AssertTrue(bitrate60s > bitrate300s, "Longer clip gets lower bitrate");
            AssertTrue(bitrate300s >= 180, "Long clip stays above minimum floor bitrate");

            // Adaptive scaling ladder: 1080p (>= 1800 kbps) vs 720p (500..1799 kbps) vs 480p (< 500 kbps)
            List<string> ff1080 = YtDlpArgBuilder.BuildDiscordCompressFfmpegArgs(
                "C:\\Clips\\raw clip.mkv",
                "C:\\Clips\\raw clip_discord20mb.mp4",
                30.0,
                19.5);
            string joined1080 = YtDlpArgBuilder.JoinArgs(ff1080);
            AssertContains(joined1080, "raw clip.mkv", "FFmpeg Discord args include input path");
            AssertContains(joined1080, "raw clip_discord20mb.mp4", "FFmpeg Discord args include output path");
            AssertContainsIgnoreCase(joined1080, "libx264", "4-arg FFmpeg Discord overload defaults to libx264");
            AssertContains(joined1080, "-b:v", "FFmpeg Discord args pass computed video bitrate");
            AssertContains(joined1080, "min(1080,ih)", "High-bitrate 30s @ 19.5MB keeps 1080p adaptive scale");

            List<string> ff720 = YtDlpArgBuilder.BuildDiscordCompressFfmpegArgs(
                "C:\\Clips\\med.mkv",
                "C:\\Clips\\med_discord20mb.mp4",
                120.0,
                19.5);
            AssertContains(YtDlpArgBuilder.JoinArgs(ff720), "min(720,ih)", "Medium-bitrate 120s @ 19.5MB scales to 720p");

            List<string> ff480 = YtDlpArgBuilder.BuildDiscordCompressFfmpegArgs(
                "C:\\Clips\\long.mkv",
                "C:\\Clips\\long_discord20mb.mp4",
                400.0,
                19.5);
            AssertContains(YtDlpArgBuilder.JoinArgs(ff480), "min(480,ih)", "Low-bitrate 400s @ 19.5MB scales to 480p");

            // Hardware GPU encoder overload (NVENC / AMF / QSV)
            List<string> nvencArgs = YtDlpArgBuilder.BuildDiscordCompressFfmpegArgs(
                "C:\\Clips\\gpu.mkv",
                "C:\\Clips\\gpu_discord20mb.mp4",
                30.0,
                19.5,
                "h264_nvenc");
            string nvencJoined = YtDlpArgBuilder.JoinArgs(nvencArgs);
            AssertContains(nvencJoined, "h264_nvenc", "NVENC args select h264_nvenc");
            AssertContains(nvencJoined, "-preset p4", "NVENC args set preset p4");
            AssertContains(nvencJoined, "-rc vbr", "NVENC args set VBR rate control");
            AssertContains(nvencJoined, "-maxrate", "NVENC args include maxrate");
            AssertContains(nvencJoined, "-bufsize", "NVENC args include bufsize");
            AssertContains(nvencJoined, "+faststart", "NVENC args include +faststart");
            AssertFalse(nvencJoined.IndexOf("libx264", StringComparison.OrdinalIgnoreCase) >= 0, "NVENC args do not use libx264");

            List<string> amfArgs = YtDlpArgBuilder.BuildDiscordCompressFfmpegArgs(
                "C:\\Clips\\gpu.mkv",
                "C:\\Clips\\gpu_discord20mb.mp4",
                30.0,
                19.5,
                "h264_amf");
            string amfJoined = YtDlpArgBuilder.JoinArgs(amfArgs);
            AssertContains(amfJoined, "h264_amf", "AMF args select h264_amf");
            AssertContains(amfJoined, "vbr_peak", "AMF args set vbr_peak");

            List<string> qsvArgs = YtDlpArgBuilder.BuildDiscordCompressFfmpegArgs(
                "C:\\Clips\\gpu.mkv",
                "C:\\Clips\\gpu_discord20mb.mp4",
                30.0,
                19.5,
                "h264_qsv");
            string qsvJoined = YtDlpArgBuilder.JoinArgs(qsvArgs);
            AssertContains(qsvJoined, "h264_qsv", "QSV args select h264_qsv");
            AssertContains(qsvJoined, "faster", "QSV args set preset faster");
        }

        private static void TestYtDlpArgBuilderOptionsAndQuoting()
        {
            DownloadOptions opts = new DownloadOptions();
            opts.Mode = DownloadMode.VideoMp4;
            opts.Quality = VideoQuality.Q720p;
            opts.TrimStart = "00:10";
            opts.TrimEnd = "00:45";
            opts.SponsorBlockRemove = true;
            opts.CookiesFrom = BrowserCookieSource.Chrome;
            opts.SpeedLimitMBps = 4.5;
            opts.AllowPlaylist = false;

            List<string> args = YtDlpArgBuilder.BuildDownloadArgs(
                "https://www.youtube.com/watch?v=test123",
                opts,
                "C:\\Downloads",
                "");

            string joined = YtDlpArgBuilder.JoinArgs(args);
            AssertContains(joined, "--download-sections", "Trim adds --download-sections");
            AssertTrue(joined.Contains("00:10") || joined.Contains("10"), "Trim includes start timestamp");
            AssertTrue(joined.Contains("00:45") || joined.Contains("45"), "Trim includes end timestamp");
            AssertContains(joined, "--sponsorblock-remove", "SponsorBlock adds --sponsorblock-remove");
            AssertContains(joined, "--cookies-from-browser", "Cookies adds --cookies-from-browser");
            AssertContainsIgnoreCase(joined, "chrome", "Cookies specifies chrome");
            AssertTrue(joined.Contains("--limit-rate") || args.Contains("-r"), "Speed limit adds rate flag");

            List<string> metaArgs = YtDlpArgBuilder.BuildMetadataArgs(
                "https://www.youtube.com/watch?v=test123",
                BrowserCookieSource.Firefox,
                false);
            string metaJoined = YtDlpArgBuilder.JoinArgs(metaArgs);
            AssertContains(metaJoined, "--cookies-from-browser", "Metadata args include cookies flag");
            AssertContainsIgnoreCase(metaJoined, "firefox", "Metadata args include firefox");
            AssertContains(metaJoined, "--no-playlist", "Metadata args respect allowPlaylist=false");

            // Quoting tests
            AssertEqual("--no-playlist", YtDlpArgBuilder.QuoteArg("--no-playlist"), "Simple arg stays unquoted");
            string spaced = YtDlpArgBuilder.QuoteArg("C:\\My Videos\\clip 1.mp4");
            AssertTrue(spaced.StartsWith("\"") && spaced.EndsWith("\""), "Spaced arg wrapped in quotes");
            AssertContains(spaced, "My Videos", "Spaced arg preserves content");

            string quoted = YtDlpArgBuilder.QuoteArg("title \"special\"");
            AssertTrue(quoted.StartsWith("\"") && quoted.EndsWith("\""), "Embedded quote arg wrapped in quotes");
            AssertContains(quoted, "\\\"", "Embedded quotes are escaped");

            AssertEqual("\"\"", YtDlpArgBuilder.QuoteArg(""), "Empty arg becomes empty quotes");
        }

        // ------------------------------------------------------------
        // 3. JsonHelper
        // ------------------------------------------------------------
        private static void TestJsonHelperValid()
        {
            string sample = "{" +
                "\"app\":\"DropFetch\"," +
                "\"count\":42," +
                "\"ratio\":3.75," +
                "\"enabled\":true," +
                "\"disabled\":false," +
                "\"nothing\":null," +
                "\"escaped\":\"Line1\\nLine2\\t\\\"Q\\\"\\\\End\"," +
                "\"unicode\":\"\\u0041\\u0042\\u0645\"," +
                "\"items\":[1, \"two\", {\"deep\":99}]" +
                "}";

            object parsedObj = JsonHelper.Parse(sample);
            Dictionary<string, object> dict = parsedObj as Dictionary<string, object>;
            AssertNotNull(dict, "Root parsed as Dictionary<string, object>");

            AssertEqual("DropFetch", JsonHelper.GetString(dict, "app", ""), "GetString");
            AssertEqual(42L, JsonHelper.GetLong(dict, "count", 0), "GetLong");
            AssertApprox(3.75, JsonHelper.GetDouble(dict, "ratio", 0.0), 0.0001, "GetDouble");
            AssertTrue(JsonHelper.GetBool(dict, "enabled", false), "GetBool true");
            AssertFalse(JsonHelper.GetBool(dict, "disabled", true), "GetBool false");
            AssertTrue(dict.ContainsKey("nothing") && dict["nothing"] == null, "Null literal parsed as null");

            AssertEqual("Line1\nLine2\t\"Q\"\\End", JsonHelper.GetString(dict, "escaped", ""), "Escape sequences decoded");
            AssertEqual("AB\u0645", JsonHelper.GetString(dict, "unicode", ""), "Unicode \\uXXXX decoded");

            AssertEqual("fallback", JsonHelper.GetString(dict, "missingKey", "fallback"), "Missing string fallback");
            AssertEqual(7L, JsonHelper.GetLong(dict, "missingKey", 7L), "Missing long fallback");

            List<object> items = dict["items"] as List<object>;
            AssertNotNull(items, "Nested array parsed as List<object>");
            AssertEqual(3, items.Count, "Array has 3 elements");

            Dictionary<string, object> deepObj = items[2] as Dictionary<string, object>;
            AssertNotNull(deepObj, "Nested object inside array");
            AssertEqual(99L, JsonHelper.GetLong(deepObj, "deep", 0), "Nested object value");

            // Serialize -> Parse roundtrip
            string serialized = JsonHelper.Serialize(dict, true);
            AssertTrue(!string.IsNullOrWhiteSpace(serialized), "Serialized JSON non-empty");
            Dictionary<string, object> roundtrip = JsonHelper.Parse(serialized) as Dictionary<string, object>;
            AssertNotNull(roundtrip, "Roundtrip JSON parses back to dictionary");
            AssertEqual("DropFetch", JsonHelper.GetString(roundtrip, "app", ""), "Roundtrip app name");
            AssertEqual("Line1\nLine2\t\"Q\"\\End", JsonHelper.GetString(roundtrip, "escaped", ""), "Roundtrip escaped text");
            AssertEqual(42L, JsonHelper.GetLong(roundtrip, "count", 0), "Roundtrip integer");

            string esc = JsonHelper.EscapeString("a\"b\\c\nd");
            AssertContains(esc, "\\\"", "EscapeString escapes quotes");
            AssertContains(esc, "\\\\", "EscapeString escapes backslash");
            AssertContains(esc, "\\n", "EscapeString escapes newline");
        }

        private static void TestJsonHelperMalformed()
        {
            AssertThrowsFormatException("{bad json", "Unquoted key throws FormatException");
            AssertThrowsFormatException("[1, 2,", "Unterminated array throws FormatException");
            AssertThrowsFormatException("\"unterminated string", "Unterminated string throws FormatException");
            AssertThrowsFormatException("", "Empty string throws FormatException");
            AssertThrowsFormatException("{\"a\": }", "Missing value throws FormatException");
        }

        private static void AssertThrowsFormatException(string badJson, string message)
        {
            bool threw = false;
            try
            {
                JsonHelper.Parse(badJson);
            }
            catch (FormatException)
            {
                threw = true;
            }
            AssertTrue(threw, message);
        }

        // ------------------------------------------------------------
        // 4. PresetCatalog
        // ------------------------------------------------------------
        private static void TestPresetCatalog()
        {
            IList<PresetDefinition> all = PresetCatalog.All;
            AssertNotNull(all, "PresetCatalog.All is not null");
            AssertTrue(all.Count >= 4, "PresetCatalog contains at least 4 presets");

            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool hasMp4 = false;
            bool hasMp3 = false;
            bool hasDiscord = false;

            for (int i = 0; i < all.Count; i++)
            {
                PresetDefinition p = all[i];
                AssertNotNull(p, "Preset item non-null");
                AssertTrue(!string.IsNullOrWhiteSpace(p.Id), "Preset Id non-empty");
                AssertTrue(!string.IsNullOrWhiteSpace(p.Name), "Preset Name non-empty");
                AssertTrue(!string.IsNullOrWhiteSpace(p.ShortBadge), "Preset ShortBadge non-empty");
                AssertTrue(ids.Add(p.Id), "Preset Id unique: " + p.Id);

                if (p.Mode == DownloadMode.VideoMp4) hasMp4 = true;
                if (p.Mode == DownloadMode.AudioMp3) hasMp3 = true;
                if (p.Mode == DownloadMode.Discord20Mb) hasDiscord = true;
            }

            AssertTrue(hasMp4, "Catalog includes VideoMp4 preset");
            AssertTrue(hasMp3, "Catalog includes AudioMp3 preset");
            AssertTrue(hasDiscord, "Catalog includes Discord20Mb preset");

            PresetDefinition discordPreset = PresetCatalog.GetById("discord-20mb");
            AssertNotNull(discordPreset, "GetById('discord-20mb') returns preset");
            AssertEqual("discord-20mb", discordPreset.Id, "Discord preset Id is discord-20mb");
            AssertEqual("20MB", discordPreset.ShortBadge, "Discord preset ShortBadge is 20MB");
            AssertEqual(DownloadMode.Discord20Mb, discordPreset.Mode, "Discord preset mode is Discord20Mb");
            AssertEqual(VideoQuality.Q1080p, discordPreset.Quality, "Discord preset quality is Q1080p");

            PresetDefinition legacyDiscord = PresetCatalog.GetById("discord-10mb");
            AssertNotNull(legacyDiscord, "Legacy GetById('discord-10mb') maps cleanly");
            AssertEqual("discord-20mb", legacyDiscord.Id, "Legacy discord-10mb falls back to discord-20mb");
            AssertEqual(DownloadMode.Discord20Mb, legacyDiscord.Mode, "Legacy discord-10mb mode is Discord20Mb");

            PresetDefinition legacyUpper = PresetCatalog.GetById("DISCORD-10MB");
            AssertEqual("discord-20mb", legacyUpper.Id, "Legacy discord-10mb mapping is case-insensitive");

            PresetDefinition fallback = PresetCatalog.GetById("totally-unknown-preset-id");
            AssertNotNull(fallback, "GetById fallback returns non-null preset");
            AssertEqual("1080p-mp4", fallback.Id, "Unknown preset falls back to 1080p-mp4");
            AssertEqual(DownloadMode.VideoMp4, fallback.Mode, "1080p-mp4 mode is VideoMp4");
            AssertEqual(VideoQuality.Q1080p, fallback.Quality, "1080p-mp4 quality is Q1080p");

            DownloadOptions opts = new DownloadOptions();
            opts.Mode = DownloadMode.Gif;
            opts.Quality = VideoQuality.Q480p;

            PresetCatalog.ApplyPreset(fallback, opts);
            AssertEqual(fallback.Mode, opts.Mode, "ApplyPreset updates Mode");
            AssertEqual(fallback.Quality, opts.Quality, "ApplyPreset updates Quality");
        }

        // ------------------------------------------------------------
        // 5. SettingsStore
        // ------------------------------------------------------------
        private static void TestSettingsStore()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "DropFetch_TestStore_" + Guid.NewGuid().ToString("N"));
            try
            {
                SettingsStore store = new SettingsStore(tempDir);
                AssertEqual(tempDir, store.DataDirectory, "DataDirectory matches custom temp dir");

                AppSettings defaults = store.LoadSettings();
                AssertNotNull(defaults, "Default settings loaded");
                AssertTrue(defaults.MaxConcurrentDownloads >= 1 && defaults.MaxConcurrentDownloads <= 4, "Default concurrency in 1..4");
                AssertApprox(AppMeta.DefaultDiscordTargetMb, defaults.DefaultDiscordTargetMb, 0.01, "Default Discord target is 19.5 MB");
                AssertTrue(defaults.PreferHardwareEncoding, "Default PreferHardwareEncoding is true");

                AppSettings modified = defaults.Clone();
                modified.OutputDirectory = Path.Combine(tempDir, "MyDownloads");
                modified.AutoSortByPlatform = true;
                modified.FilenameTemplate = "%(uploader)s - %(title)s.%(ext)s";
                modified.MaxConcurrentDownloads = 3;
                modified.SpeedLimitMBps = 12.5;
                modified.DefaultDiscordTargetMb = 48.0;
                modified.PreferHardwareEncoding = false;
                modified.DefaultCookies = BrowserCookieSource.Edge;
                modified.DefaultSponsorBlock = true;
                modified.ClipboardWatcherEnabled = false;
                modified.CopyFileOnComplete = true;
                modified.OpenFolderOnQueueFinish = true;
                modified.MinimizeToTray = true;
                modified.TrayNotifications = false;
                modified.LastPresetId = "discord-20mb";

                store.SaveSettings(modified);
                AssertTrue(File.Exists(store.SettingsFilePath), "Settings JSON written to disk");

                SettingsStore reloadedStore = new SettingsStore(tempDir);
                AppSettings loaded = reloadedStore.LoadSettings();

                AssertEqual(modified.OutputDirectory, loaded.OutputDirectory, "Roundtrip OutputDirectory");
                AssertEqual(modified.AutoSortByPlatform, loaded.AutoSortByPlatform, "Roundtrip AutoSortByPlatform");
                AssertEqual(modified.FilenameTemplate, loaded.FilenameTemplate, "Roundtrip FilenameTemplate");
                AssertEqual(modified.MaxConcurrentDownloads, loaded.MaxConcurrentDownloads, "Roundtrip MaxConcurrentDownloads");
                AssertApprox(modified.SpeedLimitMBps, loaded.SpeedLimitMBps, 0.01, "Roundtrip SpeedLimitMBps");
                AssertApprox(modified.DefaultDiscordTargetMb, loaded.DefaultDiscordTargetMb, 0.01, "Roundtrip DefaultDiscordTargetMb");
                AssertEqual(modified.PreferHardwareEncoding, loaded.PreferHardwareEncoding, "Roundtrip PreferHardwareEncoding");
                AssertEqual(modified.DefaultCookies, loaded.DefaultCookies, "Roundtrip DefaultCookies");
                AssertEqual(modified.DefaultSponsorBlock, loaded.DefaultSponsorBlock, "Roundtrip DefaultSponsorBlock");
                AssertEqual(modified.ClipboardWatcherEnabled, loaded.ClipboardWatcherEnabled, "Roundtrip ClipboardWatcherEnabled");
                AssertEqual(modified.CopyFileOnComplete, loaded.CopyFileOnComplete, "Roundtrip CopyFileOnComplete");
                AssertEqual(modified.OpenFolderOnQueueFinish, loaded.OpenFolderOnQueueFinish, "Roundtrip OpenFolderOnQueueFinish");
                AssertEqual(modified.MinimizeToTray, loaded.MinimizeToTray, "Roundtrip MinimizeToTray");
                AssertEqual(modified.TrayNotifications, loaded.TrayNotifications, "Roundtrip TrayNotifications");
                AssertEqual(modified.LastPresetId, loaded.LastPresetId, "Roundtrip LastPresetId");

                // Legacy v1.0 settings.json migration: lastPresetId "discord-10mb" -> "discord-20mb"
                File.WriteAllText(store.SettingsFilePath, "{\"lastPresetId\":\"discord-10mb\",\"maxConcurrentDownloads\":2}");
                AppSettings migratedSettings = reloadedStore.LoadSettings();
                AssertEqual("discord-20mb", migratedSettings.LastPresetId, "Legacy settings lastPresetId migrates discord-10mb -> discord-20mb");

                // Legacy v1.0 history.json migration: mode "Discord10Mb" -> DownloadMode.Discord20Mb
                string legacyHistoryJson = "[" +
                    "{" +
                    "\"id\":\"legacy-10mb\"," +
                    "\"url\":\"https://www.tiktok.com/@legacy/video/111\"," +
                    "\"platform\":\"TikTok\"," +
                    "\"title\":\"Legacy Discord Clip\"," +
                    "\"mode\":\"Discord10Mb\"," +
                    "\"quality\":\"Q720p\"," +
                    "\"outputFilePath\":\"C:\\\\Out\\\\legacy.mp4\"," +
                    "\"fileSizeBytes\":8000000," +
                    "\"completedAtUtc\":\"2026-01-01T00:00:00Z\"" +
                    "}" +
                    "]";
                File.WriteAllText(store.HistoryFilePath, legacyHistoryJson);
                List<HistoryEntry> migratedHistory = reloadedStore.LoadHistory();
                AssertEqual(1, migratedHistory.Count, "Legacy history entry loaded cleanly");
                AssertEqual("legacy-10mb", migratedHistory[0].Id, "Legacy history entry Id preserved");
                AssertEqual(DownloadMode.Discord20Mb, migratedHistory[0].Mode, "Legacy Discord10Mb mode migrates to Discord20Mb");
                store.ClearHistory();

                // History CRUD
                AssertEqual(0, store.LoadHistory().Count, "Initial history empty");

                HistoryEntry h1 = new HistoryEntry();
                h1.Id = "job-1";
                h1.Url = "https://www.youtube.com/watch?v=aaa";
                h1.Platform = MediaPlatform.YouTube;
                h1.Title = "Alpha Tutorial";
                h1.Mode = DownloadMode.VideoMp4;
                h1.Quality = VideoQuality.Q1080p;
                h1.OutputFilePath = "C:\\Out\\alpha.mp4";
                h1.FileSizeBytes = 1024000;
                h1.CompletedAtUtc = DateTime.UtcNow.ToString("o");

                HistoryEntry h2 = new HistoryEntry();
                h2.Id = "job-2";
                h2.Url = "https://www.tiktok.com/@x/video/222";
                h2.Platform = MediaPlatform.TikTok;
                h2.Title = "Beta Funny Clip";
                h2.Mode = DownloadMode.Discord20Mb;
                h2.Quality = VideoQuality.Q1080p;
                h2.OutputFilePath = "C:\\Out\\beta.mp4";
                h2.FileSizeBytes = 512000;
                h2.CompletedAtUtc = DateTime.UtcNow.ToString("o");

                HistoryEntry h3 = new HistoryEntry();
                h3.Id = "job-3";
                h3.Url = "https://www.youtube.com/watch?v=ccc";
                h3.Platform = MediaPlatform.YouTube;
                h3.Title = "Gamma Music Mix";
                h3.Mode = DownloadMode.AudioMp3;
                h3.Quality = VideoQuality.Best;
                h3.OutputFilePath = "C:\\Out\\gamma.mp3";
                h3.FileSizeBytes = 2048000;
                h3.CompletedAtUtc = DateTime.UtcNow.ToString("o");

                store.AppendHistory(h1);
                store.AppendHistory(h2);
                store.AppendHistory(h3);

                AssertEqual(3, store.LoadHistory().Count, "History has 3 entries after append");
                AssertEqual(1, store.SearchHistory("Beta", null).Count, "Search by text finds Beta");
                AssertEqual(2, store.SearchHistory("", MediaPlatform.YouTube).Count, "Search by platform finds 2 YouTube items");
                AssertEqual(1, store.SearchHistory("Gamma", MediaPlatform.YouTube).Count, "Search by text + platform finds 1");
                AssertEqual(0, store.SearchHistory("Gamma", MediaPlatform.TikTok).Count, "Mismatched platform filter returns 0");

                store.RemoveHistory("job-2");
                AssertEqual(2, store.LoadHistory().Count, "RemoveHistory removes 1 entry");

                store.ClearHistory();
                AssertEqual(0, store.LoadHistory().Count, "ClearHistory empties history");

                // AutoSortByPlatform subfolder routing
                DownloadOptions sortOff = new DownloadOptions();
                sortOff.OutputDirectory = Path.Combine(tempDir, "OutBase");
                sortOff.AutoSortByPlatform = false;
                string resolvedOff = store.ResolveOutputDirectory(sortOff, MediaPlatform.YouTube);
                AssertEqual(Path.GetFullPath(sortOff.OutputDirectory), Path.GetFullPath(resolvedOff), "AutoSort off uses base dir");

                DownloadOptions sortOn = new DownloadOptions();
                sortOn.OutputDirectory = Path.Combine(tempDir, "OutBase");
                sortOn.AutoSortByPlatform = true;
                string resolvedOn = store.ResolveOutputDirectory(sortOn, MediaPlatform.YouTube);
                string expectedSub = Path.Combine(sortOn.OutputDirectory, PlatformDetector.GetPlatformFolderName(MediaPlatform.YouTube));
                AssertEqual(Path.GetFullPath(expectedSub), Path.GetFullPath(resolvedOn), "AutoSort on appends platform subfolder");
            }
            finally
            {
                TryDeleteDirectory(tempDir);
            }
        }

        // ------------------------------------------------------------
        // 6. OutputParser
        // ------------------------------------------------------------
        private static void TestOutputParser()
        {
            ParsedLineUpdate prog = OutputParser.ParseYtDlpLine("[download]  45.2% of   52.34MiB at    8.45MiB/s ETA 00:04");
            AssertNotNull(prog, "Progress update not null");
            AssertTrue(prog.HasProgress, "Detected download progress");
            AssertApprox(45.2, prog.ProgressPercent, 0.05, "Progress percent 45.2");
            AssertContains(prog.SizeText ?? "", "52.34", "Parsed size text");
            AssertContains(prog.SpeedText ?? "", "8.45", "Parsed speed text");
            AssertContains(prog.EtaText ?? "", "00:04", "Parsed ETA text");

            ParsedLineUpdate dest = OutputParser.ParseYtDlpLine("[download] Destination: C:\\Downloads\\Test Clip [abc].mp4");
            AssertNotNull(dest, "Destination update not null");
            AssertEqual("C:\\Downloads\\Test Clip [abc].mp4", dest.DestinationPath, "Parsed download Destination path");

            ParsedLineUpdate merger = OutputParser.ParseYtDlpLine("[Merger] Merging formats into \"C:\\Downloads\\Merged Final.mp4\"");
            AssertNotNull(merger, "Merger update not null");
            AssertTrue(merger.IsPostProcessing, "Merger sets IsPostProcessing");
            AssertEqual("C:\\Downloads\\Merged Final.mp4", merger.DestinationPath, "Merger extracts destination path");

            double t1 = OutputParser.ParseFfmpegTimeSeconds("frame=  120 fps= 30 q=28.0 size=     512kB time=00:01:23.45 bitrate= 512.0kbits/s speed=2.0x");
            AssertApprox(83.45, t1, 0.05, "FFmpeg time=00:01:23.45 parsed");

            double t2 = OutputParser.ParseFfmpegTimeSeconds("frame=   10 time=01:02:03.50 bitrate=100.0kbits/s");
            AssertApprox(3723.50, t2, 0.05, "FFmpeg time=01:02:03.50 parsed");

            double tMissing = OutputParser.ParseFfmpegTimeSeconds("ffmpeg version 6.1 Copyright (c) 2000-2023");
            AssertTrue(tMissing < 0, "Missing FFmpeg time returns negative");

            string errPrivate = OutputParser.ExtractFriendlyError("ERROR: [youtube] xyz: Sign in to confirm your age. This video may be inappropriate.");
            AssertTrue(!string.IsNullOrWhiteSpace(errPrivate), "Friendly error for age/sign-in non-empty");

            string errUnavail = OutputParser.ExtractFriendlyError("ERROR: Video unavailable");
            AssertTrue(!string.IsNullOrWhiteSpace(errUnavail), "Friendly error for unavailable video non-empty");
        }

        // ------------------------------------------------------------
        // 7. MetadataService.ParseYtDlpJson
        // ------------------------------------------------------------
        private static void TestMetadataServiceParsing()
        {
            string tempBin = Path.Combine(Path.GetTempPath(), "DropFetch_TestMeta_" + Guid.NewGuid().ToString("N"));
            try
            {
                EngineManager engine = new EngineManager(tempBin);
                MetadataService metadata = new MetadataService(engine);

                string videoJson = "{" +
                    "\"id\":\"dQw4w9WgXcQ\"," +
                    "\"title\":\"Never Gonna Give You Up\"," +
                    "\"uploader\":\"Rick Astley\"," +
                    "\"duration\":212.5," +
                    "\"thumbnail\":\"https://i.ytimg.com/vi/dQw4w9WgXcQ/maxresdefault.jpg\"," +
                    "\"height\":1080," +
                    "\"filesize_approx\":42000000," +
                    "\"webpage_url\":\"https://www.youtube.com/watch?v=dQw4w9WgXcQ\"," +
                    "\"formats\":[{\"height\":720},{\"height\":1080}]" +
                    "}";

                MediaInfo video = metadata.ParseYtDlpJson(videoJson, "https://youtu.be/dQw4w9WgXcQ");
                AssertNotNull(video, "Parsed single video MediaInfo");
                AssertEqual("Never Gonna Give You Up", video.Title, "Video title");
                AssertEqual("Rick Astley", video.Uploader, "Video uploader");
                AssertApprox(212.5, video.DurationSeconds, 0.01, "Video duration");
                AssertEqual(1080, video.MaxHeight, "Video max height");
                AssertFalse(video.IsPlaylist, "Single video IsPlaylist=false");
                AssertEqual(MediaPlatform.YouTube, video.Platform, "Video platform YouTube");
                AssertContains(video.ThumbnailUrl, "dQw4w9WgXcQ", "Video thumbnail URL");

                string playlistJson = "{" +
                    "\"_type\":\"playlist\"," +
                    "\"title\":\"Top Gaming Clips\"," +
                    "\"uploader\":\"CuratorChannel\"," +
                    "\"webpage_url\":\"https://www.youtube.com/playlist?list=PL999\"," +
                    "\"entries\":[" +
                    "{\"id\":\"a1\",\"title\":\"Clip 1\",\"duration\":45}," +
                    "{\"id\":\"a2\",\"title\":\"Clip 2\",\"duration\":60}," +
                    "{\"id\":\"a3\",\"title\":\"Clip 3\",\"duration\":30}" +
                    "]" +
                    "}";

                MediaInfo playlist = metadata.ParseYtDlpJson(playlistJson, "https://www.youtube.com/playlist?list=PL999");
                AssertNotNull(playlist, "Parsed playlist MediaInfo");
                AssertTrue(playlist.IsPlaylist, "Playlist IsPlaylist=true");
                AssertEqual(3, playlist.PlaylistCount, "Playlist entry count == 3");
                AssertEqual("Top Gaming Clips", playlist.Title, "Playlist title");
                AssertEqual(MediaPlatform.YouTube, playlist.Platform, "Playlist platform");
            }
            finally
            {
                TryDeleteDirectory(tempBin);
            }
        }

        // ------------------------------------------------------------
        // 8. LocalMediaService & EngineManager.Inspect
        // ------------------------------------------------------------
        private static void TestLocalMediaAndEngineInspect()
        {
            string tempBin = Path.Combine(Path.GetTempPath(), "DropFetch_EmptyBin_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempBin);
            try
            {
                EngineManager engine = new EngineManager(tempBin);
                AssertEqual(tempBin, engine.BinDirectory, "EngineManager uses custom bin dir");

                EngineStatus status = engine.Inspect();
                AssertNotNull(status, "EngineStatus non-null");
                AssertNotNull(status.YtDlpPath, "YtDlpPath non-null");
                AssertNotNull(status.FfmpegPath, "FfmpegPath non-null");
                AssertEqual(status.HasYtDlp && status.HasFfmpeg, status.IsReady, "IsReady matches HasYtDlp && HasFfmpeg");

                if (status.HasYtDlp)
                {
                    AssertFalse(status.YtDlpPath.StartsWith(tempBin, StringComparison.OrdinalIgnoreCase), "Empty bin dir cannot host yt-dlp");
                }
                if (status.HasFfmpeg)
                {
                    AssertFalse(status.FfmpegPath.StartsWith(tempBin, StringComparison.OrdinalIgnoreCase), "Empty bin dir cannot host ffmpeg");
                }

                using (LocalMediaService local = new LocalMediaService(engine))
                {
                    string inputMp4 = "C:\\Temp\\gameplay.mp4";

                    string discordOut = local.SuggestOutputPath(inputMp4, LocalToolAction.Discord20Mb);
                    AssertTrue(discordOut.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase), "Discord20Mb suggests .mp4");
                    AssertContainsIgnoreCase(discordOut, "_discord20mb", "Discord20Mb uses _discord20mb suffix");
                    AssertTrue(!string.Equals(discordOut, inputMp4, StringComparison.OrdinalIgnoreCase), "Discord20Mb does not overwrite input");

                    LocalToolRequest defaultReq = new LocalToolRequest();
                    AssertEqual(LocalToolAction.Discord20Mb, defaultReq.Action, "LocalToolRequest defaults to Discord20Mb");
                    AssertApprox(AppMeta.DefaultDiscordTargetMb, defaultReq.TargetMaxMegabytes, 0.01, "LocalToolRequest defaults to 19.5 MB");
                    AssertTrue(defaultReq.PreferHardwareEncoding, "LocalToolRequest defaults PreferHardwareEncoding=true");

                    string mp3Out = local.SuggestOutputPath(inputMp4, LocalToolAction.ExtractMp3);
                    AssertTrue(mp3Out.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase), "ExtractMp3 suggests .mp3");

                    string wavOut = local.SuggestOutputPath(inputMp4, LocalToolAction.ExtractWav);
                    AssertTrue(wavOut.EndsWith(".wav", StringComparison.OrdinalIgnoreCase), "ExtractWav suggests .wav");

                    string gifOut = local.SuggestOutputPath(inputMp4, LocalToolAction.MakeGif);
                    AssertTrue(gifOut.EndsWith(".gif", StringComparison.OrdinalIgnoreCase), "MakeGif suggests .gif");

                    string trimOut = local.SuggestOutputPath(inputMp4, LocalToolAction.LosslessTrim);
                    AssertTrue(!string.Equals(trimOut, inputMp4, StringComparison.OrdinalIgnoreCase), "LosslessTrim does not overwrite input");

                    string convOut = local.SuggestOutputPath("C:\\Temp\\recording.mkv", LocalToolAction.ConvertMp4);
                    AssertTrue(convOut.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase), "ConvertMp4 suggests .mp4");
                }
            }
            finally
            {
                TryDeleteDirectory(tempBin);
            }
        }

        // ------------------------------------------------------------
        // 8b. v1.1.0 Metadata, Models & DownloadQueueManager Pause/Resume
        // ------------------------------------------------------------
        private static void TestV11ModelsAndQueuePauseResume()
        {
            AssertEqual("1.1.1", AppMeta.Version, "AppMeta.Version is 1.1.1");
            AssertApprox(19.5, AppMeta.DefaultDiscordTargetMb, 0.001, "AppMeta.DefaultDiscordTargetMb is 19.5");

            DownloadOptions opts = new DownloadOptions();
            AssertApprox(19.5, opts.DiscordTargetMb, 0.001, "DownloadOptions.DiscordTargetMb defaults to 19.5");
            AssertTrue(opts.PreferHardwareEncoding, "DownloadOptions.PreferHardwareEncoding defaults to true");

            opts.DiscordTargetMb = 96.0;
            opts.PreferHardwareEncoding = false;
            DownloadOptions cloned = opts.Clone();
            AssertApprox(96.0, cloned.DiscordTargetMb, 0.001, "DownloadOptions.Clone copies DiscordTargetMb");
            AssertFalse(cloned.PreferHardwareEncoding, "DownloadOptions.Clone copies PreferHardwareEncoding");

            string tempDir = Path.Combine(Path.GetTempPath(), "DropFetch_QueuePause_" + Guid.NewGuid().ToString("N"));
            string tempBin = Path.Combine(tempDir, "bin");
            Directory.CreateDirectory(tempBin);
            try
            {
                SettingsStore store = new SettingsStore(tempDir);
                EngineManager engine = new EngineManager(tempBin);

                using (DownloadQueueManager queue = new DownloadQueueManager(engine, store))
                {
                    int queueChangedEvents = 0;
                    queue.QueueChanged += delegate { queueChangedEvents++; };

                    AssertFalse(queue.IsPaused, "Queue starts unpaused");

                    queue.PauseQueue();
                    AssertTrue(queue.IsPaused, "PauseQueue sets IsPaused=true");
                    AssertTrue(queueChangedEvents >= 1, "PauseQueue raises QueueChanged");

                    DownloadOptions jobOpts = new DownloadOptions();
                    jobOpts.Mode = DownloadMode.Discord20Mb;
                    jobOpts.OutputDirectory = tempDir;

                    DownloadJob queuedJob = queue.Enqueue("https://www.youtube.com/watch?v=dQw4w9WgXcQ", jobOpts, null);
                    Thread.Sleep(80);
                    AssertEqual(JobStatus.Queued, queuedJob.Status, "Paused queue keeps enqueued job in Queued state");
                    AssertEqual(0, queue.ActiveCount, "Paused queue has 0 active jobs");
                    AssertEqual(1, queue.QueuedCount, "Paused queue has 1 queued job");

                    AssertTrue(queue.RemoveJob(queuedJob.Id), "RemoveJob removes paused queued job");
                    AssertEqual(0, queue.QueuedCount, "Queue empty after removing paused job");

                    int beforeResume = queueChangedEvents;
                    queue.ResumeQueue();
                    AssertFalse(queue.IsPaused, "ResumeQueue sets IsPaused=false");
                    AssertTrue(queueChangedEvents > beforeResume, "ResumeQueue raises QueueChanged");

                    AssertEqual(0, queue.RetryAllFailed(), "RetryAllFailed returns 0 when no failed jobs");
                }
            }
            finally
            {
                TryDeleteDirectory(tempDir);
            }
        }

        // ------------------------------------------------------------
        // 9. Headless UI Smoke Test
        // ------------------------------------------------------------
        private static void TestHeadlessUiSmoke()
        {
            Exception captured = null;
            string tempDir = Path.Combine(Path.GetTempPath(), "DropFetch_UiSmoke_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            Thread staThread = new Thread(new ThreadStart(delegate
            {
                try
                {
                    Application.EnableVisualStyles();

                    // Smoke test SettingsView & HistoryView (including Discord20Mb row) in isolation
                    SettingsStore store = new SettingsStore(tempDir);
                    HistoryEntry discordHistory = new HistoryEntry();
                    discordHistory.Id = "smoke-discord-20mb";
                    discordHistory.Url = "https://www.youtube.com/watch?v=smoke";
                    discordHistory.Platform = MediaPlatform.YouTube;
                    discordHistory.Title = "Discord 20MB Smoke Clip";
                    discordHistory.Mode = DownloadMode.Discord20Mb;
                    discordHistory.Quality = VideoQuality.Q1080p;
                    discordHistory.OutputFilePath = Path.Combine(tempDir, "smoke_discord20mb.mp4");
                    discordHistory.FileSizeBytes = 12 * 1024 * 1024;
                    store.AppendHistory(discordHistory);

                    EngineManager engine = new EngineManager(Path.Combine(tempDir, "bin"));
                    using (Form host = new Form())
                    using (SettingsView settingsView = new SettingsView(store, engine, new AppSettings()))
                    using (HistoryView historyView = new HistoryView(store))
                    {
                        host.Size = new Size(960, 700);
                        host.Controls.Add(settingsView);
                        IntPtr settingsHandle = settingsView.Handle;
                        AssertTrue(settingsHandle != IntPtr.Zero, "SettingsView handle created");
                        settingsView.PerformLayout();

                        host.Controls.Add(historyView);
                        IntPtr historyHandle = historyView.Handle;
                        AssertTrue(historyHandle != IntPtr.Zero, "HistoryView handle created");
                        historyView.ReloadHistory();
                        historyView.PerformLayout();
                    }

                    // Smoke test MainForm(false) without tray icon or clipboard hook
                    using (MainForm form = new MainForm(false))
                    {
                        IntPtr handle = form.Handle;
                        AssertTrue(handle != IntPtr.Zero, "MainForm(false) handle created");
                        AssertTrue(form.Controls.Count > 0, "MainForm(false) populated child controls");
                        form.PerformLayout();
                    }
                }
                catch (Exception ex)
                {
                    captured = ex;
                }
            }));

            staThread.SetApartmentState(ApartmentState.STA);
            staThread.IsBackground = true;
            staThread.Start();

            bool joined = staThread.Join(15000);
            TryDeleteDirectory(tempDir);

            AssertTrue(joined, "STA UI smoke thread finished within 15 seconds");
            if (captured != null)
            {
                throw new AssertionFailedException("UI smoke test failed: " + captured.GetType().Name + ": " + captured.Message);
            }
        }

        // ------------------------------------------------------------
        // 10. UI v2 Custom Controls, Vector Glyphs & Frameless MainForm
        // ------------------------------------------------------------
        private static void TestCustomControlsV2()
        {
            Exception captured = null;

            Thread staThread = new Thread(new ThreadStart(delegate
            {
                try
                {
                    Application.EnableVisualStyles();

                    // Verify v2 Theme palette, fonts, and vector glyph rendering onto offscreen Bitmap
                    AssertTrue(Theme.BorderStrong.A == 255, "Theme.BorderStrong is opaque");
                    AssertTrue(Theme.CtaPrimary.A == 255, "Theme.CtaPrimary is opaque");
                    AssertTrue(Theme.CtaPrimaryHover.A == 255, "Theme.CtaPrimaryHover is opaque");
                    AssertTrue(Theme.CtaPrimaryText.A == 255, "Theme.CtaPrimaryText is opaque");
                    AssertNotNull(Theme.FontHero, "Theme.FontHero initialized");
                    AssertNotNull(Theme.FontMicro, "Theme.FontMicro initialized");

                    string[] glyphKeys = new string[]
                    {
                        "download", "queue", "scissors", "history", "settings",
                        "link", "paste", "batch", "search", "folder",
                        "play", "copy", "trash", "retry", "cancel",
                        "check", "alert", "spark", "upload", "sliders",
                        "chevron-down", "win-min", "win-max", "win-close", "brand"
                    };

                    using (Bitmap glyphCanvas = new Bitmap(36, 36))
                    using (Graphics g = Graphics.FromImage(glyphCanvas))
                    {
                        g.Clear(Theme.BgWindow);
                        Rectangle bounds = new Rectangle(6, 6, 24, 24);
                        for (int i = 0; i < glyphKeys.Length; i++)
                        {
                            Theme.DrawGlyph(g, glyphKeys[i], bounds, Theme.TextPrimary, 1.6f);
                        }
                        Theme.DrawGlyph(g, "brand", bounds, Theme.Accent, 1.6f);
                        Theme.DrawGlyph(g, "unknown-fallback-key", bounds, Theme.TextMuted, 1.5f);
                    }

                    // Verify all 5 v2 custom controls + upgraded controls create handles and paint cleanly
                    using (Form host = new Form())
                    {
                        host.Size = new Size(720, 520);
                        host.BackColor = Theme.BgWindow;
                        IntPtr hostHandle = host.Handle;
                        AssertTrue(hostHandle != IntPtr.Zero, "Control test host form handle created");

                        // 1. ModernInput
                        using (ModernInput input = new ModernInput())
                        {
                            bool textChangedFired = false;
                            input.Location = new Point(12, 12);
                            input.Size = new Size(320, 36);
                            input.Placeholder = "Paste media link...";
                            input.IconKey = "link";
                            input.CornerRadius = 9;
                            input.InputFont = Theme.FontBody;
                            input.ReadOnly = false;
                            input.TextChanged += delegate { textChangedFired = true; };
                            host.Controls.Add(input);

                            AssertTrue(input.Handle != IntPtr.Zero, "ModernInput handle created");
                            AssertNotNull(input.InnerTextBox, "ModernInput.InnerTextBox non-null");
                            RenderControlToBitmap(input); // Paint placeholder state

                            input.Text = "https://youtu.be/dQw4w9WgXcQ";
                            AssertEqual("https://youtu.be/dQw4w9WgXcQ", input.Text, "ModernInput.Text roundtrip");
                            AssertEqual("https://youtu.be/dQw4w9WgXcQ", input.InnerTextBox.Text, "ModernInput.InnerTextBox.Text synced");
                            AssertTrue(textChangedFired, "ModernInput.TextChanged fired");
                            RenderControlToBitmap(input); // Paint populated state

                            host.Controls.Remove(input);
                        }

                        // 2. ModernDropdown
                        using (ModernDropdown dropdown = new ModernDropdown())
                        {
                            bool selectionChanged = false;
                            dropdown.Location = new Point(12, 60);
                            dropdown.Size = new Size(200, 36);
                            dropdown.CornerRadius = 8;
                            dropdown.SetItems(new string[] { "None", "Chrome", "Edge", "Brave", "Firefox" }, 0);
                            dropdown.SelectedIndexChanged += delegate { selectionChanged = true; };
                            host.Controls.Add(dropdown);

                            AssertTrue(dropdown.Handle != IntPtr.Zero, "ModernDropdown handle created");
                            AssertNotNull(dropdown.Items, "ModernDropdown.Items non-null");
                            AssertEqual(5, dropdown.Items.Count, "ModernDropdown item count == 5");
                            AssertEqual(0, dropdown.SelectedIndex, "ModernDropdown initial index == 0");
                            AssertEqual("None", dropdown.SelectedText, "ModernDropdown initial text == None");
                            RenderControlToBitmap(dropdown);

                            dropdown.SelectedIndex = 2;
                            AssertEqual(2, dropdown.SelectedIndex, "ModernDropdown updated index == 2");
                            AssertEqual("Edge", dropdown.SelectedText, "ModernDropdown updated text == Edge");
                            AssertTrue(selectionChanged, "ModernDropdown.SelectedIndexChanged fired");
                            RenderControlToBitmap(dropdown);

                            host.Controls.Remove(dropdown);
                        }

                        // 3. SegmentedControl
                        using (SegmentedControl seg = new SegmentedControl())
                        {
                            bool segChanged = false;
                            seg.Location = new Point(12, 108);
                            seg.Size = new Size(340, 36);
                            seg.CornerRadius = 9;
                            seg.SetSegments(
                                new string[] { "Video", "Audio", "Clip" },
                                new string[] { "download", "play", "scissors" });
                            seg.SelectedIndexChanged += delegate { segChanged = true; };
                            host.Controls.Add(seg);

                            AssertTrue(seg.Handle != IntPtr.Zero, "SegmentedControl handle created");
                            AssertEqual(0, seg.SelectedIndex, "SegmentedControl initial index == 0");
                            RenderControlToBitmap(seg);

                            seg.SelectedIndex = 1;
                            AssertEqual(1, seg.SelectedIndex, "SegmentedControl updated index == 1");
                            AssertTrue(segChanged, "SegmentedControl.SelectedIndexChanged fired");
                            RenderControlToBitmap(seg);

                            seg.SetSegments(new string[] { "MP4", "MP3" }, null);
                            RenderControlToBitmap(seg);

                            host.Controls.Remove(seg);
                        }

                        // 4. ModernStepper
                        using (ModernStepper stepper = new ModernStepper())
                        {
                            bool valueChanged = false;
                            stepper.Location = new Point(12, 156);
                            stepper.Size = new Size(190, 36);
                            stepper.Minimum = 0m;
                            stepper.Maximum = 500m;
                            stepper.Increment = 0.5m;
                            stepper.DecimalPlaces = 1;
                            stepper.Suffix = " MB/s";
                            stepper.ZeroLabel = "Unlimited";
                            stepper.Value = 0m;
                            stepper.ValueChanged += delegate { valueChanged = true; };
                            host.Controls.Add(stepper);

                            AssertTrue(stepper.Handle != IntPtr.Zero, "ModernStepper handle created");
                            RenderControlToBitmap(stepper); // Paint ZeroLabel state

                            stepper.Value = 12.5m;
                            AssertEqual(12.5m, stepper.Value, "ModernStepper updated Value == 12.5");
                            AssertTrue(valueChanged, "ModernStepper.ValueChanged fired");

                            // Hotfix verification: direct text commit (valid, suffix, clamping, invalid)
                            AssertTrue(stepper.TryCommitInputText("24.5"), "ModernStepper accepts direct numeric input");
                            AssertEqual(24.5m, stepper.Value, "ModernStepper committed 24.5");
                            AssertTrue(stepper.TryCommitInputText("19.5 MB/s"), "ModernStepper accepts value with suffix");
                            AssertEqual(19.5m, stepper.Value, "ModernStepper stripped suffix and committed 19.5");
                            AssertTrue(stepper.TryCommitInputText("9999"), "ModernStepper clamps overflow input");
                            AssertEqual(500m, stepper.Value, "ModernStepper clamped to Maximum 500");
                            AssertTrue(stepper.TryCommitInputText("Unlimited"), "ModernStepper accepts ZeroLabel text");
                            AssertEqual(0m, stepper.Value, "ModernStepper committed ZeroLabel as 0");
                            AssertFalse(stepper.TryCommitInputText("not-a-number"), "ModernStepper rejects garbage text");
                            AssertEqual(0m, stepper.Value, "ModernStepper preserves value on invalid input");

                            stepper.Value = 19.5m;
                            RenderControlToBitmap(stepper); // Paint suffix state

                            host.Controls.Remove(stepper);
                        }

                        // 5. ChipToggle
                        using (ChipToggle chip = new ChipToggle())
                        {
                            bool checkedChanged = false;
                            chip.Location = new Point(12, 204);
                            chip.Size = new Size(140, 30);
                            chip.LabelText = "SponsorBlock";
                            chip.ActiveAccent = Theme.Accent;
                            chip.ShowCheckDot = true;
                            chip.Checked = false;
                            chip.CheckedChanged += delegate { checkedChanged = true; };
                            host.Controls.Add(chip);

                            AssertTrue(chip.Handle != IntPtr.Zero, "ChipToggle handle created");
                            RenderControlToBitmap(chip); // Unchecked state

                            chip.Checked = true;
                            AssertTrue(chip.Checked, "ChipToggle Checked == true");
                            AssertTrue(checkedChanged, "ChipToggle.CheckedChanged fired");
                            RenderControlToBitmap(chip); // Checked state

                            host.Controls.Remove(chip);
                        }

                        // Verify upgraded v2 controls render cleanly
                        using (DarkCardPanel card = new DarkCardPanel())
                        using (AccentButton primaryBtn = new AccentButton())
                        using (PillBadge badge = new PillBadge())
                        using (NavTabButton navBtn = new NavTabButton())
                        {
                            card.Size = new Size(260, 120);
                            card.CardColor = Theme.BgSurface;
                            card.ShowTopHighlight = true;

                            primaryBtn.Size = new Size(160, 34);
                            primaryBtn.Location = new Point(12, 12);
                            primaryBtn.Text = "Download";
                            primaryBtn.IconKey = "download";
                            primaryBtn.IsPrimaryWhite = true;

                            badge.Size = new Size(100, 24);
                            badge.Location = new Point(12, 56);
                            badge.BadgeText = "Ready";
                            badge.BadgeColor = Theme.Success;
                            badge.ShowDot = true;

                            navBtn.Size = new Size(180, 38);
                            navBtn.Location = new Point(12, 250);
                            navBtn.Text = "Settings";
                            navBtn.IconKey = "settings";
                            navBtn.IsActive = true;

                            card.Controls.Add(primaryBtn);
                            card.Controls.Add(badge);
                            host.Controls.Add(card);
                            host.Controls.Add(navBtn);

                            AssertTrue(card.Handle != IntPtr.Zero, "DarkCardPanel handle created");
                            RenderControlToBitmap(card);
                            RenderControlToBitmap(primaryBtn);
                            RenderControlToBitmap(badge);
                            RenderControlToBitmap(navBtn);

                            host.Controls.Remove(card);
                            host.Controls.Remove(navBtn);
                        }
                    }

                    // Verify frameless MainForm(false) creates handle, lays out all 5 views, and disposes cleanly
                    using (MainForm form = new MainForm(false))
                    {
                        AssertEqual(FormBorderStyle.None, form.FormBorderStyle, "MainForm(false) uses frameless FormBorderStyle.None");
                        IntPtr handle = form.Handle;
                        AssertTrue(handle != IntPtr.Zero, "Frameless MainForm(false) handle created");
                        form.PerformLayout();

                        List<Control> allControls = new List<Control>();
                        CollectControlsRecursive(form, allControls);

                        DownloadView dlView = FindControlOfType<DownloadView>(allControls);
                        QueueView qView = FindControlOfType<QueueView>(allControls);
                        LocalToolsView ltView = FindControlOfType<LocalToolsView>(allControls);
                        HistoryView hView = FindControlOfType<HistoryView>(allControls);
                        SettingsView sView = FindControlOfType<SettingsView>(allControls);

                        AssertNotNull(dlView, "MainForm hosts DownloadView");
                        AssertNotNull(qView, "MainForm hosts QueueView");
                        AssertNotNull(ltView, "MainForm hosts LocalToolsView");
                        AssertNotNull(hView, "MainForm hosts HistoryView");
                        AssertNotNull(sView, "MainForm hosts SettingsView");

                        Control[] views = new Control[] { dlView, qView, ltView, hView, sView };
                        for (int i = 0; i < views.Length; i++)
                        {
                            Control view = views[i];
                            IntPtr viewHandle = view.Handle;
                            AssertTrue(viewHandle != IntPtr.Zero, view.GetType().Name + " handle created");
                            view.PerformLayout();
                        }
                    }
                }
                catch (Exception ex)
                {
                    captured = ex;
                }
            }));

            staThread.SetApartmentState(ApartmentState.STA);
            staThread.IsBackground = true;
            staThread.Start();

            bool joined = staThread.Join(15000);
            AssertTrue(joined, "STA v2 UI test thread finished within 15 seconds");
            if (captured != null)
            {
                throw new AssertionFailedException("UI v2 test failed: " + captured.GetType().Name + ": " + captured.Message);
            }
        }

        private static void RenderControlToBitmap(Control control)
        {
            int w = Math.Max(1, control.Width);
            int h = Math.Max(1, control.Height);
            using (Bitmap bmp = new Bitmap(w, h))
            {
                control.DrawToBitmap(bmp, new Rectangle(0, 0, w, h));
            }
        }

        private static void CollectControlsRecursive(Control root, List<Control> destination)
        {
            if (root == null)
            {
                return;
            }

            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control child = root.Controls[i];
                destination.Add(child);
                CollectControlsRecursive(child, destination);
            }
        }

        private static T FindControlOfType<T>(List<Control> controls) where T : Control
        {
            for (int i = 0; i < controls.Count; i++)
            {
                T match = controls[i] as T;
                if (match != null)
                {
                    return match;
                }
            }
            return null;
        }

        // ------------------------------------------------------------
        // Assertion Helpers
        // ------------------------------------------------------------
        private static void AssertTrue(bool condition, string message)
        {
            if (!condition)
            {
                throw new AssertionFailedException(message);
            }
        }

        private static void AssertFalse(bool condition, string message)
        {
            if (condition)
            {
                throw new AssertionFailedException(message);
            }
        }

        private static void AssertNotNull(object obj, string message)
        {
            if (obj == null)
            {
                throw new AssertionFailedException(message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new AssertionFailedException(string.Format("{0} (expected: '{1}', actual: '{2}')", message, expected, actual));
            }
        }

        private static void AssertApprox(double expected, double actual, double tolerance, string message)
        {
            if (Math.Abs(expected - actual) > tolerance)
            {
                throw new AssertionFailedException(string.Format("{0} (expected: {1}, actual: {2}, tol: {3})", message, expected, actual, tolerance));
            }
        }

        private static void AssertContains(string haystack, string needle, string message)
        {
            if (haystack == null || haystack.IndexOf(needle, StringComparison.Ordinal) < 0)
            {
                throw new AssertionFailedException(string.Format("{0} (missing '{1}' in '{2}')", message, needle, haystack));
            }
        }

        private static void AssertContainsIgnoreCase(string haystack, string needle, string message)
        {
            if (haystack == null || haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
            {
                throw new AssertionFailedException(string.Format("{0} (missing '{1}' in '{2}')", message, needle, haystack));
            }
        }

        private static void TryDeleteDirectory(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                return;
            }
            try
            {
                Directory.Delete(path, true);
            }
            catch (Exception)
            {
            }
        }
    }
}
