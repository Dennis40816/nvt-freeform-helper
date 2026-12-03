using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Builds Stage3-based target diff allocation summary for one CAD pad.
/// </summary>
public sealed class NotchV22TargetAllocationService
{
    private const double AreaEpsilon = 1e-12;

    /// <summary>Groups the regular pad diagnostics by IC and diff index and computes the ratio of each target.</summary>
    /// <param name="cadPad">CAD pad that the compensation was computed for.</param>
    /// <param name="compensation">Compensation result of that CAD pad.</param>
    /// <param name="strictOverlapRatio">Strict overlap threshold as a fraction; it is normalized with <see cref="NotchV22CompensationService.NormalizeStrictOverlapRatio"/>.</param>
    /// <param name="anchorIcIndex">Zero-based IC index that targets are limited to; <c>null</c> keeps the targets of all ICs.</param>
    /// <param name="anchorDiffIndex">Zero-based diff index of the anchor (source) target; <c>null</c> marks no anchor. Emitted targets are listed only when both anchor values are given.</param>
    /// <param name="areaMode">How target areas and ratios are weighted.</param>
    /// <returns>The targets with their ratios, and the coverage projection.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="cadPad"/> or <paramref name="compensation"/> is <c>null</c>.</exception>
    public static NotchV22TargetAllocationSummary Build(
        CadPad cadPad,
        NotchV22CompensationResult compensation,
        double strictOverlapRatio,
        int? anchorIcIndex = null,
        int? anchorDiffIndex = null,
        NotchV22TargetAllocationAreaMode areaMode = NotchV22TargetAllocationAreaMode.SourceAreaDominant)
    {
        ArgumentNullException.ThrowIfNull(cadPad);
        ArgumentNullException.ThrowIfNull(compensation);

        var normalizedStrictRatio = NotchV22CompensationService.NormalizeStrictOverlapRatio(strictOverlapRatio);
        var cadArea = Math.Max(cadPad.Area, AreaEpsilon);
        var stage3Area = Math.Max(cadArea, compensation.Stage3Area);
        var groupedTargets = BuildGroupedTargets(compensation, anchorIcIndex, areaMode);

        var allocationBasisArea = Math.Max(
            AreaEpsilon,
            groupedTargets.Sum(target => target.BaseWeightArea));
        var strictAreaThreshold = Math.Max(AreaEpsilon, allocationBasisArea * normalizedStrictRatio);

        var targets = groupedTargets
            .Select(target =>
            {
                var ratio = areaMode is NotchV22TargetAllocationAreaMode.TargetRegularSourceCoverage or NotchV22TargetAllocationAreaMode.TargetRegularStage3Coverage
                    ? target.CoverageRatio
                    : target.BaseWeightArea / allocationBasisArea;
                var isAnchorDiff = anchorDiffIndex.HasValue &&
                                   target.DiffIndex == anchorDiffIndex.Value &&
                                   (!anchorIcIndex.HasValue || target.IcIndex == anchorIcIndex.Value);
                return new NotchV22TargetAllocation(
                    IcIndex: target.IcIndex,
                    DiffIndex: target.DiffIndex,
                    EffectiveArea: target.BaseWeightArea,
                    Ratio: ratio,
                    RatioPercentRounded: (int)Math.Round(ratio * 100.0),
                    PassesStrictThreshold: target.BaseWeightArea > strictAreaThreshold,
                    IsAnchorDiff: isAnchorDiff,
                    ToFullAppliedRegularCount: target.ToFullAppliedRegularCount,
                    RegularCount: target.RegularCount,
                    RegularAreas: target.RegularAreas,
                    RegularPadIds: target.RegularPadIds);
            })
            .OrderByDescending(target => Math.Abs(target.Ratio))
            .ThenBy(target => target.IcIndex)
            .ThenBy(target => target.DiffIndex)
            .ToList();
        var targetCoverageProjection = NotchV22TargetAllocationPolicy.ProjectTargetCoverage(
            targets,
            anchorIcIndex,
            anchorDiffIndex,
            areaMode,
            compensation.CombinedRatio);

        return new NotchV22TargetAllocationSummary(
            CadArea: cadArea,
            Stage3Area: stage3Area,
            StrictOverlapRatio: normalizedStrictRatio,
            StrictAreaThreshold: strictAreaThreshold,
            Targets: targets,
            TargetCoverageProjection: targetCoverageProjection);
    }

