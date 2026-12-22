// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.UI.Workspaces;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns DXF import, edit, export, layer visibility and overlap presentation independently of the project-session shell.</summary>
public sealed partial class DxfWorkspaceViewModel : ObservableObject, IDxfWorkspace
{
    /// <summary>Gets or sets the latest overlap result, replaced as a whole by the check workflow.</summary>
    [ObservableProperty] private DxfOverlapResult _dxfOverlapResult = DxfOverlapResult.CreateNotRun();

    /// <summary>Gets or sets whether an overlap check is running.</summary>
    [ObservableProperty] private bool _isCheckingDxfOverlap;

    /// <summary>Gets or sets the current overlap-check progress.</summary>
    [ObservableProperty] private double _dxfOverlapProgress;

    /// <summary>Gets or sets the view callback that opens the overlap report.</summary>
    public Func<DxfOverlapReportViewModel, Task>? OpenDxfOverlapReportAsync { get; set; }

    /// <summary>Gets the summary message of the latest check.</summary>
    public string DxfOverlapSummary => DxfOverlapResult.Summary;

    /// <summary>Gets the detailed issue messages of the latest check.</summary>
    public ObservableCollection<string> DxfOverlapIssues => DxfOverlapResult.Issues;

    /// <summary>Gets the number of detailed issues.</summary>
    public int DxfOverlapIssueCount => DxfOverlapResult.Issues.Count;

    /// <summary>Gets whether the latest check contains issues.</summary>
    public bool HasDxfOverlapIssues => DxfOverlapResult.Issues.Count > 0;

    /// <summary>Gets the CAD pad IDs currently highlighted by the check.</summary>
    public ObservableCollection<int> DxfOverlapHighlightedCadIds => DxfOverlapResult.HighlightedCadIds;

    partial void OnDxfOverlapResultChanged(DxfOverlapResult? oldValue, DxfOverlapResult newValue)
    {
        ArgumentNullException.ThrowIfNull(oldValue);
        RaiseWhenChanged(oldValue.Summary, newValue.Summary, nameof(DxfOverlapSummary));
        RaiseWhenChanged(oldValue.Issues, newValue.Issues, nameof(DxfOverlapIssues));
        RaiseWhenChanged(oldValue.Issues.Count, newValue.Issues.Count, nameof(DxfOverlapIssueCount));
        RaiseWhenChanged(oldValue.Issues.Count > 0, newValue.Issues.Count > 0, nameof(HasDxfOverlapIssues));
        RaiseWhenChanged(oldValue.HighlightedCadIds, newValue.HighlightedCadIds, nameof(DxfOverlapHighlightedCadIds));
    }

    private void RaiseWhenChanged<T>(T oldValue, T newValue, string propertyName)
    {
        if (!EqualityComparer<T>.Default.Equals(oldValue, newValue))
        {
            OnPropertyChanged(propertyName);
        }
    }
}
