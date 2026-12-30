// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Threading;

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
}
