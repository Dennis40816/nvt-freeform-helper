using System.Runtime.CompilerServices;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Provides coarse candidate queries on <see cref="RegularGrid"/> by geometry bounds.
/// </summary>
public static class RegularGridCandidateQuery
{
    private static readonly ConditionalWeakTable<RegularGrid, Lazy<CandidateBounds?>> _gridBounds = new();

    /// <summary>
    /// Returns regular pads whose bounds intersect with <paramref name="bounds"/>.
    /// Shared-edge grids use the original narrowed range; other grids use cached bounds envelopes.
    /// Candidates are then refined by actual rectangle intersection.
    /// </summary>
    public static IEnumerable<RegularPad> QueryByBounds(RegularGrid grid, Rect2 bounds, int padding = 0)
    {
        ArgumentNullException.ThrowIfNull(grid);

        if (grid.Rows <= 0 || grid.Cols <= 0 || grid.Pads.Count == 0)
        {
            yield break;
        }

        var (rowMin, rowMax, colMin, colMax) = GetCandidateRange(grid, bounds, padding);

        for (var row = rowMin; row <= rowMax; row++)
        {
            for (var col = colMin; col <= colMax; col++)
            {
                var pad = grid.GetPad(row, col);
                if (pad.Bounds.Intersects(bounds))
                {
                    yield return pad;
                }
            }
        }
    }

    /// <summary>Returns inclusive zero-based row and column limits for coarse bounds candidates, expanded by nonnegative padding cells. A grid without rows or columns returns maxima of minus one; callers must still check exact intersections.</summary>
    public static (int rowMin, int rowMax, int colMin, int colMax) GetCandidateRange(
        RegularGrid grid,
        Rect2 bounds,
        int padding = 0)
    {
        ArgumentNullException.ThrowIfNull(grid);

        if (grid.Rows <= 0 || grid.Cols <= 0)
        {
            return (0, -1, 0, -1);
        }

        // Geometry is fixed for a grid instance. Lazy ensures even concurrent callers build the index only once.
        var index = _gridBounds.GetValue(grid, static value => new Lazy<CandidateBounds?>(() => BuildCandidateBounds(value))).Value;
        if (index is not null)
        {
            return GetEnvelopeRange(grid, index, bounds, Math.Max(0, padding));
        }

        var safePadding = Math.Max(0, padding);
        var rowMin = GridCellLookup.FindCellIndex(grid.YEdges, bounds.MinY, grid.YEdges.Count - 1) - safePadding;
        var rowMax = GridCellLookup.FindCellIndex(grid.YEdges, bounds.MaxY, grid.YEdges.Count - 1) + safePadding;
        var colMin = GridCellLookup.FindCellIndex(grid.XEdges, bounds.MinX, grid.XEdges.Count - 1) - safePadding;
        var colMax = GridCellLookup.FindCellIndex(grid.XEdges, bounds.MaxX, grid.XEdges.Count - 1) + safePadding;

        rowMin = Math.Clamp(rowMin, 0, grid.Rows - 1);
        rowMax = Math.Clamp(rowMax, 0, grid.Rows - 1);
        colMin = Math.Clamp(colMin, 0, grid.Cols - 1);
        colMax = Math.Clamp(colMax, 0, grid.Cols - 1);

        if (rowMin > rowMax)
        {
            (rowMin, rowMax) = (rowMax, rowMin);
        }

        if (colMin > colMax)
        {
            (colMin, colMax) = (colMax, colMin);
        }

        return (rowMin, rowMax, colMin, colMax);
    }

