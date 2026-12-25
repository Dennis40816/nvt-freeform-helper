using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Loads CAD data from paths or embedded bytes using consistent rules.
/// </summary>
public sealed class CadLoadUseCase
{
    private readonly Func<string, DxfImportOptions, CadPadSet> _importFromPath;
    private readonly Func<Stream, DxfImportOptions, CadPadSet> _importFromStream;

    public CadLoadUseCase(DxfImportService dxfImportService)
        : this(
            (dxfImportService ?? throw new ArgumentNullException(nameof(dxfImportService))).ImportFromPath,
            DxfImportService.ImportFromStream)
    {
    }

    internal CadLoadUseCase(
        Func<string, DxfImportOptions, CadPadSet> importFromPath,
        Func<Stream, DxfImportOptions, CadPadSet> importFromStream)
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

        var cad = _importFromPath(path, options);
        return BuildOutcome(cad, CadLoadSource.Path, path, options);
    }

    public CadLoadOutcome? TryLoadFromEmbedded(byte[]? data, DxfImportOptions options)
    {
        if (data is null || data.Length == 0)
        {
            return null;
        }

        using var ms = new MemoryStream(data);
        var cad = _importFromStream(ms, options);
        return BuildOutcome(cad, CadLoadSource.Embedded, null, options);
    }

    private static CadLoadOutcome BuildOutcome(CadPadSet cad, CadLoadSource source, string? sourcePath, DxfImportOptions options)
    {
        var duplicateSanitization = CadPadExactDuplicateSanitizer.Sanitize(cad);
        return new CadLoadOutcome(cad, source, sourcePath, duplicateSanitization) { ImportOptions = options };
    }

    public CadLoadOutcome? TryLoadFromProject(string? lastPath, byte[]? embedded, DxfImportOptions options)
    {
        Exception? pathLoadException = null;
        string? pathProblem = null;
        if (!string.IsNullOrWhiteSpace(lastPath) && File.Exists(lastPath))
        {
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
    CadLoadSource Source,
    string? SourcePath,
    CadPadExactDuplicateSanitizationResult DuplicateSanitization,
    string? FallbackWarning = null)
{
    internal DxfImportOptions? ImportOptions { get; init; }
}
