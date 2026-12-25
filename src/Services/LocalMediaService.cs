using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using DropFetch.Core;

namespace DropFetch.Services
{
    public sealed class LocalMediaService : IDisposable
    {
        private static readonly Regex FfmpegDurationRegex = new Regex(
            @"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly EngineManager _engineManager;
        private readonly object _sync;
        private Process _activeProcess;
        private bool _isBusy;
        private bool _cancelRequested;
        private bool _disposed;

        private sealed class RequestSnapshot
        {
            public string InputFilePath;
            public string OutputFilePath;
            public LocalToolAction Action;
            public string TrimStart;
            public string TrimEnd;
            public double TargetMaxMegabytes;
            public bool PreferHardwareEncoding;
            public int GifFps;
            public int GifWidth;
        }

        private sealed class RunResult
        {
            public bool Ok;
            public string OutputPath;
            public string ErrorMessage;
        }

        private sealed class FfmpegPassResult
        {
            public bool Cancelled;
            public bool StartFailed;
            public int ExitCode;
            public string ErrorMessage;
        }

        public LocalMediaService(EngineManager engineManager)
        {
            if (engineManager == null)
            {
                throw new ArgumentNullException("engineManager");
            }

            _engineManager = engineManager;
            _sync = new object();
            _activeProcess = null;
            _isBusy = false;
            _cancelRequested = false;
            _disposed = false;
        }

        public bool IsBusy
        {
            get
            {
                lock (_sync)
                {
                    return _isBusy;
                }
            }
        }

        public double ProbeDurationSeconds(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return 0.0;
            }

            EngineStatus status = null;
            try
            {
                status = _engineManager.Inspect();
            }
            catch
            {
                return 0.0;
            }

            if (status == null)
            {
                return 0.0;
            }

            string ffprobePath = ResolveFfprobePath(status);
            if (!string.IsNullOrEmpty(ffprobePath) && File.Exists(ffprobePath))
            {
                double probed = RunFfprobeDuration(ffprobePath, filePath);
                if (probed > 0.0)
                {
                    return probed;
                }
            }

            if (status.HasFfmpeg && !string.IsNullOrEmpty(status.FfmpegPath) && File.Exists(status.FfmpegPath))
            {
                double fallback = RunFfmpegDurationFallback(status.FfmpegPath, filePath);
                if (fallback > 0.0)
                {
                    return fallback;
                }
            }

            return 0.0;
        }

        public string SuggestOutputPath(string inputPath, LocalToolAction action)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                return string.Empty;
            }

            string dir = Path.GetDirectoryName(inputPath);
            if (dir == null)
            {
                dir = string.Empty;
            }

            string baseName = Path.GetFileNameWithoutExtension(inputPath);
            if (string.IsNullOrWhiteSpace(baseName))
            {
                baseName = "clip";
            }

            string suffix = string.Empty;
            string extension = ".mp4";

            switch (action)
            {
                case LocalToolAction.Discord20Mb:
                    suffix = "_discord20mb";
                    extension = ".mp4";
                    break;
                case LocalToolAction.LosslessTrim:
                    suffix = "_trimmed";
                    string inputExt = Path.GetExtension(inputPath);
                    extension = string.IsNullOrWhiteSpace(inputExt) ? ".mp4" : inputExt.ToLowerInvariant();
                    break;
                case LocalToolAction.ExtractMp3:
                    suffix = string.Empty;
                    extension = ".mp3";
                    break;
                case LocalToolAction.ExtractWav:
                    suffix = string.Empty;
                    extension = ".wav";
                    break;
                case LocalToolAction.ConvertMp4:
                    suffix = "_converted";
                    extension = ".mp4";
                    break;
                case LocalToolAction.MakeGif:
                    suffix = string.Empty;
                    extension = ".gif";
                    break;
                default:
                    suffix = "_out";
                    extension = ".mp4";
                    break;
            }

