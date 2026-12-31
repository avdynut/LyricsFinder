using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders
{
    public class MultiTrackInfoProvider : ITrackInfoProvider
    {
        private readonly ILogger _logger = LogManager.GetCurrentClassLogger();

        private readonly Func<IEnumerable<ITrackInfoProvider>> _lyricsProviders;
        private readonly ProviderBackoff _backoff = new(TimeSpan.FromMinutes(5));

        public string DisplayName => "Multi";
        public IEnumerable<ITrackInfoProvider> LyricsProviders => _lyricsProviders();

        public ITrackInfoProvider CurrentProvider { get; private set; }

        public Task<Track> FindTrackAsync(TrackInfo trackInfo) =>
            FindTrackAsync(trackInfo, CancellationToken.None);

        public async Task<Track> FindTrackAsync(TrackInfo trackInfo, CancellationToken cancellationToken)
        {
            var result = await FindTrackWithFailuresAsync(trackInfo, cancellationToken);
            return result.Track;
        }

        public Task<(Track Track, IReadOnlyList<(string Provider, string Error)> Failures)> FindTrackWithFailuresAsync(TrackInfo trackInfo) =>
            FindTrackWithFailuresAsync(trackInfo, CancellationToken.None);

        public async Task<(Track Track, IReadOnlyList<(string Provider, string Error)> Failures)> FindTrackWithFailuresAsync(
            TrackInfo trackInfo,
            CancellationToken cancellationToken)
        {
            _logger.Trace("Start searching lyrics");

            Track unsyncedFallback = null;
            ITrackInfoProvider unsyncedProvider = null;
            var failures = new List<(string Provider, string Error)>();

            foreach (var provider in _lyricsProviders().ToList())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var track = await QueryProviderAsync(provider, trackInfo, cancellationToken);

                if (track.Lyrics is NoneLyric { IsProviderFailure: true } failed)
                {
                    failures.Add((provider.DisplayName, failed.Error));
                }

                if (track.Lyrics is SyncedLyric)
                {
                    _logger.Info($"Synced lyrics found by {provider.DisplayName} provider");
                    CurrentProvider = provider;
                    return (track, failures);
                }

                if (unsyncedFallback == null && track.Lyrics is not null && track.Lyrics is not NoneLyric)
                {
                    _logger.Debug($"Unsynced lyrics found by {provider.DisplayName} provider, continuing search for synced");
                    unsyncedFallback = track;
                    unsyncedProvider = provider;
                }
            }

            if (unsyncedFallback != null)
            {
                _logger.Info($"Lyrics found by {unsyncedProvider.DisplayName} provider");
                CurrentProvider = unsyncedProvider;
                return (unsyncedFallback, failures);
            }

            return (new Track { Lyrics = new NoneLyric("Lyrics not found") }, failures);
        }

        public Task CollectAllAsync(
            TrackInfo trackInfo,
            Func<ITrackInfoProvider, Track, Task> onProviderResult,
            CancellationToken cancellationToken) =>
            CollectAllAsync(trackInfo, onProviderResult, cancellationToken, resolveYouTubeId: true);

        public async Task CollectAllAsync(
            TrackInfo trackInfo,
            Func<ITrackInfoProvider, Track, Task> onProviderResult,
            CancellationToken cancellationToken,
            bool resolveYouTubeId)
        {
            _logger.Debug($"Lyrics search chain start: player '{trackInfo?.PlayerId}', video '{trackInfo?.YouTubeVideoId}', {trackInfo}");

            if (resolveYouTubeId)
                await EnsureYouTubeVideoIdAsync(trackInfo, cancellationToken);

            foreach (var provider in _lyricsProviders().ToList())
            {
                cancellationToken.ThrowIfCancellationRequested();
                _logger.Debug($"Provider {provider.DisplayName} attempted");
                var track = await QueryProviderAsync(provider, trackInfo, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (track.Lyrics is NoneLyric none)
                {
                    var reason = string.IsNullOrWhiteSpace(none.Error) ? "no lyrics" : none.Error;
                    var skipped = reason.IndexOf("only used", StringComparison.OrdinalIgnoreCase) >= 0
                                  || reason.IndexOf("cooling down", StringComparison.OrdinalIgnoreCase) >= 0;
                    _logger.Debug($"Provider {provider.DisplayName} {(skipped ? "skipped" : "not found")}: {reason}");
                }
                else if (track.Lyrics is SyncedLyric)
                {
                    _logger.Debug($"Provider {provider.DisplayName} found synced lyrics");
                }
                else if (track.Lyrics is InstrumentalLyric)
                {
                    _logger.Debug($"Provider {provider.DisplayName} found instrumental");
                }
                else if (track.Lyrics != null)
                {
                    _logger.Debug($"Provider {provider.DisplayName} found plain lyrics");
                }
                else
                {
                    _logger.Debug($"Provider {provider.DisplayName} not found: empty result");
                }

                if (onProviderResult != null)
                    await onProviderResult(provider, track);
            }
        }

        public MultiTrackInfoProvider(IEnumerable<ITrackInfoProvider> lyricsProviders)
            : this(lyricsProviders == null ? null : () => lyricsProviders)
        {
        }

        public MultiTrackInfoProvider(Func<IEnumerable<ITrackInfoProvider>> lyricsProviders)
        {
            _lyricsProviders = lyricsProviders ?? throw new ArgumentNullException(nameof(lyricsProviders));
        }

        private async Task EnsureYouTubeVideoIdAsync(TrackInfo trackInfo, CancellationToken cancellationToken)
        {
            if (trackInfo == null || !string.IsNullOrWhiteSpace(trackInfo.YouTubeVideoId))
                return;

            if (!YouTubePlayback.IsPossibleYouTubeSource(trackInfo))
                return;

            try
            {
                var videoId = await YouTubeCaptions.YouTubeCaptionsAPI.SearchVideoIdAsync(trackInfo, cancellationToken);
                if (!string.IsNullOrWhiteSpace(videoId))
                    trackInfo.YouTubeVideoId = videoId;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "YouTube video search failed");
            }
        }

        private async Task<Track> QueryProviderAsync(
            ITrackInfoProvider provider,
            TrackInfo trackInfo,
            CancellationToken cancellationToken)
        {
            if (_backoff.IsCoolingDown(provider.DisplayName))
            {
                _logger.Debug($"Provider {provider.DisplayName} skipped: cooling down after a recent failure");
                return new Track(trackInfo) { Lyrics = new NoneLyric("Provider is cooling down after a recent failure") };
            }

            try
            {
                var track = await provider.FindTrackAsync(trackInfo, cancellationToken);
                if (track?.Lyrics is NoneLyric { IsProviderFailure: true })
                    _backoff.RecordFailure(provider.DisplayName);
                else
                    _backoff.RecordSuccess(provider.DisplayName);
                return track;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _backoff.RecordFailure(provider.DisplayName);
                ProviderLog.WriteFailure(LogManager.GetLogger(provider.DisplayName), provider.DisplayName, ex);
                return new Track(trackInfo) { Lyrics = NoneLyric.FromException(ex) };
            }
        }
    }
}
