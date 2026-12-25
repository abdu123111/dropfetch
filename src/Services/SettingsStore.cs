using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DropFetch.Core;

namespace DropFetch.Services
{
    public sealed class SettingsStore
    {
        private const int MaxHistoryEntries = 500;
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly object _syncLock = new object();
        private readonly string _dataDirectory;
        private readonly string _settingsFilePath;
        private readonly string _historyFilePath;

        public SettingsStore()
            : this(GetDefaultDataDirectory())
        {
        }

        public SettingsStore(string customDataDir)
        {
            string resolvedDir = string.IsNullOrWhiteSpace(customDataDir)
                ? GetDefaultDataDirectory()
                : Path.GetFullPath(customDataDir.Trim());

            _dataDirectory = resolvedDir;
            _settingsFilePath = Path.Combine(_dataDirectory, "settings.json");
            _historyFilePath = Path.Combine(_dataDirectory, "history.json");
        }

        public string DataDirectory
        {
            get { return _dataDirectory; }
        }

        public string SettingsFilePath
        {
            get { return _settingsFilePath; }
        }

        public string HistoryFilePath
        {
            get { return _historyFilePath; }
        }

        public AppSettings LoadSettings()
        {
            lock (_syncLock)
            {
                AppSettings defaults = NormalizeSettings(new AppSettings());
                if (!File.Exists(_settingsFilePath))
                {
                    return defaults;
                }

                try
                {
                    string json = File.ReadAllText(_settingsFilePath, Encoding.UTF8);
                    Dictionary<string, object> dict = JsonHelper.Parse(json) as Dictionary<string, object>;
                    if (dict == null)
                    {
                        return defaults;
                    }

                    AppSettings loaded = new AppSettings();
                    loaded.OutputDirectory = GetStringAnyKey(dict, "outputDirectory", "OutputDirectory", defaults.OutputDirectory);
                    loaded.AutoSortByPlatform = GetBoolAnyKey(dict, "autoSortByPlatform", "AutoSortByPlatform", defaults.AutoSortByPlatform);
                    loaded.FilenameTemplate = GetStringAnyKey(dict, "filenameTemplate", "FilenameTemplate", defaults.FilenameTemplate);
                    loaded.MaxConcurrentDownloads = (int)GetLongAnyKey(dict, "maxConcurrentDownloads", "MaxConcurrentDownloads", defaults.MaxConcurrentDownloads);
                    loaded.SpeedLimitMBps = GetDoubleAnyKey(dict, "speedLimitMBps", "SpeedLimitMBps", defaults.SpeedLimitMBps);
                    loaded.DefaultCookies = GetEnumAnyKey<BrowserCookieSource>(dict, "defaultCookies", "DefaultCookies", defaults.DefaultCookies);
                    loaded.DefaultSponsorBlock = GetBoolAnyKey(dict, "defaultSponsorBlock", "DefaultSponsorBlock", defaults.DefaultSponsorBlock);
                    loaded.ClipboardWatcherEnabled = GetBoolAnyKey(dict, "clipboardWatcherEnabled", "ClipboardWatcherEnabled", defaults.ClipboardWatcherEnabled);
                    loaded.CopyFileOnComplete = GetBoolAnyKey(dict, "copyFileOnComplete", "CopyFileOnComplete", defaults.CopyFileOnComplete);
                    loaded.OpenFolderOnQueueFinish = GetBoolAnyKey(dict, "openFolderOnQueueFinish", "OpenFolderOnQueueFinish", defaults.OpenFolderOnQueueFinish);
                    loaded.MinimizeToTray = GetBoolAnyKey(dict, "minimizeToTray", "MinimizeToTray", defaults.MinimizeToTray);
                    loaded.TrayNotifications = GetBoolAnyKey(dict, "trayNotifications", "TrayNotifications", defaults.TrayNotifications);
                    loaded.LastPresetId = GetStringAnyKey(dict, "lastPresetId", "LastPresetId", defaults.LastPresetId);
                    loaded.DefaultDiscordTargetMb = GetDoubleAnyKey(dict, "defaultDiscordTargetMb", "DefaultDiscordTargetMb", defaults.DefaultDiscordTargetMb);
                    loaded.PreferHardwareEncoding = GetBoolAnyKey(dict, "preferHardwareEncoding", "PreferHardwareEncoding", defaults.PreferHardwareEncoding);

                    return NormalizeSettings(loaded);
                }
                catch (Exception)
                {
                    return defaults;
                }
            }
        }

