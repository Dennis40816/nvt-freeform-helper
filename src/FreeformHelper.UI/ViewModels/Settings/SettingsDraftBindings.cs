// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.ViewModels.Settings;

/// <summary>The closed binding map for the existing settings window, in its established assignment order.</summary>
internal static class SettingsDraftBindings
{
    internal static SettingsDraftSnapshot.Binding[] Capture(SettingsWindowViewModel draft) =>
        [
            .. CaptureGridAndImport(draft),
            .. CaptureDetectionAndIndexing(draft),
            .. CaptureNotch(draft),
            .. CaptureExportAndMapping(draft),
        ];

    private static SettingsDraftSnapshot.Binding[] CaptureGridAndImport(SettingsWindowViewModel draft) =>
        [
            Bind(draft, nameof(FreeformHelperViewModel.XChannels), nameof(SettingsWindowViewModel.XChannels),
                static window => window.XChannels, static owner => owner.XChannels,
                static (owner, value) => { owner.XChannels = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.YChannels), nameof(SettingsWindowViewModel.YChannels),
                static window => window.YChannels, static owner => owner.YChannels,
                static (owner, value) => { owner.YChannels = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.CascadeNum), nameof(SettingsWindowViewModel.CascadeNum),
                static window => window.CascadeNum, static owner => owner.CascadeNum,
                static (owner, value) => { owner.CascadeNum = value; }, normalize: static value => SettingsGridDraftOwner.ClampPositiveInt(value)),
            SettingsDraftCascade.Capture(draft),
            Bind(draft, nameof(FreeformHelperViewModel.CoordinatePixelWidth), nameof(SettingsWindowViewModel.CoordinatePixelWidth),
                static window => window.CoordinatePixelWidth, static owner => owner.CoordinatePixelWidth,
                static (owner, value) => { owner.CoordinatePixelWidth = value; }, normalize: CoordinatePixelSizePolicy.Normalize),
            Bind(draft, nameof(FreeformHelperViewModel.CoordinatePixelHeight), nameof(SettingsWindowViewModel.CoordinatePixelHeight),
                static window => window.CoordinatePixelHeight, static owner => owner.CoordinatePixelHeight,
                static (owner, value) => { owner.CoordinatePixelHeight = value; }, normalize: CoordinatePixelSizePolicy.Normalize),
            Bind(draft, nameof(FreeformHelperViewModel.GridPaddingPercent), nameof(SettingsWindowViewModel.GridPaddingPercent),
                static window => window.GridPaddingPercent, static owner => owner.GridPaddingPercent,
                static (owner, value) => { owner.GridPaddingPercent = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.ActiveAreaWidth), nameof(SettingsWindowViewModel.ActiveAreaWidth),
                static window => window.ActiveAreaWidth, static owner => owner.ActiveAreaWidth,
                static (owner, value) => { owner.ActiveAreaWidth = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.ActiveAreaHeight), nameof(SettingsWindowViewModel.ActiveAreaHeight),
                static window => window.ActiveAreaHeight, static owner => owner.ActiveAreaHeight,
                static (owner, value) => { owner.ActiveAreaHeight = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.PanelBiasX), nameof(SettingsWindowViewModel.PanelBiasX),
                static window => window.PanelBiasX, static owner => owner.PanelBiasX,
                static (owner, value) => { owner.PanelBiasX = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.PanelBiasY), nameof(SettingsWindowViewModel.PanelBiasY),
                static window => window.PanelBiasY, static owner => owner.PanelBiasY,
                static (owner, value) => { owner.PanelBiasY = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.SelectedScanOrder), nameof(SettingsWindowViewModel.SelectedScanOrderOption),
                static window => window.SelectedScanOrderOption, static owner => owner.SelectedScanOrderOption,
                static (owner, value) => { owner.SelectedScanOrder = value.Value; owner.SelectedScanOrderOption = value; }, resolve: ResolveScanOrder,
                normalize: value => CanonicalOption(draft.ScanOrderOptions, value, option => Equals(option.Value, value.Value))),
            Bind(draft, nameof(FreeformHelperViewModel.ImportOnlyClosedPolylines), nameof(SettingsWindowViewModel.ImportOnlyClosedPolylines),
                static window => window.ImportOnlyClosedPolylines, static owner => owner.ImportOnlyClosedPolylines,
                static (owner, value) => { owner.ImportOnlyClosedPolylines = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.ImportBlockPolylines), nameof(SettingsWindowViewModel.ImportBlockPolylines),
                static window => window.ImportBlockPolylines, static owner => owner.ImportBlockPolylines,
                static (owner, value) => { owner.ImportBlockPolylines = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.RecalcBoundsOnLayerFilter), nameof(SettingsWindowViewModel.RecalcBoundsOnLayerFilter),
                static window => window.RecalcBoundsOnLayerFilter, static owner => owner.RecalcBoundsOnLayerFilter,
                static (owner, value) => { owner.RecalcBoundsOnLayerFilter = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.GridAlignmentMode), nameof(SettingsWindowViewModel.SelectedGridAlignmentOption),
                static window => window.SelectedGridAlignmentOption, static owner => owner.SelectedGridAlignmentOption,
                static (owner, value) => { owner.GridAlignmentMode = value.Value; owner.SelectedGridAlignmentOption = value; }, resolve: ResolveAlignment,
                normalize: value => CanonicalOption(draft.GridAlignmentOptions, value, option => Equals(option.Value, value.Value))),
            Bind(draft, nameof(FreeformHelperViewModel.RegularSourceMode), nameof(SettingsWindowViewModel.SelectedRegularSourceModeOption),
                static window => window.SelectedRegularSourceModeOption, static owner => owner.SelectedRegularSourceModeOption,
                static (owner, value) => { owner.RegularSourceMode = value.Value; owner.SelectedRegularSourceModeOption = value; }, resolve: ResolveRegularSourceMode,
                normalize: value => CanonicalOption(draft.RegularSourceModeOptions, value, option => Equals(option.Value, value.Value))),
            Bind(draft, nameof(FreeformHelperViewModel.SelectedRegularSourceLayerOption), nameof(SettingsWindowViewModel.SelectedRegularSourceLayerOption),
                static window => window.SelectedRegularSourceLayerOption, static owner => owner.SelectedRegularSourceLayerOption,
                static (owner, value) => { owner.SelectedRegularSourceLayerOption = value; }, resolve: ResolveRegularSourceLayer,
                normalize: value => CanonicalOption(draft.RegularSourceLayerOptions, value, option => Equals(option.Name, value.Name))),
            Bind(draft, nameof(FreeformHelperViewModel.SelectedLogLevelOption), nameof(SettingsWindowViewModel.SelectedLogLevelOption),
                static window => window.SelectedLogLevelOption, static owner => owner.SelectedLogLevelOption,
                static (owner, value) => { owner.SelectedLogLevelOption = value; }, resolve: ResolveLogLevel,
                normalize: value => CanonicalOption(draft.LogLevelOptions, value, option => string.Equals(option.Value, value.Value, StringComparison.OrdinalIgnoreCase))),
        ];

