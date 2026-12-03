using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Views.RightWorkflowSections;

public sealed partial class RightWorkflowInspectorView : UserControl
{
    public event EventHandler<OpenSettingsRequestedEventArgs>? OpenSettingsRequested;
    private INotifyPropertyChanged? _observedContext;

    public RightWorkflowInspectorView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (_observedContext is not null)
            _observedContext.PropertyChanged -= OnDataContextPropertyChanged;
        base.OnDataContextChanged(e);
        _observedContext = DataContext as INotifyPropertyChanged;
        if (_observedContext is not null)
            _observedContext.PropertyChanged += OnDataContextPropertyChanged;
    }

    private void OnStepOpenSettingsRequested(object? sender, OpenSettingsRequestedEventArgs e) =>
        OpenSettingsRequested?.Invoke(this, e);

    private void OnDataContextPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DataContext is not FreeformHelperViewModel vm) return;
        var blockName = e.PropertyName switch
        {
            nameof(FreeformHelperViewModel.IsStep4Expanded) when vm.IsStep4Expanded => "Step4Block",
            nameof(FreeformHelperViewModel.IsStep6Expanded) when vm.IsStep6Expanded => "Step6Block",
            _ => null,
        };
        if (blockName is null) return;
        vm.IsRightPanelSettingsTab = false;
        Dispatcher.Post(() => this.FindControl<Control>(blockName)?.BringIntoView());
    }
}
