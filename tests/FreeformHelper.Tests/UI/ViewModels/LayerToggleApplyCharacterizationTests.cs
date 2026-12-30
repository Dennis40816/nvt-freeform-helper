using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;
using static FreeformHelper.Tests.SuppressedWorkspaceBehaviorTests;
using DxfLayerCategory = FreeformHelper.UI.ViewModels.FreeformHelperViewModel.DxfLayerCategory;

namespace FreeformHelper.Tests;

/// <summary>
/// Fixes what each layer visibility command raises, marks and records, with and without a change.
/// The four commands differ on purpose when nothing changes.
/// </summary>
[Collection("HeadlessUiSerial")]
public sealed class LayerToggleApplyCharacterizationTests
{
    /// <summary>Layer visibility undo belongs to one drawing, while settings undo survives an import.</summary>
    [AvaloniaFact]
    public async Task ImportDropsLayerVisibilityUndoButKeepsSettingsUndoAsync()
    {
        using var fixture = new WorkspaceFixture();
        FreeformHelperViewModel vm = await fixture.OpenAsync();
        decimal original = vm.MatchThreshold;
        vm.MatchThreshold = 0.61m;
        LayerToggle alpha = Assert.Single(vm.LayerToggles, static layer => layer.Name == "alpha");
        alpha.IsSelected = false;
        alpha.IsSelected = true;
        await WaitForGridRebuildAsync(vm);

        string replacement = CreateTempDxfFile(("alpha", 0, 0, 5, 10), ("beta", 20, 0, 25, 10));
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(replacement);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);
        Assert.NotSame(alpha, Assert.Single(vm.LayerToggles, static layer => layer.Name == "alpha"));
        Assert.Equal(0.61m, vm.MatchThreshold);
        Assert.True(vm.CanUndo);

        vm.UndoCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.True(vm.AreAllCadLayersSelected);
        Assert.Equal(original, vm.MatchThreshold);
        Assert.False(vm.CanUndo);
    }

    [AvaloniaTheory]
    [InlineData("select", "Select all DXF layers")]
    [InlineData("deselect", "Deselect all DXF layers")]
    [InlineData("quick", "DXF layer quick select")]
    [InlineData("solo", "DXF layer quick select")]
    [InlineData("category", "DXF layer category Polyline Off")]
    public async Task ChangingCommand_NotifiesMarksAndRecordsOneNamedUndoAsync(string command, string undoLabel)
    {
        using var culture = TestCulture.UseEnUs();
        using var fixture = new WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        if (command == "select")
        {
            vm.DeselectAllLayers();
            await WaitForGridRebuildAsync(vm);
        }

        vm.HasUnsavedChanges = false;
        var raised = Count(vm);

        Run(vm, command);

        Assert.Equal((1, 1), raised());
        Assert.True(vm.HasUnsavedChanges);
        await WaitForGridRebuildAsync(vm);
        vm.Undo();
        Assert.Equal($"Undo: {undoLabel}", vm.StatusText);
    }

    [AvaloniaTheory]
    [InlineData("select", 1)]
    [InlineData("deselect", 1)]
    [InlineData("solo", 1)]
    [InlineData("category", 0)]
    public async Task CommandWithNothingToChange_KeepsItsOwnNotificationRuleAsync(string command, int expectedRaises)
    {
        using var culture = TestCulture.UseEnUs();
        using var fixture = new WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        if (command is "deselect" or "solo")
        {
            Run(vm, command);
            await WaitForGridRebuildAsync(vm);
        }

        var canUndo = vm.CanUndo;
        vm.HasUnsavedChanges = false;
        var raised = Count(vm);

        Run(vm, command == "category" ? "category-on" : command);

        Assert.Equal((expectedRaises, expectedRaises), raised());
        Assert.False(vm.HasUnsavedChanges);
        Assert.Equal(canUndo, vm.CanUndo);
        if (canUndo)
        {
            vm.Undo();
            Assert.False(vm.CanUndo);
        }
    }

    /// <summary>A category segment publishes one row update even when the requested state is already active.</summary>
    [AvaloniaFact]
    public async Task CategorySegment_RefreshesRowsOncePerClickAsync()
    {
        using var fixture = new WorkspaceFixture();
        FreeformHelperViewModel vm = await fixture.OpenAsync();
        Func<(int Aggregate, int CategoryRows)> raised = Count(vm);

        Assert.Single(vm.DxfEdit.LayerCategoryRows).EnableCommand.Execute(null);
        Assert.Equal((0, 1), raised());

        Assert.Single(vm.DxfEdit.LayerCategoryRows).DisableCommand.Execute(null);
        Assert.Equal((1, 2), raised());
        Assert.True(Assert.Single(vm.DxfEdit.LayerCategoryRows).IsAllOff);
        await WaitForGridRebuildAsync(vm);
    }

    [AvaloniaFact]
    public async Task QuickSelectOfAToggleOutsideTheList_StillFlipsItAndRecordsUndoAsync()
    {
        using var culture = TestCulture.UseEnUs();
        using var fixture = new WorkspaceFixture();
        var vm = await fixture.OpenAsync();
        var outside = new LayerToggle("outside");
        vm.HasUnsavedChanges = false;
        Assert.False(vm.CanUndo);

        vm.ApplyLayerSelection(outside, soloSelect: false);

        Assert.False(outside.IsSelected);
        Assert.True(vm.HasUnsavedChanges);
        Assert.True(vm.CanUndo);
    }

    private static void Run(FreeformHelperViewModel vm, string command)
    {
        var alpha = vm.LayerToggles.Single(static toggle => toggle.Name == "alpha");
        switch (command)
        {
            case "select": vm.SelectAllLayers(); break;
            case "deselect": vm.DeselectAllLayers(); break;
            case "quick": vm.ApplyLayerSelection(alpha, soloSelect: false); break;
            case "solo": vm.ApplyLayerSelection(alpha, soloSelect: true); break;
            case "category": vm.DxfWorkspace.ApplyLayerCategorySelection(DxfLayerCategory.Polyline, false); break;
            case "category-on": vm.DxfWorkspace.ApplyLayerCategorySelection(DxfLayerCategory.Polyline, true); break;
            default: throw new ArgumentOutOfRangeException(nameof(command), command, null);
        }
    }

    /// <summary>Counts how often the aggregate layer state is raised and the category rows are rebuilt.</summary>
    private static Func<(int Aggregate, int CategoryRows)> Count(FreeformHelperViewModel vm)
    {
        var aggregate = 0;
        var rows = 0;
        vm.DxfWorkspace.PropertyChanged += (_, e) =>
            aggregate += e.PropertyName == nameof(DxfWorkspaceViewModel.AreAllCadLayersSelected) ? 1 : 0;
        vm.DxfEdit.PropertyChanged += (_, e) =>
            rows += e.PropertyName == nameof(DxfEditViewModel.LayerCategoryRows) ? 1 : 0;
        return () => (aggregate, rows);
    }
}
