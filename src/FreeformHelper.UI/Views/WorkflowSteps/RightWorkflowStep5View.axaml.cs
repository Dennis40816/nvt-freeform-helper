using Avalonia.Controls;
using Avalonia.Interactivity;

namespace FreeformHelper.UI.Views.WorkflowSteps;

public partial class RightWorkflowStep5View : UserControl
{
    public event EventHandler<OpenSettingsRequestedEventArgs>? OpenSettingsRequested;

    public RightWorkflowStep5View()
    {
        InitializeComponent();
    }

    private void OpenSettingsButton_Click(object? sender, RoutedEventArgs e) =>
        SettingsSectionLink.Raise(this, sender, OpenSettingsRequested);
}
