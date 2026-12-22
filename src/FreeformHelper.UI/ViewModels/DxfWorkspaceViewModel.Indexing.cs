// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfWorkspaceViewModel
{
    // UI thread only. The lazy owner and its readers keep following the current project.
    private IndexMappingOwner? _indexMapping;
    private DxfIndexingOperations _indexingOperations;
    private readonly UiOperationProgressState _indexMappingState = new();

    internal IndexMappingOwner IndexMapping => _indexMapping ??= _indexingOperations.CreateMapping();

    internal void InitializeIndexing(DxfIndexingOperations operations) => _indexingOperations = operations;

    internal bool IsAnalyzingIndexMapping
    {
        get => _indexMappingState.Current.IsBusy;
        set
        {
            if (_indexMappingState.Current.IsBusy == value) return;
            OnPropertyChanging(nameof(IsAnalyzingIndexMapping));
            _indexMappingState.SetBusy(value);
            OnPropertyChanged(nameof(IsAnalyzingIndexMapping));
        }
    }

    internal double IndexMappingProgress
    {
        get => _indexMappingState.Current.Progress;
        set
        {
            if (EqualityComparer<double>.Default.Equals(_indexMappingState.Current.Progress, value)) return;
            OnPropertyChanging(nameof(IndexMappingProgress));
            _indexMappingState.SetProgress(value);
            OnPropertyChanged(nameof(IndexMappingProgress));
        }
    }

    /// <inheritdoc/>
    public Task AnalyzeIndexMappingAsync() => IndexMapping.AnalyzeIndexMappingAsync();

    internal Task RunIndexMappingOperationAsync(Action onStart, Func<Action<double>, Task> operationAsync) =>
        _indexingOperations.RunAsync(busy => IsAnalyzingIndexMapping = busy,
            progress => IndexMappingProgress = progress, operationAsync, onStart);

    internal Task OpenMappingReportAsync(DxfRegularMappingReport report)
    {
        var reportViewModel = new IndexMappingReportViewModel(
            _indexingOperations.ReadSummary(),
            report,
            IndexMapping.LocateMappingTargetFromReport,
            IndexMapping.ApplyMappingOverrideFromReport,
            IndexMapping.ApplyCadOutputFwDiffOverrideFromReport,
            IndexMapping.ClearMappingOverrideFromReport,
            IndexMapping.GetMappingOverrideRegularIndex,
            IndexMapping.ReanalyzeAsync);
        _indexingOperations.AttachReport(reportViewModel);
        IndexMapping.TrackReportExecution(reportViewModel);
        return _indexingOperations.OpenReportAsync(reportViewModel);
    }

    /// <inheritdoc/>
    public void ClearStep4Result()
    {
        IndexMapping.MappingDiagnosticsResult = MappingDiagnosticsResult.CreateNotRun();
        IndexMappingProgress = 0;
    }
}
