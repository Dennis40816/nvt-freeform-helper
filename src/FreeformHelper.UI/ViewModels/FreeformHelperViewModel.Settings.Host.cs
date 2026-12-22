// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private FwAssignmentSettingsViewModel FwAssignmentSettings => IndexMapping.Assignment.Settings;

    private SettingsStateViewModel SettingsState => Matching.SettingsState;

    private static decimal NormalizeLineOpacity(double value) => SettingsStateViewModel.NormalizeLineOpacity(value);

    /// <summary>
    /// Gets or sets a value indicating whether to display CAD Output FW Diff overlay hints on canvas.
    /// </summary>
    public bool ShowDiffIndexOverlay
    {
        get => FwAssignmentSettings.ShowDiffIndexOverlay;
        set => FwAssignmentSettings.ShowDiffIndexOverlay = value;
    }

    /// <summary>
    /// Gets or sets the summary text for current CAD Output FW Diff assignment policy.
    /// </summary>
    public string CadOutputFwDiffAssignmentSummary
    {
        get => FwAssignmentSettings.CadOutputFwDiffAssignmentSummary;
        set => FwAssignmentSettings.CadOutputFwDiffAssignmentSummary = value;
    }

    /// <summary>
    /// Gets or sets the CAD id used as diff idx start anchor.
    /// Use -1 to indicate "first CAD in scan order".
    /// </summary>
    public decimal CadOutputFwDiffIndexAnchorCadId
    {
        get => FwAssignmentSettings.CadOutputFwDiffIndexAnchorCadId;
        set => FwAssignmentSettings.CadOutputFwDiffIndexAnchorCadId = value;
    }

    /// <summary>
    /// Gets or sets the CAD auto CAD Output FW Diff assignment mode.
    /// </summary>
    public CadOutputFwDiffAutoMode CadOutputFwDiffAutoMode
    {
        get => FwAssignmentSettings.CadOutputFwDiffAutoMode;
        set => FwAssignmentSettings.CadOutputFwDiffAutoMode = value;
    }

    /// <summary>
    /// Gets or sets the starting expected diff idx value for CAD scan-order indexing.
    /// </summary>
    public decimal CadOutputFwDiffIndexStart
    {
        get => FwAssignmentSettings.CadOutputFwDiffIndexStart;
        set => FwAssignmentSettings.CadOutputFwDiffIndexStart = value;
    }
}
