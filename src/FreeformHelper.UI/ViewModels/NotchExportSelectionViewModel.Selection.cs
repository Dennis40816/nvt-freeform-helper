using System.ComponentModel;
using FreeformHelper.Application.Services;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class NotchExportSelectionViewModel
{
    private void RebuildVisibleRows()
    {
        var selectedBefore = SelectedRow;
        var snapshot = NotchExportSelectionProjectionBuilder.Build(
            _allRows,
            BuildProjectionFilterState(),
            _workspaceCadIds,
            _workspaceRegularIndices);

        ApplyVisibleRows(snapshot.VisibleRows);
        ApplyIcGroups(snapshot.IcGroups);
        ApplyWorkspaceLinkedRows(snapshot.WorkspaceLinkedRows);
        ApplyProjectedSelectedRow(selectedBefore, snapshot);
        _filterViewState = snapshot.FilterViewState;

        UpdateCounts();
        OnPropertyChanged(nameof(SelectedRowPositionText));
        NotifyProjectionViewStateChanged();
    }

    private void SetViewFilterMode(NotchExportRowDisplayMode mode)
    {
        var current = SelectedRowDisplayModeOption.Value;
        if (current == mode && mode != NotchExportRowDisplayMode.AllRows)
        {
            SetRowDisplayMode(NotchExportRowDisplayMode.AllRows);
            return;
        }

        SetRowDisplayMode(mode);
    }

    private void SetRowDisplayMode(NotchExportRowDisplayMode mode)
    {
        var option = RowDisplayModeOptions.FirstOrDefault(item => item.Value == mode);
        if (string.IsNullOrWhiteSpace(option.Display))
        {
            return;
        }

        if (!Equals(SelectedRowDisplayModeOption, option))
        {
            SelectedRowDisplayModeOption = option;
        }
    }

    private NotchExportIcGroupViewModel CreateGroup(int icIndex, IReadOnlyList<NotchExportRowItemViewModel> rows)
    {
        var group = new NotchExportIcGroupViewModel(
            icIndex,
            rows,
            onSelectAll: () => SetGroupSelection(icIndex, true),
            onSelectNone: () => SetGroupSelection(icIndex, false));
        _groupByIcIndex[icIndex] = group;
        return group;
    }

    private void SetGroupSelection(int icIndex, bool selected)
    {
        if (!_groupByIcIndex.TryGetValue(icIndex, out var group))
        {
            return;
        }

        ChangeRowSelections(() => NotchExportSelectionRowSelectionService.SetGroupSelection(group.Rows, selected));
    }

    private void SelectPreviewRow(NotchExportRowItemViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        if (ReferenceEquals(SelectedRow, row))
        {
            NotifyPreviewRowChanged(row);
            return;
        }

        SelectedRow = row;
    }

    private void UseShownOnly()
    {
        ChangeRowSelections(() => NotchExportSelectionRowSelectionService.SelectVisibleOnly(_allRows, Rows));
    }

    private void ChangeRowSelections(Action change)
    {
        // Finish iterating the visible rows before the selected-only filter removes any of them.
        using (_batchSelection.Enter())
        {
            change();
        }

        RefreshSelection();
    }

    private void RefreshSelection()
    {
        if (ShowSelectedOnly)
        {
            RebuildVisibleRows();
        }
        else
        {
            UpdateCounts();
        }
    }

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(NotchExportRowItemViewModel.IsSelected) ||
            sender is not NotchExportRowItemViewModel row || _updatingSelection.IsActive)
        {
            return;
        }

        using (_updatingSelection.Enter())
        {
            foreach (var member in _selectionGroups[row.SelectionKey])
            {
                member.IsSelected = row.IsSelected;
            }
        }

        if (!_batchSelection.IsActive)
        {
            RefreshSelection();
        }

        if (NotchExportSelectionSelectedRowService.ShouldAutoSelectRowFromSelectionToggle(SelectedRow, row, Rows))
        {
            SelectedRow = row;
        }
    }

    private void UpdateCounts()
    {
        _summarySnapshot = NotchExportSelectionSummaryProjector.Build(
            _allRows,
            Rows,
            SelectedVersionOption.Value,
            out NotchExportRowItemViewModel[] selectedRows);
        var source = _sourceTable.ToFullCoverageAudit;
        _coverage = _summarySnapshot.SelectedCount == _allRows.Count || source.ExpectedTargets.Count == 0
            ? source
            : NotchExportRowSelectionPolicy.EvaluateCoverage(
                source.BucketCount, source.ExpectedTargets, selectedRows.Select(static row => row.Row));
        SelectedCount = _summarySnapshot.SelectedCount;
        foreach (var group in IcGroups)
        {
            group.UpdateCounts();
        }

        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(V22RowCount));
        OnPropertyChanged(nameof(TransferRowCount));
        OnPropertyChanged(nameof(WarningRowCount));
        OnPropertyChanged(nameof(LegacyRowCount));
        OnPropertyChanged(nameof(CadLinkedRowCount));
        OnPropertyChanged(nameof(CadMissingRowCount));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(HiddenSelectedRowCount));
        OnPropertyChanged(nameof(HasHiddenSelectedRows));
        OnPropertyChanged(nameof(HiddenSelectedRowsHintText));
        OnPropertyChanged(nameof(DistributionText));
        OnPropertyChanged(nameof(ExportButtonText));
        OnPropertyChanged(nameof(AreAllVisibleRowsSelected));
        NotifyDisplayCountsChanged();
    }

    private void NotifyProjectionViewStateChanged()
    {
        OnPropertyChanged(nameof(HasSearchKeyword));
        OnPropertyChanged(nameof(IsRowColumnFilterActive));
        OnPropertyChanged(nameof(IsIcColumnFilterActive));
        OnPropertyChanged(nameof(IsDiffColumnFilterActive));
        OnPropertyChanged(nameof(IsMatchColumnFilterActive));
        OnPropertyChanged(nameof(IsMappingColumnFilterActive));
        OnPropertyChanged(nameof(IsStatusColumnFilterActive));
        OnPropertyChanged(nameof(HasSearchFilterChip));
        OnPropertyChanged(nameof(SearchFilterChipText));
        OnPropertyChanged(nameof(HasModeFilterChip));
        OnPropertyChanged(nameof(ModeFilterChipText));
        OnPropertyChanged(nameof(HasSelectionFilterChip));
        OnPropertyChanged(nameof(SelectionFilterChipText));
        OnPropertyChanged(nameof(HasHeaderFilterChip));
        OnPropertyChanged(nameof(HeaderFilterChipText));
        OnPropertyChanged(nameof(HasNoActiveFilterChips));
        OnPropertyChanged(nameof(HasResettableViewFilters));
    }

    private void ApplyVisibleRows(IReadOnlyList<NotchExportRowItemViewModel> visibleRows)
    {
        _rows.Clear();
        foreach (var row in visibleRows)
        {
            _rows.Add(row);
        }
    }

    private void ApplyIcGroups(IReadOnlyList<NotchExportSelectionIcGroupProjection> groups)
    {
        _icGroups.Clear();
        _groupByIcIndex.Clear();
        foreach (var row in _allRows)
        {
            row.VisibleGroup = null;
        }
        foreach (var group in groups)
        {
            var viewModel = CreateGroup(group.IcIndex, group.Rows);
            _icGroups.Add(viewModel);
        }

        int? previousIc = null;
        foreach (var row in Rows)
        {
            if (previousIc != row.Row.IcIndex)
            {
                row.VisibleGroup = _groupByIcIndex[row.Row.IcIndex];
            }

            previousIc = row.Row.IcIndex;
        }
    }

    private void ApplyProjectedSelectedRow(
        NotchExportRowItemViewModel? selectedBefore,
        NotchExportSelectionProjectionSnapshot snapshot)
    {
        using (_suppressPreviewCallback.Enter())
        {
            SelectedRow = NotchExportSelectionSelectedRowService.ResolveProjectedSelectedRow(
                selectedBefore,
                snapshot.VisibleRows,
                snapshot.WorkspaceLinkedRows);
        }
    }
}
