using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Maps validation report rows into a single trace model shared by UI and runtime CLI.
/// </summary>
public sealed class NotchValidationTraceService
{
    /// <summary>
    /// Builds trace rows from one regular pad report. Each list keeps the report order. The combined list holds direct,
    /// then incoming, then outgoing rows, each group sorted by IC, source diff and target diff index.
    /// </summary>
    /// <param name="report">The report of one regular pad.</param>
    /// <param name="regularPads">Pads used to find the target regular pad of a flow by IC and diff index. If several share a key, the lowest ID is used.</param>
    /// <param name="nullDiffValue">The diff index value that means no target. It marks the unused v2.2 legs.</param>
    /// <returns>The trace rows of the report; an empty report gives empty lists.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="report"/> or <paramref name="regularPads"/> is null.</exception>
    public static NotchValidationTraceSnapshot BuildTrace(
        NotchValidationReport report,
        IReadOnlyCollection<RegularPad> regularPads,
        int nullDiffValue)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(regularPads);

        var regularByIcDiff = regularPads
            .GroupBy(static pad => (pad.IcIndex, pad.DiffIndex))
            .ToDictionary(
                static group => group.Key,
                static group => group.OrderBy(pad => pad.RegularPadId).First().RegularPadId);

        var directRows = report.DirectRows
            .Select(row => BuildDirectRow(row, nullDiffValue))
            .ToList();
        var incomingRows = report.IncomingRows
            .Select(flow => BuildFlowRow(flow, regularByIcDiff, nullDiffValue, isIncoming: true))
            .ToList();
        var outgoingRows = report.OutgoingRows
            .Select(flow => BuildFlowRow(flow, regularByIcDiff, nullDiffValue, isIncoming: false))
            .ToList();

        var allRows = directRows
            .Concat(incomingRows)
            .Concat(outgoingRows)
            .OrderBy(static row => row.IsDirect ? 0 : row.IsIncoming ? 1 : 2)
            .ThenBy(static row => row.IcIndex)
            .ThenBy(static row => row.SourceDiffIndex)
            .ThenBy(static row => row.TargetDiffIndex)
            .ToList();

