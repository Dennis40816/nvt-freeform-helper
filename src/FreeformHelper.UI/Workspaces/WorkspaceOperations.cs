// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.Input;

namespace FreeformHelper.UI.Workspaces;

/// <summary>DXF operations consumed by shell navigation and workflow dispatch.</summary>
internal interface IDxfWorkspace
{
    IAsyncRelayCommand OpenDxfCommand { get; }
    Task AnalyzeIndexMappingAsync();
    void ClearStep4Result();
}

/// <summary>Matching operations consumed by shell navigation and workflow dispatch.</summary>
internal interface IMatchingWorkspace
{
    IAsyncRelayCommand MatchCommand { get; }
    IAsyncRelayCommand AutoDetectFreeformsCommand { get; }
    Task MatchAsync();
    Task AutoDetectFreeformsAsync();
    void ClearStep1Result();
    void ClearStep2Result();
}

/// <summary>Notch operations consumed by shell navigation and workflow dispatch.</summary>
internal interface INotchWorkspace
{
    IAsyncRelayCommand ExportNotchCommand { get; }
    void RefreshStep3Preview();
    void ClearStep3Result();
    void ClearStep5Result();
}
