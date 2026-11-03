using LyricsFinder.Core;
using LyricsFinder.Core.LyricTypes;
using LyricsProviders.LrcLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Text.Json;

namespace LyricsProviders.Tests;

[TestClass]
public class LrcLibPickBestLyricsTests
{
    [TestMethod]
    public void PrefersMatchingSongOverEarlierDifferentSyncedHit()
    {
        using var doc = JsonDocument.Parse("""
            [
              {
                "trackName": "Hello",
                "artistName": "Omar Apollo",
                "syncedLyrics": "[00:01.00]wrong",
                "plainLyrics": "wrong",
                "instrumental": false
              },
              {
                "trackName": "Hello",
                "artistName": "Adele",
                "syncedLyrics": "[00:01.00]right",
                "plainLyrics": "right",
                "instrumental": false
              }
            ]
            """);

        var lyrics = LrcLibTrackInfoProvider.PickBestLyrics(
            doc.RootElement,
            new TrackInfo { Artist = "Adele", Title = "Hello" });

        Assert.IsInstanceOfType(lyrics, typeof(SyncedLyric));
        Assert.AreEqual("[00:01.00]right", lyrics.Text);
    }

    [TestMethod]
    public void PrefersSyncedWhenArtistAndTitleMatchEqually()
    {
        using var doc = JsonDocument.Parse("""
            [
              {
                "trackName": "Hello",
                "artistName": "Adele",
                "syncedLyrics": null,
                "plainLyrics": "plain",
                "instrumental": false
              },
              {
                "trackName": "Hello",
                "artistName": "Adele",
                "syncedLyrics": "[00:01.00]synced",
                "plainLyrics": "plain",
                "instrumental": false
              }
            ]
            """);

        var lyrics = LrcLibTrackInfoProvider.PickBestLyrics(
            doc.RootElement,
            new TrackInfo { Artist = "Adele", Title = "Hello" });

        Assert.IsInstanceOfType(lyrics, typeof(SyncedLyric));
        Assert.AreEqual("[00:01.00]synced", lyrics.Text);
    }

    [TestMethod]
    public void KeepsCorrectUnsyncedInsteadOfCoverSynced()
    {
        using var doc = JsonDocument.Parse("""
            [
              {
                "trackName": "Yesterday",
                "artistName": "The Beatles",
                "syncedLyrics": null,
                "plainLyrics": "correct",
                "instrumental": false
              },
              {
                "trackName": "Yesterday",
                "artistName": "Cover Band",
                "syncedLyrics": "[00:01.00]wrong",
                "plainLyrics": "wrong",
                "instrumental": false
              }
            ]
            """);

        var lyrics = LrcLibTrackInfoProvider.PickBestLyrics(
            doc.RootElement,
            new TrackInfo { Artist = "The Beatles", Title = "Yesterday" });

        Assert.IsInstanceOfType(lyrics, typeof(UnsyncedLyric));
        Assert.AreEqual("correct", lyrics.Text);
    }

    [TestMethod]
    public void ReturnsNullWhenNoResultMatchesTheQuery()
    {
        using var doc = JsonDocument.Parse("""
            [
              {
                "trackName": "Hello",
                "artistName": "Omar Apollo",
                "syncedLyrics": "[00:01.00]wrong",
                "plainLyrics": "wrong",
                "instrumental": false
              }
            ]
            """);

        var lyrics = LrcLibTrackInfoProvider.PickBestLyrics(
            doc.RootElement,
            new TrackInfo { Artist = "Adele", Title = "Hello" });

        Assert.IsNull(lyrics);
    }

    [TestMethod]
    public void PrefersTheResultClosestToTheSongLength()
    {
        using var doc = JsonDocument.Parse("""
            [
              {
                "trackName": "The Resistance",
                "artistName": "Skillet",
                "duration": 220,
                "syncedLyrics": "[00:01.00]album",
                "plainLyrics": "album",
                "instrumental": false
              },
              {
                "trackName": "The Resistance",
                "artistName": "Skillet",
                "duration": 240,
                "syncedLyrics": "[00:27.32]video",
                "plainLyrics": "video",
                "instrumental": false
              }
            ]
            """);

        var lyrics = LrcLibTrackInfoProvider.PickBestLyrics(
            doc.RootElement,
            new TrackInfo
            {
                Artist = "Skillet",
                Title = "The Resistance",
                Duration = TimeSpan.FromSeconds(240)
            });

        Assert.AreEqual("[00:27.32]video", lyrics.Text);
    }

    [TestMethod]
    public void IgnoresLengthWhenTheMediaIsALongVideo()
    {
        using var doc = JsonDocument.Parse("""
            [
              {
                "trackName": "The Resistance",
                "artistName": "Skillet",
                "duration": 220,
                "syncedLyrics": "[00:01.00]song",
                "plainLyrics": "song",
                "instrumental": false
              },
              {
                "trackName": "The Resistance",
                "artistName": "Skillet",
                "duration": 3600,
                "syncedLyrics": "[00:01.00]mix",
                "plainLyrics": "mix",
                "instrumental": false
              }
            ]
            """);

        var lyrics = LrcLibTrackInfoProvider.PickBestLyrics(
            doc.RootElement,
            new TrackInfo
            {
                Artist = "Skillet",
                Title = "The Resistance",
                Duration = TimeSpan.FromHours(1)
            });

        Assert.AreEqual("[00:01.00]song", lyrics.Text);
    }

    [TestMethod]
    public void IgnoresResultDurationsWhenTheQueryHasNoLength()
    {
        using var doc = JsonDocument.Parse("""
            [
              {
                "trackName": "The Resistance",
                "artistName": "Skillet",
                "duration": 220,
                "syncedLyrics": "[00:01.00]first",
                "plainLyrics": "first",
                "instrumental": false
              },
              {
                "trackName": "The Resistance",
                "artistName": "Skillet",
                "duration": 240,
                "syncedLyrics": "[00:27.32]closer to nothing",
                "plainLyrics": "closer to nothing",
                "instrumental": false
              }
            ]
            """);

        var lyrics = LrcLibTrackInfoProvider.PickBestLyrics(
            doc.RootElement,
            new TrackInfo { Artist = "Skillet", Title = "The Resistance" });

        Assert.AreEqual("[00:01.00]first", lyrics.Text);
    }

    [TestMethod]
    public void KeepsTheBetterNameMatchWhenItsLengthIsFarther()
    {
        using var doc = JsonDocument.Parse("""
            [
              {
                "trackName": "Hello",
                "artistName": "Someone Else",
                "duration": 200,
                "syncedLyrics": "[00:01.00]wrong",
                "plainLyrics": "wrong",
                "instrumental": false
              },
              {
                "trackName": "Hello",
                "artistName": "Adele",
                "duration": 295,
                "syncedLyrics": "[00:01.00]right",
                "plainLyrics": "right",
                "instrumental": false
              }
            ]
            """);

        var lyrics = LrcLibTrackInfoProvider.PickBestLyrics(
            doc.RootElement,
            new TrackInfo
            {
                Artist = "Adele",
                Title = "Hello",
                Duration = TimeSpan.FromSeconds(200)
            });

        Assert.AreEqual("[00:01.00]right", lyrics.Text);
    }
}
