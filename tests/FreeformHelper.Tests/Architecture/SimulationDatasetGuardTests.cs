using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class SimulationDatasetGuardTests
{
    [Fact]
    public void GeneratedSourcesShareOneSingleFrameDataset()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"SourceFrameIndex:\s*0\b"))
            .ToArray();

        var place = Assert.Single(places);
        Assert.StartsWith("src/FreeformHelper.Application/Services/SimulationDatasetBuilder.cs:", place, StringComparison.Ordinal);
    }
}
