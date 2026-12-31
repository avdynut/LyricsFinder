using LyricsFinder.Core;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsProviders
{
    public abstract class WebTrackInfoProvider : ITrackInfoProvider
    {
        public abstract string DisplayName { get; }

        public abstract Task<Track> FindTrackAsync(TrackInfo trackInfo);

        public virtual Task<Track> FindTrackAsync(TrackInfo trackInfo, CancellationToken cancellationToken) =>
            FindTrackAsync(trackInfo);
    }
}
