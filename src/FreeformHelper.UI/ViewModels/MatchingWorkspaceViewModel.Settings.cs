// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.ViewModels;

internal sealed partial class MatchingWorkspaceViewModel
{
    // The remaining root grid setters and matching settings replace this same record.
    internal GridAndMatchSettings GridAndMatch { get; set; } = GridAndMatchSettings.Initial;

    private bool _autoReplayStep2AfterProjectLoad = true;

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
}
