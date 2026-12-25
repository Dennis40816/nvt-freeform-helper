using System.Globalization;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public static class NotchApplySimulationReviewService
{
    // CSV frame rows are user-facing top-down data; map them to the AA visual top row.
    public static DiffFrameGridRowOrigin CsvProjectionRowOrigin => DiffFrameGridRowOrigin.TopRowIsRegularLastRow;

    public static NotchApplySimulationImportedDataset ProjectSources(
        IReadOnlyList<DiffFrameCsvSourceFile> sources,
        RegularGrid grid,
        DiffFrameGridRowOrigin projectionRowOrigin)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(grid);

        if (sources.Count == 0)
        {
            return NotchApplySimulationImportedDataset.Empty;
        }

        var files = new List<NotchApplySimulationImportedFile>(sources.Count);
        var frames = new List<NotchApplySimulationImportedFrame>();
        var diagnostics = new List<string>();
        var globalFrameIndex = 0;

        for (var sourceIndex = 0; sourceIndex < sources.Count; sourceIndex++)
        {
            var source = sources[sourceIndex];
            var sourcePath = source.SourcePath;
            var compatibleFrameCount = 0;

            diagnostics.AddRange(source.Diagnostics);

            for (var frameIndex = 0; frameIndex < source.Frames.Count; frameIndex++)
            {
                var frame = source.Frames[frameIndex];
                var projection = DiffFrameGridProjectionService.ProjectFrame(frame, grid, projectionRowOrigin);
                if (projection.IsCompatible)
                {
                    compatibleFrameCount++;
                }
                else if (!string.IsNullOrWhiteSpace(projection.Diagnostic))
                {
                    diagnostics.Add(
                        $"{Path.GetFileName(sourcePath)} frame {BuildFrameIdentityText(frame, frameIndex)}: {projection.Diagnostic}");
                }

                frames.Add(new NotchApplySimulationImportedFrame(
                    globalFrameIndex++,
                    sourceIndex,
                    frameIndex,
                    Path.GetFileName(sourcePath),
                    frame,
                    projection));
            }

            files.Add(new NotchApplySimulationImportedFile(
                sourcePath,
                Path.GetFileName(sourcePath),
                source.Frames.Count,
                compatibleFrameCount,
                source.DeclaredCols,
                source.DeclaredRows,
                source.Frames.Count > 0 ? source.Frames[0].ColCount : null,
                source.Frames.Count > 0 ? source.Frames[0].RowCount : null,
                source.Diagnostics));
        }

        return new NotchApplySimulationImportedDataset(files, frames, diagnostics);
    }

    public static NotchApplySimulationReviewSnapshot BuildSnapshot(
        NotchApplySimulationImportedDataset dataset,
        RegularGrid grid,
        IReadOnlySet<int> activeRegularPadIds,
        NotchTable table,
        NotchAlgorithmVersion version,
        int nullDiffValue,
        NotchApplySimulationAggregationMode aggregationMode,
        int selectedFrameIndex,
        NotchComputationMode computationMode = NotchComputationMode.CadAllocation)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(activeRegularPadIds);
        ArgumentNullException.ThrowIfNull(table);

        var filteredRows = table.Rows
            .Where(row => row.Version == version)
            .ToList();
        var targets = filteredRows.SelectMany(NotchDiffIdentityPipeline.EnumerateTransferTargets,
            static (row, diff) => new NotchDiffKey(row.IcIndex, diff));
        NotchDiffIdentityPipeline.ValidateNullDiff(nullDiffValue, NotchDiffIdentityPipeline.GridDiffs(grid).Concat(targets));
        var filteredTable = new NotchTable(filteredRows);

        var simulation = NotchApplySimulationService.Simulate(
            new NotchApplySimulationRequest(
                grid,
                activeRegularPadIds,
                dataset.Frames.Select(static frame => frame.Projection).ToList(),
                filteredTable,
                version,
                nullDiffValue,
                aggregationMode,
                selectedFrameIndex,
                computationMode));

        var diagnostics = new List<string>(dataset.Diagnostics);
        diagnostics.AddRange(simulation.Diagnostics);

        return new NotchApplySimulationReviewSnapshot(
            dataset,
            filteredTable,
            simulation,
            diagnostics);
    }

    private static string BuildFrameIdentityText(DiffFrameCsvFrame frame, int frameIndex)
    {
        if (frame.FrameIndex.HasValue)
        {
            return frame.FrameIndex.Value.ToString(CultureInfo.InvariantCulture);
        }

        return (frameIndex + 1).ToString(CultureInfo.InvariantCulture);
    }
}
