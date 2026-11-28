// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Nvt.Core.Avalonia.Panels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ExportNotchRowsIntegratedLayoutTests
{
    private static readonly string[] _lowFrequencyFields =
        ["Combine", "Target 1", "Target 2", "Ratio sum", "Flags", "Comment"];
    private static readonly string[] _helperFooterButtons = ["Clear", "Cancel", "Apply"];
    private static readonly string[] _columnFooterButtons = ["Cancel", "Apply"];
    private static readonly string[] _expectedRangeKeys = ["9", "12"];

    private static readonly string[] _exportActionButtons = ["Cancel", "Export 2 rows"];

    [AvaloniaFact]
    public async Task MergedResultsHaveOnePresentationOwnerAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateSelection();
        viewModel.SearchKeyword = "diff=9";
        var window = new NotchExportSelectionWindow { DataContext = viewModel };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var shell = Assert.Single(window.GetVisualDescendants().OfType<WorkspaceShell>());
            var checks = Assert.IsType<Grid>(window.FindControl<Grid>("ExportChecksBar"));
            var actions = Assert.IsType<StackPanel>(window.FindControl<StackPanel>("FooterActions"));
            Assert.True(BoundsIn(window, checks).Bottom <= BoundsIn(window, actions).Top);
            Assert.DoesNotContain(checks.GetVisualAncestors(), static ancestor => ancestor is ScrollViewer);
            var passed = Assert.IsType<Button>(window.FindControl<Button>("PassedChecksButton"));
            Assert.Equal(viewModel.PassedChecksTitleText,
                Assert.Single(passed.GetVisualDescendants().OfType<TextBlock>(), static text => text.Text?.StartsWith("Passed", StringComparison.Ordinal) == true).Text);
            Assert.Single(VisibleText(window), text => text == viewModel.SimulationSafetyExportBadgeText);
            passed.Flyout!.ShowAt(passed);
            await HeadlessUiPump.FlushQueueAsync();
            var passedList = Assert.IsType<StackPanel>(Assert.IsType<Flyout>(passed.Flyout).Content);
            Assert.Single(VisibleText(passedList), text => text == viewModel.ToFullCoverageBadgeText);
            Assert.DoesNotContain(VisibleText(passedList), text => text == viewModel.SimulationSafetyExportBadgeText);
            Assert.All(passedList.GetVisualDescendants().OfType<TextBlock>(),
                static text => Assert.Equal(0, text.MaxLines));
            passed.Flyout.Hide();
            Assert.Single(VisibleText(window), text => text == viewModel.FooterStatusText);
            Assert.Equal("2 selected · 1 shown · 1 hidden row is exported too", viewModel.FooterStatusText);
            Assert.DoesNotContain(VisibleText(window), static text => text!.StartsWith("Showing", StringComparison.Ordinal));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text == window.Title);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<SelectableTextBlock>(),
                text => text.Text == window.Title);
            var filters = Assert.IsType<WrapPanel>(window.FindControl<WrapPanel>("CategoryFilters"));
            var selectedOnly = Assert.Single(filters.Children.OfType<ToggleButton>(),
                button => button.Command == viewModel.ToggleSelectedOnlyCommand);
            Assert.Equal("Selected only", selectedOnly.Content);
            Assert.Single(window.GetVisualDescendants().OfType<TextBox>(),
                box => box.Text == viewModel.SearchKeyword);
            Assert.DoesNotContain(VisibleText(window), text => text == viewModel.SearchFilterChipText);
            Assert.DoesNotContain(VisibleText(window), text => text == viewModel.ModeFilterChipText);
            Assert.DoesNotContain(VisibleText(window), text => text == viewModel.SelectionFilterChipText);
            Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                button => button.Command == viewModel.ClearSearchKeywordCommand);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task PayloadStaysInInspectorAndTargetsAndFlagsCollapseAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateSelection();
        var window = new NotchExportSelectionWindow { DataContext = viewModel };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var inspector = Assert.IsType<StackPanel>(window.FindControl<StackPanel>("InspectorPanel"));
            var detail = Assert.IsType<CollapsiblePanel>(window.FindControl<CollapsiblePanel>("LowFrequencyDetail"));
            Assert.False(detail.IsExpanded);
            viewModel.ShowSelectedRowDetailSection = true;
            await HeadlessUiPump.FlushQueueAsync();
            var detailContent = Assert.IsType<Grid>(detail.Content);
            Assert.Single(inspector.GetVisualDescendants().OfType<SelectableTextBlock>(),
                text => text.Text == viewModel.SelectedRowPayloadCombineText);
            Assert.Single(inspector.GetVisualDescendants().OfType<SelectableTextBlock>(),
                text => text.Text == viewModel.SelectedRowPadRelationText);
            Assert.Equal(_lowFrequencyFields,
                detailContent.Children.OfType<TextBlock>().Where(static text => Grid.GetColumn(text) == 0)
                    .Select(static text => text.Text).ToArray());
            Assert.Equal(new[]
                {
                    viewModel.SelectedRowPayloadCombineText, viewModel.SelectedRowPayloadTarget1Text,
                    viewModel.SelectedRowPayloadTarget2Text, viewModel.SelectedRowAnalysisRatioSumText,
                    viewModel.SelectedRowFlagsText, viewModel.SelectedRowCommentText,
                },
                detailContent.GetVisualDescendants().OfType<SelectableTextBlock>().Select(static text => text.Text).ToArray());
            Assert.DoesNotContain(VisibleText(window), static text => text is "Payload details" or "Column breakdown" or "Values / Comment");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task EmptyRowsShowInspectorGuidanceAndOneResetEntryAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateSelection();
        viewModel.SearchKeyword = "diff=999";
        var window = new NotchExportSelectionWindow { DataContext = viewModel };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Empty(viewModel.Rows);
            Assert.Null(viewModel.SelectedRow);
            Assert.Single(VisibleText(window), static text => text == "Select a row on the left to inspect it.");
            Assert.Single(VisibleText(window), static text => text == "No rows match the view filters.");
            Assert.Single(VisibleText(window), static text => text == "Use Reset filters above to show every row.");
            var reset = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                button => button.Content as string == "Reset filters");
            Assert.Same(viewModel.ClearSearchKeywordCommand, reset.Command);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ExportIsOnlyPrimaryAndFooterOrdersCancelBeforeExportOnRightAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateSelection();
        var window = new NotchExportSelectionWindow { DataContext = viewModel };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var primary = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                static button => button.Classes.Contains("actionPrimary"));
            Assert.Equal("Export 2 rows", primary.Content);
            var actions = Assert.IsType<StackPanel>(window.FindControl<StackPanel>("FooterActions"));
            Assert.Equal(HorizontalAlignment.Right, actions.HorizontalAlignment);
            Assert.Equal("ExportFormatSelector", actions.Children[0].Name);
            Assert.Equal(_exportActionButtons,
                actions.Children.OfType<Button>().Select(static button => button.Content as string).ToArray());
            var replace = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                button => button.Command == viewModel.UseShownOnlyCommand);
            Assert.Equal(HorizontalAlignment.Right, replace.HorizontalAlignment);
            Assert.Equal("Select only shown rows", replace.Content);
            Assert.Equal("Clears other selections.",
                ToolTip.GetTip(replace) is TextBlock tip ? tip.Text : ToolTip.GetTip(replace) as string);
            var copy = Assert.IsType<Button>(window.FindControl<Button>("CopyPayloadButton"));
            Assert.Equal(HorizontalAlignment.Right, copy.HorizontalAlignment);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task HelperFootersAreRightAlignedAndApplyIsTheirOnlyPrimaryAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var helper = new NotchExportFilterBuilderWindow();
        var column = new NotchExportColumnFilterWindow { DataContext = CreateColumnFilter() };
        try
        {
            helper.Show();
            column.Show();
            await HeadlessUiPump.FlushQueueAsync();
            AssertFooter(helper, _helperFooterButtons);
            AssertFooter(column, _columnFooterButtons);
        }
        finally
        {
            column.Close();
            helper.Close();
        }
    }

    [AvaloniaFact]
    public async Task PartialSelectionAndInvalidRangeHaveVisibleFeedbackAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var selection = CreateSelection();
        selection.Rows[0].IsSelected = false;
        var window = new NotchExportSelectionWindow { DataContext = selection };
        var range = CreateColumnFilter();
        var column = new NotchExportColumnFilterWindow { DataContext = range };
        try
        {
            window.Show();
            column.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var header = Assert.Single(window.GetVisualDescendants().OfType<CheckBox>(),
                static box => AutomationProperties.GetName(box) == "Include all shown rows in export");
            Assert.Null(header.IsChecked);
            selection.VisibleRowsSelection = false;
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(header.IsChecked);
            Assert.All(selection.Rows, static row => Assert.True(row.IsSelected));
            var rows = Assert.Single(window.GetVisualDescendants().OfType<ListBox>(),
                static list => list.Classes.Contains("notchExportRows"));
            var selectedItem = Assert.Single(rows.GetVisualDescendants().OfType<ListBoxItem>(),
                static item => item.IsSelected);
            var check = Assert.Single(selectedItem.GetVisualDescendants().OfType<CheckBox>());
            Assert.True(Avalonia.Application.Current!.TryGetResource("Nvt.Controls.ChoiceForegroundBrush", check.ActualThemeVariant, out var label));
            Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(label).Color, Assert.IsAssignableFrom<ISolidColorBrush>(check.Foreground).Color);
            range.UseRangeFilter = true;
            range.RangeFromText = "9";
            range.RangeToText = "9x";
            await HeadlessUiPump.FlushQueueAsync();
            var apply = Assert.Single(column.GetVisualDescendants().OfType<Button>(),
                static button => button.Content as string == "Apply");
            Assert.False(apply.IsEnabled);
            Assert.Single(VisibleText(column), static text => text == "To must be a number");
            range.RangeToText = "12";
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(apply.IsEnabled);
            Assert.Equal(_expectedRangeKeys, range.GetSelectedKeys());
        }
        finally
        {
            column.Close();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task FirstRowOfAnIcGroupMarksTheDataRowAndNotTheGroupHeaderAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var selection = CreateSelection();
        selection.SelectedRow = selection.Rows[0];
        var window = new NotchExportSelectionWindow { DataContext = selection };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var rows = Assert.Single(window.GetVisualDescendants().OfType<ListBox>(),
                static list => list.Classes.Contains("notchExportRows"));
            var item = Assert.Single(rows.GetVisualDescendants().OfType<ListBoxItem>(), static item => item.IsSelected);
            var parts = item.GetVisualDescendants().OfType<Control>().ToArray();
            var group = Assert.Single(parts.OfType<ContentControl>(), static part => part.Classes.Contains("exportIcGroup"));
            var fill = Assert.Single(parts.OfType<Border>(), static part => part.Classes.Contains("exportRowFill"));
            var mark = Assert.Single(parts.OfType<Border>(), static part => part.Classes.Contains("exportRowMark"));
            var focus = Assert.Single(parts.OfType<Border>(), static part => part.Classes.Contains("exportRowFocus"));
            Assert.True(group.IsEffectivelyVisible);
            Assert.True(BoundsIn(window, group).Bottom <= BoundsIn(window, fill).Top);
            Assert.True(mark.IsEffectivelyVisible);
            Assert.True(BoundsIn(window, fill).Contains(BoundsIn(window, mark)));
            Assert.Same(item.Background, fill.Background);
            var presenter = Assert.Single(parts.OfType<ContentPresenter>(),
                static part => part.Name == "PART_ContentPresenter" && part.TemplatedParent is ListBoxItem);
            Assert.Equal(Colors.Transparent.A, Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color.A);
            Assert.False(Assert.Single(parts, static part => part.Name == "ListSelectionIndicator").IsVisible);

            item.Focus(NavigationMethod.Tab);
            await HeadlessUiPump.FlushQueueAsync();
            Assert.True(focus.IsVisible);
            Assert.True(BoundsIn(window, fill).Contains(BoundsIn(window, focus)));
            Assert.False(Assert.Single(parts, static part => part.Name == "ListFocusRing").IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ExportRowColumnsAndIndicatorsStayAlignedAcrossSelectionAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var selection = CreateSelection();
        selection.SelectedRow = selection.Rows[0];
        var window = new NotchExportSelectionWindow { DataContext = selection, RequestedThemeVariant = ThemeVariant.Dark };
        window.Classes.Add("reducedMotion");
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var header = Assert.Single(window.GetVisualDescendants().OfType<Border>(),
                static border => border.Classes.Contains("exportRowsHeader"));
            var headerGrid = Assert.IsType<Grid>(header.Child);
            var headerCheck = Assert.Single(headerGrid.Children.OfType<CheckBox>());
            var headerIndicator = Assert.Single(headerCheck.GetVisualDescendants().OfType<Border>(),
                static border => border.Name == "ChoiceIndicator");
            var headerButtons = headerGrid.Children.OfType<Button>()
                .Where(static button => button.Classes.Contains("columnFilter")).ToArray();
            var headerText = Assert.IsType<TextBlock>(Assert.IsType<StackPanel>(headerButtons[0].Content).Children[0]);
            Assert.Equal(BoundsIn(window, headerText).Center.Y, BoundsIn(window, headerIndicator).Center.Y, 0.5);
            var list = Assert.Single(window.GetVisualDescendants().OfType<ListBox>(),
                static control => control.Classes.Contains("notchExportRows"));
            var items = list.GetVisualDescendants().OfType<ListBoxItem>().ToArray();
            Assert.Equal(2, items.Length);
            var selected = Assert.Single(items, static item => item.IsSelected);
            var selectedFill = Assert.Single(selected.GetVisualDescendants().OfType<Border>(),
                static border => border.Classes.Contains("exportRowFill"));
            var selectedIndicator = Assert.Single(selectedFill.GetVisualDescendants().OfType<Border>(), static border => border.Name == "ChoiceIndicator");
            var selectedBounds = BoundsIn(window, selectedIndicator);
            var selectedFillBounds = BoundsIn(window, selectedFill);
            Assert.All(items, item =>
            {
                var fill = Assert.Single(item.GetVisualDescendants().OfType<Border>(), static border => border.Classes.Contains("exportRowFill"));
                var grid = Assert.IsType<Grid>(fill.Child);
                var check = Assert.Single(grid.Children.OfType<CheckBox>());
                Assert.True(check.IsChecked);
                var indicator = Assert.Single(check.GetVisualDescendants().OfType<Border>(),
                    static border => border.Name == "ChoiceIndicator");
                var bandGrid = AssertRowSurfacesAligned(window, item, fill, grid, header, headerGrid);
                Assert.Equal(BoundsIn(window, headerCheck).Left, BoundsIn(window, check).Left, 0.5);
                Assert.Equal(BoundsIn(window, headerCheck).Left, BoundsIn(window, Assert.IsType<TextBlock>(bandGrid.Children[0])).Left, 0.5);
                AssertRowColumnsAligned(window, grid, indicator, headerButtons);
                var bounds = BoundsIn(window, indicator);
                var fillBounds = BoundsIn(window, fill);
                Assert.Equal(selectedBounds.Left - selectedFillBounds.Left, bounds.Left - fillBounds.Left, 0.5);
                Assert.Equal(selectedBounds.Top - selectedFillBounds.Top, bounds.Top - fillBounds.Top, 0.5);
                Assert.Equal(selectedBounds.Width, bounds.Width, 0.5);
                Assert.Equal(selectedBounds.Height, bounds.Height, 0.5);
                Assert.Equal(Assert.IsAssignableFrom<ISolidColorBrush>(selectedIndicator.Background).Color,
                    Assert.IsAssignableFrom<ISolidColorBrush>(indicator.Background).Color);
            });
            selection.Rows[0].IsSelected = false;
            await HeadlessUiPump.FlushQueueAsync();
            Assert.NotEqual(Assert.IsAssignableFrom<ISolidColorBrush>(selectedFill.Background).Color,
                Assert.IsAssignableFrom<ISolidColorBrush>(selectedIndicator.BorderBrush).Color);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ReopenedQueryRetainsMeaningAndPanelHeadersUseGhostPresenterAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var selection = CreateSelection();
        selection.SearchKeyword = "ic=1 diff=9";
        var helper = new NotchExportFilterBuilderWindow();
        helper.SetInitialQuery(selection.SearchKeyword);
        var window = new NotchExportSelectionWindow { DataContext = selection };
        try
        {
            helper.Show();
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Equal(selection.SearchKeyword, helper.GeneratedQuery);
            var expectedRows = selection.Rows.ToArray();
            selection.SearchKeyword = helper.GeneratedQuery;
            Assert.Equal(expectedRows, selection.Rows);
            var panel = Assert.Single(window.GetVisualDescendants().OfType<CollapsiblePanel>(),
                static item => item.Name == "LinkedRowsPanel");
            Assert.Equal("Linked rows (0)", panel.Title);
            Assert.False(panel.IsExpanded);
            panel.IsExpanded = true;
            await HeadlessUiPump.FlushQueueAsync();
            var header = Assert.Single(panel.GetVisualDescendants().OfType<ToggleButton>(),
                static button => button.Classes.Contains("panelBlockHeader"));
            Assert.True(header.IsChecked);
            Assert.All(header.GetVisualDescendants().OfType<ContentPresenter>(), static presenter =>
            {
                Assert.Null(presenter.Background);
                Assert.Null(presenter.BorderBrush);
            });
        }
        finally
        {
            window.Close();
            helper.Close();
        }
    }

    private static Grid AssertRowSurfacesAligned(
        Window window, ListBoxItem item, Border fill, Grid grid, Border header, Grid headerGrid)
    {
        var group = Assert.Single(item.GetVisualDescendants().OfType<ContentControl>(),
            static control => control.Classes.Contains("exportIcGroup"));
        var band = Assert.Single(group.GetVisualDescendants().OfType<Border>(), static border => border.Child is Grid);
        var bandGrid = Assert.IsType<Grid>(band.Child);
        var bandBounds = BoundsIn(window, band);
        var groupContainer = Assert.IsType<StackPanel>(group.Parent);
        Assert.Equal(5, bandBounds.Top - BoundsIn(window, groupContainer).Top, 0.5);
        Assert.Equal(5, BoundsIn(window, fill).Top - bandBounds.Bottom, 0.5);
        Assert.All(new[] { fill, band }, surface =>
        {
            Assert.Equal(BoundsIn(window, header).Left, BoundsIn(window, surface).Left, 0.5);
            Assert.Equal(BoundsIn(window, header).Right, BoundsIn(window, surface).Right, 0.5);
        });
        Assert.All(new[] { grid, bandGrid }, columns =>
        {
            Assert.Equal(BoundsIn(window, headerGrid).Left, BoundsIn(window, columns).Left, 0.5);
            Assert.Equal(BoundsIn(window, headerGrid).Right, BoundsIn(window, columns).Right, 0.5);
        });
        return bandGrid;
    }

    private static void AssertRowColumnsAligned(Window window, Grid grid, Border indicator, Button[] headerButtons)
    {
        Assert.All(headerButtons, button =>
        {
            var text = Assert.Single(grid.Children.OfType<TextBlock>(), cell => Grid.GetColumn(cell) == Grid.GetColumn(button));
            var label = Assert.IsType<TextBlock>(Assert.IsType<StackPanel>(button.Content).Children[0]);
            Assert.Equal(BoundsIn(window, label).Left + label.Padding.Left,
                BoundsIn(window, text).Left + text.Padding.Left, 0.5);
            Assert.Equal(BoundsIn(window, text).Center.Y, BoundsIn(window, indicator).Center.Y, 0.5);
        });
    }

    private static Rect BoundsIn(Window window, Control control) =>
        new(control.TranslatePoint(default, window)!.Value, control.Bounds.Size);

    [AvaloniaFact]
    public async Task VersionSelectorShowsItsLongestOptionInFullAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateSelection();
        var window = new NotchExportSelectionWindow { DataContext = viewModel };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var selector = Assert.IsType<ComboBox>(window.FindControl<ComboBox>("VersionSelector"));
            var label = Assert.Single(selector.GetVisualDescendants().OfType<TextBlock>(),
                static text => text.Text == "All versions");
            var needed = new TextBlock { Text = label.Text, FontSize = label.FontSize, FontFamily = label.FontFamily };
            needed.Measure(Size.Infinity);
            Assert.True(label.Bounds.Width >= needed.DesiredSize.Width,
                $"label width {label.Bounds.Width}, text needs {needed.DesiredSize.Width}");
        }
        finally
        {
            window.Close();
        }
    }

    private static NotchExportSelectionViewModel CreateSelection() => new(new NotchTable(
    [
        new NotchTableRow(0, 9, 100, 200, new NotchV22Node(9, 95, 10, 5, 65535, 0, 0), "first transfer"),
        new NotchTableRow(1, 12, 101, 201, new NotchV22Node(12, 90, 13, 10, 65535, 0, 0), "second transfer"),
    ]));

    private static NotchExportColumnFilterDialogViewModel CreateColumnFilter() =>
        new(NotchExportColumnFilterField.Diff, "Diff",
        [
            new NotchExportColumnFilterOptionViewModel("9", "9", true),
            new NotchExportColumnFilterOptionViewModel("12", "12", true),
        ]);

    private static IEnumerable<string?> VisibleText(Control root) =>
        root.GetVisualDescendants().OfType<Control>().Where(static control => control.IsEffectivelyVisible)
            .Select(static control => control switch
            {
                SelectableTextBlock text => text.Text,
                TextBlock text => text.Text,
                _ => null,
            }).Where(static text => text is not null);

    private static void AssertFooter(Window window, string[] expected)
    {
        var apply = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            static button => button.Classes.Contains("actionPrimary"));
        Assert.Equal("Apply", apply.Content);
        var footer = Assert.IsType<Grid>(apply.Parent);
        Assert.Equal(HorizontalAlignment.Right, footer.HorizontalAlignment);
        Assert.Equal(expected, footer.Children.OfType<Button>().Select(static button => button.Content));
        Assert.True(Grid.GetColumn(footer.Children.OfType<Button>().Single(static button => button.Content as string == "Cancel"))
            < Grid.GetColumn(apply));
    }
}
