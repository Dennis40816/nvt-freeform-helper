namespace FreeformHelper.Application.Services;

/// <summary>
/// Provides user-facing text for To Full rule codes.
/// </summary>
public static class NotchToFullRuleText
{
    /// <summary>Returns the English reason for a rule code. The code is trimmed and matched ignoring letter case.</summary>
    /// <param name="ruleCode">The rule code. Null, blank or unknown codes use a fallback text chosen from the two flags.</param>
    /// <param name="isToFullApplied">Whether To Full was applied. Used only by the fallback.</param>
    /// <param name="isBoundaryRegular">Whether the regular pad is a boundary pad. Used only by the fallback when To Full was not applied.</param>
    /// <returns>One sentence without the rule code.</returns>
    public static string ResolveReasonText(
        string? ruleCode,
        bool isToFullApplied,
        bool isBoundaryRegular)
    {
        var normalized = ruleCode?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return ResolveFallback(isToFullApplied, isBoundaryRegular);
        }

        if (string.Equals(normalized, NotchToFullRuleEngine.RuleToFullDisabled, StringComparison.OrdinalIgnoreCase))
        {
            return "Global To Full switch is OFF.";
        }

        if (string.Equals(normalized, NotchToFullRuleEngine.RuleNonBoundary, StringComparison.OrdinalIgnoreCase))
        {
            return "Regular pad is not boundary.";
        }

        if (string.Equals(normalized, NotchToFullRuleEngine.RuleSourceEmpty, StringComparison.OrdinalIgnoreCase))
        {
            return "No valid source overlap in this regular pad.";
        }

        if (string.Equals(normalized, NotchToFullRuleEngine.RuleBlockedByNeighbor, StringComparison.OrdinalIgnoreCase))
        {
            return "Expansion blocked by neighboring CAD owners.";
        }

        if (string.Equals(normalized, NotchToFullRuleEngine.RuleExpandSharedReachable, StringComparison.OrdinalIgnoreCase))
        {
            return "Expansion applied on connected safe-fill path.";
        }

        if (string.Equals(normalized, NotchToFullRuleEngine.RuleNoExpansionNeeded, StringComparison.OrdinalIgnoreCase))
        {
            return "No effective expansion area remains.";
        }

        if (string.Equals(normalized, NotchToFullRuleEngine.RuleExpandClearPath, StringComparison.OrdinalIgnoreCase))
        {
            return "Expansion applied on clear path.";
        }

        // Compatibility with older diagnostics payloads.
        if (string.Equals(normalized, "EXPAND_PARTIAL_WITH_BLOCKERS", StringComparison.OrdinalIgnoreCase))
        {
            return "Expansion applied, but limited by neighboring CAD blockers.";
        }

        return ResolveFallback(isToFullApplied, isBoundaryRegular);
    }

    /// <summary>Returns the text of <see cref="ResolveReasonText"/> followed by the trimmed rule code in parentheses.</summary>
    /// <param name="ruleCode">The rule code. When null or blank, no parentheses are added.</param>
    /// <param name="isToFullApplied">Whether To Full was applied. Used only by the fallback.</param>
    /// <param name="isBoundaryRegular">Whether the regular pad is a boundary pad. Used only by the fallback.</param>
    /// <returns>The reason text for display.</returns>
    public static string BuildReasonWithCode(
        string? ruleCode,
        bool isToFullApplied,
        bool isBoundaryRegular)
    {
        var text = ResolveReasonText(ruleCode, isToFullApplied, isBoundaryRegular);
        if (string.IsNullOrWhiteSpace(ruleCode))
        {
            return text;
        }

        return $"{text} ({ruleCode.Trim()})";
    }

    private static string ResolveFallback(bool isToFullApplied, bool isBoundaryRegular)
    {
        if (isToFullApplied)
        {
            return "Expansion applied.";
        }

        if (!isBoundaryRegular)
        {
            return "Regular pad is not boundary.";
        }

        return "To Full disabled by gate.";
    }
}