    private static SettingsDraftSnapshot.Binding[] CaptureDetectionAndIndexing(SettingsWindowViewModel draft) =>
        [
            Bind(draft, nameof(FreeformHelperViewModel.MatchThreshold), nameof(SettingsWindowViewModel.MatchThreshold),
                static window => window.MatchThreshold, static owner => owner.MatchThreshold,
                static (owner, value) => { owner.MatchThreshold = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.FreeformAxisThreshold), nameof(SettingsWindowViewModel.FreeformAxisThreshold),
                static window => window.FreeformAxisThreshold, static owner => owner.FreeformAxisThreshold,
                static (owner, value) => { owner.FreeformAxisThreshold = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.EnableAutoDetectXy), nameof(SettingsWindowViewModel.EnableAutoDetectXy),
                static window => window.EnableAutoDetectXy, static owner => owner.EnableAutoDetectXy,
                static (owner, value) => { owner.EnableAutoDetectXy = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.EnableFreeformEdgeSpecialization), nameof(SettingsWindowViewModel.EnableFreeformEdgeSpecialization),
                static window => window.EnableFreeformEdgeSpecialization, static owner => owner.EnableFreeformEdgeSpecialization,
                static (owner, value) => { owner.EnableFreeformEdgeSpecialization = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.AutoReplayStep2AfterProjectLoad), nameof(SettingsWindowViewModel.AutoReplayStep2AfterProjectLoad),
                static window => window.AutoReplayStep2AfterProjectLoad, static owner => owner.AutoReplayStep2AfterProjectLoad,
                static (owner, value) => { owner.AutoReplayStep2AfterProjectLoad = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.ApplyAppVisualPreferencesOnProjectLoad), nameof(SettingsWindowViewModel.ApplyAppVisualPreferencesOnProjectLoad),
                static window => window.ApplyAppVisualPreferencesOnProjectLoad, static owner => owner.ApplyAppVisualPreferencesOnProjectLoad,
                static (owner, value) => { owner.ApplyAppVisualPreferencesOnProjectLoad = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.CadOutputFwDiffIndexStart), nameof(SettingsWindowViewModel.CadOutputFwDiffIndexStart),
                static window => window.CadOutputFwDiffIndexStart, static owner => owner.CadOutputFwDiffIndexStart,
                static (owner, value) => { owner.CadOutputFwDiffIndexStart = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.CadOutputFwDiffIndexAnchorCadId), nameof(SettingsWindowViewModel.CadOutputFwDiffIndexAnchorCadId),
                static window => window.CadOutputFwDiffIndexAnchorCadId, static owner => owner.CadOutputFwDiffIndexAnchorCadId,
                static (owner, value) => { owner.CadOutputFwDiffIndexAnchorCadId = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.ShowDiffIndexOverlay), nameof(SettingsWindowViewModel.ShowDiffIndexOverlay),
                static window => window.ShowDiffIndexOverlay, static owner => owner.ShowDiffIndexOverlay,
                static (owner, value) => { owner.ShowDiffIndexOverlay = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.CadOutputFwDiffAutoMode), nameof(SettingsWindowViewModel.SelectedCadOutputFwDiffAutoModeOption),
                static window => window.SelectedCadOutputFwDiffAutoModeOption, static owner => owner.SelectedCadOutputFwDiffAutoModeOption,
                static (owner, value) => { owner.CadOutputFwDiffAutoMode = value.Value; owner.SelectedCadOutputFwDiffAutoModeOption = value; }, resolve: ResolveCadOutputFwDiffAutoMode,
                normalize: value => CanonicalOption(draft.CadOutputFwDiffAutoModeOptions, value, option => Equals(option.Value, value.Value))),
        ];

