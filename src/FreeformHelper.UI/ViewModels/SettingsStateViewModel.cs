// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns the grid and layer settings; the shell remains the synchronous notification source.</summary>
internal sealed partial class SettingsStateViewModel
{
    private readonly MatchingWorkspaceNotifications _notifications;
    private readonly MatchingSettingsOperations _operations;
    private readonly SettingsSuppressionScopes _suppression;

    // UI thread only after construction. Moved from the shell, with the same record defaults.
    private GridBuildOptions _gridBuild;
    private LayerSourceSelection _layerSource;

    internal SettingsStateViewModel(
        MatchingWorkspaceNotifications notifications, MatchingSettingsOperations operations, SettingsSuppressionScopes suppression)
    {
        _notifications = notifications;
        _operations = operations;
        _suppression = suppression;
        _gridBuild = GridBuildOptions.Initial;
        _layerSource = LayerSourceSelection.Initial;
    }

    internal bool IsLoadingSettings => _suppression.IsSettingsLoadingActive;

    public IReadOnlyList<ScanOrderOption> ScanOrderOptions { get; } =
        new List<ScanOrderOption>
        {
            new(ScanOrder.LeftToRight_TopToBottom, "L->R, T->B"),
            new(ScanOrder.RightToLeft_TopToBottom, "R->L, T->B"),
            new(ScanOrder.LeftToRight_BottomToTop, "L->R, B->T"),
            new(ScanOrder.RightToLeft_BottomToTop, "R->L, B->T"),
        };

    public IReadOnlyList<GridAlignmentOption> GridAlignmentOptions { get; } =
        new List<GridAlignmentOption>
        {
            new(GridAlignmentMode.FromPanelAa, "Use panel AA"),
            new(GridAlignmentMode.FromCadBounds, "Use DXF bounds"),
        };

    public IReadOnlyList<RegularSourceModeOption> RegularSourceModeOptions { get; } =
        new List<RegularSourceModeOption>
        {
            new(RegularSourceMode.GeneratedGrid, "Generated grid"),
            new(RegularSourceMode.FromDxfLayer, "DXF layer pads"),
        };

    public ScanOrderOption SelectedScanOrderOption
    {
        get => ScanOrderOptions.FirstOrDefault(option => option.Value == SelectedScanOrder);
        set
        {
            if (_suppression.IsScanOrderSelectionSyncActive || value.Value == SelectedScanOrder)
            {
                return;
            }

            using (_suppression.EnterScanOrderSelectionSync())
            {
                SelectedScanOrder = value.Value;
            }

            _notifications.Changed(nameof(SelectedScanOrderOption));
        }
    }

    public GridAlignmentOption SelectedGridAlignmentOption
    {
        get => GridAlignmentOptions.FirstOrDefault(option => option.Value == GridAlignmentMode);
        set
        {
            if (_suppression.IsGridAlignmentSelectionSyncActive || value.Value == GridAlignmentMode)
            {
                return;
            }

            using (_suppression.EnterGridAlignmentSelectionSync())
            {
                GridAlignmentMode = value.Value;
            }

            _notifications.Changed(nameof(SelectedGridAlignmentOption));
        }
    }

    public RegularSourceModeOption SelectedRegularSourceModeOption
    {
        get => RegularSourceModeOptions.FirstOrDefault(option => option.Value == RegularSourceMode);
        set
        {
            if (_suppression.IsRegularSourceModeSelectionSyncActive || value.Value == RegularSourceMode)
            {
                return;
            }

            using (_suppression.EnterRegularSourceModeSelectionSync())
            {
                RegularSourceMode = value.Value;
            }

            _notifications.Changed(nameof(SelectedRegularSourceModeOption));
        }
    }

