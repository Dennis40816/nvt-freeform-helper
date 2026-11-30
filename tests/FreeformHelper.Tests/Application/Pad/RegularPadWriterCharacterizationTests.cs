using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class RegularPadWriterCharacterizationTests
{
    [Theory]
    [InlineData(null, -3.5, false)]
    [InlineData(0, double.NaN, false)]
    [InlineData(int.MinValue, double.NegativeInfinity, false)]
    [InlineData(int.MaxValue, double.PositiveInfinity, false)]
    [InlineData(null, -3.5, true)]
    [InlineData(0, double.NaN, true)]
    [InlineData(int.MinValue, double.NegativeInfinity, true)]
    [InlineData(int.MaxValue, double.PositiveInfinity, true)]
    public void MatchWrites_ReplaceAndClearRepeatedlyWithoutChangingOtherState(int? cadId, double score, bool transition)
    {
        var pad = CreatePad();
        var unchanged = (pad.Row, pad.Col, pad.Index, pad.RegularPadId, pad.Polygon, pad.Bounds,
            pad.Area, pad.Centroid, pad.IcIndex, pad.DiffIndex, pad.Freeform);
        for (var repeat = 0; repeat < 2; repeat++)
        {
            if (transition)
            {
                pad.ReplaceMatch(cadId, score);
            }
            else
            {
                pad.MatchedCadPadId = cadId;
                pad.MatchScore = score;
            }
            Assert.Equal(cadId, pad.MatchedCadPadId);
            Assert.Equal(score, pad.MatchScore);
            Assert.Equal(unchanged, (pad.Row, pad.Col, pad.Index, pad.RegularPadId, pad.Polygon, pad.Bounds,
                pad.Area, pad.Centroid, pad.IcIndex, pad.DiffIndex, pad.Freeform));
            pad.MatchedCadPadId = 71;
            pad.MatchScore = 0.75;
            if (transition)
            {
                pad.ClearMatch();
                pad.ClearMatch();
            }
            else
            {
                pad.MatchedCadPadId = null;
                pad.MatchScore = 0;
            }
            Assert.Null(pad.MatchedCadPadId);
            Assert.Equal(0, pad.MatchScore);
            Assert.Equal(unchanged, (pad.Row, pad.Col, pad.Index, pad.RegularPadId, pad.Polygon, pad.Bounds,
                pad.Area, pad.Centroid, pad.IcIndex, pad.DiffIndex, pad.Freeform));
        }
    }

    [Theory]
    [InlineData(FreeformType.None, false)]
    [InlineData(FreeformType.YWay, false)]
    [InlineData((FreeformType)int.MinValue, false)]
    [InlineData((FreeformType)int.MaxValue, false)]
    [InlineData(FreeformType.None, true)]
    [InlineData(FreeformType.YWay, true)]
    [InlineData((FreeformType)int.MinValue, true)]
    [InlineData((FreeformType)int.MaxValue, true)]
    public void FreeformWrites_ReplaceOnlyTheTagWithoutRejectingLegacyValues(FreeformType type, bool transition)
    {
        var pad = CreatePad();
        var unchanged = StateWithoutTag(pad);
        for (var repeat = 0; repeat < 2; repeat++)
        {
            if (transition)
            {
                pad.ApplyFreeform(type);
            }
            else
            {
                pad.Freeform = type;
            }
            Assert.Equal(type, pad.Freeform);
            Assert.Equal(unchanged, StateWithoutTag(pad));
        }
    }

    [Fact]
    public void AutoAssignments_ReplaceMissingTagsThenReplayExplicitNoneWithoutChangingOtherState()
    {
        var first = CreatePad();
        var second = TestGeometryFactory.CreateRegularPad(1, 1, 57, 5, 3, 8, 7, 19, 4);
        second.MatchedCadPadId = 91;
        second.MatchScore = 0.625;
        second.Freeform = FreeformType.YWay;
        var grid = new RegularGrid(2, 2, [2, 5, 8], [-1, 3, 7], [first, second]);
        var before = grid.Pads.Select(StateWithoutTag).ToArray();
        var file = new ProjectFile { FreeformOverrides = new() { [first.Index] = FreeformType.None } };

        FreeformTaggingUseCase.ApplyAutoDetectAssignments(grid, new Dictionary<int, FreeformType>
        {
            [first.Index] = FreeformType.YWay,
            [999] = FreeformType.XYWay,
        });

        Assert.Equal(FreeformType.YWay, first.Freeform);
        Assert.Equal(FreeformType.None, second.Freeform);
        // A pad without an override must keep its tag, so give it one before the replay.
        second.Freeform = FreeformType.XWay;
        PadOverrideService.ApplyFreeformOverrides(file, grid);
        Assert.Equal(FreeformType.None, first.Freeform);
        Assert.Equal(FreeformType.XWay, second.Freeform);
        Assert.Equal(before, grid.Pads.Select(StateWithoutTag).ToArray());
        Assert.Equal(FreeformType.None, file.FreeformOverrides[first.Index]);
    }

    private static RegularPad CreatePad() => new(1, 0, 43, TestGeometryFactory.CreateRect(2, 3, 5, 7))
    {
        IcIndex = int.MinValue,
        DiffIndex = int.MaxValue,
        MatchedCadPadId = -91,
        MatchScore = -0.25,
        Freeform = FreeformType.XYWay,
    };

    private static object StateWithoutTag(RegularPad pad) =>
        (pad.Row, pad.Col, pad.Index, pad.RegularPadId, pad.Polygon, pad.Bounds, pad.Area, pad.Centroid,
            pad.IcIndex, pad.DiffIndex, pad.RegularFwDiffIndex, pad.MatchedCadPadId, pad.MatchScore);
}
