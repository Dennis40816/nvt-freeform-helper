// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.Presentation;

internal static class NotchDisplayText
{
    internal static string BuildToRegularDetailText(string detailText) =>
        detailText == "Undo NF ratio from overlap-area / regular-area sum."
            ? "Area restore ratio from overlap-area / regular-area sum."
            : detailText;

    internal static string BuildToFullReasonText(string reasonText)
    {
        // These prefixes are produced by NotchToFullRuleText; retain the raw rule-code suffix.
        const string switchOff = "Global To Full switch is OFF.";
        const string gated = "To Full disabled by gate.";
        if (reasonText == switchOff || reasonText.StartsWith(switchOff + " (", StringComparison.Ordinal))
        {
            return "Global Expand to empty switch is OFF." + reasonText[switchOff.Length..];
        }

        return reasonText == gated || reasonText.StartsWith(gated + " (", StringComparison.Ordinal)
            ? "Expand to empty disabled by gate." + reasonText[gated.Length..]
            : reasonText;
    }
}
