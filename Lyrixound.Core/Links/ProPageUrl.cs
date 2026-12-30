using Lyrixound.Core.Paywall;
using System;

namespace Lyrixound.Core.Links;

public static class ProPageUrl
{
    public const string BaseUrl = "https://lyrixound.app/pro";

    public static string For(string medium, string source)
    {
        var content = string.IsNullOrWhiteSpace(source) ? "unknown" : source.Trim();
        var placement = string.IsNullOrWhiteSpace(medium) ? "app" : medium.Trim();
        var url = BaseUrl
            + "?utm_source=app"
            + "&utm_medium=" + Uri.EscapeDataString(placement)
            + "&utm_campaign=pro"
            + "&utm_content=" + Uri.EscapeDataString(content);

        var anchor = AnchorFor(content);
        return string.IsNullOrEmpty(anchor) ? url : url + "#" + anchor;
    }

    public static string AnchorFor(string source)
    {
        if (string.Equals(source, PaywallSources.Translation, StringComparison.Ordinal))
            return "translation";

        if (PaywallSources.IsClickThrough(source))
            return "click-through";

        if (string.Equals(source, PaywallSources.Preset, StringComparison.Ordinal))
            return "styles";

        return null;
    }
}
