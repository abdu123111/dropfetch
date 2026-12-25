using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;
using DropFetch.Core;

namespace DropFetch.Services
{
    public sealed class EngineProgressEventArgs : EventArgs
    {
        public string Component { get; set; }
        public double Percent { get; set; }
        public string Message { get; set; }

        public EngineProgressEventArgs()
        {
            Component = "";
            Percent = 0.0;
            Message = "";
        }

        public EngineProgressEventArgs(string component, double percent, string message)
        {
            Component = component ?? "";
            Percent = percent;
            Message = message ?? "";
        }
    }

    public sealed class EngineManager
    {
        private const string YtDlpDownloadUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
        private const string FfmpegPrimaryUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
        private const string FfmpegFallbackUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip";
        private const string UserAgentHeader = "DropFetch/1.1 (Windows NT)";
        private const int VersionProbeTimeoutMs = 4000;
        private const int HardwareProbeTimeoutMs = 3000;
        private const int HardwareProbeMaxOutputChars = 262144;

        private readonly string _binDirectory;
        private readonly object _installLock;
        private readonly object _encoderCacheLock;
        private readonly Dictionary<string, string> _hwEncoderCache;
        private bool _isInstalling;
        private volatile bool _cancelRequested;
        private WebClient _activeWebClient;

        public string BinDirectory
        {
            get { return _binDirectory; }
        }

        public EngineManager()
            : this(GetDefaultBinDirectory())
        {
        }

        public EngineManager(string customBinDir)
        {
            _installLock = new object();
            _encoderCacheLock = new object();
            _hwEncoderCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _isInstalling = false;
            _cancelRequested = false;
            _activeWebClient = null;

            if (string.IsNullOrWhiteSpace(customBinDir))
            {
                _binDirectory = GetDefaultBinDirectory();
            }
            else
            {
                _binDirectory = Path.GetFullPath(customBinDir.Trim());
            }
        }

        public EngineStatus Inspect()
        {
            EngineStatus status = new EngineStatus();

            string ytDlpPath = FindExecutable("yt-dlp.exe", null);
            if (!string.IsNullOrEmpty(ytDlpPath))
            {
                status.HasYtDlp = true;
                status.YtDlpPath = ytDlpPath;
                status.YtDlpVersion = ReadYtDlpVersion(ytDlpPath);
            }

            string ffmpegPath = FindExecutable("ffmpeg.exe", null);
            string ffmpegPreferredDir = null;
            if (!string.IsNullOrEmpty(ffmpegPath))
            {
                status.HasFfmpeg = true;
                status.FfmpegPath = ffmpegPath;
                status.FfmpegVersion = ReadFfmpegVersion(ffmpegPath);
                ffmpegPreferredDir = Path.GetDirectoryName(ffmpegPath);
            }

            string ffprobePath = FindExecutable("ffprobe.exe", ffmpegPreferredDir);
            if (!string.IsNullOrEmpty(ffprobePath))
            {
                status.FfprobePath = ffprobePath;
            }

            return status;
        }

        public string GetFfmpegDirectory(EngineStatus status)
        {
            EngineStatus effective = status;
            if (effective == null)
            {
                effective = Inspect();
            }

            if (effective != null && !string.IsNullOrEmpty(effective.FfmpegPath))
            {
                string dir = Path.GetDirectoryName(effective.FfmpegPath);
                return dir ?? "";
            }

            if (effective != null && !string.IsNullOrEmpty(effective.FfprobePath))
            {
                string dir = Path.GetDirectoryName(effective.FfprobePath);
                return dir ?? "";
            }

            return "";
        }

        public string DetectHardwareH264Encoder(EngineStatus status)
        {
            EngineStatus effective = status;
            if (effective == null)
            {
                effective = Inspect();
            }

            if (effective == null || string.IsNullOrEmpty(effective.FfmpegPath))
            {
                return "";
            }

            string ffmpegPath = effective.FfmpegPath;
            try
            {
                ffmpegPath = Path.GetFullPath(ffmpegPath);
            }
            catch
            {
            }

            if (!File.Exists(ffmpegPath))
            {
                return "";
            }

            lock (_encoderCacheLock)
            {
                string cached;
                if (_hwEncoderCache.TryGetValue(ffmpegPath, out cached))
                {
                    return cached ?? "";
                }
            }

            string detected = ProbeHardwareH264Encoder(ffmpegPath);

            lock (_encoderCacheLock)
            {
                _hwEncoderCache[ffmpegPath] = detected;
            }

            return detected;
        }

