// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

// UI thread only. Publication forwards notifications through the root, never this owner.
internal sealed class IndexMappingOwner
{
    private readonly WorkflowExecutionState _execution;
    private readonly IndexAssignmentInputs _inputs;
    private readonly IndexMappingPorts _ports;
    private readonly IndexMappingEffects _effects;
    private readonly IndexMappingNotifications _notifications;
    private MappingDiagnosticsResult _mappingDiagnosticsResult = MappingDiagnosticsResult.CreateNotRun();
    private IndexMappingReportViewModel? _trackedReport;

    public IndexMappingOwner(IndexAssignmentInputs inputs, IndexMappingPorts ports,
        IndexMappingEffects effects, IndexMappingNotifications notifications, IndexAssignmentOwner assignment, WorkflowExecutionState execution)
    {
        _execution = execution;
        _inputs = inputs;
        _ports = ports;
        _effects = effects;
        _notifications = notifications;
        Assignment = assignment;
    }

    public IndexAssignmentOwner Assignment { get; }

    public IndexMappingTuning Tuning { get; private set; } = IndexMappingTuning.Initial;

    // The root properties forward here, so the caller name is the property the bindings listen to.
    public void SetTuning(IndexMappingTuning next, [CallerMemberName] string propertyName = "")
    {
        if (Tuning == next) return;
        _notifications.Changing(propertyName);
        Tuning = next;
        _notifications.Changed(propertyName);
    }

    // The caller holds the settings-loading scope, so these writes record no edit.
    public void LoadTuning(IndexMappingSettings settings)
    {
        SetTuning(Tuning with { WeightIou = (decimal)settings.WeightIou }, nameof(FreeformHelperViewModel.MappingWeightIou));
        SetTuning(Tuning with { WeightCentroidDistance = (decimal)settings.WeightCentroidDistance }, nameof(FreeformHelperViewModel.MappingWeightCentroidDistance));
        SetTuning(Tuning with { WeightAreaRatio = (decimal)settings.WeightAreaRatio }, nameof(FreeformHelperViewModel.MappingWeightAreaRatio));
        SetTuning(Tuning with { LowConfidenceThreshold = (decimal)settings.LowConfidenceThreshold }, nameof(FreeformHelperViewModel.MappingLowConfidenceThreshold));
        SetTuning(Tuning with { AmbiguousMargin = (decimal)settings.AmbiguousMargin }, nameof(FreeformHelperViewModel.MappingAmbiguousMargin));
        SetTuning(Tuning with { CandidatePaddingCells = settings.CandidatePaddingCells }, nameof(FreeformHelperViewModel.MappingCandidatePaddingCells));
        SetTuning(Tuning with { CandidateNumber = settings.GetEffectiveCandidateNumber() }, nameof(FreeformHelperViewModel.MappingCandidateNumber));
    }

    // The legacy padding is derived from the candidate number. The padding value in the UI is not saved.
    public void WriteTuning(IndexMappingSettings settings)
    {
        settings.WeightIou = Math.Max(0.0, (double)Tuning.WeightIou);
        settings.WeightCentroidDistance = Math.Max(0.0, (double)Tuning.WeightCentroidDistance);
        settings.WeightAreaRatio = Math.Max(0.0, (double)Tuning.WeightAreaRatio);
        settings.LowConfidenceThreshold = Math.Clamp((double)Tuning.LowConfidenceThreshold, 0.0, 1.0);
        settings.AmbiguousMargin = Math.Clamp((double)Tuning.AmbiguousMargin, 0.0, 1.0);
        settings.CandidateNumber = FreeformHelperViewModel.ClampToInt(Tuning.CandidateNumber, 1, 400);
        settings.CandidatePaddingCells = IndexMappingSettings.PaddingFromCandidateNumber(settings.CandidateNumber);
    }

    // Only the latest report stays subscribed. Its window releases it when the window closes.
    public void TrackReportExecution(IndexMappingReportViewModel report)
    {
        _trackedReport?.StopTrackingExecution();
        _trackedReport = report;
        report.TrackExecution(_execution);
    }

    public MappingDiagnosticsResult MappingDiagnosticsResult
    {
        get => _mappingDiagnosticsResult;
        set
        {
            if (EqualityComparer<MappingDiagnosticsResult>.Default.Equals(_mappingDiagnosticsResult, value)) return;
            var oldValue = _mappingDiagnosticsResult;
            _notifications.Changing(nameof(MappingDiagnosticsResult));
            _mappingDiagnosticsResult = value;
            ArgumentNullException.ThrowIfNull(oldValue);
            RaiseWhenChanged(oldValue.Summary, value.Summary, nameof(DxfRegularMappingSummary));
            RaiseWhenChanged(oldValue.Issues, value.Issues, nameof(DxfRegularMappingIssues));
            RaiseWhenChanged(oldValue.HasIssues, value.HasIssues, nameof(HasDxfRegularMappingIssues));
            _notifications.Changed(nameof(MappingDiagnosticsResult));
        }
    }

