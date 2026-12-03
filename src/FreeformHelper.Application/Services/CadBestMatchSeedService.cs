using System.Text;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Selects the first eligible overlap link for each CAD pad.</summary>
public static class CadBestMatchSeedService
{
    /// <summary>Returns one seed per CAD ID, using link order and matching ICs. A null active set allows every regular pad; an empty set allows none.</summary>
    public static Dictionary<int, CadBestMatchSeed> BuildSeedDetailsByCadId(
        IReadOnlyList<CadPad> orderedCadPads,
        IReadOnlyDictionary<int, IReadOnlyList<PadMatchLink>> cadToRegular,
        IReadOnlyDictionary<int, RegularPad> regularPadById,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlySet<int>? activeRegularPadIds = null)
    {
        ArgumentNullException.ThrowIfNull(orderedCadPads);
        ArgumentNullException.ThrowIfNull(cadToRegular);
        ArgumentNullException.ThrowIfNull(regularPadById);
        ArgumentNullException.ThrowIfNull(cadIcIndexByCadId);

        var seedByCadId = new Dictionary<int, CadBestMatchSeed>(orderedCadPads.Count);
        for (var i = 0; i < orderedCadPads.Count; i++)
        {
            var cadPad = orderedCadPads[i];
            seedByCadId[cadPad.Id] = ResolveBestMatchSeed(
                cadPad,
                cadToRegular,
                regularPadById,
                cadIcIndexByCadId,
                activeRegularPadIds);
        }

        return seedByCadId;
    }

    /// <summary>Projects each selected seed to a zero-based per-IC firmware diff index, or null when no link qualifies. A null active set allows every regular pad.</summary>
    public static Dictionary<int, int?> BuildSeedByCadId(
        IReadOnlyList<CadPad> orderedCadPads,
        IReadOnlyDictionary<int, IReadOnlyList<PadMatchLink>> cadToRegular,
        IReadOnlyDictionary<int, RegularPad> regularPadById,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlySet<int>? activeRegularPadIds = null)
    {
        return ProjectDiffByCadId(BuildSeedDetailsByCadId(
            orderedCadPads, cadToRegular, regularPadById, cadIcIndexByCadId, activeRegularPadIds));
    }

    /// <summary>Returns selected diff indices and regular coverage fractions by CAD ID. A missing grid or empty link map yields null indices and no coverage entries.</summary>
    public static Dictionary<int, int?> BuildCadStrictMatchDiffById(
        IReadOnlyList<CadPad> orderedCadPads,
        RegularGrid? grid,
        IReadOnlyDictionary<int, IReadOnlyList<PadMatchLink>> cadToRegular,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlySet<int>? activeRegularPadIds,
        out Dictionary<int, double> seedRegularCoverageByCadId)
    {
        seedRegularCoverageByCadId = new Dictionary<int, double>();
        if (grid is null || cadToRegular.Count == 0)
        {
            return orderedCadPads.ToDictionary(static pad => pad.Id, static _ => (int?)null);
        }

        var seeds = BuildSeedDetailsByCadId(orderedCadPads, cadToRegular,
            grid.Pads.ToDictionary(static pad => pad.RegularPadId), cadIcIndexByCadId, activeRegularPadIds);
        seedRegularCoverageByCadId = seeds.ToDictionary(static pair => pair.Key,
            static pair => pair.Value.RegularCoverage ?? 0);
        return ProjectDiffByCadId(seeds);
    }

    private static Dictionary<int, int?> ProjectDiffByCadId(Dictionary<int, CadBestMatchSeed> seeds) =>
        seeds.ToDictionary(static pair => pair.Key, static pair => pair.Value.BestMatchFwDiffIndex);

