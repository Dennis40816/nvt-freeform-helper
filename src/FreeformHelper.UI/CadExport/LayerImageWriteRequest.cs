// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.CadExport;

/// <summary>Admitted output jobs and drawing choices passed to the host's image writer.</summary>
public sealed record LayerImageWriteRequest(
    IReadOnlyList<LayerImageOutputJob> Jobs,
    Func<string, LayerImageLayer> ReadLayer,
    LayerImageSize Size,
    decimal LineWidthPixels,
    bool UseDarkTheme,
    DxfLayerImageFormat Format,
    string ChosenPath);