    private static List<(
        int IcIndex,
        int DiffIndex,
        double BaseWeightArea,
        double CoverageRatio,
        int ToFullAppliedRegularCount,
        int RegularCount,
        NotchV22TargetRegularArea[] RegularAreas,
        int[] RegularPadIds)> BuildGroupedTargets(
        NotchV22CompensationResult compensation,
        int? anchorIcIndex,
        NotchV22TargetAllocationAreaMode areaMode)
    {
        return compensation.RegularDebugInfos
            .Select(info =>
            {
                var sourceArea = Math.Max(0.0, info.SourceArea);
                var baseWeightArea = GetBaseWeightArea(info, sourceArea, areaMode);
                var regularArea = Math.Max(info.RegularArea, AreaEpsilon);
                return new
                {
                    info.IcIndex,
                    info.DiffIndex,
                    info.RegularPadId,
                    info.IsToFullApplied,
                    BaseWeightArea = baseWeightArea,
                    CoverageRatio = areaMode is NotchV22TargetAllocationAreaMode.TargetRegularSourceCoverage or NotchV22TargetAllocationAreaMode.TargetRegularStage3Coverage
                        ? baseWeightArea / regularArea
                        : 0.0
                };
            })
            .Where(item => item.BaseWeightArea > AreaEpsilon)
            .GroupBy(item => (item.IcIndex, item.DiffIndex))
            .Select(group =>
            {
                return (
                    group.Key.IcIndex,
                    group.Key.DiffIndex,
                    BaseWeightArea: group.Sum(item => item.BaseWeightArea),
                    CoverageRatio: group.Sum(item => item.CoverageRatio),
                    ToFullAppliedRegularCount: group.Count(item => item.IsToFullApplied),
                    RegularCount: group.Count(),
                    RegularAreas: group
                        .GroupBy(item => item.RegularPadId)
                        .Select(regularGroup => new NotchV22TargetRegularArea(
                            RegularPadId: regularGroup.Key,
                            EffectiveArea: regularGroup.Sum(item => item.BaseWeightArea)))
                        .OrderBy(area => area.RegularPadId)
                        .ToArray(),
                    RegularPadIds: group
                        .Select(item => item.RegularPadId)
                        .Distinct()
                        .OrderBy(id => id)
                        .ToArray());
            })
            .Where(target => !anchorIcIndex.HasValue || target.IcIndex == anchorIcIndex.Value)
            .ToList();
    }

    private static double GetBaseWeightArea(
        NotchV22RegularDebugInfo info,
        double sourceArea,
        NotchV22TargetAllocationAreaMode areaMode)
    {
        return areaMode is NotchV22TargetAllocationAreaMode.Stage3EffectiveArea or
                           NotchV22TargetAllocationAreaMode.TargetRegularStage3Coverage
                          && info.IsToFullApplied
            ? Math.Max(sourceArea, info.Stage3EffectiveArea)
            : sourceArea;
    }
}

/// <summary>Target allocation of one CAD pad. Areas are in squared geometry coordinate units.</summary>
/// <param name="CadArea">Area of the CAD pad, raised to a tiny positive minimum.</param>
/// <param name="Stage3Area">Stage 3 area of the compensation result, never less than <paramref name="CadArea"/>.</param>
/// <param name="StrictOverlapRatio">Normalized strict overlap ratio, 0..1.</param>
/// <param name="StrictAreaThreshold">Area that a target must exceed to pass: the total weighted target area times the strict ratio, with a tiny positive minimum.</param>
/// <param name="Targets">All targets, ordered by descending ratio magnitude, then IC index and diff index.</param>
/// <param name="TargetCoverageProjection">Emitted targets and combined ratio derived from <paramref name="Targets"/>.</param>
public sealed record NotchV22TargetAllocationSummary(
    double CadArea,
    double Stage3Area,
    double StrictOverlapRatio,
    double StrictAreaThreshold,
    IReadOnlyList<NotchV22TargetAllocation> Targets,
    NotchV22TargetCoverageProjection TargetCoverageProjection);

/// <summary>The targets to emit and the combined ratio to show.</summary>
/// <param name="EmittedTargets">Non-anchor targets on the anchor IC that have a non-zero rounded percent and either pass the strict threshold or have To Full applied. Empty when the anchor IC or source diff is unknown.</param>
/// <param name="RawCombinedPercent">In the target-regular coverage modes with a known anchor, the anchor percent plus the positive emitted percents, without an upper limit; otherwise <c>null</c>.</param>
/// <param name="DisplayCombinedRatio">Combined ratio as a fraction: <paramref name="RawCombinedPercent"/> divided by 100 when present, else the sum of the positive target ratios, or the fallback ratio when there are no targets.</param>
/// <param name="HasCombinedOverflowRisk">Whether the combined percent exceeds 255.</param>
public sealed record NotchV22TargetCoverageProjection(
    IReadOnlyList<NotchV22TargetAllocation> EmittedTargets,
    int? RawCombinedPercent,
    double DisplayCombinedRatio,
    bool HasCombinedOverflowRisk)
{
    /// <summary>Whether <see cref="EmittedTargets"/> states which targets are emitted; <c>false</c> when the projection had no anchor IC or source diff.</summary>
    public bool HasEmittedTargetMembership { get; init; } = true;
}

