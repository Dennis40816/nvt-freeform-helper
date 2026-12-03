// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;

namespace FreeformHelper.Application.Services;

/// <summary>How an output row differs between two generations.</summary>
public enum NotchV22DifferenceKind
{
    /// <summary>Both generations have the row, with different values.</summary>
    Changed,
    /// <summary>Only the later generation has the row.</summary>
    Added,
    /// <summary>Only the earlier generation has the row.</summary>
    Removed,
}

/// <summary>Recorded generation steps, declared in the order the comparer checks them.</summary>
public enum NotchV22ExplanationStep
{
    /// <summary>The selected CAD pad or regular pad differs, or one side has no explanation for the source diff.</summary>
    CandidateSelection,
    /// <summary>The regular pads, or their regular, overlap or source areas, differ.</summary>
    Overlap,
    /// <summary>The To Full rule code, applied flag, effective area, reachable area or addition limit differs.</summary>
    ToFullRuleOrArea,
    /// <summary>The targets, their unrounded ratios or strict threshold results, or the combine rule code differ.</summary>
    RatioBeforeRounding,
    /// <summary>The rounded target percents, or the combine percent, To Regular percent or To Full percent before the guard, differ.</summary>
    Rounding,
    /// <summary>The null value, the guard results, or the split into main and continuation rows differ.</summary>
    GuardOrContinuationSplit,
}

/// <summary>Identifies one explained output row.</summary>
/// <param name="IcIndex">Zero-based IC index.</param>
/// <param name="SourceDiffIndex">Zero-based firmware diff index of the source.</param>
/// <param name="Ordinal">Row position within the source diff; zero is the main row.</param>
public sealed record NotchV22RowKey(int IcIndex, int SourceDiffIndex, int Ordinal);

/// <summary>One output row that was added, removed or changed between two generations.</summary>
/// <param name="Key">The row that differs.</param>
/// <param name="Kind">Whether the row was added, removed or changed.</param>
/// <param name="Before">Row values in the earlier generation; <c>null</c> for an added row.</param>
/// <param name="After">Row values in the later generation; <c>null</c> for a removed row.</param>
/// <param name="FirstStep">First recorded step that differs for the source diff; all differing rows of one source diff share it.</param>
/// <param name="RuleCodesBefore">Earlier combine rule code, followed by one <c>IC/diff/reg:code</c> entry per regular pad with a zero-based IC index; empty when the earlier generation has no explanation for the source diff.</param>
/// <param name="RuleCodesAfter">The same list for the later generation.</param>
public sealed record NotchV22RowDifference(
    NotchV22RowKey Key,
    NotchV22DifferenceKind Kind,
    ImmutableArray<int>? Before,
    ImmutableArray<int>? After,
    NotchV22ExplanationStep FirstStep,
    ImmutableArray<string> RuleCodesBefore,
    ImmutableArray<string> RuleCodesAfter);

/// <summary>Compares final payloads; unchanged integers produce no report entry even if diagnostics change.</summary>
public static class NotchV22ExplanationComparer
{
    /// <summary>Lists the output rows whose values differ between two generations.</summary>
    /// <param name="before">Explanations of the earlier generation, at most one per IC and source diff.</param>
    /// <param name="after">Explanations of the later generation, at most one per IC and source diff.</param>
    /// <returns>Differences ordered by IC index, source diff index and row ordinal; empty when all row values match.</returns>
    /// <exception cref="ArgumentNullException">An input is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">One input repeats an IC and source diff.</exception>
    /// <exception cref="InvalidOperationException">Row values differ but no recorded step does.</exception>
    public static ImmutableArray<NotchV22RowDifference> Compare(
        IEnumerable<NotchV22RowExplanation> before, IEnumerable<NotchV22RowExplanation> after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var left = Index(before);
        var right = Index(after);
        var differences = ImmutableArray.CreateBuilder<NotchV22RowDifference>();
        foreach (var sourceKey in left.Keys.Union(right.Keys).OrderBy(static key => key.Ic).ThenBy(static key => key.Diff))
        {
            left.TryGetValue(sourceKey, out var oldSource);
            right.TryGetValue(sourceKey, out var newSource);
            var oldRows = oldSource?.Rows.ToDictionary(static row => row.Ordinal) ?? [];
            var newRows = newSource?.Rows.ToDictionary(static row => row.Ordinal) ?? [];
            foreach (var ordinal in oldRows.Keys.Union(newRows.Keys).Order())
            {
                oldRows.TryGetValue(ordinal, out var oldRow);
                newRows.TryGetValue(ordinal, out var newRow);
                if (oldRow is not null && newRow is not null && oldRow.Values.SequenceEqual(newRow.Values))
                {
                    continue;
                }

                var kind = oldRow is null ? NotchV22DifferenceKind.Added
                    : newRow is null ? NotchV22DifferenceKind.Removed : NotchV22DifferenceKind.Changed;
                differences.Add(new NotchV22RowDifference(new(sourceKey.Ic, sourceKey.Diff, ordinal), kind,
                    oldRow?.Values, newRow?.Values, FindFirstStep(oldSource, newSource),
                    RuleCodes(oldSource), RuleCodes(newSource)));
            }
        }

        return differences.ToImmutable();
    }