        public void SaveSettings(AppSettings settings)
        {
            lock (_syncLock)
            {
                AppSettings normalized = NormalizeSettings(settings != null ? settings.Clone() : new AppSettings());

                Dictionary<string, object> dict = new Dictionary<string, object>(StringComparer.Ordinal);
                dict["outputDirectory"] = normalized.OutputDirectory;
                dict["autoSortByPlatform"] = normalized.AutoSortByPlatform;
                dict["filenameTemplate"] = normalized.FilenameTemplate;
                dict["maxConcurrentDownloads"] = normalized.MaxConcurrentDownloads;
                dict["speedLimitMBps"] = normalized.SpeedLimitMBps;
                dict["defaultCookies"] = normalized.DefaultCookies.ToString();
                dict["defaultSponsorBlock"] = normalized.DefaultSponsorBlock;
                dict["clipboardWatcherEnabled"] = normalized.ClipboardWatcherEnabled;
                dict["copyFileOnComplete"] = normalized.CopyFileOnComplete;
                dict["openFolderOnQueueFinish"] = normalized.OpenFolderOnQueueFinish;
                dict["minimizeToTray"] = normalized.MinimizeToTray;
                dict["trayNotifications"] = normalized.TrayNotifications;
                dict["lastPresetId"] = normalized.LastPresetId;
                dict["defaultDiscordTargetMb"] = normalized.DefaultDiscordTargetMb;
                dict["preferHardwareEncoding"] = normalized.PreferHardwareEncoding;

                string json = JsonHelper.Serialize(dict, true);
                WriteTextAtomic(_settingsFilePath, json);
            }
        }

        public List<HistoryEntry> LoadHistory()
        {
            lock (_syncLock)
            {
                return LoadHistoryInternal();
            }
        }

        public void AppendHistory(HistoryEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            lock (_syncLock)
            {
                List<HistoryEntry> entries = LoadHistoryInternal();

                HistoryEntry copy = CloneHistoryEntry(entry);
                if (string.IsNullOrWhiteSpace(copy.Id))
                {
                    copy.Id = Guid.NewGuid().ToString("N");
                }
                if (string.IsNullOrWhiteSpace(copy.CompletedAtUtc))
                {
                    copy.CompletedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                }

                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(entries[i].Id, copy.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        entries.RemoveAt(i);
                    }
                }

                entries.Insert(0, copy);

                if (entries.Count > MaxHistoryEntries)
                {
                    entries.RemoveRange(MaxHistoryEntries, entries.Count - MaxHistoryEntries);
                }

                SaveHistoryInternal(entries);
            }
        }

        public void RemoveHistory(string entryId)
        {
            if (string.IsNullOrWhiteSpace(entryId))
            {
                return;
            }

            lock (_syncLock)
            {
                List<HistoryEntry> entries = LoadHistoryInternal();
                bool removed = false;

                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(entries[i].Id, entryId, StringComparison.OrdinalIgnoreCase))
                    {
                        entries.RemoveAt(i);
                        removed = true;
                    }
                }

