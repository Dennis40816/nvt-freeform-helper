// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CascadeIcLayoutNormalizationBehaviorTests
{
    private static readonly int[] _expectedXChannels = [16, 16];
    private static readonly int[] _expectedYChannels = [10, 10];

    [Fact]
    public void Build_MissingIcDetails_UsesFallbackChannelsForEachIc()
    {
        var layout = CascadeIcLayoutService.Build(2, 16, 10, null, Array.Empty<int>());

        Assert.Equal(
            new[] { new CascadeIcLayoutRow(1, 16, 10), new CascadeIcLayoutRow(2, 16, 10) },
            layout.Rows);
        Assert.Equal(_expectedXChannels, layout.PerIcXChannels);
        Assert.Equal(_expectedYChannels, layout.PerIcYChannels);
        Assert.Equal(32, layout.TotalXChannels);
        Assert.Equal(10, layout.TotalYChannels);
    }

    [Fact]
    public void Build_NonPositiveDetails_NormalizesChannelsOnBothAxes()
    {
        var layout = CascadeIcLayoutService.Build(2, 16, 10, [0, 16], [10, -2]);

        Assert.Equal(
            new[] { new CascadeIcLayoutRow(1, 1, 10), new CascadeIcLayoutRow(2, 16, 1) },
            layout.Rows);
    }
}
