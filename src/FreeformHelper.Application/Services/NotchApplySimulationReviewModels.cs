using FreeformHelper.Domain.Notch;

namespace FreeformHelper.Application.Services;

/// <summary>The summary of one simulation input source.</summary>
/// <param name="SourcePath">The source name. Generated inputs use a name that is not a file path.</param>
/// <param name="FileName">The display name of the source.</param>
/// <param name="FrameCount">The number of frames from the source.</param>
/// <param name="CompatibleFrameCount">The number of those frames whose projection onto the grid is compatible.</param>
/// <param name="DeclaredCols">The column count declared by the source, or null if not declared.</param>
/// <param name="DeclaredRows">The row count declared by the source, or null if not declared.</param>
/// <param name="FirstFrameCols">The column count of the first frame, or null when there is no frame.</param>
/// <param name="FirstFrameRows">The row count of the first frame, or null when there is no frame.</param>
/// <param name="Diagnostics">Diagnostics of the source; empty when there are none.</param>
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
    /// <summary>Display text with the compatible and total frame counts.</summary>
    public string SummaryText => $"{CompatibleFrameCount}/{FrameCount} compatible";

    /// <summary>Display text with the declared size and the first frame size, each as columns by rows, or a note that it is missing.</summary>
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

/// <summary>One input frame with its origin and its projection onto the regular grid.</summary>
/// <param name="GlobalIndex">The zero-based position among the frames of all sources.</param>
/// <param name="SourceIndex">The zero-based position of the source in the dataset files.</param>
/// <param name="SourceFrameIndex">The zero-based position of the frame in its source.</param>
/// <param name="SourceFileName">The display name of the source.</param>
/// <param name="Frame">The frame data.</param>
/// <param name="Projection">The projection onto the regular grid, which may be incompatible.</param>
public sealed record NotchApplySimulationImportedFrame(
    int GlobalIndex,
    int SourceIndex,
    int SourceFrameIndex,
    string SourceFileName,
    DiffFrameCsvFrame Frame,
    DiffFrameGridProjectionResult Projection)
{
    /// <summary>Display text with the source name, the frame index and the timestamp text if present. Without a header frame index it shows the one-based position in the source.</summary>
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

/// <summary>The input of a simulation: its sources, frames and import diagnostics.</summary>
/// <param name="Files">The sources; empty when there is no input.</param>
/// <param name="Frames">The frames of all sources, in source order.</param>
/// <param name="Diagnostics">Diagnostics from building the dataset; empty when there are none.</param>
public sealed record NotchApplySimulationImportedDataset(
    IReadOnlyList<NotchApplySimulationImportedFile> Files,
    IReadOnlyList<NotchApplySimulationImportedFrame> Frames,
    IReadOnlyList<string> Diagnostics)
{
    /// <summary>A dataset with no sources, frames or diagnostics.</summary>
    public static NotchApplySimulationImportedDataset Empty { get; } = new(
        Array.Empty<NotchApplySimulationImportedFile>(),
        Array.Empty<NotchApplySimulationImportedFrame>(),
        Array.Empty<string>());

    /// <summary>The number of frames whose projection onto the grid is compatible.</summary>
    public int CompatibleFrameCount => Frames.Count(static frame => frame.Projection.IsCompatible);
}

/// <summary>One simulation run together with the input it used.</summary>
/// <param name="Dataset">The input dataset.</param>
/// <param name="FilteredTable">The notch table reduced to the rows of the simulated version.</param>
/// <param name="SimulationResult">The simulation outcome.</param>
/// <param name="Diagnostics">The dataset diagnostics followed by the simulation diagnostics.</param>
public sealed record NotchApplySimulationReviewSnapshot(
    NotchApplySimulationImportedDataset Dataset,
    NotchTable FilteredTable,
    NotchApplySimulationResult SimulationResult,
    IReadOnlyList<string> Diagnostics);
