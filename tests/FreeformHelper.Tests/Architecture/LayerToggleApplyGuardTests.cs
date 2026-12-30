using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class LayerToggleApplyGuardTests
{
    [Fact]
    public void LayerVisibilityCommands_RecordUndoThroughOneApplyMethod()
    {
        Assert.Single(ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"PushUndo\s*\(\s*\(\)\s*=>\s*RestoreLayerSelectionSnapshot")));
    }
}