    private static SettingsDraftSnapshot.Binding[] CaptureNotch(SettingsWindowViewModel draft) =>
        [
            Bind(draft, nameof(FreeformHelperViewModel.SelectedNotchCompensationModelOption), nameof(SettingsWindowViewModel.SelectedNotchCompensationModelOption),
                static window => window.SelectedNotchCompensationModelOption, static owner => owner.SelectedNotchCompensationModelOption,
                static (owner, value) => { owner.SelectedNotchCompensationModelOption = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.EnableToRegular), nameof(SettingsWindowViewModel.EnableToRegular),
                static window => window.EnableToRegular, static owner => owner.EnableToRegular,
                static (owner, value) => { owner.EnableToRegular = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.EnableToFull), nameof(SettingsWindowViewModel.EnableToFull),
                static window => window.EnableToFull, static owner => owner.EnableToFull,
                static (owner, value) => { owner.EnableToFull = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.EnableToFullRuleEngine), nameof(SettingsWindowViewModel.EnableToFullRuleEngine),
                static window => window.EnableToFullRuleEngine, static owner => owner.EnableToFullRuleEngine,
                static (owner, value) => { owner.EnableToFullRuleEngine = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.EnableToFullRuleTrace), nameof(SettingsWindowViewModel.EnableToFullRuleTrace),
                static window => window.EnableToFullRuleTrace, static owner => owner.EnableToFullRuleTrace,
                static (owner, value) => { owner.EnableToFullRuleTrace = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.EnableBoundaryVirtualAreaCap), nameof(SettingsWindowViewModel.EnableBoundaryVirtualAreaCap),
                static window => window.EnableBoundaryVirtualAreaCap, static owner => owner.EnableBoundaryVirtualAreaCap,
                static (owner, value) => { owner.EnableBoundaryVirtualAreaCap = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.BoundaryVirtualAreaCapPercent), nameof(SettingsWindowViewModel.BoundaryVirtualAreaCapPercent),
                static window => window.BoundaryVirtualAreaCapPercent, static owner => owner.BoundaryVirtualAreaCapPercent,
                static (owner, value) => { owner.BoundaryVirtualAreaCapPercent = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.EnableTargetCoverageGuard), nameof(SettingsWindowViewModel.EnableTargetCoverageGuard),
                static window => window.EnableTargetCoverageGuard, static owner => owner.EnableTargetCoverageGuard,
                static (owner, value) => { owner.EnableTargetCoverageGuard = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.TargetCoverageCapPercent), nameof(SettingsWindowViewModel.TargetCoverageCapPercent),
                static window => window.TargetCoverageCapPercent, static owner => owner.TargetCoverageCapPercent,
                static (owner, value) => { owner.TargetCoverageCapPercent = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.ShowNotchCanvasPreview), nameof(SettingsWindowViewModel.ShowNotchCanvasPreview),
                static window => window.ShowNotchCanvasPreview, static owner => owner.ShowNotchCanvasPreview,
                static (owner, value) => { owner.ShowNotchCanvasPreview = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.ShowNotchToRegularLabels), nameof(SettingsWindowViewModel.ShowNotchToRegularLabels),
                static window => window.ShowNotchToRegularLabels, static owner => owner.ShowNotchToRegularLabels,
                static (owner, value) => { owner.ShowNotchToRegularLabels = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.NotchPreviewVisualizationStep), nameof(SettingsWindowViewModel.NotchPreviewVisualizationStep),
                static window => window.NotchPreviewVisualizationStep, static owner => owner.NotchPreviewVisualizationStep,
                static (owner, value) => { owner.NotchPreviewVisualizationStep = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.ToFullStrictOverlapPercent), nameof(SettingsWindowViewModel.ToFullStrictOverlapPercent),
                static window => window.ToFullStrictOverlapPercent, static owner => owner.ToFullStrictOverlapPercent,
                static (owner, value) => { owner.ToFullStrictOverlapPercent = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.NotchPreviewAutoPlayEnabled), nameof(SettingsWindowViewModel.NotchPreviewAutoPlayEnabled),
                static window => window.NotchPreviewAutoPlayEnabled, static owner => owner.NotchPreviewAutoPlayEnabled,
                static (owner, value) => { owner.NotchPreviewAutoPlayEnabled = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.NotchPreviewAutoPlayIntervalMs), nameof(SettingsWindowViewModel.NotchPreviewAutoPlayIntervalMs),
                static window => window.NotchPreviewAutoPlayIntervalMs, static owner => owner.NotchPreviewAutoPlayIntervalMs,
                static (owner, value) => { owner.NotchPreviewAutoPlayIntervalMs = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.EnableV21), nameof(SettingsWindowViewModel.EnableV21),
                static window => window.EnableV21, static owner => owner.EnableV21,
                static (owner, value) => { owner.EnableV21 = value; }),
        ];

