// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.ViewModels.Inspector;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class PadInspectorDeferredStaleWorkflowTests
{
    public enum WorkflowChange
    {
        None,
        Invalidated,
        InvalidatedAndRebuilt
    }

    [AvaloniaTheory]
    [InlineData(WorkflowChange.None, false)]
    [InlineData(WorkflowChange.Invalidated, false)]
    [InlineData(WorkflowChange.InvalidatedAndRebuilt, false)]
    [InlineData(WorkflowChange.None, true)]
    [InlineData(WorkflowChange.Invalidated, true)]
    [InlineData(WorkflowChange.InvalidatedAndRebuilt, true)]
    public async Task CadResult_IsAppliedOnlyWhileTheCapturedWorkflowDataIsCurrentAsync(
        WorkflowChange change, bool resolvedAlreadyCached)
    {
        using var culture = TestCulture.UseEnUs();
        using var workspace = await PadInspectorFormattingWorkspace.OpenAsync(1, ("signal", 0, 0, 5, 10));
        var vm = workspace.ViewModel;
        var work = new RecordingBackgroundWorkRunner();
        vm.BackgroundWork.Runner = work;
        var cad = Assert.Single(vm.CadPads);
        vm.ApplyCanvasSelection([cad.Id], []);

        // Drive capture, resolve and apply by hand so the change lands between them.
        var owner = (InspectorRefreshOwner<DeferredCadInspectorContext>)Inspector(vm).Refresh;
        owner.CancelCad(clearPendingState: true);
        await work.LastStartedAsync(FreeformHelperViewModel.DeferredCadInspectorRefreshWorkName)
            .WaitAsync(TimeSpan.FromSeconds(10));
        var ports = Ports(owner);
        var requests = Requests(owner);
        DeferredCadInspectorContext Capture() => Assert.IsType<DeferredCadInspectorContext>(ports.CaptureCad(
            requests.ReadCadRefreshRequestId(), cad.Id, requests.ReadSelectionRevision(), CancellationToken.None));

        // Selecting the pad already cached its resolved result; the cold rows drop it before the capture.
        if (!resolvedAlreadyCached)
        {
            InvalidateNotchCompensationCache(vm);
        }

        var context = Capture();
        Assert.Equal(resolvedAlreadyCached, context.PrewarmedResolved is not null);
        var (resolved, diagnostics) = await ports.ResolveCadAsync(context, CancellationToken.None);
        var before = vm.PadInspectorUi.Snapshot;
        if (change != WorkflowChange.None)
        {
            vm.InvalidateWorkflowDataSnapshot();
        }

        if (change == WorkflowChange.InvalidatedAndRebuilt)
        {
            _ = FreeformHelperViewModelPrivateAccess.BuildWorkflowDataSnapshot(vm);
        }

        var builds = vm.WorkflowDataSnapshotBuildCount;
        var applied = ports.ApplyCad(context, resolved, diagnostics);

        Assert.Equal(change == WorkflowChange.None, applied);
        if (applied)
        {
            Assert.NotSame(before, vm.PadInspectorUi.Snapshot);
        }
        else
        {
            Assert.Same(before, vm.PadInspectorUi.Snapshot);
            // Rejecting a stale result does not rebuild the workflow data.
            Assert.Equal(builds, vm.WorkflowDataSnapshotBuildCount);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Inspector")]
    private static extern PadInspectorOwner Inspector(FreeformHelperViewModel viewModel);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "InvalidateNotchCompensationCache")]
    private static extern void InvalidateNotchCompensationCache(FreeformHelperViewModel viewModel);

    private static InspectorRefreshPorts<DeferredCadInspectorContext> Ports(
        InspectorRefreshOwner<DeferredCadInspectorContext> owner) =>
        RefreshOwnerAccess<DeferredCadInspectorContext>.Ports(owner);

    private static PadInspectorRequestState Requests(InspectorRefreshOwner<DeferredCadInspectorContext> owner) =>
        RefreshOwnerAccess<DeferredCadInspectorContext>.Requests(owner);

    private static class RefreshOwnerAccess<TContext>
        where TContext : class
    {
        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_ports")]
        public static extern ref InspectorRefreshPorts<TContext> Ports(InspectorRefreshOwner<TContext> owner);

        [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_requests")]
        public static extern ref PadInspectorRequestState Requests(InspectorRefreshOwner<TContext> owner);
    }
}
