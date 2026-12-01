using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Handles freeform tagging workflows for manual and automatic tagging.
/// </summary>
public sealed class FreeformTaggingUseCase
{
    public static int ApplyManual(RegularGrid grid, IReadOnlyCollection<int> selectedIndices, FreeformType type) =>
        ManualFreeformTagging.Apply(grid, selectedIndices, type);

    public static IReadOnlyDictionary<int, FreeformType> BuildAutoDetectAssignments(
        CadPadSet cad,
        RegularGrid grid,
        MatchingSettings settings,
        PadMatchResult? matchResult = null)
    {
        return FreeformDetector.DetectAssignments(grid, settings, matchResult);
    }

    public static void ApplyAutoDetectAssignments(RegularGrid grid, IReadOnlyDictionary<int, FreeformType> assignments)
    {
        FreeformDetector.ApplyAssignments(grid, assignments);
    }
}
