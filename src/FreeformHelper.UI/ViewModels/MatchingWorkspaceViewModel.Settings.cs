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
        set => _notifications.SetStored(XChannels, value, next => GridAndMatch = GridAndMatch with { XChannels = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, XChannels,
                static (owner, previous) => owner.XChannels = previous, "X channels"),
            written: _ => NotifyPitchX());
    }

    public decimal YChannels
    {
        get => GridAndMatch.YChannels;
        set => _notifications.SetStored(YChannels, value, next => GridAndMatch = GridAndMatch with { YChannels = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, YChannels,
                static (owner, previous) => owner.YChannels = previous, "Y channels"),
            written: _ => NotifyPitchY());
    }

    public decimal CascadeNum
    {
        get => GridAndMatch.CascadeNum;
        set => _notifications.SetStored(CascadeNum, value, next => GridAndMatch = GridAndMatch with { CascadeNum = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, CascadeNum,
                static (owner, previous) => owner.CascadeNum = previous, "Cascade count"));
    }

    public decimal GridPaddingPercent
    {
        get => GridAndMatch.GridPaddingPercent;
        set => _notifications.SetStored(GridPaddingPercent, value, next => GridAndMatch = GridAndMatch with { GridPaddingPercent = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, GridPaddingPercent,
                static (owner, previous) => owner.GridPaddingPercent = previous, "Grid padding"));
    }

    public decimal ActiveAreaWidth
    {
        get => GridAndMatch.ActiveAreaWidth;
        set => _notifications.SetStored(ActiveAreaWidth, value, next => GridAndMatch = GridAndMatch with { ActiveAreaWidth = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, ActiveAreaWidth,
                static (owner, previous) => owner.ActiveAreaWidth = previous, "AA width"),
            written: _ => NotifyPitchAfterEdit(NotifyPitchX));
    }

    public decimal ActiveAreaHeight
    {
        get => GridAndMatch.ActiveAreaHeight;
        set => _notifications.SetStored(ActiveAreaHeight, value, next => GridAndMatch = GridAndMatch with { ActiveAreaHeight = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, ActiveAreaHeight,
                static (owner, previous) => owner.ActiveAreaHeight = previous, "AA height"),
            written: _ => NotifyPitchAfterEdit(NotifyPitchY));
    }

    public decimal PanelBiasX
    {
        get => GridAndMatch.PanelBiasX;
        set => _notifications.SetStored(PanelBiasX, value, next => GridAndMatch = GridAndMatch with { PanelBiasX = next });
    }

    public decimal PanelBiasY
    {
        get => GridAndMatch.PanelBiasY;
        set => _notifications.SetStored(PanelBiasY, value, next => GridAndMatch = GridAndMatch with { PanelBiasY = next });
    }

    public decimal MatchThreshold
    {
        get => GridAndMatch.MatchThreshold;
        set => _notifications.SetStored(MatchThreshold, value, next => GridAndMatch = GridAndMatch with { MatchThreshold = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, MatchThreshold,
                static (owner, previous) => owner.MatchThreshold = previous, "Match threshold"));
    }

    public decimal FreeformAxisThreshold
    {
        get => GridAndMatch.FreeformAxisThreshold;
        set => _notifications.SetStored(FreeformAxisThreshold, value, next => GridAndMatch = GridAndMatch with { FreeformAxisThreshold = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, FreeformAxisThreshold,
                static (owner, previous) => owner.FreeformAxisThreshold = previous, "Freeform TH"));
    }

    public bool EnableAutoDetectXy
    {
        get => GridAndMatch.EnableAutoDetectXy;
        set => _notifications.SetStored(EnableAutoDetectXy, value, next => GridAndMatch = GridAndMatch with { EnableAutoDetectXy = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, EnableAutoDetectXy,
                static (owner, previous) => owner.EnableAutoDetectXy = previous, "Auto XY detect"));
    }

    public bool EnableFreeformEdgeSpecialization
    {
        get => GridAndMatch.EnableFreeformEdgeSpecialization;
        set => _notifications.SetStored(EnableFreeformEdgeSpecialization, value, next => GridAndMatch = GridAndMatch with { EnableFreeformEdgeSpecialization = next },
            beforeChanging: _ => _operations.PushUndo.PushRestore(this, EnableFreeformEdgeSpecialization,
                static (owner, previous) => owner.EnableFreeformEdgeSpecialization = previous, "Edge freeform"));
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

    private void NotifyPitchX()
    {
        _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeX));
        _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeXSummary));
    }

    private void NotifyPitchY()
    {
        _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeY));
        _notifications.Changed(nameof(FreeformHelperViewModel.PitchSizeYSummary));
    }

    // A settings load does not raise the pitch names here.
    private void NotifyPitchAfterEdit(Action notifyPitch)
    {
        if (!SettingsState.IsLoadingSettings)
        {
            notifyPitch();
        }
    }
}
