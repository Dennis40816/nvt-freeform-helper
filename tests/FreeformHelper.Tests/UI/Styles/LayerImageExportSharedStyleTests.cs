// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class LayerImageExportSharedStyleTests
{
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task BothHostsKeepEffectiveExportStylesInBothThemesAsync(bool integrated, bool dark)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        Window window = integrated ? new LayerImageExportWindow() : new LayerImageExportSettingsDialog();
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var muted = new TextBlock { Classes = { "exportMuted" }, Text = "Muted" };
        var label = new TextBlock { Classes = { "exportLabel" }, Text = "Width" };
        var count = new TextBlock { Classes = { "exportMuted", "exportCount" }, Text = "42" };
        var number = new NumberScrubber { Classes = { "exportNumber" }, Value = 640m };
        var checks = CreateChecks();
        var preview = new Image { Classes = { "exportPreview", "updating" } };
        var row = new ListBoxItem { Content = count };
        window.Content = new StackPanel
        {
            Children =
            {
                muted, label, number,
                new StackPanel { Children = { checks[0], checks[1], checks[2] } },
                new ListBox { Classes = { "workspaceDataList", "exportLayers" }, Items = { row } },
                preview,
            },
        };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();

            Assert.All(new[] { muted, label, count }, text =>
            {
                Assert.Equal(Resource<IBrush>(window, "NfcTextMutedBrush"), text.Foreground);
                Assert.Equal(Resource<double>(window, "FontSizeSm"), text.FontSize);
                Assert.Equal(VerticalAlignment.Center, text.VerticalAlignment);
            });
            Assert.Equal(Resource<FontFamily>(window, "FontFamilyCode"), count.FontFamily);
            Assert.Equal(TextAlignment.Right, count.TextAlignment);
            Assert.Equal(integrated ? double.NaN : Resource<double>(window, "LayerImageExportLabelWidth"), label.Width);
            Assert.Equal(Resource<double>(window, "LayerImageExportFieldWidth"), number.Width);
            Assert.Equal(Resource<double>(window, "NfcControlHeight"), number.Height);
            Assert.Equal(Resource<double>(window, "NfcControlHeight"), number.MinHeight);
            Assert.All(checks, check => AssertChoice(window, check, integrated));
            Assert.Equal(Resource<Thickness>(window, "InsetNone"), row.Padding);
            Assert.Equal(Resource<double>(window, "OpacitySubtle"), preview.Opacity);

            preview.Classes.Remove("updating");
            Assert.Equal(1d, preview.Opacity);
        }
        finally
        {
            window.Close();
        }
    }

    private static CheckBox[] CreateChecks() =>
        new bool?[] { false, true, null }
            .Select(state => new CheckBox
            {
                Classes = { "exportCheck" },
                IsThreeState = true,
                IsChecked = state,
                Content = "Layer",
            }).ToArray();

    private static void AssertChoice(Window window, CheckBox check, bool integrated)
    {
        Assert.Equal(VerticalAlignment.Center, check.VerticalContentAlignment);
        Assert.Equal(HorizontalAlignment.Stretch, check.HorizontalContentAlignment);
        Assert.Equal(Resource<double>(window, integrated ? "NfcControlHeight" : "LayerImageExportRowHeight"), check.MinHeight);
        Assert.Equal(Resource<Thickness>(window, integrated ? "LayerImageExportRowPadding" : "InsetNone"), check.Padding);
        var indicator = Assert.Single(check.GetVisualDescendants().OfType<Border>(),
            static border => border.Name == "ChoiceIndicator");
        Assert.Equal(Resource<double>(window, "Nvt.LayerImageExport.CheckIndicatorSize"), indicator.Width);
        Assert.Equal(Resource<double>(window, "Nvt.LayerImageExport.CheckIndicatorSize"), indicator.Height);
        Assert.Equal(VerticalAlignment.Center, indicator.VerticalAlignment);
        var content = Assert.Single(check.GetVisualDescendants().OfType<ContentPresenter>(),
            static presenter => presenter.Name == "PART_ContentPresenter");
        Assert.Equal(Resource<double>(window, "Nvt.LayerImageExport.CheckIndicatorSize"), content.MinHeight);
        Assert.Equal(VerticalAlignment.Center, content.VerticalAlignment);
        Assert.Equal(VerticalAlignment.Center, content.VerticalContentAlignment);
    }

    private static T Resource<T>(Window window, string key)
    {
        window.TryFindResource(key, window.ActualThemeVariant, out var value);
        return Assert.IsAssignableFrom<T>(value);
    }
}
