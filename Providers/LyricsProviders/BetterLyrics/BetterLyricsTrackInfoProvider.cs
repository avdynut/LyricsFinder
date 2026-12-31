using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders.BetterLyrics;

public class BetterLyricsTrackInfoProvider : ITrackInfoProvider
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public const string Name = "BetterLyrics";
    public string DisplayName => Name;

    public Task<Track> FindTrackAsync(TrackInfo trackInfo) =>
        FindTrackAsync(trackInfo, CancellationToken.None);

    public async Task<Track> FindTrackAsync(TrackInfo trackInfo, CancellationToken cancellationToken)
    {
        var track = new Track(trackInfo);
        try
        {
            var ttml = await BetterLyricsAPI.GetTtmlAsync(trackInfo.Title, trackInfo.Artist, trackInfo.Album, trackInfo.Duration, cancellationToken);
            var lrc = LyricTextConverter.TtmlToLrc(ttml);
            if (string.IsNullOrWhiteSpace(lrc))
            {
                track.Lyrics = new NoneLyric("No lyrics found");
                return track;
            }

            track.Lyrics = new SyncedLyric(lrc, SyncedLyricType.Lrc);
        }
        catch (Exception ex)
        {
            ProviderLog.WriteFailure(_logger, DisplayName, ex);
            track.Lyrics = NoneLyric.FromException(ex);
        }

        return track;
    }
}
