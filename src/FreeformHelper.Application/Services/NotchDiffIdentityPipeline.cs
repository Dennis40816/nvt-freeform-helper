using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Resolves how notch rows and regular pads share the diff channels identified by IC and diff index.</summary>
public static class NotchDiffIdentityPipeline
{
    private const double NearZeroEpsilon = 1e-9;

    /// <summary>Builds the mapping from row diff indices to CAD output FW diff indices and finds its conflicts.</summary>
    /// <param name="rows">The notch rows. Rows without a CAD pad or without an output diff for it are not compared.</param>
    /// <param name="cadOutputFwDiffByCadId">The output FW diff index by CAD pad ID.</param>
    /// <returns>
    /// A contract that holds the given map and the row keys whose CAD pads resolve to different output diff indices.
    /// There are no conflicts when the rows or the map are empty.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static NotchDiffProjectionContract BuildProjectionContract(
        IReadOnlyList<NotchTableRow> rows,
        IReadOnlyDictionary<int, int> cadOutputFwDiffByCadId)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(cadOutputFwDiffByCadId);

        if (rows.Count == 0 || cadOutputFwDiffByCadId.Count == 0)
        {
            return new NotchDiffProjectionContract(
                ConflictedRawDiffKeys: Array.Empty<NotchDiffKey>(),
                CadOutputFwDiffByCadId: cadOutputFwDiffByCadId);
        }

        var projectedCadOutputFwDiffByRawDiff = new Dictionary<NotchDiffKey, int>();
        var conflictedRawDiffKeys = new HashSet<NotchDiffKey>();
        foreach (var row in rows)
        {
            if (row.CadPadId is not int cadPadId ||
                !CadOutputFwDiffIndexMap.TryGetSourceDiff(cadOutputFwDiffByCadId, cadPadId, row.IcIndex, out var cadOutputFwDiff))
            {
                continue;
            }

            var diffKey = new NotchDiffKey(row.IcIndex, row.DiffIndex);
            if (!projectedCadOutputFwDiffByRawDiff.TryAdd(diffKey, cadOutputFwDiff) &&
                projectedCadOutputFwDiffByRawDiff[diffKey] != cadOutputFwDiff)
            {
                conflictedRawDiffKeys.Add(diffKey);
            }
        }

        var orderedConflictedRawDiffKeys = conflictedRawDiffKeys
            .OrderBy(static key => key.IcIndex)
            .ThenBy(static key => key.DiffIndex)
            .ToArray();
        return new NotchDiffProjectionContract(
            ConflictedRawDiffKeys: orderedConflictedRawDiffKeys,
            CadOutputFwDiffByCadId: cadOutputFwDiffByCadId);
    }

    /// <summary>Sums the values of the active regular pads for each IC and diff index.</summary>
    /// <param name="regularPads">The regular pads. Each pad adds its key to the result, also when it is inactive.</param>
    /// <param name="activeRegularPadIds">The IDs of the regular pads whose values count. An inactive pad counts as zero.</param>
    /// <param name="valueByRegularPadId">The value by regular pad ID. A missing pad counts as zero.</param>
    /// <returns>The sum for each key and the keys to which more than one active pad supplied a nonzero value.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static NotchActiveDiffBaseline BuildActiveDiffBaseline(
        IReadOnlyList<RegularPad> regularPads,
        IReadOnlySet<int> activeRegularPadIds,
        IReadOnlyDictionary<int, double> valueByRegularPadId)
    {
        ArgumentNullException.ThrowIfNull(regularPads);
        ArgumentNullException.ThrowIfNull(activeRegularPadIds);
        ArgumentNullException.ThrowIfNull(valueByRegularPadId);

        var valueByDiffKey = new Dictionary<NotchDiffKey, double>(regularPads.Count);
        var contributingRegularPadIdsByDiffKey = new Dictionary<NotchDiffKey, List<int>>();

        foreach (var regularPad in regularPads)
        {
            var diffKey = new NotchDiffKey(regularPad.IcIndex, regularPad.DiffIndex);
            var isActivePad = activeRegularPadIds.Contains(regularPad.RegularPadId);
            var beforeValue = isActivePad
                ? valueByRegularPadId.GetValueOrDefault(regularPad.RegularPadId)
                : 0d;

            if (!valueByDiffKey.TryGetValue(diffKey, out var existingValue))
            {
                valueByDiffKey[diffKey] = beforeValue;
                if (!isActivePad || Math.Abs(beforeValue) <= NearZeroEpsilon)
                {
                    continue;
                }

                contributingRegularPadIdsByDiffKey[diffKey] = new List<int> { regularPad.RegularPadId };
                continue;
            }

            if (!isActivePad || Math.Abs(beforeValue) <= NearZeroEpsilon)
            {
                continue;
            }

            valueByDiffKey[diffKey] = existingValue + beforeValue;

            if (!contributingRegularPadIdsByDiffKey.TryGetValue(diffKey, out var contributingRegularPadIds))
            {
                contributingRegularPadIds = new List<int>();
                contributingRegularPadIdsByDiffKey[diffKey] = contributingRegularPadIds;
            }

            if (!contributingRegularPadIds.Contains(regularPad.RegularPadId))
            {
                contributingRegularPadIds.Add(regularPad.RegularPadId);
            }
        }

        var duplicateResolutions = contributingRegularPadIdsByDiffKey
            .Where(static entry => entry.Value.Count > 1)
            .OrderBy(static entry => entry.Key.IcIndex)
            .ThenBy(static entry => entry.Key.DiffIndex)
            .Select(static entry =>
            {
                var contributorRegularPadIds = entry.Value;
                var primaryRegularPadId = contributorRegularPadIds[0];
                var suppressedRegularPadIds = contributorRegularPadIds.Skip(1).ToArray();
                return new NotchDiffDuplicateResolution(
                    entry.Key,
                    primaryRegularPadId,
                    suppressedRegularPadIds);
            })
            .ToArray();
        return new NotchActiveDiffBaseline(valueByDiffKey, duplicateResolutions);
    }
}

