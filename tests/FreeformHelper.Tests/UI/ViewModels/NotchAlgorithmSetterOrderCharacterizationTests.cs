// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Fixes the order of hooks, notifications and the write in the record-backed Notch setters.</summary>
[Collection("HeadlessUiSerial")]
public sealed class NotchAlgorithmSetterOrderCharacterizationTests
{
    // The undo hook raises CanUndo. The other names are raised by the hooks that run after the write.
    private static readonly string[] _hookNotifications =
    [
        "CanUndo", "NotchEffectiveModelSummary", "NotchToFullRuleEngineSummary", "NotchThresholdPercent",
    ];

    [Theory]
    [InlineData("EnableV21", 0, "!CanUndo ?value=True !value=False")]
    [InlineData("EnableV22", 0, "!CanUndo ?value=True !value=False")]
    [InlineData("NullValue", -1, "!CanUndo ?value=65535 !value=65534")]
    [InlineData("NotchThresholdQ7", 1, "!CanUndo ?value=0 !CanUndo ?NotchThresholdPercent !NotchThresholdPercent !value=1")]
    [InlineData("NotchThresholdQ7", -1, "!CanUndo ?value=0 ?value=-1 !value=0 !value=0")]
    [InlineData("NotchThresholdPercent", 1, "!CanUndo ?value=0 !CanUndo !value=1")]
    [InlineData("LinkNotchThresholds", 0, "!CanUndo ?value=True !value=False")]
    [InlineData("EnableToRegular", 0, "!CanUndo ?value=True !NotchEffectiveModelSummary !value=False")]
    [InlineData("EnableToFull", 0, "!CanUndo ?value=True !NotchEffectiveModelSummary !value=False")]
    [InlineData("ToFullStrictOverlapPercent", 1, "!CanUndo ?value=0.1 !value=1.1")]
    [InlineData("ToFullStrictOverlapPercent", -1, "!CanUndo ?value=0.1 ?value=-0.9 !value=0 !value=0")]
    [InlineData("EnableToFullRuleEngine", 0, "?value=True !NotchToFullRuleEngineSummary !value=False")]
    [InlineData("EnableToFullRuleTrace", 0, "?value=False !NotchToFullRuleEngineSummary !value=True")]
    [InlineData("EnableBoundaryVirtualAreaCap", 0, "?value=True !NotchEffectiveModelSummary !value=False")]
    [InlineData("BoundaryVirtualAreaCapPercent", -1, "?value=100 !NotchEffectiveModelSummary !value=99")]
    [InlineData("EnableTargetCoverageGuard", 0, "?value=True !NotchEffectiveModelSummary !value=False")]
    [InlineData("TargetCoverageCapPercent", -1, "?value=120 !NotchEffectiveModelSummary !value=119")]
    public void ChangingAValueKeepsItsHookAndNotificationOrder(string name, int delta, string expected)
    {
        var viewModel = new FreeformHelperViewModel();
        var property = typeof(FreeformHelperViewModel).GetProperty(name)!;
        var oldValue = property.GetValue(viewModel)!;
        object newValue = oldValue is bool flag ? !flag : (decimal)oldValue + delta;
        var trace = new List<string>();
        // "?" is PropertyChanging and "!" is PropertyChanged. The value shows whether the write already happened.
        void Record(string mark, string? changed)
        {
            if (changed == name)
            {
                trace.Add($"{mark}value={property.GetValue(viewModel)}");
            }
            else if (_hookNotifications.Contains(changed))
            {
                trace.Add($"{mark}{changed}");
            }
        }

        viewModel.PropertyChanging += (_, args) => Record("?", args.PropertyName);
        viewModel.PropertyChanged += (_, args) => Record("!", args.PropertyName);

        property.SetValue(viewModel, oldValue);
        Assert.Empty(trace);
        property.SetValue(viewModel, newValue);

        Assert.Equal(expected, string.Join(' ', trace));
        if (viewModel.CanUndo)
        {
            viewModel.Undo();
            Assert.Equal(oldValue, property.GetValue(viewModel));
        }
    }

    [Fact]
    public void LinkingTheThresholdsCopiesTheV21ShareAfterTheWrite()
    {
        var viewModel = new FreeformHelperViewModel { LinkNotchThresholds = false, NotchThresholdQ7 = 64m };
        Assert.NotEqual(50m, viewModel.NotchThresholdPercent);

        viewModel.LinkNotchThresholds = true;

        Assert.Equal(50m, viewModel.NotchThresholdPercent);
    }
}
