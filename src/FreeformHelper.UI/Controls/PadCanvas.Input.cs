using Avalonia;
using Avalonia.Input;

namespace FreeformHelper.UI.Controls;

public sealed partial class PadCanvas
{
    // --- Selection Debouncing for Single Click ---
    private static readonly TimeSpan _pendingSingleSelectionDelay = TimeSpan.FromMilliseconds(150);


    /// <summary>
    /// Handles <see cref="PointerPressedEventArgs"/> events, initiating various interactions.
    /// </summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        Focus(); // Ensure the canvas has focus to receive keyboard events.

        var props = e.GetCurrentPoint(this).Properties;
        _lastPointer = e.GetPosition(this); // Record current pointer position.

        if (!props.IsLeftButtonPressed || e.KeyModifiers != KeyModifiers.None || IsSpaceDown())
        {
            _selectionState.LastClickPosition = null;
        }

        // If any mouse button is pressed, cancel any pending single selections.
        if (props.IsLeftButtonPressed || props.IsRightButtonPressed)
        {
            CancelPendingSingleSelection();
        }

        // --- Left Button Pressed Logic ---
        if (props.IsLeftButtonPressed && !IsSpaceDown())
        {
            var modifiers = e.KeyModifiers;
            var additive = modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Shift);

            if (TryHandleAxisLabelClick(_lastPointer, additive))
            {
                e.Handled = true;
                return;
            }

            if (e.ClickCount >= 2 && !modifiers.HasFlag(KeyModifiers.Alt)) // Double click
            {
                if (HandleDoubleClick(_lastPointer))
                {
                    e.Handled = true; // Mark event as handled if double click was processed.
                    return;
                }
            }
            // For single-click / box-select flow, defer hit-test to pointer release.
            // This keeps mouse-down responsive on large scenes where CAD hit-test can be costly.
        }

        // --- Middle Mouse Button Panning ---
        if (props.IsMiddleButtonPressed)
        {
            _gestures |= PadCanvasGestures.MiddlePan;
            _lastPanRedrawTicks = 0;
            e.Pointer.Capture(this); // Capture pointer for continuous panning even if mouse leaves control.
            e.Handled = true;
            return;
        }

        // --- Right Mouse Button Context Menu / Selection ---
        if (props.IsRightButtonPressed && CreateContextPressHandler().Handle(_lastPointer, e.KeyModifiers))
        {
            e.Handled = true;
            return;
        }

        // --- Spacebar Panning (alternative to middle mouse) ---
        if (props.IsLeftButtonPressed && IsSpaceDown())
        {
            _gestures |= PadCanvasGestures.SpacePan;
            _lastPanRedrawTicks = 0;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        // --- Left Mouse Button Down (potential drag or box selection) ---
        if (props.IsLeftButtonPressed)
        {
            _gestures |= PadCanvasGestures.LeftPress;
            _pointerDown = _lastPointer; // Store the initial mouse down position.
            _boxStart = _lastPointer; // Initialize box selection start point.
            _boxEnd = _lastPointer; // Initialize box selection end point.
            _lastBoxSelectionRedrawTicks = 0;
            e.Pointer.Capture(this); // Capture pointer for drag operations.
            e.Handled = true;
        }
    }

    private PadCanvasContextPressHandler CreateContextPressHandler() => new(new PadCanvasContextPressHandler.Services(
        (point, regularOnly) => HitTest(point, regularOnly),
        () => ClearSelectionInternal(),
        () => RequestVisualRefresh(),
        IsHitSelected,
        ApplyHitSelection,
        id => CadPads?.FirstOrDefault(p => p.Id == id),
        index => RegularPads?.FirstOrDefault(p => p.Index == index),
        pad => CadPadContextRequested?.Invoke(this, new CadPadContextRequestedEventArgs(pad)),
        pad => RegularPadContextRequested?.Invoke(this, new RegularPadContextRequestedEventArgs(pad))));

    /// <summary>
    /// Handles <see cref="PointerReleasedEventArgs"/> events, finalizing interactions.
    /// </summary>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        // Release pointer capture if panning was active.
        if ((_gestures & (PadCanvasGestures.MiddlePan | PadCanvasGestures.SpacePan)) != PadCanvasGestures.None)
        {
            _gestures &= ~(PadCanvasGestures.MiddlePan | PadCanvasGestures.SpacePan);
            _lastPanRedrawTicks = 0;
            RequestViewRefresh();
            ReleaseGestureCapture(e.Pointer);
            e.Handled = true;
            return;
        }

        // --- Box Selection Completion ---
        if (_gestures.HasFlag(PadCanvasGestures.BoxSelect))
        {
            var modifiers = e.KeyModifiers;
            var additive = modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Shift);
            var regularOnly = modifiers.HasFlag(KeyModifiers.Alt);

            var rect = new Rect(_boxStart, _boxEnd).Normalize(); // Normalize rect to ensure positive width/height.
            ApplyBoxSelection(rect, additive, regularOnly); // Apply selection based on the box.

            _gestures &= ~(PadCanvasGestures.BoxSelect | PadCanvasGestures.LeftPress); // Reset before releasing capture.
            _lastBoxSelectionRedrawTicks = 0;
            ReleaseGestureCapture(e.Pointer);
            RequestVisualRefresh();
            RaiseSelectionChanged(); // Notify listeners of selection change.
            e.Handled = true;
            RefreshHoverDebugHitFromCurrentPointer(modifiers);
            return;
        }

        // --- Single Click Selection Completion ---
        if (_gestures.HasFlag(PadCanvasGestures.LeftPress))
        {
            var position = e.GetPosition(this);
            CreateClickReleaseHandler().Handle(position, e.KeyModifiers);
            _selectionState.LastClickPosition = e.KeyModifiers == KeyModifiers.None ? position : null;
            _gestures &= ~PadCanvasGestures.LeftPress;
            ReleaseGestureCapture(e.Pointer);
            e.Handled = true;
            RefreshHoverDebugHitFromCurrentPointer(e.KeyModifiers);
        }
    }

    private PadCanvasClickReleaseHandler CreateClickReleaseHandler() => new(new PadCanvasClickReleaseHandler.Services(
        (point, regularOnly) => HitTest(point, regularOnly, _selectionState.LastClickPosition),
        () => _selectionState.LastSingleSelectedPad,
        hit => _selectionState.LastSingleSelectedPad = hit,
        ApplyExtendSelection,
        () => ClearSelectionInternal(),
        () => RequestVisualRefresh(),
        () => _selectionState.SelectedCount,
        IsHitSelected,
        SchedulePendingSingleSelection,
        ApplyHitSelection));
}
