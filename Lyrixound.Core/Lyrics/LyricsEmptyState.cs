namespace Lyrixound.Core.Lyrics;

public enum LyricsEmptyState
{
    Hidden,
    PlaySong,
    NotFound
}

public static class LyricsEmptyStateResolver
{
    public static LyricsEmptyState Resolve(bool hasPlayingTrack, bool searchInProgress, bool hasDisplayText)
    {
        if (hasDisplayText)
            return LyricsEmptyState.Hidden;

        if (!hasPlayingTrack)
            return LyricsEmptyState.PlaySong;

        if (searchInProgress)
            return LyricsEmptyState.Hidden;

        return LyricsEmptyState.NotFound;
    }
}