    private static Dictionary<(int Ic, int Diff), NotchV22RowExplanation> Index(
        IEnumerable<NotchV22RowExplanation> explanations) =>
        explanations.ToDictionary(static item => (item.IcIndex, item.SourceDiffIndex));

    private static NotchV22ExplanationStep FindFirstStep(NotchV22RowExplanation? before, NotchV22RowExplanation? after)
    {
        if (before is null || after is null || before.SelectedCadPadId != after.SelectedCadPadId ||
            before.SelectedRegularPadId != after.SelectedRegularPadId)
        {
            return NotchV22ExplanationStep.CandidateSelection;
        }

        if (!Overlap(before).SequenceEqual(Overlap(after)))
        {
            return NotchV22ExplanationStep.Overlap;
        }

        if (!ToFull(before).SequenceEqual(ToFull(after)))
        {
            return NotchV22ExplanationStep.ToFullRuleOrArea;
        }

        if (!Ratios(before).SequenceEqual(Ratios(after)) ||
            !string.Equals(before.Combine.RuleCode, after.Combine.RuleCode, StringComparison.Ordinal))
        {
            return NotchV22ExplanationStep.RatioBeforeRounding;
        }

        if (!Rounded(before).SequenceEqual(Rounded(after)) || before.Combine.BeforeGuard != after.Combine.BeforeGuard ||
            before.Combine.ToRegularPercent != after.Combine.ToRegularPercent || before.Combine.ToFullPercent != after.Combine.ToFullPercent)
        {
            return NotchV22ExplanationStep.Rounding;
        }

        if (before.NullValue != after.NullValue || before.Combine.AfterGuard != after.Combine.AfterGuard ||
            before.Combine.ContinuationSubtraction != after.Combine.ContinuationSubtraction ||
            !before.Guard.SequenceEqual(after.Guard) || !SameSplit(before.Rows, after.Rows))
        {
            return NotchV22ExplanationStep.GuardOrContinuationSplit;
        }

        throw new InvalidOperationException("Differing V22 payloads have identical recorded steps; the explanation is incomplete.");
    }

    private static bool SameSplit(ImmutableArray<NotchV22ExplainedRow> before, ImmutableArray<NotchV22ExplainedRow> after) =>
        before.Length == after.Length && before.OrderBy(static row => row.Ordinal).Zip(after.OrderBy(static row => row.Ordinal),
            static (left, right) => left.Ordinal == right.Ordinal && left.Values[6] == right.Values[6] &&
                left.Legs.SequenceEqual(right.Legs)).All(static same => same);

    private static IEnumerable<(int Ic, int Diff, int Id, double Area, double Overlap, double Source)> Overlap(
        NotchV22RowExplanation source) => OrderedRegulars(source).Select(static item =>
        (item.IcIndex, item.DiffIndex, item.RegularPadId, item.RegularArea, item.OverlapArea, item.SourceArea));

    private static IEnumerable<(string Rule, bool Applied, double Effective, double Reachable, NotchV22ToFullLimit Limit)> ToFull(
        NotchV22RowExplanation source) => OrderedRegulars(source).Select(static item =>
        (item.RuleCode, item.ToFullApplied, item.EffectiveArea, item.ReachableArea, item.AdditionLimit));

    private static IEnumerable<(int Ic, int Diff, double Ratio, bool Strict)> Ratios(NotchV22RowExplanation source) =>
        OrderedTargets(source).Select(static item => (item.IcIndex, item.DiffIndex, item.RatioBeforeRounding, item.PassesStrictThreshold));

    private static IEnumerable<(int Ic, int Diff, int Percent)> Rounded(NotchV22RowExplanation source) =>
        OrderedTargets(source).Select(static item => (item.IcIndex, item.DiffIndex, item.RoundedPercent));

    private static IOrderedEnumerable<NotchV22RegularExplanation> OrderedRegulars(NotchV22RowExplanation source) =>
        source.Regulars.OrderBy(static item => item.IcIndex).ThenBy(static item => item.DiffIndex).ThenBy(static item => item.RegularPadId);

    private static IOrderedEnumerable<NotchV22TargetExplanation> OrderedTargets(NotchV22RowExplanation source) =>
        source.Targets.OrderBy(static item => item.IcIndex).ThenBy(static item => item.DiffIndex);

    private static ImmutableArray<string> RuleCodes(NotchV22RowExplanation? source) => source is null ? [] :
        OrderedRegulars(source).Select(static item => $"IC{item.IcIndex}/diff{item.DiffIndex}/reg{item.RegularPadId}:{item.RuleCode}")
            .Prepend(source.Combine.RuleCode).ToImmutableArray();
}
