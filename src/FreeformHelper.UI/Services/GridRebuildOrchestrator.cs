using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using NLog;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Coordinates grid source resolution, logging and construction for the UI.
/// </summary>
public sealed class GridRebuildOrchestrator
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    public static GridRebuildBuildResult Build(GridRebuildBuildRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.RegularSourceMode == RegularSourceMode.FromDxfLayer)
        {
            return BuildFromDxfLayer(request);
        }

        return BuildFromGeneratedGrid(request);
    }

    public static string BuildDxfRegularSourceMismatchHint(int padCount, int x, int y, int cascade) =>
        GridSourceRules.BuildDxfRegularSourceMismatchHint(padCount, x, y, cascade);

    private static GridRebuildBuildResult BuildFromDxfLayer(GridRebuildBuildRequest request)
    {
        var source = GridSourceRules.SelectDxfLayer(
            request.Cad, request.RegularSourceLayerName, request.HiddenCadPadIds, request.Settings);
        if (source.CanvasHint is { } canvasHint)
        {
            if (source.DxfRegularSourceHint is { } mismatchHint)
            {
                _logger.Warn(CultureInfo.InvariantCulture, "DXF regular source mismatch. {0}", mismatchHint);
            }

            return GridRebuildBuildResult.Failed(source.StatusText, canvasHint, source.DxfRegularSourceHint);
        }

        try
        {
            var grid = GridBuildService.BuildFromDxfLayer(source.Cad!, request.Settings);
            PadOverrideService.ApplyFreeformOverrides(request.ProjectFile, grid);
            return GridRebuildBuildResult.Succeeded(grid, source.StatusText);
        }
        catch (InvalidOperationException ex)
        {
            _logger.Warn(CultureInfo.InvariantCulture, "DXF regular source build skipped: {0}", ex.Message);
            var mismatchHint = GridSourceRules.BuildDxfRegularSourceMismatchHint(
                source.Cad!.Pads.Count,
                request.Settings.XChannels,
                request.Settings.YChannels,
                request.Settings.CascadeNum);
            return GridRebuildBuildResult.Failed(
                ex.Message,
                $"Regular source mismatch.\n{mismatchHint}",
                mismatchHint);
        }
    }

    private static GridRebuildBuildResult BuildFromGeneratedGrid(GridRebuildBuildRequest request)
    {
        var cadForBuild = request.GridAlignmentMode == GridAlignmentMode.FromCadBounds
            ? request.BuildCadPadSetForBounds()
            : request.Cad;
        GridSourceSelection source = GridSourceRules.SelectGeneratedGrid(
            cadForBuild, request.GridAlignmentMode, request.HiddenCadPadIds.Count > 0);
        if (source.CanvasHint is { } canvasHint)
        {
            _logger.Info(CultureInfo.InvariantCulture, "Grid build skipped: no CAD output pads for bounds.");
            return GridRebuildBuildResult.Failed(source.StatusText, canvasHint);
        }

        if (source.AlignmentMode != request.GridAlignmentMode)
        {
            _logger.Info(CultureInfo.InvariantCulture, "Grid alignment fallback: DXF bounds requested but no DXF loaded.");
        }

        var gridResult = GridBuildService.Build(source.Cad, request.Settings, source.AlignmentMode);
        PadOverrideService.ApplyFreeformOverrides(request.ProjectFile, gridResult);
        return GridRebuildBuildResult.Succeeded(gridResult, source.StatusText);
    }
}

public sealed class GridRebuildBuildRequest
{
    public required ProjectFile ProjectFile { get; init; }
    public required GridSettings Settings { get; init; }
    public required RegularSourceMode RegularSourceMode { get; init; }
    public required GridAlignmentMode GridAlignmentMode { get; init; }
    public required CadPadSet? Cad { get; init; }
    public required string? RegularSourceLayerName { get; init; }
    public required IReadOnlySet<int> HiddenCadPadIds { get; init; }
    public required Func<CadPadSet?> BuildCadPadSetForBounds { get; init; }
}

public sealed class GridRebuildBuildResult
{
    private GridRebuildBuildResult(bool success, RegularGrid? grid, string statusText, string? canvasHint, string? dxfRegularSourceHint)
    {
        Success = success;
        Grid = grid;
        StatusText = statusText;
        CanvasHint = canvasHint;
        DxfRegularSourceHint = dxfRegularSourceHint;
    }

    public bool Success { get; }
    public RegularGrid? Grid { get; }
    public string StatusText { get; }
    public string? CanvasHint { get; }
    public string? DxfRegularSourceHint { get; }

    public static GridRebuildBuildResult Succeeded(RegularGrid grid, string statusText)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentException.ThrowIfNullOrWhiteSpace(statusText);
        return new GridRebuildBuildResult(true, grid, statusText, null, null);
    }

    public static GridRebuildBuildResult Failed(string statusText, string canvasHint, string? dxfRegularSourceHint = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(statusText);
        ArgumentException.ThrowIfNullOrWhiteSpace(canvasHint);
        return new GridRebuildBuildResult(false, null, statusText, canvasHint, dxfRegularSourceHint);
    }
}
