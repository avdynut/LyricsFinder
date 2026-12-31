using LyricsProviders;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace LyricsProviders.Tests;

[TestClass]
public class LyricTextConverterTests
{
    [TestMethod]
    public void StripWordTimingsKeepsLineTimestamps()
    {
        var lrc = LyricTextConverter.StripWordTimings("[00:06.40]<00:06.40>Ay <00:07.36>\n[00:08.32]<00:08.32>Fonsi <00:09.03>");
        StringAssert.Contains(lrc, "[00:06.40]Ay");
        StringAssert.Contains(lrc, "[00:08.32]Fonsi");
        Assert.IsFalse(lrc.Contains("<00:06.40>"));
    }

    [TestMethod]
    public void TtmlToLrcReadsLineBeginAndText()
    {
        const string ttml = """
            <tt xmlns="http://www.w3.org/ns/ttml">
              <body>
                <div>
                  <p begin="00:00:18.234" end="00:00:21.891"><span begin="00:00:18.234">Hello </span><span>world</span></p>
                </div>
              </body>
            </tt>
            """;

        var lrc = LyricTextConverter.TtmlToLrc(ttml);
        Assert.AreEqual("[00:18.23]Hello world", lrc);
    }

    [TestMethod]
    public void CaptionJsonToLrcSkipsNoiseAndKeepsTiming()
    {
        const string json = """
            {
              "events": [
                { "tStartMs": 0, "segs": [ { "utf8": "[Music]" } ] },
                { "tStartMs": 1200, "segs": [ { "utf8": "Hello " }, { "utf8": "world" } ] }
              ]
            }
            """;

        var lrc = LyricTextConverter.CaptionJsonToLrc(json);
        Assert.AreEqual("[00:01.20]Hello world", lrc);
    }

    [TestMethod]
    public void CaptionJsonToLrcStripsBracketAnnotationsAndKeepsTiming()
    {
        const string json = """
            {
              "events": [
                { "tStartMs": 0, "segs": [ { "utf8": "[Music]" } ] },
                { "tStartMs": 1500, "segs": [ { "utf8": "[музыка] Hello [Applause] world [Laughter]" } ] },
                { "tStartMs": 3000, "segs": [ { "utf8": "[Музыка] [Instrumental]" } ] },
                { "tStartMs": 4200, "segs": [ { "utf8": "♪ ♫" } ] },
                { "tStartMs": 5000, "segs": [ { "utf8": "Stay with me" } ] }
              ]
            }
            """;

        var lrc = LyricTextConverter.CaptionJsonToLrc(json);
        Assert.AreEqual("[00:01.50]Hello world" + Environment.NewLine + "[00:05.00]Stay with me", lrc);
    }

    [TestMethod]
    public void CleanYouTubeCaptionLineLeavesPlainBracketsOutOfOtherText()
    {
        Assert.AreEqual("Hello world", LyricTextConverter.CleanYouTubeCaptionLine("  [Music]  Hello   [Applause] world  "));
        Assert.IsNull(LyricTextConverter.CleanYouTubeCaptionLine("[музыка]"));
        Assert.IsNull(LyricTextConverter.CleanYouTubeCaptionLine("♪ [Music] ♫"));
    }
}
