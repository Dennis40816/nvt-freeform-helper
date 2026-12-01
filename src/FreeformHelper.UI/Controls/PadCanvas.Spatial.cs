using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Controls;

/// <summary>
/// This partial class of <see cref="PadCanvas"/> is responsible for managing
/// spatial data structures for efficient querying of regular pads.
/// </summary>
public sealed partial class PadCanvas
{
    /// <summary>
    /// Ensures that the <see cref="CadBoundsSpatialIndex"/> is initialized and populated.
    /// This index is used for fast hit-testing and rectangle queries of CAD pads.
    /// </summary>
    private void EnsureCadSpatialIndex()
    {
        if (_cadIndex is not null)
        {
            return;
        }

        if (CadPads is not { Count: > 0 })
        {
            _cadIndex = null;
            return;
        }

        _cadIndex = new CadBoundsSpatialIndex(CadPads);
    }

    /// <summary>
    /// Ensures that the <see cref="RegularSpatialIndex"/> is initialized and populated.
    /// This index is used for fast hit-testing and querying of regular pads.
    /// </summary>
    private void EnsureRegularSpatialIndex()
    {
        // If the index is already built, no need to rebuild.
        if (_regularIndex is not null)
        {
            return;
        }

        // If there are no regular pads, clear the index and return.
        if (RegularPads is not { Count: > 0 })
        {
            _regularIndex = null;
            return;
        }

        // Build a new spatial index from the current collection of regular pads.
        // Some manual sizing modes can produce non-separable row/column boundaries.
        // The current index model assumes separable X/Y edges, so disable it when unsafe.
        var index = new RegularSpatialIndex(RegularPads);
        _regularIndex = index.SupportsExactQueries ? index : null;
    }

    /// <summary>
    /// A spatial index specifically designed for efficiently querying <see cref="RegularPad"/> objects.
    /// It uses a grid-like structure to map world coordinates to pad instances.
    /// </summary>
    internal sealed class RegularSpatialIndex
    {
        // Internal 2D array representing the grid of pads.
        private readonly RegularPad?[,] _grid;
        // Arrays storing the X-coordinates of the vertical grid lines (column edges).
        private readonly double[] _xEdges;
        // Arrays storing the Y-coordinates of the horizontal grid lines (row edges).
        private readonly double[] _yEdges;

