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

        public string DisplayName => "Multi";
        public IEnumerable<ITrackInfoProvider> LyricsProviders => _lyricsProviders();

        public ITrackInfoProvider CurrentProvider { get; private set; }

        public async Task<Track> FindTrackAsync(TrackInfo trackInfo)
        {
            var result = await FindTrackWithFailuresAsync(trackInfo);
            return result.Track;
        }

        public async Task<(Track Track, IReadOnlyList<(string Provider, string Error)> Failures)> FindTrackWithFailuresAsync(TrackInfo trackInfo)
        {
            _logger.Trace("Start searching lyrics");

            Track unsyncedFallback = null;
            ITrackInfoProvider unsyncedProvider = null;
            var failures = new List<(string Provider, string Error)>();

            foreach (var provider in _lyricsProviders().ToList())
            {
                var track = await provider.FindTrackAsync(trackInfo);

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

        public async Task CollectAllAsync(
            TrackInfo trackInfo,
            Func<ITrackInfoProvider, Track, Task> onProviderResult,
            CancellationToken cancellationToken)
        {
            _logger.Debug($"Lyrics search chain start: player '{trackInfo?.PlayerId}', video '{trackInfo?.YouTubeVideoId}', {trackInfo}");
            foreach (var provider in _lyricsProviders().ToList())
            {
                cancellationToken.ThrowIfCancellationRequested();
                _logger.Debug($"Provider {provider.DisplayName} attempted");
                var track = await provider.FindTrackAsync(trackInfo);
                cancellationToken.ThrowIfCancellationRequested();

                if (track.Lyrics is NoneLyric none)
                {
                    var reason = string.IsNullOrWhiteSpace(none.Error) ? "no lyrics" : none.Error;
                    var skipped = reason.IndexOf("only used", StringComparison.OrdinalIgnoreCase) >= 0;
                    _logger.Debug($"Provider {provider.DisplayName} {(skipped ? "skipped" : "not found")}: {reason}");
                }
                else if (track.Lyrics is SyncedLyric)
                {
                    _logger.Debug($"Provider {provider.DisplayName} found synced lyrics");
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
    }
}
