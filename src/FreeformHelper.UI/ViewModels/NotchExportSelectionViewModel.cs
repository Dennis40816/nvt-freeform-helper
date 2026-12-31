using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.UI.Services;
using Nvt.Core.Threading;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class NotchExportSelectionViewModel : ObservableObject
{
    internal UiEventRunner? UiEvents { get; set; }
    internal Func<(SimulationSafetyAuditResult? Audit, string? RefreshMessage)>? ReadSafetyAudit { get; set; }

    public ProjectEditingCommands Editing { get; } = new();

    private readonly Dictionary<int, NotchExportIcGroupViewModel> _groupByIcIndex = new();
    private readonly Dictionary<NotchExportColumnFilterField, HashSet<string>> _columnFilters = new();
    private readonly List<NotchExportRowItemViewModel> _allRows = new();
    private readonly ILookup<(NotchAlgorithmVersion, int, int), NotchExportRowItemViewModel> _selectionGroups;
    private readonly UndoSuppression _updatingSelection = new();
    private readonly UndoSuppression _batchSelection = new();
    private readonly NotchTable _sourceTable;
    private NotchToFullCoverageAudit _coverage = NotchToFullCoverageAudit.Empty;
    private readonly ObservableCollection<NotchExportIcGroupViewModel> _icGroups = new();
    private readonly ObservableCollection<NotchExportRowItemViewModel> _workspaceLinkedRows = new();
    private NotchExportSelectionFilterViewState _filterViewState = new(
        HasSearchKeyword: false,
        HasActiveColumnFilters: false,
        IsRowColumnFilterActive: false,
        IsIcColumnFilterActive: false,
        IsDiffColumnFilterActive: false,
        IsMatchColumnFilterActive: false,
        IsMappingColumnFilterActive: false,
        IsStatusColumnFilterActive: false,
        HasSearchFilterChip: false,
        SearchFilterChipText: string.Empty,
        HasModeFilterChip: true,
        ModeFilterChipText: "Mode: Transfer-only",
        HasSelectionFilterChip: false,
        SelectionFilterChipText: "Selection: Selected only",
        HasHeaderFilterChip: false,
        HeaderFilterChipText: "Header: None",
        HasNoActiveFilterChips: false,
        HasResettableViewFilters: true,
        ActiveColumnFilterSummaryText: "None",
        CurrentSearchScopeText: "Active filter: text=* | mode=Transfer-only | selected=all | header=None | shown=0.");
    private NotchExportSelectionSummarySnapshot _summarySnapshot;
    private readonly List<NotchExportRowItemViewModel> _groupHeaders = [];
    internal NotchExportProjectionCounts ProjectionCounts { get; private set; } = null!;
    internal int RowPublications { get; private set; }
    internal int SummaryBuilds { get; private set; }
    internal int PreviewFlagWrites { get; private set; }
    private readonly Action<NotchTableRow>? _previewRowChanged;
    private IReadOnlyList<int> _workspaceCadIds = Array.Empty<int>();
    private IReadOnlyList<int> _workspaceRegularIndices = Array.Empty<int>();
    private readonly UndoSuppression _suppressPreviewCallback = new(); // UI thread only.
    private Action? _hidePanelForInspectRequested;
    private readonly RelayCommand _hidePanelForInspectCommand;
    private SimulationSafetyAuditResult? _simulationSafetyAudit;
    private string? _simulationRefreshMessage;
    private readonly string _restoreShortcutHintText =
        "Need full AA view? Hide panel, inspect in workspace, then press Ctrl+Shift+E to restore.";
    private readonly string _subtitleText =
        "Review, filter, inspect, and export notch mappings.";
    private const string DefaultSearchWatermark = "Search row, diff, mapping, CAD";

    /// <summary>Creates the export selection using the null value from table generation.</summary>
    public NotchExportSelectionViewModel(
        NotchTable table,
        Action<NotchTableRow>? previewRowChanged = null,
        IReadOnlyList<NotchExportFileTypeOption>? exportTypeOptions = null,
        NotchExportFileTypeOption? selectedExportTypeOption = null,
        int nullValue = NotchSettings.DefaultNullValue)
    {
        ArgumentNullException.ThrowIfNull(table);
        _previewRowChanged = previewRowChanged;
        ExportTypeOptions = exportTypeOptions is null
            ? Array.Empty<NotchExportFileTypeOption>()
            : exportTypeOptions.ToList();
        VersionOptions = BuildVersionOptions(table, ExportTypeOptions);
        _selectedVersionOption = VersionOptions[0];
        RowDisplayModeOptions = new[]
        {
            new NotchExportRowDisplayModeOption(NotchExportRowDisplayMode.TransferOnly, "Transfer-only"),
            new NotchExportRowDisplayModeOption(NotchExportRowDisplayMode.AllRows, "All"),
            new NotchExportRowDisplayModeOption(NotchExportRowDisplayMode.LinkedOnly, "Linked"),
            new NotchExportRowDisplayModeOption(NotchExportRowDisplayMode.WarningOnly, "No-op"),
            new NotchExportRowDisplayModeOption(NotchExportRowDisplayMode.NoCadOnly, "No CAD"),
            new NotchExportRowDisplayModeOption(NotchExportRowDisplayMode.LegacyOnly, "Legacy"),
        };
        _selectedRowDisplayModeOption = RowDisplayModeOptions[0];
        SortModeOptions = new[]
        {
            new NotchExportSortModeOption(NotchExportSortMode.RowId, "Row ID"),
            new NotchExportSortModeOption(NotchExportSortMode.DiffAscending, "Diff ↑"),
            new NotchExportSortModeOption(NotchExportSortMode.MatchDescending, "Match ↓"),
            new NotchExportSortModeOption(NotchExportSortMode.IcThenDiff, "IC / Diff"),
        };
        _selectedSortModeOption = SortModeOptions[0];

        if (ExportTypeOptions.Count > 0)
        {
            var preferred = selectedExportTypeOption ?? ExportTypeOptions[0];
            var resolved = ExportTypeOptions.FirstOrDefault(option => option.Value == preferred.Value);
            if (string.IsNullOrWhiteSpace(resolved.Display))
            {
                resolved = ExportTypeOptions[0];
            }

            _selectedExportTypeOption = resolved;
        }
        var pinnedVersionOption = ResolvePinnedVersionOption(SelectedExportTypeOption);
        if (!string.IsNullOrWhiteSpace(pinnedVersionOption.Display))
        {
            _selectedVersionOption = pinnedVersionOption;
        }

        _sourceTable = table;

        _allRows.AddRange(table.Rows.Select((row, index) => new NotchExportRowItemViewModel(index, row, nullValue)));
        _selectionGroups = _allRows.ToLookup(static row => row.SelectionKey);

        WorkspaceLinkedRows = new ReadOnlyObservableCollection<NotchExportRowItemViewModel>(_workspaceLinkedRows);
        foreach (var row in _allRows)
        {
            row.PropertyChanged += OnRowPropertyChanged;
        }

        IcGroups = new ReadOnlyObservableCollection<NotchExportIcGroupViewModel>(_icGroups);

        UseShownOnlyCommand = Editing.Create(UseShownOnly);
        SetViewFilterModeCommand = Editing.Create<NotchExportRowDisplayMode>(SetViewFilterMode);
        ToggleSelectedOnlyCommand = Editing.Create(() => ShowSelectedOnly = !ShowSelectedOnly);
        ClearSearchKeywordCommand = Editing.Create(ClearSearchKeyword);
        SelectPreviewRowCommand = Editing.Create<NotchExportRowItemViewModel?>(SelectPreviewRow);
        EnableWorkspaceLinkedRowsCommand = Editing.Create(() => SetWorkspaceLinkedRowsSelected(true));
        DisableWorkspaceLinkedRowsCommand = Editing.Create(() => SetWorkspaceLinkedRowsSelected(false));
        _hidePanelForInspectCommand = Editing.Create(RequestHidePanelForInspect, () => CanHidePanelForInspect);
        HidePanelForInspectCommand = _hidePanelForInspectCommand;

        RebuildVisibleRows();
    }

    /// <summary>Gets the rows in the current display order.</summary>
    public ReadOnlyObservableCollection<NotchExportRowItemViewModel> Rows { get; private set; } = null!;
    public ReadOnlyObservableCollection<NotchExportIcGroupViewModel> IcGroups { get; }
    public ReadOnlyObservableCollection<NotchExportRowItemViewModel> WorkspaceLinkedRows { get; }
    public IRelayCommand UseShownOnlyCommand { get; }
    public IRelayCommand<NotchExportRowDisplayMode> SetViewFilterModeCommand { get; }
    public IRelayCommand ToggleSelectedOnlyCommand { get; }
    public IRelayCommand ClearSearchKeywordCommand { get; }
    public IRelayCommand<NotchExportRowItemViewModel?> SelectPreviewRowCommand { get; }
    public IRelayCommand EnableWorkspaceLinkedRowsCommand { get; }
    public IRelayCommand DisableWorkspaceLinkedRowsCommand { get; }
    public IRelayCommand HidePanelForInspectCommand { get; }
    public IReadOnlyList<NotchExportFileTypeOption> ExportTypeOptions { get; }
    public IReadOnlyList<NotchExportVersionOption> VersionOptions { get; }
    public IReadOnlyList<NotchExportRowDisplayModeOption> RowDisplayModeOptions { get; }
    public IReadOnlyList<NotchExportSortModeOption> SortModeOptions { get; }

    [ObservableProperty] private int _selectedCount;
    [ObservableProperty] private NotchExportRowItemViewModel? _selectedRow;
    [ObservableProperty] private bool _showSelectedRowDetailSection;
    [ObservableProperty] private NotchExportFileTypeOption _selectedExportTypeOption;
    [ObservableProperty] private NotchExportVersionOption _selectedVersionOption;
    [ObservableProperty] private NotchExportRowDisplayModeOption _selectedRowDisplayModeOption;
    [ObservableProperty] private NotchExportSortModeOption _selectedSortModeOption;
    [ObservableProperty] private string _searchKeyword = string.Empty;
    [ObservableProperty] private bool _showSelectedOnly;

    public bool HasRows => _summarySnapshot.HasRows;
    public bool HasSelection => _summarySnapshot.HasSelection;
    public bool AreAllVisibleRowsSelected
    {
        get => Rows.Count > 0 && Rows.All(static row => row.IsSelected);
        set => ChangeRowSelections(() => NotchExportSelectionRowSelectionService.SetGroupSelection(Rows, value));
    }
    public bool HasExportTypeOptions => ExportTypeOptions.Count > 0;
    public bool CanSelectExportType => ExportTypeOptions.Count > 1;
    public bool HasVersionOptions => VersionOptions.Count > 0;
    public bool IsVersionSelectionPinnedByExportType => NotchExportFileTypeMetadata.TryGetPinnedVersion(SelectedExportTypeOption, out _);
    public bool CanSelectVersion => VersionOptions.Count > 1 && !IsVersionSelectionPinnedByExportType;
    public bool CanSelectSortMode => SortModeOptions.Count > 1;
    public bool IsSelectedOnlyActive => ShowSelectedOnly;
    public bool IsFilterTransferOnly => SelectedRowDisplayModeOption.Value == NotchExportRowDisplayMode.TransferOnly;
    public bool IsFilterLinkedOnly => SelectedRowDisplayModeOption.Value == NotchExportRowDisplayMode.LinkedOnly;
    public bool IsFilterWarningOnly => SelectedRowDisplayModeOption.Value == NotchExportRowDisplayMode.WarningOnly;
    public bool IsFilterNoCadOnly => SelectedRowDisplayModeOption.Value == NotchExportRowDisplayMode.NoCadOnly;
    public bool IsFilterLegacyOnly => SelectedRowDisplayModeOption.Value == NotchExportRowDisplayMode.LegacyOnly;
    public bool IsRowColumnFilterActive => _filterViewState.IsRowColumnFilterActive;
    public bool IsIcColumnFilterActive => _filterViewState.IsIcColumnFilterActive;
    public bool IsDiffColumnFilterActive => _filterViewState.IsDiffColumnFilterActive;
    public bool IsMatchColumnFilterActive => _filterViewState.IsMatchColumnFilterActive;
    public bool IsMappingColumnFilterActive => _filterViewState.IsMappingColumnFilterActive;
    public bool IsStatusColumnFilterActive => _filterViewState.IsStatusColumnFilterActive;
    public bool HasSearchKeyword => _filterViewState.HasSearchKeyword;
    public bool HasSearchFilterChip => _filterViewState.HasSearchFilterChip;
    public string SearchFilterChipText => _filterViewState.SearchFilterChipText;
    public bool HasModeFilterChip => _filterViewState.HasModeFilterChip;
    public string ModeFilterChipText => _filterViewState.ModeFilterChipText;
    public bool HasSelectionFilterChip => _filterViewState.HasSelectionFilterChip;
    public string SelectionFilterChipText => _filterViewState.SelectionFilterChipText;
    public bool HasHeaderFilterChip => _filterViewState.HasHeaderFilterChip;
    public string HeaderFilterChipText => _filterViewState.HeaderFilterChipText;
    public bool HasNoActiveFilterChips => _filterViewState.HasNoActiveFilterChips;
    public bool HasResettableViewFilters => _filterViewState.HasResettableViewFilters;
    public string SearchWatermarkText { get; } = DefaultSearchWatermark;
    public int HiddenSelectedRowCount => _summarySnapshot.HiddenSelectedRowCount;
    public bool HasHiddenSelectedRows => _summarySnapshot.HasHiddenSelectedRows;
    public string HiddenSelectedRowsHintText => _summarySnapshot.HiddenSelectedRowsHintText;
    public string SelectedRowDisplayModeText => string.IsNullOrWhiteSpace(SelectedRowDisplayModeOption.Display)
        ? "-"
        : SelectedRowDisplayModeOption.Display;
    public bool HasSelectedRow => SelectedRow is not null;
    public bool HasNoSelectedRow => !HasSelectedRow;
    public string SummaryText => _summarySnapshot.SummaryText;
    public int V22RowCount => _summarySnapshot.V22RowCount;
    public int TransferRowCount => _summarySnapshot.TransferRowCount;
    public int WarningRowCount => _summarySnapshot.WarningRowCount;
    public int LegacyRowCount => _summarySnapshot.LegacyRowCount;
    public int CadLinkedRowCount => _summarySnapshot.CadLinkedRowCount;
    public int CadMissingRowCount => _summarySnapshot.CadMissingRowCount;
    public string DistributionText => _summarySnapshot.DistributionText;
    public string SubtitleText => _subtitleText;
    public string ExportButtonText => SimulationSafetyTextProjector.BuildExportButtonText(
        IsExportBlockedBySimulationSafety,
        _summarySnapshot.ExportButtonText);
    public string SelectedRowHeaderText => SelectedRow?.PreviewHeaderText ?? "No row selected.";
    public string SelectedRowContextText => SelectedRow?.CurrentRowContextText ?? "-";
    public string SelectedRowPositionText
    {
        get
        {
            if (SelectedRow is null || Rows.Count == 0)
            {
                return "-";
            }

            var visibleIndex = Rows.IndexOf(SelectedRow);
            if (visibleIndex < 0)
            {
                return $"-/{Rows.Count}";
            }

            return $"Row {visibleIndex + 1}/{Rows.Count}";
        }
    }
    public string SelectedRowCodePreviewText => SelectedRow?.CodePreviewText ?? "{ - }";
    public string SelectedRowOutcomeText => SelectedRow?.PrimaryOutcomeText ?? "-";
    public string SelectedRowPadRelationText => SelectedRow?.PreviewPadRelationText ?? "-";
    public string SelectedRowMappingStatusText => SelectedRow?.MappingStatusText ?? "-";
    public string SelectedRowPayloadText => SelectedRow?.PreviewPayloadText ?? "-";
    public string SelectedRowPayloadAnchorText => SelectedRow?.PayloadAnchorText ?? "-";
    public string SelectedRowPayloadCombineText => SelectedRow?.PayloadCombineText ?? "-";
    public string SelectedRowPayloadTarget1Text => SelectedRow?.PayloadTarget1Text ?? "-";
    public string SelectedRowPayloadTarget2Text => SelectedRow?.PayloadTarget2Text ?? "-";
    public string SelectedRowColumnBreakdownText => SelectedRow?.PayloadColumnsText ?? "-";
    public string SelectedRowFlagsText => SelectedRow?.PreviewFlagsText ?? "-";
    public string SelectedRowCommentText => SelectedRow?.CommentText ?? "-";
    public string SelectedRowAnalysisRatioSumText => SelectedRow?.AnalysisRatioSumText ?? "-";
    public string SelectedRowAnalysisDeltaText => SelectedRow?.AnalysisDeltaText ?? "-";
    public bool HasWorkspaceLinkedRows => WorkspaceLinkedRows.Count > 0;
    public bool HasNoWorkspaceLinkedRows => !HasWorkspaceLinkedRows;
    public string WorkspaceSelectionSummaryText => BuildWorkspaceSelectionSummaryText();
    public bool CanHidePanelForInspect => _hidePanelForInspectRequested is not null;
    public string RestoreShortcutHintText => _restoreShortcutHintText;
    public bool HasToFullCoverageWarning => _coverage.HasMissingCoverage;
    public bool HasToFullCoveragePass => _coverage.HasExpectations && !_coverage.HasMissingCoverage;
    public bool HasNoToFullCoverageExpectations => !_coverage.HasExpectations;
    public bool HasToFullCoverageMissingList => HasToFullCoverageWarning;
    public string ToFullCoverageBadgeText => BuildToFullCoverageBadgeText(_coverage);
    public string ToFullCoverageSummaryText => BuildToFullCoverageSummaryText(_coverage);
    public string ToFullCoverageDetailText => BuildToFullCoverageDetailText(_coverage);
    public string ToFullCoverageMissingListText => BuildToFullCoverageMissingListText(_coverage);
    public bool HasSimulationSafetyAudit => _simulationSafetyAudit?.HasCells == true;
    public bool HasNoSimulationSafetyAudit => !HasSimulationSafetyAudit;
    public bool IsExportBlockedBySimulationSafety => _simulationSafetyAudit?.HasViolations == true;
    public bool HasSimulationPhysicalAuditWarning =>
        _simulationSafetyAudit is { HasCells: true, HasViolations: false, HasPhysicalAuditRisks: true };
    public bool IsSimulationSafetyClean =>
        _simulationSafetyAudit is { HasCells: true, HasViolations: false, HasPhysicalAuditRisks: false };
    public string SimulationSafetyExportBadgeText => _simulationRefreshMessage is null
        ? SimulationSafetyTextProjector.BuildExportBadgeText(_simulationSafetyAudit)
        : "Simulation audit: stale";
    public string SimulationSafetyExportSummaryText =>
        _simulationRefreshMessage ?? SimulationSafetyTextProjector.BuildExportSummaryText(_simulationSafetyAudit);
    public string SimulationSafetyExportHighRiskText => SimulationSafetyTextProjector.BuildExportHighRiskText(_simulationSafetyAudit);

    public NotchTable BuildSelectedTable()
    {
        var rows = _allRows
            .Select(row => new NotchExportRowSelectionPolicy.RowChoice(row.RowIndex, row.Row, row.IsSelected))
            .ToList();
        return NotchExportRowSelectionPolicy.Build(rows, SelectedVersionOption.Value, _sourceTable.Diagnostics);
    }

    public void AttachSimulationSafetyAudit(SimulationSafetyAuditResult? audit, string? refreshMessage = null)
    {
        _simulationSafetyAudit = audit;
        _simulationRefreshMessage = refreshMessage;
        NotifySimulationSafetyExportChanged();
    }

    internal void RefreshSimulationSafetyAudit()
    {
        if (ReadSafetyAudit?.Invoke() is { } current)
        {
            AttachSimulationSafetyAudit(current.Audit, current.RefreshMessage);
        }
    }

    public bool TryGetExportBlockMessage(out string title, out string message)
    {
        RefreshSimulationSafetyAudit();
        return TryGetExportBlockMessage(_simulationSafetyAudit, out title, out message);
    }

    internal static bool TryGetExportBlockMessage(SimulationSafetyAuditResult? audit, out string title, out string message)
    {
        if (audit is { HasViolations: true })
        {
            title = SimulationSafetyTextProjector.ExportBlockTitle;
            message = SimulationSafetyTextProjector.BuildExportBlockMessage(audit);
            return true;
        }

        title = string.Empty;
        message = string.Empty;
        return false;
    }

    partial void OnSelectedRowChanged(NotchExportRowItemViewModel? oldValue, NotchExportRowItemViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsPreviewSelected = false;
            PreviewFlagWrites++;
        }

        if (newValue is not null)
        {
            newValue.IsPreviewSelected = true;
            PreviewFlagWrites++;
        }

        OnPropertyChanged(nameof(HasSelectedRow));
        OnPropertyChanged(nameof(HasNoSelectedRow));
        NotifyInspectorDisplayChanged();
        OnPropertyChanged(nameof(SelectedRowHeaderText));
        OnPropertyChanged(nameof(SelectedRowContextText));
        OnPropertyChanged(nameof(SelectedRowPositionText));
        OnPropertyChanged(nameof(SelectedRowCodePreviewText));
        OnPropertyChanged(nameof(SelectedRowOutcomeText));
        OnPropertyChanged(nameof(SelectedRowPadRelationText));
        OnPropertyChanged(nameof(SelectedRowMappingStatusText));
        OnPropertyChanged(nameof(SelectedRowPayloadText));
        OnPropertyChanged(nameof(SelectedRowPayloadAnchorText));
        OnPropertyChanged(nameof(SelectedRowPayloadCombineText));
        OnPropertyChanged(nameof(SelectedRowPayloadTarget1Text));
        OnPropertyChanged(nameof(SelectedRowPayloadTarget2Text));
        OnPropertyChanged(nameof(SelectedRowColumnBreakdownText));
        OnPropertyChanged(nameof(SelectedRowFlagsText));
        OnPropertyChanged(nameof(SelectedRowCommentText));
        OnPropertyChanged(nameof(SelectedRowAnalysisRatioSumText));
        OnPropertyChanged(nameof(SelectedRowAnalysisDeltaText));

        if (newValue is not null)
        {
            NotifyPreviewRowChanged(newValue);
        }
    }

    private void NotifySimulationSafetyExportChanged()
    {
        OnPropertyChanged(nameof(HasSimulationSafetyAudit));
        OnPropertyChanged(nameof(HasNoSimulationSafetyAudit));
        OnPropertyChanged(nameof(IsExportBlockedBySimulationSafety));
        OnPropertyChanged(nameof(HasSimulationPhysicalAuditWarning));
        OnPropertyChanged(nameof(HasNoSimulationPhysicalAuditWarning));
        OnPropertyChanged(nameof(IsSimulationSafetyClean));
        OnPropertyChanged(nameof(NeedsSimulationCheckAttention));
        OnPropertyChanged(nameof(HasPassedExportChecks));
        OnPropertyChanged(nameof(PassedChecksTitleText));
        OnPropertyChanged(nameof(SimulationSafetyExportBadgeText));
        OnPropertyChanged(nameof(SimulationSafetyExportSummaryText));
        OnPropertyChanged(nameof(SimulationSafetyExportHighRiskText));
        OnPropertyChanged(nameof(ExportButtonText));
    }

    private static string BuildToFullCoverageBadgeText(NotchToFullCoverageAudit audit)
    {
        if (!audit.HasExpectations)
        {
            return "Expand to empty coverage n/a";
        }

        return audit.HasMissingCoverage
            ? $"Expand to empty coverage missing {audit.MissingTargetDiffCount}/{audit.ExpectedTargetDiffCount}"
            : $"Expand to empty coverage ok {audit.CoveredTargetDiffCount}/{audit.ExpectedTargetDiffCount}";
    }

    private static string BuildToFullCoverageSummaryText(NotchToFullCoverageAudit audit)
    {
        if (!audit.HasExpectations)
        {
            return "No Expand to empty-driven target diff was emitted in this table.";
        }

        return audit.HasMissingCoverage
            ? $"Detected {audit.MissingTargetDiffCount} missing Expand to empty target diff(s) across {audit.BucketCount} source bucket(s)."
            : $"All {audit.ExpectedTargetDiffCount} Expand to empty target diff(s) are covered across {audit.BucketCount} source bucket(s).";
    }

    private static string BuildToFullCoverageDetailText(NotchToFullCoverageAudit audit)
    {
        if (!audit.HasExpectations)
        {
            return "Audit skipped because no canonical source bucket carried a Expand to empty-only target leg.";
        }

        return $"Expected target diffs={audit.ExpectedTargetDiffCount} | covered={audit.CoveredTargetDiffCount} | missing={audit.MissingTargetDiffCount}.";
    }

    private static string BuildToFullCoverageMissingListText(NotchToFullCoverageAudit audit)
    {
        if (!audit.HasMissingCoverage)
        {
            return "No missing Expand to empty target diff.";
        }

        return string.Join(
            Environment.NewLine,
            audit.MissingGaps.Select(gap =>
                $"IC {gap.IcIndex + 1} / FW Diff {gap.SourceDiffIndex} -> FW Diff {gap.TargetDiffIndex} | CAD {string.Join("/", gap.CadPadIds)}"));
    }

    partial void OnSelectedExportTypeOptionChanged(NotchExportFileTypeOption value)
    {
        SyncVersionSelectionToExportType();
        OnPropertyChanged(nameof(IsVersionSelectionPinnedByExportType));
        OnPropertyChanged(nameof(VersionHintText));
        OnPropertyChanged(nameof(CanSelectVersion));
        OnPropertyChanged(nameof(EmptyRowsHintText));
    }

    partial void OnSelectedVersionOptionChanged(NotchExportVersionOption value)
    {
        RebuildVisibleRows();
    }

    partial void OnSelectedRowDisplayModeOptionChanged(NotchExportRowDisplayModeOption value)
    {
        RebuildVisibleRows();
        OnPropertyChanged(nameof(SelectedRowDisplayModeText));
        NotifyFilterStateChanged();
    }

    partial void OnSearchKeywordChanged(string value)
    {
        RebuildVisibleRows(searchOnly: true);
    }

    partial void OnSelectedSortModeOptionChanged(NotchExportSortModeOption value)
    {
        RebuildVisibleRows();
    }

    partial void OnShowSelectedOnlyChanged(bool value)
    {
        RebuildVisibleRows();
        OnPropertyChanged(nameof(IsSelectedOnlyActive));
    }

    public void AttachWindowActions(Action? hidePanelForInspectRequested)
    {
        _hidePanelForInspectRequested = hidePanelForInspectRequested;
        OnPropertyChanged(nameof(CanHidePanelForInspect));
        _hidePanelForInspectCommand.NotifyCanExecuteChanged();
    }

    private void RequestHidePanelForInspect()
    {
        _hidePanelForInspectRequested?.Invoke();
    }

    private static List<NotchExportVersionOption> BuildVersionOptions(
        NotchTable table,
        IReadOnlyList<NotchExportFileTypeOption> exportTypeOptions)
    {
        var rowVersions = table.Rows.Select(row => row.Version).ToList();
        var pinnedVersions = new List<NotchAlgorithmVersion?>();
        foreach (var exportTypeOption in exportTypeOptions)
        {
            if (NotchExportFileTypeMetadata.TryGetPinnedVersion(exportTypeOption, out var pinnedVersion))
            {
                pinnedVersions.Add(pinnedVersion);
            }
        }

        var catalog = NotchExportVersionPolicy.BuildCatalog(rowVersions, pinnedVersions);
        var options = new List<NotchExportVersionOption>
        {
            new NotchExportVersionOption(null, "All versions"),
        };

        foreach (var versionCount in catalog)
        {
            var label = versionCount.Version switch
            {
                NotchAlgorithmVersion.V21 => "V2.1 (per target)",
                NotchAlgorithmVersion.V22 => "V2.2 (per source)",
                _ => versionCount.Version.ToDisplayLabel(),
            };
            var display = $"{label} ({versionCount.Count})";
            options.Add(new NotchExportVersionOption(versionCount.Version, display));
        }

        return options;
    }

    private void SyncVersionSelectionToExportType()
    {
        var pinnedOption = ResolvePinnedVersionOption(SelectedExportTypeOption);
        if (string.IsNullOrWhiteSpace(pinnedOption.Display))
        {
            return;
        }

        if (!Equals(SelectedVersionOption, pinnedOption))
        {
            SelectedVersionOption = pinnedOption;
        }
    }

    private NotchExportVersionOption ResolvePinnedVersionOption(NotchExportFileTypeOption exportTypeOption)
    {
        if (!NotchExportFileTypeMetadata.TryGetPinnedVersion(exportTypeOption, out var pinnedVersion))
        {
            return default;
        }

        return VersionOptions.FirstOrDefault(option => option.Value == pinnedVersion);
    }
}
