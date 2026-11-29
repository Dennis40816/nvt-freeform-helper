// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchEligibilityProjectionBehaviorTests
{

    [Fact]
    public void EvaluateEligibility_MixedFreeforms_UsesLargestOverlapAnchorAndCompatibleVersions()
    {
        using var culture = TestCulture.UseEnUs();
        var grid = TestGeometryFactory.CreateRegularGrid(1, 2, 10, 10, diffIndexSelector: (_, col) => col);
        var cad = TestGeometryFactory.CreateCadPad(7, "PAD", 5, 0, 20, 10);
        foreach (var pad in grid.Pads)
        {
            pad.MatchedCadPadId = cad.Id;
            pad.MatchScore = 1;
        }

        grid.Pads[0].Freeform = FreeformType.XWay;
        grid.Pads[1].Freeform = FreeformType.XYWay;
        var settings = CreateSettings(NotchComputationMode.CadAllocation);
        settings.Notch.ThresholdPercentV22 = 60;
        var generator = new NotchTableGenerator();

        var eligibility = generator.EvaluateCadRowEligibility(cad, grid, settings);
        var table = generator.Generate(new CadPadSet([cad]), grid, settings);

        Assert.False(eligibility.HasRows);
        Assert.Empty(eligibility.EligibleVersions);
        Assert.Equal(0, eligibility.EstimatedRowCount);
        Assert.Equal(1, eligibility.AnchorRegularPadId);
        Assert.Equal("v2.2: freeform not compatible (XYWay)", eligibility.Reason);
        Assert.NotEmpty(table.Rows);
    }

    private static ProjectSettings CreateSettings(NotchComputationMode mode) => new()
    {
        Notch = new NotchSettings
        {
            ComputationMode = mode,
            EnabledVersions = [NotchAlgorithmVersion.V22],
            LinkVersionThresholds = false,
            ThresholdPercentV22 = 0,
        },
    };
}
