using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using FreeformHelper.UI.Logging;
using Nvt.Core.Threading;

namespace FreeformHelper.UI.Views.PadInfoSections;

public sealed partial class CadPadInfoContentView : UserControl
{
    public CadPadInfoContentView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void ExpandReasonsButton_Click(object? sender, RoutedEventArgs e)
    {
        var events = new UiEventRunner(EmergencyLogSink.Report, EmergencyLogSink.Report);
        events.Run("PadInfo.ExpandReasons", _ => ShowExpandReasonsAsync());
    }

    private async Task ShowExpandReasonsAsync()
    {
        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var dialog = new ToFullDiagnosticsWindow { DataContext = DataContext };
        await dialog.ShowDialog(owner);
    }
}
