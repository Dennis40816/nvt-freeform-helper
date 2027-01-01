using FreeformHelper.Domain.Notch;

namespace FreeformHelper.Application.Services;

public sealed record NotchApplySimulationImportedFile(
    string SourcePath,
    string FileName,
    int FrameCount,
    int CompatibleFrameCount,
    int? DeclaredCols,
    int? DeclaredRows,
    int? FirstFrameCols,
    int? FirstFrameRows,
    IReadOnlyList<string> Diagnostics)
{
    public string SummaryText => $"{CompatibleFrameCount}/{FrameCount} compatible";

    public string ShapeText
    {
        get
        {
            var declared = DeclaredCols.HasValue && DeclaredRows.HasValue
                ? $"Xch/Ych {DeclaredCols.Value} x {DeclaredRows.Value}"
                : "Xch/Ych not declared";
            var detected = FirstFrameCols.HasValue && FirstFrameRows.HasValue
                ? $"frame {FirstFrameCols.Value} x {FirstFrameRows.Value}"
                : "frame shape unknown";
            return $"{declared} · {detected}";
        }
    }
}

public sealed record NotchApplySimulationImportedFrame(
    int GlobalIndex,
    int SourceIndex,
    int SourceFrameIndex,
    string SourceFileName,
    DiffFrameCsvFrame Frame,
    DiffFrameGridProjectionResult Projection)
{
    public string DisplayText
    {
        get
        {
            var frameLabel = Frame.FrameIndex.HasValue
                ? $"Frame {Frame.FrameIndex.Value}"
                : $"Frame {SourceFrameIndex + 1}";
            if (!string.IsNullOrWhiteSpace(Frame.TimestampText))
            {
                return $"{SourceFileName} · {frameLabel} · {Frame.TimestampText}";
            }

            return $"{SourceFileName} · {frameLabel}";
        }
    }
}

public sealed record NotchApplySimulationImportedDataset(
    IReadOnlyList<NotchApplySimulationImportedFile> Files,
    IReadOnlyList<NotchApplySimulationImportedFrame> Frames,
    IReadOnlyList<string> Diagnostics)
{
    public static NotchApplySimulationImportedDataset Empty { get; } = new(
        Array.Empty<NotchApplySimulationImportedFile>(),
        Array.Empty<NotchApplySimulationImportedFrame>(),
        Array.Empty<string>());

    public int CompatibleFrameCount { get; } = Files.Sum(static file => file.CompatibleFrameCount);

    // Keep incompatible entries so a frame's global index addresses its projection.
    internal IReadOnlyList<DiffFrameGridProjectionResult> FrameProjections { get; } =
        Frames.Select(static frame => frame.Projection).ToArray();
}

public sealed record NotchApplySimulationReviewSnapshot(
    NotchApplySimulationImportedDataset Dataset,
    NotchTable FilteredTable,
    NotchApplySimulationResult SimulationResult,
    IReadOnlyList<string> Diagnostics);
