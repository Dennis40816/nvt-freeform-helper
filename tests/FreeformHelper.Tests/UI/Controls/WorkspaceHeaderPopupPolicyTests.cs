// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class WorkspaceHeaderPopupPolicyTests
{
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, true)]
    [InlineData(true, true, true, true)]
    public void PopupIsOpenWhenPinnedOrHovered(bool pinned, bool buttonHovered, bool popupHovered, bool expected)
    {
        Assert.Equal(expected, WorkspaceHeaderPopupPolicy.ShouldBeOpen(pinned, buttonHovered, popupHovered));
    }

    [AvaloniaFact]
    public void MaxSizeLeavesAMarginToTheWindow()
    {
        Assert.Equal(new Size(970, 650), MaxSize(new Size(1000, 680)));
    }

    [AvaloniaFact]
    public void MaxSizeNeverGoesBelowTheMinimum()
    {
        Assert.Equal(new Size(260, 200), MaxSize(new Size(100, 90)));
    }

    [AvaloniaFact]
    public void MaxSizeKeepsTheMinimumAtItsExactEdge()
    {
        Assert.Equal(new Size(260, 200), MaxSize(new Size(290, 230)));
        Assert.Equal(new Size(261, 201), MaxSize(new Size(291, 231)));
    }

    [AvaloniaFact]
    public void MaxSizeNamesTheTokenThatItCannotFind()
    {
        HeadlessAppBootstrap.EnsureInitialized();

        var error = Assert.Throws<InvalidOperationException>(
            () => WorkspaceHeaderPopupPolicy.MaxSize(new Size(1000, 680), new Border()));

        Assert.Contains("WorkspaceHeaderPopupWindowMargin", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The limits come from the app tokens, which a control inside a window can see.</summary>
    private static Size MaxSize(Size windowSize)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var owner = new Border();
        _ = new Window { Content = owner };
        return WorkspaceHeaderPopupPolicy.MaxSize(windowSize, owner);
    }
}
