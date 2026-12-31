using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders.LyricsOvh;

public class LyricsOvhTrackInfoProvider : ITrackInfoProvider
{
    private readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public const string Name = "lyrics.ovh";
    public string DisplayName => Name;

    public Task<Track> FindTrackAsync(TrackInfo trackInfo) =>
        FindTrackAsync(trackInfo, CancellationToken.None);

    public async Task<Track> FindTrackAsync(TrackInfo trackInfo, CancellationToken cancellationToken)
    {
        var track = new Track(trackInfo);
        try
        {
            using var doc = await LyricsOvhApi.MatchLyrics(trackInfo.Artist, trackInfo.Title, cancellationToken);
            var lyrics = doc.RootElement.GetProperty("lyrics").GetString();
            track.Lyrics = new UnsyncedLyric(lyrics.Replace("\n\n", "\n"));
        }
        catch (Exception ex)
        {
            ProviderLog.WriteFailure(_logger, DisplayName, ex);
            track.Lyrics = NoneLyric.FromException(ex);
        }

        return track;
    }
}
