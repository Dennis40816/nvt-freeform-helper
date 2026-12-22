// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class HeadlessViewHelperGuardTests
{
    [Theory]
    [InlineData(@"\bstring\?? TipText\(")]
    [InlineData(@"\bvoid CloseWindows\(")]
    public void ViewHelper_HasOneCopyInTests(string pattern)
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs", "tests")
            .SelectMany(source => source.Find(pattern)).ToArray();

        Assert.Contains("/TestInfrastructure/HeadlessViews.cs:", Assert.Single(places), StringComparison.Ordinal);
    }
}
