// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views.WorkspaceSections;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchExportSelectionRowScrollTests
{
    [AvaloniaFact]
    public async Task RowList_KeepsItsScrollPositionWhenTheRowsAreReplacedAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var table = new NotchTable(Enumerable.Range(0, 200).Select(static id =>
            new NotchTableRow(0, id, id, id, new NotchV22Node(id, 95, id + 1, 5, 65535, 0, 0), "synthetic transfer"))
            .ToArray());
        var model = new NotchExportSelectionViewModel(table);
        var pane = new NotchExportSelectionRowsPaneView { DataContext = model };
        var window = new Window { Content = pane, Width = 900, Height = 500 };
        window.Show();
        HeadlessSessionGuardAttribute.CloseAtTestEnd(window);
        await HeadlessUiPump.FlushQueueAsync();
        var list = Assert.Single(pane.GetVisualDescendants().OfType<ListBox>());
        var scroller = list.GetVisualDescendants().OfType<ScrollViewer>().First();
        scroller.Offset = scroller.Offset.WithY(1200);
        await HeadlessUiPump.FlushQueueAsync();
        var before = scroller.Offset.Y;
        Assert.True(before > 0);
        var published = model.Rows;

        model.SearchKeyword = "synthetic";
        await HeadlessUiPump.FlushQueueAsync();

        Assert.NotSame(published, model.Rows);
        Assert.Equal(200, model.Rows.Count);
        Assert.Equal(before, scroller.Offset.Y);
    }
}
