// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Services;

/// <summary>The action to apply for an initial canvas fit request.</summary>
public enum InitialFitAction
{
    /// <summary>Leave the current canvas fit unchanged.</summary>
    None,
    /// <summary>Fit the canvas using the available geometry now.</summary>
    FitNow,
    /// <summary>Fit the canvas after the next grid build completes.</summary>
    FitAfterNextBuild,
}
