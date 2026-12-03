// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Notch;

namespace FreeformHelper.Application.Services;

/// <summary>Lists the notch versions that an export can be limited to.</summary>
public static class NotchExportVersionPolicy
{
    /// <summary>One version with its number of rows.</summary>
    /// <param name="Version">The notch algorithm version.</param>
    /// <param name="Count">The number of rows of that version; zero for a pinned version without rows.</param>
    public readonly record struct VersionCount(NotchAlgorithmVersion Version, int Count);

    /// <summary>Counts the rows per version and adds the pinned versions.</summary>
    /// <param name="rowVersions">The version of each row, one entry per row.</param>
    /// <param name="pinnedVersions">Versions to list also without rows. Null entries are skipped.</param>
    /// <returns>One entry per distinct version, in ascending order of the version value.</returns>
    public static IReadOnlyList<VersionCount> BuildCatalog(
        IReadOnlyList<NotchAlgorithmVersion> rowVersions,
        IReadOnlyList<NotchAlgorithmVersion?> pinnedVersions)
    {
        var countsByVersion = rowVersions
            .GroupBy(version => version)
            .ToDictionary(group => group.Key, group => group.Count());
        var versions = new SortedSet<NotchAlgorithmVersion>(countsByVersion.Keys);
        foreach (var pinnedVersion in pinnedVersions)
        {
            if (pinnedVersion.HasValue)
            {
                versions.Add(pinnedVersion.Value);
            }
        }

        var catalog = new List<VersionCount>();
        foreach (var version in versions)
        {
            countsByVersion.TryGetValue(version, out var count);
            catalog.Add(new VersionCount(version, count));
        }

        return catalog;
    }
}