    private static SettingsDraftSnapshot.Binding[] CaptureExportAndMapping(SettingsWindowViewModel draft) =>
        [
            Bind(draft, nameof(FreeformHelperViewModel.EnableV22), nameof(SettingsWindowViewModel.EnableV22),
                static window => window.EnableV22, static owner => owner.EnableV22,
                static (owner, value) => { owner.EnableV22 = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.SelectedNotchExportFileTypeOption), nameof(SettingsWindowViewModel.SelectedNotchExportFileTypeOption),
                static window => window.SelectedNotchExportFileTypeOption, static owner => owner.SelectedNotchExportFileTypeOption,
                static (owner, value) => { owner.SelectedNotchExportFileTypeOption = value; }, resolve: ResolveNotchExportFileType,
                normalize: value => CanonicalOption(draft.NotchExportFileTypeOptions, value, option => Equals(option.Value, value.Value))),
            Bind(draft, nameof(FreeformHelperViewModel.NullValue), nameof(SettingsWindowViewModel.NullValue),
                static window => window.NullValue, static owner => owner.NullValue,
                static (owner, value) => { owner.NullValue = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.NotchThresholdQ7), nameof(SettingsWindowViewModel.NotchThresholdQ7),
                static window => window.NotchThresholdQ7, static owner => owner.NotchThresholdQ7,
                static (owner, value) => { owner.NotchThresholdQ7 = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.NotchThresholdPercent), nameof(SettingsWindowViewModel.NotchThresholdPercent),
                static window => window.NotchThresholdPercent, static owner => owner.NotchThresholdPercent,
                static (owner, value) => { owner.NotchThresholdPercent = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.LinkNotchThresholds), nameof(SettingsWindowViewModel.LinkNotchThresholds),
                static window => window.LinkNotchThresholds, static owner => owner.LinkNotchThresholds,
                static (owner, value) => { owner.LinkNotchThresholds = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.SelectedNotchExportProfileOption), nameof(SettingsWindowViewModel.SelectedNotchExportProfileOption),
                static window => window.SelectedNotchExportProfileOption, static owner => owner.SelectedNotchExportProfileOption,
                static (owner, value) => { owner.SelectedNotchExportProfileOption = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.MappingWeightIou), nameof(SettingsWindowViewModel.MappingWeightIou),
                static window => window.MappingWeightIou, static owner => owner.MappingWeightIou,
                static (owner, value) => { owner.MappingWeightIou = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.MappingWeightCentroidDistance), nameof(SettingsWindowViewModel.MappingWeightCentroidDistance),
                static window => window.MappingWeightCentroidDistance, static owner => owner.MappingWeightCentroidDistance,
                static (owner, value) => { owner.MappingWeightCentroidDistance = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.MappingWeightAreaRatio), nameof(SettingsWindowViewModel.MappingWeightAreaRatio),
                static window => window.MappingWeightAreaRatio, static owner => owner.MappingWeightAreaRatio,
                static (owner, value) => { owner.MappingWeightAreaRatio = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.MappingLowConfidenceThreshold), nameof(SettingsWindowViewModel.MappingLowConfidenceThreshold),
                static window => window.MappingLowConfidenceThreshold, static owner => owner.MappingLowConfidenceThreshold,
                static (owner, value) => { owner.MappingLowConfidenceThreshold = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.MappingAmbiguousMargin), nameof(SettingsWindowViewModel.MappingAmbiguousMargin),
                static window => window.MappingAmbiguousMargin, static owner => owner.MappingAmbiguousMargin,
                static (owner, value) => { owner.MappingAmbiguousMargin = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.MappingCandidateNumber), nameof(SettingsWindowViewModel.MappingCandidateNumber),
                static window => window.MappingCandidateNumber, static owner => owner.MappingCandidateNumber,
                static (owner, value) => { owner.MappingCandidateNumber = value;
                    owner.MappingCandidatePaddingCells = IndexMappingSettings.PaddingFromCandidateNumber((int)Math.Round(owner.MappingCandidateNumber)); }),
            Bind(draft, nameof(FreeformHelperViewModel.UseLocalSizing), nameof(SettingsWindowViewModel.UseLocalSizing),
                static window => window.UseLocalSizing, static owner => owner.UseLocalSizing,
                static (owner, value) => { owner.UseLocalSizing = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.GlobalFontSizePercent), nameof(SettingsWindowViewModel.GlobalFontSizePercent),
                static window => window.GlobalFontSizePercent, static owner => owner.GlobalFontSizePercent,
                static (owner, value) => { owner.GlobalFontSizePercent = value; }),
            Bind(draft, nameof(FreeformHelperViewModel.HighlightStrokeWidthAdjust), nameof(SettingsWindowViewModel.HighlightStrokeWidthAdjust),
                static window => window.HighlightStrokeWidthAdjust, static owner => owner.HighlightStrokeWidthAdjust,
                static (owner, value) => { owner.HighlightStrokeWidthAdjust = value; }, normalize: static value => Math.Clamp(value, CanvasStrokeFillState.HighlightStrokeWidthAdjustMin, CanvasStrokeFillState.HighlightStrokeWidthAdjustMax)),
            Bind(draft, nameof(FreeformHelperViewModel.ActiveAreaPixelsX), nameof(ActiveAreaPixelsDraft.PixelsX),
                static window => window.ActiveAreaPixels.PixelsX, static owner => owner.ActiveAreaPixelsX,
                static (owner, value) => owner.ActiveAreaPixelsX = value, normalize: NormalizePixels, isPixel: true),
            Bind(draft, nameof(FreeformHelperViewModel.ActiveAreaPixelsY), nameof(ActiveAreaPixelsDraft.PixelsY),
                static window => window.ActiveAreaPixels.PixelsY, static owner => owner.ActiveAreaPixelsY,
                static (owner, value) => owner.ActiveAreaPixelsY = value, normalize: NormalizePixels, isPixel: true),
        ];

