// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Fixes the order of callbacks, notifications and the write in the record-backed DXF edit setters.</summary>
[Collection("HeadlessUiSerial")]
public sealed class DxfEditSetterOrderCharacterizationTests
{
    // Raised by the change callbacks and by the view model's own follow-up notifications.
    private static readonly string[] _followingNotifications =
    [
        "IsDxfEditRotationLayerScope", "CanRotateSelectedCadPads", "DxfRotationScopeHint",
    ];

    private const string PanelCallback = "!CanRotateSelectedCadPads !DxfRotationScopeHint !IsDxfEditRotationLayerScope";

    [Theory]
    [InlineData("RelayeredCadPadCount", "?value=0 !value=1")]
    [InlineData("RotatedCadPadCount", "?value=0 !value=1")]
    [InlineData("DxfEditTargetLayerName", $"?value= {PanelCallback} !value=OTHER")]
    [InlineData("SelectedDxfEditRotationScopeOption",
        $"?value=SelectedPads !IsDxfEditRotationLayerScope {PanelCallback} !value=TargetLayer !DxfRotationScopeHint")]
    [InlineData("DxfEditRotationLayerName", $"?value= {PanelCallback} !value=OTHER !DxfRotationScopeHint")]
    [InlineData("DxfEditNewLayerName", $"?value= {PanelCallback} !value=OTHER")]
    [InlineData("DxfEditRotationDegrees", $"?value=90 {PanelCallback} !value=91")]
    [InlineData("IsDxfEditAdvancedPanelExpanded", "?value=False !value=True")]
    public void ChangingAValueKeepsItsCallbackAndNotificationOrder(string name, string expected)
    {
        var dxfEdit = new FreeformHelperViewModel().DxfEdit;
        var property = typeof(DxfEditViewModel).GetProperty(name)!;
        var oldValue = property.GetValue(dxfEdit)!;
        object newValue = oldValue switch
        {
            bool flag => !flag,
            int count => count + 1,
            decimal degrees => degrees + 1m,
            string text => text + "OTHER",
            _ => dxfEdit.DxfEditRotationScopeOptions[1],
        };
        // A callback notification raised before the write would be marked, so swapping the two fails.
        var trace = PropertyNotificationTrace.Record(dxfEdit, name,
            () => property.GetValue(dxfEdit) is DxfEditRotationScopeOption option ? option.Value : property.GetValue(dxfEdit),
            _followingNotifications,
            _ => Equals(property.GetValue(dxfEdit), oldValue) ? "@unwritten" : "");

        property.SetValue(dxfEdit, oldValue);
        Assert.Empty(trace);
        property.SetValue(dxfEdit, newValue);

        Assert.Equal(expected, string.Join(' ', trace));
    }
}
