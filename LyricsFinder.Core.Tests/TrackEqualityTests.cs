using LyricsFinder.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LyricsFinder.Core.Tests;

[TestClass]
public class TrackEqualityTests
{
    [TestMethod]
    public void SameSongOnDifferentPlayersIsNotEqual()
    {
        var spotify = new Track { Artist = "Adele", Title = "Hello", Album = "25", PlayerId = "Spotify" };
        var chrome = new Track { Artist = "Adele", Title = "Hello", Album = "25", PlayerId = "Chrome" };

        Assert.AreNotEqual(spotify, chrome);
    }
}
