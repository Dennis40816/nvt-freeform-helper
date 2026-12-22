using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Views.RightWorkflowSections;

public sealed partial class RightWorkflowSettingsTabView : UserControl
{
    public RightWorkflowSettingsTabView()
    {
        InitializeComponent();
        ExpandedStepScroll.Attach(this, FindExpandedBlock);
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private Control? FindExpandedBlock(FreeformHelperViewModel vm, string? propertyName) => propertyName switch
    {
        nameof(FreeformHelperViewModel.IsStep2Expanded) when vm.IsStep2Expanded => Step2Block as Control,
        nameof(FreeformHelperViewModel.IsStep3Expanded) when vm.IsStep3Expanded => Step3Block as Control,
        nameof(FreeformHelperViewModel.IsStep5Expanded) when vm.IsStep5Expanded => Step5Block as Control,
        _ => null
    };
}
