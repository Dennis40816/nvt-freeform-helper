// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class NotchWorkspaceViewModel
{
    internal void UseSelectedRegularForNotchValidation()
    {
        var selectedRegularPadId = _validationOperations.ReadSelectedRegularPadId();
        if (!selectedRegularPadId.HasValue)
        {
            NotchValidationSummaryText = "Validation: select one REG first.";
            _validationOperations.SetStatus("Validation: no Regular selected.");
            return;
        }

        NotchValidationRegularPadId = selectedRegularPadId.Value;
        AnalyzeNotchValidation();
    }

    internal void AnalyzeNotchValidation()
    {
        var regularPadId = Math.Clamp((int)Math.Round(NotchValidationRegularPadId), 0, int.MaxValue);
        if (!_validationOperations.TryBuildTrace(
                regularPadId,
                out var trace,
                out var failureMessage))
        {
            ClearNotchValidationCollections();
            NotchValidationSummaryText = failureMessage;
            _validationOperations.SetStatus(failureMessage);
            return;
        }

        var mergedItems = trace.AllRows.Select(ToDisplayItem).ToList();
        var directItems = trace.DirectRows.Select(ToDisplayItem).ToList();
        var incomingItems = trace.IncomingRows.Select(ToDisplayItem).ToList();
        var outgoingItems = trace.OutgoingRows.Select(ToDisplayItem).ToList();

        NotchValidationItems = new ObservableCollection<NotchValidationDisplayItem>(mergedItems);
        ReplaceNotchValidationGroupItems(
            new ObservableCollection<NotchValidationDisplayItem>(directItems),
            new ObservableCollection<NotchValidationDisplayItem>(incomingItems),
            new ObservableCollection<NotchValidationDisplayItem>(outgoingItems));

        NotchValidationSummaryText =
            $"REG {trace.RegularPadId} | IC{trace.IcIndex + 1}/diff{trace.DiffIndex} | rows={mergedItems.Count} (direct={directItems.Count}, in={incomingItems.Count}, out={outgoingItems.Count})";

        _validationOperations.SetStatus($"Validation updated: REG {trace.RegularPadId}, rows={trace.DirectRowCount}, in={trace.IncomingRowCount}, out={trace.OutgoingRowCount}.");
    }

    internal void ClearNotchValidation()
    {
        NotchValidationSummaryText = NotchValidationDisplayState.HintSummaryText;
        ClearNotchValidationCollections();
    }

    internal void ClearNotchValidationCollections()
    {
        NotchValidationItems = new ObservableCollection<NotchValidationDisplayItem>();
        ReplaceNotchValidationGroupItems(new(), new(), new());
    }

    private void ReplaceNotchValidationGroupItems(
        ObservableCollection<NotchValidationDisplayItem> directItems,
        ObservableCollection<NotchValidationDisplayItem> incomingItems,
        ObservableCollection<NotchValidationDisplayItem> outgoingItems)
    {
        var previousDirectCount = NotchValidationDirectCount;
        var previousIncomingCount = NotchValidationIncomingCount;
        var previousOutgoingCount = NotchValidationOutgoingCount;

        NotchValidationDirectItems = directItems;
        NotchValidationIncomingItems = incomingItems;
        NotchValidationOutgoingItems = outgoingItems;

        // Keep count notifications after all collection notifications, in the original setter order.
        if (previousDirectCount != NotchValidationDirectCount)
        {
            OnPropertyChanged(nameof(NotchValidationDirectCount));
        }

        if (previousIncomingCount != NotchValidationIncomingCount)
        {
            OnPropertyChanged(nameof(NotchValidationIncomingCount));
        }

        if (previousOutgoingCount != NotchValidationOutgoingCount)
        {
            OnPropertyChanged(nameof(NotchValidationOutgoingCount));
        }
    }

    internal void FocusNotchValidationItem(NotchValidationDisplayItem item)
    {
        var cadIds = new List<int>();
        if (item.CadPadId >= 0)
        {
            cadIds.Add(item.CadPadId);
        }

        var regularIds = new List<int>();
        if (item.SourceRegularPadId >= 0)
        {
            regularIds.Add(item.SourceRegularPadId);
        }

        if (item.TargetRegularPadId >= 0 && item.TargetRegularPadId != item.SourceRegularPadId)
        {
            regularIds.Add(item.TargetRegularPadId);
        }

        if (cadIds.Count == 0 && regularIds.Count == 0)
        {
            _validationOperations.SetStatus("Validation focus skipped: no target pad available.");
            return;
        }

        _focusValidation(
            cadIds,
            regularIds,
            notVisibleStatus: "Validation focus: target pads are not visible.",
            successStatusBuilder: (cadCount, regularCount) =>
                $"Validation focus: {item.KindText} {item.RowText} (CAD={cadCount}, REG={regularCount}).");
    }

    private static NotchValidationDisplayItem ToDisplayItem(NotchValidationTraceRow row)
    {
        var ratioText = row.RatioPercent.HasValue
            ? $"{NotchValueText.FormatPercent(row.RatioPercent.Value)}%"
            : "-";
        var areaText = row.EffectiveArea.HasValue
            ? NotchValueText.FormatAreaText(row.EffectiveArea.Value)
            : "-";

        return new NotchValidationDisplayItem(
            KindText: row.KindText,
            RowText: $"#{row.RowNumber}",
            VersionText: row.Version.ToDisplayLabel(),
            IcText: $"IC {row.IcIndex + 1}",
            SourceText: row.SourceText,
            TargetText: row.TargetText,
            RatioText: ratioText,
            AreaText: areaText,
            ValuesText: row.ValuesText,
            CommentText: row.CommentText,
            NoteText: row.NoteText,
            SourceRegularPadId: row.SourceRegularPadId,
            TargetRegularPadId: row.TargetRegularPadId,
            CadPadId: row.CadPadId,
            IcIndex: row.IcIndex,
            SourceDiffIndex: row.SourceDiffIndex,
            TargetDiffIndex: row.TargetDiffIndex,
            IsDirect: row.IsDirect,
            IsIncoming: row.IsIncoming,
            IsOutgoing: row.IsOutgoing);
    }
}