        public void InstallOrUpdateYtDlpAsync(
            Action<EngineProgressEventArgs> onProgress,
            Action<bool, string> onCompleted)
        {
            if (!TryBeginInstall())
            {
                SafeInvokeCompleted(onCompleted, false, "Another engine installation is already in progress.");
                return;
            }

            Thread worker = new Thread(delegate()
            {
                RunInstallYtDlp(onProgress, onCompleted);
            });
            worker.IsBackground = true;
            worker.Start();
        }

        public void InstallFfmpegAsync(
            Action<EngineProgressEventArgs> onProgress,
            Action<bool, string> onCompleted)
        {
            if (!TryBeginInstall())
            {
                SafeInvokeCompleted(onCompleted, false, "Another engine installation is already in progress.");
                return;
            }

            Thread worker = new Thread(delegate()
            {
                RunInstallFfmpeg(onProgress, onCompleted);
            });
            worker.IsBackground = true;
            worker.Start();
        }

        public void InstallAllEnginesAsync(
            Action<EngineProgressEventArgs> onProgress,
            Action<bool, string> onCompleted)
        {
            if (!TryBeginInstall())
            {
                SafeInvokeCompleted(onCompleted, false, "Another engine installation is already in progress.");
                return;
            }

            Thread worker = new Thread(delegate()
            {
                RunInstallAllEngines(onProgress, onCompleted);
            });
            worker.IsBackground = true;
            worker.Start();
        }

