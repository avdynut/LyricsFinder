using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using LyricsProviders;
using LyricsProviders.DirectoriesProvider;
using Lyrixound.Core.Lyrics;
using Lyrixound.Services;
using NLog;
using Prism.Commands;
using Prism.Mvvm;
using SmtcWatcher;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.System;

namespace Lyrixound.ViewModels
{
    public class MainWindowViewModel : BindableBase, IDisposable
    {
        private readonly ILogger _logger = LogManager.GetCurrentClassLogger();
        private readonly DirectoriesProviderSettings _directoriesSettings;
        private readonly CyclicalSmtcWatcher _musicWatcher;
        private readonly MultiTrackInfoProvider _trackInfoProvider;
        private readonly DispatcherTimer _progressTimer;
        private readonly AudioRecognitionService _audioRecognitionService;
        private readonly GaMeasurementClient _analytics;
        private readonly HashSet<string> _reportedProviderFailures = new();
        private readonly PlaybackPositionInterpolator _positionInterpolator = new();
        private PlayerState _lastPlayerState;
        private int _thumbnailGeneration;
        private int _thumbnailHash;
        private DateTime _thumbnailRefreshUntilUtc;
        private ImageSource _playingThumbnail;
        private bool _showPlayingThumbnail = true;
        private string _playingArtist;
        private string _playingTitle;
        private int _trackSession;
        private int _searchBusy;
        private int _recognizeBusy;
        private PlayerState _playerState;
        private readonly LyricsSourceNavigator _lyricsSources = new();
        private readonly Dictionary<string, LyricsSearchCache> _lyricsCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _pickedProviders = new(StringComparer.OrdinalIgnoreCase);
        private LyricsSearchSession _lyricsSearchSession;
        private string _currentLyricsCacheKey;

        public TrackViewModel Track { get; }

        private string _lyricsTitle;
        public string LyricsTitle
        {
            get => _lyricsTitle;
            private set
            {
                if (SetProperty(ref _lyricsTitle, value))
                    RaisePropertyChanged(nameof(HasLyricsIdentity));
            }
        }

        private string _lyricsArtist;
        public string LyricsArtist
        {
            get => _lyricsArtist;
            private set
            {
                if (SetProperty(ref _lyricsArtist, value))
                    RaisePropertyChanged(nameof(HasLyricsIdentity));
            }
        }

        public bool HasLyricsIdentity =>
            !string.IsNullOrWhiteSpace(LyricsTitle) || !string.IsNullOrWhiteSpace(LyricsArtist);

        public int TrackSession
        {
            get => _trackSession;
            private set => SetProperty(ref _trackSession, value);
        }

        public PlayerState PlayerState
        {
            get => _playerState;
            private set => SetProperty(ref _playerState, value);
        }

        private ImageSource _thumbnail;
        public ImageSource Thumbnail
        {
            get => _thumbnail;
            private set => SetProperty(ref _thumbnail, value);
        }

        private bool _searchInProgress;
        public bool SearchInProgress
        {
            get => _searchInProgress;
            set => SetProperty(ref _searchInProgress, value);
        }

        private bool _recognizeInProgress;
        public bool RecognizeInProgress
        {
            get => _recognizeInProgress;
            set
            {
                if (SetProperty(ref _recognizeInProgress, value))
                    RaiseEmptyState();
            }
        }

        private string _playerImage;
        public string PlayerName
        {
            get => _playerImage;
            set => SetProperty(ref _playerImage, value);
        }

        private string _providerImage;
        public string ProviderName
        {
            get => _providerImage;
            set => SetProperty(ref _providerImage, value);
        }

        public ICommand FindLyricsCommand { get; }
        public ICommand OpenLyricsCommand { get; }
        public ICommand OpenWebsiteCommand { get; }
        public ICommand RecognizeSongCommand { get; }
        public ICommand PreviousLyricsSourceCommand { get; }
        public ICommand NextLyricsSourceCommand { get; }
        public bool HasMultipleLyricsSources => _lyricsSources.CanMove;
        public string LyricsSourceToolTip
        {
            get
            {
                var tip = _lyricsSources.FormatTooltip("synced", "plain", "instrumental");
                return string.IsNullOrEmpty(tip)
                    ? "Ctrl+Left / Ctrl+Right switches source"
                    : tip + ". Ctrl+Left / Ctrl+Right switches source";
            }
        }

        public bool HasLyricsSource => _lyricsSources.Current != null;

