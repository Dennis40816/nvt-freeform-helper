// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class ProjectOverrideSaveCharacterizationTests
{
    [Fact]
    public void Capture_KeepsExplicitNoneAndCurrentAssignmentsInPadOrder()
    {
        var pads = new[] { Pad(3, FreeformType.YWay), Pad(1, FreeformType.None), Pad(2, FreeformType.None), Pad(4, FreeformType.None) };
        var grid = new RegularGrid(1, 4, [0, 1, 2, 3, 4], [0, 1], pads);
        var file = new ProjectFile { FreeformOverrides = new() { [1] = FreeformType.None, [2] = FreeformType.XWay, [99] = FreeformType.YWay } };
        var previous = file.FreeformOverrides;
        var values = new Dictionary<int, double> { [8] = 2.5, [7] = -1 };

        PadOverrideService.Capture(file, grid, values);

        Assert.Equal<int>([3, 1], file.FreeformOverrides.Keys);
        Assert.Equal<FreeformType>([FreeformType.YWay, FreeformType.None], file.FreeformOverrides.Values);
        Assert.Equal(FreeformType.XWay, previous[2]);
        Assert.Equal(FreeformType.YWay, previous[99]);
        Assert.Equal(values, file.CadPadCustomValues);
        values[8] = 100;
        Assert.Equal(2.5, file.CadPadCustomValues[8]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Capture_NoGridPreservesOverridesButEmptyGridClearsThem(bool hasGrid)
    {
        var file = new ProjectFile { FreeformOverrides = new() { [9] = FreeformType.None }, CadPadCustomValues = new() { [8] = 2.5 } };
        var previous = file.FreeformOverrides;
        var grid = hasGrid ? new RegularGrid(0, 0, [0], [0], []) : null;

        PadOverrideService.Capture(file, grid, new Dictionary<int, double>());

        Assert.Empty(file.CadPadCustomValues);
        if (hasGrid)
        {
            Assert.Empty(file.FreeformOverrides);
            Assert.NotSame(previous, file.FreeformOverrides);
        }
        else
        {
            Assert.Same(previous, file.FreeformOverrides);
            Assert.Equal(FreeformType.None, Assert.Single(file.FreeformOverrides).Value);
        }
    }

    private static RegularPad Pad(int index, FreeformType type)
    {
        var pad = new RegularPad(0, index, index, new Polygon2([new(0, 0), new(1, 0), new(1, 1), new(0, 1)]));
        pad.ApplyFreeform(type);
        return pad;
    }
}
