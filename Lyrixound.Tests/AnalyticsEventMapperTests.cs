using Lyrixound.Core.Analytics;
using Lyrixound.Core.Licensing;
using Lyrixound.Core.Paywall;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Lyrixound.Tests;

[TestClass]
public class AnalyticsEventMapperTests
{
    [TestMethod]
    public void PaywallShown_IncludesSourceAndPaywallId()
    {
        var mapped = AnalyticsEventMapper.PaywallShown(PaywallSources.ClickThroughTray, "abc123");

        Assert.AreEqual(AnalyticsEvents.PaywallShown, mapped.Name);
        Assert.AreEqual(PaywallSources.ClickThroughTray, mapped.Parameters["source"]);
        Assert.AreEqual("abc123", mapped.Parameters["paywall_id"]);
    }

    [TestMethod]
    public void PurchaseFailed_UsesFixedReasonCodes()
    {
        var mapped = AnalyticsEventMapper.PurchaseFailed("Store exploded: timeout 0x800", PaywallSources.Settings, "id1");

        Assert.AreEqual(AnalyticsEvents.PurchaseFailed, mapped.Name);
        Assert.AreEqual(PurchaseFailureCodes.Unknown, mapped.Parameters["reason"]);
        Assert.AreEqual("LyrixoundPro", mapped.Parameters["product_id"]);
    }

    [TestMethod]
    public void PurchaseCancelled_IsItsOwnEvent()
    {
        var mapped = AnalyticsEventMapper.PurchaseCancelled(PaywallSources.Translation, "id2");

        Assert.AreEqual(AnalyticsEvents.PurchaseCancelled, mapped.Name);
        Assert.AreEqual(PaywallSources.Translation, mapped.Parameters["source"]);
        Assert.AreEqual("id2", mapped.Parameters["paywall_id"]);
    }

    [TestMethod]
    public void FirstLyricsShown_RecordsSecondsSinceFirstLaunch()
    {
        var mapped = AnalyticsEventMapper.FirstLyricsShown(42);

        Assert.AreEqual(AnalyticsEvents.FirstLyricsShown, mapped.Name);
        Assert.AreEqual(42, mapped.Parameters["seconds_since_first_launch"]);
    }

    [TestMethod]
    public void UnknownSource_IsSanitized()
    {
        var mapped = AnalyticsEventMapper.PaywallShown("Click Through!", "id");
        Assert.AreEqual("unknown", mapped.Parameters["source"]);
    }
}
