// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.ComponentModel;

namespace FreeformHelper.UI.ViewModels;

/// <summary>Owns Notch validation display state and the existing workspace command instances.</summary>
public sealed partial class NotchWorkspaceViewModel : ObservableObject
{
    internal NotchCommands Commands { get; set; } = null!;
}
