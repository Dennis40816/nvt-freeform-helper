// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Threading;
using FreeformHelper.Application.Services;
using FreeformHelper.Infrastructure.Project;
using Nvt.Core.Avalonia.Threading;

namespace FreeformHelper.UI.Services;

/// <summary>Owns the app general settings save state and coordinates its load, deferral and write. UI thread only after construction.</summary>
internal sealed class AppGeneralPersistenceCoordinator
{
    private static readonly TimeSpan _appGeneralSettingsPersistDebounce = TimeSpan.FromMilliseconds(450);
    private readonly IAppGeneralPersistenceHost _host;

    internal AppGeneralPersistenceCoordinator(IAppGeneralPersistenceHost host) => _host = host;

    /// <summary>Gets the debounce timer that writes the app general settings. It is created on first use on the UI thread.</summary>
    internal DispatcherTimer? PersistTimer { get; private set; }

    /// <summary>Gets or sets a value indicating whether writes wait for the next successful project save after a project load.</summary>
    internal bool DeferAfterProjectLoad { get; set; }

    /// <summary>Gets or sets a value indicating whether changes are not persisted, for example while settings are applied in bulk.</summary>
    internal bool SuppressPersistence { get; set; }

    /// <summary>Gets or sets a value indicating whether a change waited for the next successful project save.</summary>
    internal bool HasDeferredChanges { get; set; }

    /// <summary>Gets the view and import snapshots of the last loaded or saved app general settings.</summary>
    internal AppGeneralSettingsSnapshot Snapshot { get; private set; } = new(new(), new());

    internal void InitializeAppGeneralSettingsPersistence()
    {
        _ = EnsureAppGeneralSettingsPersistTimer();
    }