/// <summary>Identifies one diff channel.</summary>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The zero-based diff index within that IC.</param>
public readonly record struct NotchDiffKey(int IcIndex, int DiffIndex);

/// <summary>The CAD output diff mapping for a set of notch rows, with its conflicts.</summary>
/// <param name="ConflictedRawDiffKeys">
/// The IC and row diff index pairs whose CAD pads resolve to different output diff indices, ordered by IC and
/// diff index; empty when there are none.
/// </param>
/// <param name="CadOutputFwDiffByCadId">The output FW diff index by CAD pad ID.</param>
public sealed record NotchDiffProjectionContract(
    IReadOnlyList<NotchDiffKey> ConflictedRawDiffKeys,
    IReadOnlyDictionary<int, int> CadOutputFwDiffByCadId)
{
    /// <summary>The number of conflicted row keys.</summary>
    public int ConflictedRawDiffKeyCount => ConflictedRawDiffKeys.Count;

    /// <summary>Gets the diff index that a row has after the output mapping.</summary>
    /// <param name="row">The row to resolve.</param>
    /// <returns>
    /// The output diff index of the row's CAD pad for the row's IC. The row's own diff index when it has no CAD pad
    /// or the map gives no diff index for it.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
    public int ResolveAnchorDiff(NotchTableRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.CadPadId is int cadPadId &&
            CadOutputFwDiffIndexMap.TryGetSourceDiff(CadOutputFwDiffByCadId, cadPadId, row.IcIndex, out var projectedAnchorDiff)
            ? projectedAnchorDiff
            : row.DiffIndex;
    }
}

/// <summary>One diff key to which more than one active regular pad supplied a nonzero value.</summary>
/// <param name="DiffKey">The shared key.</param>
/// <param name="PrimaryRegularPadId">The ID of the first contributing regular pad in input order.</param>
/// <param name="SuppressedRegularPadIds">The IDs of the other contributing regular pads. Their values are part of the sum.</param>
public sealed record NotchDiffDuplicateResolution(
    NotchDiffKey DiffKey,
    int PrimaryRegularPadId,
    IReadOnlyList<int> SuppressedRegularPadIds);

/// <summary>The values of the active regular pads, merged by diff key.</summary>
/// <param name="ValueByDiffKey">The summed value for the key of every input regular pad.</param>
/// <param name="DuplicateResolutions">The shared keys, ordered by IC and diff index; empty when there are none.</param>
public sealed record NotchActiveDiffBaseline(
    IReadOnlyDictionary<NotchDiffKey, double> ValueByDiffKey,
    IReadOnlyList<NotchDiffDuplicateResolution> DuplicateResolutions);
