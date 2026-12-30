using Lyrixound.Core.Rating;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace Lyrixound.Tests;

[TestClass]
public class RatingPromptPolicyTests
{
    [TestMethod]
    public void ShouldShow_RequiresThreeLyricDaysAndFifthLaunch()
    {
        var twoDays = new[] { "2026-12-01", "2026-12-02" };
        var threeDays = new[] { "2026-12-01", "2026-12-02", "2026-12-03" };

        Assert.IsFalse(RatingPromptPolicy.ShouldShow(false, 5, twoDays));
        Assert.IsFalse(RatingPromptPolicy.ShouldShow(false, 4, threeDays));
        Assert.IsTrue(RatingPromptPolicy.ShouldShow(false, 5, threeDays));
        Assert.IsFalse(RatingPromptPolicy.ShouldShow(true, 5, threeDays));
    }

    [TestMethod]
    public void RecordLyricDay_AddsEachCalendarDayOnce()
    {
        var days = RatingPromptPolicy.RecordLyricDay([], new DateTime(2026, 12, 30));
        days = RatingPromptPolicy.RecordLyricDay(days, new DateTime(2026, 12, 30));
        days = RatingPromptPolicy.RecordLyricDay(days, new DateTime(2026, 12, 31));

        Assert.AreEqual(2, days.Count);
        Assert.AreEqual(2, RatingPromptPolicy.CountDistinctDays(days));
    }
}
