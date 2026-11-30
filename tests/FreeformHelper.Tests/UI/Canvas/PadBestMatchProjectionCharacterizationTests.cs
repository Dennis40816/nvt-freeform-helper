using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

// Pins CURRENT behavior: seed and hover projections have distinct selection rules.
[Collection("HeadlessUiSerial")]
public sealed class PadBestMatchProjectionCharacterizationTests
{
    [AvaloniaFact]
    public void ThreeLinks_SeedKeepsSuppliedOrderWhileCadHoverUsesCadCoverageThenArea()
    {
        var regularPads = new[] { CreateRegular(11), CreateRegular(22), CreateRegular(33) };
        // Synthetic evidence is already ordered by regular coverage; no matcher or shared policy is invoked.
        var links = new[]
        {
            new PadMatchLink(101, 11, 9d, RegularCoverage: 0.9d, CadCoverage: 0.2d),
            new PadMatchLink(101, 22, 7d, 0.8d, 0.8d),
            new PadMatchLink(101, 33, 8d, RegularCoverage: 0.7d, CadCoverage: 0.8d),
        };
        var canvas = new PadCanvas { RegularPads = regularPads, PadMatchLinks = links };

        Assert.Equal(new CadBestMatchSeed(11, 0, 1011, 0.9d, 0.2d), BuildSeed(regularPads, links));
        Assert.Same(regularPads[2], PadCanvasPrivateAccess.ResolveBestRegularByCad(canvas, 101));
    }

    [AvaloniaTheory]
    [InlineData(0.8d - 0.9e-12, 9d, 22)] // Within 1e-12, larger area wins despite lower coverage.
    [InlineData(0.8d - 1.1e-12, 9d, 11)] // Outside 1e-12, larger area cannot beat higher coverage.
    [InlineData(0.8d + 0.5e-12, 7d, 22)] // Strictly higher coverage wins even with smaller area.
    public void CadHover_NearEqualCoverageUsesCurrentToleranceAndStrictGreaterRule(
        double laterCadCoverage, double laterOverlapArea, int expectedRegularPadId)
    {
        var regularPads = new[] { CreateRegular(11), CreateRegular(22) };
        var links = new[]
        {
            new PadMatchLink(101, 11, 8d, RegularCoverage: 0.8d, CadCoverage: 0.8d),
            new PadMatchLink(101, 22, laterOverlapArea, RegularCoverage: 0.8d, CadCoverage: laterCadCoverage),
        };
        var canvas = new PadCanvas { RegularPads = regularPads, PadMatchLinks = links };

        Assert.Same(regularPads.Single(pad => pad.RegularPadId == expectedRegularPadId), PadCanvasPrivateAccess.ResolveBestRegularByCad(canvas, 101));
    }

    [AvaloniaFact]
    public void CompletelyTiedLinks_SeedAndCadHoverKeepFirstInEitherInputOrder()
    {
        var regularPads = new[] { CreateRegular(11), CreateRegular(33) };
        foreach (var ids in new[] { new[] { 33, 11 }, new[] { 11, 33 } })
        {
            var links = ids.Select(id => new PadMatchLink(101, id, 8d, 0.8d, 0.8d)).ToArray();
            var canvas = new PadCanvas { RegularPads = regularPads, PadMatchLinks = links };

            Assert.Equal(new CadBestMatchSeed(ids[0], 0, ids[0] + 1000, 0.8d, 0.8d), BuildSeed(regularPads, links));
            Assert.Same(regularPads.Single(pad => pad.RegularPadId == ids[0]), PadCanvasPrivateAccess.ResolveBestRegularByCad(canvas, 101));
        }
    }

