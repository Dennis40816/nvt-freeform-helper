// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Interaction;

/// <summary>Connects DXF indexing to the shared operation runner and project-bound report presentation.</summary>
internal readonly record struct DxfIndexingOperations(
    Func<IndexMappingOwner> CreateMapping,
    Func<Action<bool>, Action<double>, Func<Action<double>, Task>, Action, Task> RunAsync,
    Func<string> ReadSummary,
    Action<IndexMappingReportViewModel> AttachReport,
    Func<IndexMappingReportViewModel, Task> OpenReportAsync);
