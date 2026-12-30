using Lyrixound.Core.Localization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;
using System.Threading;

namespace Lyrixound.Tests;

[TestClass]
public class UiTextTests
{
    [TestMethod]
    public void RussianCultureUsesRussianSourceSwitcherStrings()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            var russian = new CultureInfo("ru-RU");
            CultureInfo.CurrentUICulture = russian;
            Thread.CurrentThread.CurrentUICulture = russian;
            Assert.AreEqual("Предыдущий источник текста", UiText.PreviousLyricsSource);
            Assert.AreEqual("синхр.", UiText.Synced);
            var english = new CultureInfo("en-US");
            CultureInfo.CurrentUICulture = english;
            Thread.CurrentThread.CurrentUICulture = english;
            Assert.AreEqual("Previous lyrics source", UiText.PreviousLyricsSource);
            Assert.AreEqual("synced", UiText.Synced);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
            Thread.CurrentThread.CurrentUICulture = previous;
        }
    }
}
