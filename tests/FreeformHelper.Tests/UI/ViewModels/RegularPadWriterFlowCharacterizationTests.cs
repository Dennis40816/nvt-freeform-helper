using System.Runtime.CompilerServices;
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.SuppressedWorkspaceBehaviorTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class RegularPadWriterFlowCharacterizationTests
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ClearPadMatchResult")]
    private static extern void ClearPadMatchResult(FreeformHelperViewModel vm, bool clearRegularAssignments);

    [AvaloniaFact]
    public async Task ClearMatch_OptionallyPreservesAssignmentsAndNeverClearsTagsAsync()
    {
        using var fixture = new WorkspaceFixture();
        var vm = await ManualRangeStatusCoverageTests.OpenGridAsync(fixture);
        await vm.MatchCommand.ExecuteAsync(null);
        var pad = vm.RegularPads[0];
        vm.SetFreeformForPadIndices([pad.Index], FreeformType.XYWay);
        var before = vm.RegularPads.Select(static item =>
            (item.Polygon, item.IcIndex, item.DiffIndex, item.MatchedCadPadId, item.MatchScore, item.Freeform)).ToArray();
        var overrides = FreeformHelperViewModelPrivateAccess.ProjectFile(vm).FreeformOverrides.ToArray();
        Assert.NotEmpty(vm.MatchLinksForCanvas);
        Assert.Contains(vm.RegularPads, static item => item.MatchedCadPadId.HasValue && item.MatchScore > 0);

        ClearPadMatchResult(vm, false);

        Assert.Empty(vm.MatchLinksForCanvas);
        Assert.Equal(before, vm.RegularPads.Select(static item =>
            (item.Polygon, item.IcIndex, item.DiffIndex, item.MatchedCadPadId, item.MatchScore, item.Freeform)).ToArray());
        ClearPadMatchResult(vm, true);
        ClearPadMatchResult(vm, true);
        Assert.All(vm.RegularPads, static item =>
        {
            Assert.Null(item.MatchedCadPadId);
            Assert.Equal(0, item.MatchScore);
        });
        Assert.Equal(FreeformType.XYWay, pad.Freeform);
        Assert.Equal(overrides, FreeformHelperViewModelPrivateAccess.ProjectFile(vm).FreeformOverrides.ToArray());
        Assert.Equal(before.Select(static item => (item.Polygon, item.IcIndex, item.DiffIndex)),
            vm.RegularPads.Select(static item => (item.Polygon, item.IcIndex, item.DiffIndex)));
    }

    [AvaloniaFact]
    public async Task Step2_InvalidatesBeforeAutomaticReplacementAndAfterManualReplacementAsync()
    {
        using var fixture = new WorkspaceFixture();
        var vm = await ManualRangeStatusCoverageTests.OpenGridAsync(fixture);
        await vm.MatchCommand.ExecuteAsync(null);
        var pad = vm.RegularPads[0];
        pad.Freeform = FreeformType.XYWay;
        vm.NotchExportSummary = "previous export";
        var observed = new List<FreeformType>();
        vm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(vm.NotchExportSummary))
            {
                observed.Add(pad.Freeform);
            }
        };

        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);

        Assert.Equal(FreeformType.XYWay, Assert.Single(observed));
        Assert.NotEqual(FreeformType.XYWay, pad.Freeform);
        pad.Freeform = FreeformType.XYWay;
        vm.NotchExportSummary = "another export";
        observed.Clear();
        vm.SetFreeformForPadIndices([pad.Index], FreeformType.None);
        Assert.Equal(FreeformType.None, Assert.Single(observed));
        Assert.Equal(FreeformType.None, FreeformHelperViewModelPrivateAccess.ProjectFile(vm).FreeformOverrides[pad.Index]);
        pad.Freeform = FreeformType.YWay;
        Assert.True(pad.MatchedCadPadId.HasValue);
        var match = (pad.MatchedCadPadId, pad.MatchScore);
        vm.ClearStep2ResultCommand.Execute(null);
        Assert.Equal(FreeformType.None, pad.Freeform);
        Assert.Equal(match, (pad.MatchedCadPadId, pad.MatchScore));
        Assert.Empty(FreeformHelperViewModelPrivateAccess.ProjectFile(vm).FreeformOverrides);
    }
}
