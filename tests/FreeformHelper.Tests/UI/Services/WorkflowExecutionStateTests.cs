// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.UI.Interaction;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class WorkflowExecutionStateTests
{
    [Fact]
    public async Task EmptySuccessIsCompletedAndInputChangesAreStaleAsync()
    {
        var project = new object();
        var state = new WorkflowExecutionState(() => project, static () => { }, static () => { });
        var result = await state.RunAsync(() => Task.FromResult(Array.Empty<int>()));

        Assert.True(result.IsAccepted);
        Assert.Empty(result.Value);
        Assert.Equal(WorkflowResultStatus.Running, state.Current.Status);
        Assert.True(state.TryComplete(result));
        Assert.Equal(WorkflowResultStatus.Completed, state.Current.Status);
        var revision = state.Current.InputRevision;
        state.Invalidate();
        Assert.Equal(WorkflowResultStatus.Stale, state.Current.Status);
        Assert.True(state.Current.InputRevision > revision);
    }

    [Fact]
    public async Task CompletingPublishedResultAgainKeepsTheAcceptedRevisionAsync()
    {
        var project = new object();
        var state = new WorkflowExecutionState(() => project, static () => { }, static () => { });
        var result = await state.RunAsync(() => Task.FromResult(1));
        Assert.True(state.TryComplete(result));
        var published = state.Current;

        state.Complete();

        Assert.Equal(published, state.Current);
    }

    [Fact]
    public void ClearingPublishedReportShowsNotRun()
    {
        var project = new object();
        var state = new WorkflowExecutionState(() => project, static () => { }, static () => { });
        state.Complete();
        var report = new MappingReportPresentation("Accepted diagnostics.");
        using var subscription = report.Attach(state, static () => { });

        state.Clear();

        Assert.Equal("Diagnostics: not run.", report.Summary);
        Assert.Equal("not run", report.StatusText);
        Assert.False(report.IsCurrent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedAndCancelledRunsCannotKeepPreviousSuccessCurrentAsync(bool cancel)
    {
        var project = new object();
        var state = new WorkflowExecutionState(() => project, static () => { }, static () => { });
        state.Complete();
        Exception failure = cancel ? new OperationCanceledException() : new InvalidOperationException();

        await Assert.ThrowsAsync(failure.GetType(), () => state.RunAsync(() => Task.FromException<int>(failure)));

        Assert.Equal(cancel ? WorkflowResultStatus.Cancelled : WorkflowResultStatus.Failed, state.Current.Status);
    }

    [Fact]
    public async Task SupersededAndChangedInputCompletionsCannotPublishAsync()
    {
        var project = new object();
        var state = new WorkflowExecutionState(() => project, static () => { }, static () => { });
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldRun = state.RunAsync(() => pending.Task.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal(WorkflowResultStatus.Running, state.Current.Status);
        var current = await state.RunAsync(() => Task.FromResult(2));
        Assert.True(state.TryComplete(current));
        pending.SetResult(1);
        Assert.False((await oldRun).IsAccepted);
        Assert.True(current.IsAccepted);
        Assert.Equal(WorkflowResultStatus.Completed, state.Current.Status);

        pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        oldRun = state.RunAsync(() => pending.Task.WaitAsync(TestContext.Current.CancellationToken));
        state.Invalidate();
        pending.SetResult(3);
        Assert.False((await oldRun).IsAccepted);
        Assert.Equal(WorkflowResultStatus.Stale, state.Current.Status);
    }

    [Fact]
    public async Task SupersededFailureCannotOverwriteTheNewSuccessAsync()
    {
        var project = new object();
        var state = new WorkflowExecutionState(() => project, static () => { }, static () => { });
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldRun = state.RunAsync(() => pending.Task.WaitAsync(TestContext.Current.CancellationToken));
        var current = await state.RunAsync(() => Task.FromResult(2));
        Assert.True(state.TryComplete(current));
        var accepted = state.Current;
        pending.SetException(new InvalidOperationException());

        await Assert.ThrowsAsync<InvalidOperationException>(() => oldRun.WaitAsync(TestContext.Current.CancellationToken));

        Assert.Equal(accepted, state.Current);
        Assert.Equal(WorkflowResultStatus.Completed, state.Current.Status);
    }

    [Fact]
    public async Task AcceptedCalculationCannotPublishAfterAnInputChangeOrAnotherResultAsync()
    {
        var project = new object();
        var state = new WorkflowExecutionState(() => project, static () => { }, static () => { });
        var accepted = await state.RunAsync(() => Task.FromResult(1));
        Assert.True(state.CanPublish(accepted));

        state.Invalidate();
        Assert.False(state.CanPublish(accepted));
        accepted = await state.RunAsync(() => Task.FromResult(2));
        state.Complete();
        Assert.False(state.CanPublish(accepted));
    }

    [Fact]
    public async Task ReplacedProjectRejectsOldRunAndStartsNotRunAsync()
    {
        var project = new object();
        var state = new WorkflowExecutionState(() => project, static () => { }, static () => { });
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldRun = state.RunAsync(() => pending.Task.WaitAsync(TestContext.Current.CancellationToken));
        project = new object();
        pending.SetResult(1);

        Assert.False((await oldRun).IsAccepted);
        Assert.Equal(WorkflowResultStatus.NotRun, state.Current.Status);
    }
}
