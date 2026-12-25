using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using DropFetch.Core;

namespace DropFetch.Services
{
    public sealed class DownloadQueueManager : IDisposable
    {
        private const int MaxStderrBufferChars = 32768;
        private const int TransientRetryDelayMs = 1500;
        private const double DiscordCeilingMarginMb = 0.35;

        private static readonly Regex FfmpegDurationRegex = new Regex(
            @"Duration:\s*(?<h>\d+):(?<m>\d{2}):(?<s>\d{2}(?:\.\d+)?)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private sealed class JobRuntime
        {
            public DownloadJob Job;
            public Process ActiveProcess;
            public bool CancelRequested;
            public bool Removed;
            public bool IsRunning;
        }

        private readonly EngineManager _engineManager;
        private readonly SettingsStore _settingsStore;
        private readonly object _syncRoot;
        private readonly List<JobRuntime> _jobs;
        private int _maxConcurrent;
        private bool _isPaused;
        private bool _disposed;

        public event Action<DownloadJob> JobUpdated;
        public event Action QueueChanged;
        public event Action<DownloadJob> JobCompleted;
        public event Action AllJobsFinished;

        public DownloadQueueManager(EngineManager engineManager, SettingsStore settingsStore)
        {
            if (engineManager == null)
            {
                throw new ArgumentNullException("engineManager");
            }
            if (settingsStore == null)
            {
                throw new ArgumentNullException("settingsStore");
            }

            _engineManager = engineManager;
            _settingsStore = settingsStore;
            _syncRoot = new object();
            _jobs = new List<JobRuntime>();
            _maxConcurrent = 2;
            _isPaused = false;
            _disposed = false;

            try
            {
                AppSettings settings = _settingsStore.LoadSettings();
                if (settings != null)
                {
                    _maxConcurrent = ClampConcurrency(settings.MaxConcurrentDownloads);
                }
            }
            catch
            {
                _maxConcurrent = 2;
            }
        }

        public int MaxConcurrent
        {
            get
            {
                lock (_syncRoot)
                {
                    return _maxConcurrent;
                }
            }
            set
            {
                int clamped = ClampConcurrency(value);
                lock (_syncRoot)
                {
                    _maxConcurrent = clamped;
                }
                TryStartNextJobs();
            }
        }

        public int ActiveCount
        {
            get
            {
                lock (_syncRoot)
                {
                    return CountActiveUnsafe();
                }
            }
        }

        public int QueuedCount
        {
            get
            {
                lock (_syncRoot)
                {
                    return CountQueuedUnsafe();
                }
            }
        }

        public bool IsPaused
        {
            get
            {
                lock (_syncRoot)
                {
                    return _isPaused;
                }
            }
        }

        public void PauseQueue()
        {
            lock (_syncRoot)
            {
                if (_disposed)
                {
                    return;
                }
                _isPaused = true;
            }

            RaiseQueueChanged();
        }

        public void ResumeQueue()
        {
            lock (_syncRoot)
            {
                if (_disposed)
                {
                    return;
                }
                _isPaused = false;
            }

            RaiseQueueChanged();
            TryStartNextJobs();
        }

        public List<DownloadJob> GetSnapshot()
        {
            lock (_syncRoot)
            {
                List<DownloadJob> snapshot = new List<DownloadJob>(_jobs.Count);
                for (int i = 0; i < _jobs.Count; i++)
                {
                    snapshot.Add(_jobs[i].Job);
                }
                return snapshot;
            }
        }

        public DownloadJob Enqueue(string url, DownloadOptions options, MediaInfo prefetchedInfo)
        {
            if (url == null || url.Trim().Length == 0)
            {
                throw new ArgumentException("URL cannot be empty.", "url");
            }

            string trimmedUrl = url.Trim();
            JobRuntime runtime = CreateRuntime(trimmedUrl, options, prefetchedInfo);

            lock (_syncRoot)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException("DownloadQueueManager");
                }
                _jobs.Add(runtime);
            }

            RaiseQueueChanged();
            TryStartNextJobs();
            return runtime.Job;
        }

