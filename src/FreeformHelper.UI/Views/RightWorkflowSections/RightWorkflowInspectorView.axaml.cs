using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Views.RightWorkflowSections;

public sealed partial class RightWorkflowInspectorView : UserControl
{
    public event EventHandler<OpenSettingsRequestedEventArgs>? OpenSettingsRequested;

    public RightWorkflowInspectorView()
    {
        AvaloniaXamlLoader.Load(this);
        ExpandedStepScroll.Attach(this, FindExpandedBlock);
    }

    private void OnStepOpenSettingsRequested(object? sender, OpenSettingsRequestedEventArgs e) =>
        OpenSettingsRequested?.Invoke(this, e);

    private Control? FindExpandedBlock(FreeformHelperViewModel vm, string? propertyName)
    {
        var blockName = propertyName switch
        {
            nameof(FreeformHelperViewModel.IsStep4Expanded) when vm.IsStep4Expanded => "Step4Block",
            nameof(FreeformHelperViewModel.IsStep6Expanded) when vm.IsStep6Expanded => "Step6Block",
            _ => null,
        };
        if (blockName is null) return null;
        vm.IsRightPanelSettingsTab = false;
        return this.FindControl<Control>(blockName);
    }
}
