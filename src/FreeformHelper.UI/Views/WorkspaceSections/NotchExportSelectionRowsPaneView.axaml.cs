using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FreeformHelper.UI.ViewModels;
using Nvt.Core.Threading;

namespace FreeformHelper.UI.Views.WorkspaceSections;

public partial class NotchExportSelectionRowsPaneView : UserControl
{
    private UiEventRunner? _uiEvents => (DataContext as NotchExportSelectionViewModel)?.UiEvents;

    private NotchExportSelectionViewModel? _observed;
    private Vector _rowOffset;

    public NotchExportSelectionRowsPaneView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_observed is not null)
        {
            _observed.PropertyChanging -= OnRowsChanging;
            _observed.PropertyChanged -= OnRowsChanged;
        }

        _observed = DataContext as NotchExportSelectionViewModel;
        if (_observed is not null)
        {
            _observed.PropertyChanging += OnRowsChanging;
            _observed.PropertyChanged += OnRowsChanged;
        }
    }

    private ScrollViewer? RowScroller => RowList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

    private void OnRowsChanging(object? sender, System.ComponentModel.PropertyChangingEventArgs e)
    {
        if (e.PropertyName == nameof(NotchExportSelectionViewModel.Rows) && RowScroller is { } scroller)
        {
            _rowOffset = scroller.Offset;
        }
    }

    private void OnRowsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(NotchExportSelectionViewModel.Rows))
        {
            return;
        }

        // A new item list moves the view. Put it back after the list is laid out.
        var offset = _rowOffset;
        Dispatcher.Post(
            () =>
            {
                if (RowScroller is { } scroller)
                {
                    scroller.Offset = offset;
                }
            },
            DispatcherPriority.Background);
    }

    private void InspectRow_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            (e.Source is Control source &&
             (source is CheckBox || source.GetVisualAncestors().OfType<CheckBox>().Any())))
        {
            return;
        }

        if (DataContext is NotchExportSelectionViewModel viewModel &&
            sender is Control { DataContext: NotchExportRowItemViewModel row } target)
        {
            viewModel.SelectPreviewRowCommand.Execute(row);
            target.GetVisualAncestors().OfType<ListBoxItem>().FirstOrDefault()?.Focus();
            e.Handled = true;
        }
    }

    private void OpenHeaderFilterButton_Click(object? sender, RoutedEventArgs e)
    {
        var key = (sender as Control)?.Tag?.ToString();
        _uiEvents?.Run("NotchExport.RowsHeaderFilter", _ => OpenHeaderFilterAsync(key), CancellationToken.None);
    }

    private async Task OpenHeaderFilterAsync(string? key)
    {
        if (DataContext is not NotchExportSelectionViewModel viewModel)
        {
            return;
        }

        if (!viewModel.TryBuildColumnFilterDialog(key, out var dialogViewModel) || dialogViewModel is null)
        {
            return;
        }

        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return;
        }

        var dialog = new NotchExportColumnFilterWindow
        {
            DataContext = dialogViewModel,
        };

        var confirmed = await dialog.ShowDialog<bool>(owner);
        if (!confirmed)
        {
            return;
        }

        viewModel.ApplyColumnFilterSelection(
            dialogViewModel.Field,
            dialogViewModel.GetSelectedKeys(),
            dialogViewModel.GetAllKeys());
    }
}
