// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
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
        set => SetStored(XChannels, value, next => GridAndMatch = GridAndMatch with { XChannels = next },
            beforeChanging: _ => PushUndo(XChannels, static (owner, previous) => owner.XChannels = previous, "X channels"),
            written: _ => NotifyPitchX());
    }

    public decimal YChannels
    {
        get => GridAndMatch.YChannels;
        set => SetStored(YChannels, value, next => GridAndMatch = GridAndMatch with { YChannels = next },
            beforeChanging: _ => PushUndo(YChannels, static (owner, previous) => owner.YChannels = previous, "Y channels"),
            written: _ => NotifyPitchY());
    }

    public decimal CascadeNum
    {
        get => GridAndMatch.CascadeNum;
        set => SetStored(CascadeNum, value, next => GridAndMatch = GridAndMatch with { CascadeNum = next },
            beforeChanging: _ => PushUndo(CascadeNum, static (owner, previous) => owner.CascadeNum = previous, "Cascade count"));
    }

    public decimal GridPaddingPercent
    {
        get => GridAndMatch.GridPaddingPercent;
        set => SetStored(GridPaddingPercent, value, next => GridAndMatch = GridAndMatch with { GridPaddingPercent = next },
            beforeChanging: _ => PushUndo(GridPaddingPercent, static (owner, previous) => owner.GridPaddingPercent = previous, "Grid padding"));
    }

    public decimal ActiveAreaWidth
    {
        get => GridAndMatch.ActiveAreaWidth;
        set => SetStored(ActiveAreaWidth, value, next => GridAndMatch = GridAndMatch with { ActiveAreaWidth = next },
            beforeChanging: _ => PushUndo(ActiveAreaWidth, static (owner, previous) => owner.ActiveAreaWidth = previous, "AA width"),
            written: _ => NotifyPitchAfterEdit(NotifyPitchX));
    }

    public decimal ActiveAreaHeight
    {
        get => GridAndMatch.ActiveAreaHeight;
        set => SetStored(ActiveAreaHeight, value, next => GridAndMatch = GridAndMatch with { ActiveAreaHeight = next },
            beforeChanging: _ => PushUndo(ActiveAreaHeight, static (owner, previous) => owner.ActiveAreaHeight = previous, "AA height"),
            written: _ => NotifyPitchAfterEdit(NotifyPitchY));
    }

    public decimal PanelBiasX
    {
        get => GridAndMatch.PanelBiasX;
        set => SetStored(PanelBiasX, value, next => GridAndMatch = GridAndMatch with { PanelBiasX = next });
    }

    public decimal PanelBiasY
    {
        get => GridAndMatch.PanelBiasY;
        set => SetStored(PanelBiasY, value, next => GridAndMatch = GridAndMatch with { PanelBiasY = next });
    }

    public decimal MatchThreshold
    {
        get => GridAndMatch.MatchThreshold;
        set => SetStored(MatchThreshold, value, next => GridAndMatch = GridAndMatch with { MatchThreshold = next },
            beforeChanging: _ => PushUndo(MatchThreshold, static (owner, previous) => owner.MatchThreshold = previous, "Match threshold"));
    }

    public decimal FreeformAxisThreshold
    {
        get => GridAndMatch.FreeformAxisThreshold;
        set => SetStored(FreeformAxisThreshold, value, next => GridAndMatch = GridAndMatch with { FreeformAxisThreshold = next },
            beforeChanging: _ => PushUndo(FreeformAxisThreshold, static (owner, previous) => owner.FreeformAxisThreshold = previous, "Freeform TH"));
    }

    public bool EnableAutoDetectXy
    {
        get => GridAndMatch.EnableAutoDetectXy;
        set => SetStored(EnableAutoDetectXy, value, next => GridAndMatch = GridAndMatch with { EnableAutoDetectXy = next },
            beforeChanging: _ => PushUndo(EnableAutoDetectXy, static (owner, previous) => owner.EnableAutoDetectXy = previous, "Auto XY detect"));
    }

    public bool EnableFreeformEdgeSpecialization
    {
        get => GridAndMatch.EnableFreeformEdgeSpecialization;
        set => SetStored(EnableFreeformEdgeSpecialization, value, next => GridAndMatch = GridAndMatch with { EnableFreeformEdgeSpecialization = next },
            beforeChanging: _ => PushUndo(EnableFreeformEdgeSpecialization, static (owner, previous) => owner.EnableFreeformEdgeSpecialization = previous, "Edge freeform"));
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

    private void SetStored<T>(T current, T value, Action<T> write,
        Action<T>? beforeChanging = null, Action<T>? written = null, [CallerMemberName] string property = "") =>
        OwnerProperty.Set(current, value, write, property,
            _notifications.Changing, _notifications.Changed, beforeChanging, written);

    // Called before the write, so <paramref name="previous"/> is the value the undo step restores.
    private void PushUndo<T>(T previous, Action<MatchingWorkspaceViewModel, T> restore, string label) =>
        _operations.PushUndo(() => restore(this, previous), label);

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
