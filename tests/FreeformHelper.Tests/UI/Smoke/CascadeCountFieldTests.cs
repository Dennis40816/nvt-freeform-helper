// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Views;
using FreeformHelper.UI.Views.SettingsSections;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class CascadeCountFieldTests
{
    [AvaloniaFact]
    public void CascadeCountsKeepTheirEffectiveNumericContractInBothHosts()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var scope = new SettingsDraftTestScope();
        var draft = scope.Owner.CreateSettingsWindowViewModel();
        var row = Assert.Single(draft.CascadeIcSettings);
        row.XChannels = 3m;
        row.YChannels = 2m;
        var general = new Window { Width = 900, Height = 900, Content = new SettingsGeneralSectionView { DataContext = draft } };
        HeadlessSessionGuardAttribute.CloseAtTestEnd(general);
        general.Show();
        HeadlessUiPump.Drain(general);
        var details = new CascadeIcSettingsWindow { DataContext = draft };
        HeadlessSessionGuardAttribute.CloseAtTestEnd(details);
        details.Show();
        HeadlessUiPump.Drain(details);
        var label = Assert.Single(general.GetVisualDescendants().OfType<Nvt.Core.Avalonia.Primitives.InfoLabel>(),
            static label => label.Text == "Cascade");
        var generalCount = Assert.Single(Assert.IsType<StackPanel>(label.Parent).GetVisualDescendants().OfType<NumberScrubber>());
        var detailCounts = details.GetVisualDescendants().OfType<NumberScrubber>().ToArray();

        Assert.Equal([1m, 1m, 3m, 2m], detailCounts.Prepend(generalCount).Select(static input => input.Value));
        Assert.All(detailCounts.Prepend(generalCount), static input =>
            Assert.Equal((1m, 1_000_000m, 1m, "0"),
                (input.Minimum, input.Maximum, input.SmallChange, input.FormatString)));
    }
}
