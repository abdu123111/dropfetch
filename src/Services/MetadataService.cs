using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using DropFetch.Core;

namespace DropFetch.Services
{
    public sealed class MetadataService
    {
        private const int FetchTimeoutMs = 25000;
        private const int ThumbnailTimeoutMs = 12000;
        private const string UserAgentHeader = "DropFetch/1.0 (Windows NT)";

        private readonly EngineManager _engineManager;
        private readonly object _fetchLock;
        private readonly object _thumbLock;

        private int _fetchGeneration;
        private Process _activeProcess;
        private int _thumbGeneration;
        private WebClient _activeThumbClient;

        public MetadataService(EngineManager engineManager)
        {
            _engineManager = engineManager ?? new EngineManager();
            _fetchLock = new object();
            _thumbLock = new object();
            _fetchGeneration = 0;
            _activeProcess = null;
            _thumbGeneration = 0;
            _activeThumbClient = null;
        }

        public MediaInfo ParseYtDlpJson(string json, string fallbackUrl)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            string trimmed = json.Trim();
            Dictionary<string, object> root = null;
            int ndjsonCount = 0;

            try
            {
                object parsed = JsonHelper.Parse(trimmed);
                root = parsed as Dictionary<string, object>;
            }
            catch
            {
                root = null;
            }

            if (root == null)
            {
                List<Dictionary<string, object>> lineObjects = ParseJsonLines(trimmed);
                if (lineObjects.Count == 0)
                {
                    return null;
                }

                root = lineObjects[0];
                if (lineObjects.Count > 1)
                {
                    ndjsonCount = lineObjects.Count;
                }
            }

            string safeFallback = fallbackUrl ?? "";
            MediaInfo info = new MediaInfo();

            string webpageUrl = FirstNonEmpty(
                JsonHelper.GetString(root, "webpage_url", ""),
                JsonHelper.GetString(root, "original_url", ""),
                safeFallback);

            info.WebpageUrl = webpageUrl;
            info.Url = !string.IsNullOrEmpty(safeFallback) ? safeFallback : webpageUrl;

            MediaPlatform detected = PlatformDetector.Detect(!string.IsNullOrEmpty(webpageUrl) ? webpageUrl : info.Url);
            if (detected == MediaPlatform.Generic && !string.IsNullOrEmpty(safeFallback))
            {
                detected = PlatformDetector.Detect(safeFallback);
            }
            info.Platform = detected;

            info.Title = FirstNonEmpty(
                JsonHelper.GetString(root, "title", ""),
                JsonHelper.GetString(root, "fulltitle", ""),
                JsonHelper.GetString(root, "id", ""),
                "Untitled");

            info.Uploader = FirstNonEmpty(
                JsonHelper.GetString(root, "uploader", ""),
                JsonHelper.GetString(root, "channel", ""),
                JsonHelper.GetString(root, "playlist_uploader", ""),
                JsonHelper.GetString(root, "creator", ""),
                JsonHelper.GetString(root, "artist", ""),
                JsonHelper.GetString(root, "uploader_id", ""),
                "");

            double duration = ReadDouble(root, "duration");
            info.DurationSeconds = duration > 0.0 ? duration : 0.0;

            info.ThumbnailUrl = ExtractThumbnailUrl(root);

