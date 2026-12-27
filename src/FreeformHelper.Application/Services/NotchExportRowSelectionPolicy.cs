// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Notch;

namespace FreeformHelper.Application.Services;

public static class NotchExportRowSelectionPolicy
{
    public readonly record struct RowChoice(int Ordinal, NotchTableRow Row, bool IsChecked);

    public static bool MatchesVersion(NotchAlgorithmVersion rowVersion, NotchAlgorithmVersion? scope)
    {
        return !scope.HasValue || rowVersion == scope.Value;
    }

    public static bool IsEligible(bool isChecked, NotchAlgorithmVersion rowVersion, NotchAlgorithmVersion? scope)
    {
        return isChecked && MatchesVersion(rowVersion, scope);
    }

    public static NotchToFullCoverageAudit EvaluateCoverage(
        int bucketCount, IReadOnlyList<NotchToFullCoverageGap> expected,
        IEnumerable<NotchTableRow> rows, int? nullValue = null)
    {
        var emitted = rows.SelectMany(NotchDiffIdentityPipeline.EnumerateTransferTargets,
            static (row, target) => (row.IcIndex, row.DiffIndex, target)).ToHashSet();
        var missing = expected.Where(gap => gap.TargetDiffIndex == nullValue ||
            !emitted.Contains((gap.IcIndex, gap.SourceDiffIndex, gap.TargetDiffIndex))).ToArray();
        return new NotchToFullCoverageAudit(bucketCount, expected.Count, expected.Count - missing.Length, missing)
        {
            ExpectedTargets = expected,
        };
    }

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
