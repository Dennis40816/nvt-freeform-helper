// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.ViewModels;

public sealed partial class NotchWorkspaceViewModel
{
    // The notch snapshot is owned and accessed only on the UI thread.
    private readonly UiNotchOperationState _notchOperationState = new();

    internal void BeginNotchOperationBusyScope()
        => _notchOperationState.BeginBusyScope(value => IsNotchExporting = value);

    internal void EndNotchOperationBusyScope()
        => _notchOperationState.EndBusyScope(value => IsNotchExporting = value);

    /// <summary>
    /// Gets or sets a value indicating whether notch export is currently running.
    /// </summary>
    public bool IsNotchExporting
    {
        get => _notchOperationState.Current.IsBusy;
        set
        {
            if (EqualityComparer<bool>.Default.Equals(_notchOperationState.Current.IsBusy, value))
            {
                return;
            }

            OnPropertyChanging(nameof(IsNotchExporting));
            _notchOperationState.SetBusy(value);
            OnPropertyChanged(nameof(ShouldShowNotchExportProgress));
            OnPropertyChanged(nameof(IsNotchExporting));
        }
    }
    /// <summary>
    /// Gets or sets notch export progress value in range [0,1].
    /// </summary>
    public double NotchExportProgress
    {
        get => _notchOperationState.Current.Progress;
        set
        {
            if (EqualityComparer<double>.Default.Equals(_notchOperationState.Current.Progress, value))
            {
                return;
            }

            OnPropertyChanging(nameof(NotchExportProgress));
            _notchOperationState.SetProgress(value);
            OnPropertyChanged(nameof(ShouldShowNotchExportProgress));
            OnPropertyChanged(nameof(NotchExportProgress));
        }
    }
    /// <summary>
    /// Gets a value indicating whether Step 5 export progress UI should be visible.
    /// Hidden once progress reaches completion even if command cleanup is still finishing.
    /// </summary>
    public bool ShouldShowNotchExportProgress => IsNotchExporting && NotchExportProgress < 0.9999;
    /// <summary>
    /// Gets or sets current notch export progress text.
    /// </summary>
    public string NotchExportProgressText
    {
        get => _notchOperationState.Current.Text;
        set
        {
            if (EqualityComparer<string>.Default.Equals(_notchOperationState.Current.Text, value))
            {
                return;
            }

            OnPropertyChanging(nameof(NotchExportProgressText));
            _notchOperationState.SetText(value);
            OnPropertyChanged(nameof(NotchExportProgressText));
        }
    }
}
