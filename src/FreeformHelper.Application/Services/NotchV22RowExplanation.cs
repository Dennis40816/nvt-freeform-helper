// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using FreeformHelper.Domain.Geometry;

namespace FreeformHelper.Application.Services;

/// <summary>Immutable evidence from one CadAllocation generation, grouped by IC/source diff.</summary>
public sealed record NotchV22RowExplanation(
    int IcIndex,
    int SourceDiffIndex,
    int SelectedCadPadId,
    int SelectedRegularPadId,
    int NullValue,
    ImmutableArray<NotchV22CandidateExplanation> Candidates,
    ImmutableArray<NotchV22RegularExplanation> Regulars,
    ImmutableArray<NotchV22TargetExplanation> Targets,
    NotchV22CombineExplanation Combine,
    ImmutableArray<NotchV22GuardExplanation> Guard,
    ImmutableArray<NotchV22ExplainedRow> Rows)
{
    /// <summary>To Full polygons of the selected candidate. Empty unless the selected CAD pad is the one the collector was created to preview.</summary>
    public ImmutableArray<Polygon2> PreviewPolygons { get; init; } = [];
}

/// <summary>Selection order: first five keys descending, then CAD ID ascending; ties retain input order.</summary>
public sealed record NotchV22CandidateExplanation(
    int CadPadId,
    int RegularPadId,
    bool HasToFullInfluence,
    bool HasLegs,
    bool IsAnchorMatchedCad,
    double SourceAreaScore,
    int CombinePercent,
    double MaxAllocationRatio);

/// <summary>What kept the To Full addition of one regular pad short of filling that pad.</summary>
public enum NotchV22ToFullLimit
{
    /// <summary>No limit to report: To Full was not applied, nothing beyond the overlap was reachable, or the addition filled the regular pad.</summary>
    None,
    /// <summary>The effective area is smaller than the reachable area: the boundary virtual area cap cut the addition.</summary>
    VirtualAreaCap,
    /// <summary>The addition was not capped, but the reachable area is smaller than the regular pad.</summary>
    ReachableFreeArea,
}

/// <summary>Evidence for one regular pad that the CAD pad overlaps. Areas are in squared geometry coordinate units.</summary>
/// <param name="RegularPadId">ID of the regular pad.</param>
/// <param name="IcIndex">Zero-based IC index of the regular pad.</param>
/// <param name="DiffIndex">Zero-based firmware diff index of the regular pad within its IC.</param>
/// <param name="RegularArea">Area of the regular pad.</param>
/// <param name="OverlapArea">Area of the CAD pad inside the regular pad.</param>
/// <param name="SourceArea">Source area from the coverage calculation; zero when the overlap does not exceed the strict overlap threshold.</param>
/// <param name="EffectiveArea">Stage 3 effective area: the reachable area after the boundary virtual area cap, when that cap applies.</param>
/// <param name="ReachableArea">With To Full applied, the larger of the overlap area and the reachable area; otherwise the overlap area.</param>
/// <param name="IsBoundaryRegular">Whether the regular pad has source area and is a boundary regular pad. Diagnostic only; it does not gate To Full.</param>
/// <param name="RuleCode">Code of the To Full rule decision for this regular pad.</param>
/// <param name="ToFullApplied">Whether To Full was applied to this regular pad.</param>
/// <param name="AdditionLimit">What limited the To Full addition.</param>
public sealed record NotchV22RegularExplanation(
    int RegularPadId,
    int IcIndex,
    int DiffIndex,
    double RegularArea,
    double OverlapArea,
    double SourceArea,
    double EffectiveArea,
    double ReachableArea,
    bool IsBoundaryRegular,
    string RuleCode,
    bool ToFullApplied,
    NotchV22ToFullLimit AdditionLimit);

/// <summary>What happened to one target diff of the selected candidate.</summary>
public enum NotchV22TargetDisposition
{
    /// <summary>The target was emitted as an output leg.</summary>
    Emitted,
    /// <summary>The target is the anchor (source) diff itself, so it is not sent out as a leg.</summary>
    RetainedAnchor,
    /// <summary>The target was not emitted and its rounded percent is zero.</summary>
    RoundedToZero,
    /// <summary>The target was not emitted although its rounded percent is not zero; it did not pass the strict area threshold.</summary>
    BelowStrictThreshold,
    /// <summary>The allocation emitted the target, but no final output row has a leg to it after the target coverage guard.</summary>
    GuardRoundedToZero,
}

/// <summary>Evidence for one target diff of the selected candidate.</summary>
/// <param name="IcIndex">Zero-based IC index of the target.</param>
/// <param name="DiffIndex">Zero-based firmware diff index of the target within its IC.</param>
/// <param name="RatioBeforeRounding">Allocation ratio as a fraction, where 1.0 is 100%.</param>
/// <param name="RoundedPercent">The ratio as a whole percent.</param>
/// <param name="PassesStrictThreshold">Whether the weighted area of the target exceeds the strict area threshold.</param>
/// <param name="ToFullAppliedRegularCount">Number of regular pad entries of this target that had To Full applied.</param>
/// <param name="Disposition">What happened to the target.</param>
public sealed record NotchV22TargetExplanation(
    int IcIndex,
    int DiffIndex,
    double RatioBeforeRounding,
    int RoundedPercent,
    bool PassesStrictThreshold,
    int ToFullAppliedRegularCount,
    NotchV22TargetDisposition Disposition);

/// <summary>One transfer from the source diff to a target diff on the same IC.</summary>
/// <param name="TargetDiffIndex">Zero-based firmware diff index that receives the transfer.</param>
/// <param name="Percent">Signed whole percent of the transfer.</param>
public sealed record NotchV22ExplanationLeg(int TargetDiffIndex, int Percent);

/// <summary>Combine percent of the selected candidate before and after the target coverage guard. All percents are whole numbers.</summary>
/// <param name="RuleCode">Name of the compensation model used by the generation.</param>
/// <param name="ToRegularPercent">To Regular ratio as a percent; 100 when To Regular is disabled.</param>
/// <param name="ToFullPercent">To Full ratio as a percent; 100 when To Full is disabled.</param>
/// <param name="BeforeGuard">Total combine percent of the candidate before the guard, limited to 0..255.</param>
/// <param name="RetainedBeforeGuard"><paramref name="BeforeGuard"/> minus the sum of the positive legs.</param>
/// <param name="LegsBeforeGuard">Legs of the candidate before the guard.</param>
/// <param name="AfterGuard">Total combine percent used to build the output rows, before continuation legs are subtracted.</param>
/// <param name="ContinuationSubtraction">Signed sum of the leg percents placed in continuation rows, which is subtracted from the main row total; zero without continuation rows.</param>
public sealed record NotchV22CombineExplanation(
    string RuleCode,
    int ToRegularPercent,
    int ToFullPercent,
    int BeforeGuard,
    int RetainedBeforeGuard,
    ImmutableArray<NotchV22ExplanationLeg> LegsBeforeGuard,
    int AfterGuard,
    int ContinuationSubtraction);

/// <summary>Guard rounding uses floor of the scaled magnitude, including retained anchor coverage.</summary>
public sealed record NotchV22GuardExplanation(
    int TargetDiffIndex,
    bool IsRetainedAnchor,
    int BeforePercent,
    double Scale,
    int AfterPercent);

/// <summary>Ordinal zero is MAIN (also for no-target rows); subsequent ordinals identify CONT rows.</summary>
public sealed record NotchV22ExplainedRow(int Ordinal, ImmutableArray<int> Values,
    ImmutableArray<NotchV22ExplanationLeg> Legs);
