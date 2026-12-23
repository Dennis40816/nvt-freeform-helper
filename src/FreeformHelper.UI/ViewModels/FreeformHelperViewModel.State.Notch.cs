using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Settings;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    // Notch settings
    // The sixteen notch algorithm settings are stored once. The properties below forward to the
    // record and raise the same notifications and callbacks as the stored properties they replaced.
    private NotchAlgorithmSettings _notchAlgorithm
    {
        get => _calculationAndPreview.NotchAlgorithm;
        set => _calculationAndPreview.NotchAlgorithm = value;
    }

    private void SetStored<T>(T current, T value, Action<T> write,
        Action<T>? beforeChanging = null, Action<T>? written = null, [CallerMemberName] string property = "") =>
        OwnerProperty.Set(current, value, write, property, OnPropertyChanging, OnPropertyChanged, beforeChanging, written);

    private bool KeepsAnExportVersion(bool enableV21, bool enableV22)
    {
        if (_isLoadingSettings || NotchSettings.HasEnabledVersion(enableV21, enableV22))
        {
            return true;
        }

        SetStatus("Keep at least one export version enabled.");
        return false;
    }

    /// <summary>
    /// Gets or sets a value indicating whether Notch Algorithm Version 2.1 is enabled.
    /// </summary>
    public bool EnableV21
    {
        get => _notchAlgorithm.EnableV21;
        set
        {
            if (value != EnableV21 && !KeepsAnExportVersion(value, EnableV22))
            {
                return;
            }

            SetStored(EnableV21, value, v => _notchAlgorithm = _notchAlgorithm with { EnableV21 = v }, OnEnableV21Changing);
        }
    }

    partial void OnEnableV21Changing(bool value);

    /// <summary>
    /// Gets or sets a value indicating whether Notch 2.2 output path is enabled.
    /// (Internally mapped to enum value 30 for compatibility.)
    /// </summary>
    public bool EnableV22
    {
        get => _notchAlgorithm.EnableV22;
        set
        {
            if (value != EnableV22 && !KeepsAnExportVersion(EnableV21, value))
            {
                return;
            }

            SetStored(EnableV22, value, v => _notchAlgorithm = _notchAlgorithm with { EnableV22 = v }, OnEnableV22Changing);
        }
    }

    partial void OnEnableV22Changing(bool value);

    /// <summary>
    /// Gets or sets the null value used in notch tables.
    /// </summary>
    public decimal NullValue
    {
        get => _notchAlgorithm.NullValue;
        set => SetStored(NullValue, value,
            v => _notchAlgorithm = _notchAlgorithm with { NullValue = v }, OnNullValueChanging);
    }

    partial void OnNullValueChanging(decimal value);

    /// <summary>
    /// Gets or sets the v2.1 threshold gate in Q7 (/128).
    /// </summary>
    public decimal NotchThresholdQ7
    {
        get => _notchAlgorithm.NotchThresholdQ7;
        set => SetStored(NotchThresholdQ7, value,
            v => _notchAlgorithm = _notchAlgorithm with { NotchThresholdQ7 = v }, OnNotchThresholdQ7Changing, OnNotchThresholdQ7Changed);
    }

    partial void OnNotchThresholdQ7Changing(decimal value);

    partial void OnNotchThresholdQ7Changed(decimal value);

    /// <summary>
    /// Gets or sets the v2.2 threshold gate in percent.
    /// </summary>
    public decimal NotchThresholdPercent
    {
        get => _notchAlgorithm.NotchThresholdPercent;
        set => SetStored(NotchThresholdPercent, value,
            v => _notchAlgorithm = _notchAlgorithm with { NotchThresholdPercent = v }, OnNotchThresholdPercentChanging, OnNotchThresholdPercentChanged);
    }

    partial void OnNotchThresholdPercentChanging(decimal value);

    partial void OnNotchThresholdPercentChanged(decimal value);

    /// <summary>
    /// Gets or sets a value indicating whether v2.2 threshold should be linked to v2.1 threshold.
    /// </summary>
    public bool LinkNotchThresholds
    {
        get => _notchAlgorithm.LinkNotchThresholds;
        set => SetStored(LinkNotchThresholds, value,
            v => _notchAlgorithm = _notchAlgorithm with { LinkNotchThresholds = v }, OnLinkNotchThresholdsChanging, OnLinkNotchThresholdsChanged);
    }

    partial void OnLinkNotchThresholdsChanging(bool value);

    partial void OnLinkNotchThresholdsChanged(bool value);

    /// <summary>
    /// Gets or sets a value indicating whether Notch 2.2 To Regular compensation is enabled.
    /// </summary>
    public bool EnableToRegular
    {
        get => _notchAlgorithm.EnableToRegular;
        set => SetStored(EnableToRegular, value,
            v => _notchAlgorithm = _notchAlgorithm with { EnableToRegular = v }, OnEnableToRegularChanging, OnEnableToRegularChanged);
    }

    partial void OnEnableToRegularChanging(bool value);

    partial void OnEnableToRegularChanged(bool value);

    /// <summary>
    /// Gets or sets a value indicating whether Notch 2.2 To Full compensation is enabled.
    /// </summary>
    public bool EnableToFull
    {
        get => _notchAlgorithm.EnableToFull;
        set => SetStored(EnableToFull, value,
            v => _notchAlgorithm = _notchAlgorithm with { EnableToFull = v }, OnEnableToFullChanging, OnEnableToFullChanged);
    }

    partial void OnEnableToFullChanging(bool value);

    partial void OnEnableToFullChanged(bool value);

    /// <summary>
    /// Gets or sets strict overlap threshold (%) used by Notch 2.2 multi-owner gating.
    /// Example: 0.1 means overlap must exceed 0.1% of regular area to count as owner.
    /// </summary>
    public decimal ToFullStrictOverlapPercent
    {
        get => _notchAlgorithm.ToFullStrictOverlapPercent;
        set => SetStored(ToFullStrictOverlapPercent, value,
            v => _notchAlgorithm = _notchAlgorithm with { ToFullStrictOverlapPercent = v }, OnToFullStrictOverlapPercentChanging, OnToFullStrictOverlapPercentChanged);
    }

    partial void OnToFullStrictOverlapPercentChanging(decimal value);

    partial void OnToFullStrictOverlapPercentChanged(decimal value);

    /// <summary>
    /// Gets or sets whether Step3 should use split To Full rule engine path.
    /// </summary>
    public bool EnableToFullRuleEngine
    {
        get => _notchAlgorithm.EnableToFullRuleEngine;
        set => SetStored(EnableToFullRuleEngine, value,
            v => _notchAlgorithm = _notchAlgorithm with { EnableToFullRuleEngine = v }, written: OnEnableToFullRuleEngineChanged);
    }

    partial void OnEnableToFullRuleEngineChanged(bool value);

    /// <summary>
    /// Gets or sets whether Step3 should keep per-regular To Full rule trace entries.
    /// </summary>
    public bool EnableToFullRuleTrace
    {
        get => _notchAlgorithm.EnableToFullRuleTrace;
        set => SetStored(EnableToFullRuleTrace, value,
            v => _notchAlgorithm = _notchAlgorithm with { EnableToFullRuleTrace = v }, written: OnEnableToFullRuleTraceChanged);
    }

    partial void OnEnableToFullRuleTraceChanged(bool value);

    /// <summary>
    /// Gets or sets whether Step3 caps virtual To Full area before it contributes to gain/allocation.
    /// </summary>
    public bool EnableBoundaryVirtualAreaCap
    {
        get => _notchAlgorithm.EnableBoundaryVirtualAreaCap;
        set => SetStored(EnableBoundaryVirtualAreaCap, value,
            v => _notchAlgorithm = _notchAlgorithm with { EnableBoundaryVirtualAreaCap = v }, written: OnEnableBoundaryVirtualAreaCapChanged);
    }

    partial void OnEnableBoundaryVirtualAreaCapChanged(bool value);

    /// <summary>
    /// Gets or sets maximum virtual To Full area as a percent of the inside overlap area.
    /// </summary>
    public decimal BoundaryVirtualAreaCapPercent
    {
        get => _notchAlgorithm.BoundaryVirtualAreaCapPercent;
        set => SetStored(BoundaryVirtualAreaCapPercent, value,
            v => _notchAlgorithm = _notchAlgorithm with { BoundaryVirtualAreaCapPercent = v }, written: OnBoundaryVirtualAreaCapPercentChanged);
    }

    partial void OnBoundaryVirtualAreaCapPercentChanged(decimal value);

    /// <summary>
    /// Gets or sets whether Step3 caps target-side coverage after CurrentGain row selection.
    /// </summary>
    public bool EnableTargetCoverageGuard
    {
        get => _notchAlgorithm.EnableTargetCoverageGuard;
        set => SetStored(EnableTargetCoverageGuard, value,
            v => _notchAlgorithm = _notchAlgorithm with { EnableTargetCoverageGuard = v }, written: OnEnableTargetCoverageGuardChanged);
    }

    partial void OnEnableTargetCoverageGuardChanged(bool value);

    /// <summary>
    /// Gets or sets the maximum target-side coverage percent for uniform-field safety.
    /// </summary>
    public decimal TargetCoverageCapPercent
    {
        get => _notchAlgorithm.TargetCoverageCapPercent;
        set => SetStored(TargetCoverageCapPercent, value,
            v => _notchAlgorithm = _notchAlgorithm with { TargetCoverageCapPercent = v }, written: OnTargetCoverageCapPercentChanged);
    }

    partial void OnTargetCoverageCapPercentChanged(decimal value);

    /// <summary>
    /// Gets or sets selected Step3 notch compensation model option.
    /// </summary>
    [ObservableProperty] private NotchCompensationModelOption _selectedNotchCompensationModelOption;
    /// <summary>
    /// Gets or sets selected file type used by Step 5 export.
    /// </summary>
    public NotchExportFileTypeOption SelectedNotchExportFileTypeOption
    {
        get => NotchWorkspace.SelectedNotchExportFileTypeOption;
        set => NotchWorkspace.SelectedNotchExportFileTypeOption = value;
    }

    partial void OnSelectedNotchExportFileTypeOptionChanged(NotchExportFileTypeOption value);

    /// <summary>
    /// Gets or sets selected C-export profile used by Step 5 C initializer export.
    /// </summary>
    public NotchExportProfileOption SelectedNotchExportProfileOption
    {
        get => NotchWorkspace.SelectedNotchExportProfileOption;
        set => NotchWorkspace.SelectedNotchExportProfileOption = value;
    }

    partial void OnSelectedNotchExportProfileOptionChanged(NotchExportProfileOption value);

    /// <summary>
    /// Gets or sets the latest notch export summary (Step 5 result).
    /// </summary>
    public string NotchExportSummary
    {
        get => NotchWorkspace.NotchExportSummary;
        set => NotchWorkspace.NotchExportSummary = value;
    }
    /// <summary>Gets or sets whether a Notch operation is running.</summary>
    public bool IsNotchExporting
    {
        get => NotchWorkspace.IsNotchExporting;
        set => NotchWorkspace.IsNotchExporting = value;
    }

    /// <summary>Gets or sets Notch generation or export progress.</summary>
    public double NotchExportProgress
    {
        get => NotchWorkspace.NotchExportProgress;
        set => NotchWorkspace.NotchExportProgress = value;
    }

    /// <summary>Gets whether Step 5 progress is visible.</summary>
    public bool ShouldShowNotchExportProgress => NotchWorkspace.ShouldShowNotchExportProgress;

    /// <summary>Gets or sets the current Notch progress text.</summary>
    public string NotchExportProgressText
    {
        get => NotchWorkspace.NotchExportProgressText;
        set => NotchWorkspace.NotchExportProgressText = value;
    }

    /// <summary>
    /// Gets or sets target REG id used by Step 6 validation quick trace.
    /// </summary>
    public decimal NotchValidationRegularPadId
    {
        get => NotchWorkspace.NotchValidationRegularPadId;
        set => NotchWorkspace.NotchValidationRegularPadId = value;
    }

    /// <summary>
    /// Gets or sets quick trace summary text for Step 6 validation.
    /// </summary>
    public string NotchValidationSummaryText
    {
        get => NotchWorkspace.NotchValidationSummaryText;
        set => NotchWorkspace.NotchValidationSummaryText = value;
    }

    /// <summary>
    /// Gets or sets merged validation rows for Step 6 quick trace.
    /// </summary>
    public ObservableCollection<NotchValidationDisplayItem> NotchValidationItems
    {
        get => NotchWorkspace.NotchValidationItems;
        set => NotchWorkspace.NotchValidationItems = value;
    }
    /// <summary>
    /// Gets direct row count for Step 6 validation.
    /// </summary>
    public int NotchValidationDirectCount => NotchWorkspace.NotchValidationDirectCount;
    /// <summary>
    /// Gets incoming row count for Step 6 validation.
    /// </summary>
    public int NotchValidationIncomingCount => NotchWorkspace.NotchValidationIncomingCount;
    /// <summary>
    /// Gets outgoing row count for Step 6 validation.
    /// </summary>
    public int NotchValidationOutgoingCount => NotchWorkspace.NotchValidationOutgoingCount;
    /// <summary>
    /// Gets a value indicating whether Step 6 merged validation list contains rows.
    /// </summary>
    public bool HasNotchValidationItems => NotchWorkspace.HasNotchValidationItems;
    /// <summary>
    /// Gets a value indicating whether Step 6 merged validation list is empty.
    /// </summary>
    public bool IsNotchValidationItemsEmpty => NotchWorkspace.IsNotchValidationItemsEmpty;

    /// <summary>
    /// Gets or sets direct row items for Step 6 validation.
    /// </summary>
    public ObservableCollection<NotchValidationDisplayItem> NotchValidationDirectItems
    {
        get => NotchWorkspace.NotchValidationDirectItems;
        set => NotchWorkspace.NotchValidationDirectItems = value;
    }

    /// <summary>
    /// Gets or sets incoming allocation items for Step 6 validation.
    /// </summary>
    public ObservableCollection<NotchValidationDisplayItem> NotchValidationIncomingItems
    {
        get => NotchWorkspace.NotchValidationIncomingItems;
        set => NotchWorkspace.NotchValidationIncomingItems = value;
    }

    /// <summary>
    /// Gets or sets outgoing allocation items for Step 6 validation.
    /// </summary>
    public ObservableCollection<NotchValidationDisplayItem> NotchValidationOutgoingItems
    {
        get => NotchWorkspace.NotchValidationOutgoingItems;
        set => NotchWorkspace.NotchValidationOutgoingItems = value;
    }
    /// <summary>
    /// Gets a value indicating whether Step 6 validation has direct rows.
    /// </summary>
    public bool HasNotchValidationDirectItems => NotchWorkspace.HasNotchValidationDirectItems;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation direct section is empty.
    /// </summary>
    public bool IsNotchValidationDirectEmpty => NotchWorkspace.IsNotchValidationDirectEmpty;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation has incoming allocations.
    /// </summary>
    public bool HasNotchValidationIncomingItems => NotchWorkspace.HasNotchValidationIncomingItems;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation incoming section is empty.
    /// </summary>
    public bool IsNotchValidationIncomingEmpty => NotchWorkspace.IsNotchValidationIncomingEmpty;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation has outgoing allocations.
    /// </summary>
    public bool HasNotchValidationOutgoingItems => NotchWorkspace.HasNotchValidationOutgoingItems;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation outgoing section is empty.
    /// </summary>
    public bool IsNotchValidationOutgoingEmpty => NotchWorkspace.IsNotchValidationOutgoingEmpty;

    /// <summary>
    /// Gets a read-only list of notch export file-type options.
    /// </summary>
    public IReadOnlyList<NotchExportFileTypeOption> NotchExportFileTypeOptions => NotchWorkspace.NotchExportFileTypeOptions;

    /// <summary>
    /// Gets a read-only list of notch C-export profile options.
    /// </summary>
    public IReadOnlyList<NotchExportProfileOption> NotchExportProfileOptions => NotchWorkspace.NotchExportProfileOptions;

    /// <summary>
    /// Gets a read-only list of Step3 compensation model options.
    /// </summary>
    public IReadOnlyList<NotchCompensationModelOption> NotchCompensationModelOptions { get; }

    private static List<NotchCompensationModelOption> BuildNotchCompensationModelOptions() =>
        new List<NotchCompensationModelOption>
        {
            new(
                NotchCompensationModel.CurrentGain,
                "Expanded area",
                "Area restore x Expand to empty (current model)."),
            new(
                NotchCompensationModel.ConservativeNoGain,
                "Overlap area",
                "Apply Area restore source total; Expand to empty adds no gain."),
            new(
                NotchCompensationModel.Disabled,
                "Off (baseline)",
                "Turn off Expand to empty and Area restore for baseline comparison."),
        };

    partial void OnShowNotchToRegularLabelsChanging(bool value) => TrackUndo(ShowNotchToRegularLabels, value, v => ShowNotchToRegularLabels = v, "Toggle Area restore labels");
    partial void OnEnableV21Changing(bool value) => TrackUndo(EnableV21, value, v => EnableV21 = v, "Export v2.1");
    partial void OnEnableV22Changing(bool value) => TrackUndo(EnableV22, value, v => EnableV22 = v, "Export v2.2");
    partial void OnSelectedNotchCompensationModelOptionChanging(NotchCompensationModelOption value) => TrackUndo(SelectedNotchCompensationModelOption, value, v => SelectedNotchCompensationModelOption = v, "Allocation area");
    partial void OnEnableToRegularChanging(bool value) => TrackUndo(EnableToRegular, value, v => EnableToRegular = v, "Area restore");
    partial void OnEnableToFullChanging(bool value) => TrackUndo(EnableToFull, value, v => EnableToFull = v, "Expand to empty");
    partial void OnToFullStrictOverlapPercentChanging(decimal value) => TrackUndo(ToFullStrictOverlapPercent, value, v => ToFullStrictOverlapPercent = v, "Min overlap");
    partial void OnNullValueChanging(decimal value) => TrackUndo(NullValue, value, v => NullValue = v, "Null value");
    partial void OnNotchThresholdQ7Changing(decimal value) => TrackUndo(NotchThresholdQ7, value, v => NotchThresholdQ7 = v, "Min share v2.1");
    partial void OnNotchThresholdPercentChanging(decimal value) => TrackUndo(NotchThresholdPercent, value, v => NotchThresholdPercent = v, "Min share");
    partial void OnLinkNotchThresholdsChanging(bool value) => TrackUndo(LinkNotchThresholds, value, v => LinkNotchThresholds = v, "Link Min share");

}
