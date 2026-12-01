using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CoordinatePlannerActiveAreaResolverTests
{
    private static readonly string[] _preferredLayerNames = ["AA.drawing", "SIG.top"];
    private static readonly string[] _fallbackLayerNames = ["sig.top", "AA.drawing"];
    private static readonly string[] _sessionLayerNames = ["AA.drawing", "SIG"];

    [Fact]
    public void ResolvePreferredLayerName_WhenPreferredExists_ReturnsCanonicalLayerName()
    {
        var resolved = CoordinatePlannerActiveAreaResolver.ResolvePreferredLayerName(_preferredLayerNames, "sig.TOP");

        Assert.Equal("SIG.top", resolved);
    }

    [Fact]
    public void ResolvePreferredLayerName_WhenPreferredMissing_FallsBackToAaDrawing()
    {
        var resolved = CoordinatePlannerActiveAreaResolver.ResolvePreferredLayerName(_fallbackLayerNames, "unknown");

        Assert.Equal("AA.drawing", resolved);
    }

    [Fact]
    public void Resolve_WhenLayerRequestedWithoutPads_ReturnsNoCadPadsFallback()
    {
        var session = new CoordinatePlannerWorkspaceSession(
            TestGeometryFactory.CreateRegularGrid(1, 1, cellWidth: 10d, cellHeight: 5d),
            new[] { TestGeometryFactory.CreateCadPad(1, "SIG", 10d, 20d, 30d, 40d) },
            _sessionLayerNames,
            SourceRevision: 0,
            DefaultMachineWidth: 100d,
            DefaultMachineHeight: 50d,
            DefaultPixelWidth: 1000,
            DefaultPixelHeight: 500);

        var resolution = CoordinatePlannerActiveAreaAdapter.Resolve(session, "AA.drawing");

        Assert.Equal(CoordinatePlannerActiveAreaSourceKind.LayerBoundsFallbackNoCadPads, resolution.SourceKind);
        Assert.Equal(session.Grid.Bounds, resolution.Bounds);
        Assert.Equal("AA.drawing", resolution.RequestedLayerName);
        Assert.Equal("AA.drawing", resolution.ResolvedLayerName);
    }

    [Theory]
    [InlineData(" sig.TOP ", "sig.top")]
    [InlineData(null, "aa.DRAWING")]
    [InlineData(" \t ", "aa.DRAWING")]
    [InlineData("missing", "aa.DRAWING")]
    public void ResolvePreferredLayerNamePreservesTrimCaseAndFirstMatchOrder(string? preferred, string expected)
    {
        string[] layers = ["sig.top", "aa.DRAWING", "AA.drawing", "SIG.TOP"];

        Assert.Equal(expected, CoordinatePlannerActiveAreaResolver.ResolvePreferredLayerName(layers, preferred));
    }

    [Fact]
    public void ResolvePreferredLayerNameWithoutPreferredOrDefaultDoesNotPickAnotherLayer()
    {
        string[] layers = ["SIG", "AA"];

        Assert.Null(CoordinatePlannerActiveAreaResolver.ResolvePreferredLayerName(layers, "missing"));
        Assert.Null(CoordinatePlannerActiveAreaResolver.ResolvePreferredLayerName([], "SIG"));
    }

    [Fact]
    public void ResolverNullArgumentsPreserveExceptionTypesAndParameterNames()
    {
        Assert.Throws<ArgumentNullException>("session", () => CoordinatePlannerActiveAreaAdapter.Resolve(null!, "AA"));
        Assert.Throws<ArgumentNullException>("layerNames", () => CoordinatePlannerActiveAreaResolver.ResolvePreferredLayerName(null!, "AA"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    public void ResolveWithoutLayerUsesGridBounds(string? requested)
    {
        var session = CreateSession();

        var resolution = CoordinatePlannerActiveAreaAdapter.Resolve(session, requested);

        Assert.Equal(new CoordinatePlannerActiveAreaResolution(
            session.Grid.Bounds, CoordinatePlannerActiveAreaSourceKind.RegularGridBounds,
            "AA outline: regular grid bounds", null, null), resolution);
    }

    [Fact]
    public void ResolveUnionsOnlyExactCasePadsEvenWhenLayerIsNotVisible()
    {
        CadPad[] pads =
        [
            TestGeometryFactory.CreateCadPad(1, "AA.drawing", 10d, 20d, 30d, 40d),
            TestGeometryFactory.CreateCadPad(2, "AA.drawing", -2d, -3d, 4d, 5d),
            TestGeometryFactory.CreateCadPad(3, "aa.drawing", -100d, -100d, 100d, 100d),
        ];
        var session = CreateSession() with { CadPads = pads, VisibleLayerNames = [] };

        var resolution = CoordinatePlannerActiveAreaAdapter.Resolve(session, " AA.drawing ");

        Assert.Equal(new CoordinatePlannerActiveAreaResolution(
            new Rect2(-2d, -3d, 30d, 40d), CoordinatePlannerActiveAreaSourceKind.LayerBounds,
            "AA outline: layer AA.drawing", "AA.drawing", "AA.drawing"), resolution);
    }

    [Fact]
    public void ResolveCaseMismatchUsesFirstVisibleLayerWithoutUsingItsPads()
    {
        var session = CreateSession() with { VisibleLayerNames = ["aa.DRAWING", "AA.drawing"] };

        var resolution = CoordinatePlannerActiveAreaAdapter.Resolve(session, " aa.drawing ");

        Assert.Equal(new CoordinatePlannerActiveAreaResolution(
            session.Grid.Bounds, CoordinatePlannerActiveAreaSourceKind.LayerBoundsFallbackNoCadPads,
            "AA outline: regular grid bounds (selected layer aa.drawing has no CAD pads)",
            "aa.drawing", "aa.DRAWING"), resolution);
    }

    [Fact]
    public void ResolveMissingLayerUsesGridWithoutSelectingDefaultLayer()
    {
        var session = CreateSession();

        var resolution = CoordinatePlannerActiveAreaAdapter.Resolve(session, " missing ");

        Assert.Equal(new CoordinatePlannerActiveAreaResolution(
            session.Grid.Bounds, CoordinatePlannerActiveAreaSourceKind.LayerBoundsFallbackLayerMissing,
            "AA outline: regular grid bounds (selected layer missing not found)", "missing", null), resolution);
    }

    private static CoordinatePlannerWorkspaceSession CreateSession() => new(
        TestGeometryFactory.CreateRegularGrid(1, 1, cellWidth: 10d, cellHeight: 5d),
        [TestGeometryFactory.CreateCadPad(1, "AA.drawing", 10d, 20d, 30d, 40d)],
        _sessionLayerNames, 0, 100d, 50d, 1000, 500);
}
