// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Infrastructure.Dxf;

namespace FreeformHelper.UI.Interaction;

/// <summary>Provides the existing catalog owner without coupling workspace presentation to services.</summary>
internal interface IDxfLayerCatalog
{
    /// <summary>Gets the currently accepted catalog.</summary>
    DxfLayerCatalog Catalog { get; }

    /// <summary>Clears the accepted catalog while retaining the load cache.</summary>
    void Clear();

    /// <summary>Loads the catalog from a path using the existing cache policy.</summary>
    void TryLoadFromPath(string path);

    /// <summary>Loads the catalog from embedded data using the existing cache policy.</summary>
    void TryLoadFromEmbedded(byte[]? data);

    /// <summary>Accepts the catalog produced by the single-pass DXF importer.</summary>
    void SetFromPath(string path, DxfLayerCatalog catalog);
}