        private bool _hasPlayingTrack;
        public bool HasPlayingTrack
        {
            get => _hasPlayingTrack;
            private set
            {
                if (SetProperty(ref _hasPlayingTrack, value))
                    RaiseEmptyState();
            }
        }

        public string EmptyStateText
        {
            get
            {
                return LyricsEmptyStateResolver.Resolve(HasPlayingTrack, SearchInProgress || RecognizeInProgress, Track.Lyrics?.Text?.Length > 0) switch
                {
                    LyricsEmptyState.PlaySong => "Play a song in Spotify, YouTube, or another player, and its lyrics will appear here. You can also search manually.",
                    LyricsEmptyState.NotFound => "Lyrics not found",
                    _ => string.Empty
                };
            }
        }

        public bool ShowEmptyState =>
            LyricsOverlayVisibility.ShowStatusHint(!string.IsNullOrEmpty(EmptyStateText), IsOverlayActive);

        private bool _isOverlayActive;
        public bool IsOverlayActive
        {
            get => _isOverlayActive;
            set
            {
                if (SetProperty(ref _isOverlayActive, value))
                    RaiseOverlayVisibility();
            }
        }

        public bool ShowUnsyncedLyrics =>
            !Track.UseLineList && !Track.IsInstrumental && LyricsOverlayVisibility.ShowLyricsBody(Track.IsInstrumental, IsOverlayActive);

        public bool ShowSyncedLyrics =>
            Track.UseLineList && LyricsOverlayVisibility.ShowLyricsBody(Track.IsInstrumental, IsOverlayActive);
        public string PreviousLyricsSourceToolTip => "Previous lyrics source";
        public string NextLyricsSourceToolTip => "Next lyrics source";
        public bool ShowLrcRedCredit =>
            IsOverlayActive
            && string.Equals(ProviderName, "lrc.red", StringComparison.OrdinalIgnoreCase)
            && Track.Lyrics?.Source != null;
        public Uri LrcRedCreditUri => Track.Lyrics?.Source;
        public string InstrumentalStatusText => "[INSTRUMENTAL]";
        public bool ShowInstrumentalStatus =>
            Track.IsInstrumental && LyricsOverlayVisibility.ShowLyricsBody(true, IsOverlayActive);

        public LyricsSettingsViewModel LyricsSettings { get; }

        public MainWindowViewModel(
            CyclicalSmtcWatcher musicWatcher,
            MultiTrackInfoProvider trackInfoProvider,
            DirectoriesProviderSettings directoriesSettings,
            LyricsSettingsViewModel lyricsSettings,
            ILyricTranslationService translations,
            GaMeasurementClient analytics)
        {
            _musicWatcher = musicWatcher;
            _trackInfoProvider = trackInfoProvider;
            _directoriesSettings = directoriesSettings;
            _analytics = analytics;
            LyricsSettings = lyricsSettings;
            Track = new TrackViewModel(new Track(), lyricsSettings, translations);
            _audioRecognitionService = new AudioRecognitionService();

            _musicWatcher.TrackChanged += OnWatcherTrackChanged;
            _musicWatcher.ThumbnailChanged += OnThumbnailChanged;
            _musicWatcher.TrackProgressChanged += OnTrackProgressChanged;

            // Timer to interpolate position between SMTC updates
            _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _progressTimer.Tick += OnProgressTimerTick;
            _musicWatcher.PlayerStateChanged += OnPlayerStateChanged;
            ApplyPlayerState(_musicWatcher.PlayerState);
            SeedPlaybackPosition();

            if (_musicWatcher.Track != null && TrackMetadata.IsSearchable(_musicWatcher.Track.Title))
            {
                _ = HandleTrackChangedAsync(_musicWatcher.Track);
            }

            FindLyricsCommand = new DelegateCommand(async () => await FindLyricsAsync(), CanFindLyrics)
                .ObservesProperty(() => SearchInProgress).ObservesProperty(() => RecognizeInProgress);

            OpenLyricsCommand = new DelegateCommand(async () => await OpenLyricsAsync(), () => Track.Lyrics?.Source != null)
                .ObservesProperty(() => Track.Lyrics);

            OpenWebsiteCommand = new DelegateCommand(async () => await OpenWebsiteAsync());
            PreviousLyricsSourceCommand = new DelegateCommand(() => MoveLyricsSource(-1), () => HasMultipleLyricsSources);
            NextLyricsSourceCommand = new DelegateCommand(() => MoveLyricsSource(1), () => HasMultipleLyricsSources);

            RecognizeSongCommand = new DelegateCommand(async () => await RecognizeSongAsync(), () => !RecognizeInProgress && !SearchInProgress)
                .ObservesProperty(() => RecognizeInProgress).ObservesProperty(() => SearchInProgress);
        }

