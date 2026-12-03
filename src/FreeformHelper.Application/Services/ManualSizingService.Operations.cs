using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public static partial class ManualSizingService
{
    /// <summary>
    /// Applies manual sizing changes (width and/or height) to a selection of rows/columns.
    /// Handles both global and local sizing scopes.
    /// </summary>
    /// <param name="grid">The <see cref="GridSettings"/> to modify.</param>
    /// <param name="alignmentMode">The current grid alignment mode.</param>
    /// <param name="cad">The <see cref="CadPadSet"/>, used to determine target grid size if aligned to CAD bounds.</param>
    /// <param name="rows">A collection of row indices to apply height changes to.</param>
    /// <param name="cols">A collection of column indices to apply width changes to.</param>
    /// <param name="width">The desired width to apply, or null if not changing width.</param>
    /// <param name="height">The desired height to apply, or null if not changing height.</param>
    /// <returns>A <see cref="ManualSizingResult"/> indicating success or failure and the previous snapshot.</returns>
    public static ManualSizingResult ApplySizing(
        GridSettings grid,
        GridAlignmentMode alignmentMode,
        CadPadSet? cad,
        IReadOnlyCollection<int> rows,
        IReadOnlyCollection<int> cols,
        double? width,
        double? height)
    {
        EnsureSizingLists(grid); // Ensure all lists are correctly sized before modification.
        var snapshot = CaptureSnapshot(grid); // Capture current state for potential rollback.

        var hasWidth = width.HasValue && width.Value > 0;
        var hasHeight = height.HasValue && height.Value > 0;
        if (!hasWidth && !hasHeight)
        {
            return ManualSizingResult.Ok(snapshot); // Nothing to do.
        }

        // Widths run first; a failure on either axis restores the whole snapshot.
        var error = hasWidth
            ? TryApplyAxis(grid, alignmentMode, cad, rows, cols, width!.Value, useWidth: true)
            : null;
        if (error is null && hasHeight)
        {
            error = TryApplyAxis(grid, alignmentMode, cad, rows, cols, height!.Value, useWidth: false);
        }
        if (error is not null)
        {
            RestoreSnapshot(grid, snapshot);
            return ManualSizingResult.Fail(snapshot, error);
        }

        return ManualSizingResult.Ok(snapshot);
    }

    /// <summary>
    /// Resets manual sizing for a selection of rows/columns back to their automatic distribution.
    /// Handles both global and local sizing scopes.
    /// </summary>
    /// <param name="grid">The <see cref="GridSettings"/> to modify.</param>
    /// <param name="alignmentMode">The current grid alignment mode.</param>
    /// <param name="cad">The <see cref="CadPadSet"/>, used to determine target grid size if aligned to CAD bounds.</param>
    /// <param name="rows">A collection of row indices to reset height changes for.</param>
    /// <param name="cols">A collection of column indices to reset width changes for.</param>
    /// <returns>A <see cref="ManualSizingResult"/> indicating success or failure and the previous snapshot.</returns>
    public static ManualSizingResult ResetSizing(
        GridSettings grid,
        GridAlignmentMode alignmentMode,
        CadPadSet? cad,
        IReadOnlyCollection<int> rows,
        IReadOnlyCollection<int> cols)
    {
        EnsureSizingLists(grid);
        var snapshot = CaptureSnapshot(grid);

        // The heights are only reset when the widths succeeded. Either failure restores the whole grid.
        var error = TryResetAxis(grid, alignmentMode, cad, rows, cols, useWidth: true)
            ?? TryResetAxis(grid, alignmentMode, cad, rows, cols, useWidth: false);
        if (error is not null)
        {
            RestoreSnapshot(grid, snapshot);
            return ManualSizingResult.Fail(snapshot, error);
        }

        return ManualSizingResult.Ok(snapshot);
    }

    // One axis: resets the selection and redistributes. Returns null, or the error; the caller restores the snapshot.
    private static string? TryResetAxis(
        GridSettings grid,
        GridAlignmentMode alignmentMode,
        CadPadSet? cad,
        IReadOnlyCollection<int> rows,
        IReadOnlyCollection<int> cols,
        bool useWidth)
    {
        var target = GetTargetGridSize(grid, alignmentMode, cad);
        var total = useWidth ? target.width : target.height;
        if (useWidth ? grid.WidthScope == WidthAdjustmentScope.ColumnGlobal : grid.HeightScope == HeightAdjustmentScope.RowGlobal)
        {
            var sizes = useWidth ? grid.ColumnWidths : grid.RowHeights;
            var flags = useWidth ? grid.ColumnOverrides : grid.RowOverrides;
            foreach (var index in (useWidth ? cols : rows).Distinct())
            {
                if (index < 0 || index >= sizes.Count) continue;
                sizes[index] = 0.0;
                flags[index] = false;
            }

            ClearFreeSizes(sizes, flags);
            return TryDistributeSizesWithOverrides(sizes, flags, total, out var error) ? null : error;
        }

        var localSizes = useWidth ? grid.RowWidthOverrides : grid.ColumnHeightOverrides;
        var localFlags = useWidth ? grid.RowWidthOverrideFlags : grid.ColumnHeightOverrideFlags;
        var outerCount = useWidth ? grid.YChannels : grid.XChannels;
        var innerCount = useWidth ? grid.XChannels : grid.YChannels;
        foreach (var outer in (useWidth ? rows : cols).Distinct())
        {
            if (outer < 0 || outer >= outerCount) continue;
            var sizes = localSizes[outer];
            var flags = localFlags[outer];
            foreach (var inner in (useWidth ? cols : rows).Distinct())
            {
                if (inner < 0 || inner >= innerCount) continue;
                sizes[inner] = 0.0;
                flags[inner] = false;
            }

            // With no fixed cell left, follow the global sizes, including global fixed ones.
            if (!flags.Contains(true))
            {
                ClearFreeSizes(sizes, flags);
                continue;
            }

            var composed = useWidth
                ? RegularGridBuilder.GetRowWidths(grid, outer, Math.Max(1, innerCount))
                : RegularGridBuilder.GetColumnHeights(grid, outer, Math.Max(1, innerCount));
            ClearFreeSizes(composed, flags);
            if (!TryDistributeSizesWithOverrides(composed, flags, total, out var error))
            {
                return error;
            }

            localSizes[outer] = composed;
            localFlags[outer] = flags;
        }

        return null;
    }

    // A zero size gets an equal share when the distribution has no current sizes to scale.
    private static void ClearFreeSizes(List<double> sizes, List<bool> fixedFlags)
    {
        for (var i = 0; i < sizes.Count; i++)
        {
            if (i >= fixedFlags.Count || !fixedFlags[i])
            {
                sizes[i] = 0.0;
            }
        }
    }

    // One axis: applies the size on the selection and redistributes. Returns null, or the error; the caller restores the snapshot.
    private static string? TryApplyAxis(
        GridSettings grid,
        GridAlignmentMode alignmentMode,
        CadPadSet? cad,
        IReadOnlyCollection<int> rows,
        IReadOnlyCollection<int> cols,
        double size,
        bool useWidth)
    {
        var target = GetTargetGridSize(grid, alignmentMode, cad);
        var total = useWidth ? target.width : target.height;
        if (useWidth ? grid.WidthScope == WidthAdjustmentScope.ColumnGlobal : grid.HeightScope == HeightAdjustmentScope.RowGlobal)
        {
            var sizes = useWidth ? grid.ColumnWidths : grid.RowHeights;
            var flags = useWidth ? grid.ColumnOverrides : grid.RowOverrides;
            foreach (var index in (useWidth ? cols : rows).Distinct())
            {
                if (index < 0 || index >= sizes.Count) continue;
                sizes[index] = size;
                flags[index] = true;
            }

            return TryDistributeSizesWithOverrides(sizes, flags, total, out var error) ? null : error;
        }

        var localSizes = useWidth ? grid.RowWidthOverrides : grid.ColumnHeightOverrides;
        var localFlags = useWidth ? grid.RowWidthOverrideFlags : grid.ColumnHeightOverrideFlags;
        var outerCount = useWidth ? grid.YChannels : grid.XChannels;
        var innerCount = useWidth ? grid.XChannels : grid.YChannels;
        foreach (var outer in (useWidth ? rows : cols).Distinct())
        {
            if (outer < 0 || outer >= outerCount) continue;
            var sizes = localSizes[outer];
            var flags = localFlags[outer];
            foreach (var inner in (useWidth ? cols : rows).Distinct())
            {
                if (inner < 0 || inner >= innerCount) continue;
                sizes[inner] = size;
                flags[inner] = true;
            }

            var composed = useWidth
                ? RegularGridBuilder.GetRowWidths(grid, outer, Math.Max(1, innerCount))
                : RegularGridBuilder.GetColumnHeights(grid, outer, Math.Max(1, innerCount));
            if (!TryDistributeSizesWithOverrides(composed, flags, total, out var error))
            {
                return error;
            }

            localSizes[outer] = composed;
            localFlags[outer] = flags;
        }

        return null;
    }
}
