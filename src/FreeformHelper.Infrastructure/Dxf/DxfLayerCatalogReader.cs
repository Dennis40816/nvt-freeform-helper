namespace FreeformHelper.Infrastructure.Dxf;

/// <summary>
/// Reads DXF layer definitions and content categories from ASCII DXF files.
/// </summary>
public sealed class DxfLayerCatalogReader
{
    private static long _buildCount;
    internal static long BuildCount => Interlocked.Read(ref _buildCount);

    /// <summary>
    /// Reads a catalog from a DXF file path.
    /// </summary>
    public static DxfLayerCatalog ReadFromPath(string path)
    {
        using var sr = new StreamReader(path);
        return ReadFromReader(sr);
    }

    /// <summary>
    /// Reads a catalog from a DXF stream.
    /// </summary>
    public static DxfLayerCatalog ReadFromStream(Stream stream)
    {
        using var sr = new StreamReader(stream);
        return ReadFromReader(sr);
    }

    private static DxfLayerCatalog ReadFromReader(TextReader reader)
    {
        return ReadFromPairs(DxfPadImporter.ReadPairs(reader).ToList());
    }

    internal static DxfLayerCatalog ReadFromPairs(IReadOnlyList<(int code, string value)> pairs)
    {
        Interlocked.Increment(ref _buildCount);
        var layers = new Dictionary<string, LayerAccumulator>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in ReadLayerDefinitions(pairs))
        {
            var accumulator = GetOrCreate(layers, name);
            accumulator.IsDefinedInLayerTable = true;
        }

        var section = string.Empty;
        string? currentEntity = null;
        var currentLayer = "0";

        foreach (var (code, value) in pairs)
        {
            if (code == 0 && value == "SECTION")
            {
                section = string.Empty;
                continue;
            }

            if (string.IsNullOrEmpty(section) && code == 2)
            {
                section = value;
                continue;
            }

            if (code == 0 && value == "ENDSEC")
            {
                CommitCurrentEntity(section, currentEntity, currentLayer, layers);
                section = string.Empty;
                currentEntity = null;
                currentLayer = "0";
                continue;
            }

            if (!string.Equals(section, "ENTITIES", StringComparison.Ordinal) &&
                !string.Equals(section, "BLOCKS", StringComparison.Ordinal))
            {
                continue;
            }

            if (code == 0)
            {
                CommitCurrentEntity(section, currentEntity, currentLayer, layers);
                currentEntity = value;
                currentLayer = "0";
                continue;
            }

            if (code == 8)
            {
                currentLayer = value;
            }
        }

        CommitCurrentEntity(section, currentEntity, currentLayer, layers);

        var items = layers
            .Values
            .OrderBy(static item => item.Name, StringComparer.OrdinalIgnoreCase)
            .Select(static item => new DxfLayerCatalogItem(
                item.Name,
                item.IsDefinedInLayerTable,
                item.ContentKinds,
                item.EntityCount))
            .ToList();

