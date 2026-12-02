using System.Text;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public static class CadBestMatchSeedService
{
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
    public int? RegularPadIndex
    {
        get => _regularId?.Value;
        init => _regularId = value is { } id ? new RegularPadId(id) : null;
    }

    public int? IcIndex
    {
        get => _ic?.Value;
        init => _ic = value is { } ic ? new IcIndex(ic) : null;
    }

    public int? BestMatchFwDiffIndex
    {
        get => _diff?.Value;
        init => _diff = value is { } diff ? new DiffIndex(diff) : null;
    }

    public double? RegularCoverage { get; init; } = RegularCoverage;

    public double? CadCoverage { get; init; } = CadCoverage;

    [System.Text.Json.Serialization.JsonIgnore]
    public RegularPadId? RegularIdentity => _regularId;

    [System.Text.Json.Serialization.JsonIgnore]
    public IcIndex? IcIdentity => _ic;

    [System.Text.Json.Serialization.JsonIgnore]
    public DiffIndex? DiffIdentity => _diff;

    public static readonly CadBestMatchSeed Empty = new(
        RegularPadIndex: null,
        IcIndex: null,
        BestMatchFwDiffIndex: null,
        RegularCoverage: null,
        CadCoverage: null);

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

    public override string ToString()
    {
        var builder = new StringBuilder("CadBestMatchSeed { ");
        PrintMembers(builder);
        return builder.Append(" }").ToString();
    }
}
