// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.UI.Controls;

[Collection("HeadlessUiSerial")]
public sealed class ProductActionTemplateTests
{
    [AvaloniaTheory]
    [InlineData("canvasToolbarIcon")]
    [InlineData("productChipAction")]
    [InlineData("productFilterChip")]
    public void ProductActionsUseTheBorderOnlyTemplate(string className)
    {
        HeadlessAppBootstrap.EnsureInitialized();

        AssertBorderOnlyTemplate(new Button(), className);
        AssertBorderOnlyTemplate(new ToggleButton(), className);
    }

    /// <summary>The template is one border with the content presenter in it, and the content shows.</summary>
    private static void AssertBorderOnlyTemplate(Button button, string className)
    {
        button.Content = "x";
        button.Classes.Add(className);
        var window = new Window { Content = button };
        window.Show();
        try
        {
            var border = Assert.IsType<Border>(Assert.Single(button.GetVisualChildren()));
            var presenter = Assert.IsType<ContentPresenter>(border.Child);
            Assert.Equal("x", presenter.Content);
        }
        finally
        {
            window.Close();
        }
    }
}
