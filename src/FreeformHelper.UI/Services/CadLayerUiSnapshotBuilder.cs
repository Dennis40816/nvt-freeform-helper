using FreeformHelper.Application.CadEditing;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Builds a single UI snapshot for CAD-layer dependent controls during DXF/project load.
/// This keeps layer-name discovery and option shaping off the UI thread.
/// </summary>
public static class CadLayerUiSnapshotBuilder
{
    /// <summary>Resolves layer visibility by original name and presents the current project names.</summary>
    public static CadLayerUiSnapshot Build(
        CadLayerUiSnapshotRequest request, IReadOnlyDictionary<string, string>? renames = null,
        IReadOnlyCollection<string>? replayLayerNames = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        List<string> layerNames = BuildLayerToggleNames(request.Cad, request.Catalog, renames, replayLayerNames);
        Dictionary<string, bool> layerSelectionLookup = BuildLayerSelectionLookup(request.LayerSelections);
        var toggleStates = new List<CadLayerToggleState>(layerNames.Count);
        foreach (string name in layerNames)
        {
            string original = DxfEditRules.OriginalLayerName(renames, name);
            bool selected = layerSelectionLookup.TryGetValue(original, out bool saved)
                ? saved
                : ShouldSelectLayerByDefault(original, request.Catalog);
            toggleStates.Add(new CadLayerToggleState(name, selected, original));
        }

        List<string> namedLayers = layerNames.Where(static name => !string.IsNullOrWhiteSpace(name)).ToList();
        List<BoundLayerOption> boundLayerOptions = BuildBoundLayerOptions(
            namedLayers,
            request.PendingBoundLayerName,
            request.SelectedBoundLayerName,
            request.MaxBoundLayerDropdownLayers,
            out string? selectedBoundLayerName,
            out string boundLayerOptionSummary);

        List<RegularSourceLayerOption> regularSourceLayerOptions = BuildRegularSourceLayerOptions(
            layerNames,
            request.PendingRegularSourceLayerName,
            request.SelectedRegularSourceLayerName,
            out string? selectedRegularSourceLayerName);

        string selectedDxfEditTargetLayerName = ResolveDxfEditTargetLayerName(
            namedLayers,
            request.SelectedDxfEditTargetLayerName);
        string selectedDxfEditRotationLayerName = ResolveDxfEditTargetLayerName(
            namedLayers,
            request.SelectedDxfEditRotationLayerName);

        return new CadLayerUiSnapshot(
            ToggleStates: toggleStates,
            HasCadLayers: toggleStates.Count > 0,
            BoundLayerOptions: boundLayerOptions,
            SelectedBoundLayerName: selectedBoundLayerName,
            BoundLayerOptionSummary: boundLayerOptionSummary,
            RegularSourceLayerOptions: regularSourceLayerOptions,
            SelectedRegularSourceLayerName: selectedRegularSourceLayerName,
            DxfEditLayerOptions: namedLayers,
            SelectedDxfEditTargetLayerName: selectedDxfEditTargetLayerName,
            SelectedDxfEditRotationLayerName: selectedDxfEditRotationLayerName);
    }

    private static Dictionary<string, bool> BuildLayerSelectionLookup(IReadOnlyList<LayerSelectionSnapshot>? snapshot)
    {
        if (snapshot is null || snapshot.Count == 0)
        {
            return new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        }

        return snapshot
            .Where(static item => !string.IsNullOrWhiteSpace(item.Name))
            .GroupBy(static item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                static group => group.Key,
                static group => group.Last().IsSelected,
                StringComparer.OrdinalIgnoreCase);
    }

