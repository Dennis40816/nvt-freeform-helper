// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ExportNotchRowsVersionSelectorLayoutTests
{
    [AvaloniaFact]
    public async Task ClosedVersionLabelsAndFiltersFitAtMinimumWindowSizeAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var culture = TestCulture.UseEnUs();
        var table = new NotchTable(Enumerable.Range(0, 123).SelectMany(static diff => new[]
        {
            new NotchTableRow(NotchAlgorithmVersion.V21, 0, diff, diff, diff,
                [diff, 128, 10, 8, 65535, 0, 0, 0, 0], "target"),
            new NotchTableRow(0, diff, diff, diff,
                new NotchV22Node(diff, 95, diff + 1, 5, 65535, 0, 0), "source"),
        }).ToArray());
        var viewModel = new NotchExportSelectionViewModel(table);
        var window = new NotchExportSelectionWindow { DataContext = viewModel };
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var selector = Assert.IsType<ComboBox>(window.FindControl<ComboBox>("VersionSelector"));
            foreach (var option in viewModel.VersionOptions)
            {
                viewModel.SelectedVersionOption = option;
                await HeadlessUiPump.FlushQueueAsync();
                Assert.False(selector.IsDropDownOpen);
                var label = Assert.Single(selector.GetVisualDescendants().OfType<TextBlock>(),
                    text => text.IsEffectivelyVisible && text.Text == option.Display);
                Assert.All(label.TextLayout.TextLines, line =>
                {
                    Assert.False(line.HasCollapsed, $"{option.Display}: selected text is trimmed");
                    Assert.False(line.HasOverflowed, $"{option.Display}: selected text overflows {label.Bounds.Size}");
                });
                var textSize = new Size(label.TextLayout.WidthIncludingTrailingWhitespace, label.TextLayout.Height);
                foreach (var ancestor in label.GetVisualAncestors().TakeWhile(ancestor => ancestor != window))
                {
                    var textBounds = new Rect(label.TranslatePoint(default, ancestor)!.Value, textSize);
                    Assert.True(new Rect(ancestor.Bounds.Size).Inflate(0.5).Contains(textBounds),
                        $"{option.Display}: text {textBounds} exceeds {ancestor.GetType().Name} {ancestor.Bounds.Size}");
                }

                var filters = Assert.IsType<WrapPanel>(window.FindControl<WrapPanel>("CategoryFilters"));
                Assert.All(filters.Children, child => AssertFits(filters, child));
                var versionGroup = Assert.IsType<StackPanel>(selector.Parent);
                Assert.True(BoundsIn(window, filters).Right <= BoundsIn(window, versionGroup).Left);
                var search = Assert.Single(window.GetVisualDescendants().OfType<TextBox>(),
                    static box => AutomationProperties.GetName(box) == "Search rows");
                var toolbar = Assert.IsType<Grid>(search.Parent);
                Assert.True(Math.Max(BoundsIn(window, filters).Bottom, BoundsIn(window, selector).Bottom)
                    <= BoundsIn(window, toolbar).Top);
                var controls = toolbar.Children.Where(static child => Grid.GetRow(child) == 0)
                    .OrderBy(static child => Grid.GetColumn(child)).ToArray();
                Assert.All(controls, child => AssertFits(toolbar, child));
                for (var index = 1; index < controls.Length; index++)
                {
                    Assert.True(BoundsIn(toolbar, controls[index - 1]).Right <= BoundsIn(toolbar, controls[index]).Left);
                }
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static Rect BoundsIn(Control root, Control control) =>
        new(control.TranslatePoint(default, root)!.Value, control.Bounds.Size);

    private static void AssertFits(Control root, Control control) =>
        Assert.True(new Rect(root.Bounds.Size).Inflate(0.5).Contains(BoundsIn(root, control)),
            $"{control.GetType().Name} {BoundsIn(root, control)} exceeds {root.GetType().Name} {root.Bounds.Size}");
}
