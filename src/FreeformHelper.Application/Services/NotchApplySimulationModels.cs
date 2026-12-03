using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>How the projected frames become the Before values of one simulation.</summary>
public enum NotchApplySimulationAggregationMode
{
    /// <summary>Uses only the selected frame.</summary>
    SingleFrame = 0,
    /// <summary>Averages each pad value over all compatible frames. Incompatible frames are ignored.</summary>
    Mean = 1,
}

/// <summary>How the simulation handles active regular pads that share one IC and diff index.</summary>
public enum NotchApplySimulationDuplicateDiffResolutionStrategy
{
    /// <summary>Sums the values of the active regular pads into the shared diff key.</summary>
    MergeSumActiveRegularPads = 0,
}

/// <summary>The inputs of one notch apply simulation.</summary>
/// <param name="Grid">The regular grid whose pads supply the IC and diff index of each value.</param>
/// <param name="ActiveRegularPadIds">The IDs of the regular pads that supply signal. Other pads contribute zero to the Before values.</param>
/// <param name="FrameProjections">The frames projected onto the grid, one entry per frame. Entries may be incompatible.</param>
/// <param name="Table">The notch table to apply. Only rows of the requested version are applied.</param>
/// <param name="Version">The algorithm version to simulate. Only v2.1 and v2.2 are supported.</param>
/// <param name="NullDiffValue">The diff index value that means no target, from 0 to 65535.</param>
/// <param name="AggregationMode">How the frames are combined.</param>
/// <param name="SelectedFrameIndex">The zero-based position in <paramref name="FrameProjections"/> used in single-frame mode. Mean mode ignores it.</param>
/// <param name="ComputationMode">The computation pipeline of the caller. The simulation service does not read it.</param>
public sealed record NotchApplySimulationRequest(
    RegularGrid Grid,
    IReadOnlySet<int> ActiveRegularPadIds,
    IReadOnlyList<DiffFrameGridProjectionResult> FrameProjections,
    NotchTable Table,
    NotchAlgorithmVersion Version,
    int NullDiffValue,
    NotchApplySimulationAggregationMode AggregationMode = NotchApplySimulationAggregationMode.SingleFrame,
    int SelectedFrameIndex = 0,
    NotchComputationMode ComputationMode = NotchComputationMode.CadAllocation);

/// <summary>The simulated signal of one regular pad before and after the notch apply.</summary>
/// <param name="RegularPadId">The stable regular pad ID.</param>
/// <param name="RegularRow">The zero-based regular grid row.</param>
/// <param name="RegularCol">The zero-based regular grid column.</param>
/// <param name="IcIndex">The zero-based IC index of the pad.</param>
/// <param name="DiffIndex">The per-IC diff index of the pad. Pads with the same IC and diff index share one signal.</param>
/// <param name="BeforeValue">The value of the diff key before the apply, in firmware 16-bit integer form. Zero for a pad that is not active.</param>
/// <param name="AfterValue">The value of the diff key after the apply.</param>
public sealed record NotchApplySimulationDiffCell(
    int RegularPadId,
    int RegularRow,
    int RegularCol,
    int IcIndex,
    int DiffIndex,
    double BeforeValue,
    double AfterValue)
{
    /// <summary>The signed change, <see cref="AfterValue"/> minus <see cref="BeforeValue"/>.</summary>
    public double DeltaValue => AfterValue - BeforeValue;
}

/// <summary>The part of one action that goes to one target diff index.</summary>
/// <param name="TargetDiffIndex">The target diff index, in the IC of the action.</param>
/// <param name="RatioPercent">The signed ratio in percent, summed over the rows of the action that name this target.</param>
/// <param name="DeltaValue">The signed signal change computed for the target, in firmware 16-bit integer arithmetic.</param>
public sealed record NotchApplySimulationLeg(
    int TargetDiffIndex,
    int RatioPercent,
    double DeltaValue);

