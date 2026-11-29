// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views.WorkflowSteps;
using Nvt.Core.Avalonia.Panels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class MatchingWorkspaceBindingCharacterizationTests
{
    [AvaloniaFact]
    public async Task ProgressAndStatisticsRemainLiveAcrossReload()
    {
        using var files = new WorkspaceCompatibilityTestScope();
        var a = await files.SaveProjectAsync("a", replacement: false);
        var b = await files.SaveProjectAsync("b", replacement: true);
        var vm = files.CreateViewModel();
        await WorkspaceCompatibilityTestScope.LoadAsync(vm, a);
        var step1 = new RightWorkflowStep1View { DataContext = vm };
        var step2 = new RightWorkflowStep2View { DataContext = vm };
        var window = new Window { Content = new StackPanel { Children = { step1, step2 } }, Width = 600, Height = 900 };
        try
        {
            window.Show();
            await AssertProgressAsync(vm, step1, 0.25);
            await WorkspaceCompatibilityTestScope.MatchAndDetectAsync(vm);
            await AssertStatisticsAsync(vm, step2, 2);
            var summary = Assert.Single(step2.GetVisualDescendants().OfType<SelectableTextBlock>(),
                text => text.Text == vm.FreeformAutoDetectSummary);
            var rows = Assert.Single(step2.GetVisualDescendants().OfType<ItemsControl>());

            await WorkspaceCompatibilityTestScope.LoadAsync(vm, b);
            Assert.Equal(vm.FreeformAutoDetectSummary, summary.Text);
            Assert.Same(vm.FreeformAutoDetectRows, rows.ItemsSource);
            await AssertProgressAsync(vm, step1, 0.75);
            await WorkspaceCompatibilityTestScope.MatchAndDetectAsync(vm);

            Assert.Equal(vm.FreeformAutoDetectSummary, summary.Text);
            Assert.Same(vm.FreeformAutoDetectRows, rows.ItemsSource);
            await AssertStatisticsAsync(vm, step2, 4);
            Assert.All(vm.RegularPads, pad => Assert.Contains(vm.CadPads, cad => cad.Id == pad.MatchedCadPadId));
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task AssertProgressAsync(FreeformHelperViewModel vm, Control view, double value)
    {
        vm.IsStep1Expanded = true;
        vm.MatchProgress = value;
        vm.IsMatchingPads = true;
        await HeadlessUiPump.FlushQueueAsync();
        var progress = Assert.Single(view.GetVisualDescendants().OfType<ProgressBar>());
        Assert.True(progress.IsEffectivelyVisible);
        Assert.Equal(value, progress.Value);
        vm.IsMatchingPads = false;
        await HeadlessUiPump.FlushQueueAsync();
        Assert.False(progress.IsVisible);
    }

    private static async Task AssertStatisticsAsync(FreeformHelperViewModel vm, Control view, int count)
    {
        vm.IsStep2Expanded = true;
        await HeadlessUiPump.FlushQueueAsync();
        var stats = Assert.Single(view.GetVisualDescendants().OfType<CollapsiblePanel>(), static panel => panel.Title == "Stats");
        stats.IsExpanded = true;
        await HeadlessUiPump.FlushQueueAsync();
        Assert.True(stats.IsEffectivelyVisible);
        Assert.Equal(count, vm.FreeformAutoDetectRows.Sum(static row => row.Count));
        var row = Assert.Single(vm.FreeformAutoDetectRows, static row => row.Count > 0);
        Assert.Contains(view.GetVisualDescendants().OfType<SelectableTextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == row.CountText);
        Assert.Contains(view.GetVisualDescendants().OfType<SelectableTextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == row.RatioText);
    }
}
