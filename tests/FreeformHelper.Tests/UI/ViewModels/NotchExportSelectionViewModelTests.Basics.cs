using System.Collections.ObjectModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed partial class NotchExportSelectionViewModelTests
{
    private static readonly int[] _cadPadIds4823And4848 = [4823, 4848];
    private static readonly int[] _cadPadIds3660 = [3660];

    [Fact]
    public void Collections_ExposeReadOnlyFacade()
    {
        var vm = new NotchExportSelectionViewModel(BuildSampleTable());

        Assert.IsType<ReadOnlyObservableCollection<NotchExportRowItemViewModel>>(vm.Rows);
        Assert.IsType<ReadOnlyObservableCollection<NotchExportIcGroupViewModel>>(vm.IcGroups);
        Assert.IsType<ReadOnlyObservableCollection<NotchExportRowItemViewModel>>(vm.WorkspaceLinkedRows);
    }


    [Fact]
    public void Ctor_SelectsAllRowsByDefault()
    {
        var table = BuildSampleTable();
        var vm = new NotchExportSelectionViewModel(table);

        Assert.Equal(3, vm.Rows.Count);
        Assert.Equal(3, vm.SelectedCount);
        Assert.True(vm.HasSelection);
    }


    [Fact]
    public void AreAllVisibleRowsSelected_False_ClearsAllSelections()
    {
        var table = BuildSampleTable();
        var vm = new NotchExportSelectionViewModel(table);

        vm.AreAllVisibleRowsSelected = false;

        Assert.Equal(0, vm.SelectedCount);
        Assert.False(vm.HasSelection);
    }


    [Fact]
    public void BuildSelectedTable_ReturnsOnlyCheckedRows()
    {
        var table = BuildSampleTable();
        var vm = new NotchExportSelectionViewModel(table);

        vm.Rows[1].IsSelected = false;
        var selected = vm.BuildSelectedTable();

        Assert.Equal(2, selected.Rows.Count);
        Assert.Equal(table.Rows[0].DiffIndex, selected.Rows[0].DiffIndex);
        Assert.Equal(table.Rows[2].DiffIndex, selected.Rows[1].DiffIndex);
    }


    [Fact]
    public void Ctor_BuildsIcGroupsAndSelectsFirstPreviewRow()
    {
        var table = BuildSampleTable();
        var vm = new NotchExportSelectionViewModel(table);

        Assert.Equal(2, vm.IcGroups.Count);
        Assert.Equal("IC 1", vm.IcGroups[0].HeaderText);
        Assert.Equal("IC 2", vm.IcGroups[1].HeaderText);
        Assert.True(vm.HasSelectedRow);
        Assert.Equal(vm.Rows[0], vm.SelectedRow);
        Assert.True(vm.Rows[0].IsPreviewSelected);
    }


    [Fact]
    public void SelectPreviewRowCommand_UpdatesPreviewSelection()
    {
        var table = BuildSampleTable();
        var vm = new NotchExportSelectionViewModel(table);

        vm.SelectPreviewRowCommand.Execute(vm.Rows[2]);

        Assert.Equal(vm.Rows[2], vm.SelectedRow);
        Assert.True(vm.Rows[2].IsPreviewSelected);
        Assert.False(vm.Rows[0].IsPreviewSelected);
    }


    [Fact]
    public void SelectedRowPositionText_TracksVisibleRowIndex()
    {
        var table = BuildSampleTable();
        var vm = new NotchExportSelectionViewModel(table);

        Assert.Equal("Row 1/3", vm.SelectedRowPositionText);

        vm.SelectPreviewRowCommand.Execute(vm.Rows[2]);

        Assert.Equal("Row 3/3", vm.SelectedRowPositionText);
    }


    [Fact]
    public void GroupCommands_OnlyAffectTargetIcRows()
    {
        var table = BuildSampleTable();
        var vm = new NotchExportSelectionViewModel(table);

        vm.IcGroups[1].SelectNoneGroupCommand.Execute(null);

        Assert.Equal(2, vm.SelectedCount);
        Assert.True(vm.Rows[0].IsSelected);
        Assert.True(vm.Rows[1].IsSelected);
        Assert.False(vm.Rows[2].IsSelected);
        Assert.Equal("0/1", vm.IcGroups[1].SummaryText);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    public void SelectAllGroupCommand_SelectsOnlyTargetIcRows(int groupIndex, int expectedSelectedCount)
    {
        var vm = new NotchExportSelectionViewModel(BuildSampleTable());
        foreach (var group in vm.IcGroups)
        {
            group.SelectNoneGroupCommand.Execute(null);
        }

        vm.IcGroups[groupIndex].SelectAllGroupCommand.Execute(null);

        Assert.Equal(expectedSelectedCount, vm.SelectedCount);
        Assert.True(vm.HasSelection);
        Assert.All(vm.Rows, row => Assert.Equal(row.Row.IcIndex == groupIndex, row.IsSelected));
        Assert.Equal(expectedSelectedCount, vm.IcGroups[groupIndex].SelectedCount);
        Assert.Equal(expectedSelectedCount, vm.BuildSelectedTable().Rows.Count);
    }


    [Fact]
    public void SelectPreviewRowCommand_InvokesPreviewCallback()
    {
        var table = BuildSampleTable();
        NotchTableRow? callbackRow = null;
        var vm = new NotchExportSelectionViewModel(table, row => callbackRow = row);

        vm.SelectPreviewRowCommand.Execute(vm.Rows[1]);

        Assert.Same(vm.Rows[1].Row, callbackRow);
    }


    [Fact]
    public void SelectPreviewRowCommand_ReinvokesPreviewCallback_WhenSameRowIsSelected()
    {
        var table = BuildSampleTable();
        var callbackCount = 0;
        var vm = new NotchExportSelectionViewModel(table, _ => callbackCount++);

        vm.SelectPreviewRowCommand.Execute(vm.Rows[0]);
        vm.SelectPreviewRowCommand.Execute(vm.Rows[0]);

        Assert.Equal(2, callbackCount);
    }


    [Fact]
    public void CodePreview_UsesBracketOnlyValuesFormat()
    {
        var table = BuildSampleTable();
        var vm = new NotchExportSelectionViewModel(table);

        Assert.Equal("{ 21, 1, 2 }", vm.Rows[0].CodePreviewText);
        Assert.Equal("{ 21, 1, 2 }", vm.SelectedRowCodePreviewText);
    }


    [Fact]
    public void Ctor_WithExportTypeOptions_UsesSelectedType()
    {
        var table = BuildSampleTable();
        var options = new[]
        {
            new NotchExportFileTypeOption(
                FreeformHelperViewModel.NotchExportFileType.Csv,
                "CSV review (.csv)",
                "csv"),
            new NotchExportFileTypeOption(
                FreeformHelperViewModel.NotchExportFileType.Cv22,
                "C v2.2 (.c)",
                "c",
                NotchAlgorithmVersion.V22),
        };

        var vm = new NotchExportSelectionViewModel(
            table,
            exportTypeOptions: options,
            selectedExportTypeOption: options[1]);

        Assert.True(vm.HasExportTypeOptions);
        Assert.True(vm.CanSelectExportType);
        Assert.Equal(FreeformHelperViewModel.NotchExportFileType.Cv22, vm.SelectedExportTypeOption.Value);
        Assert.Equal("C v2.2 (.c)", vm.SelectedExportTypeOption.Display);
    }


    [Fact]
    public void SelectedExportTypeOption_Cv21_PinsVersionSelection()
    {
        var table = BuildSampleTable();
        var options = new[]
        {
            new NotchExportFileTypeOption(
                FreeformHelperViewModel.NotchExportFileType.Csv,
                "CSV review (.csv)",
                "csv"),
            new NotchExportFileTypeOption(
                FreeformHelperViewModel.NotchExportFileType.Cv21,
                "C v2.1 (.c)",
                "c",
                NotchAlgorithmVersion.V21),
            new NotchExportFileTypeOption(
                FreeformHelperViewModel.NotchExportFileType.Cv22,
                "C v2.2 (.c)",
                "c",
                NotchAlgorithmVersion.V22),
        };

        var vm = new NotchExportSelectionViewModel(
            table,
            exportTypeOptions: options,
            selectedExportTypeOption: options[1]);

        Assert.True(vm.IsVersionSelectionPinnedByExportType);
        Assert.False(vm.CanSelectVersion);
        Assert.Equal(NotchAlgorithmVersion.V21, vm.SelectedVersionOption.Value);
    }


    [Fact]
    public void SelectedExportTypeOption_Cv21_StillPinsVersionWhenTableHasNoV21Rows()
    {
        var table = new NotchTable(new[]
        {
            new NotchTableRow(
                icIndex: 0,
                diffIndex: 11,
                regularPadIndex: 101,
                cadPadId: 201,
                v22Node: new NotchV22Node(11, 95, 12, 5, 65535, 0, 0),
                comment: "v22-only"),
        });
        var options = new[]
        {
            new NotchExportFileTypeOption(
                FreeformHelperViewModel.NotchExportFileType.Csv,
                "CSV review (.csv)",
                "csv"),
            new NotchExportFileTypeOption(
                FreeformHelperViewModel.NotchExportFileType.Cv21,
                "C v2.1 (.c)",
                "c",
                NotchAlgorithmVersion.V21),
        };

        var vm = new NotchExportSelectionViewModel(
            table,
            exportTypeOptions: options,
            selectedExportTypeOption: options[1]);

        Assert.Equal(NotchAlgorithmVersion.V21, vm.SelectedVersionOption.Value);
        Assert.Empty(vm.Rows);
        Assert.Empty(vm.BuildSelectedTable().Rows);
    }

    [Theory]
    [InlineData(NotchAlgorithmVersion.V21)]
    [InlineData(NotchAlgorithmVersion.V22)]
    public void CoverageTracksTheCheckedTransferEvenWhenAnotherRowRemains(NotchAlgorithmVersion version)
    {
        var (cad, grid, settings) = NotchV22ContinuationGenerationTests.CreateScenario(columns: 2);
        settings.Notch.EnableToFull = true;
        settings.Notch.EnabledVersions = [version];
        var generated = new NotchTableGenerator().Generate(cad, grid, settings);
        var transfer = Assert.Single(generated.Rows);
        var table = new NotchTable([transfer, NotchExportSelectionTestData.CreateLinkedRow()], generated.ToFullCoverageAudit);
        var vm = new NotchExportSelectionViewModel(table);
        Assert.True(vm.HasToFullCoveragePass);
        var changes = new List<string?>();
        vm.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        vm.Rows[1].IsSelected = false;
        Assert.True(vm.HasToFullCoveragePass);
        vm.Rows[1].IsSelected = true;
        changes.Clear();
        vm.Rows[0].IsSelected = false;

        Assert.Single(vm.BuildSelectedTable().Rows);
        Assert.False(vm.HasToFullCoveragePass);
        Assert.True(vm.HasToFullCoverageWarning);
        Assert.Contains(nameof(vm.ToFullCoverageBadgeText), changes);
        Assert.Contains(nameof(vm.HasPassedExportChecks), changes);
        Assert.Equal("Expected target diffs=1 | covered=0 | missing=1.", vm.ToFullCoverageDetailText);
        Assert.Equal("IC 1 / FW Diff 0 -> FW Diff 1 | CAD 100", vm.ToFullCoverageMissingListText);

        vm.Rows[0].IsSelected = true;
        Assert.True(vm.HasToFullCoveragePass);
        Assert.False(vm.HasToFullCoverageWarning);
    }

    [Fact]
    public void Ctor_ReportsPassingToFullCoverageAudit()
    {
        var audit = new NotchToFullCoverageAudit(
            BucketCount: 2,
            ExpectedTargetDiffCount: 3,
            CoveredTargetDiffCount: 3,
            MissingGaps: Array.Empty<NotchToFullCoverageGap>());
        var table = new NotchTable(BuildSampleTable().Rows, audit);
        var vm = new NotchExportSelectionViewModel(table);

        Assert.False(vm.HasNoToFullCoverageExpectations);
        Assert.True(vm.HasToFullCoveragePass);
        Assert.False(vm.HasToFullCoverageWarning);
        Assert.Equal("Expand to empty coverage ok 3/3", vm.ToFullCoverageBadgeText);
        Assert.Contains("All 3 Expand to empty target diff(s) are covered", vm.ToFullCoverageSummaryText, StringComparison.Ordinal);
    }

    [Fact]
    public void Ctor_ReportsMissingToFullCoverageAudit()
    {
        var audit = new NotchToFullCoverageAudit(
            BucketCount: 2,
            ExpectedTargetDiffCount: 4,
            CoveredTargetDiffCount: 2,
            MissingGaps: new[]
            {
                new NotchToFullCoverageGap(
                    IcIndex: 0,
                    SourceDiffIndex: 323,
                    TargetDiffIndex: 325,
                    CadPadIds: _cadPadIds4823And4848),
                new NotchToFullCoverageGap(
                    IcIndex: 0,
                    SourceDiffIndex: 396,
                    TargetDiffIndex: 397,
                    CadPadIds: _cadPadIds3660),
            });
        var table = new NotchTable(BuildSampleTable().Rows, audit);
        var vm = new NotchExportSelectionViewModel(table);

        Assert.False(vm.HasNoToFullCoverageExpectations);
        Assert.True(vm.HasToFullCoverageWarning);
        Assert.True(vm.HasToFullCoverageMissingList);
        Assert.Equal("Expand to empty coverage missing 2/4", vm.ToFullCoverageBadgeText);
        Assert.Contains("IC 1 / FW Diff 323 -> FW Diff 325 | CAD 4823/4848", vm.ToFullCoverageMissingListText, StringComparison.Ordinal);
        Assert.Contains("IC 1 / FW Diff 396 -> FW Diff 397 | CAD 3660", vm.ToFullCoverageMissingListText, StringComparison.Ordinal);
    }

    [Fact]
    public void AttachSimulationSafetyAudit_WhenViolationExists_BlocksExport()
    {
        var vm = new NotchExportSelectionViewModel(BuildSampleTable());
        var audit = SimulationSafetyAuditService.Analyze(
        [
            new NotchApplySimulationDiffCell(RegularPadId: 1, RegularRow: 0, RegularCol: 0, IcIndex: 0, DiffIndex: 10, BeforeValue: 400d, AfterValue: 500d),
            new NotchApplySimulationDiffCell(RegularPadId: 2, RegularRow: 0, RegularCol: 1, IcIndex: 0, DiffIndex: 11, BeforeValue: 400d, AfterValue: 452d),
        ]) with
        {
            GlobalFlowAudit = new SimulationGlobalFlowAudit(
                HasActionFlowModel: true,
                BeforeTotal: 800d,
                AfterTotal: 952d,
                DeltaTotal: 152d,
                ActionNetFlowTotal: 0d,
                ResidualValue: 152d),
        };

        vm.AttachSimulationSafetyAudit(audit);

        Assert.True(audit.HasPhysicalAuditRisks);
        Assert.False(vm.HasSimulationPhysicalAuditWarning);
        Assert.True(vm.IsExportBlockedBySimulationSafety);
        Assert.Equal("EMS risk 1", vm.SimulationSafetyExportBadgeText);
        Assert.Equal("Export blocked (EMS risk)", vm.ExportButtonText);
        Assert.True(vm.TryGetExportBlockMessage(out var title, out var message));
        Assert.Equal("Export blocked by EMS safety", title);
        Assert.Equal(
            "Blocked: 1 pad(s) exceed EMS cap 480. Max After 500 at REG 1." + Environment.NewLine + Environment.NewLine +
            "#1 REG 1 · IC 1 · FW Diff 10 · After 500 · +20 over cap" + Environment.NewLine +
            "#2 REG 2 · IC 1 · FW Diff 11 · After 452 · margin 28",
            message);
    }

    [Fact]
    public void AttachSimulationSafetyAudit_WhenClean_DoesNotBlockExport()
    {
        var vm = new NotchExportSelectionViewModel(BuildSampleTable());
        var audit = SimulationSafetyAuditService.Analyze(
        [
            new NotchApplySimulationDiffCell(RegularPadId: 1, RegularRow: 0, RegularCol: 0, IcIndex: 0, DiffIndex: 10, BeforeValue: 400d, AfterValue: 452d),
        ]);

        vm.AttachSimulationSafetyAudit(audit);

        Assert.True(vm.IsSimulationSafetyClean);
        Assert.False(vm.HasSimulationPhysicalAuditWarning);
        Assert.False(vm.IsExportBlockedBySimulationSafety);
        Assert.False(vm.TryGetExportBlockMessage(out var title, out var message));
        Assert.Equal(string.Empty, title);
        Assert.Equal(string.Empty, message);
        Assert.Equal("EMS OK · Max After 452", vm.SimulationSafetyExportBadgeText);
        Assert.Equal("Safe for EMS cap 480: Max After 452 at REG 1.", vm.SimulationSafetyExportSummaryText);
    }

    [Fact]
    public void AttachSimulationSafetyAudit_WhenPhysicalAuditWarns_ShowsNonBlockingWarning()
    {
        const double beforeValue = 400d;
        const double afterValue = 450d;
        const double residualValue = 50d;
        var vm = new NotchExportSelectionViewModel(BuildSampleTable());
        var audit = SimulationSafetyAuditService.Analyze(
        [
            new NotchApplySimulationDiffCell(
                RegularPadId: 1,
                RegularRow: 0,
                RegularCol: 0,
                IcIndex: 0,
                DiffIndex: 10,
                BeforeValue: beforeValue,
                AfterValue: afterValue),
        ]) with
        {
            GlobalFlowAudit = new SimulationGlobalFlowAudit(
                HasActionFlowModel: true,
                BeforeTotal: beforeValue,
                AfterTotal: afterValue,
                DeltaTotal: afterValue - beforeValue,
                ActionNetFlowTotal: 0d,
                ResidualValue: residualValue),
        };

        vm.AttachSimulationSafetyAudit(audit);

        Assert.True(audit.HasPhysicalAuditRisks);
        Assert.False(audit.HasViolations);
        Assert.True(vm.HasSimulationPhysicalAuditWarning);
        Assert.False(vm.IsExportBlockedBySimulationSafety);
        Assert.False(vm.TryGetExportBlockMessage(out _, out _));
        Assert.Equal(
            (
                false,
                "audit warning · Max After 450",
                "Safe for EMS cap 480: Max After 450 at REG 1. " +
                "Physical audit: global flow residual +50; net-flow OK; target coverage <= 120%."),
            (
                vm.IsSimulationSafetyClean,
                vm.SimulationSafetyExportBadgeText,
                vm.SimulationSafetyExportSummaryText));
    }

    [Theory]
    [InlineData(null, "480")]
    [InlineData(512d, "512")]
    public void AttachSimulationSafetyAudit_WhenUnavailable_RemainsNotRun(double? afterCap, string expectedCap)
    {
        var vm = new NotchExportSelectionViewModel(BuildSampleTable());

        vm.AttachSimulationSafetyAudit(afterCap.HasValue
            ? SimulationSafetyAuditResult.Empty(afterCap.Value)
            : null);

        Assert.True(vm.HasNoSimulationSafetyAudit);
        Assert.False(vm.IsSimulationSafetyClean);
        Assert.False(vm.HasSimulationPhysicalAuditWarning);
        Assert.False(vm.IsExportBlockedBySimulationSafety);
        Assert.Equal("Simulation audit: not run", vm.SimulationSafetyExportBadgeText);
        Assert.Equal(
            "Simulation audit is not available in the current workspace. " +
            $"Open Simulation to review After <= {expectedCap} before FW handoff.",
            vm.SimulationSafetyExportSummaryText);
    }
}