/// <summary>The effect of the table rows that share one IC, anchor diff index, regular pad and CAD pad.</summary>
/// <param name="Version">The algorithm version that was applied.</param>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="AnchorDiffIndex">The diff index that supplies the signal, in that IC.</param>
/// <param name="RegularPadId">The regular pad index carried by the table rows.</param>
/// <param name="CadPadId">The CAD pad ID carried by the table rows, or null if they have none.</param>
/// <param name="SourceRowNumbers">One-based row numbers of the applied rows. For v2.1 they count only the v2.1 rows of the table; for v2.2 they count all rows of the table.</param>
/// <param name="CombinePercent">The combine ratio in percent. For v2.1 it comes from the first row; for v2.2 from the last row that is not a continuation, or the first row when all are continuations.</param>
/// <param name="SourceRetainedPercent">The percent of its signal that the anchor keeps under the rows of this action.</param>
/// <param name="SourceBeforeValue">The anchor value before the apply, in firmware 16-bit integer form.</param>
/// <param name="SourceAfterValue">The anchor value after only the retain change of this action. Other contributions to the anchor are not included.</param>
/// <param name="Legs">The target parts, ordered by descending absolute ratio and then by target diff index. Parts with zero ratio and zero change are left out.</param>
public sealed record NotchApplySimulationAction(
    NotchAlgorithmVersion Version,
    int IcIndex,
    int AnchorDiffIndex,
    int RegularPadId,
    int? CadPadId,
    IReadOnlyList<int> SourceRowNumbers,
    int CombinePercent,
    int SourceRetainedPercent,
    double SourceBeforeValue,
    double SourceAfterValue,
    IReadOnlyList<NotchApplySimulationLeg> Legs)
{
    /// <summary>Returns the signed anchor signal change from this action's retain step, in firmware signal units.</summary>
    /// <returns>The source value after this action minus its value before the action. Negative means signal loss; zero means no change.</returns>
    public double GetSourceDeltaValue() => SourceAfterValue - SourceBeforeValue;
}

/// <summary>One value range of a histogram.</summary>
/// <param name="Index">The zero-based position of the bin.</param>
/// <param name="Label">The range as display text, with at most two decimals.</param>
/// <param name="StartInclusive">The lower bound of the range, in signal units.</param>
/// <param name="EndInclusive">The upper bound of the range. A value on a bound shared with the next bin is counted in the next bin.</param>
/// <param name="Count">The number of cells counted in the range.</param>
public sealed record NotchApplySimulationHistogramBin(
    int Index,
    string Label,
    double StartInclusive,
    double EndInclusive,
    int Count);

/// <summary>The distribution of one cell value over equal-width ranges.</summary>
/// <param name="Title">The display title.</param>
/// <param name="Bins">The bins in ascending order. Empty without values; a single bin when the range has no width.</param>
public sealed record NotchApplySimulationHistogram(
    string Title,
    IReadOnlyList<NotchApplySimulationHistogramBin> Bins);

/// <summary>The histograms of the simulated cells.</summary>
/// <param name="Before">The distribution of Before values. It shares its range with <paramref name="After"/>.</param>
/// <param name="After">The distribution of After values.</param>
/// <param name="Delta">The distribution of signed changes, over a range symmetric around zero.</param>
public sealed record NotchApplySimulationHistogramSet(
    NotchApplySimulationHistogram Before,
    NotchApplySimulationHistogram After,
    NotchApplySimulationHistogram Delta);

/// <summary>The signed change of one regular pad for a heatmap.</summary>
/// <param name="RegularPadId">The stable regular pad ID.</param>
/// <param name="RegularRow">The zero-based regular grid row.</param>
/// <param name="RegularCol">The zero-based regular grid column.</param>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The per-IC diff index.</param>
/// <param name="DeltaValue">The signed signal change, After minus Before.</param>
public sealed record NotchApplySimulationHeatmapCell(
    int RegularPadId,
    int RegularRow,
    int RegularCol,
    int IcIndex,
    int DiffIndex,
    double DeltaValue);

