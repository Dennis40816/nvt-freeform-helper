// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Services;

/// <summary>Owns ordered layers, selection and search for one export dialog.</summary>
/// <remarks>UI thread only: the caller serializes changes to selection and query.</remarks>
public sealed class LayerSelectionModel
{
    private readonly HashSet<string> _names;
    private readonly HashSet<string> _checkedNames = new(StringComparer.Ordinal);

    /// <summary>Snapshots layers in input order and checks known initial names using exact matching. Null initial names leave every layer unchecked.</summary>
    public LayerSelectionModel(IEnumerable<LayerListEntry> entries, IEnumerable<string>? initiallyChecked)
    {
        ArgumentNullException.ThrowIfNull(entries);
        Entries = Array.AsReadOnly(entries.ToArray());
        _names = Entries.Select(entry => entry.Name).ToHashSet(StringComparer.Ordinal);
        if (initiallyChecked is not null)
        {
            foreach (string name in initiallyChecked)
            {
                SetChecked(name, true);
            }
        }
    }

    /// <summary>All layer entries in their original order.</summary>
    public IReadOnlyList<LayerListEntry> Entries { get; }

    /// <summary>The current search text; empty text shows all entries.</summary>
    public string Query { get; private set; } = string.Empty;

    /// <summary>Entries matching the current search terms, in original order.</summary>
    public IReadOnlyList<LayerListEntry> VisibleEntries
    {
        get
        {
            var terms = LayerListSearch.ParseTerms(Query);
            return Array.AsReadOnly(Entries.Where(entry => LayerListSearch.Matches(entry.Name, terms)).ToArray());
        }
    }

    /// <summary>The total number of entries before filtering.</summary>
    public int TotalCount => Entries.Count;

    /// <summary>The number of checked names, including layers hidden by search.</summary>
    public int CheckedCount => _checkedNames.Count;

    /// <summary>Checked layer names in original entry order.</summary>
    public IReadOnlyList<string> CheckedNames =>
        Array.AsReadOnly(Entries.Where(entry => IsChecked(entry.Name)).Select(entry => entry.Name).ToArray());

    /// <summary>The aggregate checked state of visible entries only. No visible entries yields Unchecked.</summary>
    public AllLayersState AllLayersState
    {
        get
        {
            var visible = VisibleEntries;
            int count = visible.Count(entry => IsChecked(entry.Name));
            return count == 0 ? AllLayersState.Unchecked
                : count == visible.Count ? AllLayersState.Checked : AllLayersState.Indeterminate;
        }
    }

    /// <summary>Returns whether the exact layer name is checked.</summary>
    public bool IsChecked(string name) => _checkedNames.Contains(name);

    /// <summary>Changes a known exact layer name and returns whether the selection changed. Unknown names are ignored.</summary>
    public bool SetChecked(string name, bool isChecked) =>
        _names.Contains(name) && (isChecked ? _checkedNames.Add(name) : _checkedNames.Remove(name));

    /// <summary>Sets the search text; null is treated as empty.</summary>
    public void SetQuery(string? query) => Query = query ?? string.Empty;

    /// <summary>Checks every currently visible layer, preserving hidden selections.</summary>
    public void CheckAllVisible()
    {
        foreach (var entry in VisibleEntries)
        {
            SetChecked(entry.Name, true);
        }
    }

    /// <summary>Unchecks every currently visible layer, preserving hidden selections.</summary>
    public void UncheckAllVisible()
    {
        foreach (var entry in VisibleEntries)
        {
            SetChecked(entry.Name, false);
        }
    }

    /// <summary>Unchecks all visible layers when all are checked; otherwise checks them all.</summary>
    public void ToggleAllVisible()
    {
        if (AllLayersState == AllLayersState.Checked)
        {
            UncheckAllVisible();
        }
        else
        {
            CheckAllVisible();
        }
    }
}
