namespace Lyrixound.Core.Lyrics;

public static class LyricsOverlayVisibility
{
    public static bool ShowLyricsBody(bool isInstrumental, bool windowActive) =>
        !isInstrumental || windowActive;

    public static bool ShowStatusHint(bool hasStatusHint, bool windowActive) =>
        hasStatusHint && windowActive;
}
