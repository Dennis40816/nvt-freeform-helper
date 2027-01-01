// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Windows.Input;
using FreeformHelper.Application.Services;
using FreeformHelper.UI.Workspaces;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Computes header presentation from the current result and navigation owners.</summary>
internal sealed class WorkspaceNavigationPresentation(
    IWorkspaceNavigationSource source,
    IDxfWorkspace dxf,
    IMatchingWorkspace matching,
    INotchWorkspace notch,
    Action<WorkspaceWorkStep> moveToStep,
    Action<string> propertyChanged)
{
    private WorkspaceWorkStep? WorkspaceActionStep => source.HasCad
        ? source.WorkStep
        : null;

    public string WorkspacePrimaryActionText => WorkspaceActionStep switch
    {
        null => "Open DXF",
        WorkspaceWorkStep.Step1Match => "Match overlaps",
        WorkspaceWorkStep.Step2Freeform => "Detect freeform",
        _ => "Export notch…",
    };

    public ICommand WorkspacePrimaryActionCommand => WorkspaceActionStep switch
    {
        null => dxf.OpenDxfCommand,
        WorkspaceWorkStep.Step1Match => matching.MatchCommand,
        WorkspaceWorkStep.Step2Freeform => matching.AutoDetectFreeformsCommand,
        _ => notch.ExportNotchCommand,
    };

    public string WorkspaceWorkHint => WorkspaceActionStep switch
    {
        null => "Open DXF or use File > Load Project to begin.",
        WorkspaceWorkStep.Step1Match => "Geometry match",
        WorkspaceWorkStep.Step2Freeform => "Freeform tagging",
        _ => string.Empty,
    };

    public string WorkspaceWorkCaption => WorkspaceActionStep is WorkspaceWorkStep.Step1Match or WorkspaceWorkStep.Step2Freeform
        ? $"Next · Step {(WorkspaceActionStep == WorkspaceWorkStep.Step1Match ? (int)WorkflowStepId.Step1Match : (int)WorkflowStepId.Step2Freeform)} of {Enum.GetValues<WorkflowStepId>().Length}"
        : string.Empty;

    public string WorkspaceMatchSummary => source.HasMatchLinks
        ? "Overlap links are ready."
        : "Build CAD↔Regular overlap links with Match overlaps.";

    public string ManualOverrideHint => source.SelectedRegularCount == 0
        ? "Select a Regular pad first."
        : "Applies to selected Regular; Step 1 links stay unchanged.";

    public string ToFullPreviewToggleHint => source.CanShowToFullPreviewToggle
        ? "Display only; show or hide the Expand overlay."
        : "Enable Expand to empty in Settings > Step 3 to show its preview.";

    public string DxfCheckHeaderText => source.IsCheckingDxfOverlap ? "Checking…"
        : source.HasDxfOverlapIssues ? $"{source.DxfOverlapIssueCount} overlaps"
        : source.IsDxfOverlapNotRun ? "Not checked" : "Checked";

    public string ValidationTraceHint => source.HasNotchValidationItems
        ? "Trace ready; expand a category to inspect its rows."
        : source.NotchValidationSummaryText;

    internal void NotifyWorkspaceLayoutChanged(string? propertyName)
    {
        if (propertyName is "CadPads" or "IsStep1Expanded" or "IsStep2Expanded"
            or "IsStep3Expanded" or "IsStep5Expanded")
        {
            propertyChanged(nameof(WorkspacePrimaryActionText));
            propertyChanged(nameof(WorkspacePrimaryActionCommand));
            propertyChanged(nameof(WorkspaceWorkHint));
            propertyChanged(nameof(WorkspaceWorkCaption));
        }
        if (propertyName == "MatchLinksForCanvas")
        {
            propertyChanged(nameof(WorkspaceMatchSummary));
        }
        if (propertyName == "SelectionSummaryResult")
        {
            propertyChanged(nameof(ManualOverrideHint));
        }
        if (propertyName is "NotchValidationSummaryText" or "HasNotchValidationItems")
        {
            propertyChanged(nameof(ValidationTraceHint));
        }
        if (propertyName == "CanShowToFullPreviewToggle")
        {
            propertyChanged(nameof(ToFullPreviewToggleHint));
        }
        if (propertyName is "DxfOverlapResult" or "IsCheckingDxfOverlap")
        {
            propertyChanged(nameof(DxfCheckHeaderText));
        }
    }

    internal void SelectWorkspaceWorkStep(WorkspaceWorkStep step)
    {
        source.WorkStep = step;
        moveToStep(step);
    }
}