    private static SettingsDraftSnapshot.Binding Bind<T>(
        SettingsWindowViewModel draft, string name, string draftName,
        Func<SettingsWindowViewModel, T> readDraft, Func<FreeformHelperViewModel, T> readLive,
        Action<FreeformHelperViewModel, T> assign,
        Func<FreeformHelperViewModel, T, T>? resolve = null, Func<T, T>? normalize = null, bool isPixel = false)
    {
        T Read() => normalize is null ? readDraft(draft) : normalize(readDraft(draft));
        var opening = Read();
        bool IsDirty() => !EqualityComparer<T>.Default.Equals(opening, Read());
        return new(name, draftName, IsDirty, owner =>
        {
            if (!IsDirty()) return null;
            var value = resolve is null ? Read() : resolve(owner, Read());
            return EqualityComparer<T>.Default.Equals(readLive(owner), value)
                ? null
                : new SettingsDraftSnapshot.Change(name, () => assign(owner, value), isPixel);
        });
    }

    private static T CanonicalOption<T>(IReadOnlyList<T> options, T value, Func<T, bool> matches)
    {
        foreach (var option in options)
        {
            if (matches(option)) return option;
        }
        return value;
    }

    private static decimal NormalizePixels(decimal value) =>
        FreeformHelperViewModel.NormalizeActiveAreaPixels(value) ?? 0;

