// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class TypedIdentityAdapterTests
{
    private static readonly string[] _linkProperties =
        ["CadPadId", "RegularPadId", "OverlapArea", "RegularCoverage", "CadCoverage"];

    private static readonly string[] _seedProperties =
        ["RegularPadIndex", "IcIndex", "BestMatchFwDiffIndex", "RegularCoverage", "CadCoverage", "HasMatch"];

    [Fact]
    public void TypedRecords_KeepTheJsonPropertyOrderAndDiagnosticText()
    {
        var link = new PadMatchLink(19, 31, 2, 0.5, 0.25);
        var seed = new CadBestMatchSeed(19, 23, 31, 0.5, 0.25);

        Assert.Equal(_linkProperties, PropertyNames(link));
        Assert.Equal(_seedProperties, PropertyNames(seed));
        Assert.Equal(
            $"PadMatchLink {{ CadPadId = 19, RegularPadId = 31, OverlapArea = {2d}, "
            + $"RegularCoverage = {0.5}, CadCoverage = {0.25} }}",
            link.ToString());
        Assert.Equal(
            $"CadBestMatchSeed {{ RegularPadIndex = 19, IcIndex = 23, BestMatchFwDiffIndex = 31, "
            + $"RegularCoverage = {0.5}, CadCoverage = {0.25}, HasMatch = True }}",
            seed.ToString());
    }

    private static string[] PropertyNames<T>(T value)
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(value));
        return [.. json.RootElement.EnumerateObject().Select(static property => property.Name)];
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(0)]
    [InlineData(int.MaxValue)]
    public void NumericLinkAdapters_PreserveIdentityReplacementDeconstructionAndJson(int value)
    {
        var original = new PadMatchLink(19, 31, 2, 0.5, 0.25);
        var link = original with { CadPadId = value, RegularPadId = value };
        Assert.Equal(new CadPadId(value), link.CadIdentity);
        Assert.Equal(new RegularPadId(value), link.RegularIdentity);
        var (cadId, regularId, area, regularCoverage, cadCoverage) = link;
        Assert.Equal((value, value, 2d, 0.5, 0.25), (cadId, regularId, area, regularCoverage, cadCoverage));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(link));
        Assert.Equal(5, json.RootElement.EnumerateObject().Count());
        Assert.Equal(value, json.RootElement.GetProperty("CadPadId").GetInt32());
        Assert.Equal(value, json.RootElement.GetProperty("RegularPadId").GetInt32());
        Assert.Equal(link, JsonSerializer.Deserialize<PadMatchLink>(json.RootElement.GetRawText()));
        Assert.Equal(19, original.CadPadId);
        Assert.Equal(31, original.RegularPadId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(int.MinValue)]
    [InlineData(0)]
    [InlineData(int.MaxValue)]
    public void NumericSeedAdapters_PreserveNullableIdentityReplacementAndJson(int? value)
    {
        var original = new CadBestMatchSeed(19, 23, 31, 0.5, 0.25);
        var seed = original with { RegularPadIndex = value, IcIndex = value, BestMatchFwDiffIndex = value };
        Assert.Equal(value, seed.RegularIdentity?.Value);
        Assert.Equal(value, seed.IcIdentity?.Value);
        Assert.Equal(value, seed.DiffIdentity?.Value);
        Assert.Equal(value.HasValue, seed.HasMatch);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(seed));
        Assert.Equal(6, json.RootElement.EnumerateObject().Count());
        Assert.Equal(JsonSerializer.SerializeToElement(value), json.RootElement.GetProperty("RegularPadIndex"), JsonElement.DeepEquals);
        Assert.Equal(JsonSerializer.SerializeToElement(value), json.RootElement.GetProperty("IcIndex"), JsonElement.DeepEquals);
        Assert.Equal(JsonSerializer.SerializeToElement(value), json.RootElement.GetProperty("BestMatchFwDiffIndex"), JsonElement.DeepEquals);
        Assert.Equal(seed, JsonSerializer.Deserialize<CadBestMatchSeed>(json.RootElement.GetRawText()));
        Assert.Equal(new CadBestMatchSeed(19, 23, 31, 0.5, 0.25), original);
    }
}
