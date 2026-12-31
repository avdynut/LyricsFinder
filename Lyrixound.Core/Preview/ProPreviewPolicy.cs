using System;

namespace Lyrixound.Core.Preview;

public sealed class ProPreviewPolicy
{
    public const int MaxTranslationPreviewSongs = 1;

    public bool FirstLyricsShown { get; set; }

    public int TranslationPreviewSongsUsed { get; set; }

    public string ActiveTranslationSongKey { get; set; }

    public bool TranslationPreviewCounted { get; private set; }

    public bool StylePreviewActive { get; set; }

    public bool CanOfferPreview => FirstLyricsShown;

    public bool CanStartTranslationPreview(string songKey)
    {
        if (!FirstLyricsShown || string.IsNullOrWhiteSpace(songKey))
            return false;

        if (string.Equals(ActiveTranslationSongKey, songKey, StringComparison.Ordinal))
            return true;

        return TranslationPreviewSongsUsed < MaxTranslationPreviewSongs;
    }

    public bool TryStartTranslationPreview(string songKey)
    {
        if (!CanStartTranslationPreview(songKey))
            return false;

        if (!string.Equals(ActiveTranslationSongKey, songKey, StringComparison.Ordinal))
        {
            ActiveTranslationSongKey = songKey;
            TranslationPreviewCounted = false;
        }

        return true;
    }

    public bool ConfirmTranslationPreviewDisplayed()
    {
        if (string.IsNullOrEmpty(ActiveTranslationSongKey) || TranslationPreviewCounted)
            return false;

        TranslationPreviewSongsUsed++;
        TranslationPreviewCounted = true;
        return true;
    }

    public bool EndTranslationPreviewIfSongChanged(string songKey)
    {
        if (string.IsNullOrEmpty(ActiveTranslationSongKey))
            return false;

        if (string.Equals(ActiveTranslationSongKey, songKey, StringComparison.Ordinal))
            return false;

        return EndTranslationPreview();
    }

    public bool EndTranslationPreview()
    {
        if (string.IsNullOrEmpty(ActiveTranslationSongKey))
            return false;

        ActiveTranslationSongKey = null;
        TranslationPreviewCounted = false;
        return true;
    }

    public bool CanPreviewStyle => FirstLyricsShown;

    public void StartStylePreview()
    {
        if (CanPreviewStyle)
            StylePreviewActive = true;
    }

    public void EndStylePreview() => StylePreviewActive = false;
}
