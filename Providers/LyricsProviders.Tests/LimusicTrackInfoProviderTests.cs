using LyricsProviders.Limusic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LyricsProviders.Tests;

[TestClass]
public class LimusicTrackInfoProviderTests
{
    [TestMethod]
    public void ConvertsRecordedLimusicLinesToLrc()
    {
        const string json = """
            {
              "video_id": "kJQP7kiw5Fk",
              "lines": [
                { "time_ms": 20198, "end_time_ms": 23963, "text": "Sí sabes que ya llevo un rato mirándote" },
                { "time_ms": 25730, "text": "Tengo que bailar contigo hoy" }
              ]
            }
            """;

        var lrc = LimusicTrackInfoProvider.TryConvertToLrc(json, "kJQP7kiw5Fk");
        StringAssert.Contains(lrc, "[00:20.19]Sí sabes que ya llevo un rato mirándote");
        StringAssert.Contains(lrc, "[00:25.73]Tengo que bailar contigo hoy");
    }

    [TestMethod]
    public void RejectsMismatchedVideoId()
    {
        const string json = """{ "video_id": "aaaaaaaaaaa", "lines": [ { "time_ms": 1000, "text": "Hi" } ] }""";
        Assert.IsNull(LimusicTrackInfoProvider.TryConvertToLrc(json, "kJQP7kiw5Fk"));
    }

    [TestMethod]
    public void InstrumentalResponseUsesMarker()
    {
        const string json = """{ "video_id": "kJQP7kiw5Fk", "instrumental": true, "lines": [] }""";
        Assert.AreEqual("[INSTRUMENTAL]", LimusicTrackInfoProvider.TryConvertToLrc(json, "kJQP7kiw5Fk"));
    }
}
