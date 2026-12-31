using System.Security.Cryptography;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;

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
        {
            ImportOptions = options,
            Content = content,
            SourceSha256 = Convert.ToHexString(SHA256.HashData(content)),
        };
    }

    internal CadLoadOutcome? TryLoadProjectDrawing(ProjectFile file, DxfImportOptions options)
    {
        var outcome = TryLoadFromProject(file.LastDxfPath, file.EmbeddedDxf, options, file.HasCadPadEdits());
        if (outcome is not { Source: CadLoadSource.Embedded } || !file.IsMissingSourcePads(outcome.Cad))
        {
            return outcome;
        }

        const string problem = "The stored DXF is missing pads needed for the saved edits";
        try
        {
            var external = TryLoadFromPath(file.LastDxfPath, options);
            return external is null
                ? outcome with { ReplayError = problem }
                : external with { FallbackWarning = $"Warning: {problem}. Using the external DXF file." };
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            return outcome with { ReplayError = $"{problem}. The external DXF could not be read ({ex.Message})" };
        }
    }

    public CadLoadOutcome? TryLoadFromProject(
        string? lastPath, byte[]? embedded, DxfImportOptions options, bool hasSavedPadEdits = false)
    {
        // A revised file can assign the same IDs to different pads.
        bool embeddedFirst = hasSavedPadEdits && File.Exists(lastPath);
        Exception? failure = null;
        try
        {
            var preferred = embeddedFirst ? TryLoadFromEmbedded(embedded, options) : TryLoadFromPath(lastPath, options);
            if (preferred is not null)
            {
                return preferred;
            }
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            failure = ex;
        }

        CadLoadOutcome? fallback;
        try
        {
            fallback = embeddedFirst ? TryLoadFromPath(lastPath, options) : TryLoadFromEmbedded(embedded, options);
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            if (failure is null)
            {
                throw;
            }

            throw new AggregateException("Failed to load CAD from both path and embedded DXF.", failure, ex);
        }

        if (fallback is null)
        {
            if (failure is not null)
            {
                throw failure;
            }

            return null;
        }

        if (embeddedFirst)
        {
            return failure is null ? fallback : fallback with
            {
                FallbackWarning = $"Warning: The stored DXF could not be read ({failure.Message}). Using the external DXF file."
            };
        }

        if (string.IsNullOrWhiteSpace(lastPath))
        {
            return fallback;
        }

        var problem = failure is null
            ? $"The DXF file was not found: {lastPath}"
            : $"The DXF file could not be read ({failure.Message}): {lastPath}";
        return fallback with { FallbackWarning = $"Warning: {problem}. Using the DXF copy stored in the project." };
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
    internal string? SourceSha256 { get; init; }
    internal string? ReplayError { get; init; }
    internal DxfImportOptions? ImportOptions { get; init; }

    internal string? GetReplayError(ProjectFile file)
    {
        if (file.DxfSourceSha256 is { } expected && expected != SourceSha256 && file.HasCadPadEdits())
        {
            return "The DXF file has changed";
        }

        return Source == CadLoadSource.Path && file.IsMissingSourcePads(Cad)
            ? "The external DXF is missing pads needed for the saved edits"
            : ReplayError;
    }
}
