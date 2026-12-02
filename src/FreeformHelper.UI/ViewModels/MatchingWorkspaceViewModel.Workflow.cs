// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.ViewModels.Grid;

namespace FreeformHelper.UI.ViewModels;

internal sealed partial class MatchingWorkspaceViewModel
{
    // UI thread only; construction does not publish state or start work.
    private readonly Lazy<GridMatchingOwner> _workflow;

    internal GridMatchingOwner Workflow => _workflow.Value;

    internal Task MatchAsync() => Workflow.MatchAsync();

    internal Task AutoDetectFreeformsAsync() => Workflow.AutoDetectFreeformsAsync();

    internal Task<bool> RestoreStep1MatchAfterProjectLoadAsync() => Workflow.RestoreStep1MatchAfterProjectLoadAsync();

    internal Task<bool> RestoreStep2FreeformAfterProjectLoadAsync() => Workflow.RestoreStep2FreeformAfterProjectLoadAsync();

    internal void SetFreeformForPadIndices(IReadOnlyCollection<int> padIndices, FreeformType type) =>
        Workflow.SetFreeformForPadIndices(padIndices, type);

    internal void ResetFreeformAutoDetectStats(string summary = FreeformAutoDetectResult.NotRunSummary) =>
        Workflow.ResetFreeformAutoDetectStats(summary);

    internal Task RunGridMatchOperationAsync(
        Action onStart, Func<Action<double>, Task> operationAsync, Action<Exception> onError) =>
        _operations.RunMatchAsync(busy => IsMatchingPads = busy,
            progress => MatchProgress = progress, operationAsync, onError, onStart);

    internal async Task RunFreeformOperationAsync(Func<Task> operationAsync)
    {
        try
        {
            await operationAsync();
            _operations.ReportFreeformSuccess(FreeformAutoDetectSummary);
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            _operations.ReportFreeformError(ex);
        }
    }

    internal static Task<PadMatchResult> MatchPadsInBackgroundAsync(
        CadPadSet cad, RegularGrid grid, Action<double> reportProgress) =>
        Task.Run(() => PadMatcher.Match(cad, grid, reportProgress));

    internal async Task<IReadOnlyDictionary<int, FreeformType>> BuildStep2FreeformAssignmentsAsync(
        CadPadSet cad,
        RegularGrid grid,
        MatchingSettings matchingSettings)
    {
        return await Task.Run(() => _operations.BuildFreeformAssignments(
            cad,
            grid,
            matchingSettings,
            _operations.ReadLatestPadMatch()));
    }
}
