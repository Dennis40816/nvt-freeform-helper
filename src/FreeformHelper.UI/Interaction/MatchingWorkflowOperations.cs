// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.ViewModels.Grid;

namespace FreeformHelper.UI.Interaction;

/// <summary>Connects the matching child to shared project, progress and workflow operations.</summary>
internal readonly record struct MatchingWorkflowOperations(
    Func<GridMatchingOwner> CreateWorkflow,
    Func<Action<bool>, Action<double>, Func<Action<double>, Task>, Action<Exception>, Action, Task> RunMatchAsync,
    Func<PadMatchResult> ReadLatestPadMatch,
    Func<CadPadSet, RegularGrid, MatchingSettings, PadMatchResult, IReadOnlyDictionary<int, FreeformType>> BuildFreeformAssignments,
    Func<string, string> PresentFreeformSummary,
    Action<string> ReportFreeformSuccess,
    Action<Exception> ReportFreeformError,
    Action ClearStep1Result,
    Action ClearStep2Result,
    Action<Action, string> PushUndo);
