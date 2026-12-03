using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Resolves the single final Notch 2.2 result model used by UI/query layers.
/// </summary>
public sealed class NotchV22ResolvedResultService
{
    /// <summary>Builds the stage polygons and the target allocation from one compensation result.</summary>
    /// <param name="cadPad">CAD pad that the compensation was computed for.</param>
    /// <param name="compensation">Compensation result of that CAD pad.</param>
    /// <param name="strictOverlapRatio">Strict overlap threshold as a fraction; it is normalized with <see cref="NotchV22CompensationService.NormalizeStrictOverlapRatio"/>.</param>
    /// <param name="anchorIcIndex">Zero-based IC index that targets are limited to; <c>null</c> keeps the targets of all ICs.</param>
    /// <param name="anchorDiffIndex">Zero-based diff index of the anchor (source) target; <c>null</c> marks no anchor. Emitted targets are listed only when both anchor values are given.</param>
    /// <param name="allocationAreaMode">How target areas and ratios are weighted.</param>
    /// <param name="identity">Identity of the inputs, stored on the result; <c>null</c> stores none.</param>
    /// <returns>The resolved result.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="cadPad"/> or <paramref name="compensation"/> is <c>null</c>.</exception>
    public static NotchV22ResolvedResult Build(
        CadPad cadPad,
        NotchV22CompensationResult compensation,
        double strictOverlapRatio,
        int? anchorIcIndex = null,
        int? anchorDiffIndex = null,
        NotchV22TargetAllocationAreaMode allocationAreaMode = NotchV22TargetAllocationAreaMode.SourceAreaDominant,
        NotchV22ResolvedResultIdentity? identity = null)
    {
        ArgumentNullException.ThrowIfNull(cadPad);
        ArgumentNullException.ThrowIfNull(compensation);

        var stage1SeedPolygons = compensation.IsToFullEnabled
            ? compensation.ToFullSeedPolygons
            : Array.Empty<Polygon2>();
        var stage2CandidatePolygons = compensation.IsToFullEnabled
            ? compensation.ToFullCandidatePolygons
            : Array.Empty<Polygon2>();
        var stage3FinalOutlinePolygons = compensation.IsToFullEnabled
            ? NotchV22FinalOutlineService.Build(cadPad, compensation.ToFullPolygons, compensation.IsToFullEnabled)
            : Array.Empty<Polygon2>();
        var targetAllocation = NotchV22TargetAllocationService.Build(
            cadPad,
            compensation,
            strictOverlapRatio,
            anchorIcIndex,
            anchorDiffIndex,
            allocationAreaMode);

        return new NotchV22ResolvedResult(
            compensation,
            stage1SeedPolygons,
            stage2CandidatePolygons,
            stage3FinalOutlinePolygons,
            targetAllocation)
        {
            Identity = identity,
        };
    }

    /// <summary>Builds a comparable identity of the inputs of a resolved result, used to check that a result can be reused.</summary>
    /// <param name="cadPad">Target CAD pad.</param>
    /// <param name="grid">Regular grid.</param>
    /// <param name="cadPool">CAD pads used for the computation; their order does not affect the identity.</param>
    /// <param name="activeRegularPadIds">IDs of the active regular pads, or <c>null</c> when the regular pads are not filtered.</param>
    /// <param name="compensationModel">Compensation model.</param>
    /// <param name="enableToRegular">Whether To Regular is enabled.</param>
    /// <param name="enableToFull">Whether To Full is enabled.</param>
    /// <param name="enableToFullRuleEngine">Whether the To Full rule engine runs.</param>
    /// <param name="enableToFullRuleTrace">Whether the To Full rule trace is recorded.</param>
    /// <param name="enableBoundaryVirtualAreaCap">Whether the boundary virtual area cap applies.</param>
    /// <param name="boundaryVirtualAreaCapRatio">Cap ratio, stored as given.</param>
    /// <param name="strictOverlapRatio">Strict overlap ratio, stored normalized.</param>
    /// <param name="anchorIcIndex">Zero-based anchor IC index, or <c>null</c>.</param>
    /// <param name="anchorDiffIndex">Zero-based anchor diff index, or <c>null</c>.</param>
    /// <param name="allocationAreaMode">Target allocation area mode.</param>
    /// <returns>The identity. Two identities are equal when all recorded inputs match.</returns>
    public static NotchV22ResolvedResultIdentity CreateIdentity(
        CadPad cadPad, RegularGrid grid, IReadOnlyList<CadPad> cadPool,
        IReadOnlySet<int>? activeRegularPadIds,
        NotchCompensationModel compensationModel, bool enableToRegular, bool enableToFull,
        bool enableToFullRuleEngine, bool enableToFullRuleTrace,
        bool enableBoundaryVirtualAreaCap,
        double boundaryVirtualAreaCapRatio, double strictOverlapRatio,
        int? anchorIcIndex, int? anchorDiffIndex,
        NotchV22TargetAllocationAreaMode allocationAreaMode) =>
        new(
            $"{cadPad.Id}:{CadPadGeometrySignature.BuildExact(cadPad.Polygon)}",
            BuildGridSignature(grid),
            HashSignature(string.Join("|", cadPool.OrderBy(static pad => pad.Id).Select(static pad =>
                $"{pad.Id}:{CadPadGeometrySignature.BuildExact(pad.Polygon)}"))),
            activeRegularPadIds is null
                ? "*"
                : string.Join(",", activeRegularPadIds.OrderBy(static id => id)),
            compensationModel,
            enableToRegular,
            enableToFull,
            enableToFullRuleEngine,
            enableToFullRuleTrace,
            enableBoundaryVirtualAreaCap,
            boundaryVirtualAreaCapRatio,
            NotchV22CompensationService.NormalizeStrictOverlapRatio(strictOverlapRatio),
            anchorIcIndex,
            anchorDiffIndex,
            allocationAreaMode);