        public List<DownloadJob> EnqueueBatch(IList<string> urls, DownloadOptions options)
        {
            List<DownloadJob> added = new List<DownloadJob>();
            if (urls == null || urls.Count == 0)
            {
                return added;
            }

            List<JobRuntime> runtimes = new List<JobRuntime>();
            for (int i = 0; i < urls.Count; i++)
            {
                string raw = urls[i];
                if (raw == null)
                {
                    continue;
                }
                string trimmed = raw.Trim();
                if (trimmed.Length == 0 || !PlatformDetector.IsValidHttpUrl(trimmed))
                {
                    continue;
                }

                JobRuntime runtime = CreateRuntime(trimmed, options, null);
                runtimes.Add(runtime);
                added.Add(runtime.Job);
            }

            if (runtimes.Count == 0)
            {
                return added;
            }

            lock (_syncRoot)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException("DownloadQueueManager");
                }
                for (int i = 0; i < runtimes.Count; i++)
                {
                    _jobs.Add(runtimes[i]);
                }
            }

            RaiseQueueChanged();
            TryStartNextJobs();
            return added;
        }

        public bool CancelJob(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                return false;
            }

            Process procToKill = null;
            DownloadJob updatedJob = null;
            bool fireAllFinished = false;

            lock (_syncRoot)
            {
                JobRuntime runtime = FindRuntimeUnsafe(jobId);
                if (runtime == null)
                {
                    return false;
                }

                JobStatus status = runtime.Job.Status;
                if (status == JobStatus.Completed || status == JobStatus.Failed || status == JobStatus.Cancelled)
                {
                    return false;
                }

                runtime.CancelRequested = true;
                updatedJob = runtime.Job;

                if (!runtime.IsRunning)
                {
                    runtime.Job.Status = JobStatus.Cancelled;
                    runtime.Job.StatusMessage = "Cancelled";
                    runtime.Job.SpeedText = string.Empty;
                    runtime.Job.EtaText = string.Empty;
                    runtime.Job.CompletedAtUtc = DateTime.UtcNow;
                    if (CountActiveUnsafe() == 0 && CountQueuedUnsafe() == 0)
                    {
                        fireAllFinished = true;
                    }
                }
                else
                {
                    runtime.Job.StatusMessage = "Cancelling...";
                    procToKill = runtime.ActiveProcess;
                }
            }

            if (procToKill != null)
            {
                KillProcessTree(procToKill);
            }

            if (updatedJob != null)
            {
                RaiseJobUpdated(updatedJob);
                RaiseQueueChanged();
            }

            if (fireAllFinished && !_disposed)
            {
                RaiseAllJobsFinished();
            }

            return true;
        }

        public bool RetryJob(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                return false;
            }

            DownloadJob jobToUpdate = null;

            lock (_syncRoot)
            {
                if (_disposed)
                {
                    return false;
                }

                JobRuntime runtime = FindRuntimeUnsafe(jobId);
                if (runtime == null || runtime.IsRunning)
                {
                    return false;
                }

                if (runtime.Job.Status != JobStatus.Failed && runtime.Job.Status != JobStatus.Cancelled)
                {
                    return false;
                }

                ResetRuntimeForRetryUnsafe(runtime);
                jobToUpdate = runtime.Job;
            }

            if (jobToUpdate != null)
            {
                RaiseJobUpdated(jobToUpdate);
                RaiseQueueChanged();
                TryStartNextJobs();
                return true;
            }

            return false;
        }

        public int RetryAllFailed()
        {
            List<DownloadJob> retried = new List<DownloadJob>();

            lock (_syncRoot)
            {
                if (_disposed)
                {
                    return 0;
                }

                for (int i = 0; i < _jobs.Count; i++)
                {
                    JobRuntime runtime = _jobs[i];
                    if (!runtime.IsRunning && !runtime.Removed && runtime.Job.Status == JobStatus.Failed)
                    {
                        ResetRuntimeForRetryUnsafe(runtime);
                        retried.Add(runtime.Job);
                    }
                }
            }

            if (retried.Count > 0)
            {
                for (int i = 0; i < retried.Count; i++)
                {
                    RaiseJobUpdated(retried[i]);
                }
                RaiseQueueChanged();
                TryStartNextJobs();
            }

            return retried.Count;
        }

        public bool RemoveJob(string jobId)
        {
            if (string.IsNullOrEmpty(jobId))
            {
                return false;
            }

            Process procToKill = null;
            bool fireAllFinished = false;

            lock (_syncRoot)
            {
                int index = FindRuntimeIndexUnsafe(jobId);
                if (index < 0)
                {
                    return false;
                }

                JobRuntime runtime = _jobs[index];
                bool hadWorkBefore = (CountActiveUnsafe() + CountQueuedUnsafe()) > 0;
                runtime.Removed = true;
                runtime.CancelRequested = true;
                if (runtime.IsRunning)
                {
                    procToKill = runtime.ActiveProcess;
                }

                _jobs.RemoveAt(index);

                if (hadWorkBefore && !runtime.IsRunning && CountActiveUnsafe() == 0 && CountQueuedUnsafe() == 0)
                {
                    fireAllFinished = true;
                }
            }

            if (procToKill != null)
            {
                KillProcessTree(procToKill);
            }

            RaiseQueueChanged();

            if (fireAllFinished && !_disposed)
            {
                RaiseAllJobsFinished();
            }

            return true;
        }

        public int ClearFinished()
        {
            int removed = 0;
            lock (_syncRoot)
            {
                for (int i = _jobs.Count - 1; i >= 0; i--)
                {
                    JobRuntime runtime = _jobs[i];
                    if (!runtime.IsRunning &&
                        (runtime.Job.Status == JobStatus.Completed ||
                         runtime.Job.Status == JobStatus.Failed ||
                         runtime.Job.Status == JobStatus.Cancelled))
                    {
                        runtime.Removed = true;
                        _jobs.RemoveAt(i);
                        removed++;
                    }
                }
            }

            if (removed > 0)
            {
                RaiseQueueChanged();
            }

            return removed;
        }

        public static bool CopyFileToClipboard(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return false;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(filePath);
                if (!File.Exists(fullPath))
                {
                    return false;
                }
            }
            catch
            {
                return false;
            }

            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            {
                return TrySetClipboardFileDropList(fullPath);
            }

            bool succeeded = false;
            Thread staThread = new Thread(delegate()
            {
                succeeded = TrySetClipboardFileDropList(fullPath);
            });
            staThread.SetApartmentState(ApartmentState.STA);
            staThread.IsBackground = true;

            try
            {
                staThread.Start();
                if (!staThread.Join(3000))
                {
                    return false;
                }
                return succeeded;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            List<Process> processesToKill = new List<Process>();
            lock (_syncRoot)
            {
                if (_disposed)
                {
                    return;
                }
                _disposed = true;

                for (int i = 0; i < _jobs.Count; i++)
                {
                    JobRuntime runtime = _jobs[i];
                    runtime.CancelRequested = true;
                    if (runtime.ActiveProcess != null)
                    {
                        processesToKill.Add(runtime.ActiveProcess);
                    }
                }
            }

            for (int i = 0; i < processesToKill.Count; i++)
            {
                KillProcessTree(processesToKill[i]);
            }
        }

        private static bool TrySetClipboardFileDropList(string fullPath)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    StringCollection files = new StringCollection();
                    files.Add(fullPath);
                    Clipboard.SetFileDropList(files);
                    return true;
                }
                catch
                {
                    if (attempt < 2)
                    {
                        Thread.Sleep(60);
                    }
                }
            }
            return false;
        }

        private static int ClampConcurrency(int value)
        {
            if (value < 1) return 1;
            if (value > 4) return 4;
            return value;
        }

        private static JobRuntime CreateRuntime(string url, DownloadOptions options, MediaInfo prefetchedInfo)
        {
            DownloadJob job = new DownloadJob();
            if (string.IsNullOrEmpty(job.Id))
            {
                job.Id = Guid.NewGuid().ToString("N");
            }

            job.Url = url;
            MediaPlatform detected = PlatformDetector.Detect(url);
            if (prefetchedInfo != null && prefetchedInfo.Platform != MediaPlatform.Generic)
            {
                job.Platform = prefetchedInfo.Platform;
            }
            else
            {
                job.Platform = detected;
            }

            if (prefetchedInfo != null && !string.IsNullOrEmpty(prefetchedInfo.Title))
            {
                job.Title = prefetchedInfo.Title;
            }
            else
            {
                job.Title = url;
            }

            if (prefetchedInfo != null && !string.IsNullOrEmpty(prefetchedInfo.Uploader))
            {
                job.Uploader = prefetchedInfo.Uploader;
            }
            else
            {
                job.Uploader = string.Empty;
            }

            if (prefetchedInfo != null && prefetchedInfo.DurationSeconds > 0.0)
            {
                job.DurationSeconds = prefetchedInfo.DurationSeconds;
            }
            else
            {
                job.DurationSeconds = 0.0;
            }

            job.Options = options != null ? options.Clone() : new DownloadOptions();
            job.Status = JobStatus.Queued;
            job.ProgressPercent = 0.0;
            job.SpeedText = string.Empty;
            job.EtaText = string.Empty;
            job.SizeText = (prefetchedInfo != null && prefetchedInfo.EstimatedBytes > 0L)
                ? PlatformDetector.FormatBytes(prefetchedInfo.EstimatedBytes)
                : string.Empty;
            job.StatusMessage = "Queued";
            job.OutputFilePath = string.Empty;
            job.ErrorMessage = string.Empty;
            job.CreatedAtUtc = DateTime.UtcNow;
            job.CompletedAtUtc = null;

            JobRuntime runtime = new JobRuntime();
            runtime.Job = job;
            runtime.ActiveProcess = null;
            runtime.CancelRequested = false;
            runtime.Removed = false;
            runtime.IsRunning = false;
            return runtime;
        }

        private int CountActiveUnsafe()
        {
            int count = 0;
            for (int i = 0; i < _jobs.Count; i++)
            {
                if (_jobs[i].IsRunning)
                {
                    count++;
                }
            }
            return count;
        }

        private int CountQueuedUnsafe()
        {
            int count = 0;
            for (int i = 0; i < _jobs.Count; i++)
            {
                JobRuntime r = _jobs[i];
                if (!r.IsRunning && !r.CancelRequested && !r.Removed && r.Job.Status == JobStatus.Queued)
                {
                    count++;
                }
            }
            return count;
        }

        private JobRuntime FindRuntimeUnsafe(string jobId)
        {
            int idx = FindRuntimeIndexUnsafe(jobId);
            return idx >= 0 ? _jobs[idx] : null;
        }

        private int FindRuntimeIndexUnsafe(string jobId)
        {
            for (int i = 0; i < _jobs.Count; i++)
            {
                if (string.Equals(_jobs[i].Job.Id, jobId, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }

        private void TryStartNextJobs()
        {
            List<JobRuntime> toStart = ClaimNextJobsUnsafeLocked();
            StartClaimedJobs(toStart);
        }

        private List<JobRuntime> ClaimNextJobsUnsafeLocked()
        {
            List<JobRuntime> toStart = new List<JobRuntime>();
            lock (_syncRoot)
            {
                ClaimNextJobsUnsafe(toStart);
            }
            return toStart;
        }

        private static void ResetRuntimeForRetryUnsafe(JobRuntime runtime)
        {
            runtime.CancelRequested = false;
            runtime.Removed = false;
            runtime.ActiveProcess = null;
            runtime.Job.Status = JobStatus.Queued;
            runtime.Job.ProgressPercent = 0.0;
            runtime.Job.SpeedText = string.Empty;
            runtime.Job.EtaText = string.Empty;
            runtime.Job.StatusMessage = "Queued";
            runtime.Job.ErrorMessage = string.Empty;
            runtime.Job.OutputFilePath = string.Empty;
            runtime.Job.CompletedAtUtc = null;
        }

        private void ClaimNextJobsUnsafe(List<JobRuntime> toStart)
        {
            if (_disposed || _isPaused)
            {
                return;
            }

            int active = CountActiveUnsafe();
            for (int i = 0; i < _jobs.Count && active < _maxConcurrent; i++)
            {
                JobRuntime runtime = _jobs[i];
                if (!runtime.IsRunning && !runtime.CancelRequested && !runtime.Removed &&
                    runtime.Job.Status == JobStatus.Queued)
                {
                    runtime.IsRunning = true;
                    runtime.Job.Status = JobStatus.FetchingInfo;
                    runtime.Job.StatusMessage = "Starting...";
                    runtime.Job.ErrorMessage = string.Empty;
                    runtime.Job.ProgressPercent = 0.0;
                    runtime.Job.SpeedText = string.Empty;
                    runtime.Job.EtaText = string.Empty;
                    runtime.Job.CompletedAtUtc = null;
                    toStart.Add(runtime);
                    active++;
                }
            }
        }

        private void StartClaimedJobs(List<JobRuntime> toStart)
        {
            if (toStart == null || toStart.Count == 0)
            {
                return;
            }

            for (int i = 0; i < toStart.Count; i++)
            {
                JobRuntime current = toStart[i];
                RaiseJobUpdated(current.Job);
                Thread worker = new Thread(ExecuteJobThreadStart);
                worker.IsBackground = true;
                worker.Name = "DropFetch-Job-" + current.Job.Id;
                worker.Start(current);
            }

            RaiseQueueChanged();
        }

        private void ExecuteJobThreadStart(object state)
        {
            JobRuntime runtime = state as JobRuntime;
            if (runtime != null)
            {
                ExecuteJob(runtime);
            }
        }

        private void ExecuteJob(JobRuntime runtime)
        {
            DateTime jobStartUtc = DateTime.UtcNow;
            bool completedNow = false;

            try
            {
                if (IsCancelledOrDisposed(runtime))
                {
                    MarkCancelled(runtime);
                    return;
                }

                EngineStatus engine = _engineManager.Inspect();
                if (engine == null || !engine.HasYtDlp || string.IsNullOrEmpty(engine.YtDlpPath) || !File.Exists(engine.YtDlpPath))
                {
                    MarkFailed(runtime, "yt-dlp is not installed; install it from Settings > Engines.");
                    return;
                }

                DownloadOptions options = runtime.Job.Options != null ? runtime.Job.Options : new DownloadOptions();
                if (RequiresFfmpegStrictly(options) && (!engine.HasFfmpeg || string.IsNullOrEmpty(engine.FfmpegPath) || !File.Exists(engine.FfmpegPath)))
                {
                    MarkFailed(runtime, "FFmpeg is required for this format; install FFmpeg from Settings > Engines.");
                    return;
                }

                string resolvedOutputDir = _settingsStore.ResolveOutputDirectory(options, runtime.Job.Platform);
                if (string.IsNullOrEmpty(resolvedOutputDir))
                {
                    resolvedOutputDir = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
                }

                try
                {
                    Directory.CreateDirectory(resolvedOutputDir);
                }
                catch (Exception dirEx)
                {
                    MarkFailed(runtime, "Could not create output folder: " + dirEx.Message);
                    return;
                }

                string ffmpegDir = _engineManager.GetFfmpegDirectory(engine);
                List<string> args = YtDlpArgBuilder.BuildDownloadArgs(runtime.Job.Url, options, resolvedOutputDir, ffmpegDir);
                string joinedArgs = YtDlpArgBuilder.JoinArgs(args);

                string lastDestinationPath = string.Empty;
                const int maxAttempts = 2;

                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    if (IsCancelledOrDisposed(runtime))
                    {
                        MarkCancelled(runtime);
                        return;
                    }

                    lastDestinationPath = string.Empty;
                    StringBuilder stderrBuffer = new StringBuilder();
                    StringBuilder stdoutErrorBuffer = new StringBuilder();
                    object lineSync = new object();

                    int exitCode;
                    bool launched = RunYtDlpProcess(
                        runtime,
                        engine.YtDlpPath,
                        joinedArgs,
                        resolvedOutputDir,
                        lineSync,
                        stderrBuffer,
                        stdoutErrorBuffer,
                        ref lastDestinationPath,
                        out exitCode);

                    if (IsCancelledOrDisposed(runtime))
                    {
                        MarkCancelled(runtime);
                        return;
                    }

                    if (!launched)
                    {
                        MarkFailed(runtime, "Failed to launch yt-dlp process.");
                        return;
                    }

                    if (exitCode == 0)
                    {
                        break;
                    }

                    string rawErr = stderrBuffer.ToString();
                    if (rawErr.Trim().Length == 0)
                    {
                        rawErr = stdoutErrorBuffer.ToString();
                    }

                    if (attempt < maxAttempts && IsTransientNetworkError(rawErr))
                    {
                        bool cancelledBeforeRetry = false;
                        lock (_syncRoot)
                        {
                            if (runtime.CancelRequested || runtime.Removed || _disposed)
                            {
                                cancelledBeforeRetry = true;
                            }
                            else
                            {
                                runtime.Job.Status = JobStatus.FetchingInfo;
                                runtime.Job.ProgressPercent = 0.0;
                                runtime.Job.SpeedText = string.Empty;
                                runtime.Job.EtaText = string.Empty;
                                runtime.Job.StatusMessage = "Network hiccup detected; retrying in 1.5s...";
                            }
                        }

                        if (cancelledBeforeRetry)
                        {
                            MarkCancelled(runtime);
                            return;
                        }

                        RaiseJobUpdated(runtime.Job);

                        if (!WaitWithCancellation(runtime, TransientRetryDelayMs))
                        {
                            MarkCancelled(runtime);
                            return;
                        }

                        lock (_syncRoot)
                        {
                            if (runtime.CancelRequested || runtime.Removed || _disposed)
                            {
                                cancelledBeforeRetry = true;
                            }
                            else
                            {
                                runtime.Job.Status = JobStatus.FetchingInfo;
                                runtime.Job.StatusMessage = "Retrying download (attempt 2/2)...";
                            }
                        }

                        if (cancelledBeforeRetry)
                        {
                            MarkCancelled(runtime);
                            return;
                        }

                        RaiseJobUpdated(runtime.Job);
                        continue;
                    }

                    string friendly = OutputParser.ExtractFriendlyError(rawErr);
                    MarkFailed(runtime, friendly);
                    return;
                }

                string finalPath = ResolveFinalOutputFile(lastDestinationPath, resolvedOutputDir, options.Mode, jobStartUtc);
                bool discordCompressed = false;
                long originalBytesBeforeCompress = 0L;
                double discordTargetMbUsed = AppMeta.DefaultDiscordTargetMb;

                if (options.Mode == DownloadMode.Discord20Mb &&
                    !string.IsNullOrEmpty(finalPath) &&
                    File.Exists(finalPath) &&
                    engine.HasFfmpeg &&
                    !string.IsNullOrEmpty(engine.FfmpegPath) &&
                    File.Exists(engine.FfmpegPath))
                {
                    double targetMb = ResolveDiscordTargetMb(options);
                    long targetBytes = (long)(targetMb * 1024.0 * 1024.0);
                    long hardCeilingBytes = (long)((targetMb + DiscordCeilingMarginMb) * 1024.0 * 1024.0);

                    long currentLen = SafeGetFileLength(finalPath);
                    if (currentLen > targetBytes)
                    {
                        originalBytesBeforeCompress = currentLen;
                        discordTargetMbUsed = targetMb;

                        string compressedPath;
                        string compressError;
                        bool fellBackToCpu;
                        bool compressedOk = RunDiscordCompressionPass(
                            runtime,
                            engine,
                            finalPath,
                            targetMb,
                            options.PreferHardwareEncoding,
                            out compressedPath,
                            out compressError,
                            out fellBackToCpu);

                        if (IsCancelledOrDisposed(runtime))
                        {
                            MarkCancelled(runtime);
                            return;
                        }

                        if (!compressedOk)
                        {
                            MarkFailed(runtime, compressError);
                            return;
                        }

                        finalPath = compressedPath;
                        discordCompressed = true;

                        long afterPass1Len = SafeGetFileLength(finalPath);
                        if (afterPass1Len > hardCeilingBytes)
                        {
                            double tighterTargetMb = Math.Max(1.0, targetMb * 0.90);
                            string tighterPath;
                            string tighterError;
                            bool allowHardwarePass2 = options.PreferHardwareEncoding && !fellBackToCpu;
                            bool tighterOk = RunDiscordCompressionPass(
                                runtime,
                                engine,
                                finalPath,
                                tighterTargetMb,
                                allowHardwarePass2,
                                out tighterPath,
                                out tighterError,
                                out fellBackToCpu);

                            if (IsCancelledOrDisposed(runtime))
                            {
                                MarkCancelled(runtime);
                                return;
                            }

                            if (tighterOk && !string.IsNullOrEmpty(tighterPath) && File.Exists(tighterPath))
                            {
                                finalPath = tighterPath;
                            }
                            else if (!string.IsNullOrEmpty(tighterError))
                            {
                                // Keep pass-1 compressed file if tighter retry fails
                            }
                        }
                    }
                }

                if (IsCancelledOrDisposed(runtime))
                {
                    MarkCancelled(runtime);
                    return;
                }

                long finalBytes = SafeGetFileLength(finalPath);
                bool copiedToClipboard = false;
                if (options.CopyFileOnComplete && !string.IsNullOrEmpty(finalPath) && File.Exists(finalPath))
                {
                    copiedToClipboard = CopyFileToClipboard(finalPath);
                }

                lock (_syncRoot)
                {
                    if (runtime.Removed)
                    {
                        return;
                    }

                    runtime.Job.Status = JobStatus.Completed;
                    runtime.Job.ProgressPercent = 100.0;
                    runtime.Job.SpeedText = string.Empty;
                    runtime.Job.EtaText = string.Empty;
                    runtime.Job.OutputFilePath = finalPath ?? string.Empty;
                    if (finalBytes > 0L)
                    {
                        runtime.Job.SizeText = PlatformDetector.FormatBytes(finalBytes);
                    }
                    if ((string.IsNullOrEmpty(runtime.Job.Title) ||
                         string.Equals(runtime.Job.Title, runtime.Job.Url, StringComparison.Ordinal)) &&
                        !string.IsNullOrEmpty(finalPath))
                    {
                        runtime.Job.Title = Path.GetFileNameWithoutExtension(finalPath);
                    }
                    if (discordCompressed && originalBytesBeforeCompress > 0L && finalBytes > 0L)
                    {
                        string compressedStatus = string.Format(
                            CultureInfo.InvariantCulture,
                            "Compressed {0} -> {1} (Discord {2:0.#}MB)",
                            PlatformDetector.FormatBytes(originalBytesBeforeCompress),
                            PlatformDetector.FormatBytes(finalBytes),
                            Math.Ceiling(discordTargetMbUsed));
                        runtime.Job.StatusMessage = copiedToClipboard
                            ? compressedStatus + " (copied to clipboard)"
                            : compressedStatus;
                    }
                    else
                    {
                        runtime.Job.StatusMessage = copiedToClipboard ? "Completed (copied to clipboard)" : "Completed";
                    }
                    runtime.Job.ErrorMessage = string.Empty;
                    runtime.Job.CompletedAtUtc = DateTime.UtcNow;
                }

                completedNow = true;
                RecordHistoryEntry(runtime.Job, finalPath, finalBytes);
            }
            catch (Exception ex)
            {
                if (IsCancelledOrDisposed(runtime))
                {
                    MarkCancelled(runtime);
                }
                else
                {
                    MarkFailed(runtime, "Unexpected download error: " + ex.Message);
                }
            }
            finally
            {
                List<JobRuntime> nextToStart = new List<JobRuntime>();
                bool wasRemoved;
                bool fireAllFinished;

                lock (_syncRoot)
                {
                    runtime.ActiveProcess = null;
                    runtime.IsRunning = false;
                    wasRemoved = runtime.Removed;
                    ClaimNextJobsUnsafe(nextToStart);
                    fireAllFinished = !_disposed && CountActiveUnsafe() == 0 && CountQueuedUnsafe() == 0;
                }

                StartClaimedJobs(nextToStart);

                if (!wasRemoved)
                {
                    RaiseJobUpdated(runtime.Job);
                    if (completedNow)
                    {
                        RaiseJobCompleted(runtime.Job);
                    }
                    RaiseQueueChanged();
                }

                if (fireAllFinished)
                {
                    RaiseAllJobsFinished();
                }
            }
        }

        private bool RunYtDlpProcess(
            JobRuntime runtime,
            string ytDlpPath,
            string joinedArgs,
            string workingDir,
            object lineSync,
            StringBuilder stderrBuffer,
            StringBuilder stdoutErrorBuffer,
            ref string lastDestinationPath,
            out int exitCode)
        {
            exitCode = -1;
            string capturedDestination = lastDestinationPath;

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = ytDlpPath;
            psi.Arguments = joinedArgs;
            psi.WorkingDirectory = workingDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";

            Process proc = new Process();
            proc.StartInfo = psi;

            proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null)
                {
                    return;
                }
                string updatedDest = HandleYtDlpLine(runtime, e.Data, false, lineSync, stderrBuffer, stdoutErrorBuffer);
                if (!string.IsNullOrEmpty(updatedDest))
                {
                    lock (lineSync)
                    {
                        capturedDestination = updatedDest;
                    }
                }
            };

            proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null)
                {
                    return;
                }
                string updatedDest = HandleYtDlpLine(runtime, e.Data, true, lineSync, stderrBuffer, stdoutErrorBuffer);
                if (!string.IsNullOrEmpty(updatedDest))
                {
                    lock (lineSync)
                    {
                        capturedDestination = updatedDest;
                    }
                }
            };

            try
            {
                if (!StartTrackedProcess(runtime, proc))
                {
                    return false;
                }

                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                proc.WaitForExit();
                exitCode = proc.ExitCode;

                lock (lineSync)
                {
                    lastDestinationPath = capturedDestination;
                }
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                ClearTrackedProcess(runtime, proc);
                try
                {
                    proc.Dispose();
                }
                catch
                {
                }
            }
        }

        private string HandleYtDlpLine(
            JobRuntime runtime,
            string line,
            bool isStderr,
            object lineSync,
            StringBuilder stderrBuffer,
            StringBuilder stdoutErrorBuffer)
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                return string.Empty;
            }

            if (isStderr)
            {
                if (!trimmed.StartsWith("[download]", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.IndexOf("ERROR:", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lock (lineSync)
                    {
                        AppendBounded(stderrBuffer, trimmed);
                    }
                }

                if (!trimmed.StartsWith("[", StringComparison.Ordinal) &&
                    !trimmed.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
                {
                    return string.Empty;
                }
            }

            ParsedLineUpdate parsed = OutputParser.ParseYtDlpLine(trimmed);
            if (!isStderr && !string.IsNullOrEmpty(parsed.ErrorHint))
            {
                lock (lineSync)
                {
                    AppendBounded(stdoutErrorBuffer, trimmed);
                }
            }

            bool changed = false;
            string foundDest = string.Empty;

            lock (_syncRoot)
            {
                if (runtime.CancelRequested || runtime.Removed)
                {
                    return string.Empty;
                }

                if (!string.IsNullOrEmpty(parsed.DestinationPath))
                {
                    foundDest = parsed.DestinationPath;
                    runtime.Job.OutputFilePath = parsed.DestinationPath;
                    if (string.IsNullOrEmpty(runtime.Job.Title) ||
                        string.Equals(runtime.Job.Title, runtime.Job.Url, StringComparison.Ordinal))
                    {
                        try
                        {
                            string baseTitle = Path.GetFileNameWithoutExtension(parsed.DestinationPath);
                            if (!string.IsNullOrEmpty(baseTitle))
                            {
                                runtime.Job.Title = baseTitle;
                            }
                        }
                        catch
                        {
                        }
                    }
                    changed = true;
                }

                if (parsed.IsPostProcessing)
                {
                    runtime.Job.Status = JobStatus.PostProcessing;
                    runtime.Job.SpeedText = string.Empty;
                    runtime.Job.EtaText = string.Empty;
                    if (!string.IsNullOrEmpty(parsed.StatusMessage))
                    {
                        runtime.Job.StatusMessage = parsed.StatusMessage;
                    }
                    changed = true;
                }
                else if (parsed.HasProgress)
                {
                    if (runtime.Job.Status != JobStatus.Downloading)
                    {
                        runtime.Job.Status = JobStatus.Downloading;
                    }
                    runtime.Job.ProgressPercent = parsed.ProgressPercent;
                    if (!string.IsNullOrEmpty(parsed.SizeText))
                    {
                        runtime.Job.SizeText = parsed.SizeText;
                    }
                    if (!string.IsNullOrEmpty(parsed.SpeedText))
                    {
                        runtime.Job.SpeedText = parsed.SpeedText;
                    }
                    if (parsed.ProgressPercent >= 100.0)
                    {
                        runtime.Job.EtaText = string.Empty;
                    }
                    else if (!string.IsNullOrEmpty(parsed.EtaText))
                    {
                        runtime.Job.EtaText = parsed.EtaText;
                    }
                    if (!string.IsNullOrEmpty(parsed.StatusMessage))
                    {
                        runtime.Job.StatusMessage = parsed.StatusMessage;
                    }
                    changed = true;
                }
                else if (!string.IsNullOrEmpty(parsed.StatusMessage) && string.IsNullOrEmpty(parsed.ErrorHint))
                {
                    runtime.Job.StatusMessage = parsed.StatusMessage;
                    changed = true;
                }
            }

            if (changed)
            {
                RaiseJobUpdated(runtime.Job);
            }

            return foundDest;
        }

        private bool RunDiscordCompressionPass(
            JobRuntime runtime,
            EngineStatus engine,
            string inputPath,
            double targetMaxMb,
            bool preferHardwareEncoding,
            out string finalCompressedPath,
            out string errorMessage,
            out bool fellBackToCpu)
        {
            finalCompressedPath = string.Empty;
            errorMessage = string.Empty;
            fellBackToCpu = false;

            double durationSeconds = runtime.Job.DurationSeconds;
            if (durationSeconds <= 0.0)
            {
                durationSeconds = ProbeDurationSeconds(engine, inputPath);
                if (durationSeconds > 0.0)
                {
                    lock (_syncRoot)
                    {
                        runtime.Job.DurationSeconds = durationSeconds;
                    }
                }
                else
                {
                    durationSeconds = 60.0;
                }
            }

            string dir = Path.GetDirectoryName(inputPath);
            if (string.IsNullOrEmpty(dir))
            {
                dir = Environment.CurrentDirectory;
            }
            string baseName = Path.GetFileNameWithoutExtension(inputPath);
            string tempOutputPath = Path.Combine(dir, baseName + ".discord_tmp_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".mp4");
            SafeDeleteFile(tempOutputPath);

            string preferredEncoder = "libx264";
            if (preferHardwareEncoding)
            {
                string detectedHw = _engineManager.DetectHardwareH264Encoder(engine);
                if (!string.IsNullOrEmpty(detectedHw))
                {
                    preferredEncoder = detectedHw;
                }
            }

            string encodeError;
            bool encoded = ExecuteDiscordFfmpegEncode(
                runtime,
                engine,
                dir,
                inputPath,
                tempOutputPath,
                durationSeconds,
                targetMaxMb,
                preferredEncoder,
                out encodeError);

            if (IsCancelledOrDisposed(runtime))
            {
                SafeDeleteFile(tempOutputPath);
                return false;
            }

            if (!encoded && !string.Equals(preferredEncoder, "libx264", StringComparison.OrdinalIgnoreCase))
            {
                fellBackToCpu = true;
                SafeDeleteFile(tempOutputPath);

                bool cancelledBeforeFallback = false;
                lock (_syncRoot)
                {
                    if (runtime.CancelRequested || runtime.Removed || _disposed)
                    {
                        cancelledBeforeFallback = true;
                    }
                    else
                    {
                        runtime.Job.Status = JobStatus.PostProcessing;
                        runtime.Job.ProgressPercent = 0.0;
                        runtime.Job.SpeedText = string.Empty;
                        runtime.Job.EtaText = string.Empty;
                        runtime.Job.StatusMessage = "GPU encoder failed; falling back to CPU (libx264)...";
                    }
                }

                if (cancelledBeforeFallback)
                {
                    return false;
                }

                RaiseJobUpdated(runtime.Job);

                encoded = ExecuteDiscordFfmpegEncode(
                    runtime,
                    engine,
                    dir,
                    inputPath,
                    tempOutputPath,
                    durationSeconds,
                    targetMaxMb,
                    "libx264",
                    out encodeError);

                if (IsCancelledOrDisposed(runtime))
                {
                    SafeDeleteFile(tempOutputPath);
                    return false;
                }
            }

            if (!encoded)
            {
                SafeDeleteFile(tempOutputPath);
                errorMessage = string.Format(
                    CultureInfo.InvariantCulture,
                    "Discord {0:0.#} MB compression failed: {1}",
                    Math.Ceiling(targetMaxMb),
                    string.IsNullOrEmpty(encodeError) ? "FFmpeg exited with an error." : encodeError);
                return false;
            }

            string targetPath = Path.ChangeExtension(inputPath, ".mp4");
            try
            {
                if (!string.Equals(inputPath, targetPath, StringComparison.OrdinalIgnoreCase))
                {
                    SafeDeleteFile(inputPath);
                }
                SafeDeleteFile(targetPath);
                File.Move(tempOutputPath, targetPath);
                finalCompressedPath = targetPath;
                return true;
            }
            catch (Exception moveEx)
            {
                if (File.Exists(tempOutputPath))
                {
                    finalCompressedPath = tempOutputPath;
                    return true;
                }
                errorMessage = "Could not finalize compressed Discord video: " + moveEx.Message;
                return false;
            }
        }

        private bool ExecuteDiscordFfmpegEncode(
            JobRuntime runtime,
            EngineStatus engine,
            string workingDir,
            string inputPath,
            string tempOutputPath,
            double durationSeconds,
            double targetMaxMb,
            string videoEncoder,
            out string errorDetail)
        {
            errorDetail = string.Empty;
            string effectiveEncoder = string.IsNullOrEmpty(videoEncoder) ? "libx264" : videoEncoder;
            string encoderLabel = GetEncoderDisplayLabel(effectiveEncoder);
            bool isGpu = !string.Equals(effectiveEncoder, "libx264", StringComparison.OrdinalIgnoreCase);

            lock (_syncRoot)
            {
                if (runtime.CancelRequested || runtime.Removed || _disposed)
                {
                    return false;
                }
                runtime.Job.Status = JobStatus.PostProcessing;
                runtime.Job.ProgressPercent = 0.0;
                runtime.Job.SpeedText = string.Empty;
                runtime.Job.EtaText = string.Empty;
                runtime.Job.StatusMessage = isGpu
                    ? string.Format(
                        CultureInfo.InvariantCulture,
                        "Compressing under {0:0.#} MB for Discord ({1})...",
                        Math.Ceiling(targetMaxMb),
                        encoderLabel)
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "Compressing under {0:0.#} MB for Discord...",
                        Math.Ceiling(targetMaxMb));
            }
            RaiseJobUpdated(runtime.Job);

            List<string> ffArgs = YtDlpArgBuilder.BuildDiscordCompressFfmpegArgs(
                inputPath,
                tempOutputPath,
                durationSeconds,
                targetMaxMb,
                effectiveEncoder);

            if (!ContainsArgIgnoreCase(ffArgs, "-y"))
            {
                ffArgs.Insert(0, "-y");
            }

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = engine.FfmpegPath;
            psi.Arguments = YtDlpArgBuilder.JoinArgs(ffArgs);
            psi.WorkingDirectory = workingDir;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            StringBuilder ffStderr = new StringBuilder();
            object ffSync = new object();

            Process ffProc = new Process();
            ffProc.StartInfo = psi;

            ffProc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                // Drain stdout to avoid buffer deadlock
            };

            ffProc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null)
                {
                    return;
                }

                lock (ffSync)
                {
                    AppendBounded(ffStderr, e.Data);
                }

                double sec = OutputParser.ParseFfmpegTimeSeconds(e.Data);
                if (sec >= 0.0 && durationSeconds > 0.0)
                {
                    double pct = (sec / durationSeconds) * 100.0;
                    if (pct < 0.0) pct = 0.0;
                    if (pct > 99.0) pct = 99.0;

                    bool shouldNotify = false;
                    lock (_syncRoot)
                    {
                        if (!runtime.CancelRequested && !runtime.Removed)
                        {
                            runtime.Job.Status = JobStatus.PostProcessing;
                            runtime.Job.ProgressPercent = pct;
                            runtime.Job.StatusMessage = isGpu
                                ? string.Format(
                                    CultureInfo.InvariantCulture,
                                    "Compressing for Discord ({0:0}%, {1})...",
                                    pct,
                                    encoderLabel)
                                : string.Format(
                                    CultureInfo.InvariantCulture,
                                    "Compressing for Discord ({0:0}%)...",
                                    pct);
                            shouldNotify = true;
                        }
                    }

                    if (shouldNotify)
                    {
                        RaiseJobUpdated(runtime.Job);
                    }
                }
            };

            int ffExitCode = -1;
            try
            {
                if (!StartTrackedProcess(runtime, ffProc))
                {
                    errorDetail = "Failed to launch FFmpeg for Discord compression.";
                    return false;
                }

                ffProc.BeginOutputReadLine();
                ffProc.BeginErrorReadLine();
                ffProc.WaitForExit();
                ffExitCode = ffProc.ExitCode;
            }
            catch (Exception ex)
            {
                errorDetail = ex.Message;
                return false;
            }
            finally
            {
                ClearTrackedProcess(runtime, ffProc);
                try
                {
                    ffProc.Dispose();
                }
                catch
                {
                }
            }

            if (IsCancelledOrDisposed(runtime))
            {
                return false;
            }

            if (ffExitCode != 0 || !File.Exists(tempOutputPath) || SafeGetFileLength(tempOutputPath) <= 0L)
            {
                errorDetail = OutputParser.ExtractFriendlyError(ffStderr.ToString());
                return false;
            }

            return true;
        }

        private static double ResolveDiscordTargetMb(DownloadOptions options)
        {
            if (options != null &&
                !double.IsNaN(options.DiscordTargetMb) &&
                !double.IsInfinity(options.DiscordTargetMb) &&
                options.DiscordTargetMb > 0.5 &&
                options.DiscordTargetMb <= 500.0)
            {
                return options.DiscordTargetMb;
            }

            return AppMeta.DefaultDiscordTargetMb;
        }

        private static string GetEncoderDisplayLabel(string encoder)
        {
            if (string.Equals(encoder, "h264_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                return "NVENC";
            }
            if (string.Equals(encoder, "h264_amf", StringComparison.OrdinalIgnoreCase))
            {
                return "AMF";
            }
            if (string.Equals(encoder, "h264_qsv", StringComparison.OrdinalIgnoreCase))
            {
                return "QSV";
            }
            return "CPU";
        }

        private bool WaitWithCancellation(JobRuntime runtime, int totalMs)
        {
            int elapsed = 0;
            const int stepMs = 100;
            while (elapsed < totalMs)
            {
                if (IsCancelledOrDisposed(runtime))
                {
                    return false;
                }

                int remaining = totalMs - elapsed;
                int sleepMs = remaining < stepMs ? remaining : stepMs;
                Thread.Sleep(sleepMs);
                elapsed += sleepMs;
            }

            return !IsCancelledOrDisposed(runtime);
        }

        private static bool IsTransientNetworkError(string rawError)
        {
            if (string.IsNullOrWhiteSpace(rawError))
            {
                return false;
            }

            if (ContainsAnyIgnoreCase(rawError,
                "private video",
                "this video is private",
                "account is private",
                "protected tweets",
                "post is private",
                "private account",
                "video unavailable",
                "this video is unavailable",
                "video has been removed",
                "video has been deleted",
                "no longer available",
                "copyright claim",
                "removed by the uploader",
                "tweet has been deleted",
                "sign in to confirm",
                "age-restricted",
                "age restricted",
                "login required",
                "requires authentication",
                "must be logged in",
                "log in to view",
                "use --cookies",
                "cookies-from-browser",
                "members-only",
                "members only",
                "subscribers only",
                "subscriber-only",
                "not a bot",
                "not available in your country",
                "not available in your region",
                "geo-restricted",
                "geo restricted",
                "geo-blocked",
                "geoblocked",
                "ffmpeg is not installed",
                "ffmpeg not found",
                "cannot find ffmpeg",
                "requested format is not available",
                "no video formats found",
                "unsupported url",
                "is not a valid url",
                "invalid url",
                "no suitable extractor",
                "http error 403",
                "403: forbidden",
                "http error 404",
                "404: not found",
                "no space left on device",
                "disk full",
                "permission denied",
                "access is denied",
                "premieres in",
                "is offline"))
            {
                return false;
            }

            return ContainsAnyIgnoreCase(rawError,
                "timed out",
                "timeout",
                "connection reset",
                "connection refused",
                "connection aborted",
                "connection closed",
                "remote end closed connection",
                "remotedisconnected",
                "incomplete read",
                "incompleteread",
                "broken pipe",
                "network is unreachable",
                "temporary failure in name resolution",
                "getaddrinfo failed",
                "name or service not known",
                "failed to resolve",
                "nodename nor servname",
                "urlopen error",
                "transport error",
                "no route to host",
                "socket error",
                "eof occurred in violation of protocol",
                "ssl:",
                "unable to download webpage",
                "http error 500",
                "http error 502",
                "http error 503",
                "http error 504",
                "502: bad gateway",
                "503: service unavailable",
                "504: gateway timeout",
                "giving up after");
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

        private static double ProbeDurationSeconds(EngineStatus engine, string filePath)
        {
            if (engine == null || string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return -1.0;
            }

            if (!string.IsNullOrEmpty(engine.FfprobePath) && File.Exists(engine.FfprobePath))
            {
                try
                {
                    List<string> probeArgs = new List<string>();
                    probeArgs.Add("-v");
                    probeArgs.Add("error");
                    probeArgs.Add("-show_entries");
                    probeArgs.Add("format=duration");
                    probeArgs.Add("-of");
                    probeArgs.Add("default=noprint_wrappers=1:nokey=1");
                    probeArgs.Add(filePath);

                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = engine.FfprobePath;
                    psi.Arguments = YtDlpArgBuilder.JoinArgs(probeArgs);
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    psi.StandardOutputEncoding = Encoding.UTF8;

                    using (Process p = Process.Start(psi))
                    {
                        if (p != null)
                        {
                            p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                            {
                                // Drain stderr to prevent buffer deadlock
                            };
                            p.BeginErrorReadLine();
                            string stdout = p.StandardOutput.ReadToEnd();
                            p.WaitForExit(10000);
                            double parsed;
                            if (double.TryParse(stdout.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) &&
                                parsed > 0.0)
                            {
                                return parsed;
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            if (!string.IsNullOrEmpty(engine.FfmpegPath) && File.Exists(engine.FfmpegPath))
            {
                try
                {
                    List<string> ffArgs = new List<string>();
                    ffArgs.Add("-i");
                    ffArgs.Add(filePath);

                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = engine.FfmpegPath;
                    psi.Arguments = YtDlpArgBuilder.JoinArgs(ffArgs);
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    psi.StandardErrorEncoding = Encoding.UTF8;

                    using (Process p = Process.Start(psi))
                    {
                        if (p != null)
                        {
                            p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                            {
                                // Drain stdout to prevent buffer deadlock
                            };
                            p.BeginOutputReadLine();
                            string stderr = p.StandardError.ReadToEnd();
                            p.WaitForExit(10000);
                            Match m = FfmpegDurationRegex.Match(stderr);
                            if (m.Success)
                            {
                                int h;
                                int min;
                                double sec;
                                if (int.TryParse(m.Groups["h"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out h) &&
                                    int.TryParse(m.Groups["m"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out min) &&
                                    double.TryParse(m.Groups["s"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out sec))
                                {
                                    return (h * 3600.0) + (min * 60.0) + sec;
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            return -1.0;
        }

        private bool StartTrackedProcess(JobRuntime runtime, Process proc)
        {
            lock (_syncRoot)
            {
                if (runtime.CancelRequested || runtime.Removed || _disposed)
                {
                    return false;
                }
            }

            if (!proc.Start())
            {
                return false;
            }

            bool killImmediately = false;
            lock (_syncRoot)
            {
                if (runtime.CancelRequested || runtime.Removed || _disposed)
                {
                    killImmediately = true;
                }
                else
                {
                    runtime.ActiveProcess = proc;
                }
            }

            if (killImmediately)
            {
                KillProcessTree(proc);
                return false;
            }

            return true;
        }

        private void ClearTrackedProcess(JobRuntime runtime, Process proc)
        {
            lock (_syncRoot)
            {
                if (runtime.ActiveProcess == proc)
                {
                    runtime.ActiveProcess = null;
                }
            }
        }

        private bool IsCancelledOrDisposed(JobRuntime runtime)
        {
            lock (_syncRoot)
            {
                return runtime.CancelRequested || runtime.Removed || _disposed;
            }
        }

        private void MarkCancelled(JobRuntime runtime)
        {
            lock (_syncRoot)
            {
                if (runtime.Removed)
                {
                    return;
                }
                runtime.Job.Status = JobStatus.Cancelled;
                runtime.Job.StatusMessage = "Cancelled";
                runtime.Job.SpeedText = string.Empty;
                runtime.Job.EtaText = string.Empty;
                runtime.Job.CompletedAtUtc = DateTime.UtcNow;
            }
        }

        private void MarkFailed(JobRuntime runtime, string errorMessage)
        {
            string msg = string.IsNullOrEmpty(errorMessage) ? "Download failed." : errorMessage;
            lock (_syncRoot)
            {
                if (runtime.Removed)
                {
                    return;
                }
                runtime.Job.Status = JobStatus.Failed;
                runtime.Job.ErrorMessage = msg;
                runtime.Job.StatusMessage = msg;
                runtime.Job.SpeedText = string.Empty;
                runtime.Job.EtaText = string.Empty;
                runtime.Job.CompletedAtUtc = DateTime.UtcNow;
            }
        }

        private void RecordHistoryEntry(DownloadJob job, string finalPath, long fileSizeBytes)
        {
            try
            {
                HistoryEntry entry = new HistoryEntry();
                entry.Id = job.Id;
                entry.Url = job.Url;
                entry.Platform = job.Platform;
                entry.Title = !string.IsNullOrEmpty(job.Title)
                    ? job.Title
                    : (!string.IsNullOrEmpty(finalPath) ? Path.GetFileNameWithoutExtension(finalPath) : job.Url);
                entry.Mode = job.Options != null ? job.Options.Mode : DownloadMode.VideoMp4;
                entry.Quality = job.Options != null ? job.Options.Quality : VideoQuality.Best;
                entry.OutputFilePath = finalPath ?? string.Empty;
                entry.FileSizeBytes = fileSizeBytes;
                entry.CompletedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                _settingsStore.AppendHistory(entry);
            }
            catch
            {
                // Ignore history write failures so completed downloads are not disrupted
            }
        }

        private static string ResolveFinalOutputFile(
            string reportedPath,
            string resolvedOutputDir,
            DownloadMode mode,
            DateTime jobStartUtc)
        {
            if (!string.IsNullOrEmpty(reportedPath))
            {
                string candidate = reportedPath;
                try
                {
                    if (!Path.IsPathRooted(candidate) && !string.IsNullOrEmpty(resolvedOutputDir))
                    {
                        candidate = Path.Combine(resolvedOutputDir, candidate);
                    }
                    candidate = Path.GetFullPath(candidate);
                }
                catch
                {
                }

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                string expectedExt = GetExpectedExtension(mode);
                if (!string.IsNullOrEmpty(expectedExt))
                {
                    try
                    {
                        string withExpectedExt = Path.ChangeExtension(candidate, expectedExt);
                        if (File.Exists(withExpectedExt))
                        {
                            return withExpectedExt;
                        }
                    }
                    catch
                    {
                    }
                }
            }

            if (!string.IsNullOrEmpty(resolvedOutputDir) && Directory.Exists(resolvedOutputDir))
            {
                try
                {
                    string bestFile = string.Empty;
                    DateTime bestTime = jobStartUtc.AddSeconds(-2.0);
                    string[] files = Directory.GetFiles(resolvedOutputDir);
                    for (int i = 0; i < files.Length; i++)
                    {
                        string path = files[i];
                        if (IsTemporaryOrSidecarFile(path))
                        {
                            continue;
                        }

                        DateTime writeUtc = File.GetLastWriteTimeUtc(path);
                        if (writeUtc >= bestTime)
                        {
                            bestTime = writeUtc;
                            bestFile = path;
                        }
                    }

                    if (!string.IsNullOrEmpty(bestFile))
                    {
                        return bestFile;
                    }
                }
                catch
                {
                }
            }

            return reportedPath ?? string.Empty;
        }

        private static string GetExpectedExtension(DownloadMode mode)
        {
            switch (mode)
            {
                case DownloadMode.AudioMp3:
                    return ".mp3";
                case DownloadMode.AudioWav:
                    return ".wav";
                case DownloadMode.AudioM4a:
                    return ".m4a";
                case DownloadMode.Gif:
                    return ".gif";
                case DownloadMode.Discord20Mb:
                case DownloadMode.VideoMp4:
                default:
                    return ".mp4";
            }
        }

        private static bool IsTemporaryOrSidecarFile(string path)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext))
            {
                return false;
            }

            return string.Equals(ext, ".part", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(ext, ".ytdl", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(ext, ".tmp", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(ext, ".temp", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(ext, ".vtt", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(ext, ".srt", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(ext, ".json", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(ext, ".webp", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(ext, ".jpg", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase);
        }

        private static bool RequiresFfmpegStrictly(DownloadOptions options)
        {
            if (options == null)
            {
                return false;
            }

            return options.Mode == DownloadMode.AudioMp3 ||
                   options.Mode == DownloadMode.AudioWav ||
                   options.Mode == DownloadMode.AudioM4a ||
                   options.Mode == DownloadMode.Gif;
        }

        private static bool ContainsArgIgnoreCase(IList<string> args, string target)
        {
            if (args == null)
            {
                return false;
            }
            for (int i = 0; i < args.Count; i++)
            {
                if (string.Equals(args[i], target, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static void AppendBounded(StringBuilder sb, string line)
        {
            if (sb.Length >= MaxStderrBufferChars)
            {
                return;
            }
            if (sb.Length > 0)
            {
                sb.AppendLine();
            }
            int remaining = MaxStderrBufferChars - sb.Length;
            if (line.Length <= remaining)
            {
                sb.Append(line);
            }
            else
            {
                sb.Append(line.Substring(0, remaining));
            }
        }

        private static long SafeGetFileLength(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return 0L;
            }
            try
            {
                if (File.Exists(path))
                {
                    return new FileInfo(path).Length;
                }
            }
            catch
            {
            }
            return 0L;
        }

        private static void SafeDeleteFile(string path)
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

        private static void KillProcessTree(Process proc)
        {
            if (proc == null)
            {
                return;
            }

            int pid = -1;
            try
            {
                if (proc.HasExited)
                {
                    return;
                }
                pid = proc.Id;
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
                    tk.FileName = "taskkill.exe";
                    tk.Arguments = string.Format(CultureInfo.InvariantCulture, "/PID {0} /T /F", pid);
                    tk.UseShellExecute = false;
                    tk.CreateNoWindow = true;
                    tk.RedirectStandardOutput = true;
                    tk.RedirectStandardError = true;
                    using (Process killer = Process.Start(tk))
                    {
                        if (killer != null)
                        {
                            killer.WaitForExit(3000);
                        }
                    }
                }
                catch
                {
                }
            }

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

        private void RaiseJobUpdated(DownloadJob job)
        {
            Action<DownloadJob> handler = JobUpdated;
            if (handler != null)
            {
                try
                {
                    handler(job);
                }
                catch
                {
                }
            }
        }

        private void RaiseQueueChanged()
        {
            Action handler = QueueChanged;
            if (handler != null)
            {
                try
                {
                    handler();
                }
                catch
                {
                }
            }
        }

        private void RaiseJobCompleted(DownloadJob job)
        {
            Action<DownloadJob> handler = JobCompleted;
            if (handler != null)
            {
                try
                {
                    handler(job);
                }
                catch
                {
                }
            }
        }

        private void RaiseAllJobsFinished()
        {
            Action handler = AllJobsFinished;
            if (handler != null)
            {
                try
                {
                    handler();
                }
                catch
                {
                }
            }
        }
    }
}
