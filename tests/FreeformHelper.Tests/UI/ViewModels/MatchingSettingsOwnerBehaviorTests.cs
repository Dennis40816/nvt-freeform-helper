// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.ViewModelPropertyTestHarness;

namespace FreeformHelper.Tests;

/// <summary>Pins matching settings through the root entries, including notification and load ordering.</summary>
[Collection("HeadlessUiSerial")]
public sealed class MatchingSettingsOwnerBehaviorTests
{
    private static readonly (string Name, object Value, string UndoText, bool Invalidates)[] _settings =
    [
        (nameof(FreeformHelperViewModel.MatchThreshold), 0.3m, "Match threshold", false),
        (nameof(FreeformHelperViewModel.FreeformAxisThreshold), 0.4m, "Freeform TH", true),
        (nameof(FreeformHelperViewModel.EnableAutoDetectXy), true, "Auto XY detect", true),
        (nameof(FreeformHelperViewModel.EnableFreeformEdgeSpecialization), true, "Edge freeform", true),
    ];

    public static TheoryData<int> SettingIndexes => new(Enumerable.Range(0, _settings.Length));

    [AvaloniaTheory]
    [MemberData(nameof(SettingIndexes))]
    public async Task SettingAndUndoPublishRootValuesBeforeInvalidationAndDirtyEffects(int index)
    {
        using var scope = new ProjectLoadCharacterizationScope();
        await scope.CreateSavedCadAsync("matching.json");
        var vm = scope.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(scope.PathFor("matching.json"))).IsLoaded);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        Assert.True(vm.GetWorkflowStateSnapshot().HasStep2Result);
        var setting = _settings[index];
        var original = Read(vm, setting.Name);
        Assert.NotEqual(original, setting.Value);
        Assert.False(vm.CanUndo);
        Assert.False(vm.HasUnsavedChanges);
        var statistics = vm.FreeformAutoDetectResult;
        Assert.True(statistics.HasRows);
        var trace = Observe(vm, setting.Name);

        Write(vm, setting.Name, setting.Value);

        var expected = new List<Observation>
        {
            new(vm, "changed:CanUndo", original, true, false, true),
            new(vm, "changing:" + setting.Name, original, true, false, true),
            new(vm, "changed:" + setting.Name, setting.Value, true, false, true),
        };
        if (setting.Invalidates)
        {
            expected.Add(new(vm, "changed:FreeformAutoDetectSummary", setting.Value, true, false, true));
        }
        expected.Add(new(vm, "changed:HasUnsavedChanges", setting.Value, true, true, true));
        Assert.Equal(expected, trace);
        Assert.Same(statistics, vm.FreeformAutoDetectResult);
        Assert.Equal(setting.Invalidates ? WorkflowResultStatus.Stale : WorkflowResultStatus.Completed,
            vm.GetWorkflowStateSnapshot().Step2.Status);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);
        statistics = vm.FreeformAutoDetectResult;
        Assert.True(vm.GetWorkflowStateSnapshot().HasStep2Result);
        trace.Clear();

        vm.Undo();

        expected =
        [
            new(vm, "changing:" + setting.Name, setting.Value, false, true, true),
            new(vm, "changed:" + setting.Name, original, false, true, true),
        ];
        if (setting.Invalidates)
        {
            expected.Add(new(vm, "changed:FreeformAutoDetectSummary", original, false, true, true));
        }
        expected.Add(new(vm, "changed:CanUndo", original, false, true, true));
        Assert.Equal(expected, trace);
        Assert.Equal(original, Read(vm, setting.Name));
        Assert.False(vm.CanUndo);
        Assert.Equal("Undo: " + setting.UndoText, vm.StatusText);
        Assert.Same(statistics, vm.FreeformAutoDetectResult);
        Assert.Equal(setting.Invalidates ? WorkflowResultStatus.Stale : WorkflowResultStatus.Completed,
            vm.GetWorkflowStateSnapshot().Step2.Status);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReplayTogglePublishesRootValuesWithoutUndoOrInvalidationAndEqualValueIsSilent(bool replay)
    {
        using var scope = new ProjectLoadCharacterizationScope();
        var vm = scope.CreateViewModel();
        vm.AutoReplayStep2AfterProjectLoad = !replay;
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        var statistics = new FreeformAutoDetectResult("Freeform stats: one YWay.", [new("YWay", 1, 1)]);
        vm.FreeformAutoDetectResult = statistics;
        var trace = Observe(vm, nameof(vm.AutoReplayStep2AfterProjectLoad));

        vm.AutoReplayStep2AfterProjectLoad = replay;

        Assert.Equal(
        [
            new(vm, "changing:AutoReplayStep2AfterProjectLoad", !replay, false, false, true),
            new(vm, "changed:AutoReplayStep2AfterProjectLoad", replay, false, false, true),
            new(vm, "changed:HasUnsavedChanges", replay, false, true, true),
        ], trace);
        Assert.Same(statistics, vm.FreeformAutoDetectResult);
        Assert.False(vm.CanUndo);
        trace.Clear();

        vm.AutoReplayStep2AfterProjectLoad = replay;

        Assert.Empty(trace);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProjectLoadSuppressesSettingEffectsAndRoundTripsReplayAndMatchingValues(bool replay)
    {
        using var scope = new ProjectLoadCharacterizationScope();
        var saved = await scope.CreateSavedCadAsync("matching.json");
        WriteValues(saved, _settings.Select(static setting => (setting.Name, setting.Value)));
        saved.AutoReplayStep2AfterProjectLoad = replay;
        await saved.MatchCommand.ExecuteAsync(null);
        await saved.AutoDetectFreeformsCommand.ExecuteAsync(null);
        Assert.True(saved.HasFreeformAutoDetectRows);
        Assert.True(await saved.SaveProjectAsync(), saved.StatusText);
        var vm = scope.CreateViewModel();
        vm.AutoReplayStep2AfterProjectLoad = !replay;
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(scope.PathFor("loaded.json"));
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        var statistics = new FreeformAutoDetectResult("Freeform stats: previous project.", [new("XYWay", 2, 1)]);
        vm.FreeformAutoDetectResult = statistics;
        var changes = new List<(object? Sender, string? Name, bool Undo, bool Dirty, FreeformAutoDetectResult Statistics)>();
        vm.PropertyChanged += (sender, args) =>
        {
            if (_settings.Any(setting => setting.Name == args.PropertyName) ||
                args.PropertyName == nameof(vm.AutoReplayStep2AfterProjectLoad))
            {
                changes.Add((sender, args.PropertyName, vm.CanUndo, vm.HasUnsavedChanges, vm.FreeformAutoDetectResult));
            }
        };

        var result = await vm.LoadProjectFromPathAsync(scope.PathFor("matching.json"));

        Assert.True(result.IsLoaded, result.Message);
        Assert.True(result.Step1Replayed);
        Assert.Equal(replay, result.Step2Replayed);
        Assert.Equal(_settings.Select(static setting => setting.Name).Append(nameof(vm.AutoReplayStep2AfterProjectLoad)),
            changes.Select(static change => change.Name));
        Assert.All(changes, change =>
        {
            Assert.Same(vm, change.Sender);
            Assert.False(change.Undo);
            Assert.False(change.Dirty);
            Assert.Same(statistics, change.Statistics);
        });
        Assert.False(vm.CanUndo);
        Assert.False(vm.HasUnsavedChanges);
        Assert.NotSame(statistics, vm.FreeformAutoDetectResult);
        Assert.True(vm.HasFreeformAutoDetectRows);
        Assert.Equal(replay, vm.AutoReplayStep2AfterProjectLoad);
        AssertValues(vm, _settings.Select(static setting => (setting.Name, setting.Value)));
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        var reloaded = scope.CreateViewModel();

        var roundTrip = await reloaded.LoadProjectFromPathAsync(scope.PathFor("loaded.json"));

        Assert.True(roundTrip.IsLoaded, roundTrip.Message);
        Assert.Equal(replay, roundTrip.Step2Replayed);
        Assert.Equal(replay, reloaded.AutoReplayStep2AfterProjectLoad);
        AssertValues(reloaded, _settings.Select(static setting => (setting.Name, setting.Value)));
    }

    [AvaloniaFact]
    public async Task LoadTakesMatchingValuesFromSettingsBetweenGridAndMappingValues()
    {
        using var scope = new ProjectLoadCharacterizationScope();
        await new JsonProjectStore().SaveAsync(scope.PathFor("stored.json"), StoredProject(), CancellationToken.None);
        var vm = scope.CreateViewModel();
        string[] observed =
        [
            nameof(vm.PanelBiasY), .. _settings.Select(static setting => setting.Name),
            nameof(vm.AutoReplayStep2AfterProjectLoad), nameof(vm.MappingWeightIou),
        ];
        var changes = new List<string?>();
        vm.PropertyChanged += (_, args) =>
        {
            if (observed.Contains(args.PropertyName))
            {
                changes.Add(args.PropertyName);
            }
        };

        var result = await vm.LoadProjectFromPathAsync(scope.PathFor("stored.json"));

        Assert.True(result.IsLoaded, result.Message);
        Assert.Equal(observed, changes);
        AssertValues(vm,
        [
            (nameof(vm.MatchThreshold), 0.7m), (nameof(vm.FreeformAxisThreshold), 0.2m),
            (nameof(vm.EnableAutoDetectXy), true), (nameof(vm.EnableFreeformEdgeSpecialization), true),
            (nameof(vm.AutoReplayStep2AfterProjectLoad), false),
        ]);
        Assert.False(vm.CanUndo);
        Assert.False(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task SaveWritesClampedSettingsAndUnclampedUiCopyWithoutMixingRetiredValues()
    {
        using var scope = new ProjectLoadCharacterizationScope();
        var path = scope.PathFor("stored.json");
        await new JsonProjectStore().SaveAsync(path, StoredProject(), CancellationToken.None);
        var vm = scope.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded);
        vm.MatchThreshold = 1.7m;
        vm.FreeformAxisThreshold = -0.2m;
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(scope.PathFor("saved.json"));

        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);

        var saved = JsonProjectStore.Load(scope.PathFor("saved.json"));
        Assert.Equivalent(new MatchingSettings
        {
            Mode = MatchMode.RegularToCad,
            MatchThreshold = 1.0,
            FreeformAxisThreshold = 0.0,
            EnableAutoDetectXy = true,
            EnableFreeformEdgeSpecialization = true,
            EnableCentroidFallback = true,
            NearestK = 9,
        }, saved.Settings.Matching, strict: true);
        Assert.False(saved.Settings.View.AutoReplayStep2AfterProjectLoad);
        Assert.Equivalent(new UiMatchingSnapshot
        {
            MatchMode = "legacy-mode",
            MatchThreshold = 1.7,
            FreeformAxisThreshold = -0.2,
            EnableAutoDetectXy = true,
            EnableFreeformEdgeSpecialization = true,
            EnableCentroidFallback = false,
            NearestK = 17,
        }, saved.UiSnapshot.Matching, strict: true);
    }

    // The UI copy disagrees with the settings, so a test can tell which one a value came from.
    private static ProjectFile StoredProject() => new()
    {
        Settings = new ProjectSettings
        {
            Grid = new GridSettings { PanelBiasY = 1.5 },
            Matching = new MatchingSettings
            {
                Mode = MatchMode.RegularToCad,
                MatchThreshold = 0.7,
                FreeformAxisThreshold = 0.2,
                EnableAutoDetectXy = true,
                EnableFreeformEdgeSpecialization = true,
                EnableCentroidFallback = true,
                NearestK = 9,
            },
            IndexMapping = new IndexMappingSettings { WeightIou = 0.9 },
            View = new ViewSettings { AutoReplayStep2AfterProjectLoad = false },
        },
        UiSnapshot = new ProjectUiSnapshot
        {
            Matching = new UiMatchingSnapshot
            {
                MatchMode = "legacy-mode",
                MatchThreshold = 0.11,
                FreeformAxisThreshold = 0.12,
                EnableCentroidFallback = false,
                NearestK = 17,
            },
        },
    };

    private sealed record Observation(object? Sender, string Event, object Value, bool CanUndo, bool Dirty, bool HasStatistics);

    private static List<Observation> Observe(FreeformHelperViewModel vm, string propertyName)
    {
        var trace = new List<Observation>();
        vm.PropertyChanging += (sender, args) => Capture(sender, "changing", args.PropertyName);
        vm.PropertyChanged += (sender, args) => Capture(sender, "changed", args.PropertyName);
        return trace;

        void Capture(object? sender, string phase, string? name)
        {
            if (name == propertyName || (phase == "changed" && name is
                nameof(vm.CanUndo) or nameof(vm.FreeformAutoDetectSummary) or nameof(vm.HasUnsavedChanges)))
            {
                trace.Add(new(sender, phase + ":" + name, Read(vm, propertyName),
                    vm.CanUndo, vm.HasUnsavedChanges, vm.HasFreeformAutoDetectRows));
            }
        }
    }
}