    internal static CadBestMatchSeed ResolveBestMatchSeed(
        CadPad cadPad,
        IReadOnlyDictionary<int, IReadOnlyList<PadMatchLink>> cadToRegular,
        IReadOnlyDictionary<int, RegularPad> regularPadById,
        IReadOnlyDictionary<int, int> cadIcIndexByCadId,
        IReadOnlySet<int>? activeRegularPadIds)
    {
        var cadId = new CadPadId(cadPad.Id);
        if (!cadToRegular.TryGetValue(cadId.Value, out var links) || links.Count == 0)
        {
            return CadBestMatchSeed.Empty;
        }

        var hasCadIc = cadIcIndexByCadId.TryGetValue(cadId.Value, out var legacyIcIndex);
        var cadIcIndex = new IcIndex(legacyIcIndex);
        foreach (var link in links)
        {
            var regularId = link.RegularIdentity;
            if (activeRegularPadIds is not null && !activeRegularPadIds.Contains(regularId.Value))
            {
                continue;
            }

            if (!regularPadById.TryGetValue(regularId.Value, out var regularPad))
            {
                continue;
            }

            if (hasCadIc && new IcIndex(regularPad.IcIndex) != cadIcIndex)
            {
                continue;
            }

            return new CadBestMatchSeed(
                regularPad.RegularPadId,
                regularPad.IcIndex,
                regularPad.DiffIndex,
                link.RegularCoverage,
                link.CadCoverage);
        }

        return CadBestMatchSeed.Empty;
    }
}

/// <summary>The selected regular overlap, or missing values when no eligible link exists.</summary>
public sealed record CadBestMatchSeed(
    int? RegularPadIndex,
    int? IcIndex,
    int? BestMatchFwDiffIndex,
    double? RegularCoverage,
    double? CadCoverage)
{
    private RegularPadId? _regularId = RegularPadIndex is { } regularId ? new RegularPadId(regularId) : null;
    private IcIndex? _ic = IcIndex is { } ic ? new IcIndex(ic) : null;
    private DiffIndex? _diff = BestMatchFwDiffIndex is { } diff ? new DiffIndex(diff) : null;

    // All positional properties are declared here, in parameter order, so the JSON order stays unchanged.
    /// <summary>The stable regular pad ID, or null when no match was selected.</summary>
    public int? RegularPadIndex
    {
        get => _regularId?.Value;
        init => _regularId = value is { } id ? new RegularPadId(id) : null;
    }

    /// <summary>The zero-based IC index of the selected pad, or null when absent.</summary>
    public int? IcIndex
    {
        get => _ic?.Value;
        init => _ic = value is { } ic ? new IcIndex(ic) : null;
    }

    /// <summary>The zero-based firmware diff index within the selected IC, or null when absent.</summary>
    public int? BestMatchFwDiffIndex
    {
        get => _diff?.Value;
        init => _diff = value is { } diff ? new DiffIndex(diff) : null;
    }

    /// <summary>Overlap area divided by regular pad area, or null when no match was selected.</summary>
    public double? RegularCoverage { get; init; } = RegularCoverage;

    /// <summary>Overlap area divided by CAD pad area, or null when no match was selected.</summary>
    public double? CadCoverage { get; init; } = CadCoverage;

    /// <summary>The typed regular pad ID, or null when absent.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public RegularPadId? RegularIdentity => _regularId;

    /// <summary>The typed zero-based IC index, or null when absent.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IcIndex? IcIdentity => _ic;

    /// <summary>The typed zero-based per-IC diff index, or null when absent.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DiffIndex? DiffIdentity => _diff;

    /// <summary>A seed with no selected pad, IC, diff index or coverage.</summary>
    public static readonly CadBestMatchSeed Empty = new(
        RegularPadIndex: null,
        IcIndex: null,
        BestMatchFwDiffIndex: null,
        RegularCoverage: null,
        CadCoverage: null);

    /// <summary>Whether both a regular pad ID and a diff index are present.</summary>
    public bool HasMatch => RegularIdentity.HasValue && DiffIdentity.HasValue;

    // Typed projections must not add fields to the legacy record diagnostic text.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("RegularPadIndex = ").Append(RegularPadIndex);
        builder.Append(", IcIndex = ").Append(IcIndex);
        builder.Append(", BestMatchFwDiffIndex = ").Append(BestMatchFwDiffIndex);
        builder.Append(", RegularCoverage = ").Append(RegularCoverage);
        builder.Append(", CadCoverage = ").Append(CadCoverage);
        builder.Append(", HasMatch = ").Append(HasMatch);
        return true;
    }

    /// <inheritdoc />
    public override string ToString()
    {
        var builder = new StringBuilder("CadBestMatchSeed { ");
        PrintMembers(builder);
        return builder.Append(" }").ToString();
    }
}
