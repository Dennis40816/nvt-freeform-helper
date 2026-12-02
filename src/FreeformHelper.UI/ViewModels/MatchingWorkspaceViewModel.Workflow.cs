// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.ViewModels.Grid;
using FreeformHelper.UI.ViewModels.Interaction;
using FreeformHelper.UI.ViewModels.Sizing;

namespace FreeformHelper.UI.ViewModels;

internal sealed partial class MatchingWorkspaceViewModel
{
    // UI thread only; construction does not publish state or start work.
    private readonly Lazy<GridMatchingOwner> _workflow;
    private readonly Lazy<ManualSizingOwner> _manualSizingOwner;

    internal GridMatchingOwner Workflow => _workflow.Value;

    internal ManualSizingOwner ManualSizing => _manualSizingOwner.Value;

    internal GridRebuildOperations RebuildOperations { private get; set; }

    internal RegularGrid? ReadGrid() => Grid;

    internal Task RequestGridRebuildAsync(bool requestFit = false) => RebuildOperations.RequestAsync(requestFit);

    internal Task WaitForGridRebuildIdleAsync() => RebuildOperations.WaitForIdleAsync();

    internal Task RebuildGridAsync() => Workflow.Rebuild.RebuildGridAsync();

    internal void RequestFitAfterNextRebuild() => Workflow.Rebuild.RequestFitAfterNextRebuild();

    internal void EnsureInitialGrid() => Workflow.Rebuild.EnsureInitialGrid(RequestGridRebuildAsync);

    internal void EnsureInitialFit(bool hasCanvasHost) => Workflow.Rebuild.EnsureInitialFit(hasCanvasHost);

    internal void ClearPadMatchResult(bool clearRegularAssignments) =>
        Workflow.Rebuild.ClearPadMatchResult(clearRegularAssignments);

    internal bool TryParseRowRange(string input, out List<int> rows, out string error) =>
        ManualSizingService.TryParseRowRange(input, ReadGrid()?.Rows ?? 0, out rows, out error);

    internal bool TryParseColRange(string input, out List<int> cols, out string error) =>
        ManualSizingService.TryParseColRange(input, ReadGrid()?.Cols ?? 0, out cols, out error);

    internal int ToDisplayRow(int actualRow) => ManualSizingService.ToDisplayRow(actualRow, ReadGrid()?.Rows ?? 0);

    internal static ManualRangePlan EvaluateManualRange(
        RegularGrid grid, string rows, string cols, decimal width, decimal height)
    {
        var plan = ManualSizingUseCase.Evaluate(grid, rows, cols, width, height);
        return new ManualRangePlan(plan.HasError, plan.ErrorMessage,
            plan.Action == ManualSizingAction.SyncSelection, plan.Action == ManualSizingAction.ApplySizing,
            plan.Rows, plan.Cols, plan.Width, plan.Height);
    }

    internal Task MatchAsync() => Workflow.MatchAsync();

    internal Task AutoDetectFreeformsAsync() => Workflow.AutoDetectFreeformsAsync();

    internal void ClearStep1Result()
    {
        _operations.ClearNotchCanvasPreview();
        ClearPadMatchResult(clearRegularAssignments: true);
    }

    internal void ClearStep2Result() => Workflow.ClearStep2Result();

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
