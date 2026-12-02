// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SelectionMembershipNotificationCharacterizationTests
{
    private static readonly int[] _outerCad = [3, 9];
    private static readonly int[] _outerRegular = [10, 40];
    private static readonly int[] _nestedCad = [5, 7, 11];
    private static readonly int[] _nestedRegular = [50, 70, 90];

    [AvaloniaFact]
    public void EveryNotificationSeesAcceptedMembershipBeforeTheSummaryIsReplaced()
    {
        var vm = new FreeformHelperViewModel();
        var initial = vm.SelectionSummaryResult;
        var observations = RecordNotifications(vm);

        vm.ApplyCanvasSelection([9, 3, 9], [40, 10, 40]);

        Assert.NotEmpty(observations);
        Assert.All(observations, observation => AssertMembership(observation, _outerCad, _outerRegular));
        Assert.Equal(("changing", nameof(vm.SelectionSummaryResult)),
            (observations[0].Phase, observations[0].Name));
        Assert.Same(initial, observations[0].Summary);
        AssertSummary(observations[0], 0);
        Assert.All(observations.Skip(1), observation => AssertSummary(observation, 2));
        Assert.Equal("selection", observations[^1].Phase);
        Assert.All(observations.SkipLast(1), observation => Assert.Same(vm, observation.Sender));
        Assert.Same(vm.InteractionState, observations[^1].Sender);
    }

    [AvaloniaFact]
    public void ReentrantSummaryChangingKeepsNestedMembershipButOuterSummaryWins()
    {
        var vm = new FreeformHelperViewModel();
        var observations = RecordNotifications(vm);
        ReenterOnNotification(vm, "changing", nameof(vm.SelectionSummaryResult));

        vm.InteractionState.SetSelection(_outerCad, _outerRegular);

        AssertMembership(observations[0], _outerCad, _outerRegular);
        AssertSummary(observations[0], 0);
        AssertSummary(observations[1], 0);
        Assert.All(observations.Skip(1), observation => AssertMembership(observation, _nestedCad, _nestedRegular));
        var nestedDelivery = observations.FindIndex(static observation => observation.Phase == "selection");
        Assert.True(nestedDelivery > 1);
        Assert.All(observations.Skip(2).Take(nestedDelivery - 1), observation => AssertSummary(observation, 3));
        Assert.All(observations.Skip(nestedDelivery + 1), observation => AssertSummary(observation, 2));
        Assert.Equal(2, observations.Count(static observation => observation.Phase == "selection"));
        Assert.Equal("selection", observations[^1].Phase);
        Assert.Equal((2, 2), (vm.SelectionSummaryResult.CadCount, vm.SelectionSummaryResult.RegularCount));
        Assert.Equal("6 pads selected", vm.PadInspectorSelectionSummaryText);
    }

    [AvaloniaFact]
    public void ReentrantTextChangedKeepsNestedMembershipAndSummaryThroughOuterNotifications()
    {
        var vm = new FreeformHelperViewModel();
        var observations = RecordNotifications(vm);
        ReenterOnNotification(vm, "changed", nameof(vm.CadSelectionText));

        vm.InteractionState.SetSelection(_outerCad, _outerRegular);

        Assert.Equal(("changed", nameof(vm.CadSelectionText)),
            (observations[1].Phase, observations[1].Name));
        Assert.All(observations.Take(2), observation => AssertMembership(observation, _outerCad, _outerRegular));
        AssertSummary(observations[0], 0);
        AssertSummary(observations[1], 2);
        Assert.Equal(("changing", nameof(vm.SelectionSummaryResult)),
            (observations[2].Phase, observations[2].Name));
        AssertSummary(observations[2], 2);
        Assert.All(observations.Skip(2), observation => AssertMembership(observation, _nestedCad, _nestedRegular));
        Assert.All(observations.Skip(3), observation => AssertSummary(observation, 3));
        Assert.Equal(2, observations.Count(static observation => observation.Phase == "selection"));
        Assert.Equal("selection", observations[^1].Phase);
        Assert.Equal((3, 3), (vm.SelectionSummaryResult.CadCount, vm.SelectionSummaryResult.RegularCount));
    }

    private static List<Observation> RecordNotifications(FreeformHelperViewModel vm)
    {
        var observations = new List<Observation>();
        vm.PropertyChanging += (sender, args) => observations.Add(Capture(vm, sender, "changing", args.PropertyName));
        vm.PropertyChanged += (sender, args) => observations.Add(Capture(vm, sender, "changed", args.PropertyName));
        // This subscriber runs after the root's accepted-selection handler, including during nested publication.
        vm.InteractionState.SelectionChanged += (sender, _) => observations.Add(Capture(vm, sender, "selection", null));
        return observations;
    }

    private static void ReenterOnNotification(FreeformHelperViewModel vm, string targetPhase, string targetName)
    {
        var reentered = false;
        vm.PropertyChanging += (_, args) => OnNotification("changing", args.PropertyName);
        vm.PropertyChanged += (_, args) => OnNotification("changed", args.PropertyName);

        void OnNotification(string phase, string? name)
        {
            if (!reentered && string.Equals(phase, targetPhase, StringComparison.Ordinal) &&
                string.Equals(name, targetName, StringComparison.Ordinal))
            {
                reentered = true;
                vm.InteractionState.SetSelection(_nestedCad, _nestedRegular);
            }
        }
    }

    private static Observation Capture(FreeformHelperViewModel vm, object? sender, string phase, string? name) =>
        new(sender, phase, name, vm.SelectedCadPadIds.ToArray(), vm.SelectedRegularPadIndices.ToArray(),
            vm.InteractionState.SelectedCadIds.ToArray(), vm.InteractionState.SelectedRegularIndices.ToArray(),
            vm.PadInspectorSelectionSummaryText, vm.SelectionSummaryResult,
            vm.CadSelectionText, vm.RegularSelectionText, vm.SelectionDetailText);

    private static void AssertMembership(Observation observation, int[] cad, int[] regular)
    {
        Assert.Equal(cad, observation.Cad);
        Assert.Equal(regular, observation.Regular);
        Assert.Equal(cad, observation.StateCad);
        Assert.Equal(regular, observation.StateRegular);
        Assert.Equal(FormattableString.Invariant($"{cad.Length + regular.Length} pads selected"), observation.CountText);
    }

    private static void AssertSummary(Observation observation, int countPerKind)
    {
        Assert.Equal((countPerKind, countPerKind), (observation.Summary.CadCount, observation.Summary.RegularCount));
        Assert.Equal(FormattableString.Invariant($"CAD: {countPerKind} pads."), observation.CadText);
        Assert.Equal(FormattableString.Invariant($"Regular: {countPerKind} pads."), observation.RegularText);
        Assert.Empty(observation.DetailText);
    }

    private sealed record Observation(
        object? Sender, string Phase, string? Name, int[] Cad, int[] Regular, int[] StateCad, int[] StateRegular,
        string CountText, SelectionSummary Summary, string CadText, string RegularText, string DetailText);
}
