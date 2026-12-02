namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    internal const string NotchPreviewAutoPlayWorkName = NotchWorkspaceViewModel.NotchPreviewAutoPlayWorkName;

    private void RestartNotchPreviewAutoPlayLoop() => NotchWorkspace.RestartNotchPreviewAutoPlayLoop();

    private void StartNotchPreviewAutoPlayLoop() => NotchWorkspace.StartNotchPreviewAutoPlayLoop();

    private void AdvanceNotchPreviewStageOnce() => NotchWorkspace.AdvanceNotchPreviewStageOnce();

    private void StopNotchPreviewAutoPlayLoop() => NotchWorkspace.StopNotchPreviewAutoPlayLoop();
}
