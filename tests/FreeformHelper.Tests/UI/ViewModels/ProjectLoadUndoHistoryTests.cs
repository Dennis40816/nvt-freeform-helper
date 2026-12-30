using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ProjectLoadUndoHistoryTests
{
    [AvaloniaFact]
    public async Task LoadingAnotherProject_DropsTheUndoHistoryOfThePreviousProjectAsync()
    {
        using var files = new LoadingModeTestScope();
        await files.SaveAsync(static _ => { });
        var projectPath = files.PathFor("project.json");
        var vm = files.CreateViewModel();
        Assert.True((await vm.LoadProjectFromPathAsync(projectPath)).IsLoaded);
        var saved = vm.EnableV22;
        vm.EnableV22 = !saved;
        Assert.True(vm.CanUndo);

        // A load that is rejected leaves the project and its history in place.
        Assert.False((await vm.LoadProjectFromPathAsync(files.PathFor("missing.json"))).IsLoaded);
        Assert.True(vm.CanUndo);

        Assert.True((await vm.LoadProjectFromPathAsync(projectPath)).IsLoaded);

        Assert.False(vm.CanUndo);
        var loaded = vm.EnableV22;
        vm.Undo();
        Assert.Equal(loaded, vm.EnableV22);
    }
}
