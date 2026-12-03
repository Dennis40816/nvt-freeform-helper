// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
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

    internal Task AnalyzeIndexMappingAsync() => IndexMapping.AnalyzeIndexMappingAsync();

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

    internal void ClearStep4Result()
    {
        IndexMapping.MappingDiagnosticsResult = MappingDiagnosticsResult.CreateNotRun();
        IndexMappingProgress = 0;
    }

    // UI thread only. Mapping setters replace the same tuning record after synchronous changing notifications.
    private IndexMappingTuning _indexMappingTuning = IndexMappingTuning.Initial;

    /// <summary>
    /// Gets or sets the IoU weight used for DXF/Regular mapping scoring.
    /// </summary>
    internal decimal MappingWeightIou
    {
        get => _indexMappingTuning.WeightIou;
        set => SetIndexMappingTuning(_indexMappingTuning with { WeightIou = value });
    }
    /// <summary>
    /// Gets or sets the centroid distance weight used for DXF/Regular mapping scoring.
    /// </summary>
    internal decimal MappingWeightCentroidDistance
    {
        get => _indexMappingTuning.WeightCentroidDistance;
        set => SetIndexMappingTuning(_indexMappingTuning with { WeightCentroidDistance = value });
    }
    /// <summary>
    /// Gets or sets the area ratio weight used for DXF/Regular mapping scoring.
    /// </summary>
    internal decimal MappingWeightAreaRatio
    {
        get => _indexMappingTuning.WeightAreaRatio;
        set => SetIndexMappingTuning(_indexMappingTuning with { WeightAreaRatio = value });
    }
    /// <summary>
    /// Gets or sets the low-confidence score threshold for mapping suggestions.
    /// </summary>
    internal decimal MappingLowConfidenceThreshold
    {
        get => _indexMappingTuning.LowConfidenceThreshold;
        set => SetIndexMappingTuning(_indexMappingTuning with { LowConfidenceThreshold = value });
    }
    /// <summary>
    /// Gets or sets the ambiguity margin threshold (best - secondBest) for mapping suggestions.
    /// </summary>
    internal decimal MappingAmbiguousMargin
    {
        get => _indexMappingTuning.AmbiguousMargin;
        set => SetIndexMappingTuning(_indexMappingTuning with { AmbiguousMargin = value });
    }
    /// <summary>
    /// Gets or sets the legacy number of candidate padding cells used for mapping.
    /// Retained for project compatibility; UI uses <see cref="MappingCandidateNumber"/>.
    /// </summary>
    internal decimal MappingCandidatePaddingCells
    {
        get => _indexMappingTuning.CandidatePaddingCells;
        set => SetIndexMappingTuning(_indexMappingTuning with { CandidatePaddingCells = value });
    }
    /// <summary>
    /// Gets or sets the number of retained candidates per CAD pad used for mapping.
    /// </summary>
    internal decimal MappingCandidateNumber
    {
        get => _indexMappingTuning.CandidateNumber;
        set => SetIndexMappingTuning(_indexMappingTuning with { CandidateNumber = value });
    }
    private void SetIndexMappingTuning(IndexMappingTuning next, [CallerMemberName] string? propertyName = null)
    {
        if (_indexMappingTuning == next)
        {
            return;
        }

        OnPropertyChanging(propertyName);
        _indexMappingTuning = next;
        OnPropertyChanged(propertyName);
    }
}