    private DispatcherTimer? EnsureAppGeneralSettingsPersistTimer()
    {
        if (PersistTimer is not null)
        {
            return PersistTimer;
        }

        if (!UiThread.IsCurrent(out _, out _))
        {
            return null;
        }

        var timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = _appGeneralSettingsPersistDebounce,
        };
        timer.Tick += OnAppGeneralSettingsPersistTimerTick;
        PersistTimer = timer;
        return timer;
    }

    private void OnAppGeneralSettingsPersistTimerTick(object? sender, EventArgs e)
    {
        PersistTimer?.Stop();
        PersistAppGeneralSettingsNow();
    }

    internal void SchedulePersistAppGeneralSettings()
    {
        if (SuppressPersistence || _host.IsLoadingSettings)
        {
            return;
        }

        if (ShouldDeferAppGeneralSettingsPersistence())
        {
            HasDeferredChanges = true;
            return;
        }

        var timer = EnsureAppGeneralSettingsPersistTimer();
        timer?.Stop();
        timer?.Start();
    }

    internal void PersistAppGeneralSettingsNow(bool forceWhenDeferred = false)
    {
        if (SuppressPersistence || _host.IsLoadingSettings)
        {
            return;
        }

        if (!forceWhenDeferred && ShouldDeferAppGeneralSettingsPersistence())
        {
            HasDeferredChanges = true;
            return;
        }

        try
        {
            var uiSnapshot = _host.BuildUiSnapshot();
            var document = new AppGeneralSettingsDocument
            {
                View = CloneViewSnapshot(uiSnapshot.View),
                Import = CloneImportSnapshot(uiSnapshot.Import),
                Behavior = new AppGeneralBehaviorSettings
                {
                    ApplyVisualPreferencesOnProjectLoad = _host.ApplyAppVisualPreferencesOnProjectLoad
                }
            };
            _host.SaveAppGeneralSettings(document);
            Snapshot = new(
                CloneViewSnapshot(document.View),
                CloneImportSnapshot(document.Import));
            HasDeferredChanges = false;
            _host.ReportAppGeneralSettingsPersisted();
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            _host.ReportAppGeneralPersistenceFailure(ex);
        }
    }

    private bool ShouldDeferAppGeneralSettingsPersistence()
    {
        return DeferAfterProjectLoad;
    }

    internal void MarkProjectLoadedForAppGeneralPersistence()
    {
        DeferAfterProjectLoad = true;
        PersistTimer?.Stop();
    }

    internal void FlushDeferredAppGeneralSettingsIfNeeded()
    {
        if (!DeferAfterProjectLoad || !HasDeferredChanges)
        {
            return;
        }

        PersistAppGeneralSettingsNow(forceWhenDeferred: true);
    }

    internal void TryApplyAppGeneralSettingsLayer()
    {
        var document = _host.LoadAppGeneralSettings();
        if (document is null)
        {
            return;
        }

        Snapshot = new(
            CloneViewSnapshot(document.View),
            CloneImportSnapshot(document.Import));
        using (_host.EnterSettingsLoading())
        {
            _host.ApplyAppVisualPreferencesOnProjectLoad = document.Behavior.ApplyVisualPreferencesOnProjectLoad;
        }
        _host.ReplaceProjectUiSnapshot(new ProjectUiSnapshot
        {
            View = CloneViewSnapshot(Snapshot.View),
            Import = CloneImportSnapshot(Snapshot.Import)
        });
        _host.ReportAppGeneralSettingsLoaded();
    }

    internal void TryApplyAppGeneralVisualPreferencesAfterProjectLoad()
    {
        if (!_host.ApplyAppVisualPreferencesOnProjectLoad)
        {
            return;
        }

        _host.ApplyViewSnapshot(CloneViewSnapshot(Snapshot.View));
        _host.ReportAppVisualPreferencesApplied();
    }

    private static UiViewSnapshot CloneViewSnapshot(UiViewSnapshot source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new UiViewSnapshot
        {
            ShowCad = source.ShowCad,
            ShowRegular = source.ShowRegular,
            HighlightUnmatched = source.HighlightUnmatched,
            HighlightFreeform = source.HighlightFreeform,
            ColorCadByArea = source.ColorCadByArea,
            CadLineWidth = source.CadLineWidth,
            CadFillOpacity = source.CadFillOpacity,
            CadLineOpacity = source.CadLineOpacity,
            CadLineColor = source.CadLineColor,
            RegularLineWidth = source.RegularLineWidth,
            HighlightStrokeWidthAdjust = source.HighlightStrokeWidthAdjust,
            RegularFillOpacity = source.RegularFillOpacity,
            RegularLineOpacity = source.RegularLineOpacity,
            RegularLineColor = source.RegularLineColor,
            RegularSelectedColor = source.RegularSelectedColor,
            RegularSelectedFillOpacity = source.RegularSelectedFillOpacity,
            AreaBucketTolerance = source.AreaBucketTolerance,
            MaxAreaBuckets = source.MaxAreaBuckets,
            ShowDiffIndexOverlay = source.ShowDiffIndexOverlay,
            ShowNotchCanvasPreview = source.ShowNotchCanvasPreview,
            ShowNotchToRegularLabels = source.ShowNotchToRegularLabels,
            GlobalFontSizePercent = source.GlobalFontSizePercent,
            NotchPreviewVisualizationStep = source.NotchPreviewVisualizationStep,
            NotchPreviewAutoPlayEnabled = source.NotchPreviewAutoPlayEnabled,
            NotchPreviewAutoPlayIntervalMs = source.NotchPreviewAutoPlayIntervalMs,
            NotchExportFileType = source.NotchExportFileType,
            DxfLayerImagePreferredLayer = source.DxfLayerImagePreferredLayer,
            DxfLayerImageWidthPixels = source.DxfLayerImageWidthPixels,
            DxfLayerImageHeightPixels = source.DxfLayerImageHeightPixels,
            DxfLayerImageLineWidthPixels = source.DxfLayerImageLineWidthPixels,
            DxfLayerImagePaddingXPixels = source.DxfLayerImagePaddingXPixels,
            DxfLayerImagePaddingYPixels = source.DxfLayerImagePaddingYPixels,
            DxfLayerImageFormat = source.DxfLayerImageFormat,
            DxfLayerImageUseDarkTheme = source.DxfLayerImageUseDarkTheme,
            CoordinatePixelWidth = source.CoordinatePixelWidth,
            CoordinatePixelHeight = source.CoordinatePixelHeight,
            CoordinatePreferredAaOutlineLayerName = source.CoordinatePreferredAaOutlineLayerName,
            LayerSelections = source.LayerSelections
                .Select(static layer => new LayerSelectionSnapshot
                {
                    Name = layer.Name,
                    IsSelected = layer.IsSelected
                })
                .ToList()
        };
    }

    private static UiImportSnapshot CloneImportSnapshot(UiImportSnapshot source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new UiImportSnapshot
        {
            OnlyClosedPolylines = source.OnlyClosedPolylines,
            IncludeBlockPolylines = source.IncludeBlockPolylines,
            LogLevel = source.LogLevel
        };
    }
}
