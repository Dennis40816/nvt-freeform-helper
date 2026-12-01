using Avalonia.Controls;
using Avalonia.Interactivity;

namespace FreeformHelper.UI.Views.WorkflowSteps;

public partial class RightWorkflowStep2View : UserControl
{
    public event EventHandler<OpenSettingsRequestedEventArgs>? OpenSettingsRequested;

    public RightWorkflowStep2View()
    {
        InitializeComponent();
    }

    private void OpenSettingsButton_Click(object? sender, RoutedEventArgs e) =>
        SettingsSectionLink.Raise(this, sender, OpenSettingsRequested);
}
