using Lyrixound.Core.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Lyrixound.Tests;

[TestClass]
public class LyricsEmptyStateTests
{
    [TestMethod]
    public void PlayHintOnlyWhenNothingIsPlaying()
    {
        Assert.AreEqual(LyricsEmptyState.PlaySong, LyricsEmptyStateResolver.Resolve(false, false, false));
        Assert.AreEqual(LyricsEmptyState.Hidden, LyricsEmptyStateResolver.Resolve(true, true, false));
        Assert.AreEqual(LyricsEmptyState.NotFound, LyricsEmptyStateResolver.Resolve(true, false, false));
        Assert.AreEqual(LyricsEmptyState.Hidden, LyricsEmptyStateResolver.Resolve(true, false, true));
    }
}
