// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed partial class SettingsDraftFieldMatrixTests
{
    [AvaloniaTheory]
    [InlineData(nameof(FreeformHelperViewModel.SelectedScanOrder))]
    [InlineData(nameof(FreeformHelperViewModel.GridAlignmentMode))]
    [InlineData(nameof(FreeformHelperViewModel.RegularSourceMode))]
    [InlineData(nameof(FreeformHelperViewModel.CadOutputFwDiffAutoMode))]
    [InlineData(nameof(FreeformHelperViewModel.IsWidthRowLocal))]
    [InlineData(nameof(FreeformHelperViewModel.IsHeightColumnLocal))]
    public async Task CanonicalPropertyAndShortcutUseOneEffectPlanAsync(string name)
    {
        using var culture = TestCulture.UseEnUs();
        using var directFiles = new SyntheticWorkflowProjectScope();
        using var directScope = new SettingsDraftTestScope(await directFiles.LoadAsync());
        using var shortcutFiles = new SyntheticWorkflowProjectScope();
        using var shortcutScope = new SettingsDraftTestScope(await shortcutFiles.LoadAsync());
        var direct = directScope.Owner;
        var shortcut = shortcutScope.Owner;
        await SeedResultsAsync(direct);
        await SeedResultsAsync(shortcut);
        var directProbe = SelectSignalPads(direct);
        var shortcutProbe = SelectSignalPads(shortcut);
        var directBuilds = 0;
        var shortcutBuilds = 0;
        direct.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(direct.RegularPads)) directBuilds++; };
        shortcut.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(shortcut.RegularPads)) shortcutBuilds++; };

        if (name is nameof(direct.IsWidthRowLocal) or nameof(direct.IsHeightColumnLocal))
        {
            typeof(FreeformHelperViewModel).GetProperty(name)!.SetValue(direct, false);
            typeof(FreeformHelperViewModel).GetProperty(name)!.SetValue(shortcut, false);
        }
        else
        {
            var optionName = name switch
            {
                nameof(direct.SelectedScanOrder) => nameof(direct.SelectedScanOrderOption),
                nameof(direct.GridAlignmentMode) => nameof(direct.SelectedGridAlignmentOption),
                _ => $"Selected{name}Option",
            };
            var draft = shortcut.CreateSettingsWindowViewModel();
            Edit(draft, shortcut, optionName);
            var option = Read(draft, optionName);
            var value = option.GetType().GetProperty("Value")!.GetValue(option);
            typeof(FreeformHelperViewModel).GetProperty(name)!.SetValue(direct, value);
            typeof(FreeformHelperViewModel).GetProperty(optionName)!.SetValue(shortcut, option);
        }
        await direct.WaitForGridRebuildIdleAsync();
        await shortcut.WaitForGridRebuildIdleAsync();

        Assert.Equal(CaptureEffects(direct, directProbe), CaptureEffects(shortcut, shortcutProbe));
        Assert.Equal(name == nameof(direct.CadOutputFwDiffAutoMode) ? 0 : 1, directBuilds);
        Assert.Equal(directBuilds, shortcutBuilds);
        Assert.True(direct.HasUnsavedChanges);
        Assert.True(direct.AppGeneralPersistenceForTests.HasDeferredChanges);
    }

    [AvaloniaTheory]
    [InlineData(nameof(FreeformHelperViewModel.ShowCad), true)]
    [InlineData(nameof(FreeformHelperViewModel.ShowRegular), true)]
    [InlineData(nameof(FreeformHelperViewModel.HighlightUnmatched), false)]
    [InlineData(nameof(FreeformHelperViewModel.HighlightFreeform), false)]
    [InlineData(nameof(FreeformHelperViewModel.ColorCadByArea), true)]
    [InlineData(nameof(FreeformHelperViewModel.CadLineWidth), false)]
    [InlineData(nameof(FreeformHelperViewModel.RegularLineWidth), false)]
    [InlineData(nameof(FreeformHelperViewModel.CadFillOpacity), true)]
    [InlineData(nameof(FreeformHelperViewModel.CadLineOpacity), true)]
    [InlineData(nameof(FreeformHelperViewModel.RegularFillOpacity), true)]
    [InlineData(nameof(FreeformHelperViewModel.RegularLineOpacity), true)]
    [InlineData(nameof(FreeformHelperViewModel.RegularSelectedFillOpacity), false)]
    [InlineData(nameof(FreeformHelperViewModel.CadLineColorHex), false)]
    [InlineData(nameof(FreeformHelperViewModel.RegularLineColorHex), false)]
    [InlineData(nameof(FreeformHelperViewModel.RegularSelectedColorHex), false)]
    [InlineData(nameof(FreeformHelperViewModel.AreaBucketTolerance), true)]
    [InlineData(nameof(FreeformHelperViewModel.MaxAreaBuckets), true)]
    public async Task DisplayEntryPreservesWorkflowSelectionZoomAndPersistencePolicyAsync(string name, bool tracksDirty)
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await SeedResultsAsync(owner);
        var probe = SelectSignalPads(owner);
        var before = CaptureEffects(owner, probe);
        var property = typeof(FreeformHelperViewModel).GetProperty(name)!;
        var opening = property.GetValue(owner);
        object edited = opening switch
        {
            bool value => !value,
            decimal value => value == 0.5m ? 0.75m : 0.5m,
            string => "#123456",
            _ => throw new InvalidOperationException($"Add an entry case for {name}."),
        };

        property.SetValue(owner, edited);
        await owner.WaitForGridRebuildIdleAsync();

        Assert.Equal(edited, property.GetValue(owner));
        Assert.Equal(before, CaptureEffects(owner, probe));
        Assert.Equal(tracksDirty, owner.HasUnsavedChanges);
        Assert.Equal(tracksDirty, owner.AppGeneralPersistenceForTests.HasDeferredChanges);
        var supportsUndo = name is not (nameof(owner.CadFillOpacity) or nameof(owner.CadLineOpacity) or
            nameof(owner.RegularFillOpacity) or nameof(owner.RegularLineOpacity));
        Assert.Equal(supportsUndo, owner.CanUndo);
        if (supportsUndo)
        {
            owner.Undo();
            Assert.Equal(opening, property.GetValue(owner));
        }
    }

    [AvaloniaFact]
    public async Task MixedSaveRebuildsOnceAndClearsOldResultsAtOnceAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await SeedResultsAsync(owner);
        var probe = SelectSignalPads(owner);
        var builds = 0;
        owner.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(owner.RegularPads)) builds++; };
        var draft = owner.CreateSettingsWindowViewModel();
        draft.CascadeIcSettings[0].XChannels++;
        draft.GridPaddingPercent = 10m;
        draft.UseLocalSizing = !owner.UseLocalSizing;
        draft.FreeformAxisThreshold = 0.42m;
        draft.EnableToRegular = !owner.EnableToRegular;
        draft.CadOutputFwDiffIndexStart = 7m;
        draft.ActiveAreaPixels.PixelsX = 1200m;

        draft.SaveCommand.Execute(null);

        // Before the rebuild publishes, the changed detection and export settings already cleared their results.
        var pending = owner.GetWorkflowStateSnapshot();
        Assert.Equal(0, builds);
        Assert.False(pending.HasStep3Result);
        Assert.False(pending.HasStep4Result);
        await owner.WaitForGridRebuildIdleAsync();

        Assert.Equal(1, builds);
        Assert.Equal(1, probe.FitToContentCount);
        Assert.Empty(owner.SelectedCadPadIds);
        Assert.Empty(owner.SelectedRegularPadIndices);
        Assert.True(owner.IsStep1Expanded);
        Assert.Equal(0, probe.ResetViewCount + probe.FocusSelectionCount + probe.FocusWithMinZoomCount);
        Assert.True(owner.HasUnsavedChanges);
        Assert.True(owner.AppGeneralPersistenceForTests.HasDeferredChanges);
        Assert.True(owner.CanUndo); // Pixel edits retain their existing independent undo participation.
        owner.Undo();
        Assert.Equal(0m, owner.ActiveAreaPixelsX);
        Assert.Equal(7m, owner.CadOutputFwDiffIndexStart);
    }

    [AvaloniaFact]
    public async Task ResetRebuildsOnceAndReportsAndPersistsTheDefaultsAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await SeedResultsAsync(owner);
        var builds = 0;
        var statuses = new List<string>();
        owner.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(owner.RegularPads)) builds++;
            if (args.PropertyName == nameof(owner.StatusText)) statuses.Add(owner.StatusText);
        };

        owner.ResetAllSettingsToDefaults();
        await owner.WaitForGridRebuildIdleAsync();

        Assert.Equal(1, builds);
        Assert.Contains("Settings reset to defaults.", statuses);
        var state = owner.GetWorkflowStateSnapshot();
        Assert.False(state.HasStep2Result);
        Assert.False(state.HasStep3Result);
        Assert.False(state.HasStep4Result);
        Assert.True(owner.HasUnsavedChanges);
        Assert.True(owner.AppGeneralPersistenceForTests.HasDeferredChanges);
    }

    [AvaloniaTheory]
    [InlineData(nameof(FreeformHelperViewModel.ToFullStrictOverlapPercent), 200, 100)]
    [InlineData(nameof(FreeformHelperViewModel.BoundaryVirtualAreaCapPercent), 2000, 1000)]
    public async Task NormalizedDirectInputInvalidatesDownstreamOnlyOnceAsync(string name, int input, int accepted)
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        await SeedResultsAsync(owner);
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep4Result);
        var diagnosticsCleared = 0;
        owner.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(owner.MappingDiagnosticsResult) && !owner.GetWorkflowStateSnapshot().HasStep4Result)
                diagnosticsCleared++;
        };

        typeof(FreeformHelperViewModel).GetProperty(name)!.SetValue(owner, (decimal)input);

        Assert.Equal((decimal)accepted, typeof(FreeformHelperViewModel).GetProperty(name)!.GetValue(owner));
        Assert.Equal(1, diagnosticsCleared);
        Assert.True(owner.HasUnsavedChanges);
        Assert.True(owner.AppGeneralPersistenceForTests.HasDeferredChanges);
    }
}
