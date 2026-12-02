// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed partial class SettingsDraftFieldMatrixTests
{
    [AvaloniaTheory]
    [MemberData(nameof(Fields))]
    public async Task DirectAndDraftEntriesHaveTheSameWorkflowEffectsAsync(string name)
    {
        using var culture = TestCulture.UseEnUs();
        using var directFiles = new SyntheticWorkflowProjectScope();
        using var directScope = new SettingsDraftTestScope(await directFiles.LoadAsync());
        using var draftFiles = new SyntheticWorkflowProjectScope();
        using var draftScope = new SettingsDraftTestScope(await draftFiles.LoadAsync());
        var direct = directScope.Owner;
        var owner = draftScope.Owner;
        await SeedResultsAsync(direct);
        await SeedResultsAsync(owner);
        var directProbe = SelectSignalPads(direct);
        var draftProbe = SelectSignalPads(owner);
        var openingState = direct.GetWorkflowStateSnapshot();
        Assert.False(direct.CanUndo);
        Assert.False(owner.CanUndo);
        var opening = ReadLive(direct, name);
        var directBuilds = 0;
        var draftBuilds = 0;
        direct.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(direct.RegularPads)) directBuilds++; };
        owner.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(owner.RegularPads)) draftBuilds++; };
        var directDraft = direct.CreateSettingsWindowViewModel();
        Edit(directDraft, direct, name);
        var draft = owner.CreateSettingsWindowViewModel();
        Edit(draft, owner, name);

        AssignDirect(direct, directDraft, name);
        draft.SaveCommand.Execute(null);
        await direct.WaitForGridRebuildIdleAsync();
        await owner.WaitForGridRebuildIdleAsync();

        Assert.Equal(ReadLive(direct, name), ReadLive(owner, name));
        Assert.Equal(directBuilds, draftBuilds);
        Assert.Equal(RequestsRebuild(name) ? 1 : 0, directBuilds);
        Assert.Equal(CaptureEffects(direct, directProbe), CaptureEffects(owner, draftProbe));
        Assert.Equal(RequestsRebuild(name) ? 0 : 1, direct.SelectedCadPadIds.Count);
        Assert.Equal(RequestsRebuild(name) ? 0 : 1, direct.SelectedRegularPadIndices.Count);
        Assert.Equal(RequestsRebuild(name) && direct.RegularPads.Count > 0 && name is not
            (nameof(owner.SelectedScanOrderOption) or nameof(owner.UseLocalSizing)) ? 1 : 0, directProbe.FitToContentCount);
        AssertDownstreamEffects(direct, openingState, name);
        Assert.Equal(0, directProbe.ResetViewCount);
        Assert.Equal(0, directProbe.FocusSelectionCount);
        Assert.Equal(0, directProbe.FocusWithMinZoomCount);
        // Preserve the existing entry-specific dirty and persistence policies, just as with Undo.
        var directTracksDirty = name is not (nameof(owner.SelectedNotchExportFileTypeOption) or
            nameof(owner.ShowDiffIndexOverlay) or nameof(owner.SelectedLogLevelOption) or
            nameof(owner.NotchPreviewVisualizationStep) or nameof(owner.SelectedRegularSourceLayerOption) or
            nameof(owner.ApplyAppVisualPreferencesOnProjectLoad));
        Assert.Equal(directTracksDirty, direct.HasUnsavedChanges);
        Assert.Equal(name != nameof(owner.ApplyAppVisualPreferencesOnProjectLoad), owner.HasUnsavedChanges);
        var directSchedulesPersistence = name == nameof(owner.ApplyAppVisualPreferencesOnProjectLoad) ||
            (directTracksDirty && name != nameof(owner.RecalcBoundsOnLayerFilter));
        Assert.Equal(directSchedulesPersistence, direct.AppGeneralPersistenceForTests.HasDeferredChanges);
        Assert.True(owner.AppGeneralPersistenceForTests.HasDeferredChanges);
        Assert.Equal(SupportsDirectUndo(name), direct.CanUndo);
        Assert.Equal(name is "PixelsX" or "PixelsY", owner.CanUndo);
        if (direct.CanUndo)
        {
            direct.Undo();
            await direct.WaitForGridRebuildIdleAsync();
            Assert.Equal(opening, ReadLive(direct, name));
        }
    }

    [AvaloniaFact]
    public async Task PerIcEditRebuildsOnceAndUndoRestoresTheSameLiveRowAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var owner = scope.Owner;
        var row = Assert.Single(owner.CascadeIcSettings);
        var original = row.XChannels;
        var builds = 0;
        owner.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(owner.RegularPads)) builds++; };

        row.XChannels++;
        await owner.WaitForGridRebuildIdleAsync();
        Assert.Equal(1, builds);
        owner.Undo();
        await owner.WaitForGridRebuildIdleAsync();

        Assert.Same(row, Assert.Single(owner.CascadeIcSettings));
        Assert.Equal(original, row.XChannels);
        Assert.Equal(original, owner.XChannels);
        Assert.Equal(2, builds);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DraftKeepsExistingUndoParticipation(bool pixels)
    {
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        Assert.False(owner.CanUndo);
        var draft = owner.CreateSettingsWindowViewModel();
        if (pixels) draft.ActiveAreaPixels.PixelsX = 1200m;
        else draft.NotchThresholdQ7 = 64m;

        draft.SaveCommand.Execute(null);

        Assert.Equal(pixels, owner.CanUndo);
        if (pixels)
        {
            owner.Undo();
            Assert.Equal(0m, owner.ActiveAreaPixelsX);
        }
    }

    private static async Task SeedResultsAsync(FreeformHelperViewModel owner)
    {
        await owner.AutoDetectFreeformsCommand.ExecuteAsync(null);
        // Auto-detection finds nothing in the synthetic project, so tag the signal pad by hand and preview it.
        var (cad, regular) = SignalPads(owner);
        owner.SetFreeformForPadIndices([regular.Index], FreeformType.XWay);
        owner.ApplyCanvasSelection([cad.Id], []);
        await owner.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview);
        await owner.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        // Without these, an assertion that a result was cleared could never fail.
        var seeded = owner.GetWorkflowStateSnapshot();
        Assert.True(seeded.HasStep1Result);
        Assert.True(seeded.HasStep2Result);
        Assert.True(seeded.HasStep3Result);
        Assert.True(seeded.HasStep4Result);
        owner.HasUnsavedChanges = false;
    }

    private static bool RequestsRebuild(string name) => name is "Ic1X" or "Ic1Y" or
        nameof(SettingsWindowViewModel.XChannels) or nameof(SettingsWindowViewModel.YChannels) or
        nameof(SettingsWindowViewModel.CascadeNum) or nameof(SettingsWindowViewModel.ActiveAreaWidth) or
        nameof(SettingsWindowViewModel.ActiveAreaHeight) or nameof(SettingsWindowViewModel.GridPaddingPercent) or
        nameof(SettingsWindowViewModel.PanelBiasX) or nameof(SettingsWindowViewModel.PanelBiasY) or
        nameof(SettingsWindowViewModel.SelectedScanOrderOption) or nameof(SettingsWindowViewModel.SelectedGridAlignmentOption) or
        nameof(SettingsWindowViewModel.SelectedRegularSourceModeOption) or nameof(SettingsWindowViewModel.UseLocalSizing) or
        nameof(SettingsWindowViewModel.RecalcBoundsOnLayerFilter);

    private static void AssertDownstreamEffects(FreeformHelperViewModel owner, WorkflowStateSnapshot opening, string name)
    {
        var state = owner.GetWorkflowStateSnapshot();
        if (RequestsRebuild(name))
        {
            Assert.False(state.HasStep1Result);
            Assert.False(state.HasStep2Result);
            Assert.False(state.HasStep3Result);
            Assert.False(state.HasStep4Result);
            Assert.True(owner.IsStep1Expanded);
            Assert.False(owner.IsStep2Expanded || owner.IsStep3Expanded || owner.IsStep4Expanded || owner.IsStep5Expanded);
            return;
        }

        var clearsStep3 = name is nameof(owner.FreeformAxisThreshold) or nameof(owner.EnableAutoDetectXy) or
            nameof(owner.EnableFreeformEdgeSpecialization);
        var clearsStep4 = clearsStep3 || name is nameof(owner.EnableToRegular) or nameof(owner.EnableToFull) or
            nameof(owner.EnableToFullRuleEngine) or nameof(owner.EnableToFullRuleTrace) or
            nameof(owner.ToFullStrictOverlapPercent) or nameof(owner.SelectedNotchCompensationModelOption) or
            nameof(owner.EnableBoundaryVirtualAreaCap) or nameof(owner.BoundaryVirtualAreaCapPercent);
        Assert.Equal(opening.HasStep1Result, state.HasStep1Result);
        Assert.Equal(!clearsStep3 && opening.HasStep2Result, state.HasStep2Result);
        if (clearsStep3) Assert.False(state.HasStep3Result);
        else if (!clearsStep4) Assert.Equal(opening.HasStep3Result, state.HasStep3Result);
        var invalidatesDiagnostics = name is nameof(owner.CadOutputFwDiffIndexStart) or
            nameof(owner.CadOutputFwDiffIndexAnchorCadId) or nameof(owner.SelectedCadOutputFwDiffAutoModeOption) or
            nameof(owner.MappingWeightIou) or nameof(owner.MappingWeightCentroidDistance) or
            nameof(owner.MappingWeightAreaRatio) or nameof(owner.MappingLowConfidenceThreshold) or
            nameof(owner.MappingAmbiguousMargin) or nameof(owner.MappingCandidateNumber);
        Assert.Equal(!clearsStep4 && !invalidatesDiagnostics && opening.HasStep4Result, state.HasStep4Result);
    }

    private static bool SupportsDirectUndo(string name) => name is "Ic1X" or "Ic1Y" or "PixelsX" or "PixelsY" or
        nameof(SettingsWindowViewModel.XChannels) or nameof(SettingsWindowViewModel.YChannels) or
        nameof(SettingsWindowViewModel.CascadeNum) or nameof(SettingsWindowViewModel.GridPaddingPercent) or
        nameof(SettingsWindowViewModel.ActiveAreaWidth) or nameof(SettingsWindowViewModel.ActiveAreaHeight) or
        nameof(SettingsWindowViewModel.SelectedScanOrderOption) or nameof(SettingsWindowViewModel.SelectedGridAlignmentOption) or
        nameof(SettingsWindowViewModel.MatchThreshold) or nameof(SettingsWindowViewModel.FreeformAxisThreshold) or
        nameof(SettingsWindowViewModel.EnableAutoDetectXy) or nameof(SettingsWindowViewModel.EnableFreeformEdgeSpecialization) or
        nameof(SettingsWindowViewModel.CadOutputFwDiffIndexStart) or nameof(SettingsWindowViewModel.CadOutputFwDiffIndexAnchorCadId) or
        nameof(SettingsWindowViewModel.SelectedCadOutputFwDiffAutoModeOption) or nameof(SettingsWindowViewModel.ShowDiffIndexOverlay) or
        nameof(SettingsWindowViewModel.EnableV21) or nameof(SettingsWindowViewModel.EnableV22) or
        nameof(SettingsWindowViewModel.NullValue) or nameof(SettingsWindowViewModel.NotchThresholdQ7) or
        nameof(SettingsWindowViewModel.NotchThresholdPercent) or nameof(SettingsWindowViewModel.LinkNotchThresholds) or
        nameof(SettingsWindowViewModel.EnableToRegular) or nameof(SettingsWindowViewModel.EnableToFull) or
        nameof(SettingsWindowViewModel.SelectedNotchCompensationModelOption) or nameof(SettingsWindowViewModel.ToFullStrictOverlapPercent) or
        nameof(SettingsWindowViewModel.ShowNotchToRegularLabels) or nameof(SettingsWindowViewModel.HighlightStrokeWidthAdjust) or
        nameof(SettingsWindowViewModel.ImportOnlyClosedPolylines) or nameof(SettingsWindowViewModel.ImportBlockPolylines);

    private static (CadPad Cad, RegularPad Regular) SignalPads(FreeformHelperViewModel owner)
    {
        var cad = Assert.Single(owner.CadPads, static pad => pad.Layer == "signal-a");
        return (cad, Assert.Single(owner.RegularPads, pad => pad.MatchedCadPadId == cad.Id));
    }

    // Selecting the previewed pad keeps the step 3 result alive until the action under test runs.
    private static SelectionLayerCanvasProbe SelectSignalPads(FreeformHelperViewModel owner)
    {
        var probe = new SelectionLayerCanvasProbe();
        owner.CanvasHost = probe;
        var pads = SignalPads(owner);
        int[] cad = [pads.Cad.Id];
        int[] regular = [pads.Regular.Index];
        probe.SetSelection(cad, regular);
        owner.ApplyCanvasSelection(cad, regular);
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep3Result);
        return probe;
    }

    private static void AssignDirect(FreeformHelperViewModel owner, SettingsWindowViewModel draft, string name)
    {
        switch (name)
        {
            case "PixelsX": owner.ActiveAreaPixelsX = draft.ActiveAreaPixels.PixelsX; return;
            case "PixelsY": owner.ActiveAreaPixelsY = draft.ActiveAreaPixels.PixelsY; return;
            case "Ic1X":
            case nameof(draft.XChannels): owner.CascadeIcSettings[0].XChannels = draft.CascadeIcSettings[0].XChannels; return;
            case "Ic1Y":
            case nameof(draft.YChannels): owner.CascadeIcSettings[0].YChannels = draft.CascadeIcSettings[0].YChannels; return;
            default: typeof(FreeformHelperViewModel).GetProperty(name)!.SetValue(owner, Read(draft, name)); return;
        }
    }

    private static object CaptureEffects(FreeformHelperViewModel owner, SelectionLayerCanvasProbe probe) => new
    {
        owner.StatusText,
        owner.IsStep1Expanded,
        owner.IsStep2Expanded,
        owner.IsStep3Expanded,
        owner.IsStep4Expanded,
        owner.IsStep5Expanded,
        State = new
        {
            owner.GetWorkflowStateSnapshot().HasCad,
            owner.GetWorkflowStateSnapshot().HasGrid,
            owner.GetWorkflowStateSnapshot().HasStep1Result,
            owner.GetWorkflowStateSnapshot().HasStep2Result,
            owner.GetWorkflowStateSnapshot().HasStep3Result,
            owner.GetWorkflowStateSnapshot().HasStep4Result,
            Step1 = owner.GetWorkflowStateSnapshot().Step1.Status,
            Step2 = owner.GetWorkflowStateSnapshot().Step2.Status,
            Step3 = owner.GetWorkflowStateSnapshot().Step3.Status,
            Step4 = owner.GetWorkflowStateSnapshot().Step4.Status,
        },
        owner.DxfRegularMappingSummary,
        owner.NotchExportSummary,
        PreviewCount = owner.NotchCanvasPreviewItems.Count,
        CadSelection = owner.SelectedCadPadIds.Count,
        RegularSelection = owner.SelectedRegularPadIndices.Count,
        CanvasCadSelection = probe.SelectedCadIds.Count,
        CanvasRegularSelection = probe.SelectedRegularIds.Count,
        probe.FitToContentCount,
        probe.ResetViewCount,
        probe.FocusSelectionCount,
        probe.FocusWithMinZoomCount,
    };
}
