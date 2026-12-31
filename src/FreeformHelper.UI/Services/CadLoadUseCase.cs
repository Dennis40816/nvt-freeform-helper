using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Loads CAD data from paths or embedded bytes using consistent rules.
/// </summary>
public sealed class CadLoadUseCase
{
    private readonly Func<string, DxfImportOptions, (CadPadSet Cad, DxfLayerCatalog Catalog, byte[] Content)> _importFromPath;
    private readonly Func<Stream, DxfImportOptions, (CadPadSet Cad, DxfLayerCatalog Catalog)> _importFromStream;

    /// <summary>Imports pads and their layer catalog from one DXF pair stream.</summary>
    public CadLoadUseCase()
        : this(DxfPadImporter.ImportForCadLoad, DxfPadImporter.ImportForCadLoad)
    {
    }

    internal CadLoadUseCase(
        Func<string, DxfImportOptions, (CadPadSet Cad, DxfLayerCatalog Catalog, byte[] Content)> importFromPath,
        Func<Stream, DxfImportOptions, (CadPadSet Cad, DxfLayerCatalog Catalog)> importFromStream)
    {
        _importFromPath = importFromPath ?? throw new ArgumentNullException(nameof(importFromPath));
        _importFromStream = importFromStream ?? throw new ArgumentNullException(nameof(importFromStream));
    }

    public CadLoadOutcome? TryLoadFromPath(string? path, DxfImportOptions options)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        var (cad, catalog, content) = _importFromPath(path, options);
        return BuildOutcome((cad, catalog), content, path, options);
    }

    public CadLoadOutcome? TryLoadFromEmbedded(byte[]? data, DxfImportOptions options)
    {
        if (data is null || data.Length == 0)
        {
            return null;
        }

        using var ms = new MemoryStream(data);
        return BuildOutcome(_importFromStream(ms, options), data, null, options);
    }

    private static CadLoadOutcome BuildOutcome((CadPadSet Cad, DxfLayerCatalog Catalog) imported,
        byte[] content, string? sourcePath, DxfImportOptions options)
    {
        var source = sourcePath is null ? CadLoadSource.Embedded : CadLoadSource.Path;
        return new CadLoadOutcome(imported.Cad, imported.Catalog, source, sourcePath,
            CadPadExactDuplicateSanitizer.Sanitize(imported.Cad))
        { ImportOptions = options, Content = content };
    }

    public CadLoadOutcome? TryLoadFromProject(
        string? lastPath, byte[]? embedded, DxfImportOptions options, bool hasSavedPadEdits = false)
    {
        Exception? pathLoadException = null;
        string? pathProblem = null;
        if (!string.IsNullOrWhiteSpace(lastPath) && File.Exists(lastPath))
        {
            // A revised file can assign the same IDs to different pads.
            if (hasSavedPadEdits && TryLoadFromEmbedded(embedded, options) is { } original)
            {
                return original;
            }

            try
            {
                return TryLoadFromPath(lastPath, options);
            }
            catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
            {
                pathLoadException = ex;
                pathProblem = $"The DXF file could not be read ({ex.Message}): {lastPath}";
            }
        }
        else if (!string.IsNullOrWhiteSpace(lastPath))
        {
            pathProblem = $"The DXF file was not found: {lastPath}";
        }

        try
        {
            var embeddedOutcome = TryLoadFromEmbedded(embedded, options);
            if (embeddedOutcome is not null)
            {
                // The project names a DXF path that did not work. Say so, so the stored copy is never a quiet substitute.
                return pathProblem is null
                    ? embeddedOutcome
                    : embeddedOutcome with { FallbackWarning = $"Warning: {pathProblem}. Using the DXF copy stored in the project." };
            }
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            if (pathLoadException is not null)
            {
                throw new AggregateException("Failed to load CAD from both path and embedded DXF.", pathLoadException, ex);
            }

            throw;
        }

        if (pathLoadException is not null)
        {
            throw pathLoadException;
        }

        return null;
    }
}

public enum CadLoadSource
{
    Path,
    Embedded,
}

public sealed record CadLoadOutcome(
    CadPadSet Cad,
    DxfLayerCatalog Catalog,
    CadLoadSource Source,
    string? SourcePath,
    CadPadExactDuplicateSanitizationResult DuplicateSanitization,
    string? FallbackWarning = null)
{
    internal byte[]? Content { get; init; }
    internal DxfImportOptions? ImportOptions { get; init; }
}
