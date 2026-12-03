// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.ViewModelPropertyTestHarness;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class MappingTuningNotificationOrderTests
{
    [AvaloniaTheory]
    [InlineData(nameof(FreeformHelperViewModel.MappingWeightIou))]
    [InlineData(nameof(FreeformHelperViewModel.MappingWeightCentroidDistance))]
    [InlineData(nameof(FreeformHelperViewModel.MappingWeightAreaRatio))]
    [InlineData(nameof(FreeformHelperViewModel.MappingLowConfidenceThreshold))]
    [InlineData(nameof(FreeformHelperViewModel.MappingAmbiguousMargin))]
    [InlineData(nameof(FreeformHelperViewModel.MappingCandidateNumber))]
    public void ChangePublishesOldThenNewValueBeforeInvalidationAndDirtyMarking(string name)
    {
        var vm = new FreeformHelperViewModel();
        var before = (decimal)Read(vm, name);
        var after = before + 0.125m;
        var events = Observe(vm, name);

        Write(vm, name, after);

        Assert.Equal([
            ("changing:" + name, before, false),
            ("changed:" + name, after, false),
            ("changed:DxfRegularMappingSummary", after, false),
            ("changing:HasUnsavedChanges", after, false),
            ("changed:HasUnsavedChanges", after, true),
        ], events);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaFact]
    public void LegacyPaddingChangePublishesBeforeDirtyMarkingWithoutInvalidatingDiagnostics()
    {
        var vm = new FreeformHelperViewModel();
        var before = vm.MappingCandidatePaddingCells;
        var events = Observe(vm, nameof(vm.MappingCandidatePaddingCells));

        vm.MappingCandidatePaddingCells = before + 0.125m;

        Assert.Equal([
            ("changing:MappingCandidatePaddingCells", before, false),
            ("changed:MappingCandidatePaddingCells", before + 0.125m, false),
            ("changing:HasUnsavedChanges", before + 0.125m, false),
            ("changed:HasUnsavedChanges", before + 0.125m, true),
        ], events);
        Assert.False(vm.CanUndo);
    }

    private static List<(string Event, decimal Value, bool Dirty)> Observe(FreeformHelperViewModel vm, string name)
    {
        var thread = Environment.CurrentManagedThreadId;
        var events = new List<(string Event, decimal Value, bool Dirty)>();
        vm.PropertyChanging += (sender, args) => Record(sender, "changing:" + args.PropertyName);
        vm.PropertyChanged += (sender, args) => Record(sender, "changed:" + args.PropertyName);
        return events;

        void Record(object? sender, string eventName)
        {
            Assert.Same(vm, sender);
            Assert.Equal(thread, Environment.CurrentManagedThreadId);
            events.Add((eventName, (decimal)Read(vm, name), vm.HasUnsavedChanges));
        }
    }
}
