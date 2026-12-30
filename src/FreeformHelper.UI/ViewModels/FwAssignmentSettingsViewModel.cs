// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using FreeformHelper.Application.Settings;
using FreeformHelper.UI.ViewModels.Undo;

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
        set => SetTracked(current => current with { ShowDiffIndexOverlay = value }, before => current => current with { ShowDiffIndexOverlay = before.ShowDiffIndexOverlay },
            "Toggle CAD Output FW Diff overlay");
    }

    public string CadOutputFwDiffAssignmentSummary
    {
        get => _values.CadOutputFwDiffAssignmentSummary;
        set => Set(current => current with { CadOutputFwDiffAssignmentSummary = value });
    }

    public decimal CadOutputFwDiffIndexStart
    {
        get => _values.CadOutputFwDiffIndexStart;
        set => SetTracked(current => current with { CadOutputFwDiffIndexStart = value }, before => current => current with { CadOutputFwDiffIndexStart = before.CadOutputFwDiffIndexStart },
            "CAD Output FW Diff start", ApplyStart);
    }

    public CadOutputFwDiffAutoMode CadOutputFwDiffAutoMode
    {
        get => _values.CadOutputFwDiffAutoMode;
        set => SetTracked(current => current with { CadOutputFwDiffAutoMode = value }, before => current => current with { CadOutputFwDiffAutoMode = before.CadOutputFwDiffAutoMode },
            "CAD Output FW Diff auto mode", PublishModeOption);
    }

    // -1 means the first CAD in scan order.
    public decimal CadOutputFwDiffIndexAnchorCadId
    {
        get => _values.CadOutputFwDiffIndexAnchorCadId;
        set
        {
            var selected = _values.CadOutputFwDiffIndexAnchorCadId;
            if (value == selected) return;
            // One edit changes one IC or all of them. The undo puts back the ICs that this edit changed, so
            // an anchor cleared on another IC afterwards stays cleared.
            var project = inputs.Project();
            var before = new Dictionary<int, int>(project.CadOutputFwDiffIndexAnchorCadPadByIc);
            var legacy = project.CadOutputFwDiffIndexAnchorCadPadId;
            var changed = new List<int>();
            effects.PushUndo(UndoOwner.ForDrawing(() => RestoreAnchors(selected, before, changed, legacy)), "CAD Output FW Diff anchor");
            Publish(current => current with { CadOutputFwDiffIndexAnchorCadId = value }, ApplyAnchor, nameof(CadOutputFwDiffIndexAnchorCadId));
            var after = project.CadOutputFwDiffIndexAnchorCadPadByIc;
            changed.AddRange(before.Keys.Union(after.Keys)
                .Where(ic => before.GetValueOrDefault(ic, -1) != after.GetValueOrDefault(ic, -1)));
        }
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

    public void ClearStoredAnchors()
    {
        var project = inputs.Project();
        project.CadOutputFwDiffIndexAnchorCadPadByIc.Clear();
        project.CadOutputFwDiffIndexAnchorCadPadId = null;
    }

    public bool TryCommitAnchor()
    {
        if (CadOutputFwDiffIndexAnchorCadId < 0)
        {
            ClearStoredAnchors();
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

        var project = inputs.Project();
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

    private void RestoreAnchors(decimal selected, Dictionary<int, int> before, List<int> changed, int? legacy)
    {
        var project = inputs.Project();
        foreach (var ic in changed)
        {
            if (before.TryGetValue(ic, out var cadId))
            {
                project.CadOutputFwDiffIndexAnchorCadPadByIc[ic] = cadId;
            }
            else
            {
                project.CadOutputFwDiffIndexAnchorCadPadByIc.Remove(ic);
            }
        }

        project.CadOutputFwDiffIndexAnchorCadPadId = legacy;
        using (ports.Suppression.EnterDxfIndexAnchorChange())
        using (ports.SuppressUndo())
        {
            // A selection whose anchor was cleared since then would block setting that anchor again.
            var stored = project.CadOutputFwDiffIndexAnchorCadPadByIc.Values.Any(cadId => cadId == selected) || legacy == selected;
            CadOutputFwDiffIndexAnchorCadId = stored ? selected : -1;
        }

        ports.ApplySettings(nameof(CadOutputFwDiffIndexAnchorCadId), true);
    }

    // The undo restores one setting. Later edits of the other settings stay.
    private void SetTracked(Func<FwDiffAssignmentSettings, FwDiffAssignmentSettings> change,
        Func<FwDiffAssignmentSettings, Func<FwDiffAssignmentSettings, FwDiffAssignmentSettings>> restore,
        string undoDescription, Action? apply = null, [CallerMemberName] string propertyName = "")
    {
        if (change(_values) == _values) return;
        var before = _values;
        Action undo = () => SetTracked(restore(before), restore, undoDescription, apply, propertyName);
        effects.PushUndo(propertyName == nameof(CadOutputFwDiffIndexAnchorCadId) ? UndoOwner.ForDrawing(undo) : undo, undoDescription);
        Publish(change, apply, propertyName);
    }

    private void Set(Func<FwDiffAssignmentSettings, FwDiffAssignmentSettings> change, [CallerMemberName] string propertyName = "")
    {
        if (change(_values) != _values) Publish(change, apply: null, propertyName);
    }

    // The change applies to the values after the notification, so a write made by a subscriber stays.
    private void Publish(Func<FwDiffAssignmentSettings, FwDiffAssignmentSettings> change, Action? apply, string propertyName)
    {
        notifications.Changing(propertyName);
        _values = change(_values);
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
