// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.CadEditing;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfEditViewModel
{
    // The view owns one modeless window. Do not keep it alive after the user closes it.
    private WeakReference<DxfEditChangeListViewModel>? _changeList;

    internal void CloseChangeList()
    {
        if (_changeList is null || !_changeList.TryGetTarget(out var list)) return;

        _changeList = null;
        list.Editing.Disable();
        list.CloseCommand.Execute(null);
    }

    private async Task OpenHiddenDxfEditChangeListAsync()
        => await ShowDxfEditChangeListAsync(DxfEditChangeKind.Hidden);

    private async Task OpenDuplicateDxfEditChangeListAsync()
        => await ShowDxfEditChangeListAsync(DxfEditChangeKind.Duplicate);

    private async Task OpenCombinedDxfEditChangeListAsync()
        => await ShowDxfEditChangeListAsync(DxfEditChangeKind.Combined);

    private async Task OpenMovedDxfEditChangeListAsync()
        => await ShowDxfEditChangeListAsync(DxfEditChangeKind.Moved);

    private async Task ShowDxfEditChangeListAsync(DxfEditChangeKind initialKind)
    {
        if (OpenDxfEditChangeListAsync is null)
        {
            _interaction.SetStatus("DXF edit details: dialog handler not wired.");
            return;
        }

        var viewModel = new DxfEditChangeListViewModel(
            initialKind,
            BuildDxfEditChangeEntries,
            FocusDxfEditChangeEntry,
            ApplyDxfEditChangeEntries);
        viewModel.Editing.AttachProject(this);
        _changeList = new(viewModel);
        await OpenDxfEditChangeListAsync(viewModel);
    }

    internal List<DxfEditChangeListEntry> BuildDxfEditChangeEntries()
    {
        return DxfEditChangeEntryBuilder.Build(
            _cad, _cadEdit, _combinedCad, CadDocument.IsEffectivelyHidden,
            static (left, right) => DxfEditRules.ArePolygonVerticesEquivalent(left, right));
    }

    internal void ApplyDxfEditChangeEntries(IReadOnlyList<DxfEditChangeListEntry> entries)
    {
        int[] ids = entries.Select(static entry => entry.CadPadId).ToArray();
        DxfEditChangeKind kind = entries[0].Kind;
        switch (kind)
        {
            case DxfEditChangeKind.Hidden:
            case DxfEditChangeKind.Combined:
                _actions.RestoreHiddenOrMergedPads(ids, fromHiddenRows: kind == DxfEditChangeKind.Hidden);
                break;
            case DxfEditChangeKind.Duplicate:
                // The row says which way the user asked for; Undo can change the pads under an open list.
                _actions.ToggleDuplicateEntries(ids, DxfEditChangeListViewModel.IsRehidableDuplicate(entries[0]));
                break;
            case DxfEditChangeKind.Moved:
                _actions.RestoreLayers(ids);
                break;
            case DxfEditChangeKind.Rotated:
                foreach (int id in ids)
                {
                    _actions.RestoreGeometry(id);
                }
                break;
        }
    }

    private async Task OpenRotatedDxfEditChangeListAsync()
        => await ShowDxfEditChangeListAsync(DxfEditChangeKind.Rotated);

    private void FocusDxfEditChangeEntry(DxfEditChangeListEntry entry)
        => _interaction.FocusCadPad(entry.FocusCadPadId ?? entry.CadPadId);
}