    private static List<string> BuildLayerToggleNames(
        CadPadSet cad, DxfLayerCatalog catalog, IReadOnlyDictionary<string, string>? renames, IReadOnlyCollection<string>? replayLayerNames)
    {
        IReadOnlyList<string> importedNames = LayerFilterUseCase.GetLayerNames(cad);
        if (catalog.Layers.Count == 0 && renames is not { Count: > 0 } && replayLayerNames is not { Count: > 0 })
        {
            return importedNames.ToList();
        }

        return importedNames
            .Concat(catalog.Layers.Select(item => DxfEditRules.ProjectLayerName(renames, item.Name)))
            // A project-created layer first acquires its pads during edit replay, after the initial selection.
            .Concat(renames?.Values ?? [])
            .Concat(replayLayerNames ?? [])
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool ShouldSelectLayerByDefault(string layerName, DxfLayerCatalog catalog)
    {
        return !catalog.TryGetLayer(layerName, out DxfLayerCatalogItem item)
            || item.HasEntitySectionContent
            || string.Equals(layerName, "regular", StringComparison.OrdinalIgnoreCase);
    }

    private static List<BoundLayerOption> BuildBoundLayerOptions(
        List<string> layerNames,
        string? pendingBoundLayerName,
        string? selectedBoundLayerName,
        int maxBoundLayerDropdownLayers,
        out string? resolvedSelectedBoundLayerName,
        out string boundLayerOptionSummary)
    {
        var options = new List<BoundLayerOption>
        {
            new(null, "Auto (visible layers)")
        };

        string? desired = string.IsNullOrWhiteSpace(pendingBoundLayerName)
            ? selectedBoundLayerName
            : pendingBoundLayerName;
        int desiredIndex = desired is null ? -1 : layerNames.BinarySearch(desired, StringComparer.OrdinalIgnoreCase);
        resolvedSelectedBoundLayerName = desiredIndex < 0 ? null : layerNames[desiredIndex];

        IEnumerable<string> displayNames = resolvedSelectedBoundLayerName is not null && desiredIndex >= maxBoundLayerDropdownLayers
            ? layerNames.Take(maxBoundLayerDropdownLayers - 1).Append(resolvedSelectedBoundLayerName)
            : layerNames.Take(maxBoundLayerDropdownLayers);
        options.AddRange(displayNames.Select(static name => new BoundLayerOption(name, name)));

        int displayedLayerCount = options.Count - 1;
        boundLayerOptionSummary = layerNames.Count > displayedLayerCount
            ? $"Hidden bounds layer is valid. Showing {displayedLayerCount}/{layerNames.Count}."
            : "Hidden bounds layer is still valid.";

        return options;
    }

    private static List<RegularSourceLayerOption> BuildRegularSourceLayerOptions(
        List<string> layerNames,
        string? pendingRegularSourceLayerName,
        string? selectedRegularSourceLayerName,
        out string? resolvedSelectedRegularSourceLayerName)
    {
        var options = new List<RegularSourceLayerOption>
        {
            new(null, "Select layer")
        };
        options.AddRange(layerNames.Select(name => new RegularSourceLayerOption(name, name)));

        string? desired = string.IsNullOrWhiteSpace(pendingRegularSourceLayerName)
            ? selectedRegularSourceLayerName
            : pendingRegularSourceLayerName;

        resolvedSelectedRegularSourceLayerName = options.FirstOrDefault(option =>
            string.Equals(option.Name, desired, StringComparison.OrdinalIgnoreCase))?.Name;
        return options;
    }

    private static string ResolveDxfEditTargetLayerName(
        List<string> layerNames,
        string? selectedDxfEditTargetLayerName)
    {
        if (layerNames.Count == 0)
        {
            return string.Empty;
        }

        string? selected = layerNames.FirstOrDefault(name =>
            string.Equals(name, selectedDxfEditTargetLayerName, StringComparison.OrdinalIgnoreCase));
        return selected ?? layerNames[0];
    }
}

/// <summary>Supplies the imported layers and the saved and current choices for the layer controls.</summary>
public sealed record CadLayerUiSnapshotRequest(
    CadPadSet Cad,
    DxfLayerCatalog Catalog,
    IReadOnlyList<LayerSelectionSnapshot>? LayerSelections,
    string? PendingBoundLayerName,
    string? SelectedBoundLayerName,
    string? PendingRegularSourceLayerName,
    string? SelectedRegularSourceLayerName,
    string? SelectedDxfEditTargetLayerName,
    string? SelectedDxfEditRotationLayerName,
    int MaxBoundLayerDropdownLayers);
