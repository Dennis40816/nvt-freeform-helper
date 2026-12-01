// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.Interaction;

/// <summary>Publishes matching state changes through the existing workspace notification path.</summary>
internal readonly record struct MatchingWorkspaceNotifications(Action<string> Changing, Action<string> Changed);
