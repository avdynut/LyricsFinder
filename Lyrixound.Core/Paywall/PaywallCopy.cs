using System;

namespace Lyrixound.Core.Paywall;

public sealed class PaywallCopy
{
    public string Heading { get; init; }
    public string Subtitle { get; init; }

    public static PaywallCopy For(string source, string presetName = null)
    {
        if (string.Equals(source, PaywallSources.Translation, StringComparison.Ordinal))
        {
            return new PaywallCopy
            {
                Heading = "Read every line in your language",
                Subtitle = "See a translation under each lyric, always or only when you hover."
            };
        }

        if (PaywallSources.IsClickThrough(source))
        {
            return new PaywallCopy
            {
                Heading = "Keep lyrics on screen without getting in the way",
                Subtitle = "Click through the lyrics to use the game or app underneath."
            };
        }

        if (string.Equals(source, PaywallSources.Preset, StringComparison.Ordinal))
        {
            var name = string.IsNullOrWhiteSpace(presetName) ? "Pro" : presetName.Trim();
            return new PaywallCopy
            {
                Heading = $"Unlock the {name} style",
                Subtitle = "Keep this look on every song, along with the other Pro extras."
            };
        }

        return new PaywallCopy
        {
            Heading = "Get more from your lyrics overlay",
            Subtitle = "Add translation, click-through, and extra styles. Finding and showing lyrics stays free."
        };
    }
}
