// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Export;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfAssignmentConflictBehaviorTests
{
    [AvaloniaFact]
    public async Task StrictUniqueUnassignedPadDoesNotSuggestTheDiffHeldByItsNeighbourAsync()
    {
        using var files = new LoadingModeTestScope();
        var model = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("first", 0, 0, 10, 20), ("second", 0, 0, 15, 20));
        model.CadOutputFwDiffAutoMode = CadOutputFwDiffAutoMode.StrictUnique;

        await model.MatchCommand.ExecuteAsync(null);

        var snapshot = FreeformHelperViewModelPrivateAccess.BuildWorkflowDataSnapshot(model);
        var assigned = Assert.Single(snapshot.CadOutputFwDiffIndexByCadId);
        var unassigned = Assert.Single(model.CadPads, pad => pad.Id != assigned.Key);
        Assert.Equal(0, assigned.Value);
        Assert.Equal(snapshot.CadIcIndexByCadId[assigned.Key], snapshot.CadIcIndexByCadId[unassigned.Id]);
        Assert.Empty(Assert.IsType<CadOutputFwDiffIndexMap>(snapshot.CadOutputFwDiffIndexByCadId).Conflicts);
        var decision = snapshot.CadOutputFwDiffAssignmentDecisionsByCadId[unassigned.Id];
        Assert.Null(decision.CurrentPrimaryDiffIndex);
        Assert.Equal(0, Assert.Single(decision.GeometryCandidates).DiffIndex);
        Assert.Null(decision.RepairSuggestionDiffIndex);
    }

    [AvaloniaFact]
    public async Task MatchCsvRepairResolvesDuplicateBeforeConflictResolutionAsync()
    {
        using var files = new LoadingModeTestScope();
        var model = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("first", 0, 0, 30, 20), ("second", 0, 0, 35, 20));
        var maskPath = files.PathFor("mask.csv");
        TestFiles.WriteText(maskPath, "Xch:\"2\",Ych:\"1\"\ntimestamp(0:0:0),DiffData,10,10\n");
        model.PickOpenRegularVisibilityMaskPathAsync = () => Task.FromResult<string?>(maskPath);
        await model.ImportRegularVisibilityMaskCommand.ExecuteAsync(null);
        await model.MatchCommand.ExecuteAsync(null);

        var first = Assert.Single(model.CadPads, static pad => pad.Layer == "first");
        var second = Assert.Single(model.CadPads, static pad => pad.Layer == "second");
        Assert.True(model.TryGetCadOutputFwDiffIndex(first.Id, out var firstDiff));
        Assert.True(model.TryGetCadOutputFwDiffIndex(second.Id, out var secondDiff));
        Assert.Equal(1, firstDiff);
        Assert.Equal(0, secondDiff);
        Assert.Contains("unresolved=0", model.CadOutputFwDiffAssignmentSummary, StringComparison.Ordinal);
        Assert.False(model.HasStep4DuplicateDiffGroups);
        var snapshot = FreeformHelperViewModelPrivateAccess.BuildWorkflowDataSnapshot(model);
        Assert.Empty(Assert.IsType<CadOutputFwDiffIndexMap>(snapshot.CadOutputFwDiffIndexByCadId).Conflicts);
        Assert.Equal(CadOutputFwDiffAssignmentDecisionSource.AutoRepaired,
            snapshot.CadOutputFwDiffAssignmentDecisionsByCadId[first.Id].DecisionSource);
        Assert.Equal(1, snapshot.CadOutputFwDiffAssignmentDecisionsByCadId[first.Id].CurrentPrimaryDiffIndex);
        Assert.Equal(0, snapshot.CadOutputFwDiffAssignmentDecisionsByCadId[second.Id].CurrentPrimaryDiffIndex);

        var grid = FreeformHelperViewModelPrivateAccess.Grid(model)!;
        foreach (var regular in grid.Pads)
        {
            regular.Freeform = FreeformType.XWay;
        }
        var settings = FreeformHelperViewModelPrivateAccess.ProjectFile(model).Settings;
        var cad = new CadPadSet(model.CadPads);
        foreach (var version in new[] { NotchAlgorithmVersion.V21, NotchAlgorithmVersion.V22 })
        {
            settings.Notch.EnabledVersions = [version];
            var generator = new NotchTableGenerator();
            var expected = generator.Generate(cad, grid, settings,
                cadOutputFwDiffIndexByCadId: new Dictionary<int, int> { [first.Id] = 1, [second.Id] = 0 });
            var actual = generator.Generate(cad, grid, settings, cadOutputFwDiffIndexByCadId: snapshot.CadOutputFwDiffIndexByCadId);
            Assert.Equal(expected.Rows.Select(static row => row.Values), actual.Rows.Select(static row => row.Values));
            Assert.Equal(NotchTableExporter.ExportAsCInitializer(expected, cad, grid, settings),
                NotchTableExporter.ExportAsCInitializer(actual, cad, grid, settings));
        }
    }

    [AvaloniaFact]
    public async Task ConflictInOneIcKeepsTheCsvRepairDecisionOfAnotherIcAsync()
    {
        using var files = new LoadingModeTestScope();
        var model = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("repaired", 0, 0, 15, 20), ("kept", 0, 0, 17.5, 20), ("loser", 20, 0, 22.5, 20), ("winner", 20, 0, 27.5, 20));
        model.CascadeNum = 2;
        model.ActiveAreaWidth = 30;
        model.CascadeIcSettings[0].XChannels = 2;
        model.CascadeIcSettings[1].XChannels = 1;
        model.CascadeIcSettings[1].YChannels = 1;
        await FreeformHelperViewModelTests.WaitForGridRebuildAsync(model);
        var maskPath = files.PathFor("mask.csv");
        TestFiles.WriteText(maskPath, "Xch:\"3\",Ych:\"1\"\ntimestamp(0:0:0),DiffData,10,10,10\n");
        model.PickOpenRegularVisibilityMaskPathAsync = () => Task.FromResult<string?>(maskPath);
        await model.ImportRegularVisibilityMaskCommand.ExecuteAsync(null);
        await model.MatchCommand.ExecuteAsync(null);

        var repaired = Assert.Single(model.CadPads, static pad => pad.Layer == "repaired").Id;
        var loser = Assert.Single(model.CadPads, static pad => pad.Layer == "loser").Id;
        var snapshot = FreeformHelperViewModelPrivateAccess.BuildWorkflowDataSnapshot(model);

        Assert.Equal(loser, Assert.Single(Assert.IsType<CadOutputFwDiffIndexMap>(snapshot.CadOutputFwDiffIndexByCadId).Conflicts).CadPadId);
        Assert.True(model.TryGetCadOutputFwDiffIndex(repaired, out var repairedDiff));
        Assert.Equal(1, repairedDiff);
        Assert.Equal(CadOutputFwDiffAssignmentDecisionSource.AutoRepaired,
            snapshot.CadOutputFwDiffAssignmentDecisionsByCadId[repaired].DecisionSource);
    }

    [AvaloniaFact]
    public async Task DecisionsAfterConflictResolutionDoNotSuggestAnOccupiedDiffAsync()
    {
        using var files = new LoadingModeTestScope();
        var model = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("loser", 0, 0, 10, 20), ("holder", 0, 0, 15, 20), ("neighbour", 10, 0, 40, 20));
        var maskPath = files.PathFor("mask.csv");
        TestFiles.WriteText(maskPath, "Xch:\"2\",Ych:\"1\"\ntimestamp(0:0:0),DiffData,10,10\n");
        model.PickOpenRegularVisibilityMaskPathAsync = () => Task.FromResult<string?>(maskPath);
        await model.ImportRegularVisibilityMaskCommand.ExecuteAsync(null);
        await model.MatchCommand.ExecuteAsync(null);

        var loser = Assert.Single(model.CadPads, static pad => pad.Layer == "loser").Id;
        var neighbour = Assert.Single(model.CadPads, static pad => pad.Layer == "neighbour").Id;
        var snapshot = FreeformHelperViewModelPrivateAccess.BuildWorkflowDataSnapshot(model);

        Assert.Equal(loser, Assert.Single(Assert.IsType<CadOutputFwDiffIndexMap>(snapshot.CadOutputFwDiffIndexByCadId).Conflicts).CadPadId);
        Assert.Null(snapshot.CadOutputFwDiffAssignmentDecisionsByCadId[loser].CurrentPrimaryDiffIndex);
        Assert.Equal(1, snapshot.CadOutputFwDiffAssignmentDecisionsByCadId[neighbour].CurrentPrimaryDiffIndex);
        Assert.Null(snapshot.CadOutputFwDiffAssignmentDecisionsByCadId[neighbour].RepairSuggestionDiffIndex);
    }

    // The pad that loses its diff leaves its row short of one active diff. That row must not
    // then suggest a diff which a manual override already holds.
    [AvaloniaFact]
    public async Task RowShiftSuggestionAfterConflictResolutionDoesNotNameAHeldDiffAsync()
    {
        using var files = new LoadingModeTestScope();
        var dxfPath = files.PathFor("input.dxf");
        TestFiles.WriteText(dxfPath, BuildDxf(
            ("loser", [(0, 0), (8, 0), (8, 10), (0, 10)]),
            ("neighbour", [(8, 2), (20, 2), (20, 0), (30, 0), (30, 10), (8, 10)]),
            ("manual", [(20, 10), (30, 10), (30, 20), (20, 20)])));
        var model = files.CreateViewModel();
        using (FreeformHelperViewModelPrivateAccess.UndoSuppression(model).Enter())
        {
            model.PickOpenDxfPathAsync = () => Task.FromResult<string?>(dxfPath);
            model.ActiveAreaWidth = 30;
            model.ActiveAreaHeight = 20;
            model.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
            model.GridPaddingPercent = 0;
            model.RecalcBoundsOnLayerFilter = false;
            model.SelectedScanOrder = ScanOrder.LeftToRight_BottomToTop;
            model.CadOutputFwDiffAutoMode = CadOutputFwDiffAutoMode.BestMatchDirect;
            model.AutoReplayStep2AfterProjectLoad = false;
            model.NotchPreviewAutoPlayEnabled = false;
            var cascade = Assert.Single(model.CascadeIcSettings);
            cascade.XChannels = 3;
            cascade.YChannels = 2;
        }

        await FreeformHelperViewModelTests.WaitForGridRebuildAsync(model);
        await model.OpenDxfCommand.ExecuteAsync(null);
        await FreeformHelperViewModelTests.WaitForGridRebuildAsync(model);
        var loser = Assert.Single(model.CadPads, static pad => pad.Layer == "loser").Id;
        var neighbour = Assert.Single(model.CadPads, static pad => pad.Layer == "neighbour").Id;
        var manual = Assert.Single(model.CadPads, static pad => pad.Layer == "manual").Id;
        model.SetCadOutputFwDiffIndexOverride(manual, 0);
        var maskPath = files.PathFor("mask.csv");
        // The second CSV row is the bottom grid row, so this turns off diff 2.
        TestFiles.WriteText(maskPath, "Xch:\"3\",Ych:\"2\"\ntimestamp(0:0:0),DiffData,10,10,10\n10,10,0\n");
        model.PickOpenRegularVisibilityMaskPathAsync = () => Task.FromResult<string?>(maskPath);
        await model.ImportRegularVisibilityMaskCommand.ExecuteAsync(null);
        await model.MatchCommand.ExecuteAsync(null);

        var snapshot = FreeformHelperViewModelPrivateAccess.BuildWorkflowDataSnapshot(model);
        Assert.Equal(loser, Assert.Single(Assert.IsType<CadOutputFwDiffIndexMap>(snapshot.CadOutputFwDiffIndexByCadId).Conflicts).CadPadId);
        Assert.True(model.TryGetCadOutputFwDiffIndex(manual, out var manualDiff));
        Assert.Equal(0, manualDiff);
        Assert.True(model.TryGetCadOutputFwDiffIndex(neighbour, out var neighbourDiff));
        Assert.Equal(1, neighbourDiff);
        var decision = snapshot.CadOutputFwDiffAssignmentDecisionsByCadId[neighbour];
        Assert.Equal(2, decision.RawSeed.BestMatchFwDiffIndex);
        Assert.Equal(1, decision.MaskedSeed.BestMatchFwDiffIndex);
        Assert.Null(decision.RepairSuggestionDiffIndex);
    }

    private static string BuildDxf(params (string Layer, (double X, double Y)[] Points)[] pads)
    {
        var lines = new List<string> { "0", "SECTION", "2", "ENTITIES" };
        foreach (var (layer, points) in pads)
        {
            lines.AddRange(["0", "LWPOLYLINE", "8", layer, "70", "1", "90", points.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
            foreach (var (x, y) in points)
            {
                lines.AddRange(["10", x.ToString(System.Globalization.CultureInfo.InvariantCulture), "20", y.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
            }
        }

        lines.AddRange(["0", "ENDSEC", "0", "EOF"]);
        return string.Join("\r\n", lines) + "\r\n";
    }

    [AvaloniaTheory]
    [InlineData(CadOutputFwDiffAutoMode.BestMatchDirect)]
    public async Task MatchReportsLowerCoveragePadAsUnresolvedAndManualOverrideWinsAsync(CadOutputFwDiffAutoMode mode)
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new LoadingModeTestScope();
        var model = await DxfCharacterizationWorkspace.OpenAsync(files, false,
            ("smaller", 0, 0, 5, 10), ("larger", 0, 0, 15, 10), ("other", 30, 0, 40, 20));
        model.CadOutputFwDiffAutoMode = mode;
        await model.MatchCommand.ExecuteAsync(null);
        var smaller = Assert.Single(model.CadPads, static pad => pad.Layer == "smaller");
        var larger = Assert.Single(model.CadPads, static pad => pad.Layer == "larger");

        Assert.False(model.TryGetCadOutputFwDiffIndex(smaller.Id, out _));
        Assert.True(model.TryGetCadOutputFwDiffIndex(larger.Id, out var diff));
        Assert.Contains("autoConflict=1", model.CadOutputFwDiffAssignmentSummary, StringComparison.Ordinal);
        Assert.EndsWith(" · 1 unresolved", model.Step4Index.AssignmentCountText, StringComparison.Ordinal);
        Assert.False(model.HasStep4DuplicateDiffGroups);

        model.SetCadOutputFwDiffIndexOverride(smaller.Id, diff);

        Assert.True(model.TryGetCadOutputFwDiffIndex(smaller.Id, out var manualDiff));
        Assert.Equal(diff, manualDiff);
        Assert.False(model.TryGetCadOutputFwDiffIndex(larger.Id, out _));
        Assert.EndsWith(" · 1 unresolved", model.Step4Index.AssignmentCountText, StringComparison.Ordinal);
    }
}