        private bool CanFindLyrics() => !SearchInProgress && !RecognizeInProgress;

        public async Task DetectCurrentTrackAsync()
        {
            try
            {
                if (SearchInProgress || RecognizeInProgress)
                    return;

                var track = _musicWatcher.Track;
                if (!TrackMetadata.IsSearchable(track?.Title))
                {
                    _logger.Debug("No current track in media controls");
                    return;
                }

                _logger.Debug($"Detected current track {track.Artist} - {track.Title}");
                PlayerName = _musicWatcher.PlayerId;
                ApplyCleanedTrackInfo(track.Artist, track.Title);
                RememberPlayingTrack();
                HasPlayingTrack = true;
                SetShowPlayingThumbnail(true);
                LoadThumbnail(track.Thumbnail);
                await FindLyricsAsync(track.ToTrackInfo());
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error detecting current track");
                TrackAppError("track_detection", ex);
            }
        }

        private Task FindLyricsAsync(TrackInfo trackInfo) => FindLyricsAsync(trackInfo, forceRefresh: false);

        private async Task FindLyricsAsync(TrackInfo trackInfo, bool forceRefresh)
        {
            try
            {
                HoldSearch();
                ProviderName = null;
                if (!TrackMetadata.IsSearchable(trackInfo.Title))
                {
                    _logger.Debug("Skipping lyrics search for placeholder title");
                    return;
                }

                HasPlayingTrack = true;
                var duration = DurationForLyricsSearch(trackInfo);
                _logger.Debug($"Lyrics lookup player '{trackInfo.PlayerId}', youtube '{trackInfo.YouTubeVideoId}', duration {duration}, {trackInfo.Artist} - {trackInfo.Title}");
                ApplyCleanedTrackInfo(trackInfo.Artist, trackInfo.Title);
                trackInfo = new TrackInfo
                {
                    Artist = Track.Artist,
                    Title = Track.Title,
                    Album = trackInfo.Album,
                    Duration = duration,
                    PlayerId = trackInfo.PlayerId ?? _musicWatcher.PlayerId,
                    YouTubeVideoId = trackInfo.YouTubeVideoId
                };
                await SearchLyricsSourcesAsync(trackInfo, forceRefresh);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error finding lyrics for {trackInfo}", trackInfo);
                TrackAppError("lyrics_search", ex);
            }
            finally
            {
                ReleaseSearch();
            }
        }

        private async Task SearchLyricsSourcesAsync(TrackInfo trackInfo, bool forceRefresh)
        {
            var cacheKey = LyricsCacheKey(trackInfo);
            _currentLyricsCacheKey = cacheKey;
            await CancelLyricsSearchAsync();
            var session = new LyricsSearchSession(cacheKey);
            _lyricsSearchSession = session;
            var token = session.Token;

            _lyricsSources.Reset();
            RefreshLyricsSourceUi();

            if (!forceRefresh && _lyricsCache.TryGetValue(cacheKey, out var cached) && cached.Results.Count > 0)
            {
                foreach (var result in cached.Results)
                    _lyricsSources.Add(result);
                if (_pickedProviders.TryGetValue(cacheKey, out var picked))
                    _lyricsSources.RestoreProvider(picked);
                ApplyCurrentLyricsSource(saveToDisk: false);
                return;
            }

            var failures = new List<(string Provider, string Error)>();
            var collected = new List<LyricsSourceResult>();
            var firstResultShown = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var collectTask = CollectLyricsSourcesAsync(
                trackInfo,
                cacheKey,
                token,
                failures,
                collected,
                firstResultShown);
            session.Attach(collectTask);

            await Task.WhenAny(firstResultShown.Task, collectTask);
            if (collectTask.IsFaulted)
                await collectTask;
        }

