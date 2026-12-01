using FreeformHelper.Application.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;

namespace FreeformHelper.Tests;

public sealed class SimulationSafetyOverviewResultBehaviorTests
{
    [Fact]
    public void NewViewModel_BeforeAnyApply_ShowsTheNotRunOverview()
    {
        var vm = new FreeformHelperViewModel();

        Assert.False(vm.SimulationSafetyOverview.Current.HasAudit);
        Assert.False(vm.SimulationSafetyOverview.Current.HasRisk);
        Assert.False(vm.SimulationSafetyOverview.Current.NeedsAttention);
        Assert.Equal("Simulation not run", vm.SimulationSafetyOverview.Current.StatusText);
        Assert.Equal("480", vm.SimulationSafetyOverviewEmsCapText);
        Assert.Equal("Max After -", vm.SimulationSafetyOverview.Current.MaxAfterText);
        Assert.Equal("-", vm.SimulationSafetyOverview.Current.ViolationCountText);
        Assert.Equal(
            "Run Simulation to audit current notch output before FW handoff.",
            vm.SimulationSafetyOverview.Current.SummaryText);
        Assert.Equal("Top risk diffs: -", vm.SimulationSafetyOverview.Current.HighRiskDiffsText);
    }

    [Fact]
    public void ApplySimulationSafetyOverview_AuditWithViolation_ShowsRiskAndTheProjectedTexts()
    {
        var vm = new FreeformHelperViewModel();
        var projection = SimulationSafetyOverviewProjectorForTests.Project(CreateAudit(afterValue: 530d));

        vm.ApplySimulationSafetyOverview(CreateAudit(afterValue: 530d), isStale: false, buildFailureText: null);

        Assert.True(vm.SimulationSafetyOverview.Current.HasAudit);
        Assert.True(vm.SimulationSafetyOverview.Current.HasRisk);
        Assert.True(vm.SimulationSafetyOverview.Current.NeedsAttention);
        Assert.Equal(projection.StatusText, vm.SimulationSafetyOverview.Current.StatusText);
        Assert.Equal(projection.EmsCapText, vm.SimulationSafetyOverviewEmsCapText);
        Assert.Equal(projection.MaxAfterText, vm.SimulationSafetyOverview.Current.MaxAfterText);
        Assert.Equal(projection.ViolationCountText, vm.SimulationSafetyOverview.Current.ViolationCountText);
        Assert.Equal(projection.SummaryText, vm.SimulationSafetyOverview.Current.SummaryText);
        Assert.Equal(projection.HighRiskDiffsText, vm.SimulationSafetyOverview.Current.HighRiskDiffsText);
    }

