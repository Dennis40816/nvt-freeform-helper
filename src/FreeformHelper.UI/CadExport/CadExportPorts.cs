// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.CadExport;

// Live UI-thread readers. Each operation captures only the inputs it needs before its dialog await.
internal sealed record CadExportInputs(
    Func<IReadOnlyList<CadPad>> VisiblePads,
    Func<string?> ReferenceLayerName,
    Func<(int? X, int? Y)> ActiveAreaPixels,
    Func<DxfLayerImageExportRequest> ImagePreferences,
    Func<object> ProjectIdentity);

internal sealed record CadExportEffects(
    Action<string> SetStatus,
    Action<string, Exception> SetStatusError,
    Action<DxfLayerImageExportRequest> RememberImagePreferences,
    Func<Func<Task>, Task> RunWithOverlayAsync);

internal interface ICadExportWorkflow
{
    Task ExportDxfAsync(bool visibleOnly);
    Task ExportLayerImageAsync();
    Func<LayerImageExportContext> CaptureLayerImageExport(
        IReadOnlyList<CadPad> pads, Func<string, string, Task<string?>> pickSavePathAsync);
}
