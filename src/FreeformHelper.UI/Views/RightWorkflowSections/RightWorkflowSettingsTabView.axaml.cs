using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Views.RightWorkflowSections;

public sealed partial class RightWorkflowSettingsTabView : UserControl
{
    public event EventHandler<OpenSettingsRequestedEventArgs>? OpenSettingsRequested;

    public RightWorkflowSettingsTabView()
    {
        InitializeComponent();
        ExpandedStepScroll.Attach(this, FindExpandedBlock);
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OnStepOpenSettingsRequested(object? sender, OpenSettingsRequestedEventArgs e)
    {
        OpenSettingsRequested?.Invoke(this, e);
    }

    private void OpenSettingsButton_Click(object? sender, RoutedEventArgs e) =>
        SettingsSectionLink.Raise(this, sender, OpenSettingsRequested);

    private Control? FindExpandedBlock(FreeformHelperViewModel vm, string? propertyName) => propertyName switch
    {
        nameof(FreeformHelperViewModel.IsStep2Expanded) when vm.IsStep2Expanded => Step2Block as Control,
        nameof(FreeformHelperViewModel.IsStep3Expanded) when vm.IsStep3Expanded => Step3Block as Control,
        nameof(FreeformHelperViewModel.IsStep5Expanded) when vm.IsStep5Expanded => Step5Block as Control,
        _ => null
    };
}
