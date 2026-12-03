using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    /// <summary>
    /// Updates the list of layer toggles in the UI based on the layers found in the imported CAD data.
    /// </summary>
    /// <param name="cad">The <see cref="CadPadSet"/> containing the layers.</param>
    private void UpdateLayerToggles(CadPadSet cad)
    {
        var snapshot = BuildCadLayerUiSnapshot(cad, layerSelections: null);
        ApplyCadLayerUiSnapshot(snapshot);
    }

    private bool ApplyRegularSourceLayerAutoHidePolicy(bool filterCadPads = true)
    {
        if (RegularSourceMode != RegularSourceMode.FromDxfLayer)
        {
            return false;
        }

        var regularLayer = SelectedRegularSourceLayerOption?.Name;
        if (string.IsNullOrWhiteSpace(regularLayer))
        {
            return false;
        }

        var target = LayerToggles.FirstOrDefault(toggle =>
            string.Equals(toggle.Name, regularLayer, StringComparison.OrdinalIgnoreCase));
        if (target is null || !target.IsSelected)
        {
            return false;
        }

        using (_settingsSuppression.EnterLayerToggleChange())
        {
            target.IsSelected = false;
        }

        if (!_isLoadingSettings)
        {
            MarkUnsaved();
        }

        if (filterCadPads)
        {
            FilterCadPadsByLayer();
        }

        DxfEdit.RefreshLayerCategoryRows();
        _logger.Info(CultureInfo.InvariantCulture, "Auto-hidden regular source layer from CAD view: {0}", regularLayer);
        return true;
    }

    private void RefreshDxfRegularSourceHint()
    {
        if (RegularSourceMode != RegularSourceMode.FromDxfLayer)
        {
            DxfRegularSourceHint = string.Empty;
            return;
        }

        var layerName = SelectedRegularSourceLayerOption?.Name;
        var x = Math.Max(1, (int)Math.Round(XChannels));
        var y = Math.Max(1, (int)Math.Round(YChannels));
        var cascade = Math.Max(1, (int)Math.Round(CascadeNum));
        var source = GridSourceRules.ValidateDxfLayer(_cad, layerName, CadDocument.BuildEffectiveHiddenIds(), x, y, cascade);
        DxfRegularSourceHint = source.State switch
        {
            DxfRegularSourceState.MissingDxf => "DXF regular source: load DXF first.",
            DxfRegularSourceState.MissingLayer => "DXF regular source: select a regular layer.",
            DxfRegularSourceState.NoVisiblePads => $"Regular layer '{layerName}' has no visible pads.",
            DxfRegularSourceState.CountMismatch => source.MismatchHint!,
            _ => $"Regular layer '{layerName}': pads={source.Pads!.Count}, matches X*Y={x}*{y}.",
        };
    }

    private void InitializeLayerSelectionOptions()
    {
        using (_settingsSuppression.EnterBoundLayerSelectionChange())
        {
            BoundLayerOptions.Add(new BoundLayerOption(null, "Auto (visible layers)"));
            SelectedBoundLayerOption = BoundLayerOptions[0];
        }
        using (_settingsSuppression.EnterRegularSourceLayerSelectionChange())
        {
            RegularSourceLayerOptions.Add(new RegularSourceLayerOption(null, "Select layer"));
            SelectedRegularSourceLayerOption = RegularSourceLayerOptions[0];
        }
    }
}
