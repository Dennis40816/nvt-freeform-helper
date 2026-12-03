// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Services;

/// <summary>The selection state of the rows visible through the current search.</summary>
public enum AllLayersState
{
    /// <summary>No visible layer is checked, including when no layers are visible.</summary>
    Unchecked,
    /// <summary>Some visible layers are checked.</summary>
    Indeterminate,
    /// <summary>Every visible layer is checked and at least one is visible.</summary>
    Checked,
}
