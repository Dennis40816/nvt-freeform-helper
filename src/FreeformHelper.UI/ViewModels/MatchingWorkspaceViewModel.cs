// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns the canvas overlap links for one matching workspace.</summary>
internal sealed class MatchingWorkspaceViewModel(MatchingWorkspaceNotifications notifications)
{
    private IReadOnlyList<PadMatchLink> _matchLinksForCanvas = Array.Empty<PadMatchLink>();

    public IReadOnlyList<PadMatchLink> MatchLinksForCanvas
    {
        get => _matchLinksForCanvas;
        set
        {
            if (EqualityComparer<IReadOnlyList<PadMatchLink>>.Default.Equals(_matchLinksForCanvas, value))
            {
                return;
            }

            notifications.Changing(nameof(MatchLinksForCanvas));
            _matchLinksForCanvas = value;
            notifications.Changed(nameof(MatchLinksForCanvas));
        }
    }
}
