using System;

namespace Lyrixound.Core.Links;

public static class ProPageUrl
{
    public const string BaseUrl = "https://lyrixound.app/pro";

    public static string For(string medium, string source)
    {
        var content = string.IsNullOrWhiteSpace(source) ? "unknown" : source.Trim();
        var placement = string.IsNullOrWhiteSpace(medium) ? "app" : medium.Trim();
        return BaseUrl
            + "?utm_source=app"
            + "&utm_medium=" + Uri.EscapeDataString(placement)
            + "&utm_campaign=pro"
            + "&utm_content=" + Uri.EscapeDataString(content);
    }
}