                if (removed)
                {
                    SaveHistoryInternal(entries);
                }
            }
        }

        public void ClearHistory()
        {
            lock (_syncLock)
            {
                SaveHistoryInternal(new List<HistoryEntry>());
            }
        }

        public List<HistoryEntry> SearchHistory(string query, MediaPlatform? platformFilter)
        {
            List<HistoryEntry> entries = LoadHistory();
            List<HistoryEntry> results = new List<HistoryEntry>();

            string trimmedQuery = query != null ? query.Trim() : string.Empty;
            bool hasQuery = trimmedQuery.Length > 0;

            for (int i = 0; i < entries.Count; i++)
            {
                HistoryEntry entry = entries[i];
                if (platformFilter.HasValue && entry.Platform != platformFilter.Value)
                {
                    continue;
                }

                if (hasQuery)
                {
                    bool matched = ContainsIgnoreCase(entry.Title, trimmedQuery) ||
                                   ContainsIgnoreCase(entry.Url, trimmedQuery) ||
                                   ContainsIgnoreCase(entry.OutputFilePath, trimmedQuery);
                    if (!matched)
                    {
                        continue;
                    }
                }

                results.Add(entry);
            }

            return results;
        }

        public string ResolveOutputDirectory(DownloadOptions options, MediaPlatform platform)
        {
            string baseDir = null;
            if (options != null && !string.IsNullOrWhiteSpace(options.OutputDirectory))
            {
                baseDir = options.OutputDirectory.Trim();
            }

            if (string.IsNullOrWhiteSpace(baseDir))
            {
                AppSettings settings = LoadSettings();
                baseDir = settings.OutputDirectory;
            }

            if (string.IsNullOrWhiteSpace(baseDir))
            {
                baseDir = GetDefaultOutputDirectory();
            }

            if (options != null && options.AutoSortByPlatform)
            {
                string platformFolder = PlatformDetector.GetPlatformFolderName(platform);
                if (string.IsNullOrWhiteSpace(platformFolder))
                {
                    platformFolder = "Other";
                }

                string resolved = Path.Combine(baseDir, platformFolder);
                if (IsAudioOnlyMode(options.Mode))
                {
                    resolved = Path.Combine(resolved, "Audio");
                }
                return resolved;
            }

            return baseDir;
        }

        private List<HistoryEntry> LoadHistoryInternal()
        {
            List<HistoryEntry> results = new List<HistoryEntry>();
            if (!File.Exists(_historyFilePath))
            {
                return results;
            }

            try
            {
                string json = File.ReadAllText(_historyFilePath, Encoding.UTF8);
                object parsed = JsonHelper.Parse(json);

                List<object> rawList = parsed as List<object>;
                if (rawList == null)
                {
                    Dictionary<string, object> wrapper = parsed as Dictionary<string, object>;
                    if (wrapper != null)
                    {
                        object itemsObj;
                        if (wrapper.TryGetValue("entries", out itemsObj) || wrapper.TryGetValue("items", out itemsObj))
                        {
                            rawList = itemsObj as List<object>;
                        }
                    }
                }

                if (rawList == null)
                {
                    return results;
                }

                int limit = Math.Min(rawList.Count, MaxHistoryEntries);
                for (int i = 0; i < limit; i++)
                {
                    Dictionary<string, object> item = rawList[i] as Dictionary<string, object>;
                    if (item == null)
                    {
                        continue;
                    }

                    HistoryEntry entry = new HistoryEntry();
                    entry.Id = GetStringAnyKey(item, "id", "Id", Guid.NewGuid().ToString("N"));
                    entry.Url = GetStringAnyKey(item, "url", "Url", string.Empty);
                    entry.Platform = GetEnumAnyKey<MediaPlatform>(item, "platform", "Platform", MediaPlatform.Generic);
                    entry.Title = GetStringAnyKey(item, "title", "Title", string.Empty);
                    entry.Mode = GetDownloadModeAnyKey(item, "mode", "Mode", DownloadMode.VideoMp4);
                    entry.Quality = GetEnumAnyKey<VideoQuality>(item, "quality", "Quality", VideoQuality.Q1080p);
                    entry.OutputFilePath = GetStringAnyKey(item, "outputFilePath", "OutputFilePath", string.Empty);
                    long sizeBytes = GetLongAnyKey(item, "fileSizeBytes", "FileSizeBytes", 0L);
                    entry.FileSizeBytes = sizeBytes < 0L ? 0L : sizeBytes;
                    entry.CompletedAtUtc = GetStringAnyKey(item, "completedAtUtc", "CompletedAtUtc", string.Empty);

                    results.Add(entry);
                }

                return results;
            }
            catch (Exception)
            {
                return new List<HistoryEntry>();
            }
        }

        private void SaveHistoryInternal(List<HistoryEntry> entries)
        {
            List<object> rawList = new List<object>(entries.Count);
            int limit = Math.Min(entries.Count, MaxHistoryEntries);

            for (int i = 0; i < limit; i++)
            {
                HistoryEntry entry = entries[i];
                Dictionary<string, object> item = new Dictionary<string, object>(StringComparer.Ordinal);
                item["id"] = entry.Id != null ? entry.Id : string.Empty;
                item["url"] = entry.Url != null ? entry.Url : string.Empty;
                item["platform"] = entry.Platform.ToString();
                item["title"] = entry.Title != null ? entry.Title : string.Empty;
                item["mode"] = entry.Mode.ToString();
                item["quality"] = entry.Quality.ToString();
                item["outputFilePath"] = entry.OutputFilePath != null ? entry.OutputFilePath : string.Empty;
                item["fileSizeBytes"] = entry.FileSizeBytes < 0L ? 0L : entry.FileSizeBytes;
                item["completedAtUtc"] = entry.CompletedAtUtc != null ? entry.CompletedAtUtc : string.Empty;
                rawList.Add(item);
            }

            string json = JsonHelper.Serialize(rawList, true);
            WriteTextAtomic(_historyFilePath, json);
        }

        private void WriteTextAtomic(string targetPath, string content)
        {
            string parentDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            string tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool moved = false;

            try
            {
                byte[] bytes = Utf8NoBom.GetBytes(content != null ? content : string.Empty);
                using (FileStream fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }

                if (File.Exists(targetPath))
                {
                    try
                    {
                        File.Replace(tempPath, targetPath, null, true);
                        moved = true;
                    }
                    catch (IOException)
                    {
                        File.Copy(tempPath, targetPath, true);
                        moved = false;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        File.Copy(tempPath, targetPath, true);
                        moved = false;
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(tempPath, targetPath, true);
                        moved = false;
                    }
                }
                else
                {
                    try
                    {
                        File.Move(tempPath, targetPath);
                        moved = true;
                    }
                    catch (IOException)
                    {
                        if (File.Exists(targetPath))
                        {
                            File.Copy(tempPath, targetPath, true);
                            moved = false;
                        }
                        else
                        {
                            throw;
                        }
                    }
                }
            }
            finally
            {
                if (!moved)
                {
                    TryDeleteQuietly(tempPath);
                }
            }
        }

        private static void TryDeleteQuietly(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }

        private static AppSettings NormalizeSettings(AppSettings settings)
        {
            AppSettings result = settings != null ? settings : new AppSettings();
            AppSettings defaults = new AppSettings();

            if (string.IsNullOrWhiteSpace(result.OutputDirectory))
            {
                result.OutputDirectory = !string.IsNullOrWhiteSpace(defaults.OutputDirectory)
                    ? defaults.OutputDirectory
                    : GetDefaultOutputDirectory();
            }
            else
            {
                result.OutputDirectory = result.OutputDirectory.Trim();
            }

            if (string.IsNullOrWhiteSpace(result.FilenameTemplate))
            {
                result.FilenameTemplate = !string.IsNullOrWhiteSpace(defaults.FilenameTemplate)
                    ? defaults.FilenameTemplate
                    : "%(title)s.%(ext)s";
            }
            else
            {
                result.FilenameTemplate = result.FilenameTemplate.Trim();
            }

            if (result.MaxConcurrentDownloads < 1)
            {
                result.MaxConcurrentDownloads = 1;
            }
            else if (result.MaxConcurrentDownloads > 4)
            {
                result.MaxConcurrentDownloads = 4;
            }

            if (double.IsNaN(result.SpeedLimitMBps) || double.IsInfinity(result.SpeedLimitMBps) || result.SpeedLimitMBps < 0.0)
            {
                result.SpeedLimitMBps = 0.0;
            }

            if (!Enum.IsDefined(typeof(BrowserCookieSource), result.DefaultCookies))
            {
                result.DefaultCookies = BrowserCookieSource.None;
            }

            if (string.IsNullOrWhiteSpace(result.LastPresetId))
            {
                result.LastPresetId = !string.IsNullOrWhiteSpace(defaults.LastPresetId)
                    ? defaults.LastPresetId
                    : "1080p-mp4";
            }
            else
            {
                result.LastPresetId = result.LastPresetId.Trim();
                if (string.Equals(result.LastPresetId, "discord-10mb", StringComparison.OrdinalIgnoreCase))
                {
                    result.LastPresetId = "discord-20mb";
                }
            }

            if (double.IsNaN(result.DefaultDiscordTargetMb) || double.IsInfinity(result.DefaultDiscordTargetMb))
            {
                result.DefaultDiscordTargetMb = AppMeta.DefaultDiscordTargetMb;
            }
            else if (result.DefaultDiscordTargetMb < 1.0)
            {
                result.DefaultDiscordTargetMb = 1.0;
            }
            else if (result.DefaultDiscordTargetMb > 500.0)
            {
                result.DefaultDiscordTargetMb = 500.0;
            }

            return result;
        }

        private static HistoryEntry CloneHistoryEntry(HistoryEntry source)
        {
            HistoryEntry copy = new HistoryEntry();
            copy.Id = source.Id != null ? source.Id : string.Empty;
            copy.Url = source.Url != null ? source.Url : string.Empty;
            copy.Platform = Enum.IsDefined(typeof(MediaPlatform), source.Platform) ? source.Platform : MediaPlatform.Generic;
            copy.Title = source.Title != null ? source.Title : string.Empty;
            copy.Mode = Enum.IsDefined(typeof(DownloadMode), source.Mode) ? source.Mode : DownloadMode.VideoMp4;
            copy.Quality = Enum.IsDefined(typeof(VideoQuality), source.Quality) ? source.Quality : VideoQuality.Q1080p;
            copy.OutputFilePath = source.OutputFilePath != null ? source.OutputFilePath : string.Empty;
            copy.FileSizeBytes = source.FileSizeBytes < 0L ? 0L : source.FileSizeBytes;
            copy.CompletedAtUtc = source.CompletedAtUtc != null ? source.CompletedAtUtc : string.Empty;
            return copy;
        }

        private static bool IsAudioOnlyMode(DownloadMode mode)
        {
            return mode == DownloadMode.AudioMp3 ||
                   mode == DownloadMode.AudioWav ||
                   mode == DownloadMode.AudioM4a;
        }

        private static bool ContainsIgnoreCase(string text, string value)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(value))
            {
                return false;
            }

            return text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetDefaultDataDirectory()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
            {
                localAppData = AppDomain.CurrentDomain.BaseDirectory;
            }
            return Path.Combine(localAppData, AppMeta.Name);
        }

        private static string GetDefaultOutputDirectory()
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrWhiteSpace(profile))
            {
                profile = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
            return Path.Combine(Path.Combine(profile, "Downloads"), AppMeta.Name);
        }

        private static string GetStringAnyKey(Dictionary<string, object> dict, string primaryKey, string altKey, string fallback)
        {
            if (dict.ContainsKey(primaryKey))
            {
                return JsonHelper.GetString(dict, primaryKey, fallback);
            }
            if (dict.ContainsKey(altKey))
            {
                return JsonHelper.GetString(dict, altKey, fallback);
            }
            return fallback;
        }

        private static bool GetBoolAnyKey(Dictionary<string, object> dict, string primaryKey, string altKey, bool fallback)
        {
            if (dict.ContainsKey(primaryKey))
            {
                return JsonHelper.GetBool(dict, primaryKey, fallback);
            }
            if (dict.ContainsKey(altKey))
            {
                return JsonHelper.GetBool(dict, altKey, fallback);
            }
            return fallback;
        }

        private static long GetLongAnyKey(Dictionary<string, object> dict, string primaryKey, string altKey, long fallback)
        {
            if (dict.ContainsKey(primaryKey))
            {
                return JsonHelper.GetLong(dict, primaryKey, fallback);
            }
            if (dict.ContainsKey(altKey))
            {
                return JsonHelper.GetLong(dict, altKey, fallback);
            }
            return fallback;
        }

        private static double GetDoubleAnyKey(Dictionary<string, object> dict, string primaryKey, string altKey, double fallback)
        {
            if (dict.ContainsKey(primaryKey))
            {
                return JsonHelper.GetDouble(dict, primaryKey, fallback);
            }
            if (dict.ContainsKey(altKey))
            {
                return JsonHelper.GetDouble(dict, altKey, fallback);
            }
            return fallback;
        }

        private static DownloadMode GetDownloadModeAnyKey(Dictionary<string, object> dict, string primaryKey, string altKey, DownloadMode fallback)
        {
            string key = dict.ContainsKey(primaryKey) ? primaryKey : (dict.ContainsKey(altKey) ? altKey : null);
            if (key != null)
            {
                object raw;
                if (dict.TryGetValue(key, out raw) && raw != null)
                {
                    string str = raw as string;
                    if (str != null && string.Equals(str.Trim(), "Discord10Mb", StringComparison.OrdinalIgnoreCase))
                    {
                        return DownloadMode.Discord20Mb;
                    }
                }
            }

            return GetEnumAnyKey<DownloadMode>(dict, primaryKey, altKey, fallback);
        }

        private static TEnum GetEnumAnyKey<TEnum>(Dictionary<string, object> dict, string primaryKey, string altKey, TEnum fallback)
            where TEnum : struct
        {
            string key = dict.ContainsKey(primaryKey) ? primaryKey : (dict.ContainsKey(altKey) ? altKey : null);
            if (key == null)
            {
                return fallback;
            }

            object raw;
            if (!dict.TryGetValue(key, out raw) || raw == null)
            {
                return fallback;
            }

            string str = raw as string;
            if (str != null)
            {
                TEnum parsed;
                if (Enum.TryParse<TEnum>(str.Trim(), true, out parsed) && Enum.IsDefined(typeof(TEnum), parsed))
                {
                    return parsed;
                }
                return fallback;
            }

            long numeric = JsonHelper.GetLong(dict, key, long.MinValue);
            if (numeric >= int.MinValue && numeric <= int.MaxValue)
            {
                int intVal = (int)numeric;
                if (Enum.IsDefined(typeof(TEnum), intVal))
                {
                    return (TEnum)Enum.ToObject(typeof(TEnum), intVal);
                }
            }

            return fallback;
        }
    }
}
