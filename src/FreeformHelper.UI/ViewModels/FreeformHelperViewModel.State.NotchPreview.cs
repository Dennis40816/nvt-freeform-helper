using System.Collections.ObjectModel;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    /// <summary>Gets or sets the Notch canvas preview items owned by the workspace.</summary>
    public ObservableCollection<NotchCanvasPreviewItem> NotchCanvasPreviewItems
    {
        get => NotchWorkspace.NotchCanvasPreviewItems.Items;
        set => NotchWorkspace.NotchCanvasPreviewItems = new(value);
    }

    partial void OnNotchCanvasPreviewItemsChanged(ObservableCollection<NotchCanvasPreviewItem> value);

    // The notch preview settings are stored once. The properties below forward to the record and raise
    // the same notifications and callbacks as the stored properties they replaced.
    private NotchPreviewSettings _notchPreview
    {
        get => _calculationAndPreview.NotchPreview;
        set => _calculationAndPreview.NotchPreview = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether Notch 2.2 canvas preview is active.
    /// </summary>
    public bool ShowNotchCanvasPreview
    {
        get => _notchPreview.ShowNotchCanvasPreview;
        set
        {
            if (_notchPreview.ShowNotchCanvasPreview == value)
            {
                return;
            }

            OnPropertyChanging();
            _notchPreview = _notchPreview with { ShowNotchCanvasPreview = value };
            OnShowNotchCanvasPreviewChanged(value);
            OnPropertyChanged();
        }
    }

    partial void OnShowNotchCanvasPreviewChanged(bool value);

    /// <summary>
    /// Gets or sets a value indicating whether To Regular ratio labels should render on AA canvas.
    /// </summary>
    public bool ShowNotchToRegularLabels
    {
        get => _notchPreview.ShowNotchToRegularLabels;
        set
        {
            if (_notchPreview.ShowNotchToRegularLabels == value)
            {
                return;
            }

            OnShowNotchToRegularLabelsChanging(value);
            OnPropertyChanging();
            _notchPreview = _notchPreview with { ShowNotchToRegularLabels = value };
            OnShowNotchToRegularLabelsChanged(value);
            OnPropertyChanged();
        }
    }

    partial void OnShowNotchToRegularLabelsChanging(bool value);

    partial void OnShowNotchToRegularLabelsChanged(bool value);

    /// <summary>
    /// Gets or sets staged To Full visualization step on AA canvas.
    /// 1 = polygon-overlap seed, 2 = boundary candidate regulars, 3 = final To Full result.
    /// </summary>
    public decimal NotchPreviewVisualizationStep
    {
        get => _notchPreview.NotchPreviewVisualizationStep;
        set
        {
            if (_notchPreview.NotchPreviewVisualizationStep == value)
            {
                return;
            }

            OnPropertyChanging();
            _notchPreview = _notchPreview with { NotchPreviewVisualizationStep = value };
            OnNotchPreviewVisualizationStepChanged(value);
            OnPropertyChanged();
        }
    }

    partial void OnNotchPreviewVisualizationStepChanged(decimal value);

    /// <summary>
    /// Gets or sets a value indicating whether Step 3 preview stage should auto-play (1->2->3 loop).
    /// </summary>
    public bool NotchPreviewAutoPlayEnabled
    {
        get => _notchPreview.NotchPreviewAutoPlayEnabled;
        set
        {
            if (_notchPreview.NotchPreviewAutoPlayEnabled == value)
            {
                return;
            }

            OnPropertyChanging();
            _notchPreview = _notchPreview with { NotchPreviewAutoPlayEnabled = value };
            OnNotchPreviewAutoPlayEnabledChanged(value);
            OnPropertyChanged();
        }
    }

    partial void OnNotchPreviewAutoPlayEnabledChanged(bool value);

    /// <summary>
    /// Gets or sets Step 3 preview auto-play interval in milliseconds.
    /// </summary>
    public decimal NotchPreviewAutoPlayIntervalMs
    {
        get => _notchPreview.NotchPreviewAutoPlayIntervalMs;
        set
        {
            if (_notchPreview.NotchPreviewAutoPlayIntervalMs == value)
            {
                return;
            }

            OnPropertyChanging();
            _notchPreview = _notchPreview with { NotchPreviewAutoPlayIntervalMs = value };
            OnNotchPreviewAutoPlayIntervalMsChanged(value);
            OnPropertyChanged();
        }
    }

    partial void OnNotchPreviewAutoPlayIntervalMsChanged(decimal value);

    /// <summary>
    /// Gets a value indicating whether the quick To Full display toggle is available.
    /// This toggle is display-only and should be disabled when To Full computation is off.
    /// </summary>
    public bool CanShowToFullPreviewToggle => EnableToFull;

    /// <summary>
    /// Gets a value indicating whether To Full preview should actually render on canvas.
    /// User toggle state is respected, but rendering only happens when Step 3 data exists.
    /// </summary>
    public bool IsNotchCanvasPreviewVisible => ResolveNotchOverlayVisibility().ShowAnyToFull;

    /// <summary>
    /// Gets a value indicating whether Step 3 stage controls (prev/next/autoplay) are available.
    /// </summary>
    public bool CanControlNotchPreviewStage => IsNotchCanvasPreviewVisible;

    /// <summary>
    /// Gets the normalized Step 3 stage index (1~3).
    /// </summary>
    public int NotchPreviewStageIndex => Math.Clamp((int)Math.Round((double)NotchPreviewVisualizationStep), 1, 3);

    /// <summary>
    /// Gets a user-facing summary for current To Full stage.
    /// </summary>
    public string NotchPreviewStageSummary => NotchPreviewStageIndex switch
    {
        1 => "Stage 1 (Seed)",
        2 => "Stage 2 (Candidate)",
        _ => "Stage 3 (Final)",
    };

    /// <summary>
    /// Gets a user-facing summary for autoplay state.
    /// </summary>
    public string NotchPreviewAutoPlaySummary => NotchPreviewAutoPlayEnabled
        ? $"AutoPlay ON ({NotchPreviewAutoPlayIntervalMs:0} ms, loop 1->2->3)"
        : $"AutoPlay OFF ({NotchPreviewAutoPlayIntervalMs:0} ms)";

    /// <summary>
    /// Gets a user-facing summary for current To Full rule engine mode.
    /// </summary>
    public string NotchToFullRuleEngineSummary => EnableToFullRuleEngine
        ? (EnableToFullRuleTrace
            ? "Expand to empty rules: ON (reasons ON)"
            : "Expand to empty rules: ON (reasons OFF)")
        : "Expand to empty rules: OFF (older check)";

    public string NotchEffectiveModelSummary =>
        $"{SelectedNotchCompensationModelOption.Display} · Area restore {(EnableToRegular ? "ON" : "OFF")} · Expand to empty {(EnableToFull ? "ON" : "OFF")}";

    public string NotchAllocationModelSummary =>
        SelectedNotchCompensationModelOption.Value switch
        {
            NotchCompensationModel.CurrentGain => "Allocation area: Expanded area; expanded target coverage determines each share.",
            NotchCompensationModel.ConservativeNoGain => "Allocation area: Overlap area; expansion provides support without increasing each share.",
            NotchCompensationModel.Disabled => "Allocation area: Off (baseline).",
            _ => string.Empty,
        };

    public string NotchAllocationModelShortText =>
        SelectedNotchCompensationModelOption.Value switch
        {
            NotchCompensationModel.CurrentGain => "Expanded area",
            NotchCompensationModel.ConservativeNoGain => "Overlap area",
            NotchCompensationModel.Disabled => "Off (baseline)",
            _ => string.Empty,
        };

    public string NotchToRegularSemanticSummary => EnableToRegular
        ? "Area restore: undo NF area flattening and restore area-proportional signal before redistribution."
        : "Area restore: disabled for baseline comparison.";

    public string NotchToRegularShortText => EnableToRegular
        ? "ON - restore area signal"
        : "OFF - baseline";

    public string NotchToRegularStateText => EnableToRegular
        ? "Area restore ON"
        : "Area restore OFF";

    public string NotchToFullSemanticSummary => EnableToFull
        ? "Expand to empty: expands pads into reachable free area."
        : "Expand to empty: disabled for baseline comparison.";

    public string NotchToFullShortText => EnableToFull
        ? "ON - expand free area"
        : "OFF - no expansion";

    public string NotchToFullStateText => EnableToFull
        ? "Expand to empty ON"
        : "Expand to empty OFF";

    public string NotchBoundaryVirtualAreaCapSummary => EnableBoundaryVirtualAreaCap
        ? $"Expand limit: virtual Expand to empty area <= inside overlap x {BoundaryVirtualAreaCapPercent:0.#}%."
        : "Expand limit: OFF; Stage3 uses raw Expand to empty reachable area.";

    public string NotchBoundaryVirtualAreaCapShortText => EnableBoundaryVirtualAreaCap
        ? $"Expand limit {BoundaryVirtualAreaCapPercent:0.#}%"
        : "Expand limit OFF";

    public string NotchTargetCoverageGuardSummary =>
        SimulationSafetyTextProjector.BuildNotchTargetCoverageGuardSummary(
            EnableTargetCoverageGuard,
            TargetCoverageCapPercent);

    public string NotchTargetCoverageGuardShortText => EnableTargetCoverageGuard
        ? $"Target cap {TargetCoverageCapPercent:0.#}%"
        : "Target cap OFF";

    public string NotchTargetCoverageCapHelpText =>
        SimulationSafetyTextProjector.BuildNotchTargetCoverageCapHelpText(
            TargetCoverageCapPercent,
            SimulationSafetyOverviewEmsCapText);

    public string NotchEmsSafetyPolicySummary =>
        !string.IsNullOrWhiteSpace(SelectedNotchCompensationModelOption.Display)
            ? SimulationSafetyTextProjector.BuildNotchEmsSafetyPolicySummary(SimulationSafetyOverviewEmsCapText)
            : string.Empty;

    public string NotchEmsSafetyShortText =>
        !string.IsNullOrWhiteSpace(SelectedNotchCompensationModelOption.Display)
            ? SimulationSafetyTextProjector.BuildNotchEmsSafetyShortText(SimulationSafetyOverviewEmsCapText)
            : string.Empty;

    public string Step3ToFullDetailsToggleText => IsStep3ToFullDetailsExpanded
        ? "Hide Expand to empty details"
        : "Show Expand to empty details";

    public string NotchExportSafetyPolicySummary =>
        !string.IsNullOrWhiteSpace(SelectedNotchExportFileTypeOption.Display)
            ? SimulationSafetyTextProjector.BuildNotchExportSafetyPolicySummary(SimulationSafetyOverviewEmsCapText)
            : string.Empty;

    public string NotchExportHandoffFileText => !string.IsNullOrWhiteSpace(SelectedNotchExportFileTypeOption.Display)
        ? SelectedNotchExportFileTypeOption.Display
        : "No export type selected";

    public string NotchExportHandoffProfileText => !string.IsNullOrWhiteSpace(SelectedNotchExportProfileOption.Display)
        ? SelectedNotchExportProfileOption.Display
        : "No export profile selected";

    public string NotchExportHandoffVersionText =>
        NotchExportFileTypeMetadata.TryGetPinnedVersion(SelectedNotchExportFileTypeOption, out var pinnedVersion)
            ? pinnedVersion.ToDisplayLabel()
            : "Review window selection";

    public string NotchExportHandoffChecklistText =>
        SimulationSafetyTextProjector.BuildNotchExportHandoffChecklistText(
            !string.IsNullOrWhiteSpace(SelectedNotchExportFileTypeOption.Display));

    /// <summary>
    /// Gets a value indicating whether To Regular ratio labels should render on canvas.
    /// Labels are tied to Step 3 preview data and remain available even when To Full overlay is off.
    /// </summary>
    public bool IsNotchToRegularPreviewVisible => ResolveNotchOverlayVisibility().ShowToRegularLabels;

    /// <summary>
    /// Gets a value indicating whether Step 3 To Full seed overlay should render on canvas.
    /// </summary>
    public bool IsNotchToFullSeedPreviewVisible => ResolveNotchOverlayVisibility().ShowToFullSeed;

    /// <summary>
    /// Gets a value indicating whether Step 3 To Full candidate overlay should render on canvas.
    /// </summary>
    public bool IsNotchToFullCandidatePreviewVisible => ResolveNotchOverlayVisibility().ShowToFullCandidate;

    /// <summary>
    /// Gets a value indicating whether Step 3 To Full final overlay should render on canvas.
    /// </summary>
    public bool IsNotchToFullFinalPreviewVisible => ResolveNotchOverlayVisibility().ShowToFullFinal;

    public string NotchPreviewSeedLayerStateText => IsNotchToFullSeedPreviewVisible ? "Active" : "Hidden";

    public string NotchPreviewCandidateLayerStateText => IsNotchToFullCandidatePreviewVisible ? "Active" : "Hidden";

    public string NotchPreviewFinalLayerStateText => IsNotchToFullFinalPreviewVisible ? "Active" : "Hidden";

    private NotchOverlayVisibilityState ResolveNotchOverlayVisibility()
    {
        return NotchOverlayVisibilityPolicy.Resolve(new NotchOverlayVisibilityInput(
            HasPreviewData: NotchCanvasPreviewItems.Count > 0,
            EnableToFullComputation: EnableToFull,
            ShowToFullOverlay: ShowNotchCanvasPreview,
            ShowToRegularLabels: ShowNotchToRegularLabels,
            PreviewStage: Math.Clamp((int)Math.Round((double)NotchPreviewVisualizationStep), 1, 3)));
    }

    private void NotifyNotchModelSummaryChanged()
    {
        OnPropertyChanged(nameof(NotchEffectiveModelSummary));
        OnPropertyChanged(nameof(NotchAllocationModelSummary));
        OnPropertyChanged(nameof(NotchAllocationModelShortText));
        OnPropertyChanged(nameof(NotchToRegularSemanticSummary));
        OnPropertyChanged(nameof(NotchToRegularShortText));
        OnPropertyChanged(nameof(NotchToRegularStateText));
        OnPropertyChanged(nameof(NotchToFullSemanticSummary));
        OnPropertyChanged(nameof(NotchToFullShortText));
        OnPropertyChanged(nameof(NotchToFullStateText));
        OnPropertyChanged(nameof(NotchBoundaryVirtualAreaCapSummary));
        OnPropertyChanged(nameof(NotchBoundaryVirtualAreaCapShortText));
        OnPropertyChanged(nameof(NotchTargetCoverageGuardSummary));
        OnPropertyChanged(nameof(NotchTargetCoverageGuardShortText));
        OnPropertyChanged(nameof(NotchTargetCoverageCapHelpText));
        OnPropertyChanged(nameof(NotchEmsSafetyPolicySummary));
        OnPropertyChanged(nameof(NotchEmsSafetyShortText));
    }

    partial void OnIsStep3ToFullDetailsExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(Step3ToFullDetailsToggleText));
    }
}