    private static bool UsesSharedEdges(RegularGrid grid)
    {
        if (grid.XEdges.Count != grid.Cols + 1 || grid.YEdges.Count != grid.Rows + 1 ||
            grid.Pads.Count != grid.Rows * grid.Cols)
        {
            return false;
        }

        for (var row = 0; row < grid.Rows; row++)
        {
            for (var col = 0; col < grid.Cols; col++)
            {
                var expected = new Rect2(grid.XEdges[col], grid.YEdges[row], grid.XEdges[col + 1], grid.YEdges[row + 1]);
                if (grid.GetPad(row, col).Bounds != expected)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static CandidateBounds? BuildCandidateBounds(RegularGrid grid)
    {
        if (UsesSharedEdges(grid))
        {
            return null;
        }

        var left = Enumerable.Repeat(double.PositiveInfinity, grid.Cols).ToArray();
        var right = Enumerable.Repeat(double.NegativeInfinity, grid.Cols).ToArray();
        var bottom = Enumerable.Repeat(double.PositiveInfinity, grid.Rows).ToArray();
        var top = Enumerable.Repeat(double.NegativeInfinity, grid.Rows).ToArray();
        for (var row = 0; row < grid.Rows; row++)
        {
            for (var col = 0; col < grid.Cols; col++)
            {
                var cell = grid.GetPad(row, col).Bounds;
                left[col] = Math.Min(left[col], cell.MinX);
                right[col] = Math.Max(right[col], cell.MaxX);
                bottom[row] = Math.Min(bottom[row], cell.MinY);
                top[row] = Math.Max(top[row], cell.MaxY);
            }
        }
        MakeMonotonic(left, right);
        MakeMonotonic(bottom, top);
        return new CandidateBounds(left, right, bottom, top);
    }

    private static void MakeMonotonic(double[] minimums, double[] maximums)
    {
        for (var i = 1; i < maximums.Length; i++)
        {
            maximums[i] = Math.Max(maximums[i], maximums[i - 1]);
        }
        for (var i = minimums.Length - 2; i >= 0; i--)
        {
            minimums[i] = Math.Min(minimums[i], minimums[i + 1]);
        }
    }

    private static (int rowMin, int rowMax, int colMin, int colMax) GetEnvelopeRange(
        RegularGrid grid, CandidateBounds index, Rect2 bounds, int padding)
    {
        var rowMin = FindInsertionIndex(index.Top, bounds.MinY, afterEqual: false);
        var rowMax = FindInsertionIndex(index.Bottom, bounds.MaxY, afterEqual: true) - 1;
        var colMin = FindInsertionIndex(index.Right, bounds.MinX, afterEqual: false);
        var colMax = FindInsertionIndex(index.Left, bounds.MaxX, afterEqual: true) - 1;

        // An intersecting column c satisfies prefixRight[c] >= cell.MaxX >= bounds.MinX
        // and suffixLeft[c] <= cell.MinX <= bounds.MaxX; the same inequalities hold for rows.
        // An empty projection, or a padded query without any actual cell, must retain DXF's global nearest fallback.
        if (rowMin > rowMax || colMin > colMax ||
            (padding > 0 && !HasIntersectingCell(grid, bounds, rowMin, rowMax, colMin, colMax)))
        {
            return (0, grid.Rows - 1, 0, grid.Cols - 1);
        }

        return (Math.Max(0, rowMin - padding), Math.Min(grid.Rows - 1, rowMax + padding),
            Math.Max(0, colMin - padding), Math.Min(grid.Cols - 1, colMax + padding));
    }

    private static int FindInsertionIndex(double[] values, double coordinate, bool afterEqual)
    {
        var lo = 0;
        var hi = values.Length;
        while (lo < hi)
        {
            var mid = lo + (hi - lo) / 2;
            if (values[mid] < coordinate || (afterEqual && values[mid] == coordinate))
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }
        return lo;
    }

    private static bool HasIntersectingCell(RegularGrid grid, Rect2 bounds, int rowMin, int rowMax, int colMin, int colMax)
    {
        for (var row = rowMin; row <= rowMax; row++)
        {
            for (var col = colMin; col <= colMax; col++)
            {
                var cell = grid.GetPad(row, col).Bounds;
                if (cell.MaxX >= bounds.MinX && cell.MinX <= bounds.MaxX && cell.MaxY >= bounds.MinY && cell.MinY <= bounds.MaxY)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private sealed record CandidateBounds(double[] Left, double[] Right, double[] Bottom, double[] Top);
}