    [Fact]
    public void ApplySimulationSafetyOverview_StaleAudit_NeedsAttentionWithoutRisk()
    {
        var vm = new FreeformHelperViewModel();

        vm.ApplySimulationSafetyOverview(CreateAudit(afterValue: 450d), isStale: true, buildFailureText: null);

        Assert.True(vm.SimulationSafetyOverview.Current.HasAudit);
        Assert.False(vm.SimulationSafetyOverview.Current.HasRisk);
        Assert.True(vm.SimulationSafetyOverview.Current.NeedsAttention);
        Assert.EndsWith("(stale)", vm.SimulationSafetyOverview.Current.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplySimulationSafetyOverview_BuildFailure_ShowsUnavailableWithTheFailureText()
    {
        var vm = new FreeformHelperViewModel();

        vm.ApplySimulationSafetyOverview(audit: null, isStale: false, buildFailureText: "  Grid missing.  ");

        Assert.False(vm.SimulationSafetyOverview.Current.HasAudit);
        Assert.True(vm.SimulationSafetyOverview.Current.NeedsAttention);
        Assert.Equal("Simulation unavailable", vm.SimulationSafetyOverview.Current.StatusText);
        Assert.Equal("Grid missing.", vm.SimulationSafetyOverview.Current.SummaryText);
    }

    [Fact]
    public void ApplySimulationSafetyOverview_FirstAudit_RaisesEveryChangedProperty()
    {
        var vm = new FreeformHelperViewModel();
        var changes = new List<string?>();
        vm.SimulationSafetyOverview.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        var capChanges = RecordNotifications(vm, nameof(FreeformHelperViewModel.SimulationSafetyOverviewEmsCapText));
        var audit = CreateAudit(afterValue: 530d, afterCap: 512d);

        vm.ApplySimulationSafetyOverview(audit, isStale: false, buildFailureText: null);

        Assert.Equal([nameof(SimulationSafetyOverviewViewModel.Current)], changes);
        Assert.Equal(SimulationSafetyOverviewProjectorForTests.Project(audit), vm.SimulationSafetyOverview.Current);
        Assert.Equal([nameof(FreeformHelperViewModel.SimulationSafetyOverviewEmsCapText)], capChanges);
    }

    [Fact]
    public void ApplySimulationSafetyOverview_SameAuditTwice_RaisesNothingTheSecondTime()
    {
        var vm = new FreeformHelperViewModel();
        vm.ApplySimulationSafetyOverview(CreateAudit(afterValue: 530d), isStale: false, buildFailureText: null);
        var overview = vm.SimulationSafetyOverview;
        var changes = new List<string?>();
        var rootChanges = new List<string?>();
        overview.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        vm.PropertyChanged += (_, e) => rootChanges.Add(e.PropertyName);

        vm.ApplySimulationSafetyOverview(CreateAudit(afterValue: 530d), isStale: false, buildFailureText: null);

        Assert.Empty(changes);
        Assert.Empty(rootChanges);
        Assert.Same(overview, vm.SimulationSafetyOverview);
    }

    [Fact]
    public void ApplySimulationSafetyOverview_StaleFlagOnly_RaisesStatusAttentionAndSummary()
    {
        var vm = new FreeformHelperViewModel();
        vm.ApplySimulationSafetyOverview(CreateAudit(afterValue: 450d), isStale: false, buildFailureText: null);
        var before = vm.SimulationSafetyOverview.Current;
        var changes = new List<string?>();
        vm.SimulationSafetyOverview.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        var capChanges = RecordNotifications(vm, nameof(FreeformHelperViewModel.SimulationSafetyOverviewEmsCapText));

        vm.ApplySimulationSafetyOverview(CreateAudit(afterValue: 450d), isStale: true, buildFailureText: null);

        Assert.Equal([nameof(SimulationSafetyOverviewViewModel.Current)], changes);
        Assert.Equal(before with
        {
            IsStale = true,
            NeedsAttention = true,
            StatusText = before.StatusText + " (stale)",
            SummaryText = "Workspace changed after this Simulation result. Refresh Simulation before export.",
        }, vm.SimulationSafetyOverview.Current);
        Assert.Empty(capChanges);
    }

    [Fact]
    public void ApplySimulationSafetyOverview_CapChange_RaisesTheDependentGuidanceBeforeTheCapText()
    {
        var vm = new FreeformHelperViewModel();
        var changes = RecordNotifications(
            vm,
            nameof(FreeformHelperViewModel.SimulationSafetyOverviewEmsCapText),
            nameof(FreeformHelperViewModel.NotchEmsSafetyPolicySummary),
            nameof(FreeformHelperViewModel.NotchEmsSafetyShortText),
            nameof(FreeformHelperViewModel.NotchTargetCoverageCapHelpText),
            nameof(FreeformHelperViewModel.NotchExportSafetyPolicySummary));

        vm.PropertyChanged += (_, _) => Assert.Equal("512", vm.SimulationSafetyOverviewEmsCapText);
        vm.SimulationSafetyOverview.PropertyChanged += (_, e) =>
        {
            Assert.Equal("512", vm.SimulationSafetyOverview.Current.EmsCapText);
            changes.Add(e.PropertyName);
        };

        vm.ApplySimulationSafetyOverview(SimulationSafetyAuditResult.Empty(afterCap: 512d), isStale: false, buildFailureText: null);

        string[] expected =
        [
            nameof(FreeformHelperViewModel.NotchEmsSafetyPolicySummary),
            nameof(FreeformHelperViewModel.NotchEmsSafetyShortText),
            nameof(FreeformHelperViewModel.NotchTargetCoverageCapHelpText),
            nameof(FreeformHelperViewModel.NotchExportSafetyPolicySummary),
            nameof(FreeformHelperViewModel.SimulationSafetyOverviewEmsCapText),
            nameof(SimulationSafetyOverviewViewModel.Current),
        ];
        Assert.Equal(expected, changes);
    }

    [Fact]
    public void ApplySimulationSafetyOverview_SameCap_RaisesNoDependentGuidance()
    {
        var vm = new FreeformHelperViewModel();
        vm.ApplySimulationSafetyOverview(SimulationSafetyAuditResult.Empty(afterCap: 512d), isStale: false, buildFailureText: null);
        var changes = RecordNotifications(
            vm,
            nameof(FreeformHelperViewModel.NotchEmsSafetyPolicySummary),
            nameof(FreeformHelperViewModel.NotchEmsSafetyShortText));

        vm.ApplySimulationSafetyOverview(SimulationSafetyAuditResult.Empty(afterCap: 512d), isStale: true, buildFailureText: null);

        Assert.Empty(changes);
    }

    private static SimulationSafetyAuditResult CreateAudit(double afterValue, double afterCap = 480d)
    {
        return SimulationSafetyAuditService.Analyze(
        [
            new NotchApplySimulationDiffCell(
                RegularPadId: 1,
                RegularRow: 0,
                RegularCol: 0,
                IcIndex: 0,
                DiffIndex: 10,
                BeforeValue: 400d,
                AfterValue: afterValue),
        ], afterCap: afterCap);
    }

    private static class SimulationSafetyOverviewProjectorForTests
    {
        public static FreeformHelper.UI.Services.SimulationSafetyOverviewProjection Project(SimulationSafetyAuditResult audit)
        {
            return FreeformHelper.UI.Services.SimulationSafetyOverviewProjector.Project(
                audit,
                isStale: false,
                buildFailureText: null);
        }
    }
}