        private async Task CollectLyricsSourcesAsync(
            TrackInfo trackInfo,
            string cacheKey,
            CancellationToken token,
            List<(string Provider, string Error)> failures,
            List<LyricsSourceResult> collected,
            TaskCompletionSource<bool> firstResultShown)
        {
            try
            {
                await _trackInfoProvider.CollectAllAsync(trackInfo, (provider, track) =>
                {
                    if (IsSearchCanceled(token, cacheKey))
                        return Task.CompletedTask;

                    if (track.Lyrics is NoneLyric { IsProviderFailure: true } failed)
                        failures.Add((provider.DisplayName, failed.Error));

                    var result = ToSourceResult(provider.DisplayName, track);
                    if (result == null)
                        return Task.CompletedTask;

                    collected.Add(result);
                    RunOnUi(() =>
                    {
                        if (IsSearchCanceled(token, cacheKey))
                            return;

                        if (_lyricsSources.Add(result))
                        {
                            if (_pickedProviders.TryGetValue(cacheKey, out var picked))
                                _lyricsSources.RestoreProvider(picked);

                            ApplyCurrentLyricsSource(saveToDisk: false);
                            RefreshLyricsSourceUi();

                            if (_lyricsSources.Current?.IsSynced == true &&
                                !string.Equals(_lyricsSources.Current.Provider, "YouTube Captions", StringComparison.OrdinalIgnoreCase))
                                firstResultShown.TrySetResult(true);
                        }
                    });

                    return Task.CompletedTask;
                }, token);
            }
            catch (OperationCanceledException)
            {
                firstResultShown.TrySetCanceled();
                return;
            }
            catch (ObjectDisposedException)
            {
                firstResultShown.TrySetCanceled();
                return;
            }

            if (IsSearchCanceled(token, cacheKey))
            {
                firstResultShown.TrySetCanceled();
                return;
            }

            RunOnUi(() =>
            {
                if (IsSearchCanceled(token, cacheKey))
                    return;

                ReportProviderFailures(failures);
                RememberCache(cacheKey, collected);

                if (_lyricsSources.Current == null)
                {
                    Track.ApplyLyrics(new NoneLyric("Lyrics not found"), null, null);
                    SetLyricsIdentity(null);
                    LyricsSettings.SetCurrentSong(Track.Artist, Track.Title, false);
                    ProviderName = null;
                    _logger.Debug("Lyrics not found");
                }
                else
                {
                    ApplyCurrentLyricsSource(saveToDisk: true);
                }

                RefreshLyricsSourceUi();
            });
            firstResultShown.TrySetResult(true);
        }

        private bool IsSearchCanceled(CancellationToken token, string cacheKey)
        {
            try
            {
                return token.IsCancellationRequested || cacheKey != _currentLyricsCacheKey;
            }
            catch (ObjectDisposedException)
            {
                return true;
            }
        }

        private void RememberCache(string cacheKey, List<LyricsSourceResult> collected)
        {
            _lyricsCache[cacheKey] = new LyricsSearchCache(collected.ToList());
            if (_lyricsCache.Count <= 40)
                return;

            foreach (var key in _lyricsCache.Keys.Take(_lyricsCache.Count - 40).ToList())
            {
                _lyricsCache.Remove(key);
                _pickedProviders.Remove(key);
            }
        }

        private static void RunOnUi(Action action)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
                dispatcher.BeginInvoke(action);
            else
                action();
        }

        private static Task RunOnUiAsync(Func<Task> action)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
                return dispatcher.InvokeAsync(action).Task.Unwrap();

