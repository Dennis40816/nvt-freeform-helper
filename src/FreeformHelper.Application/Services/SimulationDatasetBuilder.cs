using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public static class SimulationDatasetBuilder
{
    public static NotchApplySimulationImportedDataset BuildManualDataset(
        RegularGrid grid,
        double globalValue,
        IReadOnlyDictionary<int, double> manualOverrides)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(manualOverrides);

        var rows = new List<IReadOnlyList<double>>(grid.Rows);
        for (var row = 0; row < grid.Rows; row++)
        {
            var values = new double[grid.Cols];
            for (var col = 0; col < grid.Cols; col++)
            {
                var pad = grid.GetPad(row, col);
                values[col] = manualOverrides.TryGetValue(pad.RegularPadId, out var overrideValue)
                    ? overrideValue
                    : globalValue;
            }

            rows.Add(values);
        }

        var frame = BuildFrame(grid, "manual", rows);
        var projection = DiffFrameGridProjectionService.ProjectFrame(frame, grid);

        return BuildDataset(
            grid, "manual://baseline", "Manual baseline", frame, projection,
            fileDiagnostics: Array.Empty<string>(),
            diagnostics: IncompatibleDiagnostics(projection, "Manual baseline is incompatible with the current regular grid."));
    }

    public static NotchApplySimulationImportedDataset BuildCopperDataset(
        RegularGrid grid,
        IReadOnlyList<CadPad> cadPads,
        IReadOnlyDictionary<int, int> cadOutputFwDiffIndices,
        IReadOnlyDictionary<int, int> cadIcIndices,
        CopperPillarSimulationRequest request)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(cadPads);
        ArgumentNullException.ThrowIfNull(cadOutputFwDiffIndices);
        ArgumentNullException.ThrowIfNull(cadIcIndices);
        ArgumentNullException.ThrowIfNull(request);

        var projection = CopperPillarSimulationService.ProjectCadOutputToRegularGrid(
            grid,
            cadPads,
            cadOutputFwDiffIndices,
            cadIcIndices,
            request);
        var frame = BuildFrame(grid, "copper", BuildCopperRows(grid, projection));
        var diagnostics = IncompatibleDiagnostics(projection, "Copper projection is incompatible with the current regular grid.");

        return BuildDataset(
            grid, "copper://pillar", "Copper pillar", frame, projection,
            fileDiagnostics: diagnostics,
            diagnostics: diagnostics);
    }

    private static List<IReadOnlyList<double>> BuildCopperRows(
        RegularGrid grid,
        DiffFrameGridProjectionResult projection)
    {
        var rows = new List<IReadOnlyList<double>>(grid.Rows);
        for (var row = 0; row < grid.Rows; row++)
        {
            rows.Add(new double[grid.Cols]);
        }

        foreach (var cell in projection.Cells)
        {
            if (cell.RegularRow >= 0 && cell.RegularRow < grid.Rows &&
                cell.RegularCol >= 0 && cell.RegularCol < grid.Cols)
            {
                ((double[])rows[cell.RegularRow])[cell.RegularCol] = cell.Value;
            }
        }

        return rows;
    }

    private static DiffFrameCsvFrame BuildFrame(
        RegularGrid grid,
        string timestampText,
        IReadOnlyList<IReadOnlyList<double>> rows) =>
        new(
            SequenceIndex: 0,
            FrameIndex: 0,
            BreakpointIndex: null,
            TimestampText: timestampText,
            Timestamp: null,
            HeaderLineNumber: 0,
            MarkerLineNumber: null,
            DataStartLineNumber: 0,
            DataEndLineNumber: grid.Rows - 1,
            Rows: rows);

    private static string[] IncompatibleDiagnostics(DiffFrameGridProjectionResult projection, string fallback) =>
        projection.IsCompatible
            ? Array.Empty<string>()
            : new[] { projection.Diagnostic ?? fallback };

    // A generated source is one file that holds one frame.
    private static NotchApplySimulationImportedDataset BuildDataset(
        RegularGrid grid,
        string sourcePath,
        string fileName,
        DiffFrameCsvFrame frame,
        DiffFrameGridProjectionResult projection,
        IReadOnlyList<string> fileDiagnostics,
        IReadOnlyList<string> diagnostics) =>
        new(
            Files: new[]
            {
                new NotchApplySimulationImportedFile(
                    SourcePath: sourcePath,
                    FileName: fileName,
                    FrameCount: 1,
                    CompatibleFrameCount: projection.IsCompatible ? 1 : 0,
                    DeclaredCols: grid.Cols,
                    DeclaredRows: grid.Rows,
                    FirstFrameCols: grid.Cols,
                    FirstFrameRows: grid.Rows,
                    Diagnostics: fileDiagnostics),
            },
            Frames: new[]
            {
                new NotchApplySimulationImportedFrame(
                    GlobalIndex: 0,
                    SourceIndex: 0,
                    SourceFrameIndex: 0,
                    SourceFileName: fileName,
                    Frame: frame,
                    Projection: projection),
            },
            Diagnostics: diagnostics);
}
