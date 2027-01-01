// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.CadEditing;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;

namespace FreeformHelper.UI.CadEditing;

internal sealed record CadEditDelta(int Relayered, int Rotated);

internal sealed record CadEditUndoSnapshot(
    CadPadSet? Cad,
    List<int> HiddenCadIds,
    List<int> AutoHiddenDuplicateCadIds,
    List<List<int>> HiddenUndoBatchesTopToBottom,
    Dictionary<int, int> DuplicateCadPadIdToCanonicalId,
    CombinedCadState Combined);

internal sealed record PersistedDxfEditProjectState(
    HashSet<int> HiddenCadPadIds,
    HashSet<int> VisibleDuplicateCadPadIds,
    Dictionary<int, string> CadLayerOverrides,
    Dictionary<int, ProjectCadGeometrySnapshot> CadGeometryOverrides,
    List<ProjectDxfCombinedCadGroup> CombinedCadGroups);

// UI-thread owned, operation-local notification history. Advance only at the original Sync points.
internal sealed class CadEditNotificationSnapshot(int deleted, int duplicate, int restoredDuplicates, int combined, int relayered, int rotated)
{
    public int Deleted { get; set; } = deleted;
    public int Duplicate { get; set; } = duplicate;
    public int RestoredDuplicates { get; set; } = restoredDuplicates;
    public int Combined { get; set; } = combined;
    public int Relayered { get; set; } = relayered;
    public int Rotated { get; set; } = rotated;
    public bool HasAny => Deleted > 0 || RestoredDuplicates > 0 || Combined > 0 || Relayered > 0 || Rotated > 0;
}

internal sealed record CadLayerEditSelection(Dictionary<string, bool> Visibility, string? Bounds, string? RegularSource);

// Stable workflow ports. They carry no document state and expose no ViewModel types.
internal sealed record CadEditPublication(
    Func<CadEditNotificationSnapshot> Capture,
    Action<CadEditNotificationSnapshot?> Relayered,
    Action<CadEditNotificationSnapshot?> Rotated,
    Action<CadEditNotificationSnapshot?> Hidden,
    Action<CadEditNotificationSnapshot?> Combined,
    Action<CadEditNotificationSnapshot?, bool> Duplicate);

internal sealed record CadEditLayers(
    Func<CadLayerEditSelection> CaptureSelection,
    Action<CadPadSet, CadLayerEditSelection> Update,
    Func<Dictionary<string, string>> Renames,
    Action<string, string> PublishRename,
    Action<Dictionary<string, bool>, HashSet<string>> RestoreSelection,
    Func<CadPadSet, bool> MatchesCurrentLayers,
    Action<string> SelectTargetLayer,
    Func<CadPadSet, IReadOnlySet<int>?, string?> DescribeBlockedEdit,
    Func<string, bool> IsReferenceLayer,
    Func<IEnumerable<(int Id, Polygon2 Polygon)>> GridLayerPads);

internal sealed record CadEditEffects(
    Action ClosePadInfo,
    Action ClearSelection,
    Action FilterAndRebuild,
    Action Rebuild,
    Action<string> SetStatus,
    Action MarkUnsaved,
    Action<Action, string> PushUndo);
