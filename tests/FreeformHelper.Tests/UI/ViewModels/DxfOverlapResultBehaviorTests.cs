using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfOverlapResultBehaviorTests
{
    private static readonly (string Layer, double MinX, double MinY, double MaxX, double MaxY)[] _overlappingPads =
    [
        ("signal", 0, 0, 10, 20),
        ("ground", 5, 5, 15, 25),
    ];

    private static readonly (string Layer, double MinX, double MinY, double MaxX, double MaxY)[] _separatePads =
    [
        ("signal", 0, 0, 10, 20),
        ("signal", 30, 0, 40, 20),
    ];

    [Fact]
    public void NewViewModel_BeforeAnyCheck_ShowsNotRunResult()
    {
        var vm = new FreeformHelperViewModel();

        Assert.Equal("DXF check: not run.", vm.DxfWorkspace.DxfOverlapSummary);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapIssues);
        Assert.Equal(0, vm.DxfWorkspace.DxfOverlapIssueCount);
        Assert.False(vm.DxfWorkspace.HasDxfOverlapIssues);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
    }

    [Fact]
    public async Task CheckDxfQuality_NoDxfLoaded_RemainsUncheckedAndReportsReason()
    {
        var vm = new FreeformHelperViewModel();

        await vm.CheckDxfQualityCommand.ExecuteAsync(null);

        Assert.Equal("Not checked", vm.DxfCheckHeaderText);
        Assert.Equal("DXF check: no DXF loaded.", vm.StatusText);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapIssues);
        Assert.False(vm.DxfWorkspace.HasDxfOverlapIssues);
    }

    [Fact]
    public async Task CheckDxfQuality_AllLayersOff_RemainsUncheckedAndReportsReason()
    {
        using var dxf = await DxfFixture.OpenAsync(_separatePads);
        var vm = dxf.Vm;
        Assert.Single(vm.LayerToggles).IsSelected = false;
        await vm.WaitForGridRebuildIdleAsync();

        await vm.CheckDxfQualityCommand.ExecuteAsync(null);

        Assert.Equal("Not checked", vm.DxfCheckHeaderText);
        Assert.Equal("DXF check: no CAD output pads (all layers off).", vm.StatusText);
    }

    [Fact]
    public async Task CheckDxfQuality_OverlappingPads_ShowsWarningIssuesAndBothPadsHighlighted()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);

        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);

        Assert.StartsWith("DXF warnings:", dxf.Vm.DxfWorkspace.DxfOverlapSummary, StringComparison.Ordinal);
        Assert.Equal(dxf.Vm.DxfWorkspace.DxfOverlapSummary, dxf.Vm.StatusText);
        Assert.NotEmpty(dxf.Vm.DxfWorkspace.DxfOverlapIssues);
        Assert.Equal(dxf.Vm.DxfWorkspace.DxfOverlapIssues.Count, dxf.Vm.DxfWorkspace.DxfOverlapIssueCount);
        Assert.True(dxf.Vm.DxfWorkspace.HasDxfOverlapIssues);
        Assert.Equal(dxf.Vm.CadPads.Select(static pad => pad.Id).Order(), dxf.Vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
    }

    [Fact]
    public async Task OpenDxf_AfterOverlapCheck_DiscardsWarningsAndSelectionTargets()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        var vm = dxf.Vm;
        await vm.CheckDxfQualityCommand.ExecuteAsync(null);
        Assert.NotEmpty(vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
        vm.ClearDxfOverlapHighlightsCommand.Execute(null);

        var replacement = CreateTempDxfFile(_separatePads);
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(replacement);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();

        Assert.Single(vm.LayerToggles);
        Assert.Equal("Not checked", vm.DxfCheckHeaderText);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapIssues);
        vm.SelectDxfOverlapPadsCommand.Execute(null);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
        Assert.Empty(vm.SelectedCadPadIds);
    }

    [Fact]
    public async Task CheckDxfQuality_SeparatePads_ShowsNoOverlapsAndNoHighlights()
    {
        using var dxf = await DxfFixture.OpenAsync(_separatePads);

        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);

        Assert.Equal("DXF check: no overlaps detected.", dxf.Vm.DxfWorkspace.DxfOverlapSummary);
        Assert.Empty(dxf.Vm.DxfWorkspace.DxfOverlapIssues);
        Assert.Equal(0, dxf.Vm.DxfWorkspace.DxfOverlapIssueCount);
        Assert.False(dxf.Vm.DxfWorkspace.HasDxfOverlapIssues);
        Assert.Empty(dxf.Vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
    }

    [Fact]
    public async Task ShowDxfOverlapDetailsCommand_WithOverlaps_PassesMatchingReportToHandlerAsync()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);
        var expectedIssues = dxf.Vm.DxfWorkspace.DxfOverlapIssues.ToArray();
        var reports = new List<DxfOverlapReportViewModel>();
        dxf.Vm.OpenDxfOverlapReportAsync = report =>
        {
            reports.Add(report);
            return Task.CompletedTask;
        };

        await dxf.Vm.ShowDxfOverlapDetailsCommand.ExecuteAsync(null);

        var captured = Assert.Single(reports);
        Assert.NotEmpty(expectedIssues);
        Assert.Equal(dxf.Vm.DxfWorkspace.DxfOverlapSummary, captured.Summary);
        Assert.Equal(expectedIssues, captured.Issues);
        Assert.Equal(expectedIssues.Length, captured.IssueCount);
    }

    [Fact]
    public async Task ShowDxfOverlapDetailsCommand_WithoutOverlaps_OpensReportWithNoIssuesMessageAsync()
    {
        using var dxf = await DxfFixture.OpenAsync(_separatePads);
        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);
        var reports = new List<DxfOverlapReportViewModel>();
        dxf.Vm.OpenDxfOverlapReportAsync = report =>
        {
            reports.Add(report);
            return Task.CompletedTask;
        };

        await dxf.Vm.ShowDxfOverlapDetailsCommand.ExecuteAsync(null);

        var captured = Assert.Single(reports);
        Assert.Empty(dxf.Vm.DxfWorkspace.DxfOverlapIssues);
        Assert.Equal("DXF check: no overlaps detected.", dxf.Vm.StatusText);
        Assert.Equal(dxf.Vm.DxfWorkspace.DxfOverlapSummary, captured.Summary);
        Assert.Equal("No overlap issues.", Assert.Single(captured.Issues));
    }

    [Fact]
    public async Task CheckDxfQuality_RunTwice_ReplacesTheResultWithTheSameContent()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);
        var firstIssues = dxf.Vm.DxfWorkspace.DxfOverlapIssues.ToArray();

        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);

        Assert.Equal(firstIssues, dxf.Vm.DxfWorkspace.DxfOverlapIssues);
        Assert.Equal(firstIssues.Length, dxf.Vm.DxfWorkspace.DxfOverlapIssueCount);
    }

    [Fact]
    public async Task ClearDxfOverlapHighlights_AfterCheck_ClearsHighlightsAndKeepsIssues()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);
        var issueCount = dxf.Vm.DxfWorkspace.DxfOverlapIssueCount;

        dxf.Vm.ClearDxfOverlapHighlightsCommand.Execute(null);

        Assert.Empty(dxf.Vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
        Assert.Equal(issueCount, dxf.Vm.DxfWorkspace.DxfOverlapIssueCount);
        Assert.True(dxf.Vm.DxfWorkspace.HasDxfOverlapIssues);
        Assert.StartsWith("DXF warnings:", dxf.Vm.DxfWorkspace.DxfOverlapSummary, StringComparison.Ordinal);
        Assert.Equal("DXF check: highlight cleared.", dxf.Vm.StatusText);
    }

    [Fact]
    public async Task ClearDxfOverlapHighlights_AfterSelect_ClearsTheCanvasSelection()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);
        dxf.Vm.SelectDxfOverlapPadsCommand.Execute(null);
        Assert.Equal(("CAD: 2 pads.", "Regular: 0 pads."),
            (dxf.Vm.CadSelectionText, dxf.Vm.RegularSelectionText));

        dxf.Vm.ClearDxfOverlapHighlightsCommand.Execute(null);

        Assert.Equal(("CAD: 0 pads.", "Regular: 0 pads."),
            (dxf.Vm.CadSelectionText, dxf.Vm.RegularSelectionText));
    }

    [Fact]
    public async Task SelectDxfOverlapPads_AfterCheck_SelectsBothOverlappingPads()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);

        dxf.Vm.SelectDxfOverlapPadsCommand.Execute(null);

        Assert.Equal("DXF check: highlight + select (2 pads).", dxf.Vm.StatusText);
        Assert.Equal(("CAD: 2 pads.", "Regular: 0 pads."),
            (dxf.Vm.CadSelectionText, dxf.Vm.RegularSelectionText));
    }

    [Fact]
    public async Task SelectDxfOverlapPads_AfterHighlightsCleared_RestoresHighlightsFromTheLastResult()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);
        var highlighted = dxf.Vm.DxfWorkspace.DxfOverlapHighlightedCadIds.ToArray();
        dxf.Vm.ClearDxfOverlapHighlightsCommand.Execute(null);

        dxf.Vm.SelectDxfOverlapPadsCommand.Execute(null);

        Assert.Equal(highlighted, dxf.Vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
        Assert.Equal(("CAD: 2 pads.", "Regular: 0 pads."),
            (dxf.Vm.CadSelectionText, dxf.Vm.RegularSelectionText));
    }

    [Fact]
    public void SelectDxfOverlapPads_WithoutAnyResult_ReportsNoOverlapResult()
    {
        var vm = new FreeformHelperViewModel();

        vm.SelectDxfOverlapPadsCommand.Execute(null);

        Assert.Equal("DXF check: no overlap result.", vm.StatusText);
        Assert.Empty(vm.DxfWorkspace.DxfOverlapHighlightedCadIds);
    }

    [Fact]
    public async Task CheckDxfQuality_FirstOverlappingCheck_RaisesTheSummaryTheCountAndTheFlags()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        var changes = RecordNotifications(
            dxf.Vm,
            nameof(DxfWorkspaceViewModel.DxfOverlapSummary),
            nameof(DxfWorkspaceViewModel.DxfOverlapIssueCount),
            nameof(DxfWorkspaceViewModel.HasDxfOverlapIssues),
            nameof(DxfWorkspaceViewModel.DxfOverlapHighlightedCadIds));

        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);

        Assert.Contains(nameof(DxfWorkspaceViewModel.DxfOverlapSummary), changes);
        Assert.Contains(nameof(DxfWorkspaceViewModel.DxfOverlapIssueCount), changes);
        Assert.Contains(nameof(DxfWorkspaceViewModel.HasDxfOverlapIssues), changes);
        Assert.Contains(nameof(DxfWorkspaceViewModel.DxfOverlapHighlightedCadIds), changes);
    }

    [Fact]
    public async Task CheckDxfQuality_SecondCheckWithTheSameContent_RaisesNoCountOrFlagNotification()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);
        var changes = RecordNotifications(
            dxf.Vm,
            nameof(DxfWorkspaceViewModel.DxfOverlapSummary),
            nameof(DxfWorkspaceViewModel.DxfOverlapIssueCount),
            nameof(DxfWorkspaceViewModel.HasDxfOverlapIssues),
            nameof(DxfWorkspaceViewModel.DxfOverlapHighlightedCadIds));

        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);

        Assert.Contains(nameof(DxfWorkspaceViewModel.DxfOverlapSummary), changes);
        Assert.Contains(nameof(DxfWorkspaceViewModel.DxfOverlapHighlightedCadIds), changes);
        Assert.DoesNotContain(nameof(DxfWorkspaceViewModel.DxfOverlapIssueCount), changes);
        Assert.DoesNotContain(nameof(DxfWorkspaceViewModel.HasDxfOverlapIssues), changes);
    }

    [Fact]
    public async Task ClearDxfOverlapHighlights_AfterCheck_RaisesOnlyTheHighlightProperties()
    {
        using var dxf = await DxfFixture.OpenAsync(_overlappingPads);
        await dxf.Vm.CheckDxfQualityCommand.ExecuteAsync(null);
        var changes = RecordNotifications(
            dxf.Vm,
            nameof(DxfWorkspaceViewModel.DxfOverlapSummary),
            nameof(DxfWorkspaceViewModel.DxfOverlapIssueCount),
            nameof(DxfWorkspaceViewModel.HasDxfOverlapIssues),
            nameof(DxfWorkspaceViewModel.DxfOverlapHighlightedCadIds));

        dxf.Vm.ClearDxfOverlapHighlightsCommand.Execute(null);

        Assert.Contains(nameof(DxfWorkspaceViewModel.DxfOverlapHighlightedCadIds), changes);
        Assert.DoesNotContain(nameof(DxfWorkspaceViewModel.DxfOverlapSummary), changes);
        Assert.DoesNotContain(nameof(DxfWorkspaceViewModel.DxfOverlapIssueCount), changes);
        Assert.DoesNotContain(nameof(DxfWorkspaceViewModel.HasDxfOverlapIssues), changes);
    }

    [Fact]
    public void ClearDxfOverlapHighlights_WithoutResult_RaisesOnlyTheCollectionProperty()
    {
        var vm = new FreeformHelperViewModel();
        var changes = RecordNotifications(
            vm,
            nameof(DxfWorkspaceViewModel.DxfOverlapHighlightedCadIds));

        vm.ClearDxfOverlapHighlightsCommand.Execute(null);

        Assert.Contains(nameof(DxfWorkspaceViewModel.DxfOverlapHighlightedCadIds), changes);
    }

    private sealed class DxfFixture : IDisposable
    {
        private readonly string _path;

        private DxfFixture(string path, FreeformHelperViewModel vm)
        {
            _path = path;
            Vm = vm;
        }

        public FreeformHelperViewModel Vm { get; }

        public static async Task<DxfFixture> OpenAsync(params (string Layer, double MinX, double MinY, double MaxX, double MaxY)[] pads)
        {
            var path = CreateTempDxfFile(pads);
            var vm = new FreeformHelperViewModel { PickOpenDxfPathAsync = () => Task.FromResult<string?>(path) };
            await vm.OpenDxfCommand.ExecuteAsync(null);
            await vm.WaitForGridRebuildIdleAsync();
            return new DxfFixture(path, vm);
        }

        public void Dispose()
        {
            File.Delete(_path);
        }
    }
}
