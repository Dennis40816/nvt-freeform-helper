using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Builds regular-centric notch validation report from the latest generated table.
/// </summary>
public sealed class NotchValidationUseCase
{
    /// <summary>
    /// Groups the table rows by regular pad. Every row is listed as direct. Each leg of a v2.2 row with a CAD pad
    /// is also listed as a flow, unless its target is the null diff value or its ratio is zero. Leg ratios are clamped to -100 through 100.
    /// </summary>
    /// <param name="table">The generated notch table.</param>
    /// <param name="nullDiffValue">The diff index value that means no target.</param>
    /// <returns>
    /// The grouped rows. Direct rows are sorted by row number. Flows are sorted by descending ratio magnitude,
    /// then incoming flows by source regular pad ID and CAD pad ID, and outgoing flows by target diff index.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> is null.</exception>
    public static NotchValidationBucket BuildBucket(
        NotchTable table,
        int nullDiffValue)
    {
        ArgumentNullException.ThrowIfNull(table);

        var indexedRows = table.Rows
            .Select((row, index) => new IndexedNotchRow(index + 1, row))
            .ToList();

        var directRowsByRegularPadId = new Dictionary<int, List<IndexedNotchRow>>();
        var incomingRowsByIcDiff = new Dictionary<(int IcIndex, int DiffIndex), List<NotchValidationFlowRow>>();
        var outgoingRowsByRegularPadId = new Dictionary<int, List<NotchValidationFlowRow>>();

        foreach (var item in indexedRows)
        {
            var row = item.Row;
            AddToBucket(directRowsByRegularPadId, row.RegularPadIndex, item);

            if (row.Version != NotchAlgorithmVersion.V22 || !row.CadPadId.HasValue)
            {
                continue;
            }

            AddFlowRows(item, nullDiffValue, incomingRowsByIcDiff, outgoingRowsByRegularPadId);
        }

        foreach (var rows in directRowsByRegularPadId.Values)
        {
            rows.Sort(static (left, right) => left.RowNumber.CompareTo(right.RowNumber));
        }

        foreach (var rows in incomingRowsByIcDiff.Values)
        {
            rows.Sort(CompareIncomingFlowRows);
        }

        foreach (var rows in outgoingRowsByRegularPadId.Values)
        {
            rows.Sort(CompareOutgoingFlowRows);
        }

        return new NotchValidationBucket(directRowsByRegularPadId, incomingRowsByIcDiff, outgoingRowsByRegularPadId);
    }

    // Records each non-zero leg of one V22 row as a flow from its regular pad into the (IC, target diff) it feeds.
    private static void AddFlowRows(
        IndexedNotchRow item,
        int nullDiffValue,
        Dictionary<(int IcIndex, int DiffIndex), List<NotchValidationFlowRow>> incomingRowsByIcDiff,
        Dictionary<int, List<NotchValidationFlowRow>> outgoingRowsByRegularPadId)
    {
        var row = item.Row;
        var cadId = row.CadPadId!.Value;
        foreach (var leg in DecodeV22Legs(row, nullDiffValue))
        {
            if (leg.RatioPercent == 0)
            {
                continue;
            }

            var flow = new NotchValidationFlowRow(
                SourceRegularPadId: row.RegularPadIndex,
                SourceCadPadId: cadId,
                SourceDiffIndex: row.DiffIndex,
                TargetDiffIndex: leg.TargetDiffIndex,
                TargetIcIndex: row.IcIndex,
                RatioPercent: leg.RatioPercent,
                EffectiveArea: double.NaN,
                SourceRow: item);

            AddToBucket(incomingRowsByIcDiff, (row.IcIndex, leg.TargetDiffIndex), flow);
            AddToBucket(outgoingRowsByRegularPadId, row.RegularPadIndex, flow);
        }
    }

