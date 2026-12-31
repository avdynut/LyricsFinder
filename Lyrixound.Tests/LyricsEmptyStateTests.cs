using Lyrixound.Core.Lyrics;
using Lyrixound.Core.Localization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;
using System.Threading;

namespace Lyrixound.Tests;

[TestClass]
public class LyricsEmptyStateTests
{
    [TestMethod]
    public void PlayHintOnlyWhenNothingIsPlaying()
    {
        Assert.AreEqual(LyricsEmptyState.PlaySong, LyricsEmptyStateResolver.Resolve(false, false, false));
        Assert.AreEqual(LyricsEmptyState.Hidden, LyricsEmptyStateResolver.Resolve(true, true, false));
        Assert.AreEqual(LyricsEmptyState.NotFound, LyricsEmptyStateResolver.Resolve(true, false, false));
        Assert.AreEqual(LyricsEmptyState.Hidden, LyricsEmptyStateResolver.Resolve(true, false, true));
    }

    [TestMethod]
    public void NotFoundTextIsLocalized()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            var russian = new CultureInfo("ru-RU");
            CultureInfo.CurrentUICulture = russian;
            Thread.CurrentThread.CurrentUICulture = russian;
            Assert.AreEqual("Текст не найден", UiText.LyricsNotFound);

            var english = new CultureInfo("en-US");
            CultureInfo.CurrentUICulture = english;
            Thread.CurrentThread.CurrentUICulture = english;
            Assert.AreEqual("Lyrics not found", UiText.LyricsNotFound);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
            Thread.CurrentThread.CurrentUICulture = previous;
        }
    }
}
