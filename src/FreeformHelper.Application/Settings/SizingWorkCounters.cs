// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Settings;

/// <summary>Counts the sizing-matrix work of one <see cref="GridSettings"/> instance.</summary>
internal sealed class SizingWorkCounters
{
    public int MatrixResizes { get; set; }

    public int RowsCopied { get; set; }
}
