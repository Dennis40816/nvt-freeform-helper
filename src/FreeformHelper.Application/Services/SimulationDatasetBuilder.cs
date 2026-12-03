using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Builds single-frame simulation inputs from manual values or copper geometry.</summary>
public static class SimulationDatasetBuilder
{
    /// <summary>Builds one frame in internal grid row order. Uses the global signal value unless a stable regular pad ID has a manual override; an empty map overrides nothing.</summary>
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

        var frame = new DiffFrameCsvFrame(
            SequenceIndex: 0,
            FrameIndex: 0,
            BreakpointIndex: null,
            TimestampText: "manual",
            Timestamp: null,
            HeaderLineNumber: 0,
            MarkerLineNumber: null,
            DataStartLineNumber: 0,
            DataEndLineNumber: grid.Rows - 1,
            Rows: rows);
        var projection = DiffFrameGridProjectionService.ProjectFrame(frame, grid);

        return new NotchApplySimulationImportedDataset(
            Files: new[]
            {
                new NotchApplySimulationImportedFile(
                    SourcePath: "manual://baseline",
                    FileName: "Manual baseline",
                    FrameCount: 1,
                    CompatibleFrameCount: projection.IsCompatible ? 1 : 0,
                    DeclaredCols: grid.Cols,
                    DeclaredRows: grid.Rows,
                    FirstFrameCols: grid.Cols,
                    FirstFrameRows: grid.Rows,
                    Diagnostics: Array.Empty<string>()),
            },
            Frames: new[]
            {
                new NotchApplySimulationImportedFrame(
                    GlobalIndex: 0,
                    SourceIndex: 0,
                    SourceFrameIndex: 0,
                    SourceFileName: "Manual baseline",
                    Frame: frame,
                    Projection: projection),
            },
            Diagnostics: projection.IsCompatible
                ? Array.Empty<string>()
                : new[] { projection.Diagnostic ?? "Manual baseline is incompatible with the current regular grid." });
    }

    /// <summary>Builds one frame from copper overlap projected through CAD output assignments. Preserves projection compatibility and diagnostic results in the dataset.</summary>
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
        var frame = BuildCopperFrame(grid, projection);

        return new NotchApplySimulationImportedDataset(
            Files: new[]
            {
                new NotchApplySimulationImportedFile(
                    SourcePath: "copper://pillar",
                    FileName: "Copper pillar",
                    FrameCount: 1,
                    CompatibleFrameCount: projection.IsCompatible ? 1 : 0,
                    DeclaredCols: grid.Cols,
                    DeclaredRows: grid.Rows,
                    FirstFrameCols: grid.Cols,
                    FirstFrameRows: grid.Rows,
                    Diagnostics: projection.IsCompatible
                        ? Array.Empty<string>()
                        : new[] { projection.Diagnostic ?? "Copper projection is incompatible with the current regular grid." }),
            },
            Frames: new[]
            {
                new NotchApplySimulationImportedFrame(
                    GlobalIndex: 0,
                    SourceIndex: 0,
                    SourceFrameIndex: 0,
                    SourceFileName: "Copper pillar",
                    Frame: frame,
                    Projection: projection),
            },
            Diagnostics: projection.IsCompatible
                ? Array.Empty<string>()
                : new[] { projection.Diagnostic ?? "Copper projection is incompatible with the current regular grid." });
    }

    private static DiffFrameCsvFrame BuildCopperFrame(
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

        return new DiffFrameCsvFrame(
            SequenceIndex: 0,
            FrameIndex: 0,
            BreakpointIndex: null,
            TimestampText: "copper",
            Timestamp: null,
            HeaderLineNumber: 0,
            MarkerLineNumber: null,
            DataStartLineNumber: 0,
            DataEndLineNumber: grid.Rows - 1,
            Rows: rows);
    }
}
