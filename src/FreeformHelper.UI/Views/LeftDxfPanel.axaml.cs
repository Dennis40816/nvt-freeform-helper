using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Nvt.Core.Threading;

namespace FreeformHelper.UI.Views;

public partial class LeftDxfPanel : UserControl
{
    private UiEventRunner? _uiEvents => (DataContext as FreeformHelperViewModel)?.UiEvents;

    public LeftDxfPanel()
    {
        InitializeComponent();
        // A toggle button handles its own press before a handler on the button runs.
        // Listen in the tunnel phase so Ctrl+click can show only one layer.
        AddHandler(PointerPressedEvent, OnLayerTogglePointerPressedTunnel, RoutingStrategies.Tunnel);
    }

    private void OnLayerTogglePointerPressedTunnel(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is not Visual source)
        {
            return;
        }

        ToggleButton? button = source as ToggleButton ?? source.FindAncestorOfType<ToggleButton>();
        if (button?.DataContext is LayerToggle toggle &&
            button.Classes.Contains("layerToggle") &&
            DataContext is FreeformHelperViewModel viewModel &&
            LayerTogglePointerPolicy.IsSoloRequest(e.GetCurrentPoint(this).Properties.IsLeftButtonPressed, e.KeyModifiers))
        {
            viewModel.ApplyLayerSelection(toggle, soloSelect: true);
            e.Handled = true;
        }
    }

    private void UseAsReferenceLayer_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: LayerToggle row } item && DataContext is FreeformHelperViewModel vm)
        {
            vm.UseAsReferenceLayer(row);
            // A click flips the check mark; choosing the current reference layer again must keep it.
            item.SetCurrentValue(MenuItem.IsCheckedProperty, row.IsReference);
        }
    }

    private void RenameLayer_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: LayerToggle row } && DataContext is FreeformHelperViewModel vm)
        {
            row.BeginRename(vm.LayerToggles);
            // Let the flyout finish restoring focus before focusing the inline editor.
            Dispatcher.Post(() =>
            {
                var editor = this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(box => box.DataContext == row);
                editor?.Focus(NavigationMethod.Tab);
                editor?.SelectAll();
            });
        }
    }

    private void ConfirmRename_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: LayerToggle row } && DataContext is FreeformHelperViewModel vm)
        {
            vm.ConfirmLayerRename(row);
        }
    }

    private void CancelRename_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: LayerToggle row }) row.IsRenaming = false;
    }

    private void LayerRow_KeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not Control { DataContext: LayerToggle row }) return;

        if (e.Key == Key.F2 && !row.IsRenaming) RenameLayer_Click(sender, e);
        else if (e.Key == Key.Enter && row.IsRenaming) ConfirmRename_Click(sender, e);
        else if (e.Key == Key.Escape && row.IsRenaming) CancelRename_Click(sender, e);
        else return;

        e.Handled = true;
    }

    private void ShowOnlyLayer_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: LayerToggle row } && DataContext is FreeformHelperViewModel vm)
        {
            vm.ApplyLayerSelection(row, soloSelect: true);
        }
    }

    private void ResetAllDxfEditsButton_Click(object? sender, RoutedEventArgs e)
    {
        _uiEvents?.Run("Dxf.ResetAllEdits", _ => ResetAllDxfEditsAsync(), CancellationToken.None);
    }

    private async Task ResetAllDxfEditsAsync()
    {
        if (DataContext is not FreeformHelperViewModel viewModel ||
            !viewModel.DxfEdit.HasAnyCadEdits ||
            !viewModel.DxfEdit.ResetAllDxfEditsCommand.CanExecute(null))
        {
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null)
        {
            return;
        }

        var dialog = new ConfirmDialog(
            "Reset DXF edits",
            "Reset all DXF edits?",
            "Reset",
            "Cancel",
            confirmTip: "Reset all DXF edits in this project.",
            cancelTip: "Keep the current DXF edits.",
            consequenceText: "Hidden pads, duplicated pads, merged pads, layer moves, and rotations will be reset in this project.");
        var confirmed = await dialog.ShowDialog<bool>(owner);
        if (!confirmed)
        {
            return;
        }

        viewModel.DxfEdit.ResetAllDxfEditsCommand.Execute(null);
    }
}
