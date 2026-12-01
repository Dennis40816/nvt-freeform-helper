// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.RegularExpressions;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class IndexRangeTextOwnershipTests
{
    [Fact]
    public void ConsecutiveIndexRangeText_HasOneImplementation()
    {
        // Recognize this algorithm independently of method and local names. Other range rules,
        // such as displaying only the first and last value or parsing ranges, are not compactors.
        var methods = ArchitectureSource.Pattern(
            @"\b(?:public|internal|private)\s+(?:static\s+)?string\s+\w+\s*\([^;{}]*\)\s*\{" +
            @"(?<body>(?:[^{}]|\{(?<depth>)|\}(?<-depth>))*)(?(depth)(?!))\}");
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => methods.Matches(source.Code)
                .Where(method => IsRangeCompactor(source.Text, method.Groups["body"]))
                .Select(method => source.Location(method.Index)))
            .ToArray();

        var owner = Assert.Single(places);
        Assert.StartsWith("src/FreeformHelper.Application/Services/IndexRangeText.cs:", owner, StringComparison.Ordinal);
    }

    private static bool IsRangeCompactor(string text, Group body)
    {
        var source = new ArchitectureSource(string.Empty, text.Substring(body.Index, body.Length));
        if (source.Find(@"\.\s*Distinct\s*\(").Length == 0 ||
            source.Find(@"\.\s*OrderBy\s*\(").Length == 0 ||
            source.Find(@"\bstring\s*\.\s*Join\s*\(").Length == 0)
        {
            return false;
        }

        var comparisons = ArchitectureSource.Pattern(@"\b\w+\s*==\s*(?<previous>\w+)\s*\+\s*1\b");
        return comparisons.Matches(source.Code).Any(comparison => ArchitectureSource.Pattern(
            @"\{\s*\w+\s*\}-\{\s*" + Regex.Escape(comparison.Groups["previous"].Value) + @"\s*\}")
            .IsMatch(source.Text));
    }
}
