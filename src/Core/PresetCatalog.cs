using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DropFetch.Core
{
    public static class PresetCatalog
    {
        private const string DefaultPresetId = "1080p-mp4";
        private static readonly IList<PresetDefinition> _all;
        private static readonly PresetDefinition _defaultPreset;

        static PresetCatalog()
        {
            List<PresetDefinition> presets = new List<PresetDefinition>();

            PresetDefinition p4k = new PresetDefinition();
            p4k.Id = "4k-mp4";
            p4k.Name = "4K Best MP4";
            p4k.ShortBadge = "4K";
            p4k.Description = "Highest quality up to 2160p 4K video in universal MP4 format.";
            p4k.Mode = DownloadMode.VideoMp4;
            p4k.Quality = VideoQuality.Q2160p;
            p4k.SponsorBlockDefault = false;
            presets.Add(p4k);

            PresetDefinition p1080 = new PresetDefinition();
            p1080.Id = "1080p-mp4";
            p1080.Name = "1080p Crisp MP4";
            p1080.ShortBadge = "1080p";
            p1080.Description = "Balanced Full HD 1080p MP4 \u2014 fast, sharp, plays everywhere.";
            p1080.Mode = DownloadMode.VideoMp4;
            p1080.Quality = VideoQuality.Q1080p;
            p1080.SponsorBlockDefault = false;
            presets.Add(p1080);

            PresetDefinition p720 = new PresetDefinition();
            p720.Id = "720p-fast";
            p720.Name = "720p Fast MP4";
            p720.ShortBadge = "720p";
            p720.Description = "Lightweight 720p MP4 for fast downloads and smaller file sizes.";
            p720.Mode = DownloadMode.VideoMp4;
            p720.Quality = VideoQuality.Q720p;
            p720.SponsorBlockDefault = false;
            presets.Add(p720);

            PresetDefinition pDiscord = new PresetDefinition();
            pDiscord.Id = "discord-20mb";
            pDiscord.Name = "Discord 20MB";
            pDiscord.ShortBadge = "20MB";
            pDiscord.Description = "Auto-compressed MP4 sized under 20 MB for instant Discord uploads.";
            pDiscord.Mode = DownloadMode.Discord20Mb;
            pDiscord.Quality = VideoQuality.Q1080p;
            pDiscord.SponsorBlockDefault = false;
            presets.Add(pDiscord);

            PresetDefinition pMp3 = new PresetDefinition();
            pMp3.Id = "mp3-320";
            pMp3.Name = "MP3 320k Audio";
            pMp3.ShortBadge = "MP3";
            pMp3.Description = "High-bitrate 320 kbps MP3 audio with cover art and metadata.";
            pMp3.Mode = DownloadMode.AudioMp3;
            pMp3.Quality = VideoQuality.Best;
            pMp3.SponsorBlockDefault = false;
            presets.Add(pMp3);

            PresetDefinition pWav = new PresetDefinition();
            pWav.Id = "wav-lossless";
            pWav.Name = "WAV Lossless";
            pWav.ShortBadge = "WAV";
            pWav.Description = "Uncompressed lossless WAV audio ready for editing and DAWs.";
            pWav.Mode = DownloadMode.AudioWav;
            pWav.Quality = VideoQuality.Best;
            pWav.SponsorBlockDefault = false;
            presets.Add(pWav);

            PresetDefinition pGif = new PresetDefinition();
            pGif.Id = "gif-clip";
            pGif.Name = "Crisp GIF Clip";
            pGif.ShortBadge = "GIF";
            pGif.Description = "Palette-optimized animated GIF \u2014 pair with Trim for clean clips.";
            pGif.Mode = DownloadMode.Gif;
            pGif.Quality = VideoQuality.Q720p;
            pGif.SponsorBlockDefault = false;
            presets.Add(pGif);

            PresetDefinition pCleanYt = new PresetDefinition();
            pCleanYt.Id = "clean-yt";
            pCleanYt.Name = "YouTube Clean";
            pCleanYt.ShortBadge = "CLEAN";
            pCleanYt.Description = "1080p MP4 with SponsorBlock enabled to remove sponsor segments.";
            pCleanYt.Mode = DownloadMode.VideoMp4;
            pCleanYt.Quality = VideoQuality.Q1080p;
            pCleanYt.SponsorBlockDefault = true;
            presets.Add(pCleanYt);

            _all = new ReadOnlyCollection<PresetDefinition>(presets);
            _defaultPreset = p1080;
        }

        public static IList<PresetDefinition> All
        {
            get { return _all; }
        }

        public static PresetDefinition GetById(string id)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                string trimmed = id.Trim();
                if (string.Equals(trimmed, "discord-10mb", StringComparison.OrdinalIgnoreCase))
                {
                    trimmed = "discord-20mb";
                }
                for (int i = 0; i < _all.Count; i++)
                {
                    PresetDefinition preset = _all[i];
                    if (string.Equals(preset.Id, trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        return preset;
                    }
                }
            }

            return _defaultPreset;
        }

        public static void ApplyPreset(PresetDefinition preset, DownloadOptions target)
        {
            if (target == null)
            {
                return;
            }

            PresetDefinition effective = preset != null ? preset : GetById(DefaultPresetId);
            target.Mode = effective.Mode;
            target.Quality = effective.Quality;
            target.SponsorBlockRemove = effective.SponsorBlockDefault;
        }
    }
}
