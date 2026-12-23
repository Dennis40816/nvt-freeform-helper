// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class TextExportHostGuardTests
{
    [Fact]
    public void ClipboardWrites_GoThroughTextExportHost()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"\.SetTextAsync\(")).ToArray();

        // The one place is TextExportHost.TrySetClipboardTextAsync. Other callers use that method.
        var place = Assert.Single(places);
        Assert.StartsWith("src/FreeformHelper.UI/Services/TextExportHost.cs:", place, StringComparison.Ordinal);
    }
}