        return new NotchValidationTraceSnapshot(
            AllRows: allRows,
            DirectRows: directRows,
            IncomingRows: incomingRows,
            OutgoingRows: outgoingRows);
    }

    private static NotchValidationTraceRow BuildDirectRow(
        NotchValidationUseCase.IndexedNotchRow indexedRow,
        int nullDiffValue)
    {
        var row = indexedRow.Row;
        var payload = BuildRowPayload(row, nullDiffValue);
        var sourceText = $"IC{row.IcIndex + 1}/diff{row.DiffIndex}";
        return new NotchValidationTraceRow(
            KindText: "DIRECT",
            RowNumber: indexedRow.RowNumber,
            Version: row.Version,
            IcIndex: row.IcIndex,
            SourceDiffIndex: row.DiffIndex,
            TargetDiffIndex: row.DiffIndex,
            SourceRegularPadId: row.RegularPadIndex,
            TargetRegularPadId: row.RegularPadIndex,
            CadPadId: row.CadPadId ?? -1,
            RatioPercent: null,
            EffectiveArea: null,
            SourceText: sourceText,
            TargetText: sourceText,
            NoteText: $"REG {row.RegularPadIndex}, CAD {(row.CadPadId ?? 0)}",
            ValuesText: payload.ValuesText,
            CommentText: payload.CommentText,
            Values: payload.Values,
            V22: payload.V22,
            IsDirect: true,
            IsIncoming: false,
            IsOutgoing: false);
    }

    private static NotchValidationTraceRow BuildFlowRow(
        NotchValidationFlowRow flow,
        IReadOnlyDictionary<(int IcIndex, int DiffIndex), int> regularByIcDiff,
        int nullDiffValue,
        bool isIncoming)
    {
        var sourceRow = flow.SourceRow.Row;
        var payload = BuildRowPayload(sourceRow, nullDiffValue);
        var targetRegularPadId = ResolveTargetRegularPadId(regularByIcDiff, flow.TargetIcIndex, flow.TargetDiffIndex);

        return new NotchValidationTraceRow(
            KindText: isIncoming ? "IN" : "OUT",
            RowNumber: flow.SourceRow.RowNumber,
            Version: sourceRow.Version,
            IcIndex: flow.TargetIcIndex,
            SourceDiffIndex: flow.SourceDiffIndex,
            TargetDiffIndex: flow.TargetDiffIndex,
            SourceRegularPadId: flow.SourceRegularPadId,
            TargetRegularPadId: targetRegularPadId,
            CadPadId: flow.SourceCadPadId,
            RatioPercent: flow.RatioPercent,
            EffectiveArea: double.IsFinite(flow.EffectiveArea) ? flow.EffectiveArea : null,
            SourceText: $"IC{sourceRow.IcIndex + 1}/diff{flow.SourceDiffIndex}",
            TargetText: $"IC{flow.TargetIcIndex + 1}/diff{flow.TargetDiffIndex}",
            NoteText: $"REG {flow.SourceRegularPadId} -> diff {flow.TargetDiffIndex}",
            ValuesText: payload.ValuesText,
            CommentText: payload.CommentText,
            Values: payload.Values,
            V22: payload.V22,
            IsDirect: false,
            IsIncoming: isIncoming,
            IsOutgoing: !isIncoming);
    }

    private static NotchValidationRowPayload BuildRowPayload(NotchTableRow row, int nullDiffValue)
    {
        var values = row.Values?.ToArray() ?? Array.Empty<int>();
        var valuesText = values.Length == 0
            ? "-"
            : string.Join(", ", values);
        var commentText = string.IsNullOrWhiteSpace(row.Comment)
            ? "-"
            : row.Comment.Trim();
        var v22 = BuildV22Payload(row, values, nullDiffValue);
        return new NotchValidationRowPayload(
            Values: values,
            ValuesText: valuesText,
            CommentText: commentText,
            V22: v22);
    }

    private static NotchValidationTraceV22Node? BuildV22Payload(
        NotchTableRow row,
        int[] values,
        int nullDiffValue)
    {
        NotchV22Node? node = row.V22Node;
        var source = "typed";
        if (node is null)
        {
            if (row.Version != NotchAlgorithmVersion.V22 || values.Length < 7)
            {
                return null;
            }

            node = NotchV22Node.FromValues(values);
            source = "legacy-values";
        }

        return new NotchValidationTraceV22Node(
            Source: source,
            AnchorDiffIndex: node.AnchorDiffIndex,
            CombinePercent: node.CombinePercent,
            TargetDiffIndex1: node.TargetDiffIndex1,
            TargetRatioPercent1: node.TargetRatioPercent1,
            TargetDiffIndex2: node.TargetDiffIndex2,
            TargetRatioPercent2: node.TargetRatioPercent2,
            Flags: node.Flags,
            Legs: new[]
            {
                new NotchValidationTraceV22Leg(
                    Slot: 1,
                    TargetDiffIndex: node.TargetDiffIndex1,
                    RatioPercent: node.TargetRatioPercent1,
                    IsNone: node.TargetDiffIndex1 == nullDiffValue),
                new NotchValidationTraceV22Leg(
                    Slot: 2,
                    TargetDiffIndex: node.TargetDiffIndex2,
                    RatioPercent: node.TargetRatioPercent2,
                    IsNone: node.TargetDiffIndex2 == nullDiffValue),
            });
    }

    private static int ResolveTargetRegularPadId(
        IReadOnlyDictionary<(int IcIndex, int DiffIndex), int> regularByIcDiff,
        int icIndex,
        int diffIndex)
    {
        return regularByIcDiff.TryGetValue((icIndex, diffIndex), out var regularPadId)
            ? regularPadId
            : -1;
    }

    private sealed record NotchValidationRowPayload(
        IReadOnlyList<int> Values,
        string ValuesText,
        string CommentText,
        NotchValidationTraceV22Node? V22);
}

/// <summary>The trace rows of one regular pad report, combined and by direction.</summary>
/// <param name="AllRows">Direct, incoming and outgoing rows together, in that group order. One table row can appear more than once.</param>
/// <param name="DirectRows">Table rows of the regular pad itself.</param>
/// <param name="IncomingRows">Legs of other regular pads that feed the IC and diff index of this pad.</param>
/// <param name="OutgoingRows">Legs that start from this regular pad.</param>
public sealed record NotchValidationTraceSnapshot(
    IReadOnlyList<NotchValidationTraceRow> AllRows,
    IReadOnlyList<NotchValidationTraceRow> DirectRows,
    IReadOnlyList<NotchValidationTraceRow> IncomingRows,
    IReadOnlyList<NotchValidationTraceRow> OutgoingRows);

