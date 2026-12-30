using LyricsFinder.Core;
using LyricsProviders.LrcRed;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Text.Json;

namespace LyricsProviders.Tests;

[TestClass]
public class LrcRedTrackInfoProviderTests
{
    [TestMethod]
    public void PicksClosestDurationHitFromRecordedSearch()
    {
        using var doc = JsonDocument.Parse("""
            {
              "hits": [
                { "isrc": "USUM71713833", "title": "Despacito (Mandarin Version) [feat. JJ Lin]", "artist": "Luis Fonsi", "duration": 228.933 },
                { "isrc": "USUM71607007", "title": "Despacito", "artist": "Luis Fonsi, Daddy Yankee", "duration": 230.467 }
              ]
            }
            """);

        var picked = LrcRedTrackInfoProvider.TryPickHit(
            doc.RootElement,
            new TrackInfo { Artist = "Luis Fonsi", Title = "Despacito", Duration = TimeSpan.FromSeconds(230) },
            out var isrc,
            out var title,
            out var artist);

        Assert.IsTrue(picked);
        Assert.AreEqual("USUM71607007", isrc);
        Assert.AreEqual("Despacito", title);
        StringAssert.Contains(artist, "Luis Fonsi");
    }

    [TestMethod]
    public void RejectsDifferentArtistWithSharedPrefix()
    {
        using var doc = JsonDocument.Parse("""
            {
              "hits": [
                { "isrc": "QZEKE2012343", "title": "Bohemian Rhapsody", "artist": "Queen Esther", "duration": 218.88 }
              ]
            }
            """);

        var picked = LrcRedTrackInfoProvider.TryPickHit(
            doc.RootElement,
            new TrackInfo { Artist = "Queen", Title = "Bohemian Rhapsody" },
            out _,
            out _,
            out _);

        Assert.IsFalse(picked);
    }
}
