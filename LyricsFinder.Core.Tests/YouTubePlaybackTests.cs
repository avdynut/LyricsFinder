using LyricsFinder.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LyricsFinder.Core.Tests;

[TestClass]
public class YouTubePlaybackTests
{
    [TestMethod]
    public void DetectsYouTubeAndBrowserPlayers()
    {
        Assert.IsTrue(YouTubePlayback.IsYouTubePlayer("YouTube"));
        Assert.IsTrue(YouTubePlayback.IsBrowserPlayer("Chrome"));
        Assert.IsTrue(YouTubePlayback.IsPossibleYouTubeSource(new TrackInfo { PlayerId = "MSEdge" }));
        Assert.IsTrue(YouTubePlayback.IsPossibleYouTubeSource(new TrackInfo { PlayerId = "Chrome" }));
        Assert.IsFalse(YouTubePlayback.IsPossibleYouTubeSource(new TrackInfo { PlayerId = "Spotify" }));
    }

    [TestMethod]
    public void ExtractsVideoIdFromUrlsOnly()
    {
        Assert.AreEqual("kJQP7kiw5Fk", YouTubePlayback.TryExtractVideoId("https://www.youtube.com/watch?v=kJQP7kiw5Fk"));
        Assert.AreEqual("kJQP7kiw5Fk", YouTubePlayback.TryExtractVideoId("https://youtu.be/kJQP7kiw5Fk"));
        Assert.IsNull(YouTubePlayback.TryExtractVideoId("kJQP7kiw5Fk"));
        Assert.IsNull(YouTubePlayback.TryExtractVideoId("Radioactive"));
        Assert.AreEqual("kJQP7kiw5Fk", YouTubePlayback.TryExtractBareVideoId("kJQP7kiw5Fk"));
    }

    [TestMethod]
    public void ElevenCharacterSongTitleIsNotAYouTubeSource()
    {
        Assert.IsFalse(YouTubePlayback.IsPossibleYouTubeSource(new TrackInfo
        {
            PlayerId = "Spotify",
            Title = "Radioactive",
            Artist = "Imagine Dragons"
        }));
    }
}
