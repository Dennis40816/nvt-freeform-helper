// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.ViewModels.Interaction;

/// <summary>Connects the matching child to the existing rebuild request queue and its idle signal.</summary>
internal readonly record struct GridRebuildOperations(
    Func<bool, Task> RequestAsync,
    Func<Task> WaitForIdleAsync);