/// <summary>Allocation of one CAD pad to one target diff.</summary>
/// <param name="IcIndex">Zero-based IC index of the target.</param>
/// <param name="DiffIndex">Zero-based firmware diff index of the target within its IC.</param>
/// <param name="EffectiveArea">Weighted area of the target: source area, or Stage 3 effective area where the area mode uses it.</param>
/// <param name="Ratio">Fraction, where 1.0 is 100%. In the target-regular coverage modes, the sum of weighted area over regular pad area; otherwise the share of the total weighted area.</param>
/// <param name="RatioPercentRounded"><paramref name="Ratio"/> as a whole percent.</param>
/// <param name="PassesStrictThreshold">Whether <paramref name="EffectiveArea"/> exceeds the strict area threshold.</param>
/// <param name="IsAnchorDiff">Whether this is the anchor diff (and the anchor IC, when one was given).</param>
/// <param name="ToFullAppliedRegularCount">Number of regular pad entries of this target that had To Full applied.</param>
/// <param name="RegularCount">Number of regular pad entries grouped into this target.</param>
/// <param name="RegularAreas">Weighted area per regular pad, ordered by regular pad ID.</param>
/// <param name="RegularPadIds">Distinct regular pad IDs of the target, in ascending order.</param>
public sealed record NotchV22TargetAllocation(
    int IcIndex,
    int DiffIndex,
    double EffectiveArea,
    double Ratio,
    int RatioPercentRounded,
    bool PassesStrictThreshold,
    bool IsAnchorDiff,
    int ToFullAppliedRegularCount,
    int RegularCount,
    IReadOnlyList<NotchV22TargetRegularArea> RegularAreas,
    IReadOnlyList<int> RegularPadIds);

/// <summary>The part of a target area that comes from one regular pad.</summary>
/// <param name="RegularPadId">ID of the regular pad.</param>
/// <param name="EffectiveArea">Weighted area from this regular pad, in squared geometry coordinate units.</param>
public sealed record NotchV22TargetRegularArea(
    int RegularPadId,
    double EffectiveArea);

/// <summary>How target areas are weighted and turned into ratios.</summary>
public enum NotchV22TargetAllocationAreaMode
{
    /// <summary>Weights by source area; a ratio is the share of the total weighted area.</summary>
    SourceAreaDominant = 0,
    /// <summary>Like <see cref="SourceAreaDominant"/>, but a regular pad with To Full applied weighs the larger of its source and Stage 3 effective areas.</summary>
    Stage3EffectiveArea = 1,
    /// <summary>Weights by source area; a ratio is the coverage of the target regular pads.</summary>
    TargetRegularSourceCoverage = 2,
    /// <summary>Like <see cref="TargetRegularSourceCoverage"/>, but a regular pad with To Full applied weighs the larger of its source and Stage 3 effective areas.</summary>
    TargetRegularStage3Coverage = 3,
}

