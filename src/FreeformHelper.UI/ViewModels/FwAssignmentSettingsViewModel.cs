// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns the FW assignment settings of the index assignment owner: their setter transitions, anchor commit, load and write.</summary>
// UI thread only. The root properties forward here under the same names, so the caller name is the name the bindings listen to.
internal sealed class FwAssignmentSettingsViewModel(
    IndexAssignmentInputs inputs,
    IndexAssignmentPorts ports,
    IndexMappingEffects effects,
    IndexMappingNotifications notifications,
    IReadOnlyDictionary<int, int> icIndexByCadId)
{
    private FwDiffAssignmentSettings _values = FwDiffAssignmentSettings.Initial;

    public bool ShowDiffIndexOverlay
    {
        get => _values.ShowDiffIndexOverlay;
        set => SetTracked(_values with { ShowDiffIndexOverlay = value }, before => _values with { ShowDiffIndexOverlay = before.ShowDiffIndexOverlay },
            "Toggle CAD Output FW Diff overlay");
    }

    public string CadOutputFwDiffAssignmentSummary
    {
        get => _values.CadOutputFwDiffAssignmentSummary;
        set => Set(_values with { CadOutputFwDiffAssignmentSummary = value });
    }

    public decimal CadOutputFwDiffIndexStart
    {
        get => _values.CadOutputFwDiffIndexStart;
        set => SetTracked(_values with { CadOutputFwDiffIndexStart = value }, before => _values with { CadOutputFwDiffIndexStart = before.CadOutputFwDiffIndexStart },
            "CAD Output FW Diff start", ApplyStart);
    }

    public CadOutputFwDiffAutoMode CadOutputFwDiffAutoMode
    {
        get => _values.CadOutputFwDiffAutoMode;
        set => SetTracked(_values with { CadOutputFwDiffAutoMode = value }, before => _values with { CadOutputFwDiffAutoMode = before.CadOutputFwDiffAutoMode },
            "CAD Output FW Diff auto mode", PublishModeOption);
    }

    // -1 means the first CAD in scan order.
    public decimal CadOutputFwDiffIndexAnchorCadId
    {
        get => _values.CadOutputFwDiffIndexAnchorCadId;
        set => SetTracked(_values with { CadOutputFwDiffIndexAnchorCadId = value }, before => _values with { CadOutputFwDiffIndexAnchorCadId = before.CadOutputFwDiffIndexAnchorCadId },
            "CAD Output FW Diff anchor", ApplyAnchor);
    }

    // The caller holds the settings-loading scope, so these writes record no edit and commit no anchor.
    public void Load(IndexMappingSettings settings)
    {
        CadOutputFwDiffIndexStart = settings.CadOutputFwDiffStartIndex;
        CadOutputFwDiffAutoMode = settings.CadOutputFwDiffAutoMode;
        var project = inputs.Project();
        CadOutputFwDiffIndexAnchorCadId = project.CadOutputFwDiffIndexAnchorCadPadByIc.Values
            .Append(project.CadOutputFwDiffIndexAnchorCadPadId ?? -1).First();
    }

    public void Write(IndexMappingSettings settings)
    {
        settings.CadOutputFwDiffStartIndex = FreeformHelperViewModel.ClampToInt(CadOutputFwDiffIndexStart, 0, 1_000_000);
        settings.CadOutputFwDiffAutoMode = CadOutputFwDiffAutoMode;
    }

    public bool TryCommitAnchor()
    {
        var project = inputs.Project();
        if (CadOutputFwDiffIndexAnchorCadId < 0)
        {
            project.CadOutputFwDiffIndexAnchorCadPadByIc.Clear();
            project.CadOutputFwDiffIndexAnchorCadPadId = null;
            effects.Status("CAD Output FW Diff anchor cleared for all ICs.");
            return true;
        }

        var cadId = FreeformHelperViewModel.ClampToInt(CadOutputFwDiffIndexAnchorCadId, 0, 2_000_000_000);
        if (!icIndexByCadId.TryGetValue(cadId, out var icIndex))
        {
            ResetAnchorSelection();
            effects.Status($"CAD Output FW Diff anchor ignored: CAD {cadId} is not visible.");
            return false;
        }

        project.CadOutputFwDiffIndexAnchorCadPadByIc[icIndex] = cadId;
        project.CadOutputFwDiffIndexAnchorCadPadId = null;
        effects.Status($"CAD Output FW Diff anchor saved: IC {icIndex + 1} -> CAD {cadId}.");
        return true;
    }

    // Clears the selection only. The anchors stored in the project stay as they are.
    public void ResetAnchorSelection()
    {
        using (ports.Suppression.EnterDxfIndexAnchorChange())
        using (ports.SuppressUndo())
        {
            CadOutputFwDiffIndexAnchorCadId = -1;
        }
    }

    // The undo restores one setting. Later edits of the other settings stay.
    private void SetTracked(FwDiffAssignmentSettings next, Func<FwDiffAssignmentSettings, FwDiffAssignmentSettings> restore,
        string undoDescription, Action? apply = null, [CallerMemberName] string propertyName = "")
    {
        if (_values == next) return;
        var before = _values;
        effects.PushUndo(() => SetTracked(restore(before), restore, undoDescription, apply, propertyName), undoDescription);
        Set(next, apply, propertyName);
    }

    private void Set(FwDiffAssignmentSettings next, Action? apply = null, [CallerMemberName] string propertyName = "")
    {
        if (_values == next) return;
        notifications.Changing(propertyName);
        _values = next;
        apply?.Invoke();
        notifications.Changed(propertyName);
    }

    private void ApplyStart()
    {
        if (ports.Suppression.IsSettingsLoadingActive) return;
        var clamped = Math.Clamp(CadOutputFwDiffIndexStart, 0, 1_000_000);
        if (clamped != CadOutputFwDiffIndexStart)
        {
            using (ports.SuppressUndo()) CadOutputFwDiffIndexStart = clamped;
            return;
        }

        ports.ApplySettings(nameof(CadOutputFwDiffIndexStart), true);
    }

    private void PublishModeOption()
    {
        if (ports.Suppression.IsCadOutputFwDiffAutoModeSelectionSyncActive) return;
        using (ports.Suppression.EnterCadOutputFwDiffAutoModeSelectionSync())
        {
            notifications.Changed(nameof(FreeformHelperViewModel.SelectedCadOutputFwDiffAutoModeOption));
        }
    }

    private void ApplyAnchor()
    {
        if (ports.Suppression.IsSettingsLoadingActive || ports.Suppression.IsDxfIndexAnchorChangeActive) return;
        var clamped = Math.Clamp(CadOutputFwDiffIndexAnchorCadId, -1, 2_000_000_000);
        if (clamped != CadOutputFwDiffIndexAnchorCadId)
        {
            using (ports.SuppressUndo()) CadOutputFwDiffIndexAnchorCadId = clamped;
            return;
        }

        ports.ApplySettings(nameof(CadOutputFwDiffIndexAnchorCadId), TryCommitAnchor());
    }
}
