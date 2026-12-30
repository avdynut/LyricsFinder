using LyricsProviders.BetterLyrics;
using LyricsProviders.DirectoriesProvider;
using LyricsProviders.KuGou;
using LyricsProviders.Limusic;
using LyricsProviders.LrcLib;
using LyricsProviders.LrcRed;
using LyricsProviders.LyricsOvh;
using LyricsProviders.MusixMatch;
using LyricsProviders.YouTubeCaptions;
using Newtonsoft.Json;
using Nucs.JsonSettings;
using Nucs.JsonSettings.Autosave;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Lyrixound.Configuration
{
    [Autosave]
    public class Settings : JsonSettings
    {
        private readonly List<Element> _defaultProviders =
        [
            new Element(DirectoriesTrackInfoProvider.Name, isEnabled: true),
            new Element(LrcLibTrackInfoProvider.Name, isEnabled: true),
            new Element(LrcRedTrackInfoProvider.Name, isEnabled: true),
            new Element(BetterLyricsTrackInfoProvider.Name, isEnabled: true),
            new Element(KuGouTrackInfoProvider.Name, isEnabled: true),
            new Element(MusixmatchTrackInfoProvider.Name, isEnabled: true),
            new Element(LyricsOvhTrackInfoProvider.Name, isEnabled: true),
            new Element(LimusicTrackInfoProvider.Name, isEnabled: true),
            new Element(YouTubeCaptionsTrackInfoProvider.Name, isEnabled: true),
        ];

        public override string FileName { get; set; }

        public virtual TimeSpan CheckInterval { get; set; } = TimeSpan.FromSeconds(1);

        public virtual bool RunAtStartup { get; set; }

        public virtual int LaunchCount { get; set; } = 0;

        public virtual string AnalyticsClientId { get; set; }

        public virtual bool AnalyticsEnabled { get; set; } = true;

        public virtual bool DontShowRatingReminder { get; set; } = false;

        public virtual bool? CachedIsPro { get; set; }

        public virtual DateTime? LicenseCheckedAt { get; set; }

        public virtual bool DevSimulatePro { get; set; }

        public virtual DateTime? FirstLaunchUtc { get; set; }

        public virtual bool FirstLyricsShown { get; set; }

        public virtual List<string> LyricsShownDates { get; set; } = new List<string>();

        public virtual int TranslationPreviewSongsUsed { get; set; }

        private AppTheme _themeMode = AppTheme.Auto;
        private bool _themeModeSpecified;

        public virtual AppTheme ThemeMode
        {
            get => _themeMode;
            set
            {
                _themeMode = value;
                _themeModeSpecified = true;
            }
        }

        // Old settings files stored a bool. Ignored once ThemeMode is present, in either JSON order.
        [JsonProperty(nameof(IsDarkTheme))]
        private bool IsDarkTheme
        {
            set
            {
                if (_themeModeSpecified)
                    return;

                _themeMode = value ? AppTheme.Dark : AppTheme.Light;
            }
        }

        public virtual ObservableCollection<Element> LyricsProviders { get; set; } = new ObservableCollection<Element>();

        public Settings()
        {
            AfterLoad += OnAfterLoad;
        }

        private void OnAfterLoad(JsonSettings settings, bool successfulLoad)
        {
            var known = new HashSet<string>(_defaultProviders.Select(p => p.Name));
            var kept = LyricsProviders.Where(p => known.Contains(p.Name));
            LyricsProviders = new ObservableCollection<Element>(kept.Union(_defaultProviders));
            LyricsShownDates ??= new List<string>();
        }
    }
}
