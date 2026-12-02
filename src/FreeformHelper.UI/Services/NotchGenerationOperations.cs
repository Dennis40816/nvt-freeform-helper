// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Services;

internal sealed record NotchGenerationOperations(
    Func<WorkflowExecutionResult> ReadTagSource,
    Func<CadPadSet, RegularGrid, WorkflowDataSnapshot?, NotchGenerationInputs> PrepareInputs,
    Func<long> ReadFinalProjectionRevision,
    Func<int> ReadSourceRevision,
    Func<long, int, bool> IsFinalProjectionCurrent,
    Action<NotchTableGenerator.CadAllocationResolvedBatch?, NotchTableGenerator.CadAllocationSparseResultRequest?, RegularGrid> PromoteSparseResult,
    Action<NotchTable> AcceptTable,
    Action BeginBusy,
    Action EndBusy,
    Action<double> SetProgress,
    Action<string> SetProgressText,
    Action<string> SetStatus);

internal sealed record NotchGenerationInputs(
    ProjectSettings ExportSettings,
    HashSet<int>? ActiveRegularPadIds,
    int ActiveRegularHash,
    int Step3Revision,
    NotchTableGenerator.CadAllocationSparseResultRequest? SelectedSparseResultRequest,
    int SettingsFingerprint,
    ulong CadFingerprint,
    ulong GridFingerprint,
    WorkflowDataSnapshot WorkflowSnapshot);
