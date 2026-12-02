// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    partial void OnCoordinatePixelWidthChanged(decimal value)
    {
        if (_isLoadingSettings)
        {
            return;
        }

        var clamped = CoordinatePixelSizePolicy.Normalize(value);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                CoordinatePixelWidth = clamped;
            }
        }
    }

    partial void OnCoordinatePixelHeightChanged(decimal value)
    {
        if (_isLoadingSettings)
        {
            return;
        }

        var clamped = CoordinatePixelSizePolicy.Normalize(value);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                CoordinatePixelHeight = clamped;
            }
        }
    }

    partial void OnCoordinatePreferredAaOutlineLayerNameChanged(string value)
    {
        if (_isLoadingSettings)
        {
            return;
        }

        var normalized = value?.Trim() ?? string.Empty;
        if (!string.Equals(value, normalized, StringComparison.Ordinal))
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                CoordinatePreferredAaOutlineLayerName = normalized;
            }
        }
    }

    /// <summary>
    /// Gets or sets the preferred AA outline layer name used by Coordinate.
    /// </summary>
    public string CoordinatePreferredAaOutlineLayerName
    {
        get => SettingsState.CoordinatePreferredAaOutlineLayerName;
        set => SettingsState.CoordinatePreferredAaOutlineLayerName = value;
    }

    partial void OnCoordinatePreferredAaOutlineLayerNameChanged(string value);

    /// <summary>
    /// Gets or sets the maximum number of area buckets to use for coloring pads.
    /// </summary>
    public decimal MaxAreaBuckets
    {
        get => SettingsState.MaxAreaBuckets;
        set => SettingsState.MaxAreaBuckets = value;
    }

    /// <summary>
    /// Gets or sets the area bucket tolerance for coloring pads by area.
    /// </summary>
    public decimal AreaBucketTolerance
    {
        get => SettingsState.AreaBucketTolerance;
        set => SettingsState.AreaBucketTolerance = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether height adjustment is column-local.
    /// </summary>
    public bool IsHeightColumnLocal
    {
        get => SettingsState.IsHeightColumnLocal;
        set => SettingsState.IsHeightColumnLocal = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether width adjustment is row-local.
    /// </summary>
    public bool IsWidthRowLocal
    {
        get => SettingsState.IsWidthRowLocal;
        set => SettingsState.IsWidthRowLocal = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether local sizing (row-local width, column-local height) is enabled.
    /// </summary>
    public bool UseLocalSizing
    {
        get => SettingsState.UseLocalSizing;
        set => SettingsState.UseLocalSizing = value;
    }

    /// <summary>
    /// Gets or sets the currently selected <see cref="RegularSourceMode"/> enumeration value.
    /// </summary>
    public RegularSourceMode RegularSourceMode
    {
        get => SettingsState.RegularSourceMode;
        set => SettingsState.RegularSourceMode = value;
    }

    /// <summary>
    /// Gets or sets the currently selected <see cref="GridAlignmentMode"/> enumeration value.
    /// </summary>
    public GridAlignmentMode GridAlignmentMode
    {
        get => SettingsState.GridAlignmentMode;
        set => SettingsState.GridAlignmentMode = value;
    }

    /// <summary>
    /// Gets or sets the currently selected <see cref="ScanOrder"/> enumeration value.
    /// </summary>
    public ScanOrder SelectedScanOrder
    {
        get => SettingsState.SelectedScanOrder;
        set => SettingsState.SelectedScanOrder = value;
    }

    /// <summary>
    /// Gets or sets helper text for DXF regular-source validation and suggested IC/grid settings.
    /// </summary>
    public string DxfRegularSourceHint
    {
        get => SettingsState.DxfRegularSourceHint;
        set => SettingsState.DxfRegularSourceHint = value;
    }

    /// <summary>
    /// Gets or sets the currently selected layer option for DXF regular source mode.
    /// </summary>
    public RegularSourceLayerOption SelectedRegularSourceLayerOption
    {
        get => SettingsState.SelectedRegularSourceLayerOption;
        set => SettingsState.SelectedRegularSourceLayerOption = value;
    }

    /// <summary>
    /// Gets or sets the helper text shown under bounds layer selector,
    /// including truncation hint when available layers exceed dropdown cap.
    /// </summary>
    public string BoundLayerOptionSummary
    {
        get => SettingsState.BoundLayerOptionSummary;
        set => SettingsState.BoundLayerOptionSummary = value;
    }

    /// <summary>
    /// Gets or sets the currently selected layer option for bounding the grid.
    /// </summary>
    public BoundLayerOption SelectedBoundLayerOption
    {
        get => SettingsState.SelectedBoundLayerOption;
        set => SettingsState.SelectedBoundLayerOption = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether any CAD layers are available.
    /// Used to hide the layer section when no DXF is loaded.
    /// </summary>
    public bool HasCadLayers
    {
        get => SettingsState.HasCadLayers;
        set => SettingsState.HasCadLayers = value;
    }

    /// <summary>
    /// Gets or sets the panel pixel count across the active area width. Zero means not set.
    /// The project settings hold the value, so no second copy exists.
    /// </summary>
    public decimal ActiveAreaPixelsX
    {
        get => _projectFile.Settings.ActiveAreaPixels.X ?? 0;
        set
        {
            var next = NormalizeActiveAreaPixels(value);
            if (_projectFile.Settings.ActiveAreaPixels.X == next)
            {
                return;
            }

            var previous = ActiveAreaPixelsX;
            _projectFile.Settings.ActiveAreaPixels.X = next;
            TrackUndo(previous, next ?? 0, RestoreActiveAreaPixelsX, "AA pixels X");
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets the panel pixel count across the active area height. Zero means not set.
    /// The project settings hold the value, so no second copy exists.
    /// </summary>
    public decimal ActiveAreaPixelsY
    {
        get => _projectFile.Settings.ActiveAreaPixels.Y ?? 0;
        set
        {
            var next = NormalizeActiveAreaPixels(value);
            if (_projectFile.Settings.ActiveAreaPixels.Y == next)
            {
                return;
            }

            var previous = ActiveAreaPixelsY;
            _projectFile.Settings.ActiveAreaPixels.Y = next;
            TrackUndo(previous, next ?? 0, RestoreActiveAreaPixelsY, "AA pixels Y");
            OnPropertyChanged();
        }
    }

    private void RestoreActiveAreaPixelsX(decimal value) => ActiveAreaPixelsX = value;

    private void RestoreActiveAreaPixelsY(decimal value) => ActiveAreaPixelsY = value;

    internal static int? NormalizeActiveAreaPixels(decimal value)
    {
        return value < 1m
            ? null
            : (int)Math.Min(Math.Round(value), FreeformHelper.Application.Services.ActiveAreaPixelPitch.MaxPixels);
    }
}
