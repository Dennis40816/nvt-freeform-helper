// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class SummaryAndOrderingGuardTests
{
    [Theory]
    [InlineData(@"\.GroupBy\(static decision => decision\.DecisionSource", "DxfAssignmentSummaryBuilder.cs")]
    [InlineData(@"\bbool IsStrictlyIncreasing\(", "PadCanvasSelectionChangedEventArgs.cs")]
    public void SharedRule_HasOneCopyInTheUiProject(string pattern, string owner)
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .Where(source => source.Path.StartsWith("src/FreeformHelper.UI/", StringComparison.Ordinal))
            .SelectMany(source => source.Find(pattern)).ToArray();

        Assert.Contains($"/{owner}:", Assert.Single(places), StringComparison.Ordinal);
    }
}
