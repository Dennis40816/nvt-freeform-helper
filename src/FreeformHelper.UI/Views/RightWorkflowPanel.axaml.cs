using Avalonia.Controls;
using Avalonia.Interactivity;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Views;

public partial class RightWorkflowPanel : UserControl
{
    public event EventHandler<OpenSettingsRequestedEventArgs>? OpenSettingsRequested;

    public RightWorkflowPanel()
    {
        InitializeComponent();
    }

    // A settings link is a button tagged with its section. Its click bubbles to here from any depth.
    private void OnButtonClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Button { Tag: SettingsWindowSection section })
        {
            OpenSettingsRequested?.Invoke(this, new OpenSettingsRequestedEventArgs(section));
        }
    }
}

public sealed class OpenSettingsRequestedEventArgs(SettingsWindowSection section) : EventArgs
{
    public SettingsWindowSection Section { get; } = section;
}
