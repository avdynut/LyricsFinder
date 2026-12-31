using Lyrixound.Core.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace Lyrixound.Tests;

[TestClass]
public class PlaybackPositionInterpolatorTests
{
    [TestMethod]
    public void DefaultTimestampDoesNotJumpToTheEnd()
    {
        var interpolator = new PlaybackPositionInterpolator();
        var now = new DateTimeOffset(2026, 12, 31, 12, 18, 0, TimeSpan.Zero);
        interpolator.Seed(TimeSpan.FromSeconds(71), default, now);

        var position = interpolator.Interpolate(now.AddSeconds(5), TimeSpan.FromSeconds(250), playing: true);

        Assert.AreEqual(TimeSpan.FromSeconds(76), position);
    }

    [TestMethod]
    public void FutureTimestampDoesNotExtrapolate()
    {
        var interpolator = new PlaybackPositionInterpolator();
        var now = new DateTimeOffset(2026, 12, 31, 12, 18, 0, TimeSpan.Zero);
        interpolator.Seed(TimeSpan.FromSeconds(71), now.AddMinutes(5), now);

        var position = interpolator.Interpolate(now.AddSeconds(4), TimeSpan.FromSeconds(250), playing: true);

        Assert.AreEqual(TimeSpan.FromSeconds(75), position);
    }

    [TestMethod]
    public void InterpolatesFromARecentSmtcUpdate()
    {
        var interpolator = new PlaybackPositionInterpolator();
        var updated = new DateTimeOffset(2026, 12, 31, 12, 16, 30, TimeSpan.Zero);
        interpolator.Seed(TimeSpan.FromSeconds(71), updated, updated.AddSeconds(11));

        var position = interpolator.Interpolate(updated.AddSeconds(20), TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(10), playing: true);

        Assert.AreEqual(TimeSpan.FromSeconds(91), position);
    }

    [TestMethod]
    public void StaleElapsedKeepsLastKnownPositionInsteadOfJumpingToTheEnd()
    {
        var interpolator = new PlaybackPositionInterpolator();
        var updated = new DateTimeOffset(2026, 12, 31, 12, 16, 30, TimeSpan.Zero);
        interpolator.Seed(TimeSpan.FromSeconds(71), updated, updated);

        var duration = TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(10);
        var position = interpolator.Interpolate(updated.AddHours(2), duration, playing: true);

        Assert.AreEqual(TimeSpan.FromSeconds(71), position);
    }

    [TestMethod]
    public void ClampsInterpolatedPositionToDuration()
    {
        var interpolator = new PlaybackPositionInterpolator();
        var updated = new DateTimeOffset(2026, 12, 31, 12, 16, 30, TimeSpan.Zero);
        interpolator.Seed(TimeSpan.FromSeconds(245), updated, updated);

        var duration = TimeSpan.FromSeconds(250);
        var position = interpolator.Interpolate(updated.AddSeconds(5), duration, playing: true);

        Assert.AreEqual(duration, position);
    }

    [TestMethod]
    public void ReanchorOnResumeKeepsPositionAndContinuesFromNow()
    {
        var interpolator = new PlaybackPositionInterpolator();
        var updated = new DateTimeOffset(2026, 12, 31, 12, 16, 30, TimeSpan.Zero);
        interpolator.Seed(TimeSpan.FromSeconds(71), updated, updated);
        var resumed = updated.AddMinutes(3);
        interpolator.Reanchor(resumed);

        var position = interpolator.Interpolate(resumed.AddSeconds(6), TimeSpan.FromSeconds(250), playing: true);

        Assert.AreEqual(TimeSpan.FromSeconds(77), position);
    }
}