            string itemType = JsonHelper.GetString(root, "_type", "");
            List<object> entries = GetList(root, "entries");
            bool isPlaylist =
                string.Equals(itemType, "playlist", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(itemType, "multi_video", StringComparison.OrdinalIgnoreCase) ||
                entries != null ||
                ndjsonCount > 1;

            info.IsPlaylist = isPlaylist;
            if (isPlaylist)
            {
                int entryCount = 0;
                Dictionary<string, object> firstEntry = null;

                if (entries != null)
                {
                    for (int i = 0; i < entries.Count; i++)
                    {
                        if (entries[i] != null)
                        {
                            entryCount++;
                            if (firstEntry == null)
                            {
                                firstEntry = entries[i] as Dictionary<string, object>;
                            }
                        }
                    }
                }

                int fieldCount = (int)Math.Max(
                    ReadLong(root, "playlist_count"),
                    ReadLong(root, "n_entries"));

                int resolvedCount = entryCount;
                if (fieldCount > resolvedCount)
                {
                    resolvedCount = fieldCount;
                }
                if (ndjsonCount > resolvedCount)
                {
                    resolvedCount = ndjsonCount;
                }
                info.PlaylistCount = resolvedCount;

                if (firstEntry != null)
                {
                    if (string.IsNullOrEmpty(info.ThumbnailUrl))
                    {
                        info.ThumbnailUrl = ExtractThumbnailUrl(firstEntry);
                    }
                    if (string.IsNullOrEmpty(info.Uploader))
                    {
                        info.Uploader = FirstNonEmpty(
                            JsonHelper.GetString(firstEntry, "uploader", ""),
                            JsonHelper.GetString(firstEntry, "channel", ""),
                            JsonHelper.GetString(firstEntry, "creator", ""),
                            "");
                    }
                }
            }
            else
            {
                info.PlaylistCount = 0;
            }

            info.MaxHeight = ExtractMaxHeight(root);
            info.EstimatedBytes = EstimateFileSizeBytes(root, info.DurationSeconds);

            return info;
        }

        public void FetchAsync(
            string url,
            BrowserCookieSource cookies,
            bool allowPlaylist,
            Action<MediaInfo, string> onCompleted)
        {
            string trimmedUrl = url != null ? url.Trim() : "";
            if (string.IsNullOrEmpty(trimmedUrl) || !PlatformDetector.IsValidHttpUrl(trimmedUrl))
            {
                SafeInvokeMetadataCompleted(onCompleted, null, "Please enter a valid http:// or https:// media URL.");
                return;
            }

            int myGeneration;
            Process previousProcess;
            lock (_fetchLock)
            {
                _fetchGeneration++;
                myGeneration = _fetchGeneration;
                previousProcess = _activeProcess;
                _activeProcess = null;
            }

            if (previousProcess != null)
            {
                KillProcessTreeSafe(previousProcess);
            }

            Thread worker = new Thread(delegate()
            {
                RunMetadataFetch(myGeneration, trimmedUrl, cookies, allowPlaylist, onCompleted);
            });
            worker.IsBackground = true;
            worker.Start();
        }

        public void FetchThumbnailAsync(string thumbnailUrl, Action<Image> onLoaded)
        {
            if (onLoaded == null)
            {
                return;
            }

            string trimmedUrl = thumbnailUrl != null ? thumbnailUrl.Trim() : "";
            if (string.IsNullOrEmpty(trimmedUrl) || !PlatformDetector.IsValidHttpUrl(trimmedUrl))
            {
                SafeInvokeThumbnailLoaded(onLoaded, null);
                return;
            }

            int myGeneration;
            WebClient previousClient;
            lock (_thumbLock)
            {
                _thumbGeneration++;
                myGeneration = _thumbGeneration;
                previousClient = _activeThumbClient;
                _activeThumbClient = null;
            }

            if (previousClient != null)
            {
                try
                {
                    previousClient.CancelAsync();
                }
                catch
                {
                }
            }

            Thread worker = new Thread(delegate()
            {
                RunThumbnailFetch(myGeneration, trimmedUrl, onLoaded);
            });
            worker.IsBackground = true;
            worker.Start();
        }

        public void CancelPending()
        {
            Process processToKill = null;
            lock (_fetchLock)
            {
                _fetchGeneration++;
                processToKill = _activeProcess;
                _activeProcess = null;
            }

            if (processToKill != null)
            {
                KillProcessTreeSafe(processToKill);
            }

            WebClient clientToCancel = null;
            lock (_thumbLock)
            {
                _thumbGeneration++;
                clientToCancel = _activeThumbClient;
                _activeThumbClient = null;
            }

            if (clientToCancel != null)
            {
                try
                {
                    clientToCancel.CancelAsync();
                }
                catch
                {
                }
            }
        }

