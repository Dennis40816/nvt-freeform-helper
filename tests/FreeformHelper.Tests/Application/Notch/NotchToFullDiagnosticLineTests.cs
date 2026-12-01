// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;
using FreeformHelper.Application.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchToFullDiagnosticLineTests
{
    private static readonly int[] _expectedOwnerCadPadIds = [9, 3, 9];

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void TryParse_ValidRow_PreservesFieldsAndOwnerOrder(string cultureName)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            const string line =
                "prefix ic2/DIFF-7 REG42: ov=1.5, src=2, blk=0.25, reach=1, blocker=4, " +
                "owners=9|bad;3|9, ownerCnt=99, ownerShare= 9:0.5 | 3:0.5 , " +
                "boundary=y, candidate=n, tofull=y (expand_clear_path) suffix";

            Assert.True(NotchToFullDiagnosticLine.TryParse(line, out var parsed));
            Assert.Equal(2, parsed.IcIndex);
            Assert.Equal(-7, parsed.DiffIndex);
            Assert.Equal(42, parsed.RegularPadId);
            Assert.Equal(1.5, parsed.OverlapArea);
            Assert.Equal(2.0, parsed.SourceArea);
            Assert.Equal(0.25, parsed.BlockedArea);
            Assert.Equal(1.0, parsed.ReachableArea);
            Assert.Equal(4, parsed.BlockerCount);
            Assert.Equal(_expectedOwnerCadPadIds, parsed.OwnerCadPadIds);
            Assert.Equal("9:0.5 | 3:0.5", parsed.OwnerShareText);
            Assert.True(parsed.IsBoundary);
            Assert.False(parsed.IsCandidate);
            Assert.True(parsed.IsToFull);
            Assert.Equal("expand_clear_path", parsed.RuleCode);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public void TryParse_WithoutRuleOrOptionalFields_ReturnsEmptyRuleAndDefaultCandidate()
    {
        const string line =
            "IC2/diff7 reg42: ov=1.5, src=2, blk=0.25, reach=1, blocker=0, boundary=N, tofull=N";

        Assert.True(NotchToFullDiagnosticLine.TryParse(line, out var parsed));
        Assert.Empty(parsed.RuleCode);
        Assert.Empty(parsed.OwnerCadPadIds);
        Assert.Empty(parsed.OwnerShareText);
        Assert.True(parsed.IsCandidate);
        Assert.False(parsed.IsBoundary);
        Assert.False(parsed.IsToFull);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a diagnostic row")]
    [InlineData("IC2/diff7 reg42: ov=1.5, src=2, blk=0.25, reach=1, blocker=0, boundary=X, tofull=N")]
    [InlineData("IC2/diff7 reg42: ov=1.5, src=2, blk=0.25, reach=1, boundary=Y, tofull=N")]
    [InlineData("IC2/diff7 reg42: ov=1..5, src=2, blk=0.25, reach=1, blocker=0, boundary=Y, tofull=N")]
    [InlineData("IC2147483648/diff7 reg42: ov=1.5, src=2, blk=0.25, reach=1, blocker=0, boundary=Y, tofull=N")]
    public void TryParse_RejectedRow_ReturnsFalseAndDefaultRow(string line)
    {
        Assert.False(NotchToFullDiagnosticLine.TryParse(line, out var parsed));
        Assert.Equal(default(NotchToFullDiagnosticEntry), parsed);
    }
}
