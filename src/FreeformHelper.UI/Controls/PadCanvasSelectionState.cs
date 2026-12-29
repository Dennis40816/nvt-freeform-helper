// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Threading;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Controls;

/// <summary>Canvas-local selection membership and delayed-click state. UI thread only.</summary>
internal sealed class PadCanvasSelectionState
{
    public HashSet<int> SelectedCadIds { get; } = new();
    public HashSet<int> SelectedRegularIndices { get; } = new();
    public int SelectedCount => SelectedCadIds.Count + SelectedRegularIndices.Count;
    public DispatcherTimer? PendingSingleTimer { get; set; }
    public PadCanvas.HitResult? PendingSingleHit { get; set; }
    public int PendingSelectionVersion { get; set; }
    public int SelectionVersion { get; set; }
    public Point? LastClickPosition { get; set; }
    public PadCanvas.HitResult? LastSingleSelectedPad { get; set; }

    // Only a plain left press can be the second click on the same spot.
    public void KeepLastClick(bool plainLeftPress) => LastClickPosition = plainLeftPress ? LastClickPosition : null;

    // A selected reference pad can lie under another pad. Naming that pad would contradict the selection.
    public bool IsOverSelectedReference(Point2 world, IReadOnlyDictionary<int, CadPad>? references) =>
        references is not null &&
        PadCanvasSelectionEngine.TryHitCadByCandidates(world, references.Values) is { kind: PadCanvas.HitKind.Cad } hit &&
        SelectedCadIds.Contains(hit.idOrIndex);
}
