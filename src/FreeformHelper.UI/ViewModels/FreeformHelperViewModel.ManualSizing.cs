using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.UI.ViewModels.Sizing;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private ManualSizingOwner ManualSizing => Matching.ManualSizing;

    private ManualSizingOwner CreateManualSizingOwner() => new(new ManualSizingPorts(
        Matching.ReadGrid,
        () => Matching.XChannels,
        () => Matching.YChannels,
        () => Matching.ActiveAreaWidth,
        () => Matching.ActiveAreaHeight,
        new ManualInputPorts(
            OnPropertyChanging,
            OnPropertyChanged,
            () => _isLoadingSettings,
            () => _settingsSuppression.IsManualSizingApplyActive,
            TrackUndo,
            TrackUndo),
        new ManualRangePorts(
            Matching.TryParseRowRange,
            Matching.TryParseColRange,
            IndexRangeText.Format,
            Matching.ToDisplayRow,
            MatchingWorkspaceViewModel.EvaluateManualRange,
            () => _selectionCoordinator.ClearSelection(CanvasHost),
            SyncSelectionFromManualRange),
        new SizingEditPorts(
            () => ApplyUiToSettings(_projectFile.Settings, markUnsaved: false),
            ApplySizingMutation,
            ResetSizingMutation,
            () => _cadPadCustomValues,
            PushUndo,
            TriggerGridRebuildAsync,
            () => _selection.SuppressClearOnRebuild = true,
            MarkUnsaved,
            SetStatus,
            (message, args) => _logger.Debug(CultureInfo.InvariantCulture, message, args),
            (message, args) => _logger.Info(CultureInfo.InvariantCulture, message, args),
            (message, args) => _logger.Warn(CultureInfo.InvariantCulture, message, args))));

    private void UpdateManualRangeStatus() => ManualSizing.UpdateManualRangeStatus();

    private void SyncSelectionFromManualRange(IReadOnlyList<int> rows, IReadOnlyList<int> cols)
    {
        if (_grid is null)
        {
            return;
        }

        _selectionCoordinator.SelectRegularRange(_grid, rows, cols, CanvasHost);
    }
}
