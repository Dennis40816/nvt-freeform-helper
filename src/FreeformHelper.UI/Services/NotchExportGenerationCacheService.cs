using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Caches the Step 5 generation artifact for one source/revision/settings identity.
/// </summary>
public sealed class NotchExportGenerationCacheService
{

    private readonly Lock _generationEpochGate = new();
    private CacheEntry? _entry;
    private CadAllocationInFlightEntry? _cadAllocationInFlight;
    private long _generationEpoch;
    private long _hitCount;
    private long _missCount;
    private long _storeCount;
    private long _clearCount;

    internal long CaptureGenerationEpoch() => Interlocked.Read(ref _generationEpoch);

    internal bool IsGenerationEpochCurrent(long expectedEpoch) =>
        Interlocked.Read(ref _generationEpoch) == expectedEpoch;

    internal NotchCadAllocationBatchLease AcquireCadAllocationResolvedBatch(
        long expectedEpoch,
        ulong cadFingerprint,
        ulong gridFingerprint,
        int step3Revision,
        int settingsFingerprint,
        ProjectSettings settings,
        Func<Task<NotchTableGenerator.CadAllocationResolvedBatch>> taskFactory)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(taskFactory);

        lock (_generationEpochGate)
        {
            var status = GetLookupStatus(
                cadFingerprint,
                gridFingerprint,
                step3Revision,
                settingsFingerprint,
                _entry);
            if (status == NotchExportGenerationCacheLookupStatus.Hit)
            {
                if (_entry is not { Batch: { } storedBatch })
                {
                    status = NotchExportGenerationCacheLookupStatus.Empty;
                }
                else if (!NotchTableGenerator.IsCadAllocationResolvedBatchCompatible(storedBatch, settings))
                {
                    status = NotchExportGenerationCacheLookupStatus.SettingsFingerprintChanged;
                }
            }

            var lookup = CreateLookup(
                status,
                cadFingerprint,
                gridFingerprint,
                step3Revision,
                settingsFingerprint,
                _entry);
            if (status == NotchExportGenerationCacheLookupStatus.Hit &&
                _entry is { Batch: { } cachedBatch })
            {
                _hitCount++;
                return new NotchCadAllocationBatchLease(cachedBatch, null, false, lookup);
            }

            if (_cadAllocationInFlight is { } inFlight &&
                inFlight.Matches(
                    expectedEpoch,
                    cadFingerprint,
                    gridFingerprint,
                    step3Revision,
                    settingsFingerprint,
                    settings))
            {
                return new NotchCadAllocationBatchLease(null, inFlight.Task, false, lookup);
            }

            _missCount++;
            var entry = new CadAllocationInFlightEntry(
                expectedEpoch,
                cadFingerprint,
                gridFingerprint,
                step3Revision,
                settingsFingerprint,
                settings);
            _cadAllocationInFlight = entry;
            entry.Task = ResolveAndStoreCadAllocationBatchAsync(entry, taskFactory);
            return new NotchCadAllocationBatchLease(null, entry.Task, true, lookup);
        }
    }

    private async Task<NotchTableGenerator.CadAllocationResolvedBatch> ResolveAndStoreCadAllocationBatchAsync(
        CadAllocationInFlightEntry inFlight,
        Func<Task<NotchTableGenerator.CadAllocationResolvedBatch>> taskFactory)
    {
        try
        {
            var batch = await taskFactory().ConfigureAwait(false);
            lock (_generationEpochGate)
            {
                if (_generationEpoch == inFlight.GenerationEpoch &&
                    ReferenceEquals(_cadAllocationInFlight, inFlight))
                {
                    _entry = new CacheEntry(
                        CadSignature: inFlight.CadSignature,
                        GridSignature: inFlight.GridSignature,
                        Step3Revision: inFlight.Step3Revision,
                        SettingsFingerprint: inFlight.SettingsFingerprint,
                        Batch: batch,
                        EntryRowCount: 0);
                    _storeCount++;
                }
            }

            return batch;
        }
        finally
        {
            lock (_generationEpochGate)
            {
                if (ReferenceEquals(_cadAllocationInFlight, inFlight))
                {
                    _cadAllocationInFlight = null;
                }
            }
        }
    }

    internal bool TryUpdateProjectedRowCount(
        long expectedEpoch,
        NotchTableGenerator.CadAllocationResolvedBatch batch,
        int projectedRowCount)
    {
        ArgumentNullException.ThrowIfNull(batch);

        lock (_generationEpochGate)
        {
            if (_generationEpoch != expectedEpoch ||
                _entry is not { Batch: { } cachedBatch } entry ||
                !ReferenceEquals(cachedBatch, batch))
            {
                return false;
            }

            _entry = entry with { EntryRowCount = Math.Max(0, projectedRowCount) };
            return true;
        }
    }

    internal void InvalidateCadAllocationProjectedRowCount()
    {
        lock (_generationEpochGate)
        {
            if (_entry is { Batch: not null } entry)
            {
                _entry = entry with { EntryRowCount = 0 };
            }
        }
    }

    public void Clear()
    {
        lock (_generationEpochGate)
        {
            Interlocked.Increment(ref _generationEpoch);
            _cadAllocationInFlight = null;

            if (_entry is null)
            {
                return;
            }

            _entry = null;
            _clearCount++;
        }
    }

    public NotchExportGenerationCacheMetricsSnapshot GetSnapshot()
    {
        return _entry is null
            ? new NotchExportGenerationCacheMetricsSnapshot(
                HasEntry: false,
                EntryRowCount: 0,
                CadSignature: 0,
                GridSignature: 0,
                Step3Revision: -1,
                SettingsFingerprint: 0,
                HitCount: _hitCount,
                MissCount: _missCount,
                StoreCount: _storeCount,
                ClearCount: _clearCount)
            : new NotchExportGenerationCacheMetricsSnapshot(
                HasEntry: true,
                EntryRowCount: _entry.EntryRowCount,
                CadSignature: _entry.CadSignature,
                GridSignature: _entry.GridSignature,
                Step3Revision: _entry.Step3Revision,
                SettingsFingerprint: _entry.SettingsFingerprint,
                HitCount: _hitCount,
                MissCount: _missCount,
                StoreCount: _storeCount,
                ClearCount: _clearCount);
    }

    private static NotchExportGenerationCacheLookup CreateLookup(
        NotchExportGenerationCacheLookupStatus status,
        ulong cadFingerprint,
        ulong gridFingerprint,
        int step3Revision,
        int settingsFingerprint,
        CacheEntry? cachedEntry)
    {
        return new NotchExportGenerationCacheLookup(
            Status: status,
            RequestedCadSignature: cadFingerprint,
            RequestedGridSignature: gridFingerprint,
            RequestedStep3Revision: step3Revision,
            RequestedSettingsFingerprint: settingsFingerprint,
            CachedCadSignature: cachedEntry?.CadSignature ?? 0,
            CachedGridSignature: cachedEntry?.GridSignature ?? 0,
            CachedStep3Revision: cachedEntry?.Step3Revision ?? -1,
            CachedSettingsFingerprint: cachedEntry?.SettingsFingerprint ?? 0);
    }

    private static NotchExportGenerationCacheLookupStatus GetLookupStatus(
        ulong cadFingerprint,
        ulong gridFingerprint,
        int step3Revision,
        int settingsFingerprint,
        CacheEntry? cachedEntry)
    {
        return cachedEntry is null
            ? NotchExportGenerationCacheLookupStatus.Empty
            : cachedEntry.CadSignature != cadFingerprint
                ? NotchExportGenerationCacheLookupStatus.CadSignatureChanged
                : cachedEntry.GridSignature != gridFingerprint
                    ? NotchExportGenerationCacheLookupStatus.GridSignatureChanged
                    : cachedEntry.Step3Revision != step3Revision
                        ? NotchExportGenerationCacheLookupStatus.Step3RevisionChanged
                        : cachedEntry.SettingsFingerprint != settingsFingerprint
                            ? NotchExportGenerationCacheLookupStatus.SettingsFingerprintChanged
                            : NotchExportGenerationCacheLookupStatus.Hit;
    }

    private sealed record CacheEntry(
        ulong CadSignature,
        ulong GridSignature,
        int Step3Revision,
        int SettingsFingerprint,
        NotchTableGenerator.CadAllocationResolvedBatch? Batch,
        int EntryRowCount);

    private sealed record CadAllocationInFlightEntry(
        long GenerationEpoch,
        ulong CadSignature,
        ulong GridSignature,
        int Step3Revision,
        int SettingsFingerprint,
        ProjectSettings Settings)
    {
        public Task<NotchTableGenerator.CadAllocationResolvedBatch> Task { get; set; } = null!;

        public bool Matches(
            long expectedEpoch,
            ulong cadFingerprint,
            ulong gridFingerprint,
            int expectedStep3Revision,
            int expectedSettingsFingerprint,
            ProjectSettings expectedSettings) =>
            GenerationEpoch == expectedEpoch &&
            CadSignature == cadFingerprint &&
            GridSignature == gridFingerprint &&
            Step3Revision == expectedStep3Revision &&
            SettingsFingerprint == expectedSettingsFingerprint &&
            NotchTableGenerator.HaveEquivalentCadAllocationResolutionSettings(
                Settings,
                expectedSettings);
    }
}

