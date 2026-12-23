using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FreeformHelper.UI.Services;
using Nvt.Core.Avalonia.Icons;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfEditChangeListEntry : ObservableObject
{
    public DxfEditChangeListEntry(
        DxfEditChangeKind kind,
        int cadPadId,
        int? focusCadPadId,
        string cadName,
        string statusText,
        string currentLayerText,
        string listDetailText,
        string detailText,
        string actionGlyph,
        string actionLabel,
        string actionHint,
        bool canFocus,
        bool canApply)
    {
        Kind = kind;
        CadPadId = cadPadId;
        FocusCadPadId = focusCadPadId;
        CadName = cadName;
        StatusText = statusText;
        CurrentLayerText = currentLayerText;
        ListDetailText = listDetailText;
        DetailText = detailText;
        ActionGlyph = actionGlyph;
        ActionLabel = actionLabel;
        ActionHint = actionHint;
        CanFocus = canFocus;
        CanApply = canApply;
    }

    public DxfEditChangeKind Kind { get; }
    public int CadPadId { get; }
    public int? FocusCadPadId { get; }
    public string CadName { get; }
    public string StatusText { get; }
    public string CurrentLayerText { get; }
    public string ListDetailText { get; }
    public string DetailText { get; }
    public string ActionGlyph { get; }
    public string ActionLabel { get; }
    public string ActionHint { get; }
    public bool CanFocus { get; }
    public bool CanApply { get; }
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _isInspectorSelected;
    public string RowTitleText => string.IsNullOrWhiteSpace(CadName) ? $"CAD {CadPadId}" : $"CAD {CadPadId} · {CadName}";
    public string RowStatusText => $"{StatusText} · {CurrentLayerText}";
    public string KindDisplayText => DxfEditChangeListViewModel.GetKindDisplayText(Kind);
}

public sealed partial class DxfEditChangeListViewModel : ObservableObject
{
    private readonly ObservableCollection<DxfEditChangeListEntry> _rows = new();
    private readonly Func<List<DxfEditChangeListEntry>> _entryLoader;
    private readonly Action<DxfEditChangeListEntry> _focusEntry;
    private readonly Action<DxfEditChangeListEntry> _applyEntry;
    private readonly string _restoreSelectedDuplicateGlyph = NvtIcons.Undo;
    private readonly string _rehideSelectedDuplicateGlyph = NvtIcons.VisibilityOff;
    private IReadOnlyList<DxfEditChangeListEntry> _allEntries = Array.Empty<DxfEditChangeListEntry>();
    private readonly string _titleText = "DXF edit details";
    private readonly string _subtitleText = "Review modified CAD pads and apply scoped actions.";

    public DxfEditChangeListViewModel(
        DxfEditChangeKind initialKind,
        Func<List<DxfEditChangeListEntry>> entryLoader,
        Action<DxfEditChangeListEntry> focusEntry,
        Action<DxfEditChangeListEntry> applyEntry)
    {
        _entryLoader = entryLoader;
        _focusEntry = focusEntry;
        _applyEntry = applyEntry;
        Rows = new ReadOnlyObservableCollection<DxfEditChangeListEntry>(_rows);
        SetHiddenKindCommand = Editing.Create(() => SelectedKind = DxfEditChangeKind.Hidden);
        SetDuplicateKindCommand = Editing.Create(() => SelectedKind = DxfEditChangeKind.Duplicate);
        SetCombinedKindCommand = Editing.Create(() => SelectedKind = DxfEditChangeKind.Combined);
        SetMovedKindCommand = Editing.Create(() => SelectedKind = DxfEditChangeKind.Moved);
        SetRotatedKindCommand = Editing.Create(() => SelectedKind = DxfEditChangeKind.Rotated);
        RefreshCommand = Editing.Create(RefreshEntries);
        ApplySelectedEntriesCommand = Editing.Create(ApplySelectedEntries, () => CanApplySelectedEntries);
        RestoreSelectedDuplicateEntriesCommand = Editing.Create(RestoreSelectedDuplicateEntries, () => CanRestoreSelectedDuplicateEntries);
        RehideSelectedDuplicateEntriesCommand = Editing.Create(RehideSelectedDuplicateEntries, () => CanRehideSelectedDuplicateEntries);
        FocusSelectedEntryCommand = Editing.Create(FocusSelectedEntry, () => SelectedEntry?.CanFocus == true);
        ApplySelectedEntryCommand = Editing.Create(ApplySelectedEntry, () => SelectedEntry?.CanApply == true);
        SelectEntryCommand = Editing.Create<DxfEditChangeListEntry?>(SelectEntry);
        CloseCommand = new RelayCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
        SelectedKind = initialKind;
        RefreshEntries();
    }

