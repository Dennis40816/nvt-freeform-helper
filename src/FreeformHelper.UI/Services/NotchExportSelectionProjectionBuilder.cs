using System.Globalization;
using System.Text;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Notch;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Services;

internal static class NotchExportSelectionProjectionBuilder
{
    public static NotchExportSelectionProjectionSnapshot Build(
        IReadOnlyList<NotchExportRowItemViewModel> allRows,
        NotchExportSelectionFilterState filterState,
        IReadOnlyList<int> workspaceCadIds,
        IReadOnlyList<int> workspaceRegularIndices)
    {
        ArgumentNullException.ThrowIfNull(allRows);

        var counts = new NotchExportProjectionCounts();
        List<NotchExportRowItemViewModel> visibleRows = BuildScopedRows(allRows, filterState, counts);
        return new NotchExportSelectionProjectionSnapshot(
            visibleRows,
            BuildGroupSnapshots(visibleRows),
            BuildWorkspaceLinkedRows(visibleRows, workspaceCadIds, workspaceRegularIndices, counts),
            BuildFilterViewState(filterState, visibleRows.Count), counts);
    }

    public static IReadOnlyList<string> BuildColumnFilterValues(
        IReadOnlyList<NotchExportRowItemViewModel> allRows,
        NotchExportSelectionFilterState filterState,
        NotchExportColumnFilterField field)
    {
        ArgumentNullException.ThrowIfNull(allRows);

        return BuildScopedRows(allRows, filterState, new NotchExportProjectionCounts(), field)
            .Select(row => GetColumnFilterValue(row, field))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static value => value, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<NotchExportRowItemViewModel> BuildWorkspaceLinkedRows(
        IEnumerable<NotchExportRowItemViewModel> visibleRows,
        IReadOnlyList<int> workspaceCadIds,
        IReadOnlyList<int> workspaceRegularIndices,
        NotchExportProjectionCounts counts)
    {
        ArgumentNullException.ThrowIfNull(visibleRows);
        HashSet<int>? cadIds = workspaceCadIds is { Count: > 0 } ? workspaceCadIds.ToHashSet() : null;
        HashSet<int>? regularIndices = workspaceRegularIndices is { Count: > 0 } ? workspaceRegularIndices.ToHashSet() : null;
        return cadIds is null && regularIndices is null
            ? []
            : OrderRows(visibleRows.Where(row => IsWorkspaceLinked(row, cadIds, regularIndices)), NotchExportSortMode.RowId, counts);
    }

    private static List<NotchExportRowItemViewModel> BuildScopedRows(
        IReadOnlyList<NotchExportRowItemViewModel> allRows,
        NotchExportSelectionFilterState filterState,
        NotchExportProjectionCounts counts,
        NotchExportColumnFilterField? excludeColumnFilterField = null)
    {
        List<(Func<NotchExportRowItemViewModel, bool>? Match, string Value)> terms = SplitSearchTerms(filterState.SearchKeyword, counts);
        return OrderRows(allRows.Where(row =>
            MatchesSelectedVersion(row, filterState.SelectedVersion) &&
            MatchesDisplayModeFilter(row, filterState.RowDisplayMode) &&
            MatchesSelectedOnlyFilter(row, filterState.ShowSelectedOnly) &&
            (terms.Count == 0 || MatchesSearchQuery(row, terms, counts)) &&
            MatchesColumnValueFilters(row, filterState.ColumnFilters, excludeColumnFilterField)), filterState.SortMode, counts);
    }

    private static List<NotchExportRowItemViewModel> OrderRows(
        IEnumerable<NotchExportRowItemViewModel> matches, NotchExportSortMode mode, NotchExportProjectionCounts counts)
    {
        var rows = new List<NotchExportRowItemViewModel>();
        bool sort = mode != NotchExportSortMode.RowId;
        foreach (NotchExportRowItemViewModel row in matches)
        {
            sort = sort || (rows.Count > 0 && rows[^1].RowIndex > row.RowIndex);
            rows.Add(row);
        }

        if (sort)
        {
            counts.Sorts++;
            return rows.OrderBy(row => BuildSortKey(row, mode)).ThenBy(static row => row.RowIndex).ToList();
        }

        return rows;
    }

    private static List<NotchExportSelectionIcGroupProjection> BuildGroupSnapshots(
        IReadOnlyList<NotchExportRowItemViewModel> visibleRows)
    {
        return visibleRows
            .GroupBy(row => row.Row.IcIndex)
            .OrderBy(group => group.Key)
            .Select(group => new NotchExportSelectionIcGroupProjection(group.Key, group.ToList()))
            .ToList();
    }

    private static NotchExportSelectionFilterViewState BuildFilterViewState(
        NotchExportSelectionFilterState filterState,
        int visibleCount)
    {
        var trimmedSearchKeyword = filterState.SearchKeyword?.Trim() ?? string.Empty;
        var hasSearchKeyword = !string.IsNullOrWhiteSpace(trimmedSearchKeyword);
        var hasActiveColumnFilters = filterState.ColumnFilters.Count > 0;
        var activeColumnFilterSummaryText = BuildActiveColumnFilterSummaryText(filterState.ColumnFilters);
        var hasModeFilterChip = filterState.RowDisplayMode != NotchExportRowDisplayMode.AllRows;
        var hasSelectionFilterChip = filterState.ShowSelectedOnly;
        var hasHeaderFilterChip = hasActiveColumnFilters;
        var hasResettableViewFilters =
            hasSearchKeyword ||
            hasSelectionFilterChip ||
            hasActiveColumnFilters ||
            hasModeFilterChip;
        var selectedScopeText = filterState.ShowSelectedOnly ? "selected-only" : "all";
        var headerScopeText = hasActiveColumnFilters ? activeColumnFilterSummaryText : "None";

        return new NotchExportSelectionFilterViewState(
            HasSearchKeyword: hasSearchKeyword,
            HasActiveColumnFilters: hasActiveColumnFilters,
            IsRowColumnFilterActive: filterState.ColumnFilters.ContainsKey(NotchExportColumnFilterField.RowNumber),
            IsIcColumnFilterActive: filterState.ColumnFilters.ContainsKey(NotchExportColumnFilterField.Ic),
            IsDiffColumnFilterActive: filterState.ColumnFilters.ContainsKey(NotchExportColumnFilterField.Diff),
            IsMatchColumnFilterActive: filterState.ColumnFilters.ContainsKey(NotchExportColumnFilterField.Match),
            IsMappingColumnFilterActive: filterState.ColumnFilters.ContainsKey(NotchExportColumnFilterField.Mapping),
            IsStatusColumnFilterActive: filterState.ColumnFilters.ContainsKey(NotchExportColumnFilterField.Status),
            HasSearchFilterChip: hasSearchKeyword,
            SearchFilterChipText: hasSearchKeyword ? $"Search: {trimmedSearchKeyword}" : string.Empty,
            HasModeFilterChip: hasModeFilterChip,
            ModeFilterChipText: $"Mode: {filterState.RowDisplayModeLabel}",
            HasSelectionFilterChip: hasSelectionFilterChip,
            SelectionFilterChipText: "Selection: Selected only",
            HasHeaderFilterChip: hasHeaderFilterChip,
            HeaderFilterChipText: $"Header: {activeColumnFilterSummaryText}",
            HasNoActiveFilterChips: !hasSearchKeyword && !hasModeFilterChip && !hasSelectionFilterChip && !hasHeaderFilterChip,
            HasResettableViewFilters: hasResettableViewFilters,
            ActiveColumnFilterSummaryText: activeColumnFilterSummaryText,
            CurrentSearchScopeText:
                $"Active filter: text={(hasSearchKeyword ? trimmedSearchKeyword : "*")} | " +
                $"mode={filterState.RowDisplayModeLabel} | " +
                $"selected={selectedScopeText} | " +
                $"header={headerScopeText} | " +
                $"shown={visibleCount}.");
    }

    public static bool IsSelectedForExport(
        NotchExportRowItemViewModel row,
        NotchAlgorithmVersion? selectedVersion)
    {
        return NotchExportRowSelectionPolicy.IsEligible(row.IsSelected, row.Row.Version, selectedVersion);
    }

    public static bool MatchesSelectedVersion(
        NotchExportRowItemViewModel row,
        NotchAlgorithmVersion? selectedVersion)
    {
        return NotchExportRowSelectionPolicy.MatchesVersion(row.Row.Version, selectedVersion);
    }

    private static bool MatchesDisplayModeFilter(
        NotchExportRowItemViewModel row,
        NotchExportRowDisplayMode rowDisplayMode)
    {
        return rowDisplayMode switch
        {
            NotchExportRowDisplayMode.TransferOnly => row.IsTransferRow,
            NotchExportRowDisplayMode.AllRows => true,
            NotchExportRowDisplayMode.LinkedOnly => row.IsStatusLinked,
            NotchExportRowDisplayMode.WarningOnly => row.IsStatusWarning,
            NotchExportRowDisplayMode.NoCadOnly => row.IsStatusNoCad,
            NotchExportRowDisplayMode.LegacyOnly => row.IsStatusLegacy,
            _ => true,
        };
    }

    private static bool MatchesSelectedOnlyFilter(NotchExportRowItemViewModel row, bool showSelectedOnly)
    {
        return !showSelectedOnly || row.IsSelected;
    }

    private static double BuildSortKey(
        NotchExportRowItemViewModel row,
        NotchExportSortMode sortMode)
    {
        return sortMode switch
        {
            NotchExportSortMode.RowId => row.RowIndex,
            NotchExportSortMode.DiffAscending => row.Row.DiffIndex,
            NotchExportSortMode.MatchDescending => -(row.MatchPercent ?? 0d),
            NotchExportSortMode.IcThenDiff => (row.Row.IcIndex * 100000) + row.Row.DiffIndex,
            _ => row.RowIndex,
        };
    }

    private static bool MatchesSearchQuery(NotchExportRowItemViewModel row,
        List<(Func<NotchExportRowItemViewModel, bool>? Match, string Value)> terms, NotchExportProjectionCounts counts)
    {
        counts.Candidates++;
        string? text = null;
        foreach ((Func<NotchExportRowItemViewModel, bool>? match, string value) in terms)
        {
            bool? matches = match?.Invoke(row);
            if (matches is null && text is null)
            {
                counts.SearchTexts++;
                text = row.BuildSearchTokenText();
            }

            if (!(matches ?? text!.Contains(value, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }
        }

        return true;
    }

    private static List<(Func<NotchExportRowItemViewModel, bool>? Match, string Value)> SplitSearchTerms(
        string query, NotchExportProjectionCounts counts)
    {
        var terms = new List<(Func<NotchExportRowItemViewModel, bool>? Match, string Value)>();
        if (string.IsNullOrWhiteSpace(query))
        {
            return terms;
        }

        counts.Parses++;
        var sb = new StringBuilder();
        var inQuote = false;
        foreach (var ch in query.Trim())
        {
            if (ch == '"')
            {
                inQuote = !inQuote;
                continue;
            }

            if (!inQuote && char.IsWhiteSpace(ch))
            {
                Flush();
                continue;
            }

            sb.Append(ch);
        }

        Flush();
        return terms;

        void Flush()
        {
            if (sb.Length == 0)
            {
                return;
            }

            string term = sb.ToString();
            terms.Add(TryParseFieldTerm(term, out string field, out string value)
                ? (ParseField(field, value), value)
                : (null, term));
            sb.Clear();
        }
    }

    private static bool TryParseFieldTerm(string term, out string field, out string value)
    {
        field = string.Empty;
        value = string.Empty;
        var index = term.IndexOf('=', StringComparison.Ordinal);
        if (index <= 0 || index >= term.Length - 1)
        {
            return false;
        }

        field = term[..index].Trim().ToLowerInvariant();
        value = term[(index + 1)..].Trim().Trim('"');
        return !string.IsNullOrWhiteSpace(field) && !string.IsNullOrWhiteSpace(value);
    }

    private static Func<NotchExportRowItemViewModel, bool>? ParseField(string field, string value)
    {
        switch (field)
        {
            case "status" or "st":
                string query = NormalizeToken(value);
                return row => MatchesStatus(row, query);
            case "cad" or "c" when value.Equals("none", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("null", StringComparison.OrdinalIgnoreCase) || value == "-":
                return static row => !row.IsCadLinked;
        }

        bool numeric = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number);
        return field switch
        {
            "#" or "row" or "id" => row => MatchesNumber(row.RowIndex + 1),
            "ic" => row => MatchesNumber(row.Row.IcIndex + 1),
            "diff" or "d" => row => MatchesNumber(row.Row.DiffIndex),
            "reg" or "regular" or "r" => row => MatchesNumber(row.Row.RegularPadIndex),
            "cad" or "c" => row => row.Row.CadPadId is int id && MatchesNumber(id),
            "v" or "ver" or "version" => row => Contains(row.VersionText, value),
            "a" or "anchor" => row => Contains(row.PayloadAnchorText, value),
            "match" or "m" or "combine" => row => Contains(row.MatchSummaryText, value) || Contains(row.PayloadCombineText, value),
            "t1" or "target1" => row => Contains(row.PayloadTarget1Text, value),
            "t2" or "target2" => row => Contains(row.PayloadTarget2Text, value),
            "text" or "comment" or "note" => row => Contains(row.CommentText, value),
            _ => null,
        };

        bool MatchesNumber(int actual)
        {
            return numeric
                ? actual == number
                : actual.ToString(CultureInfo.InvariantCulture).Contains(value, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static bool Contains(string? text, string keyword)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(keyword))
        {
            return false;
        }

        return text.Contains(keyword.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool MatchesStatus(NotchExportRowItemViewModel row, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return NormalizeToken(row.StatusText).Contains(query, StringComparison.Ordinal) ||
               NormalizeToken(row.MappingStatusText).Contains(query, StringComparison.Ordinal);
    }

    private static bool MatchesColumnValueFilters(
        NotchExportRowItemViewModel row,
        IReadOnlyDictionary<NotchExportColumnFilterField, HashSet<string>>? columnFilters,
        NotchExportColumnFilterField? excludeField = null)
    {
        if (columnFilters is null || columnFilters.Count == 0)
        {
            return true;
        }

        foreach (var (field, values) in columnFilters)
        {
            if (excludeField.HasValue && field == excludeField.Value)
            {
                continue;
            }

            if (values.Count == 0)
            {
                return false;
            }

            var value = GetColumnFilterValue(row, field);
            if (!values.Contains(value))
            {
                return false;
            }
        }

        return true;
    }

    private static string GetColumnFilterValue(NotchExportRowItemViewModel row, NotchExportColumnFilterField field)
    {
        return field switch
        {
            NotchExportColumnFilterField.RowNumber => row.RowNumberText,
            NotchExportColumnFilterField.Ic => row.IcText,
            NotchExportColumnFilterField.Diff => row.DiffText,
            NotchExportColumnFilterField.Match => row.MatchSummaryText,
            NotchExportColumnFilterField.Mapping => row.MappingText,
            NotchExportColumnFilterField.Status => row.StatusText,
            _ => string.Empty,
        };
    }

    private static bool IsWorkspaceLinked(
        NotchExportRowItemViewModel row,
        HashSet<int>? workspaceCadIds,
        HashSet<int>? workspaceRegularIndices)
    {
        if (workspaceCadIds is not null &&
            row.Row.CadPadId.HasValue &&
            workspaceCadIds.Contains(row.Row.CadPadId.Value))
        {
            return true;
        }

        return workspaceRegularIndices is not null &&
               workspaceRegularIndices.Contains(row.Row.RegularPadIndex);
    }

    private static string BuildActiveColumnFilterSummaryText(
        IReadOnlyDictionary<NotchExportColumnFilterField, HashSet<string>> columnFilters)
    {
        if (columnFilters.Count == 0)
        {
            return "None";
        }

        return string.Join(
            ", ",
            columnFilters
                .OrderBy(static pair => pair.Key)
                .Select(static pair => $"{ToColumnFilterLabel(pair.Key)}({pair.Value.Count})"));
    }

    private static string ToColumnFilterLabel(NotchExportColumnFilterField field)
    {
        return field switch
        {
            NotchExportColumnFilterField.RowNumber => "#",
            NotchExportColumnFilterField.Ic => "IC",
            NotchExportColumnFilterField.Diff => "Diff",
            NotchExportColumnFilterField.Match => "Match",
            NotchExportColumnFilterField.Mapping => "REG->CAD",
            NotchExportColumnFilterField.Status => "Status",
            _ => "Field",
        };
    }

    private static string NormalizeToken(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        return sb.ToString();
    }
}

internal readonly record struct NotchExportSelectionFilterState(
    NotchAlgorithmVersion? SelectedVersion,
    NotchExportRowDisplayMode RowDisplayMode,
    string RowDisplayModeLabel,
    NotchExportSortMode SortMode,
    string SearchKeyword,
    bool ShowSelectedOnly,
    IReadOnlyDictionary<NotchExportColumnFilterField, HashSet<string>> ColumnFilters);

internal sealed record NotchExportSelectionProjectionSnapshot(
    IReadOnlyList<NotchExportRowItemViewModel> VisibleRows,
    IReadOnlyList<NotchExportSelectionIcGroupProjection> IcGroups,
    IReadOnlyList<NotchExportRowItemViewModel> WorkspaceLinkedRows,
    NotchExportSelectionFilterViewState FilterViewState,
    NotchExportProjectionCounts Counts);

internal sealed class NotchExportProjectionCounts
{
    internal int Sorts { get; set; }
    internal int Parses { get; set; }
    internal int Candidates { get; set; }
    internal int SearchTexts { get; set; }
}

internal sealed record NotchExportSelectionIcGroupProjection(
    int IcIndex,
    IReadOnlyList<NotchExportRowItemViewModel> Rows);

internal sealed record NotchExportSelectionFilterViewState(
    bool HasSearchKeyword,
    bool HasActiveColumnFilters,
    bool IsRowColumnFilterActive,
    bool IsIcColumnFilterActive,
    bool IsDiffColumnFilterActive,
    bool IsMatchColumnFilterActive,
    bool IsMappingColumnFilterActive,
    bool IsStatusColumnFilterActive,
    bool HasSearchFilterChip,
    string SearchFilterChipText,
    bool HasModeFilterChip,
    string ModeFilterChipText,
    bool HasSelectionFilterChip,
    string SelectionFilterChipText,
    bool HasHeaderFilterChip,
    string HeaderFilterChipText,
    bool HasNoActiveFilterChips,
    bool HasResettableViewFilters,
    string ActiveColumnFilterSummaryText,
    string CurrentSearchScopeText);
