using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class NotchTableGenerator
{
    private static bool CanBuildVersionRow(
        NotchAlgorithmVersion version,
        RegularPad regularPad,
        CadPad? cadPad) =>
        version switch
        {
            NotchAlgorithmVersion.V21 => regularPad.Freeform != FreeformType.None,
            NotchAlgorithmVersion.V22 => cadPad is not null &&
                regularPad.Freeform is FreeformType.XWay or FreeformType.YWay,
            _ => false,
        };

    private NotchCadRowEligibility EvaluateCadAllocationEligibility(
        CadPad cadPad,
        RegularGrid grid,
        ProjectSettings settings,
        IReadOnlyList<NotchAlgorithmVersion> enabled)
    {
        var allocations = GetOrBuildCadAllocations(cadPad, grid);
        if (allocations.Count == 0)
        {
            return CreateEmptyCadRowEligibility(cadPad.Id, "No regular overlap.");
        }

        var anchor = SelectCadAllocationAnchor(new CadPadId(cadPad.Id), allocations);
        var maxRatio = allocations[0].Ratio;
        if (anchor is null)
        {
            return CreateEmptyCadRowEligibility(cadPad.Id, "No Step2 freeform anchor.");
        }

        var eligible = new List<NotchAlgorithmVersion>();
        var blocked = new List<string>();
        foreach (var version in enabled)
        {
            if (!PassesThresholdForVersion(version, maxRatio, settings.Notch))
            {
                blocked.Add($"{version.ToDisplayLabel()}: below Min share");
                continue;
            }

            if (!CanBuildVersionRow(version, anchor, cadPad))
            {
                blocked.Add($"{version.ToDisplayLabel()}: freeform not compatible ({anchor.Freeform})");
                continue;
            }

            eligible.Add(version);
        }

        var anchorId = new RegularPadId(anchor.RegularPadId);
        var reason = eligible.Count > 0
            ? $"Anchor REG{anchorId.Value}, freeform={anchor.Freeform}."
            : blocked.Count > 0
                ? string.Join("; ", blocked)
                : "No eligible strategy.";

        return new NotchCadRowEligibility(
            CadPadId: cadPad.Id,
            EligibleVersions: eligible,
            EstimatedRowCount: eligible.Count,
            AnchorRegularPadId: anchorId.Value,
            Reason: reason);
    }

    private static NotchCadRowEligibility CreateEmptyCadRowEligibility(int cadPadId, string reason) =>
        new(
            CadPadId: cadPadId,
            EligibleVersions: Array.Empty<NotchAlgorithmVersion>(),
            EstimatedRowCount: 0,
            AnchorRegularPadId: null,
            Reason: reason);

}
