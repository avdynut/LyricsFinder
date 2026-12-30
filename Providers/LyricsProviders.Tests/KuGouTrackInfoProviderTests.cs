using LyricsFinder.Core;
using LyricsProviders.KuGou;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json;

namespace LyricsProviders.Tests;

[TestClass]
public class KuGouTrackInfoProviderTests
{
    [TestMethod]
    public void PicksDespacitoCandidateFromRecordedSearch()
    {
        using var doc = JsonDocument.Parse("""
            {
              "candidates": [
                { "id": "1", "accesskey": "AAA", "singer": "Luis Fonsi", "song": "Despacito", "duration": 228597 },
                { "id": "2", "accesskey": "BBB", "singer": "Other", "song": "Something Else", "duration": 200000 }
              ]
            }
            """);

        var picked = KuGouTrackInfoProvider.TryPickCandidate(
            doc.RootElement,
            new TrackInfo { Artist = "Luis Fonsi", Title = "Despacito", Duration = System.TimeSpan.FromSeconds(229) },
            out var id,
            out var accessKey,
            out var song,
            out var singer);

        Assert.IsTrue(picked);
        Assert.AreEqual("1", id);
        Assert.AreEqual("AAA", accessKey);
        Assert.AreEqual("Despacito", song);
        Assert.AreEqual("Luis Fonsi", singer);
    }
}
