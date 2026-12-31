using Lyrixound.Core.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Lyrixound.Tests;

[TestClass]
public class LyricsOverlayVisibilityTests
{
    [TestMethod]
    public void InstrumentalTextHidesWhenWindowIsInactive()
    {
        Assert.IsTrue(LyricsOverlayVisibility.ShowLyricsBody(isInstrumental: true, windowActive: true));
        Assert.IsFalse(LyricsOverlayVisibility.ShowLyricsBody(isInstrumental: true, windowActive: false));
        Assert.IsTrue(LyricsOverlayVisibility.ShowLyricsBody(isInstrumental: false, windowActive: false));
        Assert.IsTrue(LyricsOverlayVisibility.ShowLyricsBody(isInstrumental: false, windowActive: true));
    }

    [TestMethod]
    public void StatusHintHidesWhenWindowIsInactive()
    {
        Assert.IsTrue(LyricsOverlayVisibility.ShowStatusHint(hasStatusHint: true, windowActive: true));
        Assert.IsFalse(LyricsOverlayVisibility.ShowStatusHint(hasStatusHint: true, windowActive: false));
        Assert.IsFalse(LyricsOverlayVisibility.ShowStatusHint(hasStatusHint: false, windowActive: true));
    }
}
