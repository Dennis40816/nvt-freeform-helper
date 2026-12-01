// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class CadBoundsSpatialIndexGuardTests
{
    // A lexical storage guard: names do not matter. CAD bucket collections belong in one file.
    private const string BucketStoragePattern =
        @"\b(?:List|IList|IReadOnlyList|IEnumerable|HashSet|ICollection|IReadOnlyCollection)\s*<\s*" +
        @"(?:(?:global::)?FreeformHelper\.Domain\.Pads\.)?CadPad\s*>\s*\??\s*(?:\[\s*\]|>)";

    [Fact]
    public void CadBucketStorageHasOneImplementationInApplication()
    {
        var files = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .Where(IsBucketImplementation)
            .SelectMany(source => source.Find(BucketStoragePattern).Select(_ => source.Path)).ToArray();
        Assert.Equal(["src/FreeformHelper.Application/Services/CadBoundsSpatialIndex.cs"], files);
    }

    private static bool IsBucketImplementation(ArchitectureSource source) =>
        source.Find(BucketStoragePattern).Length > 0 &&
        source.Find(@"\b(?:Get(?:Column|Row)|Math\s*\.\s*Floor)\s*\(").Length > 0;

    [Theory]
    [InlineData("List<CadPad>?[] renamedBuckets;", true)]
    [InlineData("Dictionary<(int, int), List<CadPad>> cells;", true)]
    [InlineData("Dictionary<int, HashSet<FreeformHelper.Domain.Pads.CadPad>> cells;", true)]
    [InlineData("IReadOnlyList<CadPad>[] cells;", true)]
    [InlineData("List<RegularPad>?[] cells;", false)]
    [InlineData("IReadOnlyList<CadPad> allPads;", false)]
    public void StorageGuardRecognizesArraysAndDictionaryBuckets(string code, bool expected)
    {
        Assert.Equal(expected, IsBucketImplementation(new ArchitectureSource("probe.cs",
            code + " double Cell(double x) => Math.Floor(x);")));
    }
}