    private static string BuildGridSignature(RegularGrid grid)
    {
        var xEdges = string.Join(",", grid.XEdges.Select(static value => value.ToString("R", CultureInfo.InvariantCulture)));
        var yEdges = string.Join(",", grid.YEdges.Select(static value => value.ToString("R", CultureInfo.InvariantCulture)));
        var pads = string.Join("|", grid.Pads.OrderBy(static pad => pad.RegularPadId).Select(static pad =>
            FormattableString.Invariant(
                $"{pad.RegularPadId}:{pad.Row}:{pad.Col}:{pad.IcIndex}:{pad.DiffIndex}:{pad.MatchedCadPadId}:{(int)pad.Freeform}:{pad.MatchScore:R}:{CadPadGeometrySignature.BuildExact(pad.Polygon)}")));
        return HashSignature($"{grid.Rows}:{grid.Cols};X={xEdges};Y={yEdges};P={pads}");
    }

    private static string HashSignature(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

/// <summary>The final Notch 2.2 result of one CAD pad. The three polygon lists are empty when To Full is not enabled on the compensation result.</summary>
/// <param name="Compensation">Compensation ratios and diagnostics.</param>
/// <param name="Stage1SeedPolygons">To Full seed polygons of the compensation result.</param>
/// <param name="Stage2CandidatePolygons">To Full candidate polygons of the compensation result.</param>
/// <param name="Stage3FinalOutlinePolygons">Final outline built from the CAD pad and the applied To Full polygons.</param>
/// <param name="TargetAllocation">Allocation of the CAD pad to target diffs.</param>
public sealed record NotchV22ResolvedResult(
    NotchV22CompensationResult Compensation,
    IReadOnlyList<Polygon2> Stage1SeedPolygons,
    IReadOnlyList<Polygon2> Stage2CandidatePolygons,
    IReadOnlyList<Polygon2> Stage3FinalOutlinePolygons,
    NotchV22TargetAllocationSummary TargetAllocation)
{
    /// <summary>Identity of the inputs that produced this result; <c>null</c> when none was supplied.</summary>
    public NotchV22ResolvedResultIdentity? Identity { get; init; }
}

/// <summary>The inputs of a resolved result in comparable form.</summary>
/// <param name="CadSignature">CAD pad ID and exact geometry signature of the target CAD pad.</param>
/// <param name="GridSignature">SHA-256 hex hash of the grid size, edges and regular pad data.</param>
/// <param name="CadPoolSignature">SHA-256 hex hash of the IDs and geometry of the CAD pool.</param>
/// <param name="ActiveRegularPadIdsSignature">Sorted, comma-separated active regular pad IDs; <c>*</c> when the regular pads are not filtered, and empty for an empty set.</param>
/// <param name="CompensationModel">Compensation model.</param>
/// <param name="EnableToRegular">Whether To Regular is enabled.</param>
/// <param name="EnableToFull">Whether To Full is enabled.</param>
/// <param name="EnableToFullRuleEngine">Whether the To Full rule engine runs.</param>
/// <param name="EnableToFullRuleTrace">Whether the To Full rule trace is recorded.</param>
/// <param name="EnableBoundaryVirtualAreaCap">Whether the boundary virtual area cap applies.</param>
/// <param name="BoundaryVirtualAreaCapRatio">Cap ratio as given by the caller.</param>
/// <param name="StrictOverlapRatio">Normalized strict overlap ratio, 0..1.</param>
/// <param name="AnchorIcIndex">Zero-based anchor IC index, or <c>null</c>.</param>
/// <param name="AnchorDiffIndex">Zero-based anchor diff index, or <c>null</c>.</param>
/// <param name="AllocationAreaMode">Target allocation area mode.</param>
public sealed record NotchV22ResolvedResultIdentity(
    string CadSignature, string GridSignature,
    string CadPoolSignature, string ActiveRegularPadIdsSignature,
    NotchCompensationModel CompensationModel, bool EnableToRegular, bool EnableToFull,
    bool EnableToFullRuleEngine, bool EnableToFullRuleTrace,
    bool EnableBoundaryVirtualAreaCap,
    double BoundaryVirtualAreaCapRatio, double StrictOverlapRatio,
    int? AnchorIcIndex, int? AnchorDiffIndex,
    NotchV22TargetAllocationAreaMode AllocationAreaMode);