        private void RunMetadataFetch(
            int myGeneration,
            string url,
            BrowserCookieSource cookies,
            bool allowPlaylist,
            Action<MediaInfo, string> onCompleted)
        {
            Process process = null;

            try
            {
                if (!IsCurrentFetchGeneration(myGeneration))
                {
                    return;
                }

                EngineStatus engineStatus = _engineManager.Inspect();
                if (!IsCurrentFetchGeneration(myGeneration))
                {
                    return;
                }

                if (engineStatus == null || !engineStatus.HasYtDlp || string.IsNullOrEmpty(engineStatus.YtDlpPath))
                {
                    SafeInvokeMetadataCompleted(
                        onCompleted,
                        null,
                        "yt-dlp is not installed. Open Settings to download yt-dlp.");
                    return;
                }

                List<string> args = YtDlpArgBuilder.BuildMetadataArgs(url, cookies, allowPlaylist);
                string joinedArgs = YtDlpArgBuilder.JoinArgs(args);

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = engineStatus.YtDlpPath;
                psi.Arguments = joinedArgs;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                try
                {
                    psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                }
                catch
                {
                }

                StringBuilder stdout = new StringBuilder();
                StringBuilder stderr = new StringBuilder();
                object ioLock = new object();

                process = new Process();
                process.StartInfo = psi;
                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        lock (ioLock)
                        {
                            stdout.AppendLine(e.Data);
                        }
                    }
                };
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        lock (ioLock)
                        {
                            stderr.AppendLine(e.Data);
                        }
                    }
                };

                lock (_fetchLock)
                {
                    if (_fetchGeneration != myGeneration)
                    {
                        return;
                    }

                    if (!process.Start())
                    {
                        SafeInvokeMetadataCompleted(onCompleted, null, "Could not start yt-dlp process.");
                        return;
                    }

                    _activeProcess = process;
                }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                bool exited = process.WaitForExit(FetchTimeoutMs);

                if (!IsCurrentFetchGeneration(myGeneration))
                {
                    KillProcessTreeSafe(process);
                    return;
                }

                if (!exited)
                {
                    KillProcessTreeSafe(process);
                    SafeInvokeMetadataCompleted(
                        onCompleted,
                        null,
                        "Metadata lookup timed out after 25 seconds. The site may be slow or blocking requests.");
                    return;
                }

                process.WaitForExit();

                if (!IsCurrentFetchGeneration(myGeneration))
                {
                    return;
                }

                string stdoutText;
                string stderrText;
                lock (ioLock)
                {
                    stdoutText = stdout.ToString();
                    stderrText = stderr.ToString();
                }

                if (!string.IsNullOrWhiteSpace(stdoutText))
                {
                    MediaInfo parsedInfo = ParseYtDlpJson(stdoutText, url);
                    if (parsedInfo != null)
                    {
                        SafeInvokeMetadataCompleted(onCompleted, parsedInfo, null);
                        return;
                    }
                }

                string friendlyError = BuildFriendlyMetadataError(stderrText, process.ExitCode);
                SafeInvokeMetadataCompleted(onCompleted, null, friendlyError);
            }
            catch (Exception ex)
            {
                if (IsCurrentFetchGeneration(myGeneration))
                {
                    SafeInvokeMetadataCompleted(
                        onCompleted,
                        null,
                        string.Format("Failed to fetch media info: {0}", ex.Message));
                }
            }
            finally
            {
                if (process != null)
                {
                    lock (_fetchLock)
                    {
                        if (_activeProcess == process)
                        {
                            _activeProcess = null;
                        }
                    }

                    try
                    {
                        process.Dispose();
                    }
                    catch
                    {
                    }
                }
            }
        }

        private void RunThumbnailFetch(int myGeneration, string thumbnailUrl, Action<Image> onLoaded)
        {
            try
            {
                EnsureTls12();

                byte[] bytes = DownloadBytesWithCancel(myGeneration, thumbnailUrl);
                if (!IsCurrentThumbGeneration(myGeneration))
                {
                    return;
                }

                Bitmap bitmap = CreateDetachedBitmap(bytes);

                // GDI+ cannot decode WebP natively; YouTube vi_webp URLs have direct JPG equivalents.
                if (bitmap == null && IsYouTubeWebpUrl(thumbnailUrl))
                {
                    string jpgFallbackUrl = ConvertYouTubeWebpToJpg(thumbnailUrl);
                    byte[] fallbackBytes = DownloadBytesWithCancel(myGeneration, jpgFallbackUrl);
                    if (!IsCurrentThumbGeneration(myGeneration))
                    {
                        return;
                    }
                    bitmap = CreateDetachedBitmap(fallbackBytes);
                }

                if (IsCurrentThumbGeneration(myGeneration))
                {
                    SafeInvokeThumbnailLoaded(onLoaded, bitmap);
                }
                else if (bitmap != null)
                {
                    bitmap.Dispose();
                }
            }
            catch
            {
                if (IsCurrentThumbGeneration(myGeneration))
                {
                    SafeInvokeThumbnailLoaded(onLoaded, null);
                }
            }
        }

        private byte[] DownloadBytesWithCancel(int myGeneration, string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return null;
            }

            TimeoutWebClient client = new TimeoutWebClient(ThumbnailTimeoutMs);
            client.Headers.Add("User-Agent", UserAgentHeader);

            lock (_thumbLock)
            {
                if (_thumbGeneration != myGeneration)
                {
                    client.Dispose();
                    return null;
                }
                _activeThumbClient = client;
            }

            ManualResetEvent doneEvent = new ManualResetEvent(false);
            byte[] resultBytes = null;

            try
            {
                client.DownloadDataCompleted += delegate(object sender, DownloadDataCompletedEventArgs e)
                {
                    if (!e.Cancelled && e.Error == null)
                    {
                        resultBytes = e.Result;
                    }
                    doneEvent.Set();
                };

                client.DownloadDataAsync(new Uri(url));
                doneEvent.WaitOne();
                return resultBytes;
            }
            catch
            {
                return null;
            }
            finally
            {
                lock (_thumbLock)
                {
                    if (_activeThumbClient == client)
                    {
                        _activeThumbClient = null;
                    }
                }
                doneEvent.Close();
                client.Dispose();
            }
        }

        private static Bitmap CreateDetachedBitmap(byte[] imageBytes)
        {
            if (imageBytes == null || imageBytes.Length == 0)
            {
                return null;
            }

            try
            {
                using (MemoryStream ms = new MemoryStream(imageBytes))
                {
                    using (Image source = Image.FromStream(ms, true, true))
                    {
                        Bitmap detached = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
                        using (Graphics g = Graphics.FromImage(detached))
                        {
                            g.DrawImage(source, 0, 0, source.Width, source.Height);
                        }
                        return detached;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static List<Dictionary<string, object>> ParseJsonLines(string text)
        {
            List<Dictionary<string, object>> results = new List<Dictionary<string, object>>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return results;
            }

            using (StringReader reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length < 2 || trimmed[0] != '{')
                    {
                        continue;
                    }

                    try
                    {
                        object parsed = JsonHelper.Parse(trimmed);
                        Dictionary<string, object> dict = parsed as Dictionary<string, object>;
                        if (dict != null)
                        {
                            results.Add(dict);
                        }
                    }
                    catch
                    {
                    }
                }
            }

            return results;
        }

        private static string ExtractThumbnailUrl(Dictionary<string, object> dict)
        {
            string direct = JsonHelper.GetString(dict, "thumbnail", "");
            if (!string.IsNullOrEmpty(direct))
            {
                return direct;
            }

            List<object> thumbs = GetList(dict, "thumbnails");
            if (thumbs == null || thumbs.Count == 0)
            {
                return "";
            }

            string bestUrl = "";
            long bestScore = -1;

            for (int i = 0; i < thumbs.Count; i++)
            {
                Dictionary<string, object> thumb = thumbs[i] as Dictionary<string, object>;
                if (thumb == null)
                {
                    continue;
                }

                string url = JsonHelper.GetString(thumb, "url", "");
                if (string.IsNullOrEmpty(url))
                {
                    continue;
                }

                long width = ReadLong(thumb, "width");
                long height = ReadLong(thumb, "height");
                long score = width > 0 && height > 0 ? width * height : i;
                if (score >= bestScore)
                {
                    bestScore = score;
                    bestUrl = url;
                }
            }

            return bestUrl;
        }

        private static int ExtractMaxHeight(Dictionary<string, object> root)
        {
            int maxHeight = (int)ReadLong(root, "height");

            List<object> formats = GetList(root, "formats");
            if (formats != null)
            {
                maxHeight = Math.Max(maxHeight, FindMaxHeightInFormatList(formats));
            }

            List<object> requested = GetList(root, "requested_formats");
            if (requested != null)
            {
                maxHeight = Math.Max(maxHeight, FindMaxHeightInFormatList(requested));
            }

            if (maxHeight <= 0)
            {
                string resolution = JsonHelper.GetString(root, "resolution", "");
                int parsedHeight = ParseHeightFromResolution(resolution);
                if (parsedHeight > maxHeight)
                {
                    maxHeight = parsedHeight;
                }
            }

            return maxHeight > 0 ? maxHeight : 0;
        }

        private static int FindMaxHeightInFormatList(List<object> formats)
        {
            int maxHeight = 0;

            for (int i = 0; i < formats.Count; i++)
            {
                Dictionary<string, object> fmt = formats[i] as Dictionary<string, object>;
                if (fmt == null)
                {
                    continue;
                }

                string vcodec = JsonHelper.GetString(fmt, "vcodec", "");
                if (string.Equals(vcodec, "none", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                int height = (int)ReadLong(fmt, "height");
                if (height <= 0)
                {
                    height = ParseHeightFromResolution(JsonHelper.GetString(fmt, "resolution", ""));
                }

                if (height > maxHeight)
                {
                    maxHeight = height;
                }
            }

            return maxHeight;
        }

        private static int ParseHeightFromResolution(string resolution)
        {
            if (string.IsNullOrWhiteSpace(resolution))
            {
                return 0;
            }

            int xIndex = resolution.IndexOf('x');
            if (xIndex < 0)
            {
                xIndex = resolution.IndexOf('X');
            }
            if (xIndex < 0 || xIndex + 1 >= resolution.Length)
            {
                return 0;
            }

            string right = resolution.Substring(xIndex + 1).Trim();
            int parsed;
            if (int.TryParse(right, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) && parsed > 0)
            {
                return parsed;
            }

            return 0;
        }

        private static long EstimateFileSizeBytes(Dictionary<string, object> root, double durationSeconds)
        {
            long direct = ReadLong(root, "filesize");
            if (direct <= 0)
            {
                direct = ReadLong(root, "filesize_approx");
            }
            if (direct > 0)
            {
                return direct;
            }

            List<object> requested = GetList(root, "requested_formats");
            if (requested != null && requested.Count > 0)
            {
                long requestedSum = 0;
                for (int i = 0; i < requested.Count; i++)
                {
                    Dictionary<string, object> fmt = requested[i] as Dictionary<string, object>;
                    if (fmt != null)
                    {
                        requestedSum += GetFormatEstimatedBytes(fmt, durationSeconds);
                    }
                }
                if (requestedSum > 0)
                {
                    return requestedSum;
                }
            }

            List<object> formats = GetList(root, "formats");
            if (formats != null && formats.Count > 0)
            {
                int bestVideoOnlyHeight = -1;
                double bestVideoOnlyTbr = -1.0;
                long bestVideoOnlyBytes = 0;

                double bestAudioOnlyBitrate = -1.0;
                long bestAudioOnlyBytes = 0;

                int bestMuxedHeight = -1;
                double bestMuxedTbr = -1.0;
                long bestMuxedBytes = 0;

                for (int i = 0; i < formats.Count; i++)
                {
                    Dictionary<string, object> fmt = formats[i] as Dictionary<string, object>;
                    if (fmt == null)
                    {
                        continue;
                    }

                    long bytes = GetFormatEstimatedBytes(fmt, durationSeconds);
                    if (bytes <= 0)
                    {
                        continue;
                    }

                    string vcodec = JsonHelper.GetString(fmt, "vcodec", "");
                    string acodec = JsonHelper.GetString(fmt, "acodec", "");
                    bool noVideo = string.Equals(vcodec, "none", StringComparison.OrdinalIgnoreCase);
                    bool noAudio = string.Equals(acodec, "none", StringComparison.OrdinalIgnoreCase);

                    if (noVideo && !noAudio)
                    {
                        double abr = ReadDouble(fmt, "abr");
                        if (abr <= 0.0) abr = ReadDouble(fmt, "tbr");
                        if (abr > bestAudioOnlyBitrate || (abr == bestAudioOnlyBitrate && bytes > bestAudioOnlyBytes))
                        {
                            bestAudioOnlyBitrate = abr;
                            bestAudioOnlyBytes = bytes;
                        }
                    }
                    else if (!noVideo && noAudio)
                    {
                        int h = (int)ReadLong(fmt, "height");
                        double tbr = ReadDouble(fmt, "tbr");
                        if (h > bestVideoOnlyHeight ||
                            (h == bestVideoOnlyHeight && tbr > bestVideoOnlyTbr) ||
                            (h == bestVideoOnlyHeight && tbr == bestVideoOnlyTbr && bytes > bestVideoOnlyBytes))
                        {
                            bestVideoOnlyHeight = h;
                            bestVideoOnlyTbr = tbr;
                            bestVideoOnlyBytes = bytes;
                        }
                    }
                    else if (!noVideo && !noAudio)
                    {
                        int h = (int)ReadLong(fmt, "height");
                        double tbr = ReadDouble(fmt, "tbr");
                        if (h > bestMuxedHeight ||
                            (h == bestMuxedHeight && tbr > bestMuxedTbr) ||
                            (h == bestMuxedHeight && tbr == bestMuxedTbr && bytes > bestMuxedBytes))
                        {
                            bestMuxedHeight = h;
                            bestMuxedTbr = tbr;
                            bestMuxedBytes = bytes;
                        }
                    }
                }

                long adaptiveTotal = bestVideoOnlyBytes > 0 ? (bestVideoOnlyBytes + bestAudioOnlyBytes) : 0;

                if (adaptiveTotal > 0 && bestVideoOnlyHeight > bestMuxedHeight)
                {
                    return adaptiveTotal;
                }
                if (bestMuxedBytes > 0)
                {
                    return bestMuxedBytes;
                }
                if (adaptiveTotal > 0)
                {
                    return adaptiveTotal;
                }
                if (bestAudioOnlyBytes > 0)
                {
                    return bestAudioOnlyBytes;
                }
            }

            if (durationSeconds > 0.0)
            {
                double tbr = ReadDouble(root, "tbr");
                if (tbr > 0.0)
                {
                    return (long)(tbr * 1000.0 / 8.0 * durationSeconds);
                }
            }

            return 0;
        }

        private static long GetFormatEstimatedBytes(Dictionary<string, object> fmt, double durationSeconds)
        {
            long bytes = ReadLong(fmt, "filesize");
            if (bytes > 0)
            {
                return bytes;
            }

            bytes = ReadLong(fmt, "filesize_approx");
            if (bytes > 0)
            {
                return bytes;
            }

            if (durationSeconds > 0.0)
            {
                double kbps = ReadDouble(fmt, "tbr");
                if (kbps <= 0.0)
                {
                    double vbr = ReadDouble(fmt, "vbr");
                    double abr = ReadDouble(fmt, "abr");
                    kbps = (vbr > 0.0 ? vbr : 0.0) + (abr > 0.0 ? abr : 0.0);
                }

                if (kbps > 0.0)
                {
                    return (long)(kbps * 1000.0 / 8.0 * durationSeconds);
                }
            }

            return 0;
        }

        private static string BuildFriendlyMetadataError(string stderrText, int exitCode)
        {
            string raw = stderrText ?? "";
            string lower = raw.ToLowerInvariant();

            if (lower.Contains("sign in to confirm") ||
                lower.Contains("confirm your age") ||
                lower.Contains("login required") ||
                lower.Contains("authentication"))
            {
                return "This media requires sign-in or age verification. Select a browser cookie source and try again.";
            }

            if (lower.Contains("private video") || lower.Contains("this video is private"))
            {
                return "This video is private and cannot be fetched without authorized browser cookies.";
            }

            if (lower.Contains("video unavailable") ||
                lower.Contains("this video is not available") ||
                lower.Contains("has been removed"))
            {
                return "This video is unavailable or has been removed.";
            }

            if (lower.Contains("could not copy") && lower.Contains("cookie"))
            {
                return "Could not read browser cookies while the browser is running. Close the browser or switch cookie source.";
            }

            if (lower.Contains("dpapi") || lower.Contains("failed to decrypt"))
            {
                return "Could not decrypt browser cookies. Try Firefox cookies or set cookies to None.";
            }

            if (lower.Contains("http error 403") || lower.Contains("403 forbidden"))
            {
                return "Access denied (HTTP 403). Try enabling browser cookies or updating yt-dlp.";
            }

            if (lower.Contains("http error 404") || lower.Contains("404 not found"))
            {
                return "Media not found (HTTP 404). Check that the URL is valid.";
            }

            if (lower.Contains("http error 429") || lower.Contains("too many requests"))
            {
                return "Rate-limited by the server (HTTP 429). Wait a moment or try using browser cookies.";
            }

            if (lower.Contains("unsupported url"))
            {
                return "This URL is not supported by yt-dlp.";
            }

            if (lower.Contains("no video formats found") || lower.Contains("unable to extract"))
            {
                return "Could not extract media formats from this link. Updating yt-dlp may resolve this.";
            }

            if (lower.Contains("getaddrinfo failed") ||
                lower.Contains("failed to resolve") ||
                lower.Contains("connection refused") ||
                lower.Contains("timed out"))
            {
                return "Network error while contacting the site. Check your internet connection.";
            }

            string lastErrorLine = ExtractLastErrorLine(raw);
            if (!string.IsNullOrEmpty(lastErrorLine))
            {
                if (lastErrorLine.Length > 220)
                {
                    return lastErrorLine.Substring(0, 217) + "...";
                }
                return lastErrorLine;
            }

            return string.Format("yt-dlp failed to fetch media metadata (exit code {0}).", exitCode);
        }

        private static string ExtractLastErrorLine(string stderr)
        {
            if (string.IsNullOrWhiteSpace(stderr))
            {
                return "";
            }

            string lastError = "";
            string lastNonEmpty = "";

            using (StringReader reader = new StringReader(stderr))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0)
                    {
                        continue;
                    }

                    lastNonEmpty = trimmed;
                    if (trimmed.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
                    {
                        lastError = trimmed.Substring(6).Trim();
                    }
                }
            }

            return !string.IsNullOrEmpty(lastError) ? lastError : lastNonEmpty;
        }

        private static List<object> GetList(Dictionary<string, object> dict, string key)
        {
            if (dict == null || string.IsNullOrEmpty(key))
            {
                return null;
            }

            object val;
            if (dict.TryGetValue(key, out val))
            {
                return val as List<object>;
            }

            return null;
        }

        private static long ReadLong(Dictionary<string, object> dict, string key)
        {
            if (dict == null)
            {
                return 0;
            }

            long val = JsonHelper.GetLong(dict, key, -1);
            if (val >= 0)
            {
                return val;
            }

            double dVal = JsonHelper.GetDouble(dict, key, -1.0);
            if (dVal >= 0.0)
            {
                return (long)dVal;
            }

            return 0;
        }

        private static double ReadDouble(Dictionary<string, object> dict, string key)
        {
            if (dict == null)
            {
                return 0.0;
            }

            double val = JsonHelper.GetDouble(dict, key, -1.0);
            if (val >= 0.0)
            {
                return val;
            }

            long lVal = JsonHelper.GetLong(dict, key, -1);
            if (lVal >= 0)
            {
                return (double)lVal;
            }

            return 0.0;
        }

        private static string FirstNonEmpty(params string[] values)
        {
            if (values == null)
            {
                return "";
            }

            for (int i = 0; i < values.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(values[i]))
                {
                    return values[i].Trim();
                }
            }

            return "";
        }

        private static bool IsYouTubeWebpUrl(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return false;
            }

            string lower = url.ToLowerInvariant();
            return lower.Contains("ytimg.com/vi_webp/") && lower.Contains(".webp");
        }

        private static string ConvertYouTubeWebpToJpg(string url)
        {
            string converted = url.Replace("/vi_webp/", "/vi/");
            int webpIndex = converted.IndexOf(".webp", StringComparison.OrdinalIgnoreCase);
            if (webpIndex >= 0)
            {
                converted = converted.Substring(0, webpIndex) + ".jpg" + converted.Substring(webpIndex + 5);
            }
            return converted;
        }

        private bool IsCurrentFetchGeneration(int generation)
        {
            lock (_fetchLock)
            {
                return _fetchGeneration == generation;
            }
        }

        private bool IsCurrentThumbGeneration(int generation)
        {
            lock (_thumbLock)
            {
                return _thumbGeneration == generation;
            }
        }

        private static void KillProcessTreeSafe(Process process)
        {
            if (process == null)
            {
                return;
            }

            int pid = -1;
            try
            {
                if (process.HasExited)
                {
                    return;
                }
                pid = process.Id;
            }
            catch
            {
                return;
            }

            if (pid > 0)
            {
                try
                {
                    ProcessStartInfo tk = new ProcessStartInfo();
                    tk.FileName = "taskkill";
                    tk.Arguments = string.Format("/PID {0} /T /F", pid);
                    tk.UseShellExecute = false;
                    tk.CreateNoWindow = true;

                    using (Process killer = Process.Start(tk))
                    {
                        if (killer != null)
                        {
                            killer.WaitForExit(1500);
                        }
                    }
                }
                catch
                {
                }
            }

            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch
            {
            }
        }

        private static void EnsureTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768;
            }
            catch
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                }
                catch
                {
                }
            }
        }

        private static void SafeInvokeMetadataCompleted(
            Action<MediaInfo, string> onCompleted,
            MediaInfo info,
            string errorMessage)
        {
            if (onCompleted == null)
            {
                return;
            }

            try
            {
                onCompleted(info, errorMessage);
            }
            catch
            {
            }
        }

        private static void SafeInvokeThumbnailLoaded(Action<Image> onLoaded, Image image)
        {
            if (onLoaded == null)
            {
                if (image != null)
                {
                    image.Dispose();
                }
                return;
            }

            try
            {
                onLoaded(image);
            }
            catch
            {
            }
        }

        private sealed class TimeoutWebClient : WebClient
        {
            private readonly int _timeoutMs;

            public TimeoutWebClient(int timeoutMs)
            {
                _timeoutMs = timeoutMs;
            }

            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest request = base.GetWebRequest(address);
                HttpWebRequest httpRequest = request as HttpWebRequest;
                if (httpRequest != null)
                {
                    httpRequest.Timeout = _timeoutMs;
                    httpRequest.ReadWriteTimeout = _timeoutMs;
                    httpRequest.AllowAutoRedirect = true;
                }
                return request;
            }
        }
    }
}
