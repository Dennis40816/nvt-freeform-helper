using Avalonia.Controls;
using Avalonia.Input;

namespace FreeformHelper.UI.Views.WorkflowSteps;

public partial class RightWorkflowStep3View : UserControl
{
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
}
