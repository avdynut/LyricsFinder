using Lyrixound.Core.Links;
using Lyrixound.Core.Paywall;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Lyrixound.Tests;

[TestClass]
public class PaywallCopyAndUrlTests
{
    [TestMethod]
    public void Copy_MatchesTheFeatureThatOpenedThePaywall()
    {
        Assert.AreEqual("Read every line in your language", PaywallCopy.For(PaywallSources.Translation).Heading);
        Assert.AreEqual("Keep lyrics on screen without getting in the way", PaywallCopy.For(PaywallSources.ClickThroughSettings).Heading);
        Assert.AreEqual("Unlock the Neon style", PaywallCopy.For(PaywallSources.Preset, "Neon").Heading);
        Assert.AreEqual("Get more from your lyrics overlay", PaywallCopy.For(PaywallSources.Tray).Heading);
    }

    [TestMethod]
    public void ProPageUrl_IncludesUtmParameters()
    {
        var url = ProPageUrl.For("paywall", PaywallSources.Translation);

        StringAssert.StartsWith(url, "https://lyrixound.app/pro?");
        StringAssert.Contains(url, "utm_source=app");
        StringAssert.Contains(url, "utm_medium=paywall");
        StringAssert.Contains(url, "utm_campaign=pro");
        StringAssert.Contains(url, "utm_content=translation");
    }

    [TestMethod]
    [DataRow(PaywallSources.Translation, "#translation")]
    [DataRow(PaywallSources.ClickThroughTray, "#click-through")]
    [DataRow(PaywallSources.ClickThroughSettings, "#click-through")]
    [DataRow(PaywallSources.Preset, "#styles")]
    [DataRow(PaywallSources.Settings, null)]
    [DataRow(PaywallSources.Tray, null)]
    [DataRow(PaywallSources.RatingReminder, null)]
    public void ProPageUrl_DeepLinksByTrigger(string source, string fragment)
    {
        var url = ProPageUrl.For("paywall", source);

        StringAssert.Contains(url, "utm_content=" + source);
        if (fragment == null)
        {
            Assert.IsFalse(url.Contains('#'));
            return;
        }

        StringAssert.EndsWith(url, fragment);
        Assert.IsTrue(url.IndexOf('?') < url.IndexOf('#'));
    }
}
