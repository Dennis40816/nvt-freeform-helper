using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class LayerToggleApplyGuardTests
{
    [Fact]
    public void LayerVisibilityCommands_RecordUndoThroughOneApplyMethod()
    {
        var pushes = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"PushUndo\s*\(\s*\(\)\s*=>\s*RestoreLayerSelectionSnapshot"))
            .ToArray();

        // One for the shared apply method and one for the single checkbox event.
        Assert.True(pushes.Length <= 2, string.Join(Environment.NewLine, pushes));
    }
}