/// <summary>One of the regular pads with the largest absolute change.</summary>
/// <param name="Rank">The one-based rank; one is the largest absolute change.</param>
/// <param name="RegularPadId">The stable regular pad ID.</param>
/// <param name="RegularRow">The zero-based regular grid row.</param>
/// <param name="RegularCol">The zero-based regular grid column.</param>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The per-IC diff index.</param>
/// <param name="BeforeValue">The signal before the apply.</param>
/// <param name="AfterValue">The signal after the apply.</param>
/// <param name="DeltaValue">The signed signal change, After minus Before.</param>
public sealed record NotchApplySimulationHotspot(
    int Rank,
    int RegularPadId,
    int RegularRow,
    int RegularCol,
    int IcIndex,
    int DiffIndex,
    double BeforeValue,
    double AfterValue,
    double DeltaValue);

/// <summary>The signed changes of the grid and the pads that change most.</summary>
/// <param name="GridRows">The regular grid row count; zero in an unsupported result.</param>
/// <param name="GridCols">The regular grid column count; zero in an unsupported result.</param>
/// <param name="MaxAbsDelta">The largest absolute change of any cell, or zero without cells.</param>
/// <param name="Cells">One entry per simulated cell, in regular row then column order.</param>
/// <param name="Hotspots">Up to twelve pads with a nonzero change, by descending absolute change, then IC and diff index.</param>
public sealed record NotchApplySimulationHeatmap(
    int GridRows,
    int GridCols,
    double MaxAbsDelta,
    IReadOnlyList<NotchApplySimulationHeatmapCell> Cells,
    IReadOnlyList<NotchApplySimulationHotspot> Hotspots)
{
    /// <summary>Whether the heatmap has at least one cell.</summary>
    public bool HasCells => Cells.Count > 0;
}

/// <summary>One diff key to which more than one active regular pad supplied a nonzero value.</summary>
/// <param name="IcIndex">The zero-based IC index of the shared key.</param>
/// <param name="DiffIndex">The per-IC diff index of the shared key.</param>
/// <param name="PrimaryRegularPadId">The ID of the first contributing regular pad in grid pad order.</param>
/// <param name="SuppressedRegularPadIds">The IDs of the other contributing regular pads. Their values are part of the merged sum.</param>
/// <param name="Strategy">How the values were combined.</param>
public sealed record NotchApplySimulationDuplicateDiffResolution(
    int IcIndex,
    int DiffIndex,
    int PrimaryRegularPadId,
    IReadOnlyList<int> SuppressedRegularPadIds,
    NotchApplySimulationDuplicateDiffResolutionStrategy Strategy);

/// <summary>How a simulation resolved regular pads that share a diff key.</summary>
/// <param name="DuplicateResolutionStrategy">The strategy used for shared keys.</param>
/// <param name="DuplicateResolutions">The shared keys, ordered by IC and diff index; empty when there are none.</param>
public sealed record NotchApplySimulationDiffIdentityContract(
    NotchApplySimulationDuplicateDiffResolutionStrategy DuplicateResolutionStrategy,
    IReadOnlyList<NotchApplySimulationDuplicateDiffResolution> DuplicateResolutions)
{
    /// <summary>A contract with the sum strategy and no shared keys.</summary>
    public static NotchApplySimulationDiffIdentityContract Empty { get; } = new(
        NotchApplySimulationDuplicateDiffResolutionStrategy.MergeSumActiveRegularPads,
        Array.Empty<NotchApplySimulationDuplicateDiffResolution>());

    /// <summary>The number of shared keys.</summary>
    public int DuplicateResolutionCount => DuplicateResolutions.Count;
    /// <summary>Whether there is at least one shared key.</summary>
    public bool HasDuplicateResolutions => DuplicateResolutions.Count > 0;
}

