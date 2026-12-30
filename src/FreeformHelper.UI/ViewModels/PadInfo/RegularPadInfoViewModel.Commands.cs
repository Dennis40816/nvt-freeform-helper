using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class RegularPadInfoViewModel : ObservableObject, IPadInfoChangeTracking
{
    partial void OnShowGeometryDetailsChanged(bool value)
    {
        OnPropertyChanged(nameof(GeometryDetailsToggleText));
    }

    private void ApplyFreeform(FreeformType type)
    {
        if (_setFreeform is not null)
        {
            _setFreeform(_padIndices, type);
            string text = FormatFreeform(type, IsMulti ? null : PadInspectorDisplayProjector.FreeformOverrideSource);
            _display = _display with { Match = _display.Match with { FreeformText = text } };
            OnPropertyChanged(nameof(FreeformText));
            OnPropertyChanged(nameof(MatchFreeformText));
        }

        _closePadInfo?.Invoke();
    }

    private void NavigateToMatch()
    {
        if (_focusRegularMatches is null || !_regularPadIdForMatchActions.HasValue)
        {
            return;
        }

        _focusRegularMatches(_regularPadIdForMatchActions.Value);
    }

    private void HighlightMatches()
    {
        if (_highlightRegularMatches is null || !_regularPadIdForMatchActions.HasValue)
        {
            return;
        }

        _highlightRegularMatches(_regularPadIdForMatchActions.Value);
    }

    private void LocateMatch()
    {
        if (_focusRegularMatches is not null)
        {
            NavigateToMatch();
            return;
        }

        HighlightMatches();
    }

    private static string BuildMatchText(Func<int, int?>? getDxfIndex, List<int> cadIds)
    {
        if (cadIds.Count == 0)
        {
            return PadMatchTextFormatter.RegularMatchText(cadIds, Array.Empty<int>());
        }

        var dxfIndices = cadIds
            .Select(cadId => getDxfIndex?.Invoke(cadId))
            .Where(index => index.HasValue)
            .Select(index => index!.Value)
            .Distinct()
            .OrderBy(index => index)
            .ToList();

        return PadMatchTextFormatter.RegularMatchText(cadIds, dxfIndices);
    }

    private static string BuildRegularMatchDetailsText(
        Func<int, int?>? getDxfIndex,
        List<int> cadIds,
        List<PadMatchLink> links)
    {
        if (cadIds.Count == 0)
        {
            return "Unmatched";
        }

        if (links.Count == 0)
        {
            return $"CAD ids: {string.Join(", ", cadIds)}";
        }

        var lines = new List<string>(links.Count);
        foreach (var link in links)
        {
            var mappedIndex = getDxfIndex?.Invoke(link.CadPadId);
            var indexText = mappedIndex.HasValue
                ? $"idx {mappedIndex.Value}"
                : $"id {link.CadPadId}";
            lines.Add($"CAD {indexText}: {(link.CadCoverage * 100):0.#}%");
        }

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Partial method invoked when <see cref="PadWidth" /> property changes.
    /// Tracks whether the pad width has diverged from its initial state.
    /// </summary>
    partial void OnPadWidthChanged(decimal value)
    {
        if (_isLoading)
        {
            return;
        }

        OnPropertyChanged(nameof(HasPendingChanges));
    }

    /// <summary>
    /// Partial method invoked when <see cref="PadHeight" /> property changes.
    /// Tracks whether the pad height has diverged from its initial state.
    /// </summary>
    partial void OnPadHeightChanged(decimal value)
    {
        if (_isLoading)
        {
            return;
        }

        OnPropertyChanged(nameof(HasPendingChanges));
    }

    /// <summary>
    /// Applies the pending pad size changes via the injected action.
    /// </summary>
    private void ApplyChanges()
    {
        if (HasPendingChanges)
        {
            // Only send changed dimensions.
            var width = IsPadWidthDirty ? PadWidth : (decimal?)null;
            var height = IsPadHeightDirty ? PadHeight : (decimal?)null;
            _applyPadSize?.Invoke(_rows, _cols, width, height);

            _padWidthInitial = PadWidth;
            _padHeightInitial = PadHeight;
        }

        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(ApplyChangesCommand));
        OnPropertyChanged(nameof(DiscardChangesCommand));
        _closePadInfo?.Invoke();
    }

    /// <summary>
    /// Discards any pending pad size changes, reverting to the initial state.
    /// </summary>
    private void DiscardChanges()
    {
        if (!HasPendingChanges)
        {
            return; // No pending changes to discard.
        }

        _isLoading = true; // Suppress change notifications during revert.
        PadWidth = _padWidthInitial;
        PadHeight = _padHeightInitial;
        _isLoading = false;

        OnPropertyChanged(nameof(HasPendingChanges));
    }
}
