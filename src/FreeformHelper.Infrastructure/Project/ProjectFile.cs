using System.Text.Json;
using System.Text.Json.Serialization;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Infrastructure.Project;

/// <summary>The JSON project document containing settings, source data, and saved pad edits.</summary>
public sealed class ProjectFile
{
    private Dictionary<int, FreeformType> _freeformOverrides = new();
    private Dictionary<int, double> _cadPadCustomValues = new();
    private HashSet<int> _hiddenCadPadIds = new();
    private HashSet<int> _visibleDuplicateCadPadIds = new();
    private Dictionary<string, string> _dxfLayerRenames = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<int, string> _dxfCadLayerOverrides = new();
    private Dictionary<int, ProjectCadGeometrySnapshot> _dxfCadGeometryOverrides = new();
    private List<ProjectDxfCombinedCadGroup> _dxfCombinedCadGroups = new();
    private Dictionary<int, int> _dxfRegularMappingOverrides = new();
    private Dictionary<int, int> _cadOutputFwDiffIndexOverrides = new();
    private Dictionary<int, int> _cadOutputFwDiffIndexAnchorCadPadByIc = new();
    private Dictionary<string, JsonElement>? _extensionData;

    /// <summary>
    /// A notice set when migration converts the retired computation mode.
    /// Shown and logged after project load and replay; null means no notice. It is not saved.
    /// </summary>
    [JsonIgnore]
    public string? MigrationNotice { get; internal set; }

    /// <summary>The stored schema tag. Migration fills a blank value with <see cref="ProjectSchema.CurrentVersion"/>.</summary>
    public string SchemaVersion { get; set; } = ProjectSchema.CurrentVersion;

    /// <summary>The UTC save timestamp, refreshed by <see cref="JsonProjectStore.SaveAsync"/> before writing.</summary>
    public DateTimeOffset SavedAt { get; set; } = TimeProvider.System.GetUtcNow();

    /// <summary>The DXF source path, preferred unless saved pad IDs depend on an embedded drawing.</summary>
    public string? LastDxfPath { get; set; }

    /// <summary>SHA-256 of the imported DXF bytes. Older projects omit it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DxfSourceSha256 { get; set; }

    /// <summary>The file name saved with embedded DXF bytes. Null means no name was saved.</summary>
    public string? EmbeddedDxfName { get; set; }

    /// <summary>
    /// DXF file bytes used for saved pad IDs or when the source path cannot be loaded.
    /// Null or empty means no embedded DXF can be loaded.
    /// </summary>
    public byte[]? EmbeddedDxf { get; set; }

    /// <summary>Whether saved edits refer to CAD pad IDs assigned in drawing order.</summary>
    public bool HasCadPadEdits() => EditedCadPadIds().Any();

    /// <summary>Old backups could embed an earlier drawing than the one used for edits.</summary>
    public bool IsMissingSourcePads(CadPadSet cad)
    {
        ArgumentNullException.ThrowIfNull(cad);
        if (DxfSourceSha256 is not null || EmbeddedDxf is not { Length: > 0 })
        {
            return false;
        }

        var missing = EditedCadPadIds().ToHashSet();
        // Replay creates merge outputs, so they need not exist in the original DXF.
        missing.ExceptWith(DxfCombinedCadGroups.SelectMany(static group => group.OutputPads).Select(static pad => pad.Id));
        missing.ExceptWith(cad.Pads.Select(static pad => pad.Id));
        return missing.Count > 0;
    }

    private IEnumerable<int> EditedCadPadIds()
    {
        var ids = HiddenCadPadIds.Concat(VisibleDuplicateCadPadIds)
            .Concat(DxfCadLayerOverrides.Keys).Concat(DxfCadGeometryOverrides.Keys)
            .Concat(DxfCombinedCadGroups.SelectMany(static group => group.SourceCadIds))
            .Concat(CadPadCustomValues.Keys).Concat(DxfRegularMappingOverrides.Keys)
            .Concat(CadOutputFwDiffIndexOverrides.Keys).Concat(CadOutputFwDiffIndexAnchorCadPadByIc.Values);
        return CadOutputFwDiffIndexAnchorCadPadId is int anchor ? ids.Append(anchor) : ids;
    }