    private static ScanOrderOption ResolveScanOrder(FreeformHelperViewModel owner, ScanOrderOption value)
    {
        var resolvedScanOrder = owner.ScanOrderOptions.FirstOrDefault(o => o.Value == value.Value);
        if (string.IsNullOrWhiteSpace(resolvedScanOrder.Display))
        {
            resolvedScanOrder = owner.SelectedScanOrderOption;
        }
        return resolvedScanOrder;
    }

    private static GridAlignmentOption ResolveAlignment(FreeformHelperViewModel owner, GridAlignmentOption value)
    {
        var resolvedAlignment = owner.GridAlignmentOptions.FirstOrDefault(o => o.Value == value.Value);
        if (string.IsNullOrWhiteSpace(resolvedAlignment.Display))
        {
            resolvedAlignment = owner.SelectedGridAlignmentOption;
        }
        return resolvedAlignment;
    }

    private static RegularSourceModeOption ResolveRegularSourceMode(FreeformHelperViewModel owner, RegularSourceModeOption value)
    {
        var resolvedRegularSourceMode = owner.RegularSourceModeOptions.FirstOrDefault(o =>
            o.Value == value.Value);
        if (string.IsNullOrWhiteSpace(resolvedRegularSourceMode.Display))
        {
            resolvedRegularSourceMode = owner.SelectedRegularSourceModeOption;
        }
        return resolvedRegularSourceMode;
    }

