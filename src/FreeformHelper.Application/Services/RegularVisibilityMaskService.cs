using System.Text;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>The outcome of loading and projecting a regular visibility mask.</summary>
public enum RegularVisibilityMaskStatus
{
    /// <summary>No mask content was available.</summary>
    NotFound = 0,
    /// <summary>All frames were projected into the grid.</summary>
    Loaded = 1,
    /// <summary>A frame has different dimensions from the grid.</summary>
    Incompatible = 2,
    /// <summary>Reading, parsing or projection failed, or no frames were found.</summary>
    Failed = 3,
}

/// <summary>The loaded visibility mask and its source diagnostics.</summary>
/// <param name="Status">The load or compatibility outcome.</param>
/// <param name="SourcePath">The source name or path, or null when no source was named.</param>
/// <param name="FrameCount">The parsed frame count; zero when absent or failed.</param>
/// <param name="ActiveRegularPadIds">Stable regular pad IDs active in any frame; empty for nonloaded results or an all-zero mask.</param>
/// <param name="InactiveRegularPadIds">Stable regular pad IDs inactive in all frames; empty for nonloaded results.</param>
/// <param name="Diagnostic">The load or import diagnostic, or null when none was produced.</param>
public sealed record RegularVisibilityMaskResult(
    RegularVisibilityMaskStatus Status,
    string? SourcePath,
    int FrameCount,
    IReadOnlySet<int> ActiveRegularPadIds,
    IReadOnlySet<int> InactiveRegularPadIds,
    string? Diagnostic)
{
    /// <summary>Whether the mask was successfully loaded, even if no pad is active.</summary>
    public bool HasLoadedMask => Status == RegularVisibilityMaskStatus.Loaded;

    /// <summary>The number of regular pads active in at least one frame.</summary>
    public int ActiveRegularCount => ActiveRegularPadIds.Count;

    /// <summary>The number of regular pads inactive in every frame.</summary>
    public int InactiveRegularCount => InactiveRegularPadIds.Count;

    /// <summary>Creates an absent-mask result with no frame count, pad sets or diagnostic. The optional source path is retained.</summary>
    public static RegularVisibilityMaskResult NotFound(string? sourcePath = null) =>
        new(
            RegularVisibilityMaskStatus.NotFound,
            sourcePath,
            0,
            new HashSet<int>(),
            new HashSet<int>(),
            null);

    /// <summary>Creates a dimension-mismatch result with the source, parsed frame count and diagnostic, but no pad sets.</summary>
    public static RegularVisibilityMaskResult Incompatible(string sourcePath, int frameCount, string diagnostic) =>
        new(
            RegularVisibilityMaskStatus.Incompatible,
            sourcePath,
            frameCount,
            new HashSet<int>(),
            new HashSet<int>(),
            diagnostic);

    /// <summary>Creates a failed result with the source and diagnostic, zero frames and no pad sets.</summary>
    public static RegularVisibilityMaskResult Failed(string sourcePath, string diagnostic) =>
        new(
            RegularVisibilityMaskStatus.Failed,
            sourcePath,
            0,
            new HashSet<int>(),
            new HashSet<int>(),
            diagnostic);
}

/// <summary>Loads mask frames and shares their active-pad projection.</summary>
public static class RegularVisibilityMaskService
{
    private const double NonZeroEpsilon = 1e-9;

    /// <summary>Reads and disposes the supplied reader, then projects all frames. A pad is active when any absolute value exceeds the nonzero tolerance; recoverable failures become a Failed result.</summary>
    public static RegularVisibilityMaskResult LoadText(
        string sourceName,
        Func<TextReader> openText,
        RegularGrid grid,
        DiffFrameGridRowOrigin rowOrigin = DiffFrameGridRowOrigin.TopRowIsRegularLastRow)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(openText);

        return ReadAndProject(
            () =>
            {
                using var reader = openText();
                return DiffFrameCsvImporter.ImportContent(sourceName, reader.ReadToEnd());
            },
            sourceName,
            grid,
            rowOrigin);
    }

    /// <summary>Decodes embedded text and projects all frames. Null or empty content returns NotFound; a blank source name uses an embedded-source label. The default row origin reverses imported rows.</summary>
    public static RegularVisibilityMaskResult LoadEmbedded(
        byte[]? content,
        string? sourceName,
        RegularGrid grid,
        DiffFrameGridRowOrigin rowOrigin = DiffFrameGridRowOrigin.TopRowIsRegularLastRow)
    {
        ArgumentNullException.ThrowIfNull(grid);

        if (content is null || content.Length == 0)
        {
            return RegularVisibilityMaskResult.NotFound(sourceName);
        }

        var resolvedSourceName = string.IsNullOrWhiteSpace(sourceName)
            ? "embedded SeeRegular.csv"
            : sourceName.Trim();

        return ReadAndProject(
            () => DiffFrameCsvImporter.ImportContent(resolvedSourceName, DecodeText(content)),
            resolvedSourceName,
            grid,
            rowOrigin);
    }

    // The one best-effort boundary of both entry points: a read or projection failure becomes a Failed result.
    // An out-of-memory exception is not a failure of the file, so it is not turned into a result.
    internal static RegularVisibilityMaskResult ReadAndProject(
        Func<DiffFrameCsvSourceFile> readFile,
        string sourceName,
        RegularGrid grid,
        DiffFrameGridRowOrigin rowOrigin)
    {
        try
        {
            var file = readFile();
            return ProjectCsvFile(file, sourceName, grid, rowOrigin);
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            return RegularVisibilityMaskResult.Failed(sourceName, ex.Message);
        }
    }

    private static RegularVisibilityMaskResult ProjectCsvFile(
        DiffFrameCsvSourceFile file,
        string sourcePath,
        RegularGrid grid,
        DiffFrameGridRowOrigin rowOrigin)
    {
        if (file.Frames.Count == 0)
        {
            return RegularVisibilityMaskResult.Failed(sourcePath, "CSV does not contain any frames.");
        }

        var activeRegularPadIds = new HashSet<int>();
        foreach (var frame in file.Frames)
        {
            var projection = DiffFrameGridProjectionService.ProjectFrame(frame, grid, rowOrigin);
            if (!projection.IsCompatible)
            {
                return RegularVisibilityMaskResult.Incompatible(
                    sourcePath,
                    file.Frames.Count,
                    projection.Diagnostic ?? "CSV frame dimensions are incompatible with the current regular grid.");
            }

            foreach (var cell in projection.Cells)
            {
                if (Math.Abs(cell.Value) > NonZeroEpsilon)
                {
                    activeRegularPadIds.Add(cell.RegularPadId);
                }
            }
        }

        var inactiveRegularPadIds = new HashSet<int>(grid.Pads.Count);
        foreach (var pad in grid.Pads)
        {
            if (!activeRegularPadIds.Contains(pad.RegularPadId))
            {
                inactiveRegularPadIds.Add(pad.RegularPadId);
            }
        }

        return new RegularVisibilityMaskResult(
            RegularVisibilityMaskStatus.Loaded,
            sourcePath,
            file.Frames.Count,
            activeRegularPadIds,
            inactiveRegularPadIds,
            file.Diagnostics.Count > 0 ? string.Join(" | ", file.Diagnostics) : null);
    }

    private static string DecodeText(byte[] content)
    {
        using var stream = new MemoryStream(content, writable: false);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