    /// <summary>
    /// A lazy-initialized HashSet containing the names of properties that, when changed,
    /// should mark the project as having unsaved changes.
    /// </summary>
    private static readonly Lazy<HashSet<string>> _dirtySettingNames = new(() => new HashSet<string>(StringComparer.Ordinal)
    {
        nameof(FreeformHelperViewModel.ShowCad),
        nameof(FreeformHelperViewModel.ShowRegular),
        nameof(FreeformHelperViewModel.ColorCadByArea),
        nameof(FreeformHelperViewModel.ShowNotchCanvasPreview),
        nameof(FreeformHelperViewModel.ShowNotchToRegularLabels),
        nameof(FreeformHelperViewModel.XChannels),
        nameof(FreeformHelperViewModel.YChannels),
        nameof(FreeformHelperViewModel.CascadeNum),
        nameof(FreeformHelperViewModel.CoordinatePixelWidth),
        nameof(FreeformHelperViewModel.CoordinatePixelHeight),
        nameof(FreeformHelperViewModel.CoordinatePreferredAaOutlineLayerName),
        nameof(FreeformHelperViewModel.SelectedScanOrder),
        nameof(FreeformHelperViewModel.SelectedScanOrderOption), // UI proxy; changes affect the underlying setting.
        nameof(FreeformHelperViewModel.GridAlignmentMode),
        nameof(FreeformHelperViewModel.SelectedGridAlignmentOption), // UI proxy
        nameof(FreeformHelperViewModel.RegularSourceMode),
        nameof(FreeformHelperViewModel.SelectedRegularSourceModeOption), // UI proxy
        nameof(FreeformHelperViewModel.GridPaddingPercent),
        nameof(FreeformHelperViewModel.ActiveAreaWidth),
        nameof(FreeformHelperViewModel.ActiveAreaHeight),
        nameof(FreeformHelperViewModel.ActiveAreaPixelsX),
        nameof(FreeformHelperViewModel.ActiveAreaPixelsY),
        nameof(FreeformHelperViewModel.PanelBiasX),
        nameof(FreeformHelperViewModel.PanelBiasY),
        nameof(FreeformHelperViewModel.MatchThreshold),
        nameof(FreeformHelperViewModel.FreeformAxisThreshold),
        nameof(FreeformHelperViewModel.EnableAutoDetectXy),
        nameof(FreeformHelperViewModel.EnableFreeformEdgeSpecialization),
        nameof(FreeformHelperViewModel.AutoReplayStep2AfterProjectLoad),
        nameof(FreeformHelperViewModel.CadFillOpacity),
        nameof(FreeformHelperViewModel.CadLineOpacity),
        nameof(FreeformHelperViewModel.RegularFillOpacity),
        nameof(FreeformHelperViewModel.RegularLineOpacity),
        nameof(FreeformHelperViewModel.AreaBucketTolerance),
        nameof(FreeformHelperViewModel.MaxAreaBuckets),
        nameof(FreeformHelperViewModel.GlobalFontSizePercent),
        nameof(FreeformHelperViewModel.UseLocalSizing),
        nameof(FreeformHelperViewModel.IsWidthRowLocal),
        nameof(FreeformHelperViewModel.IsHeightColumnLocal),
        nameof(FreeformHelperViewModel.ImportOnlyClosedPolylines),
        nameof(FreeformHelperViewModel.ImportBlockPolylines),
        nameof(FreeformHelperViewModel.MappingWeightIou),
        nameof(FreeformHelperViewModel.MappingWeightCentroidDistance),
        nameof(FreeformHelperViewModel.MappingWeightAreaRatio),
        nameof(FreeformHelperViewModel.MappingLowConfidenceThreshold),
        nameof(FreeformHelperViewModel.MappingAmbiguousMargin),
        nameof(FreeformHelperViewModel.MappingCandidateNumber),
        nameof(FreeformHelperViewModel.MappingCandidatePaddingCells),
        nameof(FreeformHelperViewModel.CadOutputFwDiffIndexStart),
        nameof(FreeformHelperViewModel.CadOutputFwDiffAutoMode),
        nameof(FreeformHelperViewModel.SelectedCadOutputFwDiffAutoModeOption),
        nameof(FreeformHelperViewModel.CadOutputFwDiffIndexAnchorCadId),
        nameof(FreeformHelperViewModel.EnableV21),
        nameof(FreeformHelperViewModel.EnableV22),
        nameof(FreeformHelperViewModel.NullValue),
        nameof(FreeformHelperViewModel.NotchThresholdQ7),
        nameof(FreeformHelperViewModel.NotchThresholdPercent),
        nameof(FreeformHelperViewModel.LinkNotchThresholds),
        nameof(FreeformHelperViewModel.EnableToRegular),
        nameof(FreeformHelperViewModel.EnableToFull),
        nameof(FreeformHelperViewModel.SelectedNotchCompensationModelOption),
        nameof(FreeformHelperViewModel.ToFullStrictOverlapPercent),
        nameof(FreeformHelperViewModel.EnableToFullRuleEngine),
        nameof(FreeformHelperViewModel.EnableToFullRuleTrace),
        nameof(FreeformHelperViewModel.EnableBoundaryVirtualAreaCap),
        nameof(FreeformHelperViewModel.BoundaryVirtualAreaCapPercent),
        nameof(FreeformHelperViewModel.EnableTargetCoverageGuard),
        nameof(FreeformHelperViewModel.TargetCoverageCapPercent),
        nameof(FreeformHelperViewModel.SelectedNotchExportProfileOption),
        nameof(FreeformHelperViewModel.HighlightStrokeWidthAdjust),
        nameof(FreeformHelperViewModel.NotchPreviewAutoPlayEnabled),
        nameof(FreeformHelperViewModel.NotchPreviewAutoPlayIntervalMs)
    });

