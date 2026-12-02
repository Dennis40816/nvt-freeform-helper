// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.ViewModelPropertyTestHarness;

namespace FreeformHelper.Tests;

/// <summary>
/// Pins the seven index mapping number properties of the main view model: the start values, one
/// change notification (and one changing notification) per real change, no notification for the
/// same value, the unsaved flag, and a project file that stays identical, except for its save time, after a save, load and save.
/// </summary>
[Collection("HeadlessUiSerial")]
public sealed class IndexMappingTuningPropertyTests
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

    public static TheoryData<string> PropertyNames => new(_names);

    [Fact]
    public void NewViewModel_HasTheLoadedDefaultsOfTheProjectSettings()
    {
        var vm = new FreeformHelperViewModel();
        var defaults = new FreeformHelper.Application.Settings.IndexMappingSettings();

        Assert.Equal((decimal)defaults.WeightIou, vm.MappingWeightIou);
        Assert.Equal((decimal)defaults.WeightCentroidDistance, vm.MappingWeightCentroidDistance);
        Assert.Equal((decimal)defaults.WeightAreaRatio, vm.MappingWeightAreaRatio);
        Assert.Equal((decimal)defaults.LowConfidenceThreshold, vm.MappingLowConfidenceThreshold);
        Assert.Equal((decimal)defaults.AmbiguousMargin, vm.MappingAmbiguousMargin);
        Assert.Equal((decimal)defaults.CandidatePaddingCells, vm.MappingCandidatePaddingCells);
        Assert.Equal((decimal)defaults.GetEffectiveCandidateNumber(), vm.MappingCandidateNumber);
    }

    [Theory]
    [MemberData(nameof(PropertyNames))]
    public void Set_NewValue_RaisesChangingAndChangedOnceAndKeepsTheOthers(string name)
    {
        var vm = new FreeformHelperViewModel();
        AssertChangeNotifications(vm, name, Read(vm, name) + 0.125m, _names);
    }

    [Theory]
    [MemberData(nameof(PropertyNames))]
    public void Set_SameValue_RaisesNothing(string name)
    {
        AssertSameValueRaisesNothing(vm => Write(vm, name, Read(vm, name)));
    }

    [Theory]
    [MemberData(nameof(PropertyNames))]
    public void Set_NewValue_MarksTheProjectAsChangedWithoutUndo(string name)
    {
        var vm = new FreeformHelperViewModel();
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);

        Write(vm, name, Read(vm, name) + 1m);

        Assert.True(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public async Task SaveLoadSave_ChangedValues_WritesTheSameProjectFileExceptTheSaveTime()
    {
        await AssertProjectRoundTripAsync(
            saved =>
            {
                saved.MappingWeightIou = 0.41m;
                saved.MappingWeightCentroidDistance = 0.32m;
                saved.MappingWeightAreaRatio = 0.27m;
                saved.MappingLowConfidenceThreshold = 0.61m;
                saved.MappingAmbiguousMargin = 0.07m;
                saved.MappingCandidateNumber = 17m;
                saved.MappingCandidatePaddingCells = 7m;
            },
            vm =>
            {
                Assert.Equal(0.41m, vm.MappingWeightIou);
                Assert.Equal(0.32m, vm.MappingWeightCentroidDistance);
                Assert.Equal(0.27m, vm.MappingWeightAreaRatio);
                Assert.Equal(0.61m, vm.MappingLowConfidenceThreshold);
                Assert.Equal(0.07m, vm.MappingAmbiguousMargin);
                Assert.Equal(17m, vm.MappingCandidateNumber);
                Assert.Equal(2m, vm.MappingCandidatePaddingCells);
            });
    }

    [AvaloniaFact]
    public async Task LoadProject_SuppressesTuningSideEffectsAndKeepsExistingUndo()
    {
        using var files = new ProjectLoadCharacterizationScope();
        var saved = files.CreateViewModel();
        saved.ShowCad = false;
        saved.MappingWeightIou = 0.41m;
        Assert.True(await saved.SaveProjectAsync());
        var vm = files.CreateViewModel();
        vm.ActiveAreaWidth = 110m;
        vm.ActiveAreaWidth = 120m;
        await vm.WaitForGridRebuildIdleAsync();
        vm.HasUnsavedChanges = false;
        Assert.True(vm.CanUndo);
        using var edit = LoadingModeTestScope.OnNextChange(vm, nameof(vm.ShowCad), () =>
        {
            foreach (var name in _names)
            {
                var next = Read(vm, name) + 0.125m;
                AssertChangeNotifications(vm, name, next, _names);
                Assert.False(vm.HasUnsavedChanges);
                Assert.True(vm.CanUndo);
            }
        });

        var result = await vm.LoadProjectFromPathAsync(files.PathFor("project.json"));

        Assert.True(result.IsLoaded, result.Message);
        Assert.True(edit.WasInvoked);
        Assert.False(vm.HasUnsavedChanges);
        vm.Undo();
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(110m, vm.ActiveAreaWidth);
        vm.HasUnsavedChanges = false;
        vm.MappingWeightIou += 0.125m;
        Assert.True(vm.HasUnsavedChanges);
    }

    private static decimal Read(FreeformHelperViewModel vm, string name) => name switch
    {
        nameof(FreeformHelperViewModel.MappingWeightIou) => vm.MappingWeightIou,
        nameof(FreeformHelperViewModel.MappingWeightCentroidDistance) => vm.MappingWeightCentroidDistance,
        nameof(FreeformHelperViewModel.MappingWeightAreaRatio) => vm.MappingWeightAreaRatio,
        nameof(FreeformHelperViewModel.MappingLowConfidenceThreshold) => vm.MappingLowConfidenceThreshold,
        nameof(FreeformHelperViewModel.MappingAmbiguousMargin) => vm.MappingAmbiguousMargin,
        nameof(FreeformHelperViewModel.MappingCandidatePaddingCells) => vm.MappingCandidatePaddingCells,
        nameof(FreeformHelperViewModel.MappingCandidateNumber) => vm.MappingCandidateNumber,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    private static void Write(FreeformHelperViewModel vm, string name, decimal value)
    {
        switch (name)
        {
            case nameof(FreeformHelperViewModel.MappingWeightIou):
                vm.MappingWeightIou = value;
                break;
            case nameof(FreeformHelperViewModel.MappingWeightCentroidDistance):
                vm.MappingWeightCentroidDistance = value;
                break;
            case nameof(FreeformHelperViewModel.MappingWeightAreaRatio):
                vm.MappingWeightAreaRatio = value;
                break;
            case nameof(FreeformHelperViewModel.MappingLowConfidenceThreshold):
                vm.MappingLowConfidenceThreshold = value;
                break;
            case nameof(FreeformHelperViewModel.MappingAmbiguousMargin):
                vm.MappingAmbiguousMargin = value;
                break;
            case nameof(FreeformHelperViewModel.MappingCandidatePaddingCells):
                vm.MappingCandidatePaddingCells = value;
                break;
            case nameof(FreeformHelperViewModel.MappingCandidateNumber):
                vm.MappingCandidateNumber = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, null);
        }
    }
}
