using System.Xml.Linq;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class InspectorLineTemplateGuardTests
{
    [Fact]
    public void DirectionMarkedRowsWithTheSameSpacingAreWrittenOnce()
    {
        XNamespace ui = "https://github.com/avaloniaui";
        var rows = ArchitectureSource.Read(TestPaths.RepoRoot, ".axaml")
            .SelectMany(source => ArchitectureBaseline.XamlRoot(source).DescendantsAndSelf(ui + "Grid"))
            .Where(row => row.Elements(ui + "StackPanel")
                .Any(static panel => (string?)panel.Attribute("IsVisible") == "{Binding HasFreeformDirectionMarker}"))
            .ToArray();

        Assert.NotEmpty(rows);
        // The raw trace row owns a different top margin; only rows with the same spacing are one concept.
        Assert.All(rows.GroupBy(static row => (string?)row.Attribute("Margin")),
            static group => Assert.Single(group));
    }
}
