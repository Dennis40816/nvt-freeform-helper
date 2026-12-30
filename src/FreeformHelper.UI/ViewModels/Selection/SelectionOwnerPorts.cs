// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels.Selection;

internal readonly record struct SelectionInteractionPorts(
    Action<string> PropertyChanging,
    Action<string> PropertyChanged,
    Func<RegularGrid?> ReadGrid,
    Func<IReadOnlyCollection<RegularPad>> ReadRegularPads,
    Action<IReadOnlyList<int>, IReadOnlyList<int>> ApplyCanvasSelection,
    Func<bool> CanClearSelection,
    Action ClearSelection,
    Func<string> ReadQuickFocusQuery,
    Action<string> WriteQuickFocusQuery,
    Action NotifyDxfEditActions,
    Action RefreshPreview,
    Action ClearPreview,
    Action<SelectionTimings> LogTimings,
    IReadOnlySet<int> AcceptedCadIds,
    Func<IReadOnlyDictionary<int, CadPad>> ReadReferencePads,
    IReadOnlySet<int> AcceptedRegularIndices);

internal readonly record struct SelectionManualPorts(
    Func<(string Rows, string Cols)> ReadRanges,
    Action<string> SetRows,
    Action<string> SetCols,
    Func<(decimal Width, decimal Height)> ReadSizes,
    Action<decimal> SetWidth,
    Action<decimal> SetHeight,
    Action<string> SetRangeError,
    Action<bool> SetWidthMixed,
    Action<bool> SetHeightMixed,
    Func<IDisposable> SuppressManualSizing,
    Func<IDisposable> SuppressUndo,
    Action UpdateRangeStatus);

internal readonly record struct SelectionInspectorPorts(
    Func<long> NextSelectionRevision,
    Func<bool> HasMultiSelection,
    Action<bool> CancelCad,
    Action<bool> CancelRegular,
    Func<int, PadInspectorSnapshot?> BuildCad,
    Func<int, PadInspectorSnapshot?> BuildRegular,
    Action<int, long> QueueCad,
    Action<int, long> QueueRegular,
    Action<PadInspectorSnapshot?> SetSnapshot);

internal readonly record struct SelectionLocatorPorts(
    Func<IReadOnlyCollection<CadPad>> ReadCadPads,
    Func<IReadOnlyCollection<RegularPad>> ReadRegularPads,
    Func<PadMatchResult> ReadMatch,
    Func<IReadOnlyDictionary<int, int>> ReadCadIcIndexes,
    Func<IReadOnlyDictionary<int, int>> ReadCadOutputDiffIndexes,
    Func<string> ReadQuery,
    Func<string, SelectionLocateParseResult> ParseQuery,
    Action<IReadOnlyCollection<int>, IReadOnlyCollection<int>> ApplySelection,
    Action<double> Focus,
    Action<string> SetStatus);

internal enum SelectionLocateTargetKind
{
    Auto,
    Cad,
    Regular,
    Diff,
}

internal readonly record struct SelectionLocateQuery(SelectionLocateTargetKind TargetKind, int Value, int? IcIndex);

internal readonly record struct SelectionLocateParseResult(bool Success, SelectionLocateQuery Query, string Error);

/// <summary>Keeps the accepted Regular index membership and one-build preservation flag together. UI thread only.</summary>
internal sealed class SelectionState
{
    internal SelectionState(IReadOnlySet<int> regularIndices)
    {
        RegularIndices = regularIndices;
    }

    internal IReadOnlySet<int> RegularIndices { get; }
    internal bool SuppressClearOnRebuild { get; set; }
}