    private static RegularSourceLayerOption ResolveRegularSourceLayer(FreeformHelperViewModel owner, RegularSourceLayerOption value)
    {
        var resolvedRegularSourceLayer = owner.RegularSourceLayerOptions.FirstOrDefault(o =>
            string.Equals(o.Name, value.Name, StringComparison.Ordinal))
            ?? owner.SelectedRegularSourceLayerOption;
        if (resolvedRegularSourceLayer is null || string.IsNullOrWhiteSpace(resolvedRegularSourceLayer.Display))
        {
            resolvedRegularSourceLayer = owner.RegularSourceLayerOptions.Count > 0 ? owner.RegularSourceLayerOptions[0] : null;
        }
        resolvedRegularSourceLayer ??= new RegularSourceLayerOption(null, "Select layer");
        return resolvedRegularSourceLayer;
    }

    private static LogLevelOption ResolveLogLevel(FreeformHelperViewModel owner, LogLevelOption value)
    {
        var resolvedLogLevel = owner.LogLevelOptions.FirstOrDefault(o =>
            string.Equals(o.Value, value.Value, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(resolvedLogLevel.Display))
        {
            resolvedLogLevel = owner.SelectedLogLevelOption;
        }
        if (string.IsNullOrWhiteSpace(resolvedLogLevel.Display))
        {
            resolvedLogLevel = owner.LogLevelOptions.Count > 0 ? owner.LogLevelOptions[0] : default;
        }
        return resolvedLogLevel;
    }

    private static CadOutputFwDiffAutoModeOption ResolveCadOutputFwDiffAutoMode(FreeformHelperViewModel owner, CadOutputFwDiffAutoModeOption value)
    {
        var resolvedCadOutputFwDiffAutoMode = owner.CadOutputFwDiffAutoModeOptions.FirstOrDefault(o =>
            o.Value == value.Value);
        if (string.IsNullOrWhiteSpace(resolvedCadOutputFwDiffAutoMode.Display))
        {
            resolvedCadOutputFwDiffAutoMode = owner.SelectedCadOutputFwDiffAutoModeOption;
        }
        return resolvedCadOutputFwDiffAutoMode;
    }

    private static NotchExportFileTypeOption ResolveNotchExportFileType(FreeformHelperViewModel owner, NotchExportFileTypeOption value)
    {
        var resolvedNotchExportFileType = owner.NotchExportFileTypeOptions.FirstOrDefault(o =>
            o.Value == value.Value);
        if (string.IsNullOrWhiteSpace(resolvedNotchExportFileType.Display))
        {
            resolvedNotchExportFileType = owner.SelectedNotchExportFileTypeOption;
        }
        return resolvedNotchExportFileType;
    }
}
