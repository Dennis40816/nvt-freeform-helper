using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class CadOutputFwDiffIndexAssignmentService
{
    /// <summary>Groups pads by zero-based IC index and returns the IC lookup by CAD ID. Without usable grid columns, all pads belong to IC zero.</summary>
    public static Dictionary<int, List<CadPad>> BuildPadsByIc(
        IReadOnlyList<CadPad> orderedPads,
        RegularGrid? grid,
        GridSettings gridSettings,
        out Dictionary<int, int> cadIcIndexByCadId)
    {
        cadIcIndexByCadId = new Dictionary<int, int>(orderedPads.Count);
        if (grid is null || grid.Cols <= 0 || grid.XEdges.Count < 2)
        {
            foreach (var pad in orderedPads)
            {
                cadIcIndexByCadId[pad.Id] = 0;
            }

            return orderedPads.GroupBy(static _ => 0)
                .ToDictionary(static group => group.Key, static group => group.ToList());
        }

        var perIcCols = GridIcChannelAllocationService.ResolvePerIcColumns(gridSettings, grid.Cols);
        var rows = BuildRowGroups(orderedPads, grid, perIcCols, cadIcIndexByCadId);
        return rows.ToDictionary(static pair => pair.Key,
            static pair => pair.Value.SelectMany(static row => row.Pads).ToList());
    }

    /// <summary>Returns the legacy anchor IC and whether to clear the old anchor. Existing per-IC anchors take precedence; an unresolved legacy ID is retained.</summary>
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
        Dictionary<int, int> cadIcIndexByCadId)
    {
        var rowsByIc = new Dictionary<int, Dictionary<int, RowGroup>>();

        for (var orderIndex = 0; orderIndex < orderedPads.Count; orderIndex++)
        {
            var pad = orderedPads[orderIndex];
            var (row, col) = DxfIndexAssigner.ResolveGridCell(grid, pad.Centroid);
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

    private sealed record RowGroup(int? RowIndex, int FirstOrder, List<CadPad> Pads);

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
