using System.Collections.ObjectModel;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

/// <summary>
/// This partial class of <see cref="FreeformHelperViewModel"/> handles functionality
/// related to checking the quality of imported DXF data, specifically for overlaps and duplicates.
/// </summary>
public sealed partial class FreeformHelperViewModel
{
    private async Task CheckDxfQualityAsync()
    {
        var isLoaded = _cad is not null;
        var pads = CadPads.ToList();
        await DxfWorkspace.CheckDxfQualityAsync(isLoaded, pads, CreateDxfOverlapOperations());
    }

    private void SelectDxfOverlapPads() => DxfWorkspace.SelectDxfOverlapPads(CreateDxfOverlapOperations());

    private void ClearDxfOverlapHighlights() => DxfWorkspace.ClearDxfOverlapHighlights(CreateDxfOverlapOperations());

    private Task ShowDxfOverlapDetailsAsync() => DxfWorkspace.ShowDxfOverlapDetailsAsync(CreateDxfOverlapOperations());

    private DxfOverlapOperations CreateDxfOverlapOperations() => new(
        ids => _selectionCoordinator.ApplyProgrammaticSelection(ids, Array.Empty<int>(), CanvasHost),
        () => _selectionCoordinator.ClearSelection(CanvasHost),
        SetStatus,
        SetStatusError,
        (operationName, setBusy, setProgress, operationAsync, onError, onStart) =>
            RunUiProgressOperationAsync(operationName, setBusy, setProgress, operationAsync, onError, onStart),
        _logger);

    /// <summary>Gets the stable child that owns DXF layers and overlap presentation state.</summary>
    public DxfWorkspaceViewModel DxfWorkspace { get; }

    private DxfWorkspaceViewModel CreateDxfWorkspace()
    {
        var child = new DxfWorkspaceViewModel();
        child.PropertyChanging += (_, args) => OnPropertyChanging(args);
        child.PropertyChanged += (_, args) => OnPropertyChanged(args);
        return child;
    }

    /// <summary>
    /// Gets or sets the observable collection of <see cref="LayerToggle"/> objects
    /// used to control the visibility of CAD layers.
    /// </summary>
    public ObservableCollection<LayerToggle> LayerToggles
    {
        get => DxfWorkspace.LayerToggles;
        set => DxfWorkspace.LayerToggles = value;
    }

    /// <summary>
    /// Gets or sets the available layer options for bounding the grid.
    /// </summary>
    public ObservableCollection<BoundLayerOption> BoundLayerOptions
    {
        get => DxfWorkspace.BoundLayerOptions;
        set => DxfWorkspace.BoundLayerOptions = value;
    }

    /// <summary>
    /// Gets or sets the available layer options for DXF regular source mode.
    /// </summary>
    public ObservableCollection<RegularSourceLayerOption> RegularSourceLayerOptions
    {
        get => DxfWorkspace.RegularSourceLayerOptions;
        set => DxfWorkspace.RegularSourceLayerOptions = value;
    }

    // --- DXF Quality Check Properties ---

    /// <summary>
    /// Gets or sets the latest DXF overlap check result. The view model replaces the whole value.
    /// The properties below forward to it and raise their change notification when their own
    /// value changed.
    /// </summary>
    public DxfOverlapResult DxfOverlapResult
    {
        get => DxfWorkspace.DxfOverlapResult;
        set => DxfWorkspace.DxfOverlapResult = value;
    }
    /// <summary>
    /// Gets the summary message for DXF overlap issues (e.g., "no overlaps detected").
    /// </summary>
    public string DxfOverlapSummary => DxfWorkspace.DxfOverlapSummary;

    /// <summary>
    /// Gets the observable collection of detailed DXF overlap issue messages.
    /// </summary>
    public ObservableCollection<string> DxfOverlapIssues => DxfWorkspace.DxfOverlapIssues;

    /// <summary>
    /// Gets the number of overlap issues currently loaded in details.
    /// </summary>
    public int DxfOverlapIssueCount => DxfWorkspace.DxfOverlapIssueCount;

    /// <summary>
    /// Gets a value indicating whether any DXF overlap issues were found.
    /// </summary>
    public bool HasDxfOverlapIssues => DxfWorkspace.HasDxfOverlapIssues;

    /// <summary>
    /// Gets or sets a value indicating whether DXF overlap checking is currently running.
    /// </summary>
    public bool IsCheckingDxfOverlap
    {
        get => DxfWorkspace.IsCheckingDxfOverlap;
        set => DxfWorkspace.IsCheckingDxfOverlap = value;
    }

    /// <summary>
    /// Gets or sets the current progress value (0-1) for DXF overlap checking.
    /// </summary>
    public double DxfOverlapProgress
    {
        get => DxfWorkspace.DxfOverlapProgress;
        set => DxfWorkspace.DxfOverlapProgress = value;
    }

    /// <summary>
    /// Gets the CAD pad IDs highlighted by overlap checking.
    /// </summary>
    public ObservableCollection<int> DxfOverlapHighlightedCadIds => DxfWorkspace.DxfOverlapHighlightedCadIds;
}

