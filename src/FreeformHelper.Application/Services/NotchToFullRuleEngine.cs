namespace FreeformHelper.Application.Services;

/// <summary>
/// Evaluates per-regular To Full gate decisions and optional trace details.
/// </summary>
public sealed class NotchToFullRuleEngine
{
    /// <summary>Rule code: the global To Full switch is off.</summary>
    public const string RuleToFullDisabled = "GATE_TOFULL_DISABLED";
    /// <summary>Rule code: the regular pad is not a boundary pad. The engine and the legacy adapter do not produce it.</summary>
    public const string RuleNonBoundary = "GATE_NOT_BOUNDARY";
    /// <summary>Rule code: the regular pad has no source overlap above the strict threshold.</summary>
    public const string RuleSourceEmpty = "GATE_SOURCE_EMPTY";
    /// <summary>Rule code: no expansion is reachable and other CAD pads block the regular pad.</summary>
    public const string RuleBlockedByNeighbor = "GATE_MULTI_OWNER";
    /// <summary>Rule code: there is no effective or reachable area to add.</summary>
    public const string RuleNoExpansionNeeded = "NO_EXPANSION_NEEDED";
    /// <summary>Rule code: expansion applies and no blocker is present.</summary>
    public const string RuleExpandClearPath = "EXPAND_CLEAR_PATH";
    /// <summary>Rule code: expansion applies to the reachable area although blockers are present.</summary>
    public const string RuleExpandSharedReachable = "EXPAND_SHARED_REACHABLE";
    private static readonly IReadOnlyList<NotchToFullRuleTraceEntry> _emptyTrace = Array.Empty<NotchToFullRuleTraceEntry>();

    /// <summary>
    /// Checks the global switch, source area, effective expansion and reachable expansion in that order.
    /// The first failed check decides. If all pass, the blocker flag selects the expand rule code.
    /// </summary>
    /// <param name="context">The facts about one regular pad.</param>
    /// <param name="enableTrace">True to record one trace entry for each check that ran.</param>
    /// <returns>The decision; its trace is empty when tracing is off.</returns>
    public static NotchToFullRuleDecision Evaluate(in NotchToFullRuleContext context, bool enableTrace)
    {
        List<NotchToFullRuleTraceEntry>? trace = enableTrace ? new List<NotchToFullRuleTraceEntry>(6) : null;

        if (!context.EnableToFull)
        {
            AppendTrace(trace, "switch.enableToFull", passed: false, "global To Full switch is OFF");
            return new NotchToFullRuleDecision(
                RuleCode: RuleToFullDisabled,
                ShouldApplyToFull: false,
                Trace: FreezeTrace(trace));
        }

        AppendTrace(trace, "switch.enableToFull", passed: true, "global To Full switch is ON");

        if (!context.HasSourceArea)
        {
            AppendTrace(trace, "gate.sourceArea", passed: false, "source overlap <= strict threshold");
            return new NotchToFullRuleDecision(
                RuleCode: RuleSourceEmpty,
                ShouldApplyToFull: false,
                Trace: FreezeTrace(trace));
        }

        AppendTrace(trace, "gate.sourceArea", passed: true, "source overlap > strict threshold");

        if (!context.HasEffectiveExpansion)
        {
            AppendTrace(trace, "gate.effectiveExpansion", passed: false, "source already near full regular");
            return new NotchToFullRuleDecision(
                RuleCode: RuleNoExpansionNeeded,
                ShouldApplyToFull: false,
                Trace: FreezeTrace(trace));
        }

        AppendTrace(trace, "gate.effectiveExpansion", passed: true, "expansion area exists");

        if (!context.HasReachableExpansion)
        {
            if (context.HasDirectionalBlocker)
            {
                AppendTrace(trace, "gate.reachableExpansion", passed: false, "blocked by neighboring owners");
                return new NotchToFullRuleDecision(
                    RuleCode: RuleBlockedByNeighbor,
                    ShouldApplyToFull: false,
                    Trace: FreezeTrace(trace));
            }

            AppendTrace(trace, "gate.reachableExpansion", passed: false, "no reachable expansion delta");
            return new NotchToFullRuleDecision(
                RuleCode: RuleNoExpansionNeeded,
                ShouldApplyToFull: false,
                Trace: FreezeTrace(trace));
        }

        if (context.HasDirectionalBlocker)
        {
            AppendTrace(trace, "gate.reachableExpansion", passed: true, "shared regular has connected safe fill");
            return new NotchToFullRuleDecision(
                RuleCode: RuleExpandSharedReachable,
                ShouldApplyToFull: true,
                Trace: FreezeTrace(trace));
        }

        AppendTrace(trace, "gate.reachableExpansion", passed: true, "clear path to expand");
        return new NotchToFullRuleDecision(
            RuleCode: RuleExpandClearPath,
            ShouldApplyToFull: true,
            Trace: FreezeTrace(trace));
    }

