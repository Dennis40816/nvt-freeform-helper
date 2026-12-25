using FreeformHelper.Application.CadEditing;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadExport;
using FreeformHelper.UI.ViewModels.Project;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private readonly DxfLayerImagePreferenceState _dxfLayerImagePreferenceState;

    private DxfLayerImageExportRequest _dxfLayerImageExportPreferences => _dxfLayerImagePreferenceState.Value;

    internal void RememberDxfLayerImageExportRequest(DxfLayerImageExportRequest request) =>
        _dxfLayerImagePreferenceState.Remember(request with
        {
            LayerName = DxfEditRules.OriginalLayerName(_projectFile.DxfLayerRenames, request.LayerName)
        });

    private DxfLayerImageExportRequest ProjectImagePreferences()
    {
        var saved = _dxfLayerImageExportPreferences;
        return saved with { LayerName = DxfEditRules.ProjectLayerName(_projectFile.DxfLayerRenames, saved.LayerName) };
    }

    internal LayerImageExportContext BuildLayerImageExportContext(
        IReadOnlyList<CadPad> pads, Func<string, string, Task<string?>> pickSavePathAsync) =>
        CadExport.BuildLayerImageExportContext(pads, pickSavePathAsync);

    private void ApplyDxfLayerImageExportSnapshot(UiViewSnapshot snapshot) =>
        _dxfLayerImagePreferenceState.Apply(snapshot);
}
