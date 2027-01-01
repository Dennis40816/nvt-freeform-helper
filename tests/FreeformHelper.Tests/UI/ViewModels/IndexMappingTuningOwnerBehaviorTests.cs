// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.ViewModelPropertyTestHarness;

namespace FreeformHelper.Tests;

/// <summary>Pins how index mapping tuning is loaded, saved, undone and applied to the analysis through the root entries.</summary>
[Collection("HeadlessUiSerial")]
public sealed class IndexMappingTuningOwnerBehaviorTests
{
    private static readonly string[] _names =
    [
        nameof(FreeformHelperViewModel.MappingWeightIou),
        nameof(FreeformHelperViewModel.MappingWeightCentroidDistance),
        nameof(FreeformHelperViewModel.MappingWeightAreaRatio),
        nameof(FreeformHelperViewModel.MappingLowConfidenceThreshold),
        nameof(FreeformHelperViewModel.MappingAmbiguousMargin),
        nameof(FreeformHelperViewModel.MappingCandidatePaddingCells),
        nameof(FreeformHelperViewModel.MappingCandidateNumber),
    ];

    private static readonly decimal[] _defaults = [1m, 0.25m, 0.15m, 0.55m, 0.05m, 1m, 9m];

    // Candidate number 0 is the legacy form: the count comes from the padding cells.
    private static readonly decimal[] _stored = [0.9m, 0.8m, 0.7m, 0.6m, 0.5m, 2m, 25m];

    [AvaloniaFact]
    public async Task LoadReplacesOneValueAtATimeBetweenMatchingAndFwAssignmentValues()
    {
        using var scope = new ProjectLoadCharacterizationScope();
        await SaveStoredProjectAsync(scope);
        var vm = scope.CreateViewModel();
        string[] observed =
        [
            nameof(vm.AutoReplayStep2AfterProjectLoad), .. _names, nameof(vm.CadOutputFwDiffIndexStart),
        ];
        var events = new List<string>();
        var values = new List<decimal[]>();
        vm.PropertyChanging += (_, args) => Capture("changing:", args.PropertyName);
        vm.PropertyChanged += (_, args) => Capture("changed:", args.PropertyName);

        var result = await vm.LoadProjectFromPathAsync(scope.PathFor("stored.json"));

        Assert.True(result.IsLoaded, result.Message);
        Assert.Equal(observed.SelectMany(static name => new[] { "changing:" + name, "changed:" + name }), events);
        var expected = new List<decimal[]> { _defaults, _defaults };
        for (var index = 0; index < _names.Length; index++)
        {
            expected.Add([.. _stored[..index], .. _defaults[index..]]);
            expected.Add([.. _stored[..(index + 1)], .. _defaults[(index + 1)..]]);
        }

        expected.AddRange([_stored, _stored]);
        Assert.Equal(expected, values);
        Assert.False(vm.CanUndo);
        Assert.False(vm.HasUnsavedChanges);

        void Capture(string phase, string? name)
        {
            if (observed.Contains(name))
            {
                events.Add(phase + name);
                values.Add(ReadAll(vm));
            }
        }
    }

