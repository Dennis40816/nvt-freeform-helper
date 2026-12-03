using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Builds review rows for visible CAD pads sharing an output channel.</summary>
public static class CadOutputFwDiffIndexDuplicateReviewService
{
    /// <summary>Returns duplicate groups sorted by IC and diff index, with entries sorted by CAD ID. Null seed maps leave the corresponding evidence absent.</summary>
    public static IReadOnlyList<CadOutputFwDiffIndexDuplicateReviewGroup> BuildGroups(
        IReadOnlyList<CadPad> visibleCadPads,
        IReadOnlyDictionary<int, int> currentDiffByCadId,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlyDictionary<int, CadBestMatchSeed>? rawBestSeedByCadId = null,
        IReadOnlyDictionary<int, CadBestMatchSeed>? maskedBestSeedByCadId = null)
    {
        ArgumentNullException.ThrowIfNull(visibleCadPads);
        ArgumentNullException.ThrowIfNull(currentDiffByCadId);
        ArgumentNullException.ThrowIfNull(cadIcIndexByCadId);

        return FindDuplicateGroups(visibleCadPads, currentDiffByCadId, cadIcIndexByCadId)
            .OrderBy(group => group.Key.IcIndex)
            .ThenBy(group => group.Key.DiffIndex)
            .Select(group => new CadOutputFwDiffIndexDuplicateReviewGroup(
                group.Key.IcIndex.Value,
                group.Key.DiffIndex.Value,
                group
                    .OrderBy(pad => new CadPadId(pad.Id))
                    .Select(pad => BuildEntry(
                        pad,
                        group.Key.IcIndex,
                        group.Key.DiffIndex,
                        rawBestSeedByCadId,
                        maskedBestSeedByCadId))
                    .ToArray()))
            .ToArray();
    }

    internal static IEnumerable<IGrouping<(IcIndex IcIndex, DiffIndex DiffIndex), CadPad>> FindDuplicateGroups(
        IReadOnlyList<CadPad> visibleCadPads,
        IReadOnlyDictionary<int, int> currentDiffByCadId,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId) =>
        visibleCadPads
            .Where(pad => currentDiffByCadId.ContainsKey(pad.Id) && cadIcIndexByCadId.ContainsKey(pad.Id))
            .GroupBy(pad => (
                IcIndex: new IcIndex(cadIcIndexByCadId[pad.Id]),
                DiffIndex: new DiffIndex(currentDiffByCadId[pad.Id])))
            .Where(group => group.Count() > 1);

    private static CadOutputFwDiffIndexDuplicateReviewEntry BuildEntry(
        CadPad pad,
        IcIndex icIndex,
        DiffIndex currentDiffIndex,
        IReadOnlyDictionary<int, CadBestMatchSeed>? rawBestSeedByCadId,
        IReadOnlyDictionary<int, CadBestMatchSeed>? maskedBestSeedByCadId)
    {
        CadBestMatchSeed? rawBestSeed = null;
        CadBestMatchSeed? maskedBestSeed = null;
        if (rawBestSeedByCadId is not null && rawBestSeedByCadId.TryGetValue(pad.Id, out var rawSeed))
        {
            rawBestSeed = rawSeed;
        }

        if (maskedBestSeedByCadId is not null && maskedBestSeedByCadId.TryGetValue(pad.Id, out var maskedSeed))
        {
            maskedBestSeed = maskedSeed;
        }

        return new CadOutputFwDiffIndexDuplicateReviewEntry(
            CadPadId: pad.Id,
            LayerName: pad.Layer,
            IcIndex: icIndex.Value,
            CurrentDiffIndex: currentDiffIndex.Value,
            RawBestDiffIndex: rawBestSeed?.BestMatchFwDiffIndex,
            RawBestRegularPadIndex: rawBestSeed?.RegularPadIndex,
            RawBestRegularCoverage: rawBestSeed?.RegularCoverage,
            MaskedBestDiffIndex: maskedBestSeed?.BestMatchFwDiffIndex,
            MaskedBestRegularPadIndex: maskedBestSeed?.RegularPadIndex,
            MaskedBestRegularCoverage: maskedBestSeed?.RegularCoverage);
    }
}

/// <summary>Visible CAD pads assigned to the same output channel.</summary>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The zero-based diff index within the IC.</param>
/// <param name="Entries">The competing pads, ordered by CAD ID.</param>
public sealed record CadOutputFwDiffIndexDuplicateReviewGroup(
    int IcIndex,
    int DiffIndex,
    IReadOnlyList<CadOutputFwDiffIndexDuplicateReviewEntry> Entries);

/// <summary>Current output assignment alongside raw and mask-filtered match evidence.</summary>
/// <param name="CadPadId">The stable CAD pad ID.</param>
/// <param name="LayerName">The CAD layer name.</param>
/// <param name="IcIndex">The zero-based output IC index.</param>
/// <param name="CurrentDiffIndex">The zero-based output diff index within the IC.</param>
/// <param name="RawBestDiffIndex">The raw seed diff index, or null when absent.</param>
/// <param name="RawBestRegularPadIndex">The raw seed regular pad ID, or null when absent.</param>
/// <param name="RawBestRegularCoverage">The raw regular coverage fraction, or null when absent.</param>
/// <param name="MaskedBestDiffIndex">The mask-filtered seed diff index, or null when absent.</param>
/// <param name="MaskedBestRegularPadIndex">The mask-filtered regular pad ID, or null when absent.</param>
/// <param name="MaskedBestRegularCoverage">The mask-filtered regular coverage fraction, or null when absent.</param>
public sealed record CadOutputFwDiffIndexDuplicateReviewEntry(
    int CadPadId,
    string LayerName,
    int IcIndex,
    int CurrentDiffIndex,
    int? RawBestDiffIndex,
    int? RawBestRegularPadIndex,
    double? RawBestRegularCoverage,
    int? MaskedBestDiffIndex,
    int? MaskedBestRegularPadIndex,
    double? MaskedBestRegularCoverage);
