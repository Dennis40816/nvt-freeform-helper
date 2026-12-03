namespace FreeformHelper.Application.Services;

/// <summary>
/// Adapts legacy inline To Full gate behavior into the same decision contract used by the rule engine.
/// </summary>
public static class NotchToFullRuleDecisionAdapter
{
    /// <summary>Decides To Full for one regular pad, with the rule engine or with the legacy inline gate as the context selects.</summary>
    /// <param name="context">The switches and the facts about the regular pad.</param>
    /// <returns>The decision. The legacy path records at most one trace entry.</returns>
    public static NotchToFullRuleDecision Evaluate(in NotchToFullRuleAdapterContext context)
    {
        if (context.EnableRuleEngine)
        {
            return NotchToFullRuleEngine.Evaluate(
                new NotchToFullRuleContext(
                    EnableToFull: context.EnableToFull,
                    HasSourceArea: context.HasSourceArea,
                    HasEffectiveExpansion: context.HasEffectiveExpansion,
                    HasDirectionalBlocker: context.HasDirectionalBlocker,
                    HasReachableExpansion: context.HasReachableExpansion),
                enableTrace: context.EnableRuleTrace);
        }

        var legacyRuleCode = ResolveLegacyRuleCode(
            context.EnableToFull,
            context.HasSourceArea,
            context.HasEffectiveExpansion,
            context.HasDirectionalBlocker,
            context.HasReachableExpansion);
        var legacyShouldApply = string.Equals(
            legacyRuleCode,
            NotchToFullRuleEngine.RuleExpandClearPath,
            StringComparison.Ordinal) ||
            string.Equals(
                legacyRuleCode,
                NotchToFullRuleEngine.RuleExpandSharedReachable,
            StringComparison.Ordinal);

        return NotchToFullRuleEngine.CreateLegacyDecision(
            legacyRuleCode,
            legacyShouldApply,
            enableTrace: context.EnableRuleTrace);
    }

    private static string ResolveLegacyRuleCode(
        bool enableToFull,
        bool hasSourceArea,
        bool hasEffectiveExpansion,
        bool hasDirectionalBlocker,
        bool hasReachableExpansion)
    {
        if (!enableToFull)
        {
            return NotchToFullRuleEngine.RuleToFullDisabled;
        }

        if (!hasSourceArea)
        {
            return NotchToFullRuleEngine.RuleSourceEmpty;
        }

        if (!hasEffectiveExpansion)
        {
            return NotchToFullRuleEngine.RuleNoExpansionNeeded;
        }

        if (!hasReachableExpansion)
        {
            return hasDirectionalBlocker
                ? NotchToFullRuleEngine.RuleBlockedByNeighbor
                : NotchToFullRuleEngine.RuleNoExpansionNeeded;
        }

        return hasDirectionalBlocker
            ? NotchToFullRuleEngine.RuleExpandSharedReachable
            : NotchToFullRuleEngine.RuleExpandClearPath;
    }
}

/// <summary>The input of one To Full decision, including the choice of evaluation path.</summary>
/// <param name="EnableRuleEngine">True to use <see cref="NotchToFullRuleEngine"/>; false to use the legacy inline gate.</param>
/// <param name="EnableRuleTrace">True to record trace entries in the decision.</param>
/// <param name="EnableToFull">The global To Full switch.</param>
/// <param name="HasSourceArea">True when the CAD overlap in the regular pad exceeds the strict overlap threshold.</param>
/// <param name="HasEffectiveExpansion">True when the regular pad has enough free area left to expand into.</param>
/// <param name="HasDirectionalBlocker">True when other CAD pads block part of the regular pad.</param>
/// <param name="HasReachableExpansion">True when the expansion can reach area beyond the source.</param>
public readonly record struct NotchToFullRuleAdapterContext(
    bool EnableRuleEngine,
    bool EnableRuleTrace,
    bool EnableToFull,
    bool HasSourceArea,
    bool HasEffectiveExpansion,
    bool HasDirectionalBlocker,
    bool HasReachableExpansion);