    public ProjectEditingCommands Editing { get; } = new();

    public event EventHandler? CloseRequested;

    public ReadOnlyObservableCollection<DxfEditChangeListEntry> Rows { get; }
    public IRelayCommand SetHiddenKindCommand { get; }
    public IRelayCommand SetDuplicateKindCommand { get; }
    public IRelayCommand SetCombinedKindCommand { get; }
    public IRelayCommand SetMovedKindCommand { get; }
    public IRelayCommand SetRotatedKindCommand { get; }
    public IRelayCommand RefreshCommand { get; }
    public IRelayCommand ApplySelectedEntriesCommand { get; }
    public IRelayCommand RestoreSelectedDuplicateEntriesCommand { get; }
    public IRelayCommand RehideSelectedDuplicateEntriesCommand { get; }
    public IRelayCommand FocusSelectedEntryCommand { get; }
    public IRelayCommand ApplySelectedEntryCommand { get; }
    public IRelayCommand<DxfEditChangeListEntry?> SelectEntryCommand { get; }
    public IRelayCommand CloseCommand { get; }

    [ObservableProperty] private DxfEditChangeKind _selectedKind;
    [ObservableProperty] private DxfEditChangeListEntry? _selectedEntry;

    public int HiddenCount => CountEntries(DxfEditChangeKind.Hidden);
    public int DuplicateCount => CountEntries(DxfEditChangeKind.Duplicate);
    public int CombinedCount => CountEntries(DxfEditChangeKind.Combined);
    public int MovedCount => CountEntries(DxfEditChangeKind.Moved);
    public int RotatedCount => CountEntries(DxfEditChangeKind.Rotated);
    public int SelectedVisibleCount => Rows.Count(static row => row.IsSelected);

    public string TitleText => _titleText;
    public string SubtitleText => _subtitleText;
    public bool IsHiddenKindSelected => SelectedKind == DxfEditChangeKind.Hidden;
    public bool IsDuplicateKindSelected => SelectedKind == DxfEditChangeKind.Duplicate;
    public bool IsCombinedKindSelected => SelectedKind == DxfEditChangeKind.Combined;
    public bool IsMovedKindSelected => SelectedKind == DxfEditChangeKind.Moved;
    public bool IsRotatedKindSelected => SelectedKind == DxfEditChangeKind.Rotated;
    public bool HasRows => Rows.Count > 0;
    public bool HasNoRows => !HasRows;
    public bool AreAllVisibleRowsSelected
    {
        get => Rows.Count > 0 && Rows.All(static row => row.IsSelected);
        set => SetVisibleRowsSelection(value);
    }
    public bool IsDuplicateBulkMode => SelectedKind == DxfEditChangeKind.Duplicate;
    public bool IsSingleActionBulkMode => !IsDuplicateBulkMode;
    // Enabled only when a checked row can really be applied, so the button never stays on while Apply does nothing.
    public bool CanApplySelectedEntries => IsSingleActionBulkMode && GetApplicableSelectedRows().Count > 0;
    public bool CanRestoreSelectedDuplicateEntries => GetSelectedVisibleRows().Any(IsRestorableDuplicate);
    public bool CanRehideSelectedDuplicateEntries => GetSelectedVisibleRows().Any(IsRehidableDuplicate);
    public string VisibleRowsSummaryText => $"Showing {Rows.Count} rows";
    public string SelectedVisibleRowsSummaryText => $"{SelectedVisibleCount} checked";
    public string SummaryText => $"Hidden {HiddenCount} · Duplicate {DuplicateCount} · Merged {CombinedCount} · Moved {MovedCount} · Rotated {RotatedCount}";
    public string SelectedRowHeaderText => SelectedEntry?.RowTitleText ?? "No DXF edit selected.";
    public string SelectedRowStatusText => SelectedEntry?.RowStatusText ?? "-";
    public string SelectedRowDetailText => SelectedEntry?.DetailText ?? "-";
    public string SelectedRowActionText => SelectedEntry?.ActionHint ?? "-";
    public string SelectedRowActionLabelText => SelectedEntry?.ActionLabel ?? "-";
    public bool CanFocusSelectedEntry => SelectedEntry?.CanFocus == true;
    public bool CanApplySelectedEntry => SelectedEntry?.CanApply == true;
    public string BulkActionGlyph => SelectedKind switch
    {
        DxfEditChangeKind.Hidden => NvtIcons.Undo,
        DxfEditChangeKind.Combined => NvtIcons.CallSplit,
        DxfEditChangeKind.Moved => NvtIcons.DriveFileMove,
        DxfEditChangeKind.Rotated => NvtIcons.Undo,
        _ => NvtIcons.Edit,
    };
    public string RestoreSelectedDuplicateGlyph => _restoreSelectedDuplicateGlyph;
    public string RehideSelectedDuplicateGlyph => _rehideSelectedDuplicateGlyph;
    public string BulkActionText => SelectedKind switch
    {
        DxfEditChangeKind.Hidden => "Restore selected",
        DxfEditChangeKind.Combined => "Clear selected groups",
        DxfEditChangeKind.Moved => "Restore selected layers",
        DxfEditChangeKind.Rotated => "Restore selected geometry",
        _ => "Apply selected",
    };
    internal static string GetKindDisplayText(DxfEditChangeKind kind)
    {
        return kind switch
        {
            DxfEditChangeKind.Hidden => "Hidden",
            DxfEditChangeKind.Duplicate => "Duplicate",
            DxfEditChangeKind.Combined => "Merged",
            DxfEditChangeKind.Moved => "Moved",
            DxfEditChangeKind.Rotated => "Rotated",
            _ => "Changed",
        };
    }

