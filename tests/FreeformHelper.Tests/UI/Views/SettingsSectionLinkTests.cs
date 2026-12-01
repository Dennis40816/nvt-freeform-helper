using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SettingsSectionLinkTests
{
    [AvaloniaTheory]
    [InlineData("step3notchcompensation", SettingsWindowSection.Step3NotchCompensation)]
    [InlineData("STEP3NOTCHCOMPENSATION", SettingsWindowSection.Step3NotchCompensation)]
    [InlineData("sTeP3NoTcHcOmPeNsAtIoN", SettingsWindowSection.Step3NotchCompensation)]
    [InlineData("invalid", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void TagRaisesOneRequestWithTheOriginalOwner(string? tag, SettingsWindowSection? expected)
    {
        var owner = new object();
        var source = new Button { Tag = tag };
        var requests = new List<(object? Sender, SettingsWindowSection? Section)>();

        SettingsSectionLink.Raise(owner, source, (sender, e) => requests.Add((sender, e.Section)));

        var request = Assert.Single(requests);
        Assert.Same(owner, request.Sender);
        Assert.Equal(expected, request.Section);
    }
}