    /// <summary>
    /// The source label for embedded visibility-mask bytes.
    /// Null or blank uses the mask source file name or a default label when loaded.
    /// </summary>
    public string? EmbeddedRegularVisibilityMaskName { get; set; }

    /// <summary>
    /// Visibility-mask CSV bytes used before the mask source path.
    /// Null uses the path; an empty array is treated as an unavailable embedded mask.
    /// </summary>
    public byte[]? EmbeddedRegularVisibilityMask { get; set; }

    /// <summary>Inputs for grid, matching, and notch computation. Migration replaces null with default settings.</summary>
    public ProjectSettings Settings { get; set; } = new();

    /// <summary>Saved UI preferences, including display and import state. Migration replaces null with defaults.</summary>
    public ProjectUiSnapshot UiSnapshot { get; set; } = new();

    /// <summary>
    /// Saved freeform types keyed by zero-based regular pad index.
    /// Values are None, XWay, YWay, or XYWay; None preserves an explicit cleared tag.
    /// Null becomes empty, so no saved tags are applied.
    /// </summary>
    public Dictionary<int, FreeformType> FreeformOverrides
    {
        get => _freeformOverrides;
        set => _freeformOverrides = CopyOrEmpty(value);
    }

    /// <summary>
    /// User-entered numeric values keyed by CAD pad ID. No physical unit is defined here.
    /// Missing entries read as zero in the editor. Null becomes an empty dictionary.
    /// </summary>
    public Dictionary<int, double> CadPadCustomValues
    {
        get => _cadPadCustomValues;
        set => _cadPadCustomValues = CopyOrEmpty(value);
    }

    /// <summary>
    /// CAD pad IDs hidden by saved edits, including merge sources.
    /// Null becomes empty; no explicit hidden IDs are then restored from this set.
    /// </summary>
    public HashSet<int> HiddenCadPadIds
    {
        get => _hiddenCadPadIds;
        set => _hiddenCadPadIds = CopyOrEmpty(value);
    }

    /// <summary>
    /// Duplicate CAD pad IDs restored to visibility instead of being hidden automatically.
    /// Null becomes empty, so no duplicate visibility exceptions are restored.
    /// </summary>
    public HashSet<int> VisibleDuplicateCadPadIds
    {
        get => _visibleDuplicateCadPadIds;
        set => _visibleDuplicateCadPadIds = CopyOrEmpty(value);
    }

