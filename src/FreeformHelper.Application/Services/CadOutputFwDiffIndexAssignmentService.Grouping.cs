using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class CadOutputFwDiffIndexAssignmentService
{
    /// <summary>Groups pads for assignment, fills their IC map and returns the grid used for conflict samples.</summary>
    public static (Dictionary<int, List<RowGroup>> RowsByIc, RegularGrid? Grid) PrepareRows(
        IReadOnlyList<CadPad> orderedPads,
        RegularGrid? grid,
        GridSettings gridSettings,
        Dictionary<int, int> cadIcIndexByCadId,
        IReadOnlyDictionary<int, (int Row, int Col)>? cells = null)
    {
        ArgumentNullException.ThrowIfNull(orderedPads);
        ArgumentNullException.ThrowIfNull(gridSettings);
        ArgumentNullException.ThrowIfNull(cadIcIndexByCadId);

        cadIcIndexByCadId.EnsureCapacity(orderedPads.Count);
        if (grid is null || grid.Rows <= 0 || grid.Cols <= 0 || grid.XEdges.Count < 2)
        {
            foreach (var pad in orderedPads)
            {
                cadIcIndexByCadId[pad.Id] = 0;
            }

            return (new() { [0] = [new RowGroup(null, 0, orderedPads.ToList())] }, null);
        }

        IReadOnlyList<int> perIcCols = GridIcChannelAllocationService.ResolvePerIcColumns(gridSettings, grid.Cols);
        return (BuildRowGroups(orderedPads, grid, perIcCols, cadIcIndexByCadId, cells), grid);
    }

    public static (int? IcIndex, bool ClearLegacyAnchor) ResolveLegacyAnchor(
        int? legacyAnchorCadId,
        IReadOnlyDictionary<int, int> anchorsByIc,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId)
    {
        if (!legacyAnchorCadId.HasValue)
        {
            return (null, false);
        }

        if (anchorsByIc.Count > 0)
        {
            return (null, true);
        }

        return cadIcIndexByCadId.TryGetValue(legacyAnchorCadId.Value, out var icIndex)
            ? (icIndex, true)
            : ((int?)null, false);
    }

    private static Dictionary<int, List<RowGroup>> BuildRowGroups(
        IReadOnlyList<CadPad> orderedPads,
        RegularGrid grid,
        IReadOnlyList<int> perIcCols,
        Dictionary<int, int> cadIcIndexByCadId,
        IReadOnlyDictionary<int, (int Row, int Col)>? cells = null)
    {
        var rowsByIc = new Dictionary<int, Dictionary<int, RowGroup>>();

        for (var orderIndex = 0; orderIndex < orderedPads.Count; orderIndex++)
        {
            var pad = orderedPads[orderIndex];
            (int row, int col) = cells is not null && cells.TryGetValue(pad.Id, out var cell)
                ? cell
                : DxfIndexAssigner.ResolveGridCell(grid, pad.Centroid);
            var icIndex = GridIcChannelAllocationService.ResolveIcIndexForColumn(col, perIcCols);
            cadIcIndexByCadId[pad.Id] = icIndex;

            if (!rowsByIc.TryGetValue(icIndex, out var byRow))
            {
                byRow = new Dictionary<int, RowGroup>();
                rowsByIc[icIndex] = byRow;
            }

            if (!byRow.TryGetValue(row, out var rowGroup))
            {
                rowGroup = new RowGroup(row, orderIndex, new List<CadPad>());
                byRow[row] = rowGroup;
            }

            rowGroup.Pads.Add(pad);
        }

        return rowsByIc.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Values
                .OrderBy(group => group.FirstOrder)
                .ToList());
    }

    /// <summary>One scan row in first-seen order within its IC.</summary>
    public sealed record RowGroup(int? RowIndex, int FirstOrder, List<CadPad> Pads);

    internal static IReadOnlySet<(int IcIndex, int DiffIndex)> BuildAssignedElectrodeTargets(
        IReadOnlyList<CadPad> cadPads,
        RegularGrid grid,
        GridSettings settings,
        IReadOnlyDictionary<int, int>? assignedDiffByCadId)
    {
        if (assignedDiffByCadId is null || assignedDiffByCadId.Count == 0)
        {
            return new HashSet<(int IcIndex, int DiffIndex)>();
        }

        var assignedPads = cadPads.Where(pad => assignedDiffByCadId.ContainsKey(pad.Id)).ToArray();
        var icByCadId = new Dictionary<int, int>();
        BuildRowGroups(assignedPads, grid,
            GridIcChannelAllocationService.ResolvePerIcColumns(settings, grid.Cols), icByCadId);
        return assignedPads
            .Select(pad => (icByCadId[pad.Id], assignedDiffByCadId[pad.Id]))
            .Where(static target => target.Item2 >= 0)
            .ToHashSet();
    }

}
