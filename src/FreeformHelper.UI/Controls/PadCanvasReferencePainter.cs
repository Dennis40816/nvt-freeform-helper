// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Media;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Controls;

/// <summary>
/// Draws the reference layer: dashed outlines only where no sensor pad covers them, and selected pads whole on top.
/// </summary>
internal sealed class PadCanvasReferencePainter(
    IEnumerable<CadPad> pads,
    IReadOnlyDictionary<int, Geometry> outlines,
    HashSet<int> selectedIds,
    Pen idlePen,
    Pen selectedPen,
    IBrush selectedFill,
    double scale)
{
    public void DrawIdle(DrawingContext context, IBrush background, IEnumerable<CadPad> covering)
    {
        Draw(context, selected: false, idlePen, fill: null);
        // Mask the dashes before the grid and the translucent sensor fills are painted.
        foreach (var pad in covering)
        {
            context.DrawGeometry(background, null, outlines[pad.Id]);
        }
    }

    public void DrawSelected(DrawingContext context) => Draw(context, selected: true, selectedPen, selectedFill);

    private void Draw(DrawingContext context, bool selected, Pen pen, IBrush? fill)
    {
        foreach (var pad in pads)
        {
            if (selected != selectedIds.Contains(pad.Id)) continue;

            var center = PadCanvas.GetBoundsCenter(pad.Bounds);
            var inset = new Matrix(scale, 0, 0, scale, center.X * (1 - scale), center.Y * (1 - scale));
            using (context.PushTransform(inset))
            {
                context.DrawGeometry(fill, pen, outlines[pad.Id]);
            }
        }
    }
}