    /// <summary>Project layer names keyed by the original DXF layer name. Older projects have no renames.</summary>
    public Dictionary<string, string> DxfLayerRenames
    {
        get => _dxfLayerRenames;
        set => _dxfLayerRenames = new(value ?? [], StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Replacement layer names keyed by CAD pad ID. Replay ignores blank names.
    /// Null becomes empty, so no layer overrides are applied.
    /// </summary>
    public Dictionary<int, string> DxfCadLayerOverrides
    {
        get => _dxfCadLayerOverrides;
        set => _dxfCadLayerOverrides = CopyOrEmpty(value);
    }

    /// <summary>
    /// Replacement geometry keyed by CAD pad ID. Replay requires at least three vertices per override.
    /// Null becomes empty, so no geometry overrides are applied.
    /// </summary>
    public Dictionary<int, ProjectCadGeometrySnapshot> DxfCadGeometryOverrides
    {
        get => _dxfCadGeometryOverrides;
        set => _dxfCadGeometryOverrides = CopyOrEmpty(value);
    }

    /// <summary>
    /// Merged groups replayed by group ID after layer and geometry edits.
    /// Null becomes empty, so no saved merges are replayed.
    /// </summary>
    public List<ProjectDxfCombinedCadGroup> DxfCombinedCadGroups
    {
        get => _dxfCombinedCadGroups;
        set => _dxfCombinedCadGroups = CopyOrEmpty(value);
    }

    /// <summary>
    /// Manual CAD-to-regular matches keyed by CAD pad ID, with zero-based regular pad IDs as values.
    /// Null becomes empty, leaving matching without manual overrides.
    /// </summary>
    public Dictionary<int, int> DxfRegularMappingOverrides
    {
        get => _dxfRegularMappingOverrides;
        set => _dxfRegularMappingOverrides = CopyOrEmpty(value);
    }

    /// <summary>
    /// Manual output diff indices keyed by CAD pad ID. Indices are nonnegative and zero-based within each IC.
    /// Null becomes empty, leaving output indexing without manual overrides.
    /// </summary>
    public Dictionary<int, int> CadOutputFwDiffIndexOverrides
    {
        get => _cadOutputFwDiffIndexOverrides;
        set => _cadOutputFwDiffIndexOverrides = CopyOrEmpty(value);
    }

    /// <summary>
    /// Load-only alias for <see cref="CadOutputFwDiffIndexOverrides"/>.
    /// A non-null value is copied only while the current map is empty; the getter returns null and is omitted on save.
    /// </summary>
    [JsonPropertyName("dxfVisibleIndexOverrides")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? DxfVisibleIndexOverrides
    {
        get => null;
        set
        {
            if (value is not null && _cadOutputFwDiffIndexOverrides.Count == 0)
            {
                _cadOutputFwDiffIndexOverrides = CopyOrEmpty(value);
            }
        }
    }

    /// <summary>
    /// Legacy single CAD anchor selection, migrated to the per-IC map once its IC is known.
    /// Null means no legacy anchor is pending.
    /// </summary>
    public int? CadOutputFwDiffIndexAnchorCadPadId { get; set; }

    /// <summary>
    /// Load-only alias for <see cref="CadOutputFwDiffIndexAnchorCadPadId"/>.
    /// Sets the anchor only when it has no value; the getter returns null and is omitted on save.
    /// </summary>
    [JsonPropertyName("dxfVisibleIndexAnchorCadPadId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DxfVisibleIndexAnchorCadPadId
    {
        get => null;
        set
        {
            if (!CadOutputFwDiffIndexAnchorCadPadId.HasValue)
            {
                CadOutputFwDiffIndexAnchorCadPadId = value;
            }
        }
    }

    /// <summary>
    /// Saved anchor CAD pad IDs keyed by zero-based IC index, used for anchor selections and canvas hints.
    /// Null becomes empty, meaning no per-IC anchors are saved.
    /// </summary>
    public Dictionary<int, int> CadOutputFwDiffIndexAnchorCadPadByIc
    {
        get => _cadOutputFwDiffIndexAnchorCadPadByIc;
        set => _cadOutputFwDiffIndexAnchorCadPadByIc = CopyOrEmpty(value);
    }

    /// <summary>
    /// Load-only alias for <see cref="CadOutputFwDiffIndexAnchorCadPadByIc"/>.
    /// A non-null value is copied only while the current map is empty; the getter returns null and is omitted on save.
    /// </summary>
    [JsonPropertyName("dxfVisibleIndexAnchorCadPadByIc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, int>? DxfVisibleIndexAnchorCadPadByIc
    {
        get => null;
        set
        {
            if (value is not null && _cadOutputFwDiffIndexAnchorCadPadByIc.Count == 0)
            {
                _cadOutputFwDiffIndexAnchorCadPadByIc = CopyOrEmpty(value);
            }
        }
    }

    /// <summary>
    /// Unrecognized JSON properties kept for a later save.
    /// Null or empty means no extra properties; assignment copies the dictionary.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData
    {
        get => _extensionData;
        set => _extensionData = CopyOrNull(value);
    }

    private static Dictionary<TKey, TValue> CopyOrEmpty<TKey, TValue>(Dictionary<TKey, TValue>? value)
        where TKey : notnull
        => value is null ? new Dictionary<TKey, TValue>() : new Dictionary<TKey, TValue>(value);

    private static HashSet<T> CopyOrEmpty<T>(HashSet<T>? value)
        => value is null ? new HashSet<T>() : new HashSet<T>(value);

    private static List<T> CopyOrEmpty<T>(List<T>? value)
        => value is null ? new List<T>() : new List<T>(value);

    private static Dictionary<string, JsonElement>? CopyOrNull(Dictionary<string, JsonElement>? value)
        => value is null ? null : new Dictionary<string, JsonElement>(value);
}
