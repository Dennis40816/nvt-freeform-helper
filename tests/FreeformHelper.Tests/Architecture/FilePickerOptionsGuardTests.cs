using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class FilePickerOptionsGuardTests
{
    [Fact]
    public void PickerFileTypeListsAreBuiltOnlyByTheFactory()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"\bFileType(Filter|Choices)\s*="))
            .ToList();

        Assert.All(places, place => Assert.StartsWith(
            "src/FreeformHelper.UI/Services/FilePickerOptionFactory.cs:", place, StringComparison.Ordinal));
        Assert.InRange(places.Count, 1, 3);
    }

    [Fact]
    public void PickerOptionsAreNotCreatedOutsideTheFactory()
    {
        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"\bnew\s+FilePicker(Open|Save)Options\b"))
            .ToList();

        Assert.NotEmpty(places);
        Assert.All(places, place => Assert.StartsWith(
            "src/FreeformHelper.UI/Services/FilePickerOptionFactory.cs:", place, StringComparison.Ordinal));
    }
}
