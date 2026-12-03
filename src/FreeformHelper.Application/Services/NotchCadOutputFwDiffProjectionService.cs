using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Moves notch rows and their grid to the CAD output FW diff indices.</summary>
public static class NotchCadOutputFwDiffProjectionService
{
    /// <summary>
    /// Replaces the diff index of each row that has a mapped CAD pad, and removes rows whose CAD pad assignment the map
    /// rejected for the row's IC.
    /// </summary>
    /// <param name="grid">The regular grid. It is not changed.</param>
    /// <param name="table">The notch table. It is not changed.</param>
    /// <param name="cadOutputFwDiffByCadId">
    /// The output FW diff index by CAD pad ID. Pass a <see cref="CadOutputFwDiffIndexMap"/> to apply its rejections.
    /// </param>
    /// <returns>
    /// The projected grid and table with change counts. When no row changes and no anchor is shifted, they are the
    /// given instances.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static NotchCadOutputFwDiffProjectionResult Project(
        RegularGrid grid,
        NotchTable table,
        IReadOnlyDictionary<int, int> cadOutputFwDiffByCadId)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(cadOutputFwDiffByCadId);

        if (table.Rows.Count == 0 || (cadOutputFwDiffByCadId.Count == 0 &&
            cadOutputFwDiffByCadId is not CadOutputFwDiffIndexMap { Conflicts.Count: > 0 }))
        {
            return new NotchCadOutputFwDiffProjectionResult(grid, table, 0, 0, 0);
        }

        var sourceRows = table.Rows.Where(row => row.CadPadId is not int cadPadId ||
            !CadOutputFwDiffIndexMap.IsRejectedSource(cadOutputFwDiffByCadId, cadPadId, row.IcIndex)).ToArray();
        var changedRows = table.Rows.Count - sourceRows.Length;
        var representativeRegularByCadId = new Dictionary<int, int>();
        var rawDiffByRegularPadId = grid.Pads.ToDictionary(static pad => pad.RegularPadId, static pad => pad.DiffIndex);
        var diffProjectionContract = NotchDiffIdentityPipeline.BuildProjectionContract(sourceRows, cadOutputFwDiffByCadId);
        var projectedRows = new List<NotchTableRow>(table.Rows.Count);

        foreach (var row in sourceRows)
        {
            var projectedAnchorDiff = diffProjectionContract.ResolveAnchorDiff(row);
            if (row.CadPadId is int cadPadId)
            {
                if (rawDiffByRegularPadId.TryGetValue(row.RegularPadIndex, out var rawRegularDiff) &&
                    rawRegularDiff != projectedAnchorDiff)
                {
                    representativeRegularByCadId.TryAdd(cadPadId, row.RegularPadIndex);
                }
            }

            var projectedRow = ProjectRow(row, projectedAnchorDiff);
            if (!ReferenceEquals(projectedRow, row))
            {
                changedRows++;
            }

            projectedRows.Add(projectedRow);
        }

        if (changedRows == 0 && representativeRegularByCadId.Count == 0)
        {
            return new NotchCadOutputFwDiffProjectionResult(
                grid,
                table,
                0,
                0,
                diffProjectionContract.ConflictedRawDiffKeyCount);
        }

        var projectedGrid = ProjectGrid(grid, representativeRegularByCadId, cadOutputFwDiffByCadId);
        return new NotchCadOutputFwDiffProjectionResult(
            projectedGrid,
            new NotchTable(projectedRows, table.ToFullCoverageAudit, table.GenerationPhaseTimings, table.Diagnostics),
            changedRows,
            representativeRegularByCadId.Count,
            diffProjectionContract.ConflictedRawDiffKeyCount);
    }

    private static RegularGrid ProjectGrid(
        RegularGrid grid,
        IReadOnlyDictionary<int, int> representativeRegularByCadId,
        IReadOnlyDictionary<int, int> cadOutputFwDiffByCadId)
    {
        var pads = grid.Pads
            .Select(ClonePad)
            .ToList();
        var padsById = pads.ToDictionary(static pad => pad.RegularPadId);
        foreach (var pair in representativeRegularByCadId)
        {
            var cadPadId = pair.Key;
            var regularPadId = pair.Value;
            if (!padsById.TryGetValue(regularPadId, out var projectedPad) ||
                !CadOutputFwDiffIndexMap.TryGetSourceDiff(cadOutputFwDiffByCadId, cadPadId, projectedPad.IcIndex, out var projectedDiff))
            {
                continue;
            }

            projectedPad.AssignMapping(projectedPad.IcIndex, projectedDiff);
        }

        return new RegularGrid(
            grid.Rows,
            grid.Cols,
            grid.XEdges.ToArray(),
            grid.YEdges.ToArray(),
            pads);
    }

    private static RegularPad ClonePad(RegularPad source)
    {
        var clone = new RegularPad(source.Row, source.Col, source.RegularPadId, source.Polygon);
        clone.AssignMapping(source.IcIndex, source.DiffIndex);
        clone.ReplaceMatch(source.MatchedCadPadId, source.MatchScore);
        clone.ApplyFreeform(source.Freeform);
        return clone;
    }

    private static NotchTableRow ProjectRow(
        NotchTableRow row,
        int projectedDiff)
    {
        if (row.Version == NotchAlgorithmVersion.V22 && row.V22Node is not null)
        {
            var node = row.V22Node;
            if (projectedDiff == row.DiffIndex)
            {
                return row;
            }

            var projectedNode = new NotchV22Node(
                AnchorDiffIndex: projectedDiff,
                CombinePercent: node.CombinePercent,
                TargetDiffIndex1: node.TargetDiffIndex1,
                TargetRatioPercent1: node.TargetRatioPercent1,
                TargetDiffIndex2: node.TargetDiffIndex2,
                TargetRatioPercent2: node.TargetRatioPercent2,
                Flags: node.Flags);
            return new NotchTableRow(
                row.IcIndex,
                projectedDiff,
                row.RegularPadIndex,
                row.CadPadId,
                projectedNode,
                row.Comment);
        }

        if (projectedDiff == row.DiffIndex)
        {
            return row;
        }

        var values = (int[])row.Values.Clone();
        if (values.Length > 0)
        {
            values[0] = projectedDiff;
        }

        return new NotchTableRow(
            row.Version,
            row.IcIndex,
            projectedDiff,
            row.RegularPadIndex,
            row.CadPadId,
            values,
            row.Comment);
    }
}

/// <summary>The outcome of a CAD output diff projection.</summary>
/// <param name="Grid">The input grid, or a copy in which one regular pad per shifted CAD pad has the output diff index.</param>
/// <param name="Table">The input table, or a new table with the projected rows.</param>
/// <param name="ChangedRowCount">The number of rows that were removed as rejected or that got another diff index.</param>
/// <param name="ChangedAnchorCount">
/// The number of CAD pads with a row whose regular pad has a diff index other than the resolved row diff index.
/// </param>
/// <param name="ConflictedRawDiffKeyCount">
/// The number of IC and row diff index pairs, among the kept rows, whose CAD pads resolve to different output diff
/// indices.
/// </param>
public sealed record NotchCadOutputFwDiffProjectionResult(
    RegularGrid Grid,
    NotchTable Table,
    int ChangedRowCount,
    int ChangedAnchorCount,
    int ConflictedRawDiffKeyCount);
