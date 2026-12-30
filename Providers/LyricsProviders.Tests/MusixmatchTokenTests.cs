using LyricsProviders.MusixMatch;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LyricsProviders.Tests;

[TestClass]
public class MusixmatchTokenTests
{
    [TestMethod]
    public void RejectsDegenerateAndUpgradeTokens()
    {
        Assert.IsTrue(MusixmatchAPI.IsDegenerateToken(null));
        Assert.IsTrue(MusixmatchAPI.IsDegenerateToken(""));
        Assert.IsTrue(MusixmatchAPI.IsDegenerateToken("0000000000000000"));
        Assert.IsTrue(MusixmatchAPI.IsDegenerateToken("UpgradeOnly123"));
        Assert.IsFalse(MusixmatchAPI.IsDegenerateToken("2612308399870a4a8ddca5c0d0a9b0c7e1e667ed87003f7a10e322"));
    }

    [TestMethod]
    public void RecognizesCaptchaHint()
    {
        Assert.IsTrue(MusixmatchAPI.IsCaptchaHint("captcha"));
        Assert.IsFalse(MusixmatchAPI.IsCaptchaHint("renew"));
    }
}
