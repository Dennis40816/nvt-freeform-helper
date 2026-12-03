// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// A coarse spatial index for CAD pads. It indexes pad bounds into fixed-size buckets
/// so hit-test and box-select avoid scanning the full CAD set on every interaction.
/// </summary>
public sealed class CadBoundsSpatialIndex
{
    private const double EdgeEpsilon = 1e-9;
    private const int MinAxisBuckets = 8;
    private const int MaxAxisBuckets = 128;

    private readonly IReadOnlyList<CadPad> _allPads;
    private readonly List<CadPad>?[] _buckets;
    private readonly Rect2 _bounds;
    private readonly int _rows;
    private readonly int _cols;
    private readonly double _cellWidth;
    private readonly double _cellHeight;

    /// <summary>Indexes the supplied pad bounds in world coordinates. An empty list produces an empty index.</summary>
    public CadBoundsSpatialIndex(IReadOnlyList<CadPad> pads)
    {
        _allPads = pads;
        _bounds = PadSpatialQueryPolicy.BuildBounds(pads);

        if (pads.Count == 0 || _bounds.Width <= EdgeEpsilon || _bounds.Height <= EdgeEpsilon)
        {
            _rows = 1;
            _cols = 1;
            _cellWidth = Math.Max(_bounds.Width, EdgeEpsilon);
            _cellHeight = Math.Max(_bounds.Height, EdgeEpsilon);
            _buckets = new List<CadPad>?[1];
            if (pads.Count > 0)
            {
                _buckets[0] = pads.ToList();
            }

            return;
        }

        var axisTarget = Math.Clamp((int)Math.Ceiling(Math.Sqrt(pads.Count)), MinAxisBuckets, MaxAxisBuckets);
        var aspect = Math.Clamp(_bounds.Width / Math.Max(_bounds.Height, EdgeEpsilon), 0.25, 4.0);
        _cols = Math.Clamp((int)Math.Round(axisTarget * Math.Sqrt(aspect)), MinAxisBuckets, MaxAxisBuckets);
        _rows = Math.Clamp((int)Math.Round(axisTarget / Math.Sqrt(aspect)), MinAxisBuckets, MaxAxisBuckets);
        _cellWidth = Math.Max(_bounds.Width / _cols, EdgeEpsilon);
        _cellHeight = Math.Max(_bounds.Height / _rows, EdgeEpsilon);
        _buckets = new List<CadPad>?[_rows * _cols];

        foreach (var pad in pads)
        {
            var bounds = pad.Bounds;
            var minCol = GetColumn(bounds.MinX);
            var maxCol = GetColumn(bounds.MaxX);
            var minRow = GetRow(bounds.MinY);
            var maxRow = GetRow(bounds.MaxY);
            for (var row = minRow; row <= maxRow; row++)
            {
                for (var col = minCol; col <= maxCol; col++)
                {
                    AddBucketPad(row, col, pad);
                }
            }
        }
    }

    /// <summary>Returns coarse candidates near a world point; callers must check each polygon for an exact hit.</summary>
    public IEnumerable<CadPad> Query(Point2 world)
    {
        if (_allPads.Count == 0 || !_bounds.Contains(world))
        {
            yield break;
        }

        if (_rows == 1 && _cols == 1)
        {
            foreach (var pad in _allPads)
            {
                yield return pad;
            }

            yield break;
        }

        var row = GetRow(world.Y);
        var col = GetColumn(world.X);
        var bucket = _buckets[(row * _cols) + col];
        if (bucket is null)
        {
            yield break;
        }

        foreach (var pad in bucket)
        {
            yield return pad;
        }
    }

    /// <summary>Returns pads whose bounds intersect the world rectangle, with each pad ID returned once.</summary>
    public IEnumerable<CadPad> Query(Rect2 worldRect)
    {
        if (_allPads.Count == 0 || !_bounds.Intersects(worldRect))
        {
            yield break;
        }

        if (_rows == 1 && _cols == 1)
        {
            foreach (var pad in _allPads)
            {
                if (pad.Bounds.Intersects(worldRect))
                {
                    yield return pad;
                }
            }

            yield break;
        }

        var minCol = GetColumn(worldRect.MinX);
        var maxCol = GetColumn(worldRect.MaxX);
        var minRow = GetRow(worldRect.MinY);
        var maxRow = GetRow(worldRect.MaxY);
        var seenPadIds = new HashSet<int>();
        for (var row = minRow; row <= maxRow; row++)
        {
            for (var col = minCol; col <= maxCol; col++)
            {
                var bucket = _buckets[(row * _cols) + col];
                if (bucket is null)
                {
                    continue;
                }

                foreach (var pad in bucket)
                {
                    if (!seenPadIds.Add(pad.Id))
                    {
                        continue;
                    }

                    if (pad.Bounds.Intersects(worldRect))
                    {
                        yield return pad;
                    }
                }
            }
        }
    }

    private void AddBucketPad(int row, int col, CadPad pad)
    {
        var idx = (row * _cols) + col;
        var bucket = _buckets[idx];
        if (bucket is null)
        {
            bucket = new List<CadPad>();
            _buckets[idx] = bucket;
        }

        bucket.Add(pad);
    }

    private int GetColumn(double x) => PadSpatialQueryPolicy.GetColumn(x, _bounds, _cols, _cellWidth);

    private int GetRow(double y) => PadSpatialQueryPolicy.GetRow(y, _bounds, _rows, _cellHeight);
}
