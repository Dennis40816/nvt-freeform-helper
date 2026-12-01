using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace FreeformHelper.UI.Views.WorkflowSteps;

public partial class RightWorkflowStep3View : UserControl
{
    public event EventHandler<OpenSettingsRequestedEventArgs>? OpenSettingsRequested;

    public RightWorkflowStep3View()
    {
        InitializeComponent();
    }

    private void AutoPlayLabel_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (AutoPlaySwitch.IsEffectivelyEnabled && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            // Move focus too, so the next Space acts on this switch and not on a guard switch focused before.
            AutoPlaySwitch.Focus(NavigationMethod.Pointer);
            AutoPlaySwitch.SetCurrentValue(ToggleSwitch.IsCheckedProperty, AutoPlaySwitch.IsChecked != true);
            e.Handled = true;
        }
    }

    private void OpenSettingsButton_Click(object? sender, RoutedEventArgs e) =>
        SettingsSectionLink.Raise(this, sender, OpenSettingsRequested);
}
