// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CadMatchDetailsTextTests
{
    private static readonly string[] _firstEightMatchRows =
    [
        "regId 1: 12.5%", "regId 2: 12.5%", "regId 3: 12.5%", "regId 4: 12.5%",
        "regId 5: 12.5%", "regId 6: 12.5%", "regId 7: 12.5%", "regId 8: 12.5%",
    ];

    private static readonly string[] _repeatedMatchRows =
        ["regId 9: 12.5%", "IC2/diff42 (regId 7): 12.5%", "regId 9: 12.5%"];

    private static readonly int[] _singleRegularPadId = [7];

    [Theory]
    [InlineData(8, false)]
    [InlineData(9, false)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    public void ScreensKeepTheirRowLimitsAndOrdering(int count, bool hasLinks)
    {
        using var culture = TestCulture.UseEnUs();
        var ids = Enumerable.Range(1, count).Reverse().ToList();
        var links = hasLinks
            ? ids.Select(id => new PadMatchLink(11, id, 1, 0.5, 0.125)).ToList()
            : new List<PadMatchLink>();
        var firstEight = hasLinks
            ? string.Join(Environment.NewLine, _firstEightMatchRows)
            : "Regular: regId 1, regId 2, regId 3, regId 4, regId 5, regId 6, regId 7, regId 8";
        var separator = hasLinks ? Environment.NewLine : ", ";
        var expectedInspector = firstEight + (count == 9 ? separator + "... (+1 more)" : string.Empty);
        var expectedPadInfo = firstEight + (count == 9 ? separator + (hasLinks ? "regId 9: 12.5%" : "regId 9") : string.Empty);

        var inspector = PadInspectorMatchCacheEntryBuilder.BuildCad(1, links, ids, static _ => null);
        var padInfo = CreatePadInfo(ids, links);

        Assert.Equal(expectedInspector, inspector.MatchDetailsText);
        Assert.Equal(expectedPadInfo, padInfo.MatchDetailsText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyIdsIgnoreLinksAndLookup(bool hasLinks)
    {
        PadMatchLink[] links = hasLinks ? [new(11, 7, 1, 0.5, 0.125)] : [];

        var actual = PadMatchTextFormatter.CadMatchDetailsText(
            [], links, static _ => throw new InvalidOperationException());

        Assert.Equal("Unmatched", actual);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DetailsKeepSuppliedOrderDuplicatesAndMissingIdentities(bool hasLinks)
    {
        List<int> ids = [7, 3, 7];
        PadMatchLink[] links = hasLinks
            ? [new(11, 9, 1, 0.5, 0.125), new(11, 7, 1, 0.5, 0.125), new(11, 9, 1, 0.5, 0.125)]
            : [];
        using var culture = TestCulture.UseEnUs();
        var expected = hasLinks
            ? string.Join(Environment.NewLine, _repeatedMatchRows)
            : "Regular: IC2/diff42 (regId 7), regId 3, IC2/diff42 (regId 7)";

        var actual = PadMatchTextFormatter.CadMatchDetailsText(ids, links, static id => id == 7 ? (1, 42) : null);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(false, "Regular: regId 7")]
    [InlineData(true, "regId 7: 12.5%")]
    public void MissingLookupUsesRegularIdentity(bool hasLinks, string expected)
    {
        using var culture = TestCulture.UseEnUs();
        PadMatchLink[] links = hasLinks ? [new(11, 7, 1, 0.5, 0.125)] : [];

        var actual = PadMatchTextFormatter.CadMatchDetailsText(_singleRegularPadId, links, getRegularPadIcDiff: null);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("en-US", "regId 7: 12.5%")]
    [InlineData("fr-FR", "regId 7: 12,5%")]
    public void CoverageKeepsCurrentCulture(string cultureName, string expected)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);

            var actual = PadMatchTextFormatter.CadMatchDetailsText(
                _singleRegularPadId, [new(11, 7, 1, 0.5, 0.125)], getRegularPadIcDiff: null);

            Assert.Equal(expected, actual);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    private static CadPadInfoViewModel CreatePadInfo(List<int> ids, List<PadMatchLink> links)
    {
        var pad = new CadPad(11, "CAD11", "AA", new Polygon2(
            [new Point2(0, 0), new Point2(10, 0), new Point2(10, 8), new Point2(0, 8)]));
        return new CadPadInfoViewModel(
            pads: [pad],
            getDxfIndex: static _ => null,
            getCadOutputFwDiffOverride: null,
            isDxfIndexAnchor: null,
            getCustomValue: static _ => 0,
            applyCustomValue: null,
            setCadOutputFwDiffOverride: null,
            clearCadOutputFwDiffOverride: null,
            setDxfIndexAnchor: null,
            clearDxfIndexAnchor: null,
            getMatchedRegularPadIds: _ => ids,
            getMatchedRegularLinks: _ => links);
    }
}
