using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchExportFilterBuilderQueryTests
{
    [AvaloniaTheory]
    [InlineData("Linked", "status=linked")]
    [InlineData("No-op", "status=noop")]
    [InlineData("No CAD", "status=nocad")]
    [InlineData("Legacy", "status=legacy")]
    [InlineData("linked", "")]
    [InlineData("Unknown", "")]
    public async Task Status_UsesExactDisplayNameTokensAsync(string status, string expected)
    {
        var window = new NotchExportFilterBuilderWindow();
        var combo = window.FindControl<ComboBox>("StatusComboBox")!;
        var item = new ComboBoxItem { Content = status };
        combo.Items.Add(item);
        combo.SelectedItem = item;
        await HeadlessUiPump.FlushQueueAsync();

        Assert.Equal(expected, window.GeneratedQuery);
    }

    [AvaloniaTheory]
    [InlineData("  ic=1 diff=2  ", "ic=1 diff=2", "ic=1 diff=2")]
    [InlineData("ic=1 diff=2", "IC=1 diff=2", "\"IC=1 diff=2\"")]
    [InlineData("", "  one\ttwo  ", "\"one\ttwo\"")]
    [InlineData("", "one\u00a0two", "\"one\u00a0two\"")]
    [InlineData("", "a\"b c", "\"a\"b c\"")]
    [InlineData("", "a\"b", "a\"b")]
    [InlineData("", null, "")]
    [InlineData("", " \t ", "")]
    public async Task FuzzyText_PreservesInitialQueryAndExistingQuoteRulesAsync(string initial, string? fuzzy, string expected)
    {
        var window = new NotchExportFilterBuilderWindow();
        window.SetInitialQuery(initial);
        window.FindControl<TextBox>("FuzzyTextBox")!.Text = fuzzy;
        await HeadlessUiPump.FlushQueueAsync();

        Assert.Equal(expected, window.GeneratedQuery);
    }
}