    private void RefreshEntries()
    {
        foreach (var entry in _allEntries.OfType<INotifyPropertyChanged>())
        {
            entry.PropertyChanged -= OnEntryPropertyChanged;
        }

        var selectedEntryKeys = _allEntries
            .Where(static entry => entry.IsSelected)
            .Select(static entry => (entry.Kind, entry.CadPadId))
            .ToHashSet();
        _allEntries = _entryLoader()
            .OrderBy(static entry => entry.CadPadId)
            .ThenBy(static entry => entry.Kind)
            .ToList();
        foreach (var entry in _allEntries)
        {
            entry.IsSelected = selectedEntryKeys.Contains((entry.Kind, entry.CadPadId));
            entry.PropertyChanged += OnEntryPropertyChanged;
        }

        RebuildVisibleRows();
    }

    private void RebuildVisibleRows()
    {
        var previousCadId = SelectedEntry?.CadPadId;
        var visibleEntries = _allEntries
            .Where(entry => entry.Kind == SelectedKind)
            .ToList();

        _rows.Clear();
        foreach (var entry in visibleEntries)
        {
            _rows.Add(entry);
        }

        SelectedEntry = visibleEntries.FirstOrDefault(entry => entry.CadPadId == previousCadId)
            ?? visibleEntries.FirstOrDefault();

        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(HasNoRows));
        OnPropertyChanged(nameof(AreAllVisibleRowsSelected));
        OnPropertyChanged(nameof(VisibleRowsSummaryText));
        OnPropertyChanged(nameof(SelectedVisibleRowsSummaryText));
        OnPropertyChanged(nameof(SummaryText));
        // Category counts follow the entry list, not the check marks, so a selection change does not re-read them.
        OnPropertyChanged(nameof(HiddenCategoryText));
        OnPropertyChanged(nameof(DuplicateCategoryText));
        OnPropertyChanged(nameof(CombinedCategoryText));
        OnPropertyChanged(nameof(MovedCategoryText));
        OnPropertyChanged(nameof(RotatedCategoryText));
        OnPropertyChanged(nameof(IsHiddenKindSelected));
        OnPropertyChanged(nameof(IsDuplicateKindSelected));
        OnPropertyChanged(nameof(IsCombinedKindSelected));
        OnPropertyChanged(nameof(IsMovedKindSelected));
        OnPropertyChanged(nameof(IsRotatedKindSelected));
        OnPropertyChanged(nameof(IsDuplicateBulkMode));
        OnPropertyChanged(nameof(IsSingleActionBulkMode));
        UpdateSelectionSummary();
    }

    private void SetVisibleRowsSelection(bool selected)
    {
        foreach (var entry in Rows)
        {
            entry.IsSelected = selected;
        }
    }

    private void ApplySelectedEntries()
    {
        var selectedRows = GetApplicableSelectedRows();
        if (selectedRows.Count == 0)
        {
            return;
        }

        foreach (var entry in selectedRows)
        {
            _applyEntry(entry);
        }

        RefreshEntries();
    }

    private void RestoreSelectedDuplicateEntries()
    {
        ApplySelectedEntries(IsRestorableDuplicate);
    }

    private void RehideSelectedDuplicateEntries()
    {
        ApplySelectedEntries(IsRehidableDuplicate);
    }

    private void ApplySelectedEntries(Func<DxfEditChangeListEntry, bool> predicate)
    {
        var selectedRows = GetApplicableSelectedRows(predicate);
        if (selectedRows.Count == 0)
        {
            return;
        }

        foreach (var entry in selectedRows)
        {
            _applyEntry(entry);
        }

        RefreshEntries();
    }

    private List<DxfEditChangeListEntry> GetSelectedVisibleRows()
    {
        return Rows
            .Where(static row => row.IsSelected)
            .ToList();
    }

    private List<DxfEditChangeListEntry> GetApplicableSelectedRows(Func<DxfEditChangeListEntry, bool>? predicate = null)
    {
        return GetSelectedVisibleRows()
            .Where(row => row.CanApply && (predicate is null || predicate(row)))
            .ToList();
    }

    private static bool IsRestorableDuplicate(DxfEditChangeListEntry row)
    {
        return row.Kind == DxfEditChangeKind.Duplicate && row.ActionLabel == "Restore";
    }

    private static bool IsRehidableDuplicate(DxfEditChangeListEntry row)
    {
        return row.Kind == DxfEditChangeKind.Duplicate && row.ActionLabel == "Hide again";
    }

    private int CountEntries(DxfEditChangeKind kind) => _allEntries.Count(entry => entry.Kind == kind);

    private void UpdateSelectionSummary()
    {
        OnPropertyChanged(nameof(AreAllVisibleRowsSelected));
        OnPropertyChanged(nameof(SelectedVisibleRowsSummaryText));
        UpdateBulkActionState();
    }

    private void UpdateBulkActionState()
    {
        NotifyPresentationChanged();
        OnPropertyChanged(nameof(CanApplySelectedEntries));
        OnPropertyChanged(nameof(CanRestoreSelectedDuplicateEntries));
        OnPropertyChanged(nameof(CanRehideSelectedDuplicateEntries));
        ApplySelectedEntriesCommand.NotifyCanExecuteChanged();
        RestoreSelectedDuplicateEntriesCommand.NotifyCanExecuteChanged();
        RehideSelectedDuplicateEntriesCommand.NotifyCanExecuteChanged();
    }

    private void OnEntryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DxfEditChangeListEntry.IsSelected))
        {
            UpdateSelectionSummary();
        }
    }

    private void FocusSelectedEntry()
    {
        if (SelectedEntry is null || !SelectedEntry.CanFocus)
        {
            return;
        }

        _focusEntry(SelectedEntry);
    }

    private void ApplySelectedEntry()
    {
        if (SelectedEntry is null || !SelectedEntry.CanApply)
        {
            return;
        }

        _applyEntry(SelectedEntry);
        RefreshEntries();
    }

    private void SelectEntry(DxfEditChangeListEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        SelectedEntry = entry;
    }

    partial void OnSelectedKindChanged(DxfEditChangeKind value)
    {
        RebuildVisibleRows();
    }

    partial void OnSelectedEntryChanged(DxfEditChangeListEntry? value)
    {
        foreach (var entry in _allEntries)
        {
            entry.IsInspectorSelected = ReferenceEquals(entry, value);
        }

        OnPropertyChanged(nameof(SelectedRowHeaderText));
        OnPropertyChanged(nameof(HasSelectedEntry));
        OnPropertyChanged(nameof(SelectedRowStatusText));
        OnPropertyChanged(nameof(SelectedRowDetailText));
        OnPropertyChanged(nameof(SelectedRowActionText));
        OnPropertyChanged(nameof(SelectedRowActionLabelText));
        OnPropertyChanged(nameof(CanFocusSelectedEntry));
        OnPropertyChanged(nameof(CanApplySelectedEntry));
        FocusSelectedEntryCommand.NotifyCanExecuteChanged();
        ApplySelectedEntryCommand.NotifyCanExecuteChanged();
    }
}
