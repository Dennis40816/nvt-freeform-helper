// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class WorkspaceHeaderHoverTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HoverTransfersBetweenButtonAndPopupWithoutClosingAsync(bool pinned)
    {
        await using var fixture = await MainWindowGlobalInputFixture.CreateAsync();
        var header = Assert.Single(fixture.Window.GetVisualDescendants().OfType<WorkspaceHeader>());
        var button = header.FindControl<ToggleButton>("ViewMenuButton")!;
        var popup = header.FindControl<Popup>("ViewMenuPopup")!;
        var content = header.FindControl<Border>("ViewMenuPopupRoot")!;
        button.IsChecked = pinned;

        Hover(button, fixture.Window, entered: true);
        Assert.True(popup.IsOpen);
        Hover(button, fixture.Window, entered: false);
        Assert.True(popup.IsOpen);
        Hover(content, fixture.Window, entered: true);
        await HeadlessUiPump.FlushQueueAsync();
        Assert.True(popup.IsOpen);

        Hover(button, fixture.Window, entered: true);
        Hover(content, fixture.Window, entered: false);
        await HeadlessUiPump.FlushQueueAsync();
        Assert.True(popup.IsOpen);

        Hover(button, fixture.Window, entered: false);
        Assert.True(popup.IsOpen);
        await HeadlessUiPump.FlushQueueAsync();
        Assert.Equal(pinned, popup.IsOpen);
        Assert.Equal(pinned, button.IsChecked);

        button.IsChecked = false;
        await HeadlessUiPump.FlushQueueAsync();
        Assert.False(popup.IsOpen);
    }

    [AvaloniaFact]
    public async Task LeavingPopupClosesOnlyAfterTheQueuedHoverCheckAsync()
    {
        await using var fixture = await MainWindowGlobalInputFixture.CreateAsync();
        var header = Assert.Single(fixture.Window.GetVisualDescendants().OfType<WorkspaceHeader>());
        var popup = header.FindControl<Popup>("ViewMenuPopup")!;
        var content = header.FindControl<Border>("ViewMenuPopupRoot")!;

        Hover(content, fixture.Window, entered: true);
        Assert.True(popup.IsOpen);
        Hover(content, fixture.Window, entered: false);
        Assert.True(popup.IsOpen);
        await HeadlessUiPump.FlushQueueAsync();
        Assert.False(popup.IsOpen);
    }

    private static void Hover(Control target, Window owner, bool entered)
    {
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        target.RaiseEvent(new PointerEventArgs(
            entered ? InputElement.PointerEnteredEvent : InputElement.PointerExitedEvent,
            target, pointer, owner, default, 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other), KeyModifiers.None));
    }
}