    [AvaloniaFact]
    public void ActiveMask_OnlyFiltersSeedWhileCadHoverKeepsBestAvailablePad()
    {
        var regularPads = new[] { CreateRegular(11), CreateRegular(22) };
        var links = new[]
        {
            new PadMatchLink(101, 11, 9d, 0.9d, 0.9d),
            new PadMatchLink(101, 22, 8d, 0.8d, 0.8d),
        };
        var canvas = new PadCanvas { RegularPads = regularPads, PadMatchLinks = links };

        Assert.Equal(new CadBestMatchSeed(11, 0, 1011, 0.9d, 0.9d), BuildSeed(regularPads, links));
        Assert.Same(regularPads[0], PadCanvasPrivateAccess.ResolveBestRegularByCad(canvas, 101));

        // The seed accepts a separate active mask; hover only receives the available pads and links.
        Assert.Equal(
            new CadBestMatchSeed(22, 0, 1022, 0.8d, 0.8d),
            BuildSeed(regularPads, links, activeRegularPadIds: new HashSet<int> { 22 }));

        Assert.Equal(CadBestMatchSeed.Empty, BuildSeed(regularPads, links, activeRegularPadIds: new HashSet<int>()));
    }

    [AvaloniaFact]
    public void MissingBestRegular_SeedFallsBackWhileCadHoverReturnsNull()
    {
        var regularPads = new[] { CreateRegular(22) };
        var links = new[]
        {
            new PadMatchLink(101, 11, 9d, 0.9d, 0.9d),
            new PadMatchLink(101, 22, 8d, 0.8d, 0.8d),
        };
        var canvas = new PadCanvas { RegularPads = regularPads, PadMatchLinks = links };

        Assert.Equal(new CadBestMatchSeed(22, 0, 1022, 0.8d, 0.8d), BuildSeed(regularPads, links));
        Assert.Null(PadCanvasPrivateAccess.ResolveBestRegularByCad(canvas, 101));
    }

    [AvaloniaFact]
    public void CrossIc_OnlyFiltersSeedWhenCadIcIsKnown()
    {
        var regularPads = new[] { CreateRegular(11, icIndex: 1), CreateRegular(22) };
        var links = new[]
        {
            new PadMatchLink(101, 11, 9d, 0.9d, 0.9d),
            new PadMatchLink(101, 22, 8d, 0.8d, 0.8d),
        };
        var canvas = new PadCanvas { RegularPads = regularPads, PadMatchLinks = links };

        Assert.Equal(new CadBestMatchSeed(22, 0, 1022, 0.8d, 0.8d), BuildSeed(regularPads, links));
        Assert.Same(regularPads[0], PadCanvasPrivateAccess.ResolveBestRegularByCad(canvas, 101));

        Assert.Equal(
            new CadBestMatchSeed(11, 1, 1011, 0.9d, 0.9d),
            BuildSeed(regularPads, links, cadIcIndexByCadId: new Dictionary<int, int>()));
    }

    [AvaloniaFact]
    public void ReverseHover_UsesRegularCoverageThenAreaWithoutRequiringCadPads()
    {
        var links = new[]
        {
            new PadMatchLink(301, 11, 9d, RegularCoverage: 0.2d, CadCoverage: 0.9d),
            new PadMatchLink(201, 11, 7d, 0.8d, 0.8d),
            new PadMatchLink(101, 11, 8d, RegularCoverage: 0.8d, CadCoverage: 0.7d),
        };
        var canvas = new PadCanvas { RegularPads = new[] { CreateRegular(11) }, PadMatchLinks = links };

        Assert.Equal(101, PadCanvasPrivateAccess.ResolveBestCadIdByRegular(canvas, 11));
    }

    [AvaloniaTheory]
    [InlineData(0.8d - 0.9e-12, 9d, 101)] // Within 1e-12, larger area wins despite lower coverage.
    [InlineData(0.8d - 1.1e-12, 9d, 301)] // Outside 1e-12, larger area cannot beat higher coverage.
    [InlineData(0.8d + 0.5e-12, 7d, 101)] // Strictly higher coverage wins even with smaller area.
    public void ReverseHover_NearEqualCoverageUsesCurrentToleranceAndStrictGreaterRule(
        double laterRegularCoverage, double laterOverlapArea, int expectedCadPadId)
    {
        var links = new[]
        {
            new PadMatchLink(301, 11, 8d, RegularCoverage: 0.8d, CadCoverage: 0.8d),
            new PadMatchLink(101, 11, laterOverlapArea, RegularCoverage: laterRegularCoverage, CadCoverage: 0.8d),
        };
        var canvas = new PadCanvas { RegularPads = new[] { CreateRegular(11) }, PadMatchLinks = links };

        Assert.Equal(expectedCadPadId, PadCanvasPrivateAccess.ResolveBestCadIdByRegular(canvas, 11));
    }