        public void CancelActiveInstall()
        {
            WebClient clientToCancel = null;
            lock (_installLock)
            {
                _cancelRequested = true;
                clientToCancel = _activeWebClient;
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

        private bool TryBeginInstall()
        {
            lock (_installLock)
            {
                if (_isInstalling)
                {
                    return false;
                }
                _isInstalling = true;
                _cancelRequested = false;
                _activeWebClient = null;
                return true;
            }
        }

        private void EndInstall()
        {
            lock (_installLock)
            {
                _isInstalling = false;
                _activeWebClient = null;
            }
        }

        private void RunInstallYtDlp(
            Action<EngineProgressEventArgs> onProgress,
            Action<bool, string> onCompleted)
        {
            bool ok = false;
            string resultMessage = "";

            try
            {
                ok = ExecuteInstallYtDlpCore(onProgress, out resultMessage);
            }
            catch (Exception ex)
            {
                ok = false;
                resultMessage = string.Format("yt-dlp installation failed: {0}", UnwrapExceptionMessage(ex));
            }
            finally
            {
                EndInstall();
            }

            SafeInvokeCompleted(onCompleted, ok, resultMessage);
        }

        private void RunInstallFfmpeg(
            Action<EngineProgressEventArgs> onProgress,
            Action<bool, string> onCompleted)
        {
            bool ok = false;
            string resultMessage = "";

            try
            {
                ok = ExecuteInstallFfmpegCore(onProgress, out resultMessage);
            }
            catch (Exception ex)
            {
                ok = false;
                resultMessage = string.Format("FFmpeg installation failed: {0}", UnwrapExceptionMessage(ex));
            }
            finally
            {
                EndInstall();
            }

            SafeInvokeCompleted(onCompleted, ok, resultMessage);
        }

        private void RunInstallAllEngines(
            Action<EngineProgressEventArgs> onProgress,
            Action<bool, string> onCompleted)
        {
            bool ok = false;
            string resultMessage = "";

            try
            {
                SafeInvokeProgress(onProgress, "engines", 0.0, "Checking installed engines...");

                if (_cancelRequested)
                {
                    ok = false;
                    resultMessage = "Engine installation cancelled.";
                }
                else
                {
                    EngineStatus status = Inspect();
                    bool needYtDlp = status == null || !status.HasYtDlp;
                    bool needFfmpeg = status == null || !status.HasFfmpeg;

                    if (needYtDlp && needFfmpeg)
                    {
                        string ytMessage;
                        bool ytOk = ExecuteInstallYtDlpCore(
                            CreateScaledProgressCallback(onProgress, 0.0, 40.0),
                            out ytMessage);

                        if (!ytOk)
                        {
                            ok = false;
                            resultMessage = ytMessage;
                        }
                        else if (_cancelRequested)
                        {
                            ok = false;
                            resultMessage = "Engine installation cancelled.";
                        }
                        else
                        {
                            string ffMessage;
                            bool ffOk = ExecuteInstallFfmpegCore(
                                CreateScaledProgressCallback(onProgress, 40.0, 100.0),
                                out ffMessage);

                            if (!ffOk)
                            {
                                ok = false;
                                resultMessage = ffMessage;
                            }
                            else
                            {
                                SafeInvokeProgress(onProgress, "engines", 100.0, "All media engines installed and ready.");
                                ok = true;
                                resultMessage = "yt-dlp and FFmpeg installed successfully.";
                            }
                        }
                    }
                    else if (needYtDlp)
                    {
                        ok = ExecuteInstallYtDlpCore(onProgress, out resultMessage);
                    }
                    else if (needFfmpeg)
                    {
                        ok = ExecuteInstallFfmpegCore(onProgress, out resultMessage);
                    }
                    else
                    {
                        string updateMessage;
                        bool updateOk = ExecuteInstallYtDlpCore(onProgress, out updateMessage);
                        ok = updateOk;
                        if (updateOk)
                        {
                            resultMessage = string.IsNullOrEmpty(updateMessage)
                                ? "All engines are ready and yt-dlp is up to date."
                                : updateMessage;
                        }
                        else
                        {
                            resultMessage = updateMessage;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ok = false;
                resultMessage = string.Format("Engine installation failed: {0}", UnwrapExceptionMessage(ex));
            }
            finally
            {
                EndInstall();
            }

            SafeInvokeCompleted(onCompleted, ok, resultMessage);
        }

        private static Action<EngineProgressEventArgs> CreateScaledProgressCallback(
            Action<EngineProgressEventArgs> target,
            double rangeStart,
            double rangeEnd)
        {
            if (target == null)
            {
                return null;
            }

            return delegate(EngineProgressEventArgs args)
            {
                if (args == null)
                {
                    return;
                }

                double raw = args.Percent;
                if (raw < 0.0) raw = 0.0;
                if (raw > 100.0) raw = 100.0;

                double scaled = rangeStart + (raw / 100.0) * (rangeEnd - rangeStart);
                SafeInvokeProgress(target, args.Component, scaled, args.Message);
            };
        }

        private bool ExecuteInstallYtDlpCore(
            Action<EngineProgressEventArgs> onProgress,
            out string resultMessage)
        {
            string tempPath = null;
            bool ok = false;
            resultMessage = "";

            try
            {
                EnsureTls12();
                Directory.CreateDirectory(_binDirectory);

                SafeInvokeProgress(onProgress, "yt-dlp", 0.0, "Connecting to GitHub for latest yt-dlp...");

                tempPath = Path.Combine(_binDirectory, "yt-dlp.exe.tmp." + Guid.NewGuid().ToString("N"));
                bool wasCancelled;
                string downloadError;

                bool downloaded = DownloadFileWithProgress(
                    YtDlpDownloadUrl,
                    tempPath,
                    "yt-dlp",
                    0.0,
                    95.0,
                    "Downloading yt-dlp",
                    onProgress,
                    out wasCancelled,
                    out downloadError);

                if (wasCancelled || _cancelRequested)
                {
                    ok = false;
                    resultMessage = "yt-dlp installation cancelled.";
                }
                else if (!downloaded)
                {
                    ok = false;
                    resultMessage = string.Format("Failed to download yt-dlp: {0}", downloadError);
                }
                else if (!IsValidWindowsExecutable(tempPath))
                {
                    ok = false;
                    resultMessage = "Downloaded yt-dlp file is invalid or incomplete.";
                }
                else
                {
                    SafeInvokeProgress(onProgress, "yt-dlp", 96.0, "Installing yt-dlp.exe...");
                    string targetPath = Path.Combine(_binDirectory, "yt-dlp.exe");
                    ReplaceFileCleanly(tempPath, targetPath, "yt-dlp.exe");
                    tempPath = null;

                    string version = ReadYtDlpVersion(targetPath);
                    SafeInvokeProgress(onProgress, "yt-dlp", 100.0, "yt-dlp installed successfully.");

                    ok = true;
                    if (!string.IsNullOrEmpty(version))
                    {
                        resultMessage = string.Format("yt-dlp {0} installed successfully.", version);
                    }
                    else
                    {
                        resultMessage = "yt-dlp installed successfully.";
                    }
                }
            }
            catch (Exception ex)
            {
                ok = false;
                resultMessage = string.Format("yt-dlp installation failed: {0}", UnwrapExceptionMessage(ex));
            }
            finally
            {
                TryDeleteFile(tempPath);
            }

            return ok;
        }

        private bool ExecuteInstallFfmpegCore(
            Action<EngineProgressEventArgs> onProgress,
            out string resultMessage)
        {
            string tempZipPath = null;
            string tempFfmpegPath = null;
            string tempFfprobePath = null;
            bool ok = false;
            resultMessage = "";

            try
            {
                EnsureTls12();
                Directory.CreateDirectory(_binDirectory);

                SafeInvokeProgress(onProgress, "ffmpeg", 0.0, "Connecting to download FFmpeg...");

                tempZipPath = Path.Combine(_binDirectory, "ffmpeg-download-" + Guid.NewGuid().ToString("N") + ".zip");
                bool wasCancelled;
                string downloadError;

                bool downloaded = DownloadFileWithProgress(
                    FfmpegPrimaryUrl,
                    tempZipPath,
                    "ffmpeg",
                    0.0,
                    80.0,
                    "Downloading FFmpeg",
                    onProgress,
                    out wasCancelled,
                    out downloadError);

                if (!downloaded && !wasCancelled && !_cancelRequested)
                {
                    TryDeleteFile(tempZipPath);
                    SafeInvokeProgress(onProgress, "ffmpeg", 2.0, "Primary mirror unavailable, trying GitHub mirror...");

                    downloaded = DownloadFileWithProgress(
                        FfmpegFallbackUrl,
                        tempZipPath,
                        "ffmpeg",
                        2.0,
                        80.0,
                        "Downloading FFmpeg (GitHub mirror)",
                        onProgress,
                        out wasCancelled,
                        out downloadError);
                }

                if (wasCancelled || _cancelRequested)
                {
                    ok = false;
                    resultMessage = "FFmpeg installation cancelled.";
                }
                else if (!downloaded)
                {
                    ok = false;
                    resultMessage = string.Format("Failed to download FFmpeg: {0}", downloadError);
                }
                else
                {
                    SafeInvokeProgress(onProgress, "ffmpeg", 80.0, "Extracting ffmpeg.exe and ffprobe.exe...");

                    string token = Guid.NewGuid().ToString("N");
                    tempFfmpegPath = Path.Combine(_binDirectory, "ffmpeg.exe.tmp." + token);
                    tempFfprobePath = Path.Combine(_binDirectory, "ffprobe.exe.tmp." + token);

                    bool extractedFfmpeg;
                    bool extractedFfprobe;
                    bool extractCancelled;
                    string extractError;

                    ExtractFfmpegBinaries(
                        tempZipPath,
                        tempFfmpegPath,
                        tempFfprobePath,
                        onProgress,
                        out extractedFfmpeg,
                        out extractedFfprobe,
                        out extractCancelled,
                        out extractError);

                    if (extractCancelled || _cancelRequested)
                    {
                        ok = false;
                        resultMessage = "FFmpeg installation cancelled.";
                    }
                    else if (!string.IsNullOrEmpty(extractError))
                    {
                        ok = false;
                        resultMessage = extractError;
                    }
                    else if (!extractedFfmpeg || !IsValidWindowsExecutable(tempFfmpegPath))
                    {
                        ok = false;
                        resultMessage = "ffmpeg.exe could not be found in the downloaded archive.";
                    }
                    else
                    {
                        SafeInvokeProgress(onProgress, "ffmpeg", 97.0, "Finalizing FFmpeg installation...");

                        string targetFfmpeg = Path.Combine(_binDirectory, "ffmpeg.exe");
                        ReplaceFileCleanly(tempFfmpegPath, targetFfmpeg, "ffmpeg.exe");
                        tempFfmpegPath = null;
                        ClearHardwareEncoderCache();

                        if (extractedFfprobe && IsValidWindowsExecutable(tempFfprobePath))
                        {
                            string targetFfprobe = Path.Combine(_binDirectory, "ffprobe.exe");
                            ReplaceFileCleanly(tempFfprobePath, targetFfprobe, "ffprobe.exe");
                            tempFfprobePath = null;
                        }

                        string version = ReadFfmpegVersion(targetFfmpeg);
                        SafeInvokeProgress(onProgress, "ffmpeg", 100.0, "FFmpeg installed successfully.");

                        ok = true;
                        if (!string.IsNullOrEmpty(version))
                        {
                            resultMessage = string.Format("FFmpeg {0} installed successfully.", version);
                        }
                        else
                        {
                            resultMessage = "FFmpeg installed successfully.";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ok = false;
                resultMessage = string.Format("FFmpeg installation failed: {0}", UnwrapExceptionMessage(ex));
            }
            finally
            {
                TryDeleteFile(tempZipPath);
                TryDeleteFile(tempFfmpegPath);
                TryDeleteFile(tempFfprobePath);
            }

            return ok;
        }

        private void ClearHardwareEncoderCache()
        {
            lock (_encoderCacheLock)
            {
                _hwEncoderCache.Clear();
            }
        }

        private bool DownloadFileWithProgress(
            string url,
            string destinationPath,
            string component,
            double progressStart,
            double progressEnd,
            string label,
            Action<EngineProgressEventArgs> onProgress,
            out bool wasCancelled,
            out string errorMessage)
        {
            wasCancelled = false;
            errorMessage = "";

            DownloadWebClient client = new DownloadWebClient(600000, 60000);
            client.Headers.Add("User-Agent", UserAgentHeader);

            lock (_installLock)
            {
                if (_cancelRequested)
                {
                    client.Dispose();
                    wasCancelled = true;
                    return false;
                }
                _activeWebClient = client;
            }

            ManualResetEvent doneEvent = new ManualResetEvent(false);
            bool completedCancelled = false;
            string completedError = "";
            double lastReportedPercent = -10.0;
            long lastReportTicks = 0;

            try
            {
                client.DownloadProgressChanged += delegate(object sender, DownloadProgressChangedEventArgs e)
                {
                    if (_cancelRequested)
                    {
                        return;
                    }

                    double percent = progressStart;
                    string msg;

                    if (e.TotalBytesToReceive > 0)
                    {
                        double ratio = (double)e.BytesReceived / (double)e.TotalBytesToReceive;
                        if (ratio < 0.0) ratio = 0.0;
                        if (ratio > 1.0) ratio = 1.0;
                        percent = progressStart + ratio * (progressEnd - progressStart);
                        msg = string.Format(
                            "{0} ({1} / {2})",
                            label,
                            PlatformDetector.FormatBytes(e.BytesReceived),
                            PlatformDetector.FormatBytes(e.TotalBytesToReceive));
                    }
                    else
                    {
                        double pseudoRatio = Math.Min(0.9, (double)e.BytesReceived / (50.0 * 1024.0 * 1024.0));
                        percent = progressStart + pseudoRatio * (progressEnd - progressStart);
                        msg = string.Format(
                            "{0} ({1})",
                            label,
                            PlatformDetector.FormatBytes(e.BytesReceived));
                    }

                    long nowTicks = DateTime.UtcNow.Ticks;
                    bool enoughTime = (nowTicks - lastReportTicks) >= TimeSpan.FromMilliseconds(150).Ticks;
                    bool enoughDelta = Math.Abs(percent - lastReportedPercent) >= 1.0;
                    if (enoughTime || enoughDelta || percent >= progressEnd)
                    {
                        lastReportTicks = nowTicks;
                        lastReportedPercent = percent;
                        SafeInvokeProgress(onProgress, component, percent, msg);
                    }
                };

                client.DownloadFileCompleted += delegate(object sender, System.ComponentModel.AsyncCompletedEventArgs e)
                {
                    if (e.Cancelled || _cancelRequested)
                    {
                        completedCancelled = true;
                    }
                    else if (e.Error != null)
                    {
                        WebException webEx = e.Error as WebException;
                        if (webEx != null && webEx.Status == WebExceptionStatus.RequestCanceled)
                        {
                            completedCancelled = true;
                        }
                        else
                        {
                            completedError = UnwrapExceptionMessage(e.Error);
                        }
                    }
                    doneEvent.Set();
                };

                client.DownloadFileAsync(new Uri(url), destinationPath);
                doneEvent.WaitOne();

                if (completedCancelled || _cancelRequested)
                {
                    wasCancelled = true;
                    return false;
                }

                if (!string.IsNullOrEmpty(completedError))
                {
                    errorMessage = completedError;
                    return false;
                }

                if (!File.Exists(destinationPath))
                {
                    errorMessage = "Downloaded file was not written to disk.";
                    return false;
                }

                FileInfo fi = new FileInfo(destinationPath);
                if (fi.Length <= 0)
                {
                    errorMessage = "Downloaded file is empty.";
                    return false;
                }

                SafeInvokeProgress(onProgress, component, progressEnd, string.Format("{0} complete.", label));
                return true;
            }
            catch (Exception ex)
            {
                if (_cancelRequested)
                {
                    wasCancelled = true;
                }
                else
                {
                    errorMessage = UnwrapExceptionMessage(ex);
                }
                return false;
            }
            finally
            {
                lock (_installLock)
                {
                    if (_activeWebClient == client)
                    {
                        _activeWebClient = null;
                    }
                }
                doneEvent.Close();
                client.Dispose();
            }
        }

        private void ExtractFfmpegBinaries(
            string zipPath,
            string tempFfmpegPath,
            string tempFfprobePath,
            Action<EngineProgressEventArgs> onProgress,
            out bool extractedFfmpeg,
            out bool extractedFfprobe,
            out bool wasCancelled,
            out string errorMessage)
        {
            extractedFfmpeg = false;
            extractedFfprobe = false;
            wasCancelled = false;
            errorMessage = "";

            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                ZipArchiveEntry ffmpegEntry = null;
                ZipArchiveEntry ffprobeEntry = null;

                for (int i = 0; i < archive.Entries.Count; i++)
                {
                    ZipArchiveEntry entry = archive.Entries[i];
                    if (entry == null || entry.Length <= 0)
                    {
                        continue;
                    }

                    string fileName = GetZipEntryFileName(entry.FullName);
                    if (ffmpegEntry == null && string.Equals(fileName, "ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        ffmpegEntry = entry;
                    }
                    else if (ffprobeEntry == null && string.Equals(fileName, "ffprobe.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        ffprobeEntry = entry;
                    }

                    if (ffmpegEntry != null && ffprobeEntry != null)
                    {
                        break;
                    }
                }

                if (ffmpegEntry == null)
                {
                    errorMessage = "Downloaded archive does not contain ffmpeg.exe.";
                    return;
                }

                long totalBytes = ffmpegEntry.Length + (ffprobeEntry != null ? ffprobeEntry.Length : 0L);
                long copiedTotal = 0L;

                if (!ExtractEntryWithProgress(
                    ffmpegEntry,
                    tempFfmpegPath,
                    "Extracting ffmpeg.exe...",
                    totalBytes,
                    ref copiedTotal,
                    onProgress,
                    out wasCancelled))
                {
                    if (!wasCancelled)
                    {
                        errorMessage = "Failed while extracting ffmpeg.exe.";
                    }
                    return;
                }
                extractedFfmpeg = true;

                if (ffprobeEntry != null)
                {
                    if (!ExtractEntryWithProgress(
                        ffprobeEntry,
                        tempFfprobePath,
                        "Extracting ffprobe.exe...",
                        totalBytes,
                        ref copiedTotal,
                        onProgress,
                        out wasCancelled))
                    {
                        if (!wasCancelled)
                        {
                            errorMessage = "Failed while extracting ffprobe.exe.";
                        }
                        return;
                    }
                    extractedFfprobe = true;
                }
            }
        }

        private bool ExtractEntryWithProgress(
            ZipArchiveEntry entry,
            string destinationPath,
            string message,
            long totalBytes,
            ref long copiedTotal,
            Action<EngineProgressEventArgs> onProgress,
            out bool wasCancelled)
        {
            wasCancelled = false;
            byte[] buffer = new byte[81920];
            long lastReportTicks = 0;

            using (Stream input = entry.Open())
            using (FileStream output = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (_cancelRequested)
                    {
                        wasCancelled = true;
                        return false;
                    }

                    output.Write(buffer, 0, read);
                    copiedTotal += read;

                    long nowTicks = DateTime.UtcNow.Ticks;
                    if ((nowTicks - lastReportTicks) >= TimeSpan.FromMilliseconds(120).Ticks)
                    {
                        lastReportTicks = nowTicks;
                        double ratio = totalBytes > 0 ? Math.Min(1.0, (double)copiedTotal / (double)totalBytes) : 0.5;
                        double pct = 80.0 + ratio * 16.0;
                        SafeInvokeProgress(onProgress, "ffmpeg", pct, message);
                    }
                }
            }

            double finalRatio = totalBytes > 0 ? Math.Min(1.0, (double)copiedTotal / (double)totalBytes) : 1.0;
            SafeInvokeProgress(onProgress, "ffmpeg", 80.0 + finalRatio * 16.0, message);
            return true;
        }

        private string FindExecutable(string executableName, string preferredDir)
        {
            string found;

            if (!string.IsNullOrEmpty(preferredDir))
            {
                found = CheckDirectoryForExe(preferredDir, executableName);
                if (!string.IsNullOrEmpty(found))
                {
                    return found;
                }
            }

            found = CheckDirectoryForExe(_binDirectory, executableName);
            if (!string.IsNullOrEmpty(found))
            {
                return found;
            }

            string appBase = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(appBase))
            {
                string appBin = Path.Combine(appBase, "bin");
                found = CheckDirectoryForExe(appBin, executableName);
                if (!string.IsNullOrEmpty(found))
                {
                    return found;
                }
            }

            string pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (!string.IsNullOrEmpty(pathEnv))
            {
                string[] parts = pathEnv.Split(Path.PathSeparator);
                for (int i = 0; i < parts.Length; i++)
                {
                    string rawDir = parts[i];
                    if (string.IsNullOrWhiteSpace(rawDir))
                    {
                        continue;
                    }

                    string cleanedDir = rawDir.Trim().Trim('"');
                    found = CheckDirectoryForExe(cleanedDir, executableName);
                    if (!string.IsNullOrEmpty(found))
                    {
                        return found;
                    }
                }
            }

            return "";
        }

        private static string CheckDirectoryForExe(string directory, string executableName)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return "";
            }

            try
            {
                string candidate = Path.Combine(directory, executableName);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }
            catch
            {
            }

            return "";
        }

        private static string ReadYtDlpVersion(string ytDlpPath)
        {
            string output = RunQuickVersionProbe(ytDlpPath, "--version", VersionProbeTimeoutMs);
            return GetFirstNonEmptyLine(output);
        }

        private static string ReadFfmpegVersion(string ffmpegPath)
        {
            string output = RunQuickVersionProbe(ffmpegPath, "-version", VersionProbeTimeoutMs);
            string firstLine = GetFirstNonEmptyLine(output);
            if (string.IsNullOrEmpty(firstLine))
            {
                return "";
            }

            const string prefix = "ffmpeg version ";
            if (firstLine.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string rest = firstLine.Substring(prefix.Length).Trim();
                int spaceIdx = rest.IndexOf(' ');
                if (spaceIdx > 0)
                {
                    return rest.Substring(0, spaceIdx).Trim();
                }
                return rest;
            }

            return firstLine;
        }

        private static string ProbeHardwareH264Encoder(string ffmpegPath)
        {
            string output = RunQuickProbe(
                ffmpegPath,
                "-hide_banner -encoders",
                HardwareProbeTimeoutMs,
                HardwareProbeMaxOutputChars);

            if (string.IsNullOrWhiteSpace(output))
            {
                return "";
            }

            bool hasNvenc = false;
            bool hasAmf = false;
            bool hasQsv = false;

            using (StringReader reader = new StringReader(output))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (LineMatchesEncoder(line, "h264_nvenc"))
                    {
                        hasNvenc = true;
                    }
                    else if (LineMatchesEncoder(line, "h264_amf"))
                    {
                        hasAmf = true;
                    }
                    else if (LineMatchesEncoder(line, "h264_qsv"))
                    {
                        hasQsv = true;
                    }
                }
            }

            if (hasNvenc)
            {
                return "h264_nvenc";
            }
            if (hasAmf)
            {
                return "h264_amf";
            }
            if (hasQsv)
            {
                return "h264_qsv";
            }

            return "";
        }

        private static bool LineMatchesEncoder(string line, string encoderName)
        {
            if (string.IsNullOrWhiteSpace(line) || string.IsNullOrEmpty(encoderName))
            {
                return false;
            }

            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                return false;
            }

            string[] tokens = trimmed.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                return false;
            }

            if (tokens.Length == 1)
            {
                return string.Equals(tokens[0], encoderName, StringComparison.OrdinalIgnoreCase);
            }

            if (string.Equals(tokens[0], encoderName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (tokens[0].Length > 0 && (tokens[0][0] == 'V' || tokens[0][0] == 'v') &&
                string.Equals(tokens[1], encoderName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private static string RunQuickVersionProbe(string exePath, string arguments, int timeoutMs)
        {
            return RunQuickProbe(exePath, arguments, timeoutMs, 4096);
        }

        private static string RunQuickProbe(string exePath, string arguments, int timeoutMs, int maxOutputChars)
        {
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
            {
                return "";
            }

            int cap = maxOutputChars > 0 ? maxOutputChars : 4096;
            Process process = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exePath;
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                StringBuilder stdout = new StringBuilder();
                object sync = new object();

                process = new Process();
                process.StartInfo = psi;
                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        lock (sync)
                        {
                            if (stdout.Length < cap)
                            {
                                stdout.AppendLine(e.Data);
                            }
                        }
                    }
                };
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    // Drain stderr so the child process never blocks on a full pipe.
                };

                if (!process.Start())
                {
                    return "";
                }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                bool exited = process.WaitForExit(timeoutMs);
                if (!exited)
                {
                    try
                    {
                        process.Kill();
                    }
                    catch
                    {
                    }
                    return "";
                }

                process.WaitForExit();

                lock (sync)
                {
                    return stdout.ToString();
                }
            }
            catch
            {
                return "";
            }
            finally
            {
                if (process != null)
                {
                    process.Dispose();
                }
            }
        }

        private static string GetFirstNonEmptyLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "";
            }

            using (StringReader reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length > 0)
                    {
                        return trimmed;
                    }
                }
            }

