// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class MappingReportWindowSubscriptionTests
{
    [AvaloniaFact]
    public async Task ClosedReportStopsReceivingSettingsChangesAndReopenedReportStillUpdatesAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var vm = scope.Owner;
        var view = new FreeformHelperView { DataContext = vm };
        var owner = new Window { Content = view };
        owner.Show();
        await HeadlessUiPump.FlushQueueAsync();
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        var window = Assert.Single(owner.OwnedWindows.OfType<IndexMappingReportWindow>());
        var report = Assert.IsType<IndexMappingReportViewModel>(window.DataContext);
        var notifications = 0;
        report.PropertyChanged += (_, _) => notifications++;

        window.Close();
        var atClose = notifications;
        vm.MappingWeightIou += 1m;

        Assert.Equal(atClose, notifications);
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        var reopened = Assert.Single(owner.OwnedWindows.OfType<IndexMappingReportWindow>());
        Assert.NotSame(window, reopened);
        var current = Assert.IsType<IndexMappingReportViewModel>(reopened.DataContext);
        Assert.NotSame(report, current);
        var currentNotifications = 0;
        current.PropertyChanged += (_, _) => currentNotifications++;

        vm.MappingWeightIou += 1m;

        Assert.True(currentNotifications > 0);
        Assert.Equal("Status: stale", current.OverallStatusSummaryText);
        Assert.Equal(atClose, notifications);
    }

    [AvaloniaFact]
    public async Task HiddenRestoredAndReusedReportWindowKeepsItsCurrentSubscriptionAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var vm = scope.Owner;
        var view = new FreeformHelperView { DataContext = vm };
        var owner = new Window { Content = view };
        owner.Show();
        await HeadlessUiPump.FlushQueueAsync();
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        var window = Assert.Single(owner.OwnedWindows.OfType<IndexMappingReportWindow>());
        var report = Assert.IsType<IndexMappingReportViewModel>(window.DataContext);
        var notifications = 0;
        report.PropertyChanged += (_, _) => notifications++;

        window.Hide();
        vm.MappingWeightIou += 1m;
        Assert.True(notifications > 0);
        window.Show(owner);
        Assert.Same(report, window.DataContext);
        var restoredNotifications = notifications;
        vm.MappingWeightIou += 1m;
        Assert.True(notifications > restoredNotifications);
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        Assert.Same(window, Assert.Single(owner.OwnedWindows.OfType<IndexMappingReportWindow>()));
        var current = Assert.IsType<IndexMappingReportViewModel>(window.DataContext);
        Assert.NotSame(report, current);
        var replacedNotifications = notifications;
        var currentNotifications = 0;
        current.PropertyChanged += (_, _) => currentNotifications++;

        vm.MappingWeightIou += 1m;

        Assert.True(currentNotifications > 0);
        Assert.Equal(replacedNotifications, notifications);

        window.Close();
        var currentAtClose = currentNotifications;
        vm.MappingWeightIou += 1m;

        Assert.Equal(currentAtClose, currentNotifications);
    }

    [AvaloniaFact]
    public async Task ClosingTheReportOfAReplacedViewKeepsTheNewViewsReportSubscribedAsync()
    {
        using var files = new SyntheticWorkflowProjectScope();
        using var scope = new SettingsDraftTestScope(await files.LoadAsync());
        var vm = scope.Owner;
        var owner = new Window { Content = new FreeformHelperView { DataContext = vm } };
        owner.Show();
        await HeadlessUiPump.FlushQueueAsync();
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        var first = Assert.Single(owner.OwnedWindows.OfType<IndexMappingReportWindow>());

        // A page switch builds a new view for the same project and leaves the first report open.
        owner.Content = new FreeformHelperView { DataContext = vm };
        await HeadlessUiPump.FlushQueueAsync();
        await vm.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        var second = Assert.Single(owner.OwnedWindows.OfType<IndexMappingReportWindow>(), window => window != first);
        var current = Assert.IsType<IndexMappingReportViewModel>(second.DataContext);
        var notifications = 0;
        current.PropertyChanged += (_, _) => notifications++;

        Assert.True(first.IsVisible);
        first.Close();
        vm.MappingWeightIou += 1m;

        Assert.True(notifications > 0);
        Assert.Equal("Status: stale", current.OverallStatusSummaryText);
    }
}