internal readonly record struct NotchCadAllocationBatchLease(
    NotchTableGenerator.CadAllocationResolvedBatch? CachedBatch,
    Task<NotchTableGenerator.CadAllocationResolvedBatch>? ResolutionTask,
    bool IsTaskOwner,
    NotchExportGenerationCacheLookup Lookup);

public readonly record struct NotchExportGenerationCacheLookup(
    NotchExportGenerationCacheLookupStatus Status,
    ulong RequestedCadSignature,
    ulong RequestedGridSignature,
    int RequestedStep3Revision,
    int RequestedSettingsFingerprint,
    ulong CachedCadSignature,
    ulong CachedGridSignature,
    int CachedStep3Revision,
    int CachedSettingsFingerprint);

public enum NotchExportGenerationCacheLookupStatus
{
    Hit,
    Empty,
    CadSignatureChanged,
    GridSignatureChanged,
    Step3RevisionChanged,
    SettingsFingerprintChanged,
}

public readonly record struct NotchExportGenerationCacheMetricsSnapshot(
    bool HasEntry,
    int EntryRowCount,
    ulong CadSignature,
    ulong GridSignature,
    int Step3Revision,
    int SettingsFingerprint,
    long HitCount,
    long MissCount,
    long StoreCount,
    long ClearCount);