            string candidate = Path.Combine(dir, baseName + suffix + extension);
            if (!PathCollides(candidate, inputPath))
            {
                return candidate;
            }

            int counter = 2;
            while (counter < 10000)
            {
                string numbered = Path.Combine(
                    dir,
                    string.Format(CultureInfo.InvariantCulture, "{0}{1}_{2}{3}", baseName, suffix, counter, extension));

                if (!PathCollides(numbered, inputPath))
                {
                    return numbered;
                }

                counter++;
            }

            return Path.Combine(
                dir,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}{1}_{2}{3}",
                    baseName,
                    suffix,
                    Guid.NewGuid().ToString("N").Substring(0, 6),
                    extension));
        }

        public void RunAsync(
            LocalToolRequest request,
            Action<LocalToolProgress> onProgress,
            Action<bool, string, string> onCompleted)
        {
            if (request == null)
            {
                InvokeCompleted(onCompleted, false, string.Empty, "No local media request was provided.");
                return;
            }

            if (string.IsNullOrWhiteSpace(request.InputFilePath) || !File.Exists(request.InputFilePath))
            {
                InvokeCompleted(onCompleted, false, string.Empty, "Input file does not exist.");
                return;
            }

            string rejectReason = null;
            lock (_sync)
            {
                if (_disposed)
                {
                    rejectReason = "Local media service has been disposed.";
                }
                else if (_isBusy)
                {
                    rejectReason = "Another local media job is already running.";
                }
                else
                {
                    _isBusy = true;
                    _cancelRequested = false;
                }
            }

            if (rejectReason != null)
            {
                InvokeCompleted(onCompleted, false, string.Empty, rejectReason);
                return;
            }

            RequestSnapshot snapshot = new RequestSnapshot();
            snapshot.InputFilePath = request.InputFilePath.Trim();
            snapshot.OutputFilePath = request.OutputFilePath != null ? request.OutputFilePath.Trim() : string.Empty;
            snapshot.Action = request.Action;
            snapshot.TrimStart = request.TrimStart != null ? request.TrimStart.Trim() : string.Empty;
            snapshot.TrimEnd = request.TrimEnd != null ? request.TrimEnd.Trim() : string.Empty;
            snapshot.TargetMaxMegabytes = (!double.IsNaN(request.TargetMaxMegabytes) &&
                !double.IsInfinity(request.TargetMaxMegabytes) &&
                request.TargetMaxMegabytes > 0.0)
                ? request.TargetMaxMegabytes
                : AppMeta.DefaultDiscordTargetMb;
            snapshot.PreferHardwareEncoding = request.PreferHardwareEncoding;
            snapshot.GifFps = request.GifFps > 0 ? request.GifFps : 15;
            snapshot.GifWidth = request.GifWidth > 0 ? request.GifWidth : 480;

            Thread worker = new Thread(delegate()
            {
                RunResult result = new RunResult();
                result.Ok = false;
                result.OutputPath = string.Empty;
                result.ErrorMessage = "Unknown error.";

                try
                {
                    result = ExecuteWork(snapshot, onProgress);
                }
                catch (Exception ex)
                {
                    result.Ok = false;
                    result.OutputPath = string.Empty;
                    result.ErrorMessage = ex.Message;
                }
                finally
                {
                    lock (_sync)
                    {
                        _activeProcess = null;
                        _isBusy = false;
                    }
                }

                InvokeCompleted(onCompleted, result.Ok, result.OutputPath, result.ErrorMessage);
            });

            worker.IsBackground = true;
            worker.Name = "DropFetch.LocalMediaWorker";
            worker.Start();
        }

        public void Cancel()
        {
            Process procToKill = null;
            lock (_sync)
            {
                _cancelRequested = true;
                procToKill = _activeProcess;
            }

            if (procToKill != null)
            {
                try
                {
                    if (!procToKill.HasExited)
                    {
                        procToKill.Kill();
                    }
                }
                catch
                {
                    // Process may have already exited.
                }
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            Cancel();
        }

        private RunResult ExecuteWork(RequestSnapshot req, Action<LocalToolProgress> onProgress)
        {
            RunResult res = new RunResult();
            res.Ok = false;
            res.OutputPath = string.Empty;
            res.ErrorMessage = string.Empty;

            EngineStatus engine = _engineManager.Inspect();
            if (engine == null || !engine.HasFfmpeg || string.IsNullOrEmpty(engine.FfmpegPath) || !File.Exists(engine.FfmpegPath))
            {
                res.ErrorMessage = "FFmpeg is not installed. Open Settings to install FFmpeg first.";
                return res;
            }

            bool hasStart = !string.IsNullOrWhiteSpace(req.TrimStart);
            bool hasEnd = !string.IsNullOrWhiteSpace(req.TrimEnd);
            double startSeconds = 0.0;
            double endSeconds = 0.0;
            string parseError = string.Empty;

            if (hasStart)
            {
                if (!PlatformDetector.TryParseTimestamp(req.TrimStart, out startSeconds, out parseError))
                {
                    res.ErrorMessage = "Invalid trim start time: " + parseError;
                    return res;
                }
            }

            if (hasEnd)
            {
                if (!PlatformDetector.TryParseTimestamp(req.TrimEnd, out endSeconds, out parseError))
                {
                    res.ErrorMessage = "Invalid trim end time: " + parseError;
                    return res;
                }
            }

            if (hasStart && hasEnd && endSeconds <= startSeconds)
            {
                res.ErrorMessage = "Trim end time must be greater than trim start time.";
                return res;
            }

            string outputPath = req.OutputFilePath;
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                outputPath = SuggestOutputPath(req.InputFilePath, req.Action);
            }
            else if (PathsEqual(outputPath, req.InputFilePath))
            {
                outputPath = SuggestOutputPath(req.InputFilePath, req.Action);
            }

            string outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            ReportProgress(onProgress, 0.0, "Probing input media...", outputPath);

            double probedDuration = ProbeDurationSeconds(req.InputFilePath);
            if (IsCancelRequested())
            {
                res.ErrorMessage = "Operation cancelled.";
                return res;
            }

            double effectiveDuration = ComputeEffectiveDuration(probedDuration, hasStart, startSeconds, hasEnd, endSeconds);

            bool usesH264Encoder = (req.Action == LocalToolAction.Discord20Mb || req.Action == LocalToolAction.ConvertMp4);
            string videoEncoder = "libx264";
            if (usesH264Encoder && req.PreferHardwareEncoding)
            {
                string detected = string.Empty;
                try
                {
                    detected = _engineManager.DetectHardwareH264Encoder(engine);
                }
                catch
                {
                    detected = string.Empty;
                }

                if (!string.IsNullOrWhiteSpace(detected))
                {
                    videoEncoder = detected.Trim();
                }

                if (IsCancelRequested())
                {
                    res.ErrorMessage = "Operation cancelled.";
                    return res;
                }
            }

            List<string> args = BuildFfmpegArgs(
                req,
                outputPath,
                effectiveDuration,
                hasStart,
                startSeconds,
                hasEnd,
                endSeconds,
                videoEncoder);

            string progressLabel = FormatProgressActionLabel(req.Action, usesH264Encoder, videoEncoder);
            FfmpegPassResult passResult = RunFfmpegProcess(
                engine.FfmpegPath,
                args,
                outputPath,
                effectiveDuration,
                progressLabel,
                onProgress);

            if (passResult.Cancelled || IsCancelRequested())
            {
                TryDeleteFile(outputPath);
                res.ErrorMessage = "Operation cancelled.";
                return res;
            }

            if (passResult.ExitCode != 0)
            {
                TryDeleteFile(outputPath);

                bool usedHardwareEncoder = usesH264Encoder &&
                    !string.Equals(videoEncoder, "libx264", StringComparison.OrdinalIgnoreCase);

                if (usedHardwareEncoder && !passResult.StartFailed && !IsCancelRequested())
                {
                    ReportProgress(
                        onProgress,
                        0.0,
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "{0} unavailable, falling back to libx264...",
                            FormatEncoderDisplayName(videoEncoder)),
                        outputPath);

                    videoEncoder = "libx264";
                    args = BuildFfmpegArgs(
                        req,
                        outputPath,
                        effectiveDuration,
                        hasStart,
                        startSeconds,
                        hasEnd,
                        endSeconds,
                        videoEncoder);

                    progressLabel = FormatProgressActionLabel(req.Action, usesH264Encoder, videoEncoder);
                    passResult = RunFfmpegProcess(
                        engine.FfmpegPath,
                        args,
                        outputPath,
                        effectiveDuration,
                        progressLabel,
                        onProgress);

                    if (passResult.Cancelled || IsCancelRequested())
                    {
                        TryDeleteFile(outputPath);
                        res.ErrorMessage = "Operation cancelled.";
                        return res;
                    }
                }
            }

            if (passResult.ExitCode != 0)
            {
                TryDeleteFile(outputPath);
                res.ErrorMessage = passResult.ErrorMessage;
                return res;
            }

            if (!File.Exists(outputPath))
            {
                res.ErrorMessage = "FFmpeg finished, but the output file was not created.";
                return res;
            }

            ReportProgress(onProgress, 100.0, "Completed", outputPath);
            res.Ok = true;
            res.OutputPath = outputPath;
            res.ErrorMessage = string.Empty;
            return res;
        }

        private FfmpegPassResult RunFfmpegProcess(
            string ffmpegPath,
            List<string> args,
            string outputPath,
            double effectiveDuration,
            string actionLabel,
            Action<LocalToolProgress> onProgress)
        {
            FfmpegPassResult passResult = new FfmpegPassResult();
            passResult.Cancelled = false;
            passResult.StartFailed = false;
            passResult.ExitCode = -1;
            passResult.ErrorMessage = string.Empty;

            ReportProgress(onProgress, 0.0, actionLabel + "...", outputPath);

            StringBuilder stderrBuilder = new StringBuilder();
            object stderrLock = new object();
            double lastReportedPercent = -1.0;
            long lastReportTicks = 0;

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = ffmpegPath;
            psi.Arguments = YtDlpArgBuilder.JoinArgs(args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardInput = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            using (Process proc = new Process())
            {
                proc.StartInfo = psi;
                proc.EnableRaisingEvents = false;

                proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    // Drain stdout so FFmpeg never blocks.
                };

                proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (string.IsNullOrEmpty(e.Data))
                    {
                        return;
                    }

                    lock (stderrLock)
                    {
                        if (stderrBuilder.Length < 32768)
                        {
                            stderrBuilder.AppendLine(e.Data);
                        }
                    }

                    double timeSec = OutputParser.ParseFfmpegTimeSeconds(e.Data);
                    if (timeSec >= 0.0)
                    {
                        double pct = 0.0;
                        string statusText;

                        if (effectiveDuration > 0.0)
                        {
                            pct = (timeSec / effectiveDuration) * 100.0;
                            if (pct < 0.0)
                            {
                                pct = 0.0;
                            }
                            else if (pct > 99.5)
                            {
                                pct = 99.5;
                            }

                            statusText = string.Format(
                                CultureInfo.InvariantCulture,
                                "{0}... {1:0}% ({2} / {3})",
                                actionLabel,
                                pct,
                                PlatformDetector.FormatTimestamp(timeSec),
                                PlatformDetector.FormatTimestamp(effectiveDuration));
                        }
                        else
                        {
                            statusText = string.Format(
                                CultureInfo.InvariantCulture,
                                "{0}... {1}",
                                actionLabel,
                                PlatformDetector.FormatTimestamp(timeSec));
                        }

                        long nowTicks = DateTime.UtcNow.Ticks;
                        bool shouldReport =
                            lastReportedPercent < 0.0 ||
                            Math.Abs(pct - lastReportedPercent) >= 0.5 ||
                            (nowTicks - lastReportTicks) >= TimeSpan.TicksPerMillisecond * 200;

                        if (shouldReport)
                        {
                            lastReportedPercent = pct;
                            lastReportTicks = nowTicks;
                            ReportProgress(onProgress, pct, statusText, outputPath);
                        }
                    }
                };

                if (!proc.Start())
                {
                    passResult.StartFailed = true;
                    passResult.ErrorMessage = "Failed to start FFmpeg process.";
                    return passResult;
                }

                try
                {
                    try
                    {
                        proc.StandardInput.Close();
                    }
                    catch
                    {
                        // Ignore stdin close errors.
                    }

                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();

                    bool cancelImmediately = false;
                    lock (_sync)
                    {
                        _activeProcess = proc;
                        cancelImmediately = _cancelRequested;
                    }

                    if (cancelImmediately)
                    {
                        try
                        {
                            if (!proc.HasExited)
                            {
                                proc.Kill();
                            }
                        }
                        catch
                        {
                        }
                    }

                    proc.WaitForExit();
                }
                finally
                {
                    lock (_sync)
                    {
                        if (_activeProcess == proc)
                        {
                            _activeProcess = null;
                        }
                    }
                }

                if (IsCancelRequested())
                {
                    passResult.Cancelled = true;
                    passResult.ErrorMessage = "Operation cancelled.";
                    return passResult;
                }

                passResult.ExitCode = proc.ExitCode;
                if (proc.ExitCode != 0)
                {
                    string stderrText;
                    lock (stderrLock)
                    {
                        stderrText = stderrBuilder.ToString();
                    }

                    string friendly = OutputParser.ExtractFriendlyError(stderrText);
                    if (string.IsNullOrWhiteSpace(friendly))
                    {
                        friendly = string.Format(
                            CultureInfo.InvariantCulture,
                            "FFmpeg failed with exit code {0}.",
                            proc.ExitCode);
                    }

                    passResult.ErrorMessage = friendly;
                }
            }

            return passResult;
        }

        private static List<string> BuildFfmpegArgs(
            RequestSnapshot req,
            string outputPath,
            double effectiveDuration,
            bool hasStart,
            double startSeconds,
            bool hasEnd,
            double endSeconds,
            string videoEncoder)
        {
            string normalizedEncoder = string.IsNullOrWhiteSpace(videoEncoder) ? "libx264" : videoEncoder.Trim();

            if (req.Action == LocalToolAction.Discord20Mb)
            {
                double durationForBitrate = effectiveDuration > 0.0 ? effectiveDuration : 30.0;
                List<string> discordArgs = YtDlpArgBuilder.BuildDiscordCompressFfmpegArgs(
                    req.InputFilePath,
                    outputPath,
                    durationForBitrate,
                    req.TargetMaxMegabytes,
                    normalizedEncoder);

                if (discordArgs == null)
                {
                    discordArgs = new List<string>();
                }

                EnsureOverwriteFlag(discordArgs);

                if (hasStart || hasEnd)
                {
                    int inputIdx = discordArgs.IndexOf("-i");
                    int insertIdx = inputIdx >= 0 ? inputIdx : (discordArgs.Count > 0 && discordArgs[0] == "-y" ? 1 : 0);

                    if (hasEnd)
                    {
                        discordArgs.Insert(insertIdx, FormatFfmpegTimestamp(endSeconds));
                        discordArgs.Insert(insertIdx, "-to");
                    }

                    if (hasStart)
                    {
                        discordArgs.Insert(insertIdx, FormatFfmpegTimestamp(startSeconds));
                        discordArgs.Insert(insertIdx, "-ss");
                    }
                }

                return discordArgs;
            }

            List<string> args = new List<string>();
            args.Add("-y");

            if (hasStart)
            {
                args.Add("-ss");
                args.Add(FormatFfmpegTimestamp(startSeconds));
            }

            if (hasEnd)
            {
                args.Add("-to");
                args.Add(FormatFfmpegTimestamp(endSeconds));
            }

            args.Add("-i");
            args.Add(req.InputFilePath);

            switch (req.Action)
            {
                case LocalToolAction.LosslessTrim:
                    args.Add("-c");
                    args.Add("copy");
                    args.Add("-avoid_negative_ts");
                    args.Add("make_zero");
                    break;

                case LocalToolAction.ExtractMp3:
                    args.Add("-vn");
                    args.Add("-c:a");
                    args.Add("libmp3lame");
                    args.Add("-b:a");
                    args.Add("320k");
                    break;

                case LocalToolAction.ExtractWav:
                    args.Add("-vn");
                    args.Add("-c:a");
                    args.Add("pcm_s16le");
                    break;

                case LocalToolAction.ConvertMp4:
                    AppendConvertMp4VideoArgs(args, normalizedEncoder);
                    args.Add("-c:a");
                    args.Add("aac");
                    args.Add("-b:a");
                    args.Add("192k");
                    args.Add("-movflags");
                    args.Add("+faststart");
                    break;

                case LocalToolAction.MakeGif:
                    int fps = req.GifFps > 0 ? req.GifFps : 15;
                    int width = req.GifWidth > 0 ? req.GifWidth : 480;
                    string filterGraph = string.Format(
                        CultureInfo.InvariantCulture,
                        "fps={0},scale={1}:-1:flags=lanczos,split[s0][s1];[s0]palettegen[p];[s1][p]paletteuse",
                        fps,
                        width);
                    args.Add("-vf");
                    args.Add(filterGraph);
                    args.Add("-loop");
                    args.Add("0");
                    break;
            }

            args.Add(outputPath);
            return args;
        }

        private static void AppendConvertMp4VideoArgs(List<string> args, string videoEncoder)
        {
            if (string.Equals(videoEncoder, "h264_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-c:v");
                args.Add("h264_nvenc");
                args.Add("-preset");
                args.Add("p4");
                args.Add("-rc");
                args.Add("vbr");
                args.Add("-cq");
                args.Add("21");
                args.Add("-b:v");
                args.Add("0");
                args.Add("-pix_fmt");
                args.Add("yuv420p");
            }
            else if (string.Equals(videoEncoder, "h264_amf", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-c:v");
                args.Add("h264_amf");
                args.Add("-rc");
                args.Add("cqp");
                args.Add("-qp_i");
                args.Add("21");
                args.Add("-qp_p");
                args.Add("21");
                args.Add("-pix_fmt");
                args.Add("yuv420p");
            }
            else if (string.Equals(videoEncoder, "h264_qsv", StringComparison.OrdinalIgnoreCase))
            {
                args.Add("-c:v");
                args.Add("h264_qsv");
                args.Add("-preset");
                args.Add("faster");
                args.Add("-global_quality");
                args.Add("21");
            }
            else
            {
                args.Add("-c:v");
                args.Add("libx264");
                args.Add("-preset");
                args.Add("medium");
                args.Add("-crf");
                args.Add("21");
                args.Add("-pix_fmt");
                args.Add("yuv420p");
            }
        }

        private static void EnsureOverwriteFlag(List<string> args)
        {
            for (int i = 0; i < args.Count; i++)
            {
                if (string.Equals(args[i], "-y", StringComparison.Ordinal))
                {
                    return;
                }
            }

            args.Insert(0, "-y");
        }

        private static double ComputeEffectiveDuration(
            double totalDuration,
            bool hasStart,
            double startSeconds,
            bool hasEnd,
            double endSeconds)
        {
            if (hasEnd && endSeconds > 0.0)
            {
                double upper = (totalDuration > 0.0 && endSeconds > totalDuration) ? totalDuration : endSeconds;
                if (hasStart)
                {
                    double trimmed = upper - startSeconds;
                    return trimmed > 0.1 ? trimmed : 0.1;
                }

                return upper > 0.1 ? upper : 0.1;
            }

            if (hasStart && totalDuration > 0.0)
            {
                double remaining = totalDuration - startSeconds;
                return remaining > 0.1 ? remaining : 0.1;
            }

            return totalDuration > 0.0 ? totalDuration : 0.0;
        }

        private static string FormatFfmpegTimestamp(double seconds)
        {
            if (seconds < 0.0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                seconds = 0.0;
            }

            TimeSpan ts = TimeSpan.FromSeconds(seconds);
            int totalHours = (int)ts.TotalHours;

            if (ts.Milliseconds > 0)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:00}:{1:00}:{2:00}.{3:000}",
                    totalHours,
                    ts.Minutes,
                    ts.Seconds,
                    ts.Milliseconds);
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:00}:{1:00}:{2:00}",
                totalHours,
                ts.Minutes,
                ts.Seconds);
        }

        private static string GetActionVerb(LocalToolAction action)
        {
            switch (action)
            {
                case LocalToolAction.Discord20Mb:
                    return "Compressing for Discord";
                case LocalToolAction.LosslessTrim:
                    return "Trimming clip";
                case LocalToolAction.ExtractMp3:
                    return "Extracting MP3 audio";
                case LocalToolAction.ExtractWav:
                    return "Extracting WAV audio";
                case LocalToolAction.ConvertMp4:
                    return "Converting to MP4";
                case LocalToolAction.MakeGif:
                    return "Rendering GIF";
                default:
                    return "Processing media";
            }
        }

        private static string FormatProgressActionLabel(LocalToolAction action, bool usesH264Encoder, string videoEncoder)
        {
            string baseVerb = GetActionVerb(action);
            if (!usesH264Encoder)
            {
                return baseVerb;
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} ({1})",
                baseVerb,
                FormatEncoderDisplayName(videoEncoder));
        }

        private static string FormatEncoderDisplayName(string videoEncoder)
        {
            if (string.Equals(videoEncoder, "h264_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                return "NVENC GPU";
            }

            if (string.Equals(videoEncoder, "h264_amf", StringComparison.OrdinalIgnoreCase))
            {
                return "AMF GPU";
            }

            if (string.Equals(videoEncoder, "h264_qsv", StringComparison.OrdinalIgnoreCase))
            {
                return "QSV GPU";
            }

            if (string.IsNullOrWhiteSpace(videoEncoder) ||
                string.Equals(videoEncoder, "libx264", StringComparison.OrdinalIgnoreCase))
            {
                return "libx264";
            }

            return videoEncoder.Trim();
        }

        private string ResolveFfprobePath(EngineStatus status)
        {
            if (!string.IsNullOrEmpty(status.FfprobePath) && File.Exists(status.FfprobePath))
            {
                return status.FfprobePath;
            }

            string ffmpegDir = _engineManager.GetFfmpegDirectory(status);
            if (!string.IsNullOrEmpty(ffmpegDir))
            {
                string candidate = Path.Combine(ffmpegDir, "ffprobe.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        private static double RunFfprobeDuration(string ffprobePath, string filePath)
        {
            List<string> args = new List<string>();
            args.Add("-v");
            args.Add("error");
            args.Add("-show_entries");
            args.Add("format=duration");
            args.Add("-of");
            args.Add("default=noprint_wrappers=1:nokey=1");
            args.Add(filePath);

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = ffprobePath;
                psi.Arguments = YtDlpArgBuilder.JoinArgs(args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                using (Process proc = new Process())
                {
                    proc.StartInfo = psi;
                    proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        // Drain stderr.
                    };

                    if (!proc.Start())
                    {
                        return 0.0;
                    }

                    proc.BeginErrorReadLine();
                    string output = proc.StandardOutput.ReadToEnd();

                    if (!proc.WaitForExit(10000))
                    {
                        try
                        {
                            proc.Kill();
                        }
                        catch
                        {
                        }

                        return 0.0;
                    }

                    if (string.IsNullOrWhiteSpace(output))
                    {
                        return 0.0;
                    }

                    string[] lines = output.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string token = lines[i].Trim();
                        double seconds;
                        if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
                        {
                            if (seconds > 0.0 && !double.IsNaN(seconds) && !double.IsInfinity(seconds))
                            {
                                return seconds;
                            }
                        }
                    }
                }
            }
            catch
            {
                return 0.0;
            }

            return 0.0;
        }

        private static double RunFfmpegDurationFallback(string ffmpegPath, string filePath)
        {
            List<string> args = new List<string>();
            args.Add("-hide_banner");
            args.Add("-i");
            args.Add(filePath);

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = ffmpegPath;
                psi.Arguments = YtDlpArgBuilder.JoinArgs(args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                using (Process proc = new Process())
                {
                    proc.StartInfo = psi;
                    proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        // Drain stdout.
                    };

                    if (!proc.Start())
                    {
                        return 0.0;
                    }

                    proc.BeginOutputReadLine();
                    string stderr = proc.StandardError.ReadToEnd();

                    if (!proc.WaitForExit(8000))
                    {
                        try
                        {
                            proc.Kill();
                        }
                        catch
                        {
                        }
                    }

                    if (!string.IsNullOrEmpty(stderr))
                    {
                        Match match = FfmpegDurationRegex.Match(stderr);
                        if (match.Success)
                        {
                            int hours;
                            int minutes;
                            double seconds;
                            if (int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out hours) &&
                                int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes) &&
                                double.TryParse(match.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds))
                            {
                                double total = (hours * 3600.0) + (minutes * 60.0) + seconds;
                                if (total > 0.0 && !double.IsNaN(total) && !double.IsInfinity(total))
                                {
                                    return total;
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                return 0.0;
            }

            return 0.0;
        }

        private bool IsCancelRequested()
        {
            lock (_sync)
            {
                return _cancelRequested;
            }
        }

        private static bool PathCollides(string candidate, string inputPath)
        {
            if (PathsEqual(candidate, inputPath))
            {
                return true;
            }

            try
            {
                return File.Exists(candidate);
            }
            catch
            {
                return false;
            }
        }

        private static bool PathsEqual(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            {
                return false;
            }

            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            try
            {
                string fullA = Path.GetFullPath(a);
                string fullB = Path.GetFullPath(b);
                return string.Equals(fullA, fullB, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static void TryDeleteFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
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
                // Ignore cleanup failure.
            }
        }

        private static void ReportProgress(
            Action<LocalToolProgress> onProgress,
            double percent,
            string statusText,
            string outputPath)
        {
            if (onProgress == null)
            {
                return;
            }

            try
            {
                LocalToolProgress progress = new LocalToolProgress();
                progress.Percent = percent;
                progress.StatusText = statusText ?? string.Empty;
                progress.OutputPath = outputPath ?? string.Empty;
                onProgress(progress);
            }
            catch
            {
                // Never let UI callback errors crash the worker thread.
            }
        }

        private static void InvokeCompleted(
            Action<bool, string, string> onCompleted,
            bool ok,
            string outputPath,
            string errorMsg)
        {
            if (onCompleted == null)
            {
                return;
            }

            try
            {
                onCompleted(ok, outputPath ?? string.Empty, errorMsg ?? string.Empty);
            }
            catch
            {
                // Never let completion callback errors escape worker thread.
            }
        }
    }
}