    public string DxfRegularMappingSummary => MappingDiagnosticsResult.Summary;
    public ObservableCollection<string> DxfRegularMappingIssues => MappingDiagnosticsResult.Issues;
    public bool HasDxfRegularMappingIssues => MappingDiagnosticsResult.HasIssues;

    private void RaiseWhenChanged<T>(T oldValue, T newValue, string propertyName)
    {
        if (!EqualityComparer<T>.Default.Equals(oldValue, newValue)) _notifications.Changed(propertyName);
    }

    public async Task AnalyzeIndexMappingAsync()
    {
        var input = _ports.PrepareInputs(() =>
        {
            MappingDiagnosticsResult = MappingDiagnosticsResult.CreateNotRun() with
            {
                Summary = "Diagnostics: no CAD output pads.",
            };
            _effects.Status(DxfRegularMappingSummary);
        });
        if (input is not { } context) return;

        await _ports.RunAsync(
            () =>
            {
                _ports.ApplyUiSettings();
                _ports.InvalidateDependents();
                MappingDiagnosticsResult = MappingDiagnosticsResult.CreateNotRun() with
                {
                    Summary = "Diagnostics: running...",
                };
                _effects.Status("Running mapping diagnostics...");
                _effects.Info("Analyzing DXF/Regular mapping (cadVisible={0}, regular={1}).", context.Cad.Pads.Count, context.Grid.Pads.Count);
            },
            AnalyzeMappingAsync);

        async Task AnalyzeMappingAsync(Action<double> reportProgress)
        {
            var execution = await _execution.RunAsync(() => _ports.AnalyzeAsync(context.Cad, context.Grid, reportProgress));
            if (!_execution.CanPublish(execution)) return;
            var report = execution.Value.Report;
            ApplyMappingDiagnosticsReport(report);
            if (!_execution.TryComplete(execution)) return;
            var published = _execution.Current;
            if (_ports.CanOpenReport() && (report.TotalIssueCount > 0 || (report.MaskAuditRows?.Count ?? 0) > 0))
            {
                await _ports.OpenReportAsync(report);
            }
            if (_execution.Current != published) return;
            LogMappingDiagnosticsReport(report);
            _ports.CompleteWorkflow();
        }
    }

    // After a repair in the open report: the same analysis as Analyze, published to that report. The repair
    // already set the status text and the downstream state, so neither changes here and no window opens.
    public async Task ReanalyzeAsync(Action<string, DxfRegularMappingReport> publish)
    {
        if (_ports.PrepareInputs(static () => { }) is not { } context) return;

        await _ports.RunAsync(_ports.ApplyUiSettings, RefreshAsync);

        async Task RefreshAsync(Action<double> reportProgress)
        {
            var execution = await _execution.RunAsync(() => _ports.AnalyzeAsync(context.Cad, context.Grid, reportProgress));
            if (!_execution.CanPublish(execution)) return;
            var report = execution.Value.Report;
            SetMappingDiagnosticsResult(report);
            if (!_execution.TryComplete(execution)) return;
            publish(DxfRegularMappingSummary, report);
        }
    }

    private void ApplyMappingDiagnosticsReport(DxfRegularMappingReport report)
    {
        SetMappingDiagnosticsResult(report);
        _effects.Status(BuildMappingStatusForWorkspaceHeader(report));
    }

    private void SetMappingDiagnosticsResult(DxfRegularMappingReport report)
    {
        var issueMessages = report.SampleIssues.Select(i => $"[{i.Kind}] {i.Message}").ToList();

        MappingDiagnosticsResult = new MappingDiagnosticsResult(
            report.HasIssues
                ? $"Diagnostics warnings: {report.Summary}"
                : $"Diagnostics OK: {report.Summary}",
            new ObservableCollection<string>(issueMessages),
            HasIssues: (report.HasIssues && report.SampleIssues.Count > 0) ||
                       report.MaskChangedCount > 0 ||
                       report.MaskRemovedCount > 0);
    }

    private void LogMappingDiagnosticsReport(DxfRegularMappingReport report)
    {
        if (report.HasIssues)
        {
            _effects.Warn("DXF/Regular mapping warnings: {0}", report.Summary);
            foreach (var issue in report.SampleIssues.Take(10))
            {
                _effects.Warn("Mapping issue: {0}", issue.Message);
            }
        }
        else
        {
            _effects.Info("DXF/Regular mapping OK: {0}", report.Summary);
        }
    }

