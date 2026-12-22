// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Nvt.Core.Avalonia.Panels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class PadInfoToFullDiagnosticsWindowTests
{
    [AvaloniaFact]
    public async Task NineRegularRowsShowSummaryAndOpenFullTextInOneOwnedModalAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var diagnostics = string.Join("\n", Enumerable.Range(1, 9).Select(static row =>
            FormattableString.Invariant($"IC1/diff{row} reg{100 + row}: ov=1, src=1, blk=0, reach=1, blocker=0, boundary=Y, candidate=Y, tofull=Y (RULE)")));
        var info = CreateInfo(diagnostics);
        var popover = new PadInfoPopover { DataContext = info };
        var owner = new Window { Content = popover, Width = 360, Height = 800 };
        try
        {
            owner.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var geometry = Assert.Single(popover.GetVisualDescendants().OfType<CollapsiblePanel>(),
                static section => section.Title == "Geometry / Debug");
            geometry.SetCurrentValue(CollapsiblePanel.IsExpandedProperty, true);
            await HeadlessUiPump.FlushQueueAsync();
            var panelText = popover.GetVisualDescendants().OfType<SelectableTextBlock>().ToArray();
            Assert.Contains(panelText, static block => block.IsEffectivelyVisible && block.Text == "Expand reasons");
            Assert.Contains(panelText, static block => block.IsEffectivelyVisible && block.Text == "9 regular rows");
            Assert.DoesNotContain(panelText, block => block.Text == info.ToFullDiagnosticsText);
            var details = CoordinatePlannerIntegratedLayoutTests.Action(popover, "Details");
            Assert.True(details.IsEffectivelyVisible);
            Assert.Contains("actionNeutral", details.Classes);

            UiEventProbe.Click(details);
            await HeadlessUiPump.FlushQueueAsync();
            var dialog = Assert.IsType<ToFullDiagnosticsWindow>(Assert.Single(owner.OwnedWindows));
            Assert.Same(owner, dialog.Owner);
            Assert.True(dialog.IsDialog);
            Assert.True(dialog.IsVisible);
            Assert.Equal("Expand reasons", dialog.Title);
            Assert.False(dialog.ShowInTaskbar);
            Assert.Equal(WindowStartupLocation.CenterOwner, dialog.WindowStartupLocation);
            var modalText = dialog.GetVisualDescendants().OfType<SelectableTextBlock>().ToArray();
            Assert.Contains(modalText, block => block.Text == info.PanelIdentityText);
            var body = Assert.Single(modalText, block => block.Text == info.ToFullDiagnosticsText);
            Assert.Equal(TextWrapping.Wrap, body.TextWrapping);
            Assert.NotNull(body.FindAncestorOfType<ScrollViewer>());
            Assert.Equal(9, body.Text!.Split('\n').Count(static line => line.StartsWith("IC1/diff", StringComparison.Ordinal)));
            Assert.Contains("IC1/diff9  REG109", body.Text, StringComparison.Ordinal);
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Closed += (_, _) => closed.SetResult();
            var close = CoordinatePlannerIntegratedLayoutTests.Action(dialog, "Close");
            Assert.Contains("actionNeutral", close.Classes);

            UiEventProbe.Click(close);
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.False(dialog.IsVisible);
            Assert.Empty(owner.OwnedWindows);
        }
        finally
        {
            owner.Close();
            await HeadlessUiPump.FlushQueueAsync();
        }
    }

    [AvaloniaFact]
    public async Task UnparsedDiagnosticsStillOpenAndEscapeClosesModalAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var info = CreateInfo("Unparsed diagnostic text");
        info.ShowLowFrequencyDetailSection = true;
        var popover = new PadInfoPopover { DataContext = info };
        var owner = new Window { Content = popover, Width = 360, Height = 800 };
        try
        {
            owner.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var details = CoordinatePlannerIntegratedLayoutTests.Action(popover, "Details");
            Assert.True(details.IsEffectivelyVisible);
            Assert.True(details.IsEffectivelyEnabled);

            UiEventProbe.Click(details);
            await HeadlessUiPump.FlushQueueAsync();
            var dialog = Assert.IsType<ToFullDiagnosticsWindow>(Assert.Single(owner.OwnedWindows));
            Assert.Contains(dialog.GetVisualDescendants().OfType<SelectableTextBlock>(),
                block => block.Text == info.ToFullDiagnosticsText);
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            dialog.Closed += (_, _) => closed.SetResult();

            dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.False(dialog.IsVisible);
            Assert.Empty(owner.OwnedWindows);
        }
        finally
        {
            owner.Close();
            await HeadlessUiPump.FlushQueueAsync();
        }
    }

    [AvaloniaFact]
    public async Task DevPagePreviewsTheDetailWindowLayoutAsync()
    {
        var view = new DevView { DataContext = new DevViewModel() };
        var window = new Window { Width = 1200, Height = 1000, Content = view };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var preview = view.FindControl<DetailWindowLayout>("DevDetailWindowLayout");
            Assert.NotNull(preview);
            Assert.False(preview.IsHitTestVisible);
            Assert.Single(preview.GetVisualDescendants().OfType<Button>(), static button => button.Name == "PART_CloseButton");
        }
        finally
        {
            window.Close();
            await HeadlessUiPump.FlushQueueAsync();
        }
    }

    private static CadPadInfoViewModel CreateInfo(string diagnostics) => new(
        pads: [TestGeometryFactory.CreateCadPad(10, "signal", 0, 0, 10, 10)],
        getDxfIndex: static _ => 1,
        getCadOutputFwDiffOverride: null,
        isDxfIndexAnchor: null,
        getCustomValue: static _ => 0,
        applyCustomValue: null,
        setCadOutputFwDiffOverride: null,
        clearCadOutputFwDiffOverride: null,
        setDxfIndexAnchor: null,
        clearDxfIndexAnchor: null,
        getCadV22CompensationPreview: static _ => (1, 1, 1, true),
        getCadV22CompensationDiagnostics: _ => diagnostics);
}