    private static void AddToBucket<TKey, TValue>(Dictionary<TKey, List<TValue>> buckets, TKey key, TValue value)
        where TKey : notnull
    {
        if (!buckets.TryGetValue(key, out var bucket))
        {
            bucket = new List<TValue>();
            buckets[key] = bucket;
        }

        bucket.Add(value);
    }

    private static int CompareIncomingFlowRows(NotchValidationFlowRow left, NotchValidationFlowRow right)
    {
        var cmp = Math.Abs(right.RatioPercent).CompareTo(Math.Abs(left.RatioPercent));
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = left.SourceRegularPadId.CompareTo(right.SourceRegularPadId);
        if (cmp != 0)
        {
            return cmp;
        }

        return left.SourceCadPadId.CompareTo(right.SourceCadPadId);
    }

    private static int CompareOutgoingFlowRows(NotchValidationFlowRow left, NotchValidationFlowRow right)
    {
        var cmp = Math.Abs(right.RatioPercent).CompareTo(Math.Abs(left.RatioPercent));
        if (cmp != 0)
        {
            return cmp;
        }

        return left.TargetDiffIndex.CompareTo(right.TargetDiffIndex);
    }

    private static List<DecodedV22Leg> DecodeV22Legs(NotchTableRow row, int nullDiffValue)
    {
        var node = row.V22Node;
        if (node is null)
        {
            var values = row.Values;
            if (values is null || values.Length < 7)
            {
                return new List<DecodedV22Leg>(0);
            }

            node = NotchV22Node.FromValues(values);
        }

        return BuildLegs(
            node.TargetDiffIndex1,
            node.TargetRatioPercent1,
            node.TargetDiffIndex2,
            node.TargetRatioPercent2,
            nullDiffValue);
    }

    private static List<DecodedV22Leg> BuildLegs(
        int targetDiff1,
        int ratioPercent1,
        int targetDiff2,
        int ratioPercent2,
        int nullDiffValue)
    {
        var result = new List<DecodedV22Leg>(2);
        AppendLeg(targetDiff1, ratioPercent1);
        AppendLeg(targetDiff2, ratioPercent2);
        return result;

        void AppendLeg(int targetDiff, int ratioPercent)
        {
            if (targetDiff == nullDiffValue)
            {
                return;
            }

            result.Add(new DecodedV22Leg(
                TargetDiffIndex: targetDiff,
                RatioPercent: Math.Clamp(ratioPercent, -100, 100)));
        }
    }

    /// <summary>Reads the rows of one regular pad from the grouped table. Incoming flows that start from the same pad are left out.</summary>
    /// <param name="regularPadId">ID of the regular pad to report.</param>
    /// <param name="regularPad">The pad that supplies the IC and diff index for the incoming flows. Pass the pad with <paramref name="regularPadId"/>.</param>
    /// <param name="bucket">The result of <see cref="BuildBucket"/>.</param>
    /// <returns>The report; a group without rows is an empty list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="regularPad"/> or <paramref name="bucket"/> is null.</exception>
    public static NotchValidationReport BuildRegularReportFromBucket(
        int regularPadId,
        RegularPad regularPad,
        NotchValidationBucket bucket)
    {
        ArgumentNullException.ThrowIfNull(regularPad);
        ArgumentNullException.ThrowIfNull(bucket);

        IReadOnlyList<IndexedNotchRow> directRows = bucket.DirectRowsByRegularPadId.TryGetValue(regularPadId, out var directRowsForRegular)
            ? directRowsForRegular
            : Array.Empty<IndexedNotchRow>();

        IReadOnlyList<NotchValidationFlowRow> incomingRows = bucket.IncomingRowsByIcDiff.TryGetValue((regularPad.IcIndex, regularPad.DiffIndex), out var incomingRowsForDiff)
            ? incomingRowsForDiff.Where(row => row.SourceRegularPadId != regularPadId).ToList()
            : new List<NotchValidationFlowRow>();

        IReadOnlyList<NotchValidationFlowRow> outgoingRows = bucket.OutgoingRowsByRegularPadId.TryGetValue(regularPadId, out var outgoingRowsForRegular)
            ? outgoingRowsForRegular
            : Array.Empty<NotchValidationFlowRow>();

        return new NotchValidationReport(
            RegularPadId: regularPadId,
            IcIndex: regularPad.IcIndex,
            DiffIndex: regularPad.DiffIndex,
            DirectRows: directRows,
            IncomingRows: incomingRows,
            OutgoingRows: outgoingRows);
    }

