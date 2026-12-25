// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Interaction;

/// <summary>Connects export review to the existing generation, settings and view boundaries.</summary>
internal sealed record NotchExportOperations(
    Func<Func<CadPadSet, RegularGrid, string, bool, Task<NotchTable?>>, NotchExportPorts> CreatePorts,
    NotchExportOperationPorts WorkflowOperations,
    Func<CadPadSet, RegularGrid, string, IProgress<NotchGenerationProgress>, Task<NotchTableGenerationResult?>> GenerateAsync,
    Func<(SimulationSafetyAuditResult? Audit, string? RefreshMessage)> ReadSafetyAudit,
    Func<Func<NotchExportSelectionViewModel, Task<NotchTable?>>?> GetSelectionDialog,
    Action<NotchExportSelectionViewModel> AttachEditing,
    Action<NotchTableRow> PreviewRow,
    Action<NotchExportVersionOption, string> ApplyVersion,
    Action<NotchExportFileTypeOption> FileTypeChanged,
    Action<NotchExportProfileOption> ProfileChanged,
    Action InvalidateProjection,
    Action DropGeneratedTable,
    Action ClearGenerationCache);
