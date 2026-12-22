// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;
using FreeformHelper.Infrastructure.Project;

namespace FreeformHelper.UI.ViewModels;

internal sealed partial class MatchingWorkspaceViewModel
{
    // UI thread only. Grid, coordinate compatibility and Step 2 setters replace this same record.
    internal GridAndMatchSettings GridAndMatch { get; set; } = GridAndMatchSettings.Initial;

    internal SettingsStateViewModel SettingsState { get; }

    private bool _autoReplayStep2AfterProjectLoad = true;

    public decimal XChannels
    {
        get => GridAndMatch.XChannels;
        set
        {
            if (GridAndMatch.XChannels == value)
            {
                return;
            }

            TrackXChannelsUndo();
            _notifications.Changing(nameof(XChannels));
            GridAndMatch = GridAndMatch with { XChannels = value };
            _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeX));
            _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeXSummary));
            _notifications.Changed(nameof(XChannels));
        }
    }

    public decimal YChannels
    {
        get => GridAndMatch.YChannels;
        set
        {
            if (GridAndMatch.YChannels == value)
            {
                return;
            }

            TrackYChannelsUndo();
            _notifications.Changing(nameof(YChannels));
            GridAndMatch = GridAndMatch with { YChannels = value };
            _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeY));
            _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeYSummary));
            _notifications.Changed(nameof(YChannels));
        }
    }

    public decimal CascadeNum
    {
        get => GridAndMatch.CascadeNum;
        set
        {
            if (GridAndMatch.CascadeNum == value)
            {
                return;
            }

            TrackCascadeNumUndo();
            _notifications.Changing(nameof(CascadeNum));
            GridAndMatch = GridAndMatch with { CascadeNum = value };
            _notifications.Changed(nameof(CascadeNum));
        }
    }

    public decimal GridPaddingPercent
    {
        get => GridAndMatch.GridPaddingPercent;
        set
        {
            if (GridAndMatch.GridPaddingPercent == value)
            {
                return;
            }

            TrackGridPaddingPercentUndo();
            _notifications.Changing(nameof(GridPaddingPercent));
            GridAndMatch = GridAndMatch with { GridPaddingPercent = value };
            _notifications.Changed(nameof(GridPaddingPercent));
        }
    }

    public decimal ActiveAreaWidth
    {
        get => GridAndMatch.ActiveAreaWidth;
        set
        {
            if (GridAndMatch.ActiveAreaWidth == value)
            {
                return;
            }

            TrackActiveAreaWidthUndo();
            _notifications.Changing(nameof(ActiveAreaWidth));
            GridAndMatch = GridAndMatch with { ActiveAreaWidth = value };
            if (!SettingsState.IsLoadingSettings)
            {
                _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeX));
                _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeXSummary));
            }
            _notifications.Changed(nameof(ActiveAreaWidth));
        }
    }

    public decimal ActiveAreaHeight
    {
        get => GridAndMatch.ActiveAreaHeight;
        set
        {
            if (GridAndMatch.ActiveAreaHeight == value)
            {
                return;
            }

            TrackActiveAreaHeightUndo();
            _notifications.Changing(nameof(ActiveAreaHeight));
            GridAndMatch = GridAndMatch with { ActiveAreaHeight = value };
            if (!SettingsState.IsLoadingSettings)
            {
                _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeY));
                _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeYSummary));
            }
            _notifications.Changed(nameof(ActiveAreaHeight));
        }
    }

    public decimal PanelBiasX
    {
        get => GridAndMatch.PanelBiasX;
        set
        {
            if (GridAndMatch.PanelBiasX == value)
            {
                return;
            }

            _notifications.Changing(nameof(PanelBiasX));
            GridAndMatch = GridAndMatch with { PanelBiasX = value };
            _notifications.Changed(nameof(PanelBiasX));
        }
    }

    public decimal PanelBiasY
    {
        get => GridAndMatch.PanelBiasY;
        set
        {
            if (GridAndMatch.PanelBiasY == value)
            {
                return;
            }

            _notifications.Changing(nameof(PanelBiasY));
            GridAndMatch = GridAndMatch with { PanelBiasY = value };
            _notifications.Changed(nameof(PanelBiasY));
        }
    }

    public decimal MatchThreshold
    {
        get => GridAndMatch.MatchThreshold;
        set
        {
            if (GridAndMatch.MatchThreshold == value) return;

            TrackMatchThresholdUndo();
            _notifications.Changing(nameof(MatchThreshold));
            GridAndMatch = GridAndMatch with { MatchThreshold = value };
            _notifications.Changed(nameof(MatchThreshold));
        }
    }

    public decimal FreeformAxisThreshold
    {
        get => GridAndMatch.FreeformAxisThreshold;
        set
        {
            if (GridAndMatch.FreeformAxisThreshold == value) return;

            TrackFreeformAxisThresholdUndo();
            _notifications.Changing(nameof(FreeformAxisThreshold));
            GridAndMatch = GridAndMatch with { FreeformAxisThreshold = value };
            _notifications.Changed(nameof(FreeformAxisThreshold));
        }
    }

    public bool EnableAutoDetectXy
    {
        get => GridAndMatch.EnableAutoDetectXy;
        set
        {
            if (GridAndMatch.EnableAutoDetectXy == value) return;

            TrackEnableAutoDetectXyUndo();
            _notifications.Changing(nameof(EnableAutoDetectXy));
            GridAndMatch = GridAndMatch with { EnableAutoDetectXy = value };
            _notifications.Changed(nameof(EnableAutoDetectXy));
        }
    }

    public bool EnableFreeformEdgeSpecialization
    {
        get => GridAndMatch.EnableFreeformEdgeSpecialization;
        set
        {
            if (GridAndMatch.EnableFreeformEdgeSpecialization == value) return;

            TrackEnableFreeformEdgeSpecializationUndo();
            _notifications.Changing(nameof(EnableFreeformEdgeSpecialization));
            GridAndMatch = GridAndMatch with { EnableFreeformEdgeSpecialization = value };
            _notifications.Changed(nameof(EnableFreeformEdgeSpecialization));
        }
    }

    public bool AutoReplayStep2AfterProjectLoad
    {
        get => _autoReplayStep2AfterProjectLoad;
        set
        {
            if (_autoReplayStep2AfterProjectLoad == value) return;

            _notifications.Changing(nameof(AutoReplayStep2AfterProjectLoad));
            _autoReplayStep2AfterProjectLoad = value;
            _notifications.Changed(nameof(AutoReplayStep2AfterProjectLoad));
        }
    }

    // The caller holds the settings-loading scope, so these writes record no edit.
    internal void LoadSettings(ProjectSettings settings)
    {
        MatchThreshold = (decimal)settings.Matching.MatchThreshold;
        FreeformAxisThreshold = (decimal)settings.Matching.FreeformAxisThreshold;
        EnableAutoDetectXy = settings.Matching.EnableAutoDetectXy;
        EnableFreeformEdgeSpecialization = settings.Matching.EnableFreeformEdgeSpecialization;
        AutoReplayStep2AfterProjectLoad = settings.View.AutoReplayStep2AfterProjectLoad;
    }

    internal void WriteSettings(ProjectSettings settings)
    {
        settings.Matching.MatchThreshold = Math.Clamp((double)MatchThreshold, 0.0, 1.0);
        settings.Matching.FreeformAxisThreshold = Math.Clamp((double)FreeformAxisThreshold, 0.0, 1.0);
        settings.Matching.EnableAutoDetectXy = EnableAutoDetectXy;
        settings.Matching.EnableFreeformEdgeSpecialization = EnableFreeformEdgeSpecialization;
        settings.View.AutoReplayStep2AfterProjectLoad = AutoReplayStep2AfterProjectLoad;
    }

    // The UI copy is not clamped. Values without a control come from the previous copy.
    internal UiMatchingSnapshot CreateUiSnapshot(UiMatchingSnapshot previous) => new()
    {
        MatchMode = previous.MatchMode,
        MatchThreshold = (double)MatchThreshold,
        FreeformAxisThreshold = (double)FreeformAxisThreshold,
        EnableAutoDetectXy = EnableAutoDetectXy,
        EnableFreeformEdgeSpecialization = EnableFreeformEdgeSpecialization,
        EnableCentroidFallback = previous.EnableCentroidFallback,
        NearestK = previous.NearestK
    };

    private void TrackMatchThresholdUndo()
    {
        var previous = MatchThreshold;
        _operations.PushUndo(() => MatchThreshold = previous, "Match threshold");
    }

    private void TrackFreeformAxisThresholdUndo()
    {
        var previous = FreeformAxisThreshold;
        _operations.PushUndo(() => FreeformAxisThreshold = previous, "Freeform TH");
    }

    private void TrackEnableAutoDetectXyUndo()
    {
        var previous = EnableAutoDetectXy;
        _operations.PushUndo(() => EnableAutoDetectXy = previous, "Auto XY detect");
    }

    private void TrackEnableFreeformEdgeSpecializationUndo()
    {
        var previous = EnableFreeformEdgeSpecialization;
        _operations.PushUndo(() => EnableFreeformEdgeSpecialization = previous, "Edge freeform");
    }

    private void TrackXChannelsUndo()
    {
        var previous = XChannels;
        _operations.PushUndo(() => XChannels = previous, "X channels");
    }

    private void TrackYChannelsUndo()
    {
        var previous = YChannels;
        _operations.PushUndo(() => YChannels = previous, "Y channels");
    }

    private void TrackCascadeNumUndo()
    {
        var previous = CascadeNum;
        _operations.PushUndo(() => CascadeNum = previous, "Cascade count");
    }

    private void TrackGridPaddingPercentUndo()
    {
        var previous = GridPaddingPercent;
        _operations.PushUndo(() => GridPaddingPercent = previous, "Grid padding");
    }

    private void TrackActiveAreaWidthUndo()
    {
        var previous = ActiveAreaWidth;
        _operations.PushUndo(() => ActiveAreaWidth = previous, "AA width");
    }

    private void TrackActiveAreaHeightUndo()
    {
        var previous = ActiveAreaHeight;
        _operations.PushUndo(() => ActiveAreaHeight = previous, "AA height");
    }
}
