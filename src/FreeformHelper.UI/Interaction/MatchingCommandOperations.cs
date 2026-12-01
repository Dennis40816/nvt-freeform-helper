// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Interaction;

/// <summary>Connects matching commands to the existing workflow operations.</summary>
internal readonly record struct MatchingCommandOperations(
    Func<Task> MatchAsync,
    Func<Task> AutoDetectFreeformsAsync,
    Action ClearStep1Result,
    Action ClearStep2Result,
    Action<FreeformType> SetFreeformForSelection);