    [AvaloniaTheory]
    [InlineData(-1, -1, 0, 0, 0, 1, 0)]
    [InlineData(5, 900, 5, 1, 1, 400, 10)]
    [InlineData(0.5, 2.5, 0.5, 0.5, 0.5, 2, 1)]
    public async Task SaveClampsTheSettingsKeepsTheUiValuesAndDerivesThePadding(
        double value, double candidates, double weight, double threshold, double margin, int candidateNumber, int padding)
    {
        using var scope = new ProjectLoadCharacterizationScope();
        await SaveStoredProjectAsync(scope);
        var vm = scope.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(scope.PathFor("stored.json"))).IsLoaded);
        var edited = Enumerable.Repeat((decimal)value, _names.Length - 1).Append((decimal)candidates).ToArray();
        WriteValues(vm, _names.Zip(edited, static (name, next) => (name, (object)next)));
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(scope.PathFor("saved.json"));

        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);

        Assert.Equivalent(new IndexMappingSettings
        {
            WeightIou = weight,
            WeightCentroidDistance = weight,
            WeightAreaRatio = weight,
            LowConfidenceThreshold = threshold,
            AmbiguousMargin = margin,
            CandidateNumber = candidateNumber,
            CandidatePaddingCells = padding,
            CadOutputFwDiffStartIndex = 3,
            DiagnosticTopK = 4,
            MaxSampleIssues = 60,
            MaxReportIssues = 70,
        }, JsonProjectStore.Load(scope.PathFor("saved.json")).Settings.IndexMapping, strict: true);
        Assert.Equal(edited, ReadAll(vm));
        Assert.False(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task UndoOfAnotherSettingKeepsTheTuningAndResetRestoresTheDefaults()
    {
        using var scope = new ProjectLoadCharacterizationScope();
        await SaveStoredProjectAsync(scope);
        var vm = scope.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(scope.PathFor("stored.json"))).IsLoaded);
        var threshold = vm.MatchThreshold;
        vm.MatchThreshold = 0.31m;
        vm.MappingWeightIou = 0.4m;
        vm.MappingCandidateNumber = 16m;

        vm.Undo();

        Assert.Equal(threshold, vm.MatchThreshold);
        Assert.False(vm.CanUndo);
        Assert.Equal([0.4m, .. _stored[1..6], 16m], ReadAll(vm));
        vm.ResetAllSettingsToDefaults();
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(_defaults, ReadAll(vm));
        Assert.True(vm.HasUnsavedChanges);
    }

    [AvaloniaTheory]
    [InlineData(nameof(FreeformHelperViewModel.MappingWeightIou), true)]
    [InlineData(nameof(FreeformHelperViewModel.MappingWeightCentroidDistance), true)]
    [InlineData(nameof(FreeformHelperViewModel.MappingWeightAreaRatio), true)]
    [InlineData(nameof(FreeformHelperViewModel.MappingLowConfidenceThreshold), true)]
    [InlineData(nameof(FreeformHelperViewModel.MappingAmbiguousMargin), true)]
    [InlineData(nameof(FreeformHelperViewModel.MappingCandidatePaddingCells), false)]
    [InlineData(nameof(FreeformHelperViewModel.MappingCandidateNumber), true)]
    public async Task EditMarksTheAnalysisStaleWithoutRunningItAgain(string name, bool isStale)
    {
        using var files = new SyntheticWorkflowProjectScope();
        var vm = await files.LoadAsync();
        await vm.MatchCommand.ExecuteAsync(null);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);
        var reports = 0;
        vm.OpenIndexMappingReportAsync = _ =>
        {
            reports++;
            return Task.CompletedTask;
        };
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        Assert.Equal(1, reports);
        var before = vm.GetWorkflowStateSnapshot();
        Assert.True(before.HasStep4Result);
        vm.HasUnsavedChanges = false;

        Write(vm, name, (decimal)Read(vm, name) + 1m);

        var after = vm.GetWorkflowStateSnapshot();
        Assert.Equal(isStale ? WorkflowResultStatus.Stale : WorkflowResultStatus.Completed, after.Step4.Status);
        Assert.Equal((before.Step1, before.Step2, before.Step3), (after.Step1, after.Step2, after.Step3));
        Assert.True(vm.HasUnsavedChanges);
        Assert.Equal(1, reports);
    }

    [AvaloniaFact]
    public async Task AnalyzeUsesTheClampedCurrentTuning()
    {
        using var files = new SyntheticWorkflowProjectScope();
        var vm = await files.LoadAsync();
        await vm.MatchCommand.ExecuteAsync(null);
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        var original = vm.DxfRegularMappingSummary;
        // No weight is left after the clamp, so every score is 0 and below the threshold.
        vm.MappingWeightIou = -1m;
        vm.MappingWeightCentroidDistance = -1m;
        vm.MappingWeightAreaRatio = -1m;
        vm.MappingLowConfidenceThreshold = 7m;

        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);

        var settings = FreeformHelperViewModelPrivateAccess.ProjectFile(vm).Settings.IndexMapping;
        Assert.Equal(
            (0.0, 0.0, 0.0, 1.0),
            (settings.WeightIou, settings.WeightCentroidDistance, settings.WeightAreaRatio, settings.LowConfidenceThreshold));
        Assert.NotEqual(original, vm.DxfRegularMappingSummary);
        Assert.True(vm.HasUnsavedChanges);
        WriteValues(vm, _names.Zip(_defaults, static (name, value) => (name, (object)value)));
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        Assert.Equal(original, vm.DxfRegularMappingSummary);
    }

    private static decimal[] ReadAll(FreeformHelperViewModel vm) => _names.Select(name => (decimal)Read(vm, name)).ToArray();

    private static Task SaveStoredProjectAsync(ProjectLoadCharacterizationScope scope) =>
        new JsonProjectStore().SaveAsync(scope.PathFor("stored.json"), new ProjectFile
        {
            Settings = new ProjectSettings
            {
                View = new ViewSettings { AutoReplayStep2AfterProjectLoad = false },
                IndexMapping = new IndexMappingSettings
                {
                    WeightIou = 0.9,
                    WeightCentroidDistance = 0.8,
                    WeightAreaRatio = 0.7,
                    LowConfidenceThreshold = 0.6,
                    AmbiguousMargin = 0.5,
                    CandidatePaddingCells = 2,
                    CandidateNumber = 0,
                    CadOutputFwDiffStartIndex = 3,
                    DiagnosticTopK = 4,
                    MaxSampleIssues = 60,
                    MaxReportIssues = 70,
                },
            },
        }, TestContext.Current.CancellationToken);
}
