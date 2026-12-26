using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.UI.Interaction;
using NLog;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Owns DXF layer catalog loading and cache state for the workspace.
/// </summary>
public sealed class LayerCatalogStateService : IDxfLayerCatalog
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
    private readonly Func<string, DxfLayerCatalog> _readFromPath;
    private readonly Func<Stream, DxfLayerCatalog> _readFromStream;
    private CacheEntry? _cache;

    public LayerCatalogStateService(DxfLayerCatalogReader reader)
        : this(DxfLayerCatalogReader.ReadFromPath, DxfLayerCatalogReader.ReadFromStream)
    {
        ArgumentNullException.ThrowIfNull(reader);
    }

    internal LayerCatalogStateService(
        Func<string, DxfLayerCatalog> readFromPath,
        Func<Stream, DxfLayerCatalog> readFromStream)
    {
        _readFromPath = readFromPath ?? throw new ArgumentNullException(nameof(readFromPath));
        _readFromStream = readFromStream ?? throw new ArgumentNullException(nameof(readFromStream));
    }

    /// <inheritdoc />
    public DxfLayerCatalog Catalog { get; private set; } = DxfLayerCatalog.Empty;

    /// <inheritdoc />
    public void Clear()
    {
        Catalog = DxfLayerCatalog.Empty;
    }

    void IDxfLayerCatalog.SetFromProject(string? path, byte[]? embedded, DxfLayerCatalog catalog)
    {
        if (path is null)
        {
            LoadEmbedded(embedded, catalog);
        }
        else
        {
            SetFromPath(path, catalog);
        }
    }

    void IDxfLayerCatalog.SetFromPath(string path, DxfLayerCatalog catalog)
    {
        SetFromPath(path, catalog);
    }

    internal void SetFromPath(string path, DxfLayerCatalog catalog)
    {
        // A supplied catalog comes from a fresh import, even for an unchanged file.
        LoadPath(path, catalog, null);
    }

    /// <summary>Loads the catalog from disk unless the file stamp is unchanged.</summary>
    public void TryLoadFromPath(string path)
    {
        LoadPath(path, null, _cache);
    }

    private void LoadPath(string path, DxfLayerCatalog? imported, CacheEntry? previous)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Clear();
            return;
        }

        var file = new FileInfo(path);
        var stamp = new PathStamp(path, file.Length, file.LastWriteTimeUtc);
        DxfLayerCatalog? cached = previous is { Catalog.Layers.Count: > 0, Path: { } old } &&
            string.Equals(old.FilePath, path, StringComparison.OrdinalIgnoreCase) &&
            old.Length == stamp.Length && old.WriteUtc == stamp.WriteUtc ? previous.Catalog : null;
        try
        {
            Catalog = imported ?? cached ?? _readFromPath(path);
            _cache = new CacheEntry(Catalog, Path: stamp);
            if (cached is null)
            {
                _logger.Info(CultureInfo.InvariantCulture, "DXF layer catalog loaded from path ({0} layers).", Catalog.Layers.Count);
            }
            else
            {
                _logger.Debug(CultureInfo.InvariantCulture, "DXF layer catalog cache hit for path: {0}", path);
            }
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            Clear();
            _cache = null;
            _logger.Warn(ex, "Failed to parse DXF layer catalog from path: {0}", path);
        }
    }

    /// <summary>Loads the catalog from the project's embedded drawing.</summary>
    public void TryLoadFromEmbedded(byte[]? data)
    {
        LoadEmbedded(data, null);
    }

    private void LoadEmbedded(byte[]? data, DxfLayerCatalog? imported)
    {
        if (data is null || data.Length == 0)
        {
            Clear();
            return;
        }

        var stamp = new EmbeddedStamp(data.Length, ComputeFingerprint(data));
        DxfLayerCatalog? cached = _cache is { Catalog.Layers.Count: > 0 } entry && entry.Embedded == stamp ? entry.Catalog : null;
        try
        {
            Catalog = imported ?? cached ?? ReadEmbedded(data);
            _cache = new CacheEntry(Catalog, Embedded: stamp);
            if (imported is not null)
            {
                return;
            }

            if (cached is null)
            {
                _logger.Info(CultureInfo.InvariantCulture, "DXF layer catalog loaded from embedded bytes ({0} layers).", Catalog.Layers.Count);
            }
            else
            {
                _logger.Debug(CultureInfo.InvariantCulture, "DXF layer catalog cache hit for embedded bytes (len={0}).", data.Length);
            }
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            Clear();
            _cache = null;
            _logger.Warn(ex, "Failed to parse DXF layer catalog from embedded bytes.");
        }
    }

    private DxfLayerCatalog ReadEmbedded(byte[] data)
    {
        using var stream = new MemoryStream(data);
        return _readFromStream(stream);
    }

    private static int ComputeFingerprint(byte[] data)
    {
        const int maxSamples = 32;
        var sampleCount = Math.Min(maxSamples, data.Length);
        unchecked
        {
            var hash = 17;
            hash = (hash * 31) + data.Length;
            hash = (hash * 31) + data[0];
            hash = (hash * 31) + data[^1];
            for (var i = 0; i < sampleCount; i++)
            {
                var index = sampleCount == 1
                    ? 0
                    : (int)((long)i * (data.Length - 1) / (sampleCount - 1));
                hash = (hash * 31) + data[index];
            }

            return hash;
        }
    }

    private sealed record CacheEntry(DxfLayerCatalog Catalog, PathStamp? Path = null, EmbeddedStamp? Embedded = null);

    private sealed record PathStamp(string FilePath, long Length, DateTime WriteUtc);

    private sealed record EmbeddedStamp(int Length, int Fingerprint);
}

