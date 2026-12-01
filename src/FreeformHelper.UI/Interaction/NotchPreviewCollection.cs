// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.UI.Controls;

namespace FreeformHelper.UI.Interaction;

// Keeps the canvas payload type at the interaction boundary; the workspace owns its collection.
internal sealed record NotchPreviewCollection(ObservableCollection<NotchCanvasPreviewItem> Items)
{
    internal static NotchPreviewCollection CreateEmpty() => new(Items: new());

    internal void Add(
        int cadPadId,
        double toRegularRatio,
        double toFullRatio,
        bool isToFullEnabled,
        IReadOnlyList<Polygon2> toFullSeedPolygons,
        IReadOnlyList<Polygon2> toFullCandidatePolygons,
        IReadOnlyList<Polygon2> toFullPolygons,
        IReadOnlyList<Polygon2> toFullFinalOutlinePolygons)
        => Items.Add(new NotchCanvasPreviewItem(cadPadId, toRegularRatio, toFullRatio, isToFullEnabled,
            toFullSeedPolygons, toFullCandidatePolygons, toFullPolygons, toFullFinalOutlinePolygons));
}
