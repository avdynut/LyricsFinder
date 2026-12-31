using Lyrixound.Core.Preview;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Lyrixound.Tests;

[TestClass]
public class ProPreviewPolicyTests
{
    [TestMethod]
    public void Preview_IsBlockedUntilFirstLyrics()
    {
        var policy = new ProPreviewPolicy();

        Assert.IsFalse(policy.CanOfferPreview);
        Assert.IsFalse(policy.CanStartTranslationPreview("song-a"));
        Assert.IsFalse(policy.CanPreviewStyle);
        Assert.IsFalse(policy.TryStartTranslationPreview("song-a"));
    }

    [TestMethod]
    public void TranslationPreview_AllowsOneSongThenBlocksTheNext()
    {
        var policy = new ProPreviewPolicy { FirstLyricsShown = true };

        Assert.IsTrue(policy.TryStartTranslationPreview("song-a"));
        Assert.AreEqual(0, policy.TranslationPreviewSongsUsed);
        Assert.IsTrue(policy.ConfirmTranslationPreviewDisplayed());
        Assert.AreEqual(1, policy.TranslationPreviewSongsUsed);
        Assert.IsTrue(policy.CanStartTranslationPreview("song-a"));
        Assert.IsFalse(policy.CanStartTranslationPreview("song-b"));
        Assert.IsFalse(policy.TryStartTranslationPreview("song-b"));
    }

    [TestMethod]
    public void TranslationPreview_IsNotConsumedUntilLinesDisplay()
    {
        var policy = new ProPreviewPolicy { FirstLyricsShown = true };

        Assert.IsTrue(policy.TryStartTranslationPreview("song-a"));
        Assert.AreEqual(0, policy.TranslationPreviewSongsUsed);
        Assert.IsTrue(policy.EndTranslationPreview());
        Assert.AreEqual(0, policy.TranslationPreviewSongsUsed);
        Assert.IsTrue(policy.CanStartTranslationPreview("song-b"));
        Assert.IsTrue(policy.TryStartTranslationPreview("song-b"));
        Assert.IsTrue(policy.ConfirmTranslationPreviewDisplayed());
        Assert.AreEqual(1, policy.TranslationPreviewSongsUsed);
        Assert.IsFalse(policy.ConfirmTranslationPreviewDisplayed());
        Assert.AreEqual(1, policy.TranslationPreviewSongsUsed);
    }

    [TestMethod]
    public void TranslationPreview_EndsWhenTheSongChanges()
    {
        var policy = new ProPreviewPolicy { FirstLyricsShown = true };
        policy.TryStartTranslationPreview("song-a");
        policy.ConfirmTranslationPreviewDisplayed();

        Assert.IsFalse(policy.EndTranslationPreviewIfSongChanged("song-a"));
        Assert.IsTrue(policy.EndTranslationPreviewIfSongChanged("song-b"));
        Assert.IsNull(policy.ActiveTranslationSongKey);
    }

    [TestMethod]
    public void TranslationPreview_CanBeTurnedOffWithoutResettingTheSongLimit()
    {
        var policy = new ProPreviewPolicy { FirstLyricsShown = true };
        policy.TryStartTranslationPreview("song-a");
        policy.ConfirmTranslationPreviewDisplayed();

        Assert.IsTrue(policy.EndTranslationPreview());
        Assert.IsNull(policy.ActiveTranslationSongKey);
        Assert.AreEqual(1, policy.TranslationPreviewSongsUsed);
        Assert.IsFalse(policy.CanStartTranslationPreview("song-b"));
    }

    [TestMethod]
    public void StylePreview_RequiresFirstLyrics()
    {
        var policy = new ProPreviewPolicy();
        policy.StartStylePreview();
        Assert.IsFalse(policy.StylePreviewActive);

        policy.FirstLyricsShown = true;
        policy.StartStylePreview();
        Assert.IsTrue(policy.StylePreviewActive);
    }
}
