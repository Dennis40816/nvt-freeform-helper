using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Generates a <see cref="NotchTable"/> by applying version-specific notch algorithms
/// to freeform pads.
/// </summary>
public sealed partial class NotchTableGenerator
{
    private const int V22ContinuationFlag = 1;

    private const int CadAllocationMemoMaxEntries = 8192;

    private readonly Dictionary<int, CadAllocationMemoEntry> _cadAllocationMemoByCadId = new();
    private RegularGrid? _cadAllocationMemoGrid;

    /// <summary>
    /// Holds the output-neutral CadAllocation resolution owned by this generator.
    /// Its candidate representation is intentionally opaque so callers can only
    /// reuse it through <see cref="ProjectCadAllocationResolvedBatch"/>.
    /// </summary>
    public abstract class CadAllocationResolvedBatch
    {
        private protected CadAllocationResolvedBatch(CadAllocationSparseResult? selectedSparseResult)
        {
            SelectedSparseResult = selectedSparseResult;
        }

        /// <summary>
        /// The resolved v2.2 result for the CAD pad and anchor named by the sparse result request of the batch. Null when
        /// there was no request or no candidate matched it.
        /// </summary>
        public CadAllocationSparseResult? SelectedSparseResult { get; }
    }

    /// <summary>Asks a batch resolution to keep the full v2.2 result of one CAD pad and anchor.</summary>
    /// <param name="CadPadId">The ID of the CAD pad.</param>
    /// <param name="AnchorIcIndex">The zero-based IC index of the anchor.</param>
    /// <param name="AnchorDiffIndex">
    /// The source diff index within that IC: the output FW diff index of the CAD pad when mapped, otherwise the diff
    /// index of the anchor regular pad.
    /// </param>
    /// <param name="ReusableResult">
    /// An earlier result to use instead of computing it again, or null. Resolution fails when its identity does not
    /// match the current computation inputs.
    /// </param>
    public sealed record CadAllocationSparseResultRequest(
        int CadPadId, int AnchorIcIndex, int AnchorDiffIndex,
        NotchV22ResolvedResult? ReusableResult = null);

    /// <summary>The v2.2 result kept for a sparse result request.</summary>
    /// <param name="CadPadId">The ID of the CAD pad.</param>
    /// <param name="AnchorIcIndex">The zero-based IC index of the anchor.</param>
    /// <param name="AnchorDiffIndex">The source diff index within that IC.</param>
    /// <param name="ResolvedResult">The resolved result, either computed or reused from the request.</param>
    public sealed record CadAllocationSparseResult(
        int CadPadId, int AnchorIcIndex, int AnchorDiffIndex,
        NotchV22ResolvedResult ResolvedResult);

    /// <summary>
    /// Generates a <see cref="NotchTable"/> based on the provided CAD data, regular grid, and project settings.
    /// </summary>
    /// <param name="cad">The set of CAD pads.</param>
    /// <param name="grid">The regular grid with pad matching information.</param>
    /// <param name="settings">The project settings, including which notch algorithm versions are enabled.</param>
    /// <param name="progress">Optional receiver of generation progress updates.</param>
    /// <param name="activeRegularPadIds">Optional IDs of the active regular pads; <c>null</c> leaves the regular pads unfiltered.</param>
    /// <param name="cadOutputFwDiffIndexByCadId">Optional map from CAD pad ID to its output FW diff index.</param>
    /// <param name="explanationCollector">Optional fresh collector for CadAllocation V22 row evidence.</param>
    /// <returns>A new <see cref="NotchTable"/> containing the generated rows.</returns>
    public NotchTable Generate(
        CadPadSet cad,
        RegularGrid grid,
        ProjectSettings settings,
        IProgress<NotchGenerationProgress>? progress = null,
        IReadOnlySet<int>? activeRegularPadIds = null,
        IReadOnlyDictionary<int, int>? cadOutputFwDiffIndexByCadId = null,
        NotchV22ExplanationCollector? explanationCollector = null)
    {
        settings.ValidateOrThrow();
        var enabled = settings.Notch.EnabledVersions;
        if (explanationCollector is not null &&
            !enabled.Contains(NotchAlgorithmVersion.V22))
        {
            throw new ArgumentException("Row explanations require CadAllocation with V22 enabled.", nameof(explanationCollector));
        }
        if (enabled.Count == 0)
        {
            progress?.Report(new NotchGenerationProgress(0, 0, 0, null, null));
            // If no notch versions are enabled, return an empty table.
            return new NotchTable(Array.Empty<NotchTableRow>());
        }

        return GenerateCadAllocationResolvedBatchCore(
            cad, grid, settings, progress, activeRegularPadIds,
            cadOutputFwDiffIndexByCadId, explanationCollector).Table;
    }

    /// <summary>
    /// Evaluates whether a single CAD pad is expected to generate notch row(s)
    /// under current settings, without building the full table.
    /// </summary>
    public NotchCadRowEligibility EvaluateCadRowEligibility(
        CadPad cadPad,
        RegularGrid grid,
        ProjectSettings settings)
    {
        ArgumentNullException.ThrowIfNull(cadPad);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(settings);
        settings.ValidateOrThrow();
        var enabled = settings.Notch.EnabledVersions
            .OrderBy(v => (int)v)
            .ToList();
        if (enabled.Count == 0)
        {
            return CreateEmptyCadRowEligibility(cadPad.Id, "No notch version enabled.");
        }

        return EvaluateCadAllocationEligibility(cadPad, grid, settings, enabled);
    }

}
