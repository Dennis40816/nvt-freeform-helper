// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.Interaction;

internal sealed record NotchPreviewOperations(
    Func<bool> ReadShowPreview,
    Func<bool> ReadHasGrid,
    Func<NotchPreviewSelectionInput> ReadSelection,
    Func<bool, bool> EnsureWorkflowStep,
    Func<WorkflowExecutionState> ReadExecution,
    Func<IReadOnlyList<int>, IEnumerable<NotchPreviewResolvedInput>> ResolveSelectedCad,
    Action<NotchPreviewCollection> ItemsChanged,
    Action InvalidateCanvas,
    Action<string> SetStatus,
    Action CompleteWorkflowStep,
    Action InvalidateCompensationCache);

internal sealed record NotchPreviewSelectionInput(
    IReadOnlySet<int> SelectedCadIds,
    IEnumerable<int> CadPadIds);

internal sealed record NotchPreviewResolvedInput(int CadPadId, NotchV22ResolvedResult Resolved);
