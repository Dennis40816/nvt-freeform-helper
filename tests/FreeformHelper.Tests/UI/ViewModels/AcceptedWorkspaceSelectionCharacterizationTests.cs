// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class AcceptedWorkspaceSelectionCharacterizationTests
{
    private static readonly int[] _outerCadSelection = [3, 9];

    [AvaloniaFact]
    public async Task CanvasProgrammaticAndRuntimePathsAcceptTheSameDistinctMembershipAsync()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = false };
        var vm = shell.FreeformHelper;
        vm.RegularPads.Add(TestGeometryFactory.CreateRegularPad(0, 0, 40, 0, 0, 10, 10));
        vm.RegularPads.Add(TestGeometryFactory.CreateRegularPad(0, 1, 10, 10, 0, 20, 10));
        var changes = new List<SelectionChangedEventArgs>();
        vm.InteractionState.SelectionChanged += (_, e) => changes.Add(e);

        vm.ApplyCanvasSelection([], [40, 10, 40]);
        AssertMembership(vm, [10, 40]);
        vm.ClearSelectionCommand.Execute(null);
        AssertMembership(vm, []);
        vm.HighlightRegularPadGroup([40, 10, 40]);
        AssertMembership(vm, [10, 40]);
        vm.ClearSelectionCommand.Execute(null);
        AssertMembership(vm, []);
        var response = await new RuntimeQueryUseCase(shell).ExecuteAsync(new RuntimeQueryRequest(
            Version: RuntimeQueryProtocol.Version, Command: "select-regular",
            Args: new Dictionary<string, string> { ["regular-ids"] = "40,10,40" }));

        Assert.True(response.Ok, response.Error?.Message);
        AssertMembership(vm, [10, 40]);
        Assert.Collection(changes,
            change => AssertPayload(change, [10, 40]),
            change => AssertPayload(change, []),
            change => AssertPayload(change, [10, 40]),
            change => AssertPayload(change, []),
            change => AssertPayload(change, [10, 40]));

        vm.QuickFocusQueryText = "REG 40";
        vm.QuickFocusCommand.Execute(null);

        AssertMembership(vm, [40]);
        vm.ClearSelectionCommand.Execute(null);
        AssertMembership(vm, []);
    }

    [AvaloniaFact]
    public void ReentrantSelectionReaderSeesLatestMembershipWithNestedThenOuterPayloads()
    {
        var vm = new FreeformHelperViewModel();
        var observations = new List<(int[] PayloadCad, int[] PayloadRegular, int[] StateCad,
            int[] StateRegular, int[] AcceptedCad, int[] AcceptedRegular, int CadCount, int RegularCount,
            string CadText, string RegularText, string DetailText, string CountText)>();
        vm.InteractionState.SelectionChanged += (_, e) =>
        {
            if (e.CadIds.SequenceEqual(_outerCadSelection))
            {
                vm.ApplyCanvasSelection([7, 5, 11], [70, 50, 90]);
            }
        };
        vm.InteractionState.SelectionChanged += (_, e) => observations.Add((e.CadIds.ToArray(),
            e.RegularIndices.ToArray(), vm.InteractionState.SelectedCadIds.ToArray(),
            vm.InteractionState.SelectedRegularIndices.ToArray(), vm.SelectedCadPadIds.ToArray(),
            vm.SelectedRegularPadIndices.ToArray(), vm.SelectionSummaryResult.CadCount,
            vm.SelectionSummaryResult.RegularCount, vm.CadSelectionText, vm.RegularSelectionText,
            vm.SelectionDetailText, vm.PadInspectorSelectionSummaryText));

        vm.ApplyCanvasSelection([9, 3, 9], [40, 10, 40]);

        Assert.Equal(2, observations.Count);
        Assert.Equal([5, 7, 11], observations[0].PayloadCad);
        Assert.Equal([50, 70, 90], observations[0].PayloadRegular);
        Assert.Equal([3, 9], observations[1].PayloadCad);
        Assert.Equal([10, 40], observations[1].PayloadRegular);
        Assert.All(observations, observation =>
        {
            Assert.Equal([5, 7, 11], observation.StateCad);
            Assert.Equal([50, 70, 90], observation.StateRegular);
            Assert.Equal([5, 7, 11], observation.AcceptedCad);
            Assert.Equal([50, 70, 90], observation.AcceptedRegular);
            Assert.Equal((3, 3), (observation.CadCount, observation.RegularCount));
            Assert.Equal(("CAD: 3 pads.", "Regular: 3 pads.", string.Empty, "6 pads selected"),
                (observation.CadText, observation.RegularText, observation.DetailText, observation.CountText));
        });
    }

    [AvaloniaFact]
    public async Task SizingPreservesBothSelectionsOnlyUntilTheNextOrdinaryRebuildAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        var cad = vm.CadPads.Take(2).Select(static pad => pad.Id).Order().ToArray();
        var regular = vm.RegularPads.Where(static pad => pad.Row == 0 && pad.Col < 2)
            .Select(static pad => pad.Index).Order().ToArray();
        vm.ApplyCanvasSelection(cad, regular);
        var selectedTexts = (vm.CadSelectionText, vm.RegularSelectionText, vm.SelectionDetailText);
        var changes = new List<SelectionChangedEventArgs>();
        vm.InteractionState.SelectionChanged += (_, e) => changes.Add(e);

        vm.ApplySizingToCells([0], [0, 1], 6m, 7m);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(cad, vm.InteractionState.SelectedCadIds);
        Assert.Equal(cad, vm.SelectedCadPadIds.Order());
        Assert.Equal(regular, vm.InteractionState.SelectedRegularIndices);
        Assert.Equal(regular, vm.SelectedRegularPadIndices.Order());
        AssertAgreement(vm, cad, regular);
        Assert.Equal(selectedTexts, (vm.CadSelectionText, vm.RegularSelectionText, vm.SelectionDetailText));
        Assert.Empty(changes);

        vm.ActiveAreaWidth += 1m;
        await vm.WaitForGridRebuildIdleAsync();

        AssertAgreement(vm, [], []);
        Assert.Equal(("CAD: 0 pads.", "Regular: 0 pads.", string.Empty),
            (vm.CadSelectionText, vm.RegularSelectionText, vm.SelectionDetailText));
        Assert.Equal("No selection.", vm.SelectionSummaryResult.SelectedGridRangeSummary);
        AssertPayload(Assert.Single(changes), []);
    }

    [AvaloniaFact]
    public async Task CadCanvasProgrammaticRuntimeAndLocatePublishMatchingSummariesAsync()
    {
        using var shell = new ShellViewModel { IsDevPageAvailable = false };
        var vm = shell.FreeformHelper;
        vm.CadPads.Add(TestGeometryFactory.CreateCadPad(9, "signal", 0, 0, 10, 10));
        vm.CadPads.Add(TestGeometryFactory.CreateCadPad(3, "signal", 10, 0, 20, 10));

        vm.ApplyCanvasSelection([9, 3, 9], []);
        AssertAgreement(vm, [3, 9], []);
        vm.ClearSelectionCommand.Execute(null);
        vm.HighlightCadPadGroup([9, 3, 9]);
        AssertAgreement(vm, [3, 9], []);
        vm.ClearSelectionCommand.Execute(null);
        var response = await new RuntimeQueryUseCase(shell).ExecuteAsync(new RuntimeQueryRequest(
            Version: RuntimeQueryProtocol.Version, Command: "select-cad",
            Args: new Dictionary<string, string> { ["cad-ids"] = "9,3,9" }));

        Assert.True(response.Ok, response.Error?.Message);
        AssertAgreement(vm, [3, 9], []);
        vm.QuickFocusQueryText = "CAD 3";
        vm.QuickFocusCommand.Execute(null);
        AssertAgreement(vm, [3], []);
    }

    [AvaloniaFact]
    public async Task ManualRangeProgrammaticSelectionPublishesMembershipAndRangeSummaryAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        vm.PendingColumnWidth = 0m;
        vm.PendingRowHeight = 0m;
        var regular = vm.RegularPads.Where(static pad => pad.Row == 0 && pad.Col < 2)
            .Select(static pad => pad.Index).Order().ToArray();

        vm.ManualRowsRange = "2";
        vm.ManualColsRange = "0-1";

        AssertAgreement(vm, [], regular);
        Assert.Equal("Regular: Rows 2, Cols 0-1 (2)", vm.RegularSelectionText);
        Assert.Equal(vm.RegularSelectionText, vm.SelectionDetailText);
    }

    private static void AssertMembership(FreeformHelperViewModel vm, int[] expected)
    {
        AssertAgreement(vm, [], expected);
        Assert.Equal(FormattableString.Invariant($"Regular: {expected.Length} pads."), vm.RegularSelectionText);
        Assert.Empty(vm.SelectionDetailText);
    }

    private static void AssertAgreement(FreeformHelperViewModel vm, int[] cad, int[] regular)
    {
        Assert.Equal(cad, vm.SelectedCadPadIds);
        Assert.Equal(cad, vm.InteractionState.SelectedCadIds);
        Assert.Equal(regular, vm.SelectedRegularPadIndices);
        Assert.Equal(regular, vm.InteractionState.SelectedRegularIndices);
        Assert.Equal((cad.Length, regular.Length),
            (vm.SelectionSummaryResult.CadCount, vm.SelectionSummaryResult.RegularCount));
        Assert.Equal(FormattableString.Invariant($"CAD: {cad.Length} pads."), vm.CadSelectionText);
        Assert.Equal(vm.SelectionSummaryResult.CadSelectionText, vm.CadSelectionText);
        Assert.Equal(vm.SelectionSummaryResult.RegularSelectionText, vm.RegularSelectionText);
        Assert.Equal(vm.SelectionSummaryResult.SelectionDetailText, vm.SelectionDetailText);
        var count = cad.Length + regular.Length;
        Assert.Equal(count > 1, vm.HasPadInspectorMultiSelection);
        Assert.Equal(count > 1 ? FormattableString.Invariant($"{count} pads selected") : string.Empty,
            vm.PadInspectorSelectionSummaryText);
    }

    private static void AssertPayload(SelectionChangedEventArgs change, int[] expected)
    {
        Assert.Empty(change.CadIds);
        Assert.Equal(expected, change.RegularIndices);
    }
}
