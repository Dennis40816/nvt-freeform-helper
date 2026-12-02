// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class GridRebuildSourceCharacterizationTests
{
    private static readonly int[] _expectedDiffIndexes = [0, 1, 2, 3];
    private static readonly int[] _manualPerIcColumns = [4, 2];

    [Theory]
    [InlineData(false, null, "DXF not loaded; unable to use DXF layer regular source.",
        "Load DXF first.\nThen select a regular source layer.")]
    [InlineData(true, null, "Select a regular source layer.", "Select a DXF layer for regular source.")]
    [InlineData(true, " ", "Select a regular source layer.", "Select a DXF layer for regular source.")]
    public void MissingDxfSourceInputsFailBeforeGridValidation(bool hasCad, string? layer, string status, string hint)
    {
        var settings = CreateSettings();
        settings.XChannels = 0;
        var cad = hasCad ? CreateCad() : null;
        var request = CreateRequest(settings, cad, RegularSourceMode.FromDxfLayer,
            GridAlignmentMode.FromCadBounds, layer);

        var result = GridRebuildOrchestrator.Build(request);

        Assert.False(result.Success);
        Assert.Null(result.Grid);
        Assert.Equal(status, result.StatusText);
        Assert.Equal(hint, result.CanvasHint);
        Assert.Null(result.DxfRegularSourceHint);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DxfLayerWithoutVisibleSourcePadsFailsBeforeGridValidation(bool hideSource)
    {
        var settings = CreateSettings();
        settings.XChannels = 0;
        var cad = CreateCad();
        var request = CreateRequest(settings, cad, RegularSourceMode.FromDxfLayer,
            layer: hideSource ? "regular" : "missing", hiddenIds: hideSource ? new HashSet<int> { 10 } : new HashSet<int>());

        var result = GridRebuildOrchestrator.Build(request);

        Assert.False(result.Success);
        Assert.Null(result.Grid);
        Assert.Equal("Selected regular source layer has no visible pads.", result.StatusText);
        Assert.Equal("Selected regular layer has no pads.", result.CanvasHint);
        Assert.Null(result.DxfRegularSourceHint);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GeneratedPanelGridUsesChannelCountAndRestoresOverridesByPadIndex(bool restoreOverrides)
    {
        var settings = CreateSettings();
        var cad = CreateCad();
        var project = new ProjectFile
        {
            FreeformOverrides = restoreOverrides
                ? new Dictionary<int, FreeformType> { [0] = FreeformType.None, [1] = FreeformType.YWay, [99] = FreeformType.XWay }
                : new Dictionary<int, FreeformType>(),
        };
        var request = CreateRequest(settings, cad, project: project);

        var result = GridRebuildOrchestrator.Build(request);

        Assert.True(result.Success);
        Assert.Equal("Ready.", result.StatusText);
        Assert.Null(result.CanvasHint);
        Assert.Null(result.DxfRegularSourceHint);
        var grid = Assert.IsType<RegularGrid>(result.Grid);
        Assert.Equal(4, grid.Pads.Count);
        Assert.Equal(3, grid.Bounds.MinX);
        Assert.Equal(5, grid.Bounds.MinY);
        Assert.Equal(12, grid.Bounds.Width);
        Assert.Equal(8, grid.Bounds.Height);
        Assert.NotSame(cad.Pads[0].Polygon, grid.Pads[0].Polygon);
        Assert.Equal(_expectedDiffIndexes, grid.Pads.Select(pad => pad.DiffIndex).Order());
        Assert.Equal(FreeformType.None, grid.Pads[0].Freeform);
        Assert.Equal(restoreOverrides ? FreeformType.YWay : FreeformType.None, grid.Pads[1].Freeform);
        Assert.Equal(FreeformType.None, grid.Pads[2].Freeform);
        Assert.Equal(FreeformType.None, grid.Pads[3].Freeform);
        Assert.Equal(restoreOverrides ? 3 : 0, project.FreeformOverrides.Count);
    }

    [Fact]
    public void GeneratedCadGridResolvesBoundsOnceBeforeReadingSettings()
    {
        var settings = CreateSettings();
        var boundsCad = new CadPadSet([TestGeometryFactory.CreateCadPad(20, "bounds", 20, 30, 32, 38)]);
        var calls = 0;
        var request = CreateRequest(settings, CreateCad(), alignment: GridAlignmentMode.FromCadBounds,
            hiddenIds: new HashSet<int> { 20 }, bounds: () =>
            {
                calls++;
                settings.XChannels = 3;
                return boundsCad;
            });

        var result = GridRebuildOrchestrator.Build(request);

        Assert.Equal(1, calls);
        Assert.True(result.Success);
        Assert.Equal("Ready.", result.StatusText);
        var grid = Assert.IsType<RegularGrid>(result.Grid);
        Assert.Equal(6, grid.Pads.Count);
        Assert.Equal(boundsCad.Bounds, grid.Bounds);
        Assert.NotSame(boundsCad.Pads[0].Polygon, grid.Pads[0].Polygon);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingBoundsFallsBackToPanelBiasUnlikeDirectGridBuild(bool hasFullCad)
    {
        var settings = CreateSettings();
        var calls = 0;
        var request = CreateRequest(settings, hasFullCad ? CreateCad() : null,
            alignment: GridAlignmentMode.FromCadBounds, bounds: () =>
            {
                calls++;
                return null;
            });

        var result = GridRebuildOrchestrator.Build(request);
        var directGrid = GridBuildService.Build(null, settings, GridAlignmentMode.FromCadBounds);

        Assert.Equal(1, calls);
        Assert.True(result.Success);
        Assert.Equal("Ready (DXF not loaded; using panel AA alignment).", result.StatusText);
        Assert.Null(result.CanvasHint);
        Assert.Null(result.DxfRegularSourceHint);
        var grid = Assert.IsType<RegularGrid>(result.Grid);
        Assert.Equal(4, grid.Pads.Count);
        Assert.Equal(3, grid.Bounds.MinX);
        Assert.Equal(5, grid.Bounds.MinY);
        Assert.Equal(0, directGrid.Bounds.MinX);
        Assert.Equal(0, directGrid.Bounds.MinY);
        Assert.Equal(GridAlignmentMode.FromCadBounds, settings.AlignmentMode);
    }

    [Fact]
    public void EmptyBoundsFailsBeforeGridValidationInsteadOfFallingBack()
    {
        var settings = CreateSettings();
        settings.XChannels = 0;
        var request = CreateRequest(settings, CreateCad(), alignment: GridAlignmentMode.FromCadBounds,
            bounds: static () => new CadPadSet(Array.Empty<CadPad>()));

        var result = GridRebuildOrchestrator.Build(request);

        Assert.False(result.Success);
        Assert.Null(result.Grid);
        Assert.Equal("No visible DXF pads (all layers off).", result.StatusText);
        Assert.Equal("No visible DXF pads.\nTurn on a layer.", result.CanvasHint);
        Assert.Null(result.DxfRegularSourceHint);
    }

    [Theory]
    [InlineData(0, 12, "XChannels/YChannels must be positive.")]
    [InlineData(2, -1, "Active area must be non-negative.")]
    [InlineData(2, 0, "Active area size must be > 0 to build grid without CAD.")]
    public void GeneratedGridPropagatesValidationExceptions(int columns, double width, string message)
    {
        var settings = CreateSettings();
        settings.XChannels = columns;
        settings.ActiveAreaWidth = width;
        var request = CreateRequest(settings);

        var exception = Assert.Throws<InvalidOperationException>(() => GridRebuildOrchestrator.Build(request));

        Assert.Equal(message, exception.Message);
    }

    [Fact]
    public void BoundsCallbackFailurePropagatesBeforeGridValidation()
    {
        var settings = CreateSettings();
        settings.XChannels = 0;
        var failure = new InvalidOperationException("Bounds lookup failed.");
        var request = CreateRequest(settings, alignment: GridAlignmentMode.FromCadBounds, bounds: () => throw failure);

        var exception = Assert.Throws<InvalidOperationException>(() => GridRebuildOrchestrator.Build(request));

        Assert.Same(failure, exception);
    }

    [Theory]
    [InlineData(0, 0, 0, 1, "Regular layer pads=0, current X*Y=0*0=0. Closest exact pair: X=1, Y=1.")]
    [InlineData(-1, 2, 0, 2, "Regular layer pads=-1, current X*Y=2*0=0. Closest exact pair: X=2, Y=1. " +
        "With Cascade=2, suggested per-IC X: 1/1.")]
    [InlineData(7, 3, 2, 1, "Regular layer pads=7, current X*Y=3*2=6. Closest exact pair: X=7, Y=1.")]
    [InlineData(6, 2, 0, 1, "Regular layer pads=6, current X*Y=2*0=0. Keep X=2 -> set Y=3. Closest exact pair: X=2, Y=3.")]
    public void SourceHintsKeepFallbackAndExactFactorChoices(int count, int x, int y, int cascade, string expected)
    {
        using var culture = TestCulture.UseEnUs();

        var hint = GridRebuildOrchestrator.BuildDxfRegularSourceMismatchHint(count, x, y, cascade);

        Assert.Equal(expected, hint);
    }

    [Fact]
    public void SourceHintUsesEvenColumnsWhileActualAllocationKeepsManualColumns()
    {
        using var culture = TestCulture.UseEnUs();
        var settings = new GridSettings { XChannels = 6, YChannels = 1, CascadeNum = 2, PerIcXChannels = new(_manualPerIcColumns) };

        var hint = GridRebuildOrchestrator.BuildDxfRegularSourceMismatchHint(6, 6, 1, 2);
        var columns = GridIcChannelAllocationService.ResolvePerIcColumns(settings);

        Assert.Equal(_manualPerIcColumns, columns);
        Assert.Equal("Regular layer pads=6, current X*Y=6*1=6. Keep Y=1 -> set X=6. Keep X=6 -> set Y=1. " +
            "With Cascade=2, suggested per-IC X: 3/3.", hint);
    }

    private static GridSettings CreateSettings() => new()
    {
        XChannels = 2,
        YChannels = 2,
        ActiveAreaWidth = 12,
        ActiveAreaHeight = 8,
        PanelBiasX = 3,
        PanelBiasY = 5,
        AlignmentMode = GridAlignmentMode.FromCadBounds,
    };

    private static CadPadSet CreateCad() => new([TestGeometryFactory.CreateCadPad(10, "regular", 40, 50, 42, 52)]);

    private static GridRebuildBuildRequest CreateRequest(
        GridSettings settings,
        CadPadSet? cad = null,
        RegularSourceMode source = RegularSourceMode.GeneratedGrid,
        GridAlignmentMode alignment = GridAlignmentMode.FromPanelAa,
        string? layer = "regular",
        IReadOnlySet<int>? hiddenIds = null,
        Func<CadPadSet?>? bounds = null,
        ProjectFile? project = null) => new()
        {
            ProjectFile = project ?? new ProjectFile(),
            Settings = settings,
            RegularSourceMode = source,
            GridAlignmentMode = alignment,
            Cad = cad,
            RegularSourceLayerName = layer,
            HiddenCadPadIds = hiddenIds ?? new HashSet<int>(),
            BuildCadPadSetForBounds = bounds ?? (static () => throw new InvalidOperationException("Bounds must not be requested.")),
        };
}
