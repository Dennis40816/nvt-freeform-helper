// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Notch;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class CallbackSuppressionTests
{
    [AvaloniaFact]
    public void ProjectionSelectsRowWithoutPreviewUntilUserSelectsIt()
    {
        var table = BuildPreviewTable();
        var previews = new List<NotchTableRow>();
        var vm = new NotchExportSelectionViewModel(table, previews.Add);
        Assert.Empty(previews);

        vm.SearchKeyword = "second";

        Assert.Same(table.Rows[1], vm.SelectedRow!.Row);
        Assert.Empty(previews);
        vm.SelectPreviewRowCommand.Execute(vm.SelectedRow);
        Assert.Same(table.Rows[1], Assert.Single(previews));
    }

    [AvaloniaFact]
    public void WorkspaceSelectionKeepsPreviewSuppressedAcrossNestedProjection()
    {
        var table = BuildPreviewTable();
        var previews = new List<NotchTableRow>();
        var vm = new NotchExportSelectionViewModel(table, previews.Add);
        vm.PropertyChanging += RebuildProjection;

        vm.ApplyWorkspaceSelection([201], []);

        Assert.Same(table.Rows[1], vm.SelectedRow!.Row);
        Assert.Empty(previews);
        vm.SelectPreviewRowCommand.Execute(vm.SelectedRow);
        Assert.Same(table.Rows[1], Assert.Single(previews));

        void RebuildProjection(object? sender, PropertyChangingEventArgs args)
        {
            vm.PropertyChanging -= RebuildProjection;
            vm.SearchKeyword = "first";
        }
    }

    [AvaloniaFact]
    public void NestedSourceSyncSuppressesToggleUntilUserChangesIt()
    {
        var toggles = new List<bool>();
        var item = new WorkspaceHeaderItem("source", "Source", false, toggles.Add);
        item.PropertyChanging += SynchronizeAgain;

        item.SetCheckedFromSource(true);

        Assert.True(item.IsChecked);
        Assert.Empty(toggles);
        item.IsChecked = false;
        Assert.Equal([false], toggles);

        void SynchronizeAgain(object? sender, PropertyChangingEventArgs args)
        {
            item.PropertyChanging -= SynchronizeAgain;
            item.SetCheckedFromSource(false);
        }
    }

    private static NotchTable BuildPreviewTable() => new(
    [
        new NotchTableRow(0, 10, 100, 200, new NotchV22Node(10, 90, 11, 10, 65535, 0, 0), "first"),
        new NotchTableRow(0, 11, 101, 201, new NotchV22Node(11, 90, 12, 10, 65535, 0, 0), "second"),
    ]);
}
