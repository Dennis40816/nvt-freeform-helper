using FreeformHelper.UI.Services;
using Nvt.Core.Progress;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    internal Task RunWithModalLoadingSpinnerAsync(Func<Task> action) =>
        BackgroundOperations.RunWithModalLoadingSpinnerAsync(action);
}

internal sealed partial class BackgroundOperationsViewModel
{
    private static readonly TimeSpan _modalLoadingSpinnerMinVisibleDuration = TimeSpan.FromMilliseconds(120);
    private readonly LoadingScopeCoordinator _modalLoadingSpinnerScope =
        new(YieldCadLoadCanvasOverlayFrameAsync, _modalLoadingSpinnerMinVisibleDuration);

    internal async Task RunWithModalLoadingSpinnerAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        await _modalLoadingSpinnerScope.RunAsync(action, SetModalLoadingSpinnerVisibleAsyncContract);
    }

    private void SetModalLoadingSpinnerVisibleAsyncContract(bool isVisible)
    {
        CadLoadSpinnerDebugState.RecordVmOverlayVisibility(isVisible, "modal-loading");
        IsModalLoadingSpinnerVisible = isVisible;
    }
}
