// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class NotchExportGenerationCacheBehaviorTests
{
    [Fact]
    public async Task Acquire_AfterRegularRemapping_ProjectsNewRowsAndRejectsThePreviousGrid()
    {
        var service = new NotchExportGenerationCacheService();
        var (cad, originalGrid, settings) = CreateScenario();
        var fingerprint = NotchTableGenerator.ComputeCadAllocationResolvedBatchSettingsFingerprint(settings);
        var epoch = service.CaptureGenerationEpoch();
        var originalKey = NotchExportFingerprints.BuildComputationGridFingerprint(1, originalGrid.Pads.Count);
        var original = service.AcquireCadAllocationResolvedBatch(epoch, 17, originalKey, 3, fingerprint, settings,
            () => Task.FromResult(new NotchTableGenerator().ResolveCadAllocationBatch(cad, originalGrid, settings)));
        var originalBatch = await original.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, Assert.Single(NotchTableGenerator.ProjectCadAllocationResolvedBatch(originalBatch, settings).Rows).DiffIndex);
        var (_, remappedGrid, _) = CreateScenario();
        remappedGrid.Pads[0].DiffIndex = 3;
        remappedGrid.Pads[3].DiffIndex = 0;
        var remappedKey = NotchExportFingerprints.BuildComputationGridFingerprint(2, remappedGrid.Pads.Count);

        var changed = service.AcquireCadAllocationResolvedBatch(epoch, 17, remappedKey, 3, fingerprint, settings,
            () => Task.FromResult(new NotchTableGenerator().ResolveCadAllocationBatch(cad, remappedGrid, settings)));
        var remappedBatch = await changed.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(NotchExportGenerationCacheLookupStatus.GridSignatureChanged, changed.Lookup.Status);
        var row = Assert.Single(NotchTableGenerator.ProjectCadAllocationResolvedBatch(remappedBatch, settings).Rows);
        Assert.Equal(3, row.DiffIndex);
        Assert.Equal(3, row.Values[0]);
        var cached = service.AcquireCadAllocationResolvedBatch(epoch, 17, remappedKey, 3, fingerprint, settings,
            static () => throw new InvalidOperationException("A current batch must be reused."));
        Assert.Same(remappedBatch, cached.CachedBatch);
        var previous = service.AcquireCadAllocationResolvedBatch(epoch, 17, originalKey, 3, fingerprint, settings,
            () => Task.FromResult(originalBatch));
        Assert.Null(previous.CachedBatch);
        Assert.Equal(NotchExportGenerationCacheLookupStatus.GridSignatureChanged, previous.Lookup.Status);
        Assert.Same(originalBatch, await previous.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Acquire_ChangedSettingsKey_ReportsBothKeysAndKeepsOriginalBatchWhilePending()
    {
        var service = new NotchExportGenerationCacheService();
        var (cad, grid, settings) = CreateScenario();
        var batch = new NotchTableGenerator().ResolveCadAllocationBatch(cad, grid, settings);
        var epoch = service.CaptureGenerationEpoch();
        var original = service.AcquireCadAllocationResolvedBatch(epoch, 17, 34, 3, 1201, settings,
            () => Task.FromResult(batch));
        Assert.Same(batch, await original.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken));
        var completion = new TaskCompletionSource<NotchTableGenerator.CadAllocationResolvedBatch>(TaskCreationOptions.RunContinuationsAsynchronously);
        var changed = service.AcquireCadAllocationResolvedBatch(epoch, 17, 34, 3, 1202, settings,
            () => completion.Task.WaitAsync(TestContext.Current.CancellationToken));
        try
        {
            Assert.Equal(NotchExportGenerationCacheLookupStatus.SettingsFingerprintChanged, changed.Lookup.Status);
            Assert.Equal(1201, changed.Lookup.CachedSettingsFingerprint);
            Assert.Equal(1202, changed.Lookup.RequestedSettingsFingerprint);
            Assert.Equal(1201, service.GetSnapshot().SettingsFingerprint);
            var cached = service.AcquireCadAllocationResolvedBatch(epoch, 17, 34, 3, 1201, settings,
                static () => throw new InvalidOperationException("The accepted batch remains reusable."));
            Assert.Same(batch, cached.CachedBatch);
        }
        finally
        {
            completion.TrySetResult(batch);
            await changed.ResolutionTask!.WaitAsync(TestContext.Current.CancellationToken);
        }
        Assert.Equal(1202, service.GetSnapshot().SettingsFingerprint);
    }

    private static (CadPadSet Cad, RegularGrid Grid, ProjectSettings Settings) CreateScenario()
    {
        var grid = TestGeometryFactory.CreateRegularGrid(2, 2, cellWidth: 10, cellHeight: 10,
            diffIndexSelector: static (row, col) => (row * 2) + col);
        var cad = TestGeometryFactory.CreateCadPad(42, "PAD", 2, 1, 8, 9);
        grid.Pads[0].Freeform = FreeformType.XWay;
        grid.Pads[0].MatchedCadPadId = cad.Id;
        grid.Pads[0].MatchScore = 1;
        var settings = new ProjectSettings
        {
            Notch = new NotchSettings { EnabledVersions = [NotchAlgorithmVersion.V21] },
        };
        return (new CadPadSet([cad]), grid, settings);
    }
}