/// <summary>One line of a validation trace: a table row, or one leg of a v2.2 table row.</summary>
/// <param name="KindText"><c>DIRECT</c>, <c>IN</c> or <c>OUT</c>.</param>
/// <param name="RowNumber">One-based position of the table row in the notch table.</param>
/// <param name="Version">Algorithm version of the table row.</param>
/// <param name="IcIndex">Zero-based IC index: of the table row for a direct line, of the target for a flow line.</param>
/// <param name="SourceDiffIndex">Zero-based diff index, within its IC, of the source.</param>
/// <param name="TargetDiffIndex">Diff index of the leg target. A direct line repeats the source diff index.</param>
/// <param name="SourceRegularPadId">Regular pad ID stored in the table row.</param>
/// <param name="TargetRegularPadId">Regular pad ID of the target. A direct line repeats the source ID. A flow line holds -1 when no supplied pad has the target IC and diff index.</param>
/// <param name="CadPadId">CAD pad ID of the table row, or -1 when a direct line has none.</param>
/// <param name="RatioPercent">Signed leg ratio in percent; null for a direct line.</param>
/// <param name="EffectiveArea">Effective area of the flow; null for a direct line or when the area is not a finite number.</param>
/// <param name="SourceText">Display label of the source, with a one-based IC number and the diff index.</param>
/// <param name="TargetText">Display label of the target, in the same form as <paramref name="SourceText"/>.</param>
/// <param name="NoteText">Short display note. A direct line shows CAD 0 when the table row has no CAD pad.</param>
/// <param name="ValuesText">The table row values joined with commas, or <c>-</c> when there are none.</param>
/// <param name="CommentText">The trimmed table row comment, or <c>-</c> when it is blank.</param>
/// <param name="Values">A copy of the integer values of the table row. Their meaning depends on <paramref name="Version"/>.</param>
/// <param name="V22">The decoded v2.2 payload; null when the row has no typed payload and is not a v2.2 row with at least seven values.</param>
/// <param name="IsDirect">True for a direct line.</param>
/// <param name="IsIncoming">True for an incoming flow line.</param>
/// <param name="IsOutgoing">True for an outgoing flow line.</param>
public sealed record NotchValidationTraceRow(
    string KindText,
    int RowNumber,
    NotchAlgorithmVersion Version,
    int IcIndex,
    int SourceDiffIndex,
    int TargetDiffIndex,
    int SourceRegularPadId,
    int TargetRegularPadId,
    int CadPadId,
    double? RatioPercent,
    double? EffectiveArea,
    string SourceText,
    string TargetText,
    string NoteText,
    string ValuesText,
    string CommentText,
    IReadOnlyList<int> Values,
    NotchValidationTraceV22Node? V22,
    bool IsDirect,
    bool IsIncoming,
    bool IsOutgoing);

/// <summary>The v2.2 payload of a table row, as shown in a validation trace. Values are not clamped.</summary>
/// <param name="Source"><c>typed</c> when the row carries a typed payload, or <c>legacy-values</c> when it is decoded from the integer values.</param>
/// <param name="AnchorDiffIndex">Anchor diff index stored in the payload.</param>
/// <param name="CombinePercent">Combine value stored in the payload, in percent.</param>
/// <param name="TargetDiffIndex1">Target diff index of the first leg, or the null diff value when unused.</param>
/// <param name="TargetRatioPercent1">Signed ratio of the first leg in percent.</param>
/// <param name="TargetDiffIndex2">Target diff index of the second leg, or the null diff value when unused.</param>
/// <param name="TargetRatioPercent2">Signed ratio of the second leg in percent.</param>
/// <param name="Flags">Flag bits stored in the payload. The table generator sets bit value 1 on continuation rows.</param>
/// <param name="Legs">The two legs in slot order, including unused ones.</param>
public sealed record NotchValidationTraceV22Node(
    string Source,
    int AnchorDiffIndex,
    int CombinePercent,
    int TargetDiffIndex1,
    int TargetRatioPercent1,
    int TargetDiffIndex2,
    int TargetRatioPercent2,
    int Flags,
    IReadOnlyList<NotchValidationTraceV22Leg> Legs);

/// <summary>One of the two target legs of a v2.2 payload.</summary>
/// <param name="Slot">One-based leg position, 1 or 2.</param>
/// <param name="TargetDiffIndex">Target diff index stored in the slot.</param>
/// <param name="RatioPercent">Signed leg ratio in percent, as stored.</param>
/// <param name="IsNone">True when the target diff index equals the null diff value, so the slot is unused.</param>
public sealed record NotchValidationTraceV22Leg(
    int Slot,
    int TargetDiffIndex,
    int RatioPercent,
    bool IsNone);
