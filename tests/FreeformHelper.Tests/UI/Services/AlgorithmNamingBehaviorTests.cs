// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;
using FreeformHelper.UI.Converters;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class AlgorithmNamingBehaviorTests
{
    [Fact]
    public void DisplayConversion_PreservesTheRawRuntimeMessageAndFirmwareTokens()
    {
        const string raw = "Notch 2.2 preview: selected CAD has no effective To Full result.";
        var converter = new AlgorithmNameConverter();
        Assert.Equal("Notch 2.2 preview: selected CAD has no effective Expand to empty result.",
            converter.Convert(raw, typeof(string), null, CultureInfo.InvariantCulture));
        Assert.Contains("To Full", raw, StringComparison.Ordinal);
        const string payload = "CONTINUATION NHC_COMBINE anchor_diff=4, combine=120, toRegular=100, toFull=120";
        Assert.Equal(payload, converter.Convert(payload, typeof(string), null, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void FormatDirectionSuffix_IsLimitedToTheFormatPicker()
    {
        var converter = new AlgorithmNameConverter();
        const string label = "C v2.1 (.c)";
        Assert.Equal("C V2.1 (per target) (.c)",
            converter.Convert(label, typeof(string), "Format", CultureInfo.InvariantCulture));
        Assert.Equal(label, converter.Convert(label, typeof(string), null, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void DisplayConversion_RetainsInspectorClassificationAndEmphasis()
    {
        var entry = new PadInspectorRuleTraceEntry("To Full", "Enabled", "To Full ratio: 120%");
        var section = Assert.Single(PadInspectorTraceSectionProjector.BuildRuleTraceSections([entry]));
        Assert.Equal("Notch compute", section.Title);
        Assert.True(section.Lines[0].IsEmphasized);
        Assert.Equal(PadInspectorLineTone.Key, section.Lines[0].Tone);
        Assert.Equal("Expand to empty", section.Lines[0].Label);
        Assert.Equal("To Full", entry.Rule);
    }

    [Fact]
    public void PadInfoRuleTrace_ShowsTheScreenNames()
    {
        var restore = new PadInspectorRuleTraceEntry(
            "To Regular", "94.1 %", "Undo NF ratio from overlap-area / regular-area sum.");
        var expand = new PadInspectorRuleTraceEntry(
            "To Full",
            "Disabled",
            $"To Full ratio: 120%{Environment.NewLine}Rule: To Full disabled by gate. (GATED)");

        Assert.Equal(
            $"Area restore  94.1 %{Environment.NewLine}Area restore ratio from overlap-area / regular-area sum.",
            PadInspectorRuleTraceFormatter.Format(restore));
        Assert.Equal(
            string.Join(
                Environment.NewLine,
                "Expand to empty  Disabled",
                "Expand to empty ratio: 120%",
                "Rule: Expand to empty disabled by gate. (GATED)"),
            PadInspectorRuleTraceFormatter.Format(expand));
    }
}