/// <summary>Rules that depend on the target allocation area mode or the compensation model.</summary>
public static class NotchV22TargetAllocationPolicy
{
    /// <summary>Selects the emitted targets and computes the combined ratio.</summary>
    /// <param name="targets">Targets of one CAD pad.</param>
    /// <param name="anchorIcIndex">Zero-based anchor IC index; <c>null</c> emits no targets.</param>
    /// <param name="sourceDiffIndex">Zero-based source diff index; <c>null</c> emits no targets.</param>
    /// <param name="areaMode">Area mode that the targets were built with.</param>
    /// <param name="fallbackCombinedRatio">Ratio shown when <paramref name="targets"/> is empty and no raw combined percent is computed.</param>
    /// <returns>The coverage projection.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="targets"/> is <c>null</c>.</exception>
    public static NotchV22TargetCoverageProjection ProjectTargetCoverage(
        IReadOnlyList<NotchV22TargetAllocation> targets,
        int? anchorIcIndex,
        int? sourceDiffIndex,
        NotchV22TargetAllocationAreaMode areaMode,
        double fallbackCombinedRatio)
    {
        ArgumentNullException.ThrowIfNull(targets);
        if (!anchorIcIndex.HasValue || !sourceDiffIndex.HasValue)
        {
            return ProjectCompatibilityDisplay(targets, [], fallbackCombinedRatio) with
            {
                HasEmittedTargetMembership = false,
            };
        }

        var anchorIc = anchorIcIndex.Value;
        var sourceDiff = sourceDiffIndex.Value;
        var emittedTargets = targets
            .Where(target => target.IcIndex == anchorIc)
            .Where(target => !target.IsAnchorDiff && target.DiffIndex != sourceDiff)
            .Where(target => target.PassesStrictThreshold || target.ToFullAppliedRegularCount > 0)
            .Where(target => target.RatioPercentRounded != 0)
            .ToArray();
        if (areaMode is not (NotchV22TargetAllocationAreaMode.TargetRegularSourceCoverage or
            NotchV22TargetAllocationAreaMode.TargetRegularStage3Coverage))
        {
            return ProjectCompatibilityDisplay(targets, emittedTargets, fallbackCombinedRatio);
        }

        var anchorPercent = targets
            .Where(target => target.IcIndex == anchorIc)
            .Where(target => target.IsAnchorDiff || target.DiffIndex == sourceDiff)
            .Select(static target => Math.Max(0, target.RatioPercentRounded))
            .DefaultIfEmpty(0)
            .Max();
        var rawCombinedPercent = anchorPercent +
                                 emittedTargets.Sum(static target => Math.Max(0, target.RatioPercentRounded));

        return new NotchV22TargetCoverageProjection(
            emittedTargets,
            rawCombinedPercent,
            rawCombinedPercent / 100.0,
            HasCombinedOverflowRisk(rawCombinedPercent));
    }

    internal static bool HasCombinedOverflowRisk(double rawCombinedPercent) =>
        rawCombinedPercent > byte.MaxValue;

    private static NotchV22TargetCoverageProjection ProjectCompatibilityDisplay(
        IReadOnlyList<NotchV22TargetAllocation> targets,
        IReadOnlyList<NotchV22TargetAllocation> emittedTargets,
        double fallbackCombinedRatio)
    {
        var displayCombinedRatio = targets.Count > 0
            ? targets.Sum(static target => Math.Max(0.0, target.Ratio))
            : fallbackCombinedRatio;
        return new NotchV22TargetCoverageProjection(
            emittedTargets,
            RawCombinedPercent: null,
            displayCombinedRatio,
            HasCombinedOverflowRisk(displayCombinedRatio * 100.0));
    }

    /// <summary>Gets the area mode of a compensation model.</summary>
    /// <param name="model">Compensation model.</param>
    /// <returns>Stage 3 coverage for the current gain model, source coverage for the conservative model, and source area dominant for any other value.</returns>
    public static NotchV22TargetAllocationAreaMode ResolveAreaMode(NotchCompensationModel model)
    {
        return model switch
        {
            NotchCompensationModel.CurrentGain => NotchV22TargetAllocationAreaMode.TargetRegularStage3Coverage,
            NotchCompensationModel.ConservativeNoGain => NotchV22TargetAllocationAreaMode.TargetRegularSourceCoverage,
            _ => NotchV22TargetAllocationAreaMode.SourceAreaDominant,
        };
    }

    /// <summary>Tells whether a model computes target ratios as coverage of the target regular pads.</summary>
    /// <param name="model">Compensation model.</param>
    /// <returns><c>true</c> for the current gain and conservative models.</returns>
    public static bool UsesTargetRegularCoverage(NotchCompensationModel model)
    {
        return model is NotchCompensationModel.CurrentGain or NotchCompensationModel.ConservativeNoGain;
    }

    /// <summary>Gets a short English description of the target allocation rule of a model.</summary>
    /// <param name="model">Compensation model.</param>
    /// <returns>The description.</returns>
    public static string DescribeRule(NotchCompensationModel model)
    {
        return model switch
        {
            NotchCompensationModel.CurrentGain => "Target-regular coverage; legs use stage3/regular-area coverage, not source-wide R share.",
            NotchCompensationModel.ConservativeNoGain => "Target-regular coverage; legs use overlap/regular-area coverage, ToFull is support/cap/allowance.",
            NotchCompensationModel.Disabled => "SourceArea-dominant baseline.",
            _ => "SourceArea-dominant; ToFull is support/cap/allowance.",
        };
    }
}