    /// <summary>A notch table row with its position in the table.</summary>
    /// <param name="RowNumber">One-based position of the row in the notch table.</param>
    /// <param name="Row">The table row.</param>
    public sealed record IndexedNotchRow(int RowNumber, NotchTableRow Row);

    private sealed record DecodedV22Leg(int TargetDiffIndex, int RatioPercent);
}

/// <summary>The rows of one notch table, grouped for per-pad validation reports. A key without rows is absent.</summary>
/// <param name="DirectRowsByRegularPadId">Table rows keyed by the regular pad ID stored in the row.</param>
/// <param name="IncomingRowsByIcDiff">Flows keyed by zero-based target IC index and target diff index.</param>
/// <param name="OutgoingRowsByRegularPadId">Flows keyed by source regular pad ID.</param>
public sealed record NotchValidationBucket(
    IReadOnlyDictionary<int, List<NotchValidationUseCase.IndexedNotchRow>> DirectRowsByRegularPadId,
    IReadOnlyDictionary<(int IcIndex, int DiffIndex), List<NotchValidationFlowRow>> IncomingRowsByIcDiff,
    IReadOnlyDictionary<int, List<NotchValidationFlowRow>> OutgoingRowsByRegularPadId);

/// <summary>The validation rows of one regular pad.</summary>
/// <param name="RegularPadId">ID of the reported regular pad.</param>
/// <param name="IcIndex">Zero-based IC index of the pad.</param>
/// <param name="DiffIndex">Zero-based diff index of the pad within its IC.</param>
/// <param name="DirectRows">Table rows stored for this pad.</param>
/// <param name="IncomingRows">Flows from other regular pads into the IC and diff index of this pad.</param>
/// <param name="OutgoingRows">Flows that start from this pad.</param>
public sealed record NotchValidationReport(
    int RegularPadId,
    int IcIndex,
    int DiffIndex,
    IReadOnlyList<NotchValidationUseCase.IndexedNotchRow> DirectRows,
    IReadOnlyList<NotchValidationFlowRow> IncomingRows,
    IReadOnlyList<NotchValidationFlowRow> OutgoingRows);

/// <summary>One target leg of a v2.2 table row.</summary>
/// <param name="SourceRegularPadId">Regular pad ID stored in the source row.</param>
/// <param name="SourceCadPadId">CAD pad ID stored in the source row.</param>
/// <param name="SourceDiffIndex">Diff index of the source row.</param>
/// <param name="TargetDiffIndex">Diff index that the leg feeds.</param>
/// <param name="TargetIcIndex">Zero-based IC index of the target. <see cref="NotchValidationUseCase.BuildBucket"/> uses the IC of the source row.</param>
/// <param name="RatioPercent">Signed leg ratio in percent.</param>
/// <param name="EffectiveArea">Effective area of the leg. <see cref="NotchValidationUseCase.BuildBucket"/> sets NaN because the table row does not carry it.</param>
/// <param name="SourceRow">The table row that holds the leg.</param>
public sealed record NotchValidationFlowRow(
    int SourceRegularPadId,
    int SourceCadPadId,
    int SourceDiffIndex,
    int TargetDiffIndex,
    int TargetIcIndex,
    double RatioPercent,
    double EffectiveArea,
    NotchValidationUseCase.IndexedNotchRow SourceRow);
