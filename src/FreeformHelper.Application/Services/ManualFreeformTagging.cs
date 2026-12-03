// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>Applies a manual tag to selected regular pad indices and counts the pads touched.</summary>
public static class ManualFreeformTagging
{
    /// <summary>Applies the requested tag, including None to clear it, to selected stable regular pad IDs. Returns the number touched, even if the tag was unchanged; empty selections touch none.</summary>
    public static int Apply(RegularGrid grid, IReadOnlyCollection<int> selectedIndices, FreeformType type)
    {
        var touched = 0;
        if (selectedIndices.Count == 0)
        {
            return touched;
        }

        var selected = selectedIndices.ToHashSet();
        foreach (var pad in grid.Pads)
        {
            if (!selected.Contains(pad.Index))
            {
                continue;
            }

            pad.ApplyFreeform(type);
            touched++;
        }

        return touched;
    }
}
