// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Notch;

namespace FreeformHelper.Application.Services;

/// <summary>Decides which notch rows an export includes.</summary>
public static class NotchExportRowSelectionPolicy
{
    /// <summary>One row offered for export with its selection state.</summary>
    /// <param name="Ordinal">The sort key of the row; selected rows are exported in ascending order of it.</param>
    /// <param name="Row">The notch row.</param>
    /// <param name="IsChecked">Whether the row is checked for export.</param>
    public readonly record struct RowChoice(int Ordinal, NotchTableRow Row, bool IsChecked);

    /// <summary>Tests a row version against the version scope of an export.</summary>
    /// <param name="rowVersion">The version of the row.</param>
    /// <param name="scope">The only version to include, or null for all versions.</param>
    /// <returns>Whether the row version is in the scope.</returns>
    public static bool MatchesVersion(NotchAlgorithmVersion rowVersion, NotchAlgorithmVersion? scope)
    {
        return !scope.HasValue || rowVersion == scope.Value;
    }

    /// <summary>Tests whether an export includes a row.</summary>
    /// <param name="isChecked">Whether the row is checked for export.</param>
    /// <param name="rowVersion">The version of the row.</param>
    /// <param name="scope">The only version to include, or null for all versions.</param>
    /// <returns>Whether the row is checked and its version is in the scope.</returns>
    public static bool IsEligible(bool isChecked, NotchAlgorithmVersion rowVersion, NotchAlgorithmVersion? scope)
    {
        return isChecked && MatchesVersion(rowVersion, scope);
    }

    /// <summary>Builds the table to export from the offered rows.</summary>
    /// <param name="rows">The offered rows.</param>
    /// <param name="scope">The only version to include, or null for all versions.</param>
    /// <param name="diagnostics">The generation warnings for the new table; null gives none.</param>
    /// <returns>A new table with the eligible rows ordered by ordinal. It has no coverage audit and no phase timings.</returns>
    public static NotchTable Build(IReadOnlyList<RowChoice> rows, NotchAlgorithmVersion? scope,
        IReadOnlyList<string>? diagnostics = null)
    {
        var selected = rows
            .Where(row => IsEligible(row.IsChecked, row.Row.Version, scope))
            .OrderBy(row => row.Ordinal)
            .Select(row => row.Row)
            .ToList();
        return new NotchTable(selected, diagnostics: diagnostics);
    }
}
