// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Notch;

namespace FreeformHelper.UI.Interaction;

internal sealed record NotchValidationTraceInput(
    int RegularPadId,
    int IcIndex,
    int DiffIndex,
    int DirectRowCount,
    int IncomingRowCount,
    int OutgoingRowCount,
    IReadOnlyList<INotchValidationTraceRow> AllRows,
    IReadOnlyList<INotchValidationTraceRow> DirectRows,
    IReadOnlyList<INotchValidationTraceRow> IncomingRows,
    IReadOnlyList<INotchValidationTraceRow> OutgoingRows);

/// <summary>Exposes resolved trace presentation data without the table payload or its decoder.</summary>
internal interface INotchValidationTraceRow
{
    /// <summary>Gets the trace group label.</summary>
    string KindText { get; }
    /// <summary>Gets the table row number.</summary>
    int RowNumber { get; }
    /// <summary>Gets the algorithm version.</summary>
    NotchAlgorithmVersion Version { get; }
    /// <summary>Gets the zero-based IC index.</summary>
    int IcIndex { get; }
    /// <summary>Gets the source diff index.</summary>
    int SourceDiffIndex { get; }
    /// <summary>Gets the target diff index.</summary>
    int TargetDiffIndex { get; }
    /// <summary>Gets the source REG id.</summary>
    int SourceRegularPadId { get; }
    /// <summary>Gets the target REG id.</summary>
    int TargetRegularPadId { get; }
    /// <summary>Gets the source CAD id.</summary>
    int CadPadId { get; }
    /// <summary>Gets the resolved ratio percentage, if present.</summary>
    double? RatioPercent { get; }
    /// <summary>Gets the resolved effective area, if present.</summary>
    double? EffectiveArea { get; }
    /// <summary>Gets the source label.</summary>
    string SourceText { get; }
    /// <summary>Gets the target label.</summary>
    string TargetText { get; }
    /// <summary>Gets the trace note.</summary>
    string NoteText { get; }
    /// <summary>Gets the already formatted row values.</summary>
    string ValuesText { get; }
    /// <summary>Gets the row comment.</summary>
    string CommentText { get; }
    /// <summary>Gets whether the row is direct.</summary>
    bool IsDirect { get; }
    /// <summary>Gets whether the row is incoming.</summary>
    bool IsIncoming { get; }
    /// <summary>Gets whether the row is outgoing.</summary>
    bool IsOutgoing { get; }
}
