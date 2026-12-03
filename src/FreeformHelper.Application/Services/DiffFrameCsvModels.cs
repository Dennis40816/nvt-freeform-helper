namespace FreeformHelper.Application.Services;

/// <summary>Text markers used to recognize frames and their numeric payloads.</summary>
/// <param name="TimestampPrefix">The prefix that identifies a timestamp header line.</param>
/// <param name="DiffDataMarker">The marker that identifies diff data.</param>
public sealed record DiffFrameCsvImportOptions(
    string TimestampPrefix = "timestamp(",
    string DiffDataMarker = "DiffData");

/// <summary>Parsed frame data and diagnostics from one named source.</summary>
/// <param name="SourcePath">The source name supplied to the importer; content import does not open a file.</param>
/// <param name="DeclaredCols">The declared column count, or null if absent or unparseable.</param>
/// <param name="DeclaredRows">The declared row count, or null if absent or unparseable.</param>
/// <param name="HeaderFields">Named fields before the frame data, with case-insensitive keys.</param>
/// <param name="Frames">Parsed numeric frames in source order; empty when none were found.</param>
/// <param name="Diagnostics">Import diagnostics; empty when no diagnostic was produced.</param>
public sealed record DiffFrameCsvSourceFile(
    string SourcePath,
    int? DeclaredCols,
    int? DeclaredRows,
    IReadOnlyDictionary<string, string> HeaderFields,
    IReadOnlyList<DiffFrameCsvFrame> Frames,
    IReadOnlyList<string> Diagnostics);

/// <summary>One numeric diff frame with its source locations.</summary>
/// <param name="SequenceIndex">The zero-based position among imported frames.</param>
/// <param name="FrameIndex">The frame index read from the header, or null if absent or unparseable.</param>
/// <param name="BreakpointIndex">The breakpoint index read from the header, or null if absent or unparseable.</param>
/// <param name="TimestampText">The timestamp field text, or null when absent.</param>
/// <param name="Timestamp">The parsed timestamp duration, or null when absent or unparseable.</param>
/// <param name="HeaderLineNumber">The one-based imported header line; synthetic frames use zero.</param>
/// <param name="MarkerLineNumber">The one-based diff marker line, or null when absent.</param>
/// <param name="DataStartLineNumber">The one-based first imported data line, or null when absent; synthetic frames use zero.</param>
/// <param name="DataEndLineNumber">The one-based last imported data line, or null when absent; synthetic frames use the last zero-based grid row.</param>
/// <param name="Rows">Numeric rows in source order.</param>
public sealed record DiffFrameCsvFrame(
    int SequenceIndex,
    int? FrameIndex,
    int? BreakpointIndex,
    string? TimestampText,
    TimeSpan? Timestamp,
    int HeaderLineNumber,
    int? MarkerLineNumber,
    int? DataStartLineNumber,
    int? DataEndLineNumber,
    IReadOnlyList<IReadOnlyList<double>> Rows)
{
    /// <summary>The number of numeric rows in the frame.</summary>
    public int RowCount => Rows.Count;
    /// <summary>The first numeric row width, or zero when the frame has no rows.</summary>
    public int ColCount => Rows.Count > 0 ? Rows[0].Count : 0;
}

/// <summary>How the first imported row maps onto regular grid rows.</summary>
public enum DiffFrameGridRowOrigin
{
    /// <summary>Maps the first frame row to regular row zero.</summary>
    TopRowIsRegularRow0 = 0,
    /// <summary>Maps the first frame row to the last regular row.</summary>
    TopRowIsRegularLastRow = 1,
}

/// <summary>A frame value projected onto one regular pad.</summary>
/// <param name="FrameRow">The zero-based source row.</param>
/// <param name="FrameCol">The zero-based source column.</param>
/// <param name="RegularRow">The zero-based destination regular row.</param>
/// <param name="RegularCol">The zero-based destination regular column.</param>
/// <param name="RegularPadId">The stable destination regular pad ID.</param>
/// <param name="Value">The imported or simulated signal value.</param>
public sealed record DiffFrameGridCellValue(
    int FrameRow,
    int FrameCol,
    int RegularRow,
    int RegularCol,
    int RegularPadId,
    double Value);

/// <summary>Whether a frame can be used with the regular grid.</summary>
/// <param name="IsCompatible">Whether frame dimensions and grid dimensions agree, or simulation projection succeeded.</param>
/// <param name="Diagnostic">The rejection or projection diagnostic; null when no diagnostic was produced.</param>
/// <param name="Cells">Projected values; empty for an incompatible result.</param>
public sealed record DiffFrameGridProjectionResult(
    bool IsCompatible,
    string? Diagnostic,
    IReadOnlyList<DiffFrameGridCellValue> Cells)
{
    /// <summary>Creates a rejected projection with a diagnostic and no cells.</summary>
    public static DiffFrameGridProjectionResult Incompatible(string diagnostic) =>
        new(false, diagnostic, Array.Empty<DiffFrameGridCellValue>());
}