        /// <summary>
        /// Gets the number of rows in the spatial index grid.
        /// </summary>
        public int Rows { get; }
        /// <summary>
        /// Gets the number of columns in the spatial index grid.
        /// </summary>
        public int Cols { get; }
        /// <summary>
        /// Gets a value indicating whether this index can answer queries exactly for the current grid geometry.
        /// </summary>
        public bool SupportsExactQueries { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="RegularSpatialIndex"/> class.
        /// Constructs the spatial grid from a flat list of regular pads.
        /// </summary>
        /// <param name="pads">A read-only list of <see cref="RegularPad"/> objects.</param>
        public RegularSpatialIndex(IReadOnlyList<RegularPad> pads)
        {
            // Determine the minimum row and column indices to normalize the grid.
            var minRow = pads.Min(p => p.Row);
            var minCol = pads.Min(p => p.Col);

            // Calculate the dimensions of the internal grid.
            Rows = pads.Max(p => p.Row) - minRow + 1;
            Cols = pads.Max(p => p.Col) - minCol + 1;

            _grid = new RegularPad?[Rows, Cols];
            _xEdges = new double[Cols + 1]; // +1 for the last edge.
            _yEdges = new double[Rows + 1];

            // Temporary arrays to store min/max X/Y coordinates for each column/row,
            // used to derive the grid edges.
            var colMin = Enumerable.Repeat(double.PositiveInfinity, Cols).ToArray();
            var colMax = Enumerable.Repeat(double.NegativeInfinity, Cols).ToArray();
            var rowMin = Enumerable.Repeat(double.PositiveInfinity, Rows).ToArray();
            var rowMax = Enumerable.Repeat(double.NegativeInfinity, Rows).ToArray();

            // Populate the internal grid and update min/max coordinates for edge calculation.
            foreach (var pad in pads)
            {
                var r = pad.Row - minRow; // Normalized row index.
                var c = pad.Col - minCol; // Normalized column index.

                // Bounds check for safety, though pads should typically fit.
                if ((uint)r >= (uint)Rows || (uint)c >= (uint)Cols)
                {
                    continue;
                }

                _grid[r, c] = pad; // Place pad in the grid.

                var b = pad.Bounds;
                // Update min/max bounds for the current column and row.
                colMin[c] = Math.Min(colMin[c], b.MinX);
                colMax[c] = Math.Max(colMax[c], b.MaxX);
                rowMin[r] = Math.Min(rowMin[r], b.MinY);
                rowMax[r] = Math.Max(rowMax[r], b.MaxY);
            }

            SupportsExactQueries = PadSpatialQueryPolicy.ValidateSeparableGrid(
                pads, minRow, minCol, colMin, colMax, rowMin, rowMax);

            // Build _xEdges: The left edge of each column (colMin) and the right edge of the last column (colMax).
            _xEdges[0] = colMin[0];
            for (var c = 1; c < Cols; c++)
            {
                _xEdges[c] = colMin[c];
            }
            _xEdges[Cols] = colMax[Cols - 1]; // Last edge is the right edge of the last column.

            // Build _yEdges: The bottom edge of each row (rowMin) and the top edge of the last row (rowMax).
            _yEdges[0] = rowMin[0];
            for (var r = 1; r < Rows; r++)
            {
                _yEdges[r] = rowMin[r];
            }
            _yEdges[Rows] = rowMax[Rows - 1]; // Last edge is the top edge of the last row.
        }

        /// <summary>
        /// Attempts to find a <see cref="RegularPad"/> at the given world coordinate point.
        /// </summary>
        /// <param name="world">The world coordinate point.</param>
        /// <returns>The <see cref="RegularPad"/> at the point, or <c>null</c> if no pad is found.</returns>
        public RegularPad? TryHit(Point2 world)
        {
            // Find the column index corresponding to the world X-coordinate.
            var col = FindBucket(_xEdges, world.X);
            if (col < 0) return null; // Outside grid horizontally.

            // Find the row index corresponding to the world Y-coordinate.
            var row = FindBucket(_yEdges, world.Y);
            if (row < 0) return null; // Outside grid vertically.

            // Return the pad from the grid at the found (row, col) position.
            return _grid[row, col];
        }

        /// <summary>
        /// Queries the spatial index for all <see cref="RegularPad"/> objects that intersect a given rectangle.
        /// </summary>
        /// <param name="rect">The query rectangle in world coordinates.</param>
        /// <returns>An enumerable collection of intersecting <see cref="RegularPad"/> objects.</returns>
        public IEnumerable<RegularPad> Query(Rect2 rect)
        {
            // Determine the range of columns (c0 to c1) that potentially intersect the query rectangle.
            var c0 = FindFirstCell(_xEdges, rect.MinX);
            var c1 = FindLastCell(_xEdges, rect.MaxX);
            // Determine the range of rows (r0 to r1) that potentially intersect the query rectangle.
            var r0 = FindFirstCell(_yEdges, rect.MinY);
            var r1 = FindLastCell(_yEdges, rect.MaxY);

            // If the ranges are invalid (e.g., max < min), no intersection.
            if (c1 < c0 || r1 < r0)
            {
                yield break;
            }

            // Iterate through the identified grid cells.
            for (var r = r0; r <= r1; r++)
            {
                for (var c = c0; c <= c1; c++)
                {
                    var pad = _grid[r, c];
                    if (pad is null) continue; // Skip empty cells.
                    if (!pad.Bounds.Intersects(rect)) continue; // Refine with actual pad bounds intersection.
                    yield return pad; // Return intersecting pad.
                }
            }
        }

        private static int FindBucket(double[] edges, double v) => PadSpatialQueryPolicy.FindBucket(edges, v);

        private static int FindFirstCell(double[] edges, double min) => PadSpatialQueryPolicy.FindFirstCell(edges, min);

        private static int FindLastCell(double[] edges, double max) => PadSpatialQueryPolicy.FindLastCell(edges, max);
    }
}
