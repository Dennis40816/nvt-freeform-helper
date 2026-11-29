using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchExportGenerationCacheServiceTests
{
    private static readonly double[] _gridXEdges = [0.0, 10.0];
    private static readonly double[] _gridYEdges = [0.0, 10.0];

    [Theory]
    [InlineData(17UL, 34UL, 3, 1201, NotchExportGenerationCacheLookupStatus.Hit)]
    [InlineData(18UL, 34UL, 3, 1201, NotchExportGenerationCacheLookupStatus.CadSignatureChanged)]
    [InlineData(17UL, 35UL, 3, 1201, NotchExportGenerationCacheLookupStatus.GridSignatureChanged)]
    [InlineData(17UL, 34UL, 4, 1201, NotchExportGenerationCacheLookupStatus.Step3RevisionChanged)]
    [InlineData(17UL, 34UL, 3, 1202, NotchExportGenerationCacheLookupStatus.SettingsFingerprintChanged)]
    public async Task AcquireBatch_RequiresMatchingIdentity(ulong cad, ulong grid, int revision, int fingerprint,
        NotchExportGenerationCacheLookupStatus expected)
    {
        var service = new NotchExportGenerationCacheService();
        var settings = new ProjectSettings();
        var batch = BuildCadAllocationBatch(settings);
        var epoch = service.CaptureGenerationEpoch();
        var first = service.AcquireCadAllocationResolvedBatch(epoch, 17, 34, 3, 1201,
            settings, () => Task.FromResult(batch));
        Assert.Same(batch, await first.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));
        Assert.True(service.TryUpdateProjectedRowCount(epoch, batch, 3));
        Assert.Equal(3, service.GetSnapshot().EntryRowCount);
        var next = service.AcquireCadAllocationResolvedBatch(epoch, cad, grid, revision, fingerprint,
            settings, () => Task.FromResult(batch));
        Assert.Equal(expected, next.Lookup.Status);
        if (expected == NotchExportGenerationCacheLookupStatus.Hit)
        {
            Assert.Same(batch, next.CachedBatch);
            Assert.Null(next.ResolutionTask);
        }
        else
        {
            Assert.True(next.IsTaskOwner);
            Assert.Same(batch, await next.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));
        }
        service.Clear();
        Assert.False(service.GetSnapshot().HasEntry);
        Assert.False(service.IsGenerationEpochCurrent(epoch));
        Assert.False(service.TryUpdateProjectedRowCount(epoch, batch, 4));
    }

    [Fact]
    public void Clear_WithoutEntry_InvalidatesCapturedGenerationEpoch()
    {
        var service = new NotchExportGenerationCacheService();
        var epoch = service.CaptureGenerationEpoch();
        service.Clear();
        Assert.False(service.IsGenerationEpochCurrent(epoch));
        Assert.False(service.GetSnapshot().HasEntry);
        Assert.Equal(0, service.GetSnapshot().StoreCount);
    }

    [Fact]
    public async Task AcquireCadAllocationResolvedBatch_FaultedTaskIsRemovedAndCanRetry()
    {
        const ulong cadFingerprint = 0x11UL;
        const ulong gridFingerprint = 0x22UL;
        const int step3Revision = 3;
        var service = new NotchExportGenerationCacheService();
        var settings = new ProjectSettings();
        var settingsFingerprint = NotchTableGenerator
            .ComputeCadAllocationResolvedBatchSettingsFingerprint(settings);
        var generationEpoch = service.CaptureGenerationEpoch();

        var failedLease = service.AcquireCadAllocationResolvedBatch(
            generationEpoch,
            cadFingerprint,
            gridFingerprint,
            step3Revision,
            settingsFingerprint,
            settings,
            static () => Task.FromException<NotchTableGenerator.CadAllocationResolvedBatch>(
                new InvalidOperationException("synthetic resolution failure")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => failedLease.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));

        var batch = BuildCadAllocationBatch(settings);
        var retryLease = service.AcquireCadAllocationResolvedBatch(
            generationEpoch,
            cadFingerprint,
            gridFingerprint,
            step3Revision,
            settingsFingerprint,
            settings,
            () => Task.FromResult(batch));

        Assert.True(retryLease.IsTaskOwner);
        Assert.Same(batch, await retryLease.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));
        var metrics = service.GetSnapshot();
        Assert.Equal(2, metrics.MissCount);
        Assert.Equal(1, metrics.StoreCount);
    }

    [Fact]
    public async Task AcquireCadAllocationResolvedBatch_FinalOnlyChangeJoinsPendingResolution()
    {
        const ulong cadFingerprint = 0x11UL;
        const ulong gridFingerprint = 0x22UL;
        const int step3Revision = 3;
        var service = new NotchExportGenerationCacheService();
        var firstSettings = new ProjectSettings();
        firstSettings.Notch.EnableTargetCoverageGuard = false;
        var finalOnlySettings = new ProjectSettings();
        finalOnlySettings.Notch.EnableTargetCoverageGuard = true;
        finalOnlySettings.Notch.TargetCoverageCapPercent = 50;
        var settingsFingerprint = NotchTableGenerator
            .ComputeCadAllocationResolvedBatchSettingsFingerprint(firstSettings);
        Assert.Equal(
            settingsFingerprint,
            NotchTableGenerator.ComputeCadAllocationResolvedBatchSettingsFingerprint(finalOnlySettings));

        var batch = BuildCadAllocationBatch(firstSettings);
        var release = new TaskCompletionSource<NotchTableGenerator.CadAllocationResolvedBatch>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var generationEpoch = service.CaptureGenerationEpoch();
        var firstLease = service.AcquireCadAllocationResolvedBatch(
            generationEpoch,
            cadFingerprint,
            gridFingerprint,
            step3Revision,
            settingsFingerprint,
            firstSettings,
            () => release.Task.WaitAsync(TestContext.Current.CancellationToken));
        var joinedLease = service.AcquireCadAllocationResolvedBatch(
            generationEpoch,
            cadFingerprint,
            gridFingerprint,
            step3Revision,
            settingsFingerprint,
            finalOnlySettings,
            static () => throw new InvalidOperationException("Join must not run a second factory."));

        Assert.True(firstLease.IsTaskOwner);
        Assert.False(joinedLease.IsTaskOwner);
        Assert.Same(firstLease.ResolutionTask, joinedLease.ResolutionTask);
        release.SetResult(batch);
        await Task.WhenAll(
            firstLease.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken),
            joinedLease.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));

        var metrics = service.GetSnapshot();
        Assert.Equal(1, metrics.MissCount);
        Assert.Equal(1, metrics.StoreCount);
    }

    [Fact]
    public async Task Clear_DetachesPendingResolutionAndRejectsItsStoreBeforeRetry()
    {
        const ulong cadFingerprint = 0x11UL;
        const ulong gridFingerprint = 0x22UL;
        const int step3Revision = 3;
        var service = new NotchExportGenerationCacheService();
        var settings = new ProjectSettings();
        var settingsFingerprint = NotchTableGenerator
            .ComputeCadAllocationResolvedBatchSettingsFingerprint(settings);
        var batch = BuildCadAllocationBatch(settings);
        var release = new TaskCompletionSource<NotchTableGenerator.CadAllocationResolvedBatch>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var staleEpoch = service.CaptureGenerationEpoch();
        var staleLease = service.AcquireCadAllocationResolvedBatch(
            staleEpoch,
            cadFingerprint,
            gridFingerprint,
            step3Revision,
            settingsFingerprint,
            settings,
            () => release.Task.WaitAsync(TestContext.Current.CancellationToken));

        service.Clear();
        release.SetResult(batch);
        Assert.Same(batch, await staleLease.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));
        Assert.False(service.IsGenerationEpochCurrent(staleEpoch));
        var staleMetrics = service.GetSnapshot();
        Assert.False(staleMetrics.HasEntry);
        Assert.Equal(0, staleMetrics.StoreCount);

        var retryLease = service.AcquireCadAllocationResolvedBatch(
            service.CaptureGenerationEpoch(),
            cadFingerprint,
            gridFingerprint,
            step3Revision,
            settingsFingerprint,
            settings,
            () => Task.FromResult(batch));
        Assert.True(retryLease.IsTaskOwner);
        Assert.Same(batch, await retryLease.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));
        var retryMetrics = service.GetSnapshot();
        Assert.Equal(2, retryMetrics.MissCount);
        Assert.Equal(1, retryMetrics.StoreCount);
    }

    [Fact]
    public async Task AcquireCadAllocationResolvedBatch_FingerprintCollisionDoesNotJoinIncompatibleTask()
    {
        const ulong cadFingerprint = 0x11UL;
        const ulong gridFingerprint = 0x22UL;
        const int step3Revision = 3;
        var service = new NotchExportGenerationCacheService();
        var firstSettings = new ProjectSettings();
        firstSettings.Notch.BoundaryVirtualAreaCapRatio = 7.4079;
        firstSettings.Notch.MultiOwnerStrictOverlapPercent = 66.73;
        var collidingSettings = new ProjectSettings();
        collidingSettings.Notch.BoundaryVirtualAreaCapRatio = 1.6586;
        collidingSettings.Notch.MultiOwnerStrictOverlapPercent = 79.07;
        var settingsFingerprint = NotchTableGenerator
            .ComputeCadAllocationResolvedBatchSettingsFingerprint(firstSettings);
        Assert.Equal(
            settingsFingerprint,
            NotchTableGenerator.ComputeCadAllocationResolvedBatchSettingsFingerprint(collidingSettings));

        var firstBatch = BuildCadAllocationBatch(firstSettings);
        var collidingBatch = BuildCadAllocationBatch(collidingSettings);
        var firstRelease = new TaskCompletionSource<NotchTableGenerator.CadAllocationResolvedBatch>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var collidingRelease = new TaskCompletionSource<NotchTableGenerator.CadAllocationResolvedBatch>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var generationEpoch = service.CaptureGenerationEpoch();
        var firstLease = service.AcquireCadAllocationResolvedBatch(
            generationEpoch,
            cadFingerprint,
            gridFingerprint,
            step3Revision,
            settingsFingerprint,
            firstSettings,
            () => firstRelease.Task.WaitAsync(TestContext.Current.CancellationToken));
        var collidingLease = service.AcquireCadAllocationResolvedBatch(
            generationEpoch,
            cadFingerprint,
            gridFingerprint,
            step3Revision,
            settingsFingerprint,
            collidingSettings,
            () => collidingRelease.Task.WaitAsync(TestContext.Current.CancellationToken));

        try
        {
            Assert.True(firstLease.IsTaskOwner);
            Assert.True(collidingLease.IsTaskOwner);
            Assert.NotSame(firstLease.ResolutionTask, collidingLease.ResolutionTask);
        }
        finally
        {
            firstRelease.TrySetResult(firstBatch);
            collidingRelease.TrySetResult(collidingBatch);
            await Task.WhenAll(
                firstLease.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken),
                collidingLease.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));
        }

        var metrics = service.GetSnapshot();
        Assert.Equal(2, metrics.MissCount);
        Assert.Equal(1, metrics.StoreCount);
    }

    private static CadPadSet BuildCadSet(double offsetX = 0.0)
    {
        var polygon = new Polygon2(new[]
        {
            new Point2(0 + offsetX, 0),
            new Point2(10 + offsetX, 0),
            new Point2(10 + offsetX, 10),
            new Point2(0 + offsetX, 10),
        });
        var cadPad = new CadPad(10, "CAD10", "L1", polygon);
        return new CadPadSet(new[] { cadPad });
    }

    private static RegularGrid BuildGrid()
    {
        var polygon = new Polygon2(new[]
        {
            new Point2(0, 0),
            new Point2(10, 0),
            new Point2(10, 10),
            new Point2(0, 10),
        });
        var pad = new RegularPad(0, 0, 100, polygon);
        return new RegularGrid(
            rows: 1,
            cols: 1,
            xEdges: _gridXEdges,
            yEdges: _gridYEdges,
            pads: new[] { pad });
    }

    private static NotchTableGenerator.CadAllocationResolvedBatch BuildCadAllocationBatch(
        ProjectSettings settings)
    {
        var cad = BuildCadSet();
        var grid = BuildGrid();
        grid.Pads[0].Freeform = FreeformType.XWay;
        grid.Pads[0].MatchedCadPadId = cad.Pads[0].Id;
        grid.Pads[0].MatchScore = 1.0;
        return new NotchTableGenerator().ResolveCadAllocationBatch(cad, grid, settings);
    }

}
