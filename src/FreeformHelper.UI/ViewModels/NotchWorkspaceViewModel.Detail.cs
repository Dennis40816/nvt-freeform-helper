// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Presentation;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class NotchWorkspaceViewModel
{
    internal async Task ShowNotchDetailAsync()
    {
        if (!_detailOperations.HasDialogHandler())
        {
            _detailOperations.SetStatus("Notch detail: dialog handler not wired.");
            _detailOperations.Logger.Warn(CultureInfo.InvariantCulture, "Notch detail requested but dialog handler is not wired.");
            return;
        }

        if (!_detailOperations.ReadHasDocuments())
        {
            _detailOperations.SetStatus("Notch detail: import DXF and build grid first.");
            _detailOperations.Logger.Debug(CultureInfo.InvariantCulture, "Notch detail skipped: cad/grid not ready.");
            return;
        }

        var cadId = _detailOperations.ReadSelectedCadId();
        if (cadId is null)
        {
            _detailOperations.SetStatus("Notch detail: select a CAD pad first.");
            _detailOperations.Logger.Debug(CultureInfo.InvariantCulture, "Notch detail skipped: no CAD selected.");
            return;
        }

        var cad = _detailOperations.FindCad(cadId.Value);
        if (cad is null)
        {
            _detailOperations.SetStatus("Notch detail: selected CAD pad not found.");
            _detailOperations.Logger.Warn(
                CultureInfo.InvariantCulture, "Notch detail skipped: selected CAD pad not found (id={0}).", cadId.Value);
            return;
        }

        var (detail, diffMap) = _detailOperations.BuildDetail(cad);
        _detailOperations.Logger.Info(
            CultureInfo.InvariantCulture,
            "Notch detail opened: cadId={0}, dxfIndex={1}, allocations={2}.",
            cad.Id,
            detail.DxfIndex?.ToString(CultureInfo.InvariantCulture) ?? "-",
            detail.Allocations.Count);
        var explanation = BeginNotchRowExplanationAsync(cad, diffMap, detail);
        await _detailOperations.OpenDialogAsync(detail);
        await explanation;
    }

    private Task BeginNotchRowExplanationAsync(
        CadPad selectedCad, IReadOnlyDictionary<int, int> diffMap, NotchDetailViewModel detail)
    {
        var buildExplanation = _detailOperations.CaptureExplanation(selectedCad, diffMap);
        return _detailOperations.RunUiOperationAsync(
            "Notch detail rows",
            async () => detail.ShowExplanation(await Task.Run(buildExplanation)),
            ex =>
            {
                detail.ShowExplanation(NotchDetailExplanation.WithoutRows($"Could not work out the rows: {ex.Message}"));
                _detailOperations.Logger.Error(ex, "Notch detail row explanation failed.");
            });
    }
}