    [AvaloniaFact]
    public void ReverseHover_CompletelyTiedLinksKeepFirstInEitherInputOrder()
    {
        foreach (var ids in new[] { new[] { 301, 101 }, new[] { 101, 301 } })
        {
            var links = ids.Select(id => new PadMatchLink(id, 11, 8d, 0.8d, 0.8d)).ToArray();
            var canvas = new PadCanvas { RegularPads = new[] { CreateRegular(11) }, PadMatchLinks = links };

            Assert.Equal(ids[0], PadCanvasPrivateAccess.ResolveBestCadIdByRegular(canvas, 11));
        }
    }

    [AvaloniaFact]
    public void NoLinks_SeedAndBothHoverDirectionsHaveNoMatch()
    {
        var regularPads = new[] { CreateRegular(11) };
        var links = Array.Empty<PadMatchLink>();
        var canvas = new PadCanvas { RegularPads = regularPads, PadMatchLinks = links };

        Assert.Equal(CadBestMatchSeed.Empty, BuildSeed(regularPads, links));
        Assert.Null(PadCanvasPrivateAccess.ResolveBestRegularByCad(canvas, 101));
        Assert.Null(PadCanvasPrivateAccess.ResolveBestCadIdByRegular(canvas, 11));
    }

    [AvaloniaFact]
    public void RegularHover_PrefersStoredZeroIdentityThenUsesLinksAfterClear()
    {
        var regular = CreateRegular(37);
        regular.ReplaceMatch(0, 0.3);
        var canvas = new PadCanvas
        {
            RegularPads = new[] { regular },
            PadMatchLinks = new[] { new PadMatchLink(900, 37, 1, 1, 1) },
        };
        PadCanvasPrivateAccess.HoverDebugVisible(canvas) = true;
        PadCanvasPrivateAccess.HoverDebugHit(canvas) = new PadCanvas.HitResult(PadCanvas.HitKind.Regular, 37);
        Assert.Equal("REG 37 | CAD 0 | Diff 1037", PadCanvasPrivateAccess.BuildHoverDebugSnapshot(canvas)?.Text);
        regular.ClearMatch();
        Assert.Equal("REG 37 | CAD 900 | Diff 1037", PadCanvasPrivateAccess.BuildHoverDebugSnapshot(canvas)?.Text);
    }

    private static CadBestMatchSeed BuildSeed(
        IReadOnlyList<RegularPad> regularPads,
        IReadOnlyList<PadMatchLink> links,
        IReadOnlySet<int>? activeRegularPadIds = null,
        IReadOnlyDictionary<int, int>? cadIcIndexByCadId = null)
    {
        var cad = new CadPad(101, "CAD101", "L1", CreateRect());
        return CadBestMatchSeedService.BuildSeedDetailsByCadId(
            new[] { cad },
            new Dictionary<int, IReadOnlyList<PadMatchLink>> { [101] = links },
            regularPads.ToDictionary(pad => pad.RegularPadId),
            cadIcIndexByCadId ?? new Dictionary<int, int> { [101] = 0 },
            activeRegularPadIds)[101];
    }

    private static RegularPad CreateRegular(int id, int icIndex = 0)
    {
        return new RegularPad(row: 0, col: 0, index: id, polygon: CreateRect())
        {
            DiffIndex = id + 1000,
            IcIndex = icIndex,
        };
    }

    private static Polygon2 CreateRect()
    {
        return new Polygon2(new[]
        {
            new Point2(0, 0),
            new Point2(1, 0),
            new Point2(1, 1),
            new Point2(0, 1),
        });
    }
}
