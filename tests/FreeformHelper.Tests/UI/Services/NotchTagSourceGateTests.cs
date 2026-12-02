// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.UI.Interaction;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchTagSourceGateTests
{
    [Fact]
    public async Task OptionalUnexecutedTagsStayAllowedButPublishedEmptyTagsMustBeCurrentAsync()
    {
        var project = new object();
        var execution = new WorkflowExecutionState(() => project, static () => { }, static () => { });
        execution.Invalidate();
        Assert.False(execution.Current.HasPublishedResult);
        Assert.True(WorkflowStepGateService.ValidateNotchTagSource(execution.Current).IsAllowed);
        var empty = await execution.RunAsync(() => Task.FromResult(Array.Empty<int>()));
        Assert.True(execution.TryComplete(empty));
        Assert.True(execution.Current.HasPublishedResult);
        Assert.True(WorkflowStepGateService.ValidateNotchTagSource(execution.Current).IsAllowed);

        execution.Invalidate();

        Assert.False(WorkflowStepGateService.ValidateNotchTagSource(execution.Current).IsAllowed);
        execution.Clear();
        Assert.False(execution.Current.HasPublishedResult);
        Assert.True(WorkflowStepGateService.ValidateNotchTagSource(execution.Current).IsAllowed);
        execution.Complete();
        project = new object();
        Assert.False(execution.Current.HasPublishedResult);
        Assert.True(WorkflowStepGateService.ValidateNotchTagSource(execution.Current).IsAllowed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunningFailedOrCancelledReplacementCannotReadPreviousTagsAsync(bool cancel)
    {
        var execution = new WorkflowExecutionState(static () => typeof(NotchTagSourceGateTests), static () => { }, static () => { });
        execution.Complete();
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        Exception failure = cancel ? new OperationCanceledException() : new InvalidOperationException();
        await Assert.ThrowsAsync(failure.GetType(), async () =>
        {
            var run = execution.RunAsync(() => pending.Task.WaitAsync(TestContext.Current.CancellationToken));
            Assert.False(WorkflowStepGateService.ValidateNotchTagSource(execution.Current).IsAllowed);
            pending.SetException(failure);
            await run;
        });

        Assert.True(execution.Current.HasPublishedResult);
        Assert.False(WorkflowStepGateService.ValidateNotchTagSource(execution.Current).IsAllowed);
    }
}
