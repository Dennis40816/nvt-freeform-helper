using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.Tests.TestInfrastructure;

/// <summary>Typed access to the private state and seams of <see cref="PadCanvas"/>.</summary>
internal static class PadCanvasPrivateAccess
{
    // View state.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_isViewRefreshQueued")]
    public static extern ref bool IsViewRefreshQueued(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_zoom")]
    public static extern ref double Zoom(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_pan")]
    public static extern ref Vector Pan(PadCanvas canvas);

    // Gesture state.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_gestures")]
    public static extern ref PadCanvasGestures Gestures(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_isSpacePressed")]
    public static extern ref bool IsSpacePressed(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_lastPanRedrawTicks")]
    public static extern ref long LastPanRedrawTicks(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_lastBoxSelectionRedrawTicks")]
    public static extern ref long LastBoxSelectionRedrawTicks(PadCanvas canvas);

    // Selection state.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_selectionState")]
    private static extern ref PadCanvasSelectionState SelectionState(PadCanvas canvas);

    public static ref HashSet<int> SelectedCadIds(PadCanvas canvas) => ref SelectedCadIds(SelectionState(canvas));

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<SelectedCadIds>k__BackingField")]
    private static extern ref HashSet<int> SelectedCadIds(PadCanvasSelectionState state);

    public static ref HashSet<int> SelectedRegIdx(PadCanvas canvas) => ref SelectedRegIdx(SelectionState(canvas));

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<SelectedRegularIndices>k__BackingField")]
    private static extern ref HashSet<int> SelectedRegIdx(PadCanvasSelectionState state);

    // Hover-debug state.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_hoverDebugVisible")]
    public static extern ref bool HoverDebugVisible(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_hoverDebugRegularOnlyMode")]
    public static extern ref bool HoverDebugRegularOnlyMode(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_hoverDebugHit")]
    public static extern ref PadCanvas.HitResult HoverDebugHit(PadCanvas canvas);

    // Caches.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_cadGeometryCache")]
    public static extern ref Dictionary<int, Geometry>? CadGeometryCache(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_cadAreaColorCache")]
    public static extern ref Dictionary<int, Color>? CadAreaColorCache(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_cadAreaBrushCache")]
    public static extern ref Dictionary<int, ISolidColorBrush>? CadAreaBrushCache(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_cadIndex")]
    public static extern ref CadBoundsSpatialIndex? CadIndex(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_regularIndex")]
    public static extern ref PadCanvas.RegularSpatialIndex? RegularIndex(PadCanvas canvas);

    // Cache and index builders.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "EnsureCadGeometryCache")]
    public static extern void EnsureCadGeometryCache(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "EnsureAreaColorCache")]
    public static extern void EnsureAreaColorCache(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "EnsureCadSpatialIndex")]
    public static extern void EnsureCadSpatialIndex(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "EnsureRegularSpatialIndex")]
    public static extern void EnsureRegularSpatialIndex(PadCanvas canvas);

    // Rendering seams.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "BuildVisibleDrawLists")]
    public static extern void BuildVisibleDrawLists(
        PadCanvas canvas,
        Rect2 worldViewport,
        bool showRegular,
        bool showCad,
        bool lowDetailMode,
        double lowDetailZoomThreshold);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetLabelFontSize")]
    public static extern double GetLabelFontSize(PadCanvas canvas, double step, double baseSize, double minSize, double maxSize);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetAxisLabelStride")]
    public static extern int GetAxisLabelStride(PadCanvas canvas, double step, double fontSize, int count, double maxLabelWidth);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RecordRenderPerf")]
    public static extern void RecordRenderPerf(
        PadCanvas canvas,
        long totalElapsedMs,
        long backgroundElapsedMs,
        long visibleBuildElapsedMs,
        long geometryDrawElapsedMs,
        long overlayElapsedMs,
        long labelElapsedMs,
        long viewFrameRevision,
        bool showRegular,
        bool showCad,
        bool lowDetailMode,
        bool secondaryVisualsDeferred);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ShouldUsePreciseCadGeometry")]
    public static extern bool ShouldUsePreciseCadGeometry(PadCanvas canvas, int cadPadId, bool isSelected, bool isOverlapHighlighted, bool lowDetailMode);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ShouldSuppressCadFillForNotchPreview")]
    public static extern bool ShouldSuppressCadFillForNotchPreview(PadCanvas canvas, int cadPadId);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ShouldDrawFreeformHatch")]
    public static extern bool ShouldDrawFreeformHatch(PadCanvas canvas, RegularPad pad);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ShouldSuppressFreeformAccentBorderForNotchPreview")]
    public static extern bool ShouldSuppressFreeformAccentBorderForNotchPreview(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ShouldSimplifyAggregateNotchPreviewVisuals")]
    public static extern bool ShouldSimplifyAggregateNotchPreviewVisuals(PadCanvas canvas);

    // Hover-debug seams.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "HitTestForHoverDebug")]
    public static extern PadCanvas.HitResult HitTestForHoverDebug(PadCanvas canvas, Point screenPoint, bool regularOnly);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "BuildHoverDebugSnapshot")]
    public static extern PadCanvas.HoverDebugSnapshot? BuildHoverDebugSnapshot(PadCanvas canvas);

    // Selection and view seams.
    // No public clock seam drives the DispatcherTimer callback; invoke its selection operation directly.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ApplyPendingSingleSelection")]
    public static extern void ApplyPendingSingleSelection(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "CancelPendingSingleSelection")]
    public static extern void CancelPendingSingleSelection(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ApplyAxisLabelSelection")]
    public static extern void ApplyAxisLabelSelection(PadCanvas canvas, PadCanvas.AxisLabelHit hit, bool additive);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ApplyHitSelection")]
    public static extern void ApplyHitSelection(PadCanvas canvas, PadCanvas.HitResult hit, bool toggle, bool additive);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ApplyExtendSelection")]
    public static extern void ApplyExtendSelection(PadCanvas canvas, PadCanvas.HitResult anchorHit, PadCanvas.HitResult currentHit);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SelectPadsInWorldRect")]
    public static extern void SelectPadsInWorldRect(PadCanvas canvas, Rect2 worldRect, bool additive, bool regularOnly);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RequestViewRefresh")]
    public static extern void RequestViewRefresh(PadCanvas canvas, bool raiseViewChanged);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RequestVisualRefresh")]
    public static extern void RequestVisualRefresh(PadCanvas canvas, bool raiseViewChanged);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "InvalidateViewFrameSnapshot")]
    public static extern void InvalidateViewFrameSnapshot(PadCanvas canvas);

    // Best-match projections.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ResolveBestRegularByCad")]
    public static extern RegularPad? ResolveBestRegularByCad(PadCanvas canvas, int cadPadId);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ResolveBestCadIdByRegular")]
    public static extern int? ResolveBestCadIdByRegular(PadCanvas canvas, int regularPadId);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "TryBuildSimulationRegularFillBrush")]
    public static extern IBrush? TryBuildSimulationRegularFillBrush(PadCanvas canvas, RegularPad pad);

    // Pointer-press seams.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_axisLabelHits")]
    public static extern ref List<PadCanvas.AxisLabelHit> AxisLabelHits(PadCanvas canvas);

    public static ref PadCanvas.HitResult? PendingSingleHit(PadCanvas canvas) => ref PendingSingleHit(SelectionState(canvas));

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<PendingSingleHit>k__BackingField")]
    private static extern ref PadCanvas.HitResult? PendingSingleHit(PadCanvasSelectionState state);

    public static ref PadCanvas.HitResult? LastSingleSelectedPad(PadCanvas canvas) => ref LastSingleSelectedPad(SelectionState(canvas));

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<LastSingleSelectedPad>k__BackingField")]
    private static extern ref PadCanvas.HitResult? LastSingleSelectedPad(PadCanvasSelectionState state);

    // Overlay data that the canvas copies from its styled properties.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_highlightedCadIds")]
    public static extern ref HashSet<int> HighlightedCadIds(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_diffIndexOverrideCadIds")]
    public static extern ref HashSet<int> DiffIndexOverrideCadIds(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_diffIndexAnchorCadPadIds")]
    public static extern ref HashSet<int> DiffIndexAnchorCadPadIds(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_notchPreviewByCadId")]
    public static extern ref Dictionary<int, NotchCanvasPreviewItem> NotchPreviewByCadId(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_notchToFullSeedPolygons")]
    public static extern ref List<Polygon2> NotchToFullSeedPolygons(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_notchToFullCandidatePolygons")]
    public static extern ref List<Polygon2> NotchToFullCandidatePolygons(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_simulationOverlayByRegularPadId")]
    public static extern ref Dictionary<int, NotchApplySimulationAaDisplayCell> SimulationOverlayByRegularPadId(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_simulationOverlayMinValue")]
    public static extern ref double SimulationOverlayMinValue(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_simulationOverlayMaxValue")]
    public static extern ref double SimulationOverlayMaxValue(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_simulationOverlayMaxAbsDelta")]
    public static extern ref double SimulationOverlayMaxAbsDelta(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_simulationOverlayAutoNegativeClampAbs")]
    public static extern ref double SimulationOverlayAutoNegativeClampAbs(PadCanvas canvas);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_simulationOverlayAutoPositiveClamp")]
    public static extern ref double SimulationOverlayAutoPositiveClamp(PadCanvas canvas);
}
