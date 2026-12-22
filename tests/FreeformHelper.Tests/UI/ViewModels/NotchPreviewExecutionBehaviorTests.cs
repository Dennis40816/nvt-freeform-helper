// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchPreviewExecutionBehaviorTests
{
    private static readonly string[] _quietCompletion = ["Running", "items", "canvas", "Completed"];
    private static readonly string[] _reportedCompletion = ["Running", "items", "canvas", "Completed", "status", "step"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyPreview_ClearsBeforeCompletionAndOnlyThenReportsSuccess(bool showStatus)
    {
        var fixture = new PreviewFixture();

        fixture.Workspace.RefreshNotchCanvasPreview(showStatus);

        Assert.Empty(fixture.Workspace.NotchCanvasPreviewItems.Items);
        Assert.Equal(WorkflowResultStatus.Completed, fixture.Execution.Current.Status);
        Assert.True(fixture.Execution.Current.HasPublishedResult);
        Assert.Equal(showStatus ? _reportedCompletion : _quietCompletion, fixture.Events);
    }

    [Fact]
    public void Preview_InvalidatedWhileResolvingDoesNotPublishOrComplete()
    {
        var fixture = new PreviewFixture();
        var previous = fixture.Workspace.NotchCanvasPreviewItems;
        fixture.DuringResolve = fixture.Execution.Invalidate;

        fixture.Workspace.RefreshNotchCanvasPreview(showStatus: true);

        Assert.Same(previous, fixture.Workspace.NotchCanvasPreviewItems);
        Assert.Equal(WorkflowResultStatus.Stale, fixture.Execution.Current.Status);
        Assert.Equal(["Running", "Stale"], fixture.Events);
    }

    [Theory]
    [InlineData("items")]
    [InlineData("Completed")]
    public void EmptyPreview_InvalidatedDuringPublicationDoesNotReportSuccess(string trigger)
    {
        var fixture = new PreviewFixture();
        fixture.DuringEvent = name =>
        {
            if (name == trigger) fixture.Execution.Invalidate();
        };

        fixture.Workspace.RefreshNotchCanvasPreview(showStatus: true);

        Assert.Empty(fixture.Workspace.NotchCanvasPreviewItems.Items);
        Assert.Equal(WorkflowResultStatus.Stale, fixture.Execution.Current.Status);
        Assert.DoesNotContain("status", fixture.Events);
        Assert.DoesNotContain("step", fixture.Events);
    }

    private sealed class PreviewFixture
    {
        internal List<string> Events { get; } = [];
        internal Action? DuringResolve { get; set; }
        internal Action<string>? DuringEvent { get; set; }
        internal WorkflowExecutionState Execution { get; }
        internal NotchWorkspaceViewModel Workspace { get; }

        internal PreviewFixture()
        {
            Execution = new WorkflowExecutionState(() => this,
                () => Record(Execution!.Current.Status.ToString()), () => { });
            Workspace = new NotchWorkspaceViewModel(
                new NotchValidationOperations(() => null, UnusedTrace, _ => { }),
                (_, _, _, _) => false,
                new NotchPreviewOperations(
                    ReadShowPreview: () => true,
                    ReadHasGrid: () => true,
                    ReadSelection: () => new NotchPreviewSelectionInput(new HashSet<int> { 1 }, [1]),
                    EnsureWorkflowStep: _ => true,
                    ReadExecution: () => Execution,
                    ResolveSelectedCad: _ => { DuringResolve?.Invoke(); return []; },
                    ItemsChanged: _ => Record("items"),
                    InvalidateCanvas: () => Record("canvas"),
                    SetStatus: message =>
                    {
                        Assert.Contains("no effective To Full result", message, StringComparison.Ordinal);
                        Assert.Equal(WorkflowResultStatus.Completed, Execution.Current.Status);
                        Record("status");
                    },
                    CompleteWorkflowStep: () => Record("step"),
                    InvalidateCompensationCache: () => throw new NotSupportedException()),
                new NotchPreviewPlaybackOperations(
                    ReadAutoPlayEnabled: () => false,
                    ReadPreviewVisible: () => true,
                    ReadStage: () => 0,
                    ReadIntervalMs: () => 100,
                    SuppressUndo: () => throw new NotSupportedException(),
                    SetStage: _ => { },
                    RunBackground: (_, _) => { },
                    ReportFailure: _ => { }),
                new NotchDetailOperations(
                    HasDialogHandler: () => throw new NotSupportedException(),
                    ReadHasDocuments: () => throw new NotSupportedException(),
                    ReadSelectedCadId: () => throw new NotSupportedException(),
                    FindCad: _ => throw new NotSupportedException(),
                    BuildDetail: _ => throw new NotSupportedException(),
                    CaptureExplanation: (_, _) => throw new NotSupportedException(),
                    OpenDialogAsync: _ => throw new NotSupportedException(),
                    RunUiOperationAsync: (_, _, _) => throw new NotSupportedException(),
                    SetStatus: _ => throw new NotSupportedException(),
                    Logger: NLog.LogManager.GetCurrentClassLogger()),
                exportOperations: null!);
            var polygon = TestGeometryFactory.CreateRect(0, 0, 10, 10);
            Workspace.NotchCanvasPreviewItems.Add(1, 1, 1, true, [polygon], [polygon], [polygon], [polygon]);
        }

        private void Record(string name)
        {
            Events.Add(name);
            DuringEvent?.Invoke(name);
        }

        private static bool UnusedTrace(int id, out NotchValidationTraceInput trace, out string failure)
            => throw new NotSupportedException();
    }
}
