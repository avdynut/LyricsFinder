using LyricsProviders.MusixMatch;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Text.Json;

namespace LyricsProviders.Tests;

[TestClass]
public class MusixmatchTranslationReaderTests
{
    [TestMethod]
    public void SubtitleTranslation_KeepsEmptyLines()
    {
        const string json = """
            {
              "message": {
                "header": { "status_code": 200 },
                "body": {
                  "subtitle": {
                    "subtitle_body": "[00:01.00]Hello\n[00:02.00]\n[00:03.00]World",
                    "subtitle_translated": {
                      "subtitle_body": "[00:01.00]Привет\n[00:02.00]\n[00:03.00]Мир"
                    }
                  }
                }
              }
            }
            """;

        using var doc = JsonDocument.Parse(json);
        var body = MusixmatchTranslationReader.TryReadSubtitleTranslationBody(doc.RootElement);
        var lines = MusixmatchTranslationReader.LinesFromSubtitle(body);

        CollectionAssert.AreEqual(new[] { "Привет", "", "Мир" }, lines.ToArray());
    }

    [TestMethod]
    public void SubtitleTranslation_ReturnsNull_WhenStatusIsNotOk()
    {
        const string json = """
            {
              "message": {
                "header": { "status_code": 404 },
                "body": []
              }
            }
            """;

        using var doc = JsonDocument.Parse(json);
        Assert.IsNull(MusixmatchTranslationReader.TryReadSubtitleTranslationBody(doc.RootElement));
    }

    [TestMethod]
    public void LyricsTranslation_KeepsBlankLines()
    {
        const string json = """
            {
              "message": {
                "header": { "status_code": 200 },
                "body": {
                  "lyrics": {
                    "lyrics_body": "Hello\n\nWorld",
                    "lyrics_translated": {
                      "lyrics_body": "Привет\n\nМир"
                    }
                  }
                }
              }
            }
            """;

        using var doc = JsonDocument.Parse(json);
        var body = MusixmatchTranslationReader.TryReadLyricsTranslationBody(doc.RootElement);
        var lines = MusixmatchTranslationReader.LinesFromLyrics(body);

        CollectionAssert.AreEqual(new[] { "Привет", "", "Мир" }, lines.ToArray());
    }

    [TestMethod]
    public void LyricsTranslation_ReturnsNull_WhenTranslatedBodyIsMissing()
    {
        const string json = """
            {
              "message": {
                "header": { "status_code": 200 },
                "body": {
                  "lyrics": { "lyrics_body": "Hello" }
                }
              }
            }
            """;

        using var doc = JsonDocument.Parse(json);
        Assert.IsNull(MusixmatchTranslationReader.TryReadLyricsTranslationBody(doc.RootElement));
    }
}
