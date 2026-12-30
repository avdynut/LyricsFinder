using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Threading.Tasks;

namespace LyricsProviders.BetterLyrics;

public class BetterLyricsTrackInfoProvider : ITrackInfoProvider
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public const string Name = "BetterLyrics";
    public string DisplayName => Name;

    public async Task<Track> FindTrackAsync(TrackInfo trackInfo)
    {
        var track = new Track(trackInfo);
        try
        {
            var ttml = await BetterLyricsAPI.GetTtmlAsync(trackInfo.Title, trackInfo.Artist, trackInfo.Album, trackInfo.Duration);
            var lrc = LyricTextConverter.TtmlToLrc(ttml);
            if (string.IsNullOrWhiteSpace(lrc))
            {
                track.Lyrics = new NoneLyric("No lyrics found");
                return track;
            }

            track.Lyrics = new SyncedLyric(lrc, SyncedLyricType.Lrc)
            {
                Source = new Uri("https://betterlyrics.org/")
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error fetching lyrics from BetterLyrics");
            track.Lyrics = NoneLyric.FromException(ex);
        }

        return track;
    }
}
