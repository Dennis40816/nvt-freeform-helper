// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class HighlightStrokeWidthFieldTests
{
    [AvaloniaFact]
    public void HighlightWidthKeepsItsEffectiveNumericContractInBothHosts()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var scope = new SettingsDraftTestScope();
        var view = new FreeformHelperView { DataContext = scope.Owner };
        var host = new Window { Width = 1920, Height = 1080, Content = view };
        HeadlessSessionGuardAttribute.CloseAtTestEnd(host);
        host.Show();
        HeadlessUiPump.Drain(host);
        var header = Assert.Single(view.GetVisualDescendants().OfType<WorkspaceHeader>());
        header.FindControl<ToggleButton>("ViewMenuButton")!.IsChecked = true;
        HeadlessUiPump.Drain(host);
        var popup = header.FindControl<Popup>("ViewMenuPopup")!;
        var menu = Assert.IsAssignableFrom<Control>(popup.Child);
        Assert.Single(menu.GetVisualDescendants().OfType<HidePanelBlock>(),
            static panel => panel.Title == "Line width").IsExpanded = true;
        HeadlessUiPump.Drain(host);
        var headerWidth = Assert.Single(menu.GetVisualDescendants().OfType<NumberScrubber>(),
            static input => input.Minimum == -2m);
        var settings = new SettingsWindow { DataContext = scope.Owner.CreateSettingsWindowViewModel() };
        HeadlessSessionGuardAttribute.CloseAtTestEnd(settings);
        settings.Show();
        HeadlessUiPump.Drain(settings);
        var label = Assert.Single(settings.GetVisualDescendants().OfType<Nvt.Core.Avalonia.Primitives.InfoLabel>(),
            static label => label.Text == "Highlight line width adjust");
        var settingsWidth = Assert.Single(Assert.IsType<StackPanel>(label.Parent).Children.OfType<NumberScrubber>());

        Assert.All(new[] { headerWidth, settingsWidth }, static input =>
            Assert.Equal((-2m, 4m, 0.1m, "0.0#"),
                (input.Minimum, input.Maximum, input.SmallChange, input.FormatString)));
    }
}