            return "";
        }

        private static string GetZipEntryFileName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
            {
                return "";
            }

            string normalized = fullName.Replace('\\', '/');
            int slashIndex = normalized.LastIndexOf('/');
            if (slashIndex >= 0)
            {
                if (slashIndex + 1 >= normalized.Length)
                {
                    return "";
                }
                return normalized.Substring(slashIndex + 1);
            }

            return normalized;
        }

        private static bool IsValidWindowsExecutable(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return false;
            }

            try
            {
                FileInfo info = new FileInfo(filePath);
                if (info.Length < 1024)
                {
                    return false;
                }

                byte[] header = new byte[2];
                using (FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    int read = fs.Read(header, 0, 2);
                    return read == 2 && header[0] == (byte)'M' && header[1] == (byte)'Z';
                }
            }
            catch
            {
                return false;
            }
        }

        private static void ReplaceFileCleanly(string sourceTempPath, string destinationPath, string displayFileName)
        {
            try
            {
                if (File.Exists(destinationPath))
                {
                    File.Delete(destinationPath);
                }
                File.Move(sourceTempPath, destinationPath);
            }
            catch (IOException)
            {
                throw new IOException(string.Format(
                    "{0} is currently in use. Stop active downloads or tools and try again.",
                    displayFileName));
            }
            catch (UnauthorizedAccessException)
            {
                throw new IOException(string.Format(
                    "Access denied replacing {0}. Make sure it is not currently running.",
                    displayFileName));
            }
        }

        private static void TryDeleteFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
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

        private static string GetDefaultBinDirectory()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin");
            }
            return Path.Combine(localAppData, "DropFetch", "bin");
        }

        private static string UnwrapExceptionMessage(Exception ex)
        {
            if (ex == null)
            {
                return "Unknown error.";
            }

            Exception current = ex;
            while (current.InnerException != null)
            {
                current = current.InnerException;
            }

            return string.IsNullOrWhiteSpace(current.Message) ? ex.Message : current.Message;
        }

        private static void SafeInvokeProgress(
            Action<EngineProgressEventArgs> onProgress,
            string component,
            double percent,
            string message)
        {
            if (onProgress == null)
            {
                return;
            }

            double clamped = percent;
            if (clamped < 0.0) clamped = 0.0;
            if (clamped > 100.0) clamped = 100.0;

            try
            {
                onProgress(new EngineProgressEventArgs(component, clamped, message));
            }
            catch
            {
            }
        }

        private static void SafeInvokeCompleted(Action<bool, string> onCompleted, bool ok, string message)
        {
            if (onCompleted == null)
            {
                return;
            }

            try
            {
                onCompleted(ok, message ?? "");
            }
            catch
            {
            }
        }

        private sealed class DownloadWebClient : WebClient
        {
            private readonly int _timeoutMs;
            private readonly int _readWriteTimeoutMs;

            public DownloadWebClient(int timeoutMs, int readWriteTimeoutMs)
            {
                _timeoutMs = timeoutMs;
                _readWriteTimeoutMs = readWriteTimeoutMs;
            }

            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest request = base.GetWebRequest(address);
                HttpWebRequest httpRequest = request as HttpWebRequest;
                if (httpRequest != null)
                {
                    httpRequest.Timeout = _timeoutMs;
                    httpRequest.ReadWriteTimeout = _readWriteTimeoutMs;
                    httpRequest.AllowAutoRedirect = true;
                }
                return request;
            }
        }
    }
}
