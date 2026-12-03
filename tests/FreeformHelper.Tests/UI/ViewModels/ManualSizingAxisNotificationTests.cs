// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ManualSizingAxisNotificationTests
{
    private static readonly string[] _columnRangeEvents =
    [
        "changed:CanUndo",
        "changing:ManualColsRange",
        "changing:ManualRangeError",
        "changed:ManualRangeError",
        "changed:HasManualRangeError",
        "changing:ManualRangeStatus",
        "changed:ManualRangeStatus",
        "changed:ManualColsRange",
    ];

    [AvaloniaFact]
    public void ColumnRangeEdit_UpdatesErrorAndStatusBeforeItsChangedNotification()
    {
        var vm = new FreeformHelperViewModel { ManualRangeError = "previous error" };
        var events = new List<string>();
        vm.PropertyChanging += (_, args) => events.Add("changing:" + args.PropertyName);
        vm.PropertyChanged += (_, args) => events.Add("changed:" + args.PropertyName);

        vm.ManualColsRange = "1-3";

        Assert.Equal(_columnRangeEvents, events);
        Assert.Equal("1-3", vm.ManualColsRange);
        Assert.Empty(vm.ManualRowsRange);
        Assert.Empty(vm.ManualRangeError);
        Assert.Equal("Grid not built.", vm.ManualRangeStatus);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PendingSizeEdit_ClearsOnlyItsMixedFlagBeforeItsChangedNotification(bool useWidth)
    {
        var vm = new FreeformHelperViewModel
        {
            IsPendingColumnWidthMixed = true,
            IsPendingRowHeightMixed = true,
        };
        var events = new List<string>();
        vm.PropertyChanging += (_, args) => events.Add("changing:" + args.PropertyName);
        vm.PropertyChanged += (_, args) => events.Add("changed:" + args.PropertyName);

        if (useWidth)
        {
            vm.PendingColumnWidth = 5m;
        }
        else
        {
            vm.PendingRowHeight = 5m;
        }

        var pendingName = useWidth ? nameof(vm.PendingColumnWidth) : nameof(vm.PendingRowHeight);
        var mixedName = useWidth ? nameof(vm.IsPendingColumnWidthMixed) : nameof(vm.IsPendingRowHeightMixed);
        Assert.Equal<string>([
            "changed:CanUndo",
            "changing:" + pendingName,
            "changing:" + mixedName,
            "changed:" + mixedName,
            "changed:" + pendingName,
        ], events);
        Assert.Equal(!useWidth, vm.IsPendingColumnWidthMixed);
        Assert.Equal(useWidth, vm.IsPendingRowHeightMixed);
        Assert.Equal(useWidth ? 5m : 0m, vm.PendingColumnWidth);
        Assert.Equal(useWidth ? 0m : 5m, vm.PendingRowHeight);
    }
}
