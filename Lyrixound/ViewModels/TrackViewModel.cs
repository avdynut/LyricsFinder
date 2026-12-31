using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using Lyrixound.Configuration;
using Lyrixound.Services;
using NLog;
using Prism.Mvvm;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Lyrixound.ViewModels
{
    public class TrackViewModel : BindableBase
    {
        private readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly Track _track;
        private readonly LyricsSettingsViewModel _lyricsSettings;
        private readonly ILyricTranslationService _translations;
        private ObservableCollection<LyricLineViewModel> _lyricLines;
        private LyricLineViewModel _currentLine;
        private bool _hasSyncedLyrics;
        private bool _useLineList;
        private TimeSpan _currentPosition;
        private CancellationTokenSource _translationCts;
        public string Artist
        {
            get => _track.Artist;
            set
            {
                _track.Artist = value;
                RaisePropertyChanged();
            }
        }

        public string Title
        {
            get => _track.Title;
            set
            {
                _track.Title = value;
                RaisePropertyChanged();
            }
        }

        public ILyric Lyrics
        {
            get => _track.Lyrics;
            set
            {
                _track.Lyrics = value;
                var dispatcher = Application.Current?.Dispatcher;
                if (dispatcher != null && !dispatcher.CheckAccess())
                {
                    dispatcher.Invoke(() =>
                    {
                        RaisePropertyChanged();
                        RaisePropertyChanged(nameof(IsInstrumental));
                        UpdateLyricLines();
                    });
                    return;
                }

                RaisePropertyChanged();
                RaisePropertyChanged(nameof(IsInstrumental));
                dispatcher?.BeginInvoke(() => UpdateLyricLines());
            }
        }

        public ObservableCollection<LyricLineViewModel> LyricLines
        {
            get => _lyricLines;
            private set => SetProperty(ref _lyricLines, value);
        }

        public bool HasSyncedLyrics
        {
            get => _hasSyncedLyrics;
            private set => SetProperty(ref _hasSyncedLyrics, value);
        }

        public bool UseLineList
        {
            get => _useLineList;
            private set => SetProperty(ref _useLineList, value);
        }

        public bool IsInstrumental => Lyrics is InstrumentalLyric;

        public TimeSpan CurrentPosition
        {
            get => _currentPosition;
            set
            {
                if (SetProperty(ref _currentPosition, value))
                {
                    UpdateCurrentLine();
                }
            }
        }

        public LyricLineViewModel CurrentLine
        {
            get => _currentLine;
            private set => SetProperty(ref _currentLine, value);
        }

        public TrackViewModel(Track track, LyricsSettingsViewModel lyricsSettings, ILyricTranslationService translations)
        {
            _track = track;
            _lyricsSettings = lyricsSettings;
            _translations = translations;
            LyricLines = new ObservableCollection<LyricLineViewModel>();
            _lyricsSettings.PropertyChanged += OnLyricsSettingsChanged;
        }

        public void ApplyLyrics(ILyric lyrics, string musixmatchCommonTrackId, string musixmatchTrackId)
        {
            _track.MusixmatchCommonTrackId = musixmatchCommonTrackId;
            _track.MusixmatchTrackId = musixmatchTrackId;
            Lyrics = lyrics;
        }

        private void OnLyricsSettingsChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LyricsSettingsViewModel.ShowTranslationLayout))
                UpdateLyricLines(resetPosition: false);
            else if (e.PropertyName == nameof(LyricsSettingsViewModel.TranslationLanguage))
                RequestTranslations();
        }

        private void UpdateLyricLines(bool resetPosition = true)
        {
            LyricLines.Clear();
            CurrentLine = null;
            if (resetPosition)
                _currentPosition = TimeSpan.Zero;

            if (Lyrics is SyncedLyric syncedLyric && syncedLyric.Type == SyncedLyricType.Lrc)
            {
                HasSyncedLyrics = true;
                foreach (var line in LrcParser.Parse(syncedLyric.Text))
                    LyricLines.Add(new LyricLineViewModel(line.Timestamp, line.Text));
            }
            else if (_lyricsSettings.ShowTranslationLayout && !string.IsNullOrEmpty(Lyrics?.Text))
            {
                HasSyncedLyrics = false;
                foreach (var line in LyricText.SplitLines(Lyrics.Text))
                    LyricLines.Add(new LyricLineViewModel(TimeSpan.Zero, line));
            }
            else
            {
                HasSyncedLyrics = false;
            }

            UseLineList = LyricLines.Count > 0;
            UpdateCurrentLine();
            RequestTranslations();
        }

        private void RequestTranslations()
        {
            _translationCts?.Cancel();

            foreach (var line in LyricLines)
                line.Translation = null;

            if (!_lyricsSettings.ShowTranslationLayout || LyricLines.Count == 0 || _translations == null)
                return;

            var cts = new CancellationTokenSource();
            _translationCts = cts;
            var lines = LyricLines.Select(line => line.Text).ToArray();
            var synced = HasSyncedLyrics;
            var language = _lyricsSettings.TranslationLanguage;
            var commonTrackId = _track.MusixmatchCommonTrackId;
            var trackId = _track.MusixmatchTrackId;
            _ = LoadTranslationsAsync(lines, synced, language, commonTrackId, trackId, cts.Token);
        }

        private async Task LoadTranslationsAsync(
            IReadOnlyList<string> lines,
            bool synced,
            string language,
            string commonTrackId,
            string trackId,
            CancellationToken cancellationToken)
        {
            try
            {
                var translated = await _translations.TranslateAsync(
                    commonTrackId,
                    trackId,
                    synced,
                    lines,
                    language,
                    cancellationToken).ConfigureAwait(false);

                if (cancellationToken.IsCancellationRequested)
                    return;

                var dispatcher = Application.Current?.Dispatcher;
                if (dispatcher == null)
                    return;

                await dispatcher.InvokeAsync(() =>
                {
                    if (cancellationToken.IsCancellationRequested)
                        return;

                    var count = Math.Min(LyricLines.Count, translated?.Count ?? 0);
                    var displayed = false;
                    for (var i = 0; i < count; i++)
                    {
                        LyricLines[i].Translation = translated[i];
                        if (!string.IsNullOrWhiteSpace(translated[i]))
                            displayed = true;
                    }

                    if (displayed)
                        _lyricsSettings.NotifyTranslationPreviewDisplayed();
                    else
                        _lyricsSettings.NotifyTranslationPreviewFailed();
                });
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Could not load lyric translations");
                var dispatcher = Application.Current?.Dispatcher;
                if (dispatcher == null)
                    return;

                await dispatcher.InvokeAsync(() =>
                {
                    if (!cancellationToken.IsCancellationRequested)
                        _lyricsSettings.NotifyTranslationPreviewFailed();
                });
            }
        }

        private void UpdateCurrentLine()
        {
            if (!HasSyncedLyrics || LyricLines.Count == 0)
                return;

            // Find the line that should be active based on current position
            // Apply user-configured time offset for synced lyrics
            var timeOffset = TimeSpan.FromSeconds(Math.Round(_lyricsSettings.TimeOffsetSeconds, 1));
            var effectivePosition = CurrentPosition + timeOffset;

            LyricLineViewModel activeLine = null;

            for (int i = 0; i < LyricLines.Count; i++)
            {
                var line = LyricLines[i];

                // Check if this line should be active
                // A line is active if:
                // 1. Effective position >= line's timestamp
                // 2. Effective position < next line's timestamp (or it's the last line)
                if (effectivePosition >= line.Timestamp)
                {
                    if (i == LyricLines.Count - 1 || effectivePosition < LyricLines[i + 1].Timestamp)
                    {
                        activeLine = line;
                    }
                }

                line.IsActive = false;
            }

            if (activeLine != null)
            {
                activeLine.IsActive = true;
                CurrentLine = activeLine;
            }
        }
    }
}
