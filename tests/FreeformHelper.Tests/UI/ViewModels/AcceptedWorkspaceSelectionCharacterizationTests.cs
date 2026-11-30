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
        vm.HighlightRegularPadGroup([40, 10, 40]);
        AssertMembership(vm, [10, 40]);
        vm.ClearSelectionCommand.Execute(null);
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
    }

    [AvaloniaFact]
    public void ReentrantSelectionReaderSeesLatestMembershipWithNestedThenOuterPayloads()
    {
        var vm = new FreeformHelperViewModel();
        var observations = new List<(int[] PayloadCad, int[] PayloadRegular, int[] StateCad,
            int[] StateRegular, int[] AcceptedCad, int[] AcceptedRegular)>();
        vm.InteractionState.SelectionChanged += (_, e) =>
        {
            if (e.CadIds.SequenceEqual(_outerCadSelection))
            {
                vm.ApplyCanvasSelection([7, 5], [70, 50]);
            }
        };
        vm.InteractionState.SelectionChanged += (_, e) => observations.Add((e.CadIds.ToArray(),
            e.RegularIndices.ToArray(), vm.InteractionState.SelectedCadIds.ToArray(),
            vm.InteractionState.SelectedRegularIndices.ToArray(), vm.SelectedCadPadIds.Order().ToArray(),
            vm.SelectedRegularPadIndices.Order().ToArray()));

        vm.ApplyCanvasSelection([9, 3, 9], [40, 10, 40]);

        Assert.Equal(2, observations.Count);
        Assert.Equal([5, 7], observations[0].PayloadCad);
        Assert.Equal([50, 70], observations[0].PayloadRegular);
        Assert.Equal([3, 9], observations[1].PayloadCad);
        Assert.Equal([10, 40], observations[1].PayloadRegular);
        Assert.All(observations, observation =>
        {
            Assert.Equal([5, 7], observation.StateCad);
            Assert.Equal([50, 70], observation.StateRegular);
            Assert.Equal([5, 7], observation.AcceptedCad);
            Assert.Equal([50, 70], observation.AcceptedRegular);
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
        var changes = new List<SelectionChangedEventArgs>();
        vm.InteractionState.SelectionChanged += (_, e) => changes.Add(e);

        vm.ApplySizingToCells([0], [0, 1], 6m, 7m);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Equal(cad, vm.InteractionState.SelectedCadIds);
        Assert.Equal(cad, vm.SelectedCadPadIds.Order());
        Assert.Equal(regular, vm.InteractionState.SelectedRegularIndices);
        Assert.Equal(regular, vm.SelectedRegularPadIndices.Order());
        Assert.Empty(changes);

        vm.ActiveAreaWidth += 1m;
        await vm.WaitForGridRebuildIdleAsync();

        AssertMembership(vm, []);
        AssertPayload(Assert.Single(changes), []);
    }

    private static void AssertMembership(FreeformHelperViewModel vm, int[] expected)
    {
        Assert.Empty(vm.SelectedCadPadIds);
        Assert.Empty(vm.InteractionState.SelectedCadIds);
        Assert.Equal(expected, vm.SelectedRegularPadIndices.Order());
        Assert.Equal(expected, vm.InteractionState.SelectedRegularIndices);
    }

    private static void AssertPayload(SelectionChangedEventArgs change, int[] expected)
    {
        Assert.Empty(change.CadIds);
        Assert.Equal(expected, change.RegularIndices);
    }
}