        return new DxfLayerCatalog(items);
    }

    private static void CommitCurrentEntity(
        string section,
        string? entityType,
        string layerName,
        Dictionary<string, LayerAccumulator> layers)
    {
        if (string.IsNullOrWhiteSpace(entityType))
        {
            return;
        }

        if (string.Equals(entityType, "BLOCK", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(entityType, "ENDBLK", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var accumulator = GetOrCreate(layers, layerName);
        accumulator.EntityCount++;

        if (string.Equals(section, "BLOCKS", StringComparison.Ordinal))
        {
            accumulator.ContentKinds |= DxfLayerContentKind.BlockSection;
        }
        else if (string.Equals(section, "ENTITIES", StringComparison.Ordinal))
        {
            accumulator.ContentKinds |= DxfLayerContentKind.EntitySection;
        }

        if (IsPolylineEntity(entityType))
        {
            accumulator.ContentKinds |= DxfLayerContentKind.Polyline;
            return;
        }

        if (IsTextEntity(entityType))
        {
            accumulator.ContentKinds |= DxfLayerContentKind.Text;
            return;
        }

        if (string.Equals(entityType, "INSERT", StringComparison.OrdinalIgnoreCase))
        {
            accumulator.ContentKinds |= DxfLayerContentKind.Insert;
            return;
        }

        accumulator.ContentKinds |= DxfLayerContentKind.Other;
    }

    private static bool IsPolylineEntity(string entityType)
    {
        return string.Equals(entityType, "LWPOLYLINE", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(entityType, "POLYLINE", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTextEntity(string entityType)
    {
        return string.Equals(entityType, "TEXT", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(entityType, "MTEXT", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(entityType, "ATTDEF", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(entityType, "ATTRIB", StringComparison.OrdinalIgnoreCase);
    }

    private static LayerAccumulator GetOrCreate(
        Dictionary<string, LayerAccumulator> layers,
        string layerName)
    {
        var normalized = string.IsNullOrWhiteSpace(layerName) ? "0" : layerName;
        if (!layers.TryGetValue(normalized, out var accumulator))
        {
            accumulator = new LayerAccumulator(normalized);
            layers[normalized] = accumulator;
        }

        return accumulator;
    }

    private static List<string> ReadLayerDefinitions(IReadOnlyList<(int code, string value)> pairs)
    {
        var result = new List<string>();
        var inLayerTable = false;
        var inLayerRecord = false;
        string? currentLayerName = null;

        foreach (var (code, value) in pairs)
        {
            if (!inLayerTable)
            {
                if (code == 0 && value == "TABLE")
                {
                    inLayerRecord = false;
                    currentLayerName = null;
                }
                else if (code == 2 && value == "LAYER")
                {
                    inLayerTable = true;
                    inLayerRecord = false;
                    currentLayerName = null;
                }

                continue;
            }

            if (code == 0 && value == "ENDTAB")
            {
                if (!string.IsNullOrWhiteSpace(currentLayerName))
                {
                    result.Add(currentLayerName);
                }

                break;
            }

            if (code == 0 && value == "LAYER")
            {
                if (!string.IsNullOrWhiteSpace(currentLayerName))
                {
                    result.Add(currentLayerName);
                }

                inLayerRecord = true;
                currentLayerName = null;
                continue;
            }

            if (inLayerRecord && code == 2 && string.IsNullOrWhiteSpace(currentLayerName))
            {
                currentLayerName = value;
            }
        }

        return result;
    }

    private sealed class LayerAccumulator
    {
        public LayerAccumulator(string name)
        {
            Name = name;
        }

        public string Name { get; }

        public bool IsDefinedInLayerTable { get; set; }

        public DxfLayerContentKind ContentKinds { get; set; }

        public int EntityCount { get; set; }
    }
}

/// <summary>
/// Represents DXF layer category details parsed from a DXF file.
/// </summary>
public sealed class DxfLayerCatalog
{
    /// <summary>A shared catalog with no layers or name entries.</summary>
    public static DxfLayerCatalog Empty { get; } = new(Array.Empty<DxfLayerCatalogItem>());

    /// <summary>Keeps the supplied layers and builds an ordinal, case-insensitive name lookup.</summary>
    /// <param name="layers">Layers in caller order. Null uses an empty list; the first duplicate name wins in the lookup.</param>
    public DxfLayerCatalog(IReadOnlyList<DxfLayerCatalogItem> layers)
    {
        Layers = layers ?? Array.Empty<DxfLayerCatalogItem>();
        ByName = Layers
            .GroupBy(static layer => layer.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static group => group.Key, static group => group.First(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Layers in the supplied order, including duplicate names. Empty means no layer entries.</summary>
    public IReadOnlyList<DxfLayerCatalogItem> Layers { get; }

    /// <summary>The first layer for each name, matched with ordinal, case-insensitive comparison.</summary>
    public IReadOnlyDictionary<string, DxfLayerCatalogItem> ByName { get; }

    /// <summary>Looks up a layer using ordinal, case-insensitive name matching.</summary>
    /// <param name="layerName">The non-null layer name to find.</param>
    /// <param name="item">The first matching entry, or null when the name is absent.</param>
    /// <returns>True when the catalog contains the name.</returns>
    public bool TryGetLayer(string layerName, out DxfLayerCatalogItem item)
    {
        return ByName.TryGetValue(layerName, out item!);
    }
}

/// <summary>
/// Represents one DXF layer and parsed content categories.
/// </summary>
public sealed class DxfLayerCatalogItem
{
    /// <summary>Records a layer name, its declaration, and the content found on it.</summary>
    /// <param name="name">The DXF layer name, stored unchanged.</param>
    /// <param name="isDefinedInLayerTable">Whether the LAYER table declares this name, even if it has no entities.</param>
    /// <param name="contentKinds">Combined flags for the entity types and DXF sections found on the layer.</param>
    /// <param name="entityCount">The parsed entity count, excluding BLOCK and ENDBLK markers.</param>
    public DxfLayerCatalogItem(
        string name,
        bool isDefinedInLayerTable,
        DxfLayerContentKind contentKinds,
        int entityCount)
    {
        Name = name;
        IsDefinedInLayerTable = isDefinedInLayerTable;
        ContentKinds = contentKinds;
        EntityCount = entityCount;
    }

    /// <summary>The DXF layer name used for lookup and the layer toggle label.</summary>
    public string Name { get; }

    /// <summary>Whether the LAYER table declares this name. Such a layer may contain no entities.</summary>
    public bool IsDefinedInLayerTable { get; }

    /// <summary>Combined entity-type and section flags. None means no entity content was recorded.</summary>
    public DxfLayerContentKind ContentKinds { get; }

    /// <summary>The count of entities read from ENTITIES and BLOCKS, excluding BLOCK and ENDBLK markers.</summary>
    public int EntityCount { get; }

    /// <summary>Whether LWPOLYLINE or POLYLINE content was found. Used by the Polyline layer filter.</summary>
    public bool HasPolylineContent => (ContentKinds & DxfLayerContentKind.Polyline) != 0;

    /// <summary>Whether TEXT, MTEXT, ATTDEF, or ATTRIB content was found. Used by the Text layer filter.</summary>
    public bool HasTextContent => (ContentKinds & DxfLayerContentKind.Text) != 0;

    /// <summary>Whether any entity was found in BLOCKS. Used by the Block layer filter.</summary>
    public bool HasBlockSectionContent => (ContentKinds & DxfLayerContentKind.BlockSection) != 0;

    /// <summary>Whether any entity was found in ENTITIES. Such layers are selected by default.</summary>
    public bool HasEntitySectionContent => (ContentKinds & DxfLayerContentKind.EntitySection) != 0;
}

/// <summary>
/// Flags describing which content types appear on a DXF layer.
/// </summary>
[Flags]
public enum DxfLayerContentKind
{
    /// <summary>No entity content or section has been recorded for the layer.</summary>
    None = 0,
    /// <summary>The layer contains LWPOLYLINE or POLYLINE entities.</summary>
    Polyline = 1 << 0,
    /// <summary>The layer contains TEXT, MTEXT, ATTDEF, or ATTRIB entities.</summary>
    Text = 1 << 1,
    /// <summary>The layer has entities in BLOCKS, excluding BLOCK and ENDBLK markers.</summary>
    BlockSection = 1 << 2,
    /// <summary>The layer contains INSERT entities that refer to blocks.</summary>
    Insert = 1 << 3,
    /// <summary>The layer contains entities outside the polyline, text, and INSERT categories.</summary>
    Other = 1 << 4,
    /// <summary>The layer has entities in ENTITIES.</summary>
    EntitySection = 1 << 5,
}