            return action();
        }

        private void ApplyCurrentLyricsSource(bool saveToDisk)
        {
            var current = _lyricsSources.Current;
            if (current == null)
                return;

            ILyric lyrics = current.IsInstrumental
                ? new InstrumentalLyric { Source = current.Source }
                : current.IsSynced
                    ? new SyncedLyric(current.Text, SyncedLyricType.Lrc) { Source = current.Source }
                    : new UnsyncedLyric(current.Text) { Source = current.Source };

            Track.ApplyLyrics(lyrics, current.MusixmatchCommonTrackId, current.MusixmatchTrackId);
            var identity = new Track
            {
                Title = string.IsNullOrWhiteSpace(current.Title) ? Track.Title : current.Title,
                Artist = string.IsNullOrWhiteSpace(current.Artist) ? Track.Artist : current.Artist,
                Lyrics = lyrics
            };
            SetLyricsIdentity(identity);
            LyricsSettings.SetCurrentSong(Track.Artist, Track.Title, true);
            ProviderName = current.Provider;
            _logger.Debug($"Showing lyrics from {current.Provider}");

            if (!saveToDisk || current.IsInstrumental ||
                string.Equals(current.Provider, "YouTube Captions", StringComparison.OrdinalIgnoreCase))
                return;

            var foundTrack = new Track
            {
                Artist = identity.Artist,
                Title = identity.Title,
                Lyrics = lyrics
            };
            var fileName = DirectoriesTrackInfoProvider.GetFileName(_directoriesSettings.LyricsFileNamePattern, foundTrack);
            var lyricsDirectory = _directoriesSettings.LyricsDirectories.FirstOrDefault();
            if (string.IsNullOrEmpty(lyricsDirectory))
                return;

            var fileExtension = lyrics is SyncedLyric ? ".lrc" : ".txt";
            var file = Path.Combine(lyricsDirectory, fileName + fileExtension);
            if (File.Exists(file))
                return;

            Directory.CreateDirectory(lyricsDirectory);
            File.WriteAllText(file, lyrics.Text);
            _logger.Info($"Saved {file}");
        }

        public void MoveLyricsSource(int delta)
        {
            if (!_lyricsSources.Move(delta))
                return;

            RememberLyricsPick();
            ApplyCurrentLyricsSource(saveToDisk: false);
            RefreshLyricsSourceUi();
        }

        private void RememberLyricsPick()
        {
            if (!string.IsNullOrEmpty(_currentLyricsCacheKey) && _lyricsSources.Current != null)
                _pickedProviders[_currentLyricsCacheKey] = _lyricsSources.Current.Provider;
        }

        private void RefreshLyricsSourceUi()
        {
            RaisePropertyChanged(nameof(LyricsSourceToolTip));
            RaisePropertyChanged(nameof(HasLyricsSource));
            RaisePropertyChanged(nameof(HasMultipleLyricsSources));
            RaisePropertyChanged(nameof(ShowLrcRedCredit));
            RaisePropertyChanged(nameof(LrcRedCreditUri));
            RaisePropertyChanged(nameof(ShowInstrumentalStatus));
            RaiseEmptyState();
            (OpenLyricsCommand as DelegateCommand)?.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(PreviousLyricsSourceToolTip));
            RaisePropertyChanged(nameof(NextLyricsSourceToolTip));
            (PreviousLyricsSourceCommand as DelegateCommand)?.RaiseCanExecuteChanged();
            (NextLyricsSourceCommand as DelegateCommand)?.RaiseCanExecuteChanged();
        }

        private static LyricsSourceResult ToSourceResult(string provider, Track track)
        {
            if (track?.Lyrics == null || track.Lyrics is NoneLyric || string.IsNullOrWhiteSpace(track.Lyrics.Text))
                return null;

            var synced = track.Lyrics is SyncedLyric;
            var instrumental = track.Lyrics is InstrumentalLyric;
            var lineCount = synced
                ? LrcParser.Parse(track.Lyrics.Text).Count
                : LyricText.SplitLines(track.Lyrics.Text).Count(line => !string.IsNullOrWhiteSpace(line));

            return new LyricsSourceResult
            {
                Provider = provider,
                Text = track.Lyrics.Text,
                IsSynced = synced,
                IsInstrumental = instrumental,
                IsCaptions = string.Equals(provider, "YouTube Captions", StringComparison.OrdinalIgnoreCase),
                LineCount = instrumental ? 0 : lineCount,
                Source = track.Lyrics.Source,
                MusixmatchCommonTrackId = track.MusixmatchCommonTrackId,
                MusixmatchTrackId = track.MusixmatchTrackId,
                Title = track.Title,
                Artist = track.Artist
            };
        }

        private static string LyricsCacheKey(TrackInfo trackInfo) =>
            $"{trackInfo.Artist}|{trackInfo.Title}|{trackInfo.Duration}|{trackInfo.PlayerId}|{trackInfo.YouTubeVideoId}";

        private void CancelLyricsSearch()
        {
            _lyricsSearchSession?.Cancel();
        }

        private async Task CancelLyricsSearchAsync()
        {
            var session = _lyricsSearchSession;
            _lyricsSearchSession = null;
            if (session == null)
                return;

            await session.CancelAndWaitAsync();
            session.Dispose();
        }

        private void ReportProviderFailures(IEnumerable<(string Provider, string Error)> failures)
        {
            foreach (var (provider, error) in failures)
            {
                if (!_reportedProviderFailures.Add(provider))
                    continue;

                _analytics.Track("provider_error", new Dictionary<string, object>
                {
                    ["provider"] = provider,
                    ["error_details"] = error ?? ""
                });
            }
        }

        private void TrackAppError(string category, Exception ex)
        {
            _analytics.Track("app_error", new Dictionary<string, object>
            {
                ["error_category"] = category,
                ["exception_type"] = ex.GetType().Name,
                ["error_details"] = ex.ToString()
            });
        }

        private async Task<RecognizedTrackInfo> RecognizeFromAudioAsync()
        {
            try
            {
                HoldRecognize();
                var trackInfo = await _audioRecognitionService.RecognizeSongFromSystemAudioAsync(4);

                if (trackInfo.IsRecognized)
                {
                    _logger.Info($"Recognized: {trackInfo.Artist} - {trackInfo.Title}");
                    return trackInfo;
                }

                _logger.Warn("Could not recognize the song");
                return null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error during audio recognition");
                TrackAppError("audio_recognition", ex);
                return null;
            }
            finally
            {
                ReleaseRecognize();
            }
        }

        private void HoldSearch()
        {
            if (Interlocked.Increment(ref _searchBusy) == 1)
            {
                SearchInProgress = true;
                RaiseEmptyState();
            }
        }

        private void ReleaseSearch()
        {
            if (Interlocked.Decrement(ref _searchBusy) == 0)
            {
                SearchInProgress = false;
                RaiseEmptyState();
            }
        }

        private void HoldRecognize()
        {
            if (Interlocked.Increment(ref _recognizeBusy) == 1)
                RecognizeInProgress = true;
        }

        private void ReleaseRecognize()
        {
            if (Interlocked.Decrement(ref _recognizeBusy) == 0)
                RecognizeInProgress = false;
        }

        private async void OnWatcherTrackChanged(object sender, Track track)
        {
            await RunOnUiAsync(() => HandleTrackChangedAsync(track));
        }

        private async Task HandleTrackChangedAsync(Track track)
        {
            HoldSearch();
            HoldRecognize();
            try
            {
                _logger.Debug($"Track changed {_musicWatcher.PlayerId} - {_musicWatcher.PlayerState}: {track?.Artist} - {track?.Title}, duration {track?.Duration}, youtube {track?.YouTubeVideoId}");

                TrackSession++;
                CancelLyricsSearch();
                PlayerName = _musicWatcher.PlayerId;
                SeedPlaybackPosition();

                if (!TrackMetadata.IsSearchable(track?.Title))
                {
                    _logger.Debug("Ignoring placeholder track title");
                    _lyricsSources.Reset();
                    _currentLyricsCacheKey = null;
                    _playingArtist = null;
                    _playingTitle = null;
                    Track.ApplyLyrics(null, null, null);
                    LyricsTitle = null;
                    LyricsArtist = null;
                    LyricsSettings.SetCurrentSong(null, null, false);
                    ProviderName = null;
                    HasPlayingTrack = false;
                    RefreshLyricsSourceUi();
                    return;
                }

                ApplyCleanedTrackInfo(track.Artist, track.Title);
                RememberPlayingTrack();
                HasPlayingTrack = true;
                SetShowPlayingThumbnail(true);
                Track.ApplyLyrics(track.Lyrics, null, null);
                SetLyricsIdentity(null);
                LyricsSettings.SetCurrentSong(Track.Artist, Track.Title, false);
                LoadThumbnail(track.Thumbnail);

                var searchTask = FindLyricsAsync(track.ToTrackInfo());
                var recognizeTask = RecognizeFromAudioAsync();

                await Task.WhenAll(searchTask, recognizeTask);

                if (Track.Lyrics?.Text?.Length > 0)
                    return;

                var recognized = recognizeTask.Result;
                if (recognized != null)
                {
                    _logger.Info($"Metadata search found no lyrics, trying recognized: {recognized.Artist} - {recognized.Title}");
                    ApplyCleanedTrackInfo(recognized.Artist, recognized.Title);
                    RememberPlayingTrack();
                    await FindLyricsAsync(new TrackInfo
                    {
                        Artist = Track.Artist,
                        Title = Track.Title,
                        PlayerId = _musicWatcher.PlayerId,
                        YouTubeVideoId = YouTubePlayback.TryExtractVideoId(recognized.YouTubeUrl)
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error handling track change");
                TrackAppError("track_detection", ex);
            }
            finally
            {
                ReleaseSearch();
                ReleaseRecognize();
            }
        }

        private void OnTrackProgressChanged(TimeSpan progress, DateTimeOffset lastUpdatedTime)
        {
            RunOnUi(() => ApplyPlaybackPosition(progress, lastUpdatedTime));
        }

        private void SeedPlaybackPosition()
        {
            ApplyPlaybackPosition(_musicWatcher.TrackProgress, _musicWatcher.LastUpdatedTime);
        }

        private void ApplyPlaybackPosition(TimeSpan progress, DateTimeOffset lastUpdatedTime)
        {
            _positionInterpolator.Seed(progress, lastUpdatedTime, DateTimeOffset.UtcNow);
            Track.CurrentPosition = _positionInterpolator.Interpolate(
                DateTimeOffset.UtcNow,
                _musicWatcher.Track?.Duration,
                _musicWatcher.PlayerState == PlayerState.Playing);
        }

        private void OnPlayerStateChanged(object sender, PlayerState state)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.Invoke(() => ApplyPlayerState(state));
                return;
            }

            ApplyPlayerState(state);
        }

        private void ApplyPlayerState(PlayerState state)
        {
            var resumed = state == PlayerState.Playing && _lastPlayerState != PlayerState.Playing;
            _lastPlayerState = state;
            PlayerState = state;
            if (state == PlayerState.Playing)
            {
                if (resumed)
                    _positionInterpolator.Reanchor(DateTimeOffset.UtcNow);
                _progressTimer.Start();
            }
            else
            {
                _progressTimer.Stop();
            }
        }

        private void OnProgressTimerTick(object sender, EventArgs e)
        {
            if (_musicWatcher.PlayerState == PlayerState.Playing && Track.HasSyncedLyrics)
            {
                Track.CurrentPosition = _positionInterpolator.Interpolate(
                    DateTimeOffset.UtcNow,
                    _musicWatcher.Track?.Duration,
                    playing: true);
            }
        }

        private async Task FindLyricsAsync()
        {
            if (string.IsNullOrWhiteSpace(Track.Title))
            {
                await DetectCurrentTrackAsync();
                return;
            }

            ApplyCleanedTrackInfo(Track.Artist, Track.Title);
            var playing = _musicWatcher.Track;
            var trackInfo = new TrackInfo
            {
                Artist = Track.Artist,
                Title = Track.Title,
                Album = playing?.Album,
                Duration = playing?.Duration,
                PlayerId = _musicWatcher.PlayerId,
                YouTubeVideoId = playing?.YouTubeVideoId
            };
            await FindLyricsAsync(trackInfo, forceRefresh: true);
            SetShowPlayingThumbnail(IsPlayingTrack(trackInfo) || !(Track.Lyrics?.Text?.Length > 0));
        }

        private void RaiseEmptyState()
        {
            RaisePropertyChanged(nameof(EmptyStateText));
            RaiseOverlayVisibility();
        }

        public void RaiseOverlayVisibility()
        {
            RaisePropertyChanged(nameof(ShowEmptyState));
            RaisePropertyChanged(nameof(ShowUnsyncedLyrics));
            RaisePropertyChanged(nameof(ShowSyncedLyrics));
            RaisePropertyChanged(nameof(ShowInstrumentalStatus));
            RaisePropertyChanged(nameof(ShowLrcRedCredit));
        }

        private void RememberPlayingTrack()
        {
            _playingArtist = Track.Artist;
            _playingTitle = Track.Title;
        }

        // Player length counts only for this same item, and only when it is one song.
        // A manual search or a recognized song can be a section of a longer video.
        private TimeSpan? DurationForLyricsSearch(TrackInfo query)
        {
            var duration = query.Duration;
            if (duration is null && IsPlayingTrack(query))
                duration = _musicWatcher.Track?.Duration;

            return TrackDuration.IsSongLength(duration) ? duration : null;
        }

        private bool IsPlayingTrack(TrackInfo trackInfo)
        {
            static bool Overlaps(string a, string b) =>
                a.Contains(b, StringComparison.OrdinalIgnoreCase) || b.Contains(a, StringComparison.OrdinalIgnoreCase);

            var title = trackInfo.Title?.Trim();
            var playingTitle = _playingTitle?.Trim();
            if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(playingTitle) || !Overlaps(title, playingTitle))
                return false;

            var artist = trackInfo.Artist?.Trim();
            var playingArtist = _playingArtist?.Trim();
            return string.IsNullOrEmpty(artist) || string.IsNullOrEmpty(playingArtist) || Overlaps(artist, playingArtist);
        }

        private void SetShowPlayingThumbnail(bool show)
        {
            void Apply()
            {
                _showPlayingThumbnail = show;
                Thumbnail = show ? _playingThumbnail : null;
            }

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.Invoke(Apply);
                return;
            }

            Apply();
        }

        private void OnThumbnailChanged(object thumbnail)
        {
            RunOnUi(() =>
            {
                if (thumbnail == null || DateTime.UtcNow > _thumbnailRefreshUntilUtc)
                    return;

                _ = LoadThumbnailAsync(thumbnail, _thumbnailGeneration, keepCurrent: true);
            });
        }

        private void LoadThumbnail(object thumbnail)
        {
            _thumbnailRefreshUntilUtc = DateTime.UtcNow.AddSeconds(10);
            _thumbnailHash = 0;
            var generation = ++_thumbnailGeneration;
            SetThumbnail(null);
            if (thumbnail != null)
            {
                _ = LoadThumbnailAsync(thumbnail, generation, keepCurrent: false);
            }
        }

        private async Task LoadThumbnailAsync(object thumbnail, int generation, bool keepCurrent)
        {
            byte[] bytes = null;
            try
            {
                bytes = await ThumbnailImageLoader.LoadBytesAsync(thumbnail);
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Could not load track thumbnail");
            }

            if (generation != _thumbnailGeneration)
                return;

            var hash = HashBytes(bytes);
            if (keepCurrent && hash == _thumbnailHash)
                return;

            var appIcon = bytes != null && LooksLikeAppIcon(bytes);
            _thumbnailHash = hash;
            if (keepCurrent && !appIcon)
                _thumbnailRefreshUntilUtc = DateTime.MinValue;

            SetThumbnail(appIcon ? null : bytes);
        }

        private static bool LooksLikeAppIcon(byte[] bytes)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
                return dispatcher.Invoke(() => ThumbnailImageLoader.LooksLikeAppIcon(bytes));

            return ThumbnailImageLoader.LooksLikeAppIcon(bytes);
        }

        private static int HashBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
                return 0;

            var hash = bytes.Length;
            var step = Math.Max(1, bytes.Length / 64);
            for (var i = 0; i < bytes.Length; i += step)
                hash = unchecked(hash * 31 + bytes[i]);

            return hash;
        }

        private void SetThumbnail(byte[] bytes)
        {
            void Apply()
            {
                _playingThumbnail = CreateThumbnail(bytes);
                if (_showPlayingThumbnail)
                    Thumbnail = _playingThumbnail;
            }

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.Invoke(Apply);
                return;
            }

            Apply();
        }

        private static ImageSource CreateThumbnail(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
                return null;

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            return image;
        }

        private void SetLyricsIdentity(Track foundTrack)
        {
            if (foundTrack?.Lyrics?.Text?.Length > 0)
            {
                LyricsTitle = foundTrack.Title;
                LyricsArtist = foundTrack.Artist;
                return;
            }

            LyricsTitle = string.IsNullOrWhiteSpace(_playingTitle) ? null : _playingTitle;
            LyricsArtist = string.IsNullOrWhiteSpace(_playingArtist) ? null : _playingArtist;
        }

        private void ApplyCleanedTrackInfo(string artist, string title)
        {
            TrackTextCleaner.CleanTrack(artist, title, out var cleanedArtist, out var cleanedTitle);
            Track.Artist = cleanedArtist;
            Track.Title = cleanedTitle;
        }

        private async Task OpenLyricsAsync()
        {
            try
            {
                var source = Track.Lyrics?.Source;
                if (source == null)
                    return;

                if (source.IsFile)
                {
                    FileExplorer.SelectFile(source.LocalPath);
                    return;
                }

                await Launcher.LaunchUriAsync(source);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Cannot open lyrics {Track.Lyrics?.Source}");
            }
        }

        private async Task OpenWebsiteAsync()
        {
            try
            {
                await Launcher.LaunchUriAsync(new Uri(App.WebsiteUrlFor("tray")));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Cannot open website");
            }
        }

        private async Task RecognizeSongAsync()
        {
            var recognized = await RecognizeFromAudioAsync();
            if (recognized != null)
            {
                ApplyCleanedTrackInfo(recognized.Artist, recognized.Title);
                await FindLyricsAsync();
            }
        }

        public void Dispose()
        {
            CancelLyricsSearch();
            _lyricsSearchSession?.Dispose();
            _progressTimer?.Stop();

            if (_musicWatcher != null)
            {
                _musicWatcher.TrackChanged -= OnWatcherTrackChanged;
                _musicWatcher.ThumbnailChanged -= OnThumbnailChanged;
                _musicWatcher.TrackProgressChanged -= OnTrackProgressChanged;
                _musicWatcher.PlayerStateChanged -= OnPlayerStateChanged;
                _musicWatcher.Dispose();
            }
        }
    }

    internal sealed class LyricsSearchCache
    {
        public LyricsSearchCache(IReadOnlyList<LyricsSourceResult> results)
        {
            Results = results;
        }

        public IReadOnlyList<LyricsSourceResult> Results { get; }
    }
}