    /// <summary>Wraps a result of the legacy inline gate in a decision. The inputs are not validated.</summary>
    /// <param name="ruleCode">Rule code chosen by the legacy gate.</param>
    /// <param name="shouldApplyToFull">Whether the legacy gate applies To Full.</param>
    /// <param name="enableTrace">True to record a single trace entry that names the rule code.</param>
    /// <returns>The decision; its trace is empty when tracing is off.</returns>
    public static NotchToFullRuleDecision CreateLegacyDecision(
        string ruleCode,
        bool shouldApplyToFull,
        bool enableTrace)
    {
        List<NotchToFullRuleTraceEntry>? trace = enableTrace ? new List<NotchToFullRuleTraceEntry>(1) : null;
        AppendTrace(
            trace,
            rule: "legacy.inlineGate",
            passed: shouldApplyToFull,
            detail: $"legacy gate resolved as {ruleCode}");
        return new NotchToFullRuleDecision(
            RuleCode: ruleCode,
            ShouldApplyToFull: shouldApplyToFull,
            Trace: FreezeTrace(trace));
    }

    private static void AppendTrace(
        List<NotchToFullRuleTraceEntry>? trace,
        string rule,
        bool passed,
        string detail)
    {
        if (trace is null)
        {
            return;
        }

        trace.Add(new NotchToFullRuleTraceEntry(rule, passed, detail));
    }

    private static IReadOnlyList<NotchToFullRuleTraceEntry> FreezeTrace(List<NotchToFullRuleTraceEntry>? trace)
    {
        return trace is null ? _emptyTrace : trace;
    }
}

/// <summary>The facts the rule engine needs to decide To Full for one regular pad.</summary>
/// <param name="EnableToFull">The global To Full switch.</param>
/// <param name="HasSourceArea">True when the CAD overlap in the regular pad exceeds the strict overlap threshold.</param>
/// <param name="HasEffectiveExpansion">True when the regular pad has enough free area left to expand into.</param>
/// <param name="HasDirectionalBlocker">True when other CAD pads block part of the regular pad.</param>
/// <param name="HasReachableExpansion">True when the expansion can reach area beyond the source.</param>
public readonly record struct NotchToFullRuleContext(
    bool EnableToFull,
    bool HasSourceArea,
    bool HasEffectiveExpansion,
    bool HasDirectionalBlocker,
    bool HasReachableExpansion);

/// <summary>One recorded check of a To Full decision.</summary>
/// <param name="Rule">Name of the check, such as <c>gate.sourceArea</c>. This is not a decision rule code.</param>
/// <param name="Passed">The outcome of the check. For a legacy entry, whether To Full applies.</param>
/// <param name="Detail">Short English explanation of the outcome.</param>
public sealed record NotchToFullRuleTraceEntry(
    string Rule,
    bool Passed,
    string Detail);

/// <summary>The To Full decision for one regular pad.</summary>
/// <param name="RuleCode">Code of the rule that decided, such as one of the constants of <see cref="NotchToFullRuleEngine"/>.</param>
/// <param name="ShouldApplyToFull">True when To Full applies to the regular pad.</param>
/// <param name="Trace">The recorded checks in evaluation order; empty when tracing is off.</param>
public sealed record NotchToFullRuleDecision(
    string RuleCode,
    bool ShouldApplyToFull,
    IReadOnlyList<NotchToFullRuleTraceEntry> Trace);