    public bool LocateMappingTargetFromReport(int? cadPadId, int? regularPadIndex)
    {
        var cadIds = new List<int>(1);
        var regularIndices = new List<int>(1);

        if (cadPadId is int cadId && _inputs.CadPads().Any(p => p.Id == cadId))
        {
            cadIds.Add(cadId);
        }

        if (regularPadIndex is int regularIndex && _inputs.RegularPads().Any(p => p.RegularPadId == regularIndex))
        {
            regularIndices.Add(regularIndex);
        }

        if (cadIds.Count == 0 && regularIndices.Count == 0)
        {
            return false;
        }

        return _effects.Locate(
            cadIds,
            regularIndices,
            focusSelection: true,
            notVisibleStatus: "Mapping issue locate: target not visible.",
            successStatusBuilder: (visibleCadCount, visibleRegularCount) =>
                $"Mapping diagnostics focused: CAD={visibleCadCount}, Regular={visibleRegularCount}.");
    }

    public bool ApplyMappingOverrideFromReport(int cadId, int regularIndex)
    {
        if (_inputs.RegularPads().All(p => p.RegularPadId != regularIndex))
        {
            _effects.Status("Mapping override: target regular pad not in current grid.");
            return false;
        }

        _inputs.Project().DxfRegularMappingOverrides[cadId] = regularIndex;
        _effects.InvalidateDownstream();
        _effects.MarkUnsaved();
        _effects.Status($"Mapping override saved: CAD {cadId} -> regular id {regularIndex}.");
        _effects.Info("Mapping override saved: CAD {0} -> regular id {1}.", cadId, regularIndex);
        return true;
    }

    // Clear removes both values the report can save for a CAD pad: the mapping override and the FW diff override.
    public bool ClearMappingOverrideFromReport(int cadId)
    {
        var removedMapping = _inputs.Project().DxfRegularMappingOverrides.Remove(cadId);
        var hasDiffOverride = Assignment.GetCadOutputFwDiffIndexOverride(cadId) is not null;
        if (!removedMapping && !hasDiffOverride)
        {
            _effects.Status($"Override clear: CAD {cadId} has no saved override.");
            return false;
        }

        if (hasDiffOverride)
        {
            Assignment.ClearCadOutputFwDiffIndexOverride(cadId);
        }

        if (removedMapping)
        {
            _effects.InvalidateDownstream();
            _effects.MarkUnsaved();
        }

        _effects.Status($"Override cleared: CAD {cadId}.");
        _effects.Info("Override cleared for CAD {0}.", cadId);
        return true;
    }

    public bool ApplyCadOutputFwDiffOverrideFromReport(int cadId, int diffIndex)
    {
        if (_inputs.CadPads().All(pad => pad.Id != cadId))
        {
            _effects.Status($"Diff repair override ignored: CAD {cadId} is not visible.");
            return false;
        }

        Assignment.SetCadOutputFwDiffIndexOverride(cadId, diffIndex);
        _effects.Info("Diff repair override applied: CAD {0} -> diff {1}.", cadId, diffIndex);
        return true;
    }

    public int? GetMappingOverrideRegularIndex(int cadPadId)
    {
        return _inputs.Project().DxfRegularMappingOverrides.TryGetValue(cadPadId, out var regularIndex)
            ? regularIndex
            : null;
    }

    private static string BuildMappingStatusForWorkspaceHeader(DxfRegularMappingReport report)
    {
        if (!report.HasIssues)
        {
            var okText = $"Diagnostics OK: map={report.MappedCount}, low={report.LowConfidenceCount}, amb={report.AmbiguousCount}, dup={report.DuplicateDiffCount}.";
            return ClampWorkspaceHeaderStatus(okText);
        }

        var warningText =
            $"Diagnostics warn: map={report.MappedCount}, unmapCad={report.UnmappedCadCount}, unmapReg={report.UnmappedRegularCount}, " +
            $"low={report.LowConfidenceCount}, amb={report.AmbiguousCount}, dup={report.DuplicateDiffCount}, mask={report.MaskChangedCount}/{report.MaskRemovedCount}.";
        return ClampWorkspaceHeaderStatus(warningText);
    }

    private static string ClampWorkspaceHeaderStatus(string statusText)
    {
        const int maxChars = 100;
        if (statusText.Length <= maxChars)
        {
            return statusText;
        }

        return string.Concat(statusText.AsSpan(0, maxChars - 1), "…");
    }

}
