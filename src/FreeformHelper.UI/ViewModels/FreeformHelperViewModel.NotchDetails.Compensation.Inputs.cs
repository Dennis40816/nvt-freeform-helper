using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    private IReadOnlyList<CadPad> ResolveCadPadsForComputationSource()
    {
        return CadPads.Count > 0 || _cad is null
            ? CadPads
            : _cad.Pads.Where(pad => !DxfWorkspace.IsReferenceLayer(pad.Layer)).ToList();
    }

    internal NotchComputationInputs.Counts NotchInputCounts { get; } = new();

    private NotchComputationInputs PrepareNotchInputs(IReadOnlyList<CadPad> source)
    {
        return new NotchComputationInputs(source, CadDocument.IsEffectivelyHidden, _grid, TryGetCadIcIndex, NotchInputCounts);
    }

    private List<CadPad> GetCadPadsForNotchComputation(int targetCadPadId)
    {
        return PrepareNotchInputs(ResolveCadPadsForComputationSource()).SelectPool(targetCadPadId).Pads;
    }

    private HashSet<int>? GetActiveRegularPadIdsForNotchComputation()
    {
        if (_workflowData.LatestPadMatch.RegularToCad.Count == 0)
        {
            return null;
        }

        NotchInputCounts.ActiveSets++;
        return _workflowData.LatestPadMatch.RegularToCad.Keys.ToHashSet();
    }

    private bool TryResolveNotchComputationInputs(
        int cadPadId,
        out CadPad cad,
        out IReadOnlyList<CadPad> allCadPads,
        out IReadOnlySet<int>? activeRegularPadIds)
    {
        cad = null!;
        allCadPads = Array.Empty<CadPad>();
        activeRegularPadIds = null;

        if (_grid is null)
        {
            return false;
        }

        IReadOnlyList<CadPad> source = ResolveCadPadsForComputationSource();
        NotchComputationInputs inputs = PrepareNotchInputs(source);
        allCadPads = inputs.SelectPool(cadPadId).Pads;
        CadPad? targetCad = inputs.FindTarget(cadPadId, source);
        if (targetCad is null)
        {
            return false;
        }

        cad = targetCad;
        activeRegularPadIds = GetActiveRegularPadIdsForNotchComputation();
        return true;
    }
}
