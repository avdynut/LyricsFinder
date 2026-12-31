using Lyrixound.Configuration;
using Lyrixound.Core.Analytics;
using Lyrixound.Core.Rating;
using System;
using System.Linq;

namespace Lyrixound.Services;

public class FunnelAnalytics
{
    private readonly Settings _settings;
    private readonly GaMeasurementClient _ga;

    public FunnelAnalytics(Settings settings, GaMeasurementClient ga)
    {
        _settings = settings;
        _ga = ga;
    }

    public void TrackStartup()
    {
        if (_settings.FirstLaunchUtc == null)
        {
            var existingInstall = _settings.LaunchCount > 0;
            _settings.FirstLaunchUtc = DateTime.UtcNow;
            if (existingInstall)
                _settings.FirstLyricsShown = true;
            _settings.Save();
            if (!existingInstall)
                Track(AnalyticsEventMapper.FirstRun());
        }

        Track(AnalyticsEventMapper.AppStart());
    }

    public void OnLyricsVisible()
    {
        var days = RatingPromptPolicy.RecordLyricDay(_settings.LyricsShownDates, DateTime.Now);
        _settings.LyricsShownDates = days.ToList();

        if (!_settings.FirstLyricsShown)
        {
            _settings.FirstLyricsShown = true;
            var started = _settings.FirstLaunchUtc ?? DateTime.UtcNow;
            var seconds = (int)Math.Max(0, (DateTime.UtcNow - started).TotalSeconds);
            Track(AnalyticsEventMapper.FirstLyricsShown(seconds));
        }

        _settings.Save();
    }

    private void Track(AnalyticsEvent mapped) => _ga.Track(mapped.Name, mapped.Parameters);
}