    internal static bool IsDirtySetting(string propertyName) => _dirtySettingNames.Value.Contains(propertyName);

    internal static decimal NormalizeLineOpacity(double value)
    {
        // Historical snapshots could deserialize missing line opacity as 0.
        // Treat non-positive values as default-visible (100%).
        if (value <= 0.0)
        {
            return 1.0m;
        }

        return (decimal)Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>
    /// Gets or sets the preferred AA outline layer name used by Coordinate.
    /// </summary>
    public string CoordinatePreferredAaOutlineLayerName
    {
        get => _gridBuild.CoordinatePreferredAaOutlineLayerName;
        set
        {
            if (_gridBuild.CoordinatePreferredAaOutlineLayerName == value)
            {
                return;
            }

            _notifications.Changing(nameof(CoordinatePreferredAaOutlineLayerName));
            _gridBuild = _gridBuild with { CoordinatePreferredAaOutlineLayerName = value };
            _operations.CoordinatePreferredAaOutlineLayerNameChanged(value);
            _notifications.Changed(nameof(CoordinatePreferredAaOutlineLayerName));
        }
    }

    /// <summary>
    /// Gets or sets the maximum number of area buckets to use for coloring pads.
    /// </summary>
    public decimal MaxAreaBuckets
    {
        get => _gridBuild.MaxAreaBuckets;
        set
        {
            if (_gridBuild.MaxAreaBuckets == value)
            {
                return;
            }

            TrackMaxAreaBucketsUndo();
            _notifications.Changing(nameof(MaxAreaBuckets));
            _gridBuild = _gridBuild with { MaxAreaBuckets = value };
            _notifications.Changed(nameof(MaxAreaBuckets));
        }
    }

    /// <summary>
    /// Gets or sets the area bucket tolerance for coloring pads by area.
    /// </summary>
    public decimal AreaBucketTolerance
    {
        get => _gridBuild.AreaBucketTolerance;
        set
        {
            if (_gridBuild.AreaBucketTolerance == value)
            {
                return;
            }

            TrackAreaBucketToleranceUndo();
            _notifications.Changing(nameof(AreaBucketTolerance));
            _gridBuild = _gridBuild with { AreaBucketTolerance = value };
            _notifications.Changed(nameof(AreaBucketTolerance));
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether height adjustment is column-local.
    /// </summary>
    public bool IsHeightColumnLocal
    {
        get => _gridBuild.IsHeightColumnLocal;
        set
        {
            if (_gridBuild.IsHeightColumnLocal == value)
            {
                return;
            }

            _notifications.Changing(nameof(IsHeightColumnLocal));
            _gridBuild = _gridBuild with { IsHeightColumnLocal = value };
            OnIsHeightColumnLocalChanged(value);
            _notifications.Changed(nameof(IsHeightColumnLocal));
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether width adjustment is row-local.
    /// </summary>
    public bool IsWidthRowLocal
    {
        get => _gridBuild.IsWidthRowLocal;
        set
        {
            if (_gridBuild.IsWidthRowLocal == value)
            {
                return;
            }

            _notifications.Changing(nameof(IsWidthRowLocal));
            _gridBuild = _gridBuild with { IsWidthRowLocal = value };
            OnIsWidthRowLocalChanged(value);
            _notifications.Changed(nameof(IsWidthRowLocal));
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether local sizing (row-local width, column-local height) is enabled.
    /// </summary>
    public bool UseLocalSizing
    {
        get => _gridBuild.UseLocalSizing;
        set
        {
            if (_gridBuild.UseLocalSizing == value)
            {
                return;
            }

            _notifications.Changing(nameof(UseLocalSizing));
            _gridBuild = _gridBuild with { UseLocalSizing = value };
            OnUseLocalSizingChanged(value);
            _notifications.Changed(nameof(UseLocalSizing));
        }
    }

    /// <summary>
    /// Gets or sets the currently selected <see cref="RegularSourceMode"/> enumeration value.
    /// </summary>
    public RegularSourceMode RegularSourceMode
    {
        get => _gridBuild.RegularSourceMode;
        set
        {
            if (_gridBuild.RegularSourceMode == value)
            {
                return;
            }

            _notifications.Changing(nameof(RegularSourceMode));
            _gridBuild = _gridBuild with { RegularSourceMode = value };
            OnRegularSourceModeChanged();
            _notifications.Changed(nameof(RegularSourceMode));
        }
    }

    /// <summary>
    /// Gets or sets the currently selected <see cref="GridAlignmentMode"/> enumeration value.
    /// </summary>
    public GridAlignmentMode GridAlignmentMode
    {
        get => _gridBuild.GridAlignmentMode;
        set
        {
            if (_gridBuild.GridAlignmentMode == value)
            {
                return;
            }

            TrackGridAlignmentModeUndo();
            _notifications.Changing(nameof(GridAlignmentMode));
            _gridBuild = _gridBuild with { GridAlignmentMode = value };
            OnGridAlignmentModeChanged();
            _notifications.Changed(nameof(GridAlignmentMode));
        }
    }

    /// <summary>
    /// Gets or sets the currently selected <see cref="ScanOrder"/> enumeration value.
    /// </summary>
    public ScanOrder SelectedScanOrder
    {
        get => _gridBuild.SelectedScanOrder;
        set
        {
            if (_gridBuild.SelectedScanOrder == value)
            {
                return;
            }

            TrackSelectedScanOrderUndo();
            _notifications.Changing(nameof(SelectedScanOrder));
            _gridBuild = _gridBuild with { SelectedScanOrder = value };
            OnSelectedScanOrderChanged();
            _notifications.Changed(nameof(SelectedScanOrder));
        }
    }

    /// <summary>
    /// Gets or sets helper text for DXF regular-source validation and suggested IC/grid settings.
    /// </summary>
    public string DxfRegularSourceHint
    {
        get => _layerSource.DxfRegularSourceHint;
        set
        {
            if (_layerSource.DxfRegularSourceHint == value)
            {
                return;
            }

            _notifications.Changing(nameof(DxfRegularSourceHint));
            _layerSource = _layerSource with { DxfRegularSourceHint = value };
            _notifications.Changed(nameof(DxfRegularSourceHint));
        }
    }

    /// <summary>
    /// Gets or sets the currently selected layer option for DXF regular source mode.
    /// </summary>
    public RegularSourceLayerOption SelectedRegularSourceLayerOption
    {
        get => _layerSource.SelectedRegularSourceLayerOption;
        set
        {
            if (_layerSource.SelectedRegularSourceLayerOption == value)
            {
                return;
            }

            _notifications.Changing(nameof(SelectedRegularSourceLayerOption));
            _layerSource = _layerSource with { SelectedRegularSourceLayerOption = value };
            _notifications.Changed(nameof(SelectedRegularSourceLayerOption));
        }
    }

    /// <summary>
    /// Gets or sets the helper text shown under bounds layer selector,
    /// including truncation hint when available layers exceed dropdown cap.
    /// </summary>
    public string BoundLayerOptionSummary
    {
        get => _layerSource.BoundLayerOptionSummary;
        set
        {
            if (_layerSource.BoundLayerOptionSummary == value)
            {
                return;
            }

            _notifications.Changing(nameof(BoundLayerOptionSummary));
            _layerSource = _layerSource with { BoundLayerOptionSummary = value };
            _notifications.Changed(nameof(BoundLayerOptionSummary));
        }
    }

    /// <summary>
    /// Gets or sets the currently selected layer option for bounding the grid.
    /// </summary>
    public BoundLayerOption SelectedBoundLayerOption
    {
        get => _layerSource.SelectedBoundLayerOption;
        set
        {
            if (_layerSource.SelectedBoundLayerOption == value)
            {
                return;
            }

            _notifications.Changing(nameof(SelectedBoundLayerOption));
            _layerSource = _layerSource with { SelectedBoundLayerOption = value };
            _notifications.Changed(nameof(SelectedBoundLayerOption));
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether any CAD layers are available.
    /// Used to hide the layer section when no DXF is loaded.
    /// </summary>
    public bool HasCadLayers
    {
        get => _layerSource.HasCadLayers;
        set
        {
            if (_layerSource.HasCadLayers == value)
            {
                return;
            }

            _notifications.Changing(nameof(HasCadLayers));
            _layerSource = _layerSource with { HasCadLayers = value };
            _notifications.Changed(nameof(HasCadLayers));
        }
    }

    private void OnSelectedScanOrderChanged()
    {
        if (_suppression.IsScanOrderSelectionSyncActive) return;

        using (_suppression.EnterScanOrderSelectionSync())
        {
            _notifications.Changed(nameof(SelectedScanOrderOption));
        }
    }

    private void OnGridAlignmentModeChanged()
    {
        if (_suppression.IsGridAlignmentSelectionSyncActive) return;

        using (_suppression.EnterGridAlignmentSelectionSync())
        {
            _notifications.Changed(nameof(SelectedGridAlignmentOption));
        }
    }

    private void OnRegularSourceModeChanged()
    {
        if (_suppression.IsRegularSourceModeSelectionSyncActive) return;

        using (_suppression.EnterRegularSourceModeSelectionSync())
        {
            _notifications.Changed(nameof(SelectedRegularSourceModeOption));
        }
    }

    // Sizing scopes for manual adjustments.

    /// <summary>
    /// Synchronizes <see cref="IsWidthRowLocal"/> and <see cref="IsHeightColumnLocal"/>
    /// before the outer property notification.
    /// </summary>
    /// <param name="value">The new value of <see cref="UseLocalSizing"/>.</param>
    private void OnUseLocalSizingChanged(bool value)
    {
        if (_suppression.IsScopeSyncActive) return;
        using (_suppression.EnterScopeSync())
        {
            IsWidthRowLocal = value;
            IsHeightColumnLocal = value;
        }
    }

    /// <summary>
    /// Synchronizes <see cref="UseLocalSizing"/> before the width-scope notification.
    /// </summary>
    /// <param name="value">The new value of <see cref="IsWidthRowLocal"/>.</param>
    private void OnIsWidthRowLocalChanged(bool value)
    {
        if (_suppression.IsScopeSyncActive) return;
        using (_suppression.EnterScopeSync())
        {
            UseLocalSizing = value && IsHeightColumnLocal;
        }
    }

    /// <summary>
    /// Synchronizes <see cref="UseLocalSizing"/> before the height-scope notification.
    /// </summary>
    /// <param name="value">The new value of <see cref="IsHeightColumnLocal"/>.</param>
    private void OnIsHeightColumnLocalChanged(bool value)
    {
        if (_suppression.IsScopeSyncActive) return;
        using (_suppression.EnterScopeSync())
        {
            UseLocalSizing = IsWidthRowLocal && value;
        }
    }

    private void TrackGridAlignmentModeUndo()
    {
        var previous = GridAlignmentMode;
        _operations.PushUndo(() => GridAlignmentMode = previous, "Alignment mode");
    }

    private void TrackSelectedScanOrderUndo()
    {
        var previous = SelectedScanOrder;
        _operations.PushUndo(() => SelectedScanOrder = previous, "Scan order");
    }

    private void TrackMaxAreaBucketsUndo()
    {
        var previous = MaxAreaBuckets;
        _operations.PushUndo(() => MaxAreaBuckets = previous, "Max area buckets");
    }

    private void TrackAreaBucketToleranceUndo()
    {
        var previous = AreaBucketTolerance;
        _operations.PushUndo(() => AreaBucketTolerance = previous, "Area bucket tolerance");
    }
}
