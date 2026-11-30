using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public static class CadOutputFwDiffIndexDuplicateReviewService
{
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

public sealed record CadOutputFwDiffIndexDuplicateReviewGroup(
    int IcIndex,
    int DiffIndex,
    IReadOnlyList<CadOutputFwDiffIndexDuplicateReviewEntry> Entries);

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
