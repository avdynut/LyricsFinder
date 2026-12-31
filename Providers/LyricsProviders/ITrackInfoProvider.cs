using LyricsFinder.Core;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders
{
    public interface ITrackInfoProvider
    {
        string DisplayName { get; }
        Task<Track> FindTrackAsync(TrackInfo trackInfo);
        Task<Track> FindTrackAsync(TrackInfo trackInfo, CancellationToken cancellationToken) =>
            FindTrackAsync(trackInfo);
    }
}
