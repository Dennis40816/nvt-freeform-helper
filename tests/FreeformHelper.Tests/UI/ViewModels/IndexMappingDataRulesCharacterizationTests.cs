// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class IndexMappingDataRulesCharacterizationTests
{
    [Fact]
    public void NoLinksLeaveCoverageEmpty()
    {
        var host = new AssignmentHost();

        var diffs = host.BuildSeeds(out var coverage);

        Assert.Equal(new Dictionary<int, int?> { [101] = null, [102] = null }, diffs);
        Assert.Empty(coverage);
    }

    [Fact]
    public void NoGridLeavesCoverageEmptyEvenWithLinks()
    {
        var host = new AssignmentHost();
        host.Links = PadMatcher.Match(new CadPadSet(host.Pads), host.Grid!).CadToRegular;
        host.Grid = null;

        var diffs = host.BuildSeeds(out var coverage);

        Assert.Equal(new Dictionary<int, int?> { [101] = null, [102] = null }, diffs);
        Assert.Empty(coverage);
    }

    [Fact]
    public void MaskedLinksKeepZeroCoverageForEveryCad()
    {
        var host = new AssignmentHost { Mask = new HashSet<int>() };
        host.Links = PadMatcher.Match(new CadPadSet(host.Pads), host.Grid!).CadToRegular;

        var diffs = host.BuildSeeds(out var coverage);

        Assert.Equal(new Dictionary<int, int?> { [101] = null, [102] = null }, diffs);
        Assert.Equal(new Dictionary<int, double> { [101] = 0, [102] = 0 }, coverage);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IcMapBeforeSeedingMatchesAssignmentOutput(bool withoutGrid)
    {
        var host = new AssignmentHost();
        host.Project.Settings.Grid.CascadeNum = 2;
        host.Project.Settings.Grid.PerIcXChannels = [1, 1];
        host.Grid = withoutGrid ? null : host.Grid;

        var icByCadId = new Dictionary<int, int>();
        Dictionary<int, List<CadOutputFwDiffIndexAssignmentService.RowGroup>> groups =
            CadOutputFwDiffIndexAssignmentService.PrepareRows(host.Pads, host.Grid, host.Project.Settings.Grid, icByCadId).RowsByIc;
        var assignment = CadOutputFwDiffIndexAssignmentService.Assign(host.Pads, host.Grid,
            host.Project.Settings.Grid, CadOutputFwDiffAutoMode.BestMatchDirect, new Dictionary<int, int?>());

        Assert.Equal(new Dictionary<int, int> { [101] = withoutGrid ? 0 : 1, [102] = withoutGrid ? 0 : 1 },
            icByCadId);
        Assert.Equal(icByCadId, assignment.CadIcIndexByCadId);
        Assert.Equal(host.Pads, Assert.Single(groups).Value.SelectMany(static row => row.Pads));
    }

    [Fact]
    public void ExistingPerIcAnchorClearsInvisibleLegacyAnchor()
    {
        var host = new AssignmentHost();
        host.Project.CadOutputFwDiffIndexAnchorCadPadByIc[0] = 102;
        host.Project.CadOutputFwDiffIndexAnchorCadPadId = 999;

        host.Owner.RebuildVisibleDxfIndexMap(host.Pads);

        Assert.Null(host.Project.CadOutputFwDiffIndexAnchorCadPadId);
        Assert.Equal(new Dictionary<int, int> { [0] = 102 }, host.Project.CadOutputFwDiffIndexAnchorCadPadByIc);
    }

    [Fact]
    public void AssignmentCountTextUsesTheMapAfterCsvRepair()
    {
        var host = new AssignmentHost
        {
            Mask = new HashSet<int> { 0, 1 },
            Pads =
            [
                TestGeometryFactory.CreateCadPad(101, "seed", 0, 0, 20, 20),
                TestGeometryFactory.CreateCadPad(102, "repair", 0, 0, 38, 20),
            ],
        };
        host.Links = PadMatcher.Match(new CadPadSet(host.Pads), host.Grid!).CadToRegular;

        host.Owner.RebuildVisibleDxfIndexMap(host.Pads);

        Assert.Equal(new Dictionary<int, int> { [101] = 0, [102] = 1 }, host.Owner.Maps.OutputFwDiffIndexByCadId);
        Assert.Contains(host.Owner.Maps.LatestAssignmentDecisionsByCadId.Values,
            static decision => decision.DecisionSource == CadOutputFwDiffAssignmentDecisionSource.AutoRepaired);
        Assert.Equal("CAD Output FW Diff: 1 auto · 0 override", host.Owner.Step4Index.AssignmentCountText);
    }

    [Fact]
    public void NegativeDecimalShiftTruncatesTowardZeroAndSkipsMissingIds()
    {
        using var culture = TestCulture.UseEnUs();
        var host = new AssignmentHost { SelectedCadIds = [102, 999, 101] };
        host.Owner.Maps.OutputFwDiffIndexByCadId[101] = 10;
        host.Owner.Maps.OutputFwDiffIndexByCadId[102] = 11;
        host.Owner.Step4Index.ShiftDelta = -2.9m;

        host.Owner.OffsetSelectedCadOutputFwDiffIndices();

        Assert.Equal(new Dictionary<int, int> { [101] = 8, [102] = 9 }, host.Project.CadOutputFwDiffIndexOverrides);
        Assert.Equal("Shifted 2 CAD pad(s) by -2. Range 10-11 -> 8-9.", host.Status);
        Assert.False(host.Owner.CanOffsetSelectedCadOutputFwDiffIndices);
    }

    [Fact]
    public void ShiftWithOnlyMissingIdsKeepsTheOutputPadSelectionMessage()
    {
        var host = new AssignmentHost { SelectedCadIds = [999] };

        host.Owner.OffsetSelectedCadOutputFwDiffIndices();

        Assert.Empty(host.Project.CadOutputFwDiffIndexOverrides);
        Assert.Equal("CAD Output FW Diff offset: select CAD output pads first.", host.Status);
    }

    private sealed class AssignmentHost
    {
        public ProjectFile Project { get; } = new();
        public RegularGrid? Grid { get; set; } = TestGeometryFactory.CreateLinearRegularGrid([0, 1], cellWidth: 20, cellHeight: 20);
        public CadPad[] Pads { get; set; } =
        [
            TestGeometryFactory.CreateCadPad(101, "repair", 18, 0, 40, 20),
            TestGeometryFactory.CreateCadPad(102, "seed", 20, 0, 40, 20),
        ];
        public IReadOnlyDictionary<int, IReadOnlyList<PadMatchLink>> Links { get; set; } = new Dictionary<int, IReadOnlyList<PadMatchLink>>();
        public IReadOnlySet<int>? Mask { get; set; }
        public int[] SelectedCadIds { get; set; } = [];
        public string Status { get; private set; } = string.Empty;
        public IndexAssignmentOwner Owner { get; }

        public AssignmentHost()
        {
            Project.Settings.Grid.XChannels = 2;
            Project.Settings.Grid.YChannels = 1;
            var inputs = new IndexAssignmentInputs(() => Project, () => Grid, () => Pads,
                () => Grid?.Pads ?? [], () => Links, () => Mask,
                () => ScanOrder.LeftToRight_BottomToTop, () => SelectedCadIds);
            var ports = new IndexAssignmentPorts(ReadSnapshot, _ => { }, _ => { }, () => { }, () => { }, () => { },
                new(), () => new UndoSuppression().Enter(), (_, _) => { });
            var effects = new IndexMappingEffects(message => Status = message, () => { }, () => { }, () => { },
                (_, _) => { }, (_, _, _, _, _) => false, (_, _) => { }, (_, _) => { });
            Owner = new IndexAssignmentOwner(inputs, ports, effects, new(_ => { }, _ => { }));
            Owner.Settings.CadOutputFwDiffAutoMode = CadOutputFwDiffAutoMode.StrictUnique;
        }

        public Dictionary<int, int?> BuildSeeds(out Dictionary<int, double> coverage) =>
            CadBestMatchSeedService.BuildCadStrictMatchDiffById(Pads, Grid, Links,
                Owner.Maps.IcIndexByCadId, Mask, out coverage);

        private DxfDuplicateGroupInputs ReadSnapshot() => new(Owner.Maps.OutputFwDiffIndexByCadId,
            Owner.Maps.LatestAssignmentDecisionsByCadId, Owner.Maps.IcIndexByCadId, Links, Mask);
    }
}