/// <summary>The outcome of one notch apply simulation.</summary>
/// <param name="IsSupported">Whether the simulation ran. False when no usable frame was selected or the version is not supported.</param>
/// <param name="Diagnostics">Messages produced by the simulation; empty when there are none.</param>
/// <param name="Version">The requested algorithm version.</param>
/// <param name="ContractText">A display label of the applied contract; empty when unsupported.</param>
/// <param name="AggregationMode">The requested frame aggregation mode.</param>
/// <param name="ConsumedFrameCount">The number of frames selected for the simulation.</param>
/// <param name="Cells">One entry per grid pad, in regular row then column order; empty when unsupported.</param>
/// <param name="Actions">The applied notch actions; empty when there are none or the result is unsupported.</param>
/// <param name="DiffIdentityContract">How shared diff keys were resolved.</param>
/// <param name="Histograms">The distributions of the cell values.</param>
/// <param name="Heatmap">The signed changes of the cells.</param>
public sealed record NotchApplySimulationResult(
    bool IsSupported,
    IReadOnlyList<string> Diagnostics,
    NotchAlgorithmVersion Version,
    string ContractText,
    NotchApplySimulationAggregationMode AggregationMode,
    int ConsumedFrameCount,
    IReadOnlyList<NotchApplySimulationDiffCell> Cells,
    IReadOnlyList<NotchApplySimulationAction> Actions,
    NotchApplySimulationDiffIdentityContract DiffIdentityContract,
    NotchApplySimulationHistogramSet Histograms,
    NotchApplySimulationHeatmap Heatmap)
{
    /// <summary>The first diagnostic, or null when there is none.</summary>
    public string? PrimaryDiagnostic => Diagnostics.Count > 0 ? Diagnostics[0] : null;
    /// <summary>The sum of the Before values of all cells. A shared diff key is counted once for each cell that shows it.</summary>
    public double BeforeTotal => Cells.Sum(static cell => cell.BeforeValue);
    /// <summary>The sum of the After values of all cells. A shared diff key is counted once for each cell that shows it.</summary>
    public double AfterTotal => Cells.Sum(static cell => cell.AfterValue);
    /// <summary>The signed change, <see cref="AfterTotal"/> minus <see cref="BeforeTotal"/>.</summary>
    public double DeltaTotal => AfterTotal - BeforeTotal;

    /// <summary>Creates a result that is not supported, with the given diagnostics and no cells, actions, shared keys or histogram bins.</summary>
    public static NotchApplySimulationResult Unsupported(
        NotchAlgorithmVersion version,
        NotchApplySimulationAggregationMode aggregationMode,
        int consumedFrameCount,
        params string[] diagnostics)
    {
        return new NotchApplySimulationResult(
            IsSupported: false,
            Diagnostics: diagnostics,
            Version: version,
            ContractText: string.Empty,
            AggregationMode: aggregationMode,
            ConsumedFrameCount: consumedFrameCount,
            Cells: Array.Empty<NotchApplySimulationDiffCell>(),
            Actions: Array.Empty<NotchApplySimulationAction>(),
            DiffIdentityContract: NotchApplySimulationDiffIdentityContract.Empty,
            Histograms: new NotchApplySimulationHistogramSet(
                new NotchApplySimulationHistogram("Before", Array.Empty<NotchApplySimulationHistogramBin>()),
                new NotchApplySimulationHistogram("After", Array.Empty<NotchApplySimulationHistogramBin>()),
                new NotchApplySimulationHistogram("Delta", Array.Empty<NotchApplySimulationHistogramBin>())),
            Heatmap: new NotchApplySimulationHeatmap(
                GridRows: 0,
                GridCols: 0,
                MaxAbsDelta: 0d,
                Cells: Array.Empty<NotchApplySimulationHeatmapCell>(),
                Hotspots: Array.Empty<NotchApplySimulationHotspot>()));
    }
}

/// <summary>Display texts for one effect of an action on a pad.</summary>
/// <param name="RoleText">The role of the pad in the action, as the anchor that keeps signal or as a target that receives it.</param>
/// <param name="SummaryText">The anchor diff index with the retained or received percent.</param>
/// <param name="DetailText">Context text that names the CAD pad and either the combine total or the anchor regular pad.</param>
/// <param name="DeltaText">The signed signal change, with at most three decimals.</param>
/// <param name="SourceRowsText">The source row numbers of the action, or a dash when there are none.</param>
public sealed record NotchApplySimulationImpactItemViewModel(
    string RoleText,
    string SummaryText,
    string DetailText,
    string DeltaText,
    string SourceRowsText);
