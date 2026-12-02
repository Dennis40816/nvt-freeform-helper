using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Services;

public sealed class NotchApplySimulationReviewUseCase
{
    private readonly DiffFrameGridRowOrigin _projectionRowOrigin = NotchApplySimulationReviewService.CsvProjectionRowOrigin;

    public NotchApplySimulationImportedDataset ImportSources(
        IReadOnlyList<string> sourcePaths,
        RegularGrid grid)
    {
        ArgumentNullException.ThrowIfNull(sourcePaths);
        ArgumentNullException.ThrowIfNull(grid);

        var sources = new List<DiffFrameCsvSourceFile>(sourcePaths.Count);
        foreach (var sourcePath in sourcePaths)
        {
            using var reader = new StreamReader(sourcePath);
            sources.Add(DiffFrameCsvImporter.ImportContent(sourcePath, reader.ReadToEnd()));
        }

        return NotchApplySimulationReviewService.ProjectSources(sources, grid, _projectionRowOrigin);
    }
}
