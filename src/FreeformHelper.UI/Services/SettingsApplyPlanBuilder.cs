using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Services;

[Flags]
internal enum SettingsOrchestrationActions
{
    None = 0,
    NotifyIsPanelAlignment = 1 << 0,
    NotifyIsDxfLayerRegularSource = 1 << 1,
    RefilterForRegularSource = 1 << 2,
    InvalidateNotchValidationCache = 1 << 3,
    ShowSettingsResetStatus = 1 << 4,
}

internal readonly record struct SettingsChangeContext(
    bool IsPanelAlignment,
    bool IsDxfLayerRegularSource,
    bool IsSettingsWindowApply = false,
    bool IsIndexAnchorAccepted = true);

internal readonly record struct SettingsApplyPlan(
    SettingsChangeEffects Effects,
    bool InvalidateNotchFinalProjection,
    SettingsOrchestrationActions Actions,
    bool ScheduleAppGeneralPersistence);

internal static class SettingsApplyPlanBuilder
{
    private const SettingsChangeEffects NonBehaviorEffects =
        SettingsChangeEffects.MarkUnsaved |
        SettingsChangeEffects.PersistAppGeneralNow;

    public static SettingsApplyPlan Resolve(
        IEnumerable<string> changedPropertyNames,
        Func<string, bool> isDirtySetting,
        SettingsChangeContext context)
    {
        ArgumentNullException.ThrowIfNull(changedPropertyNames);
        ArgumentNullException.ThrowIfNull(isDirtySetting);

        var effects = SettingsChangeEffects.None;
        var invalidateNotchFinalProjection = false;
        var actions = SettingsOrchestrationActions.None;
        var schedulePersistence = false;
        foreach (var propertyName in changedPropertyNames)
        {
            if (isDirtySetting(propertyName) ||
                propertyName == nameof(FreeformHelperViewModel.CascadeIcSettings))
            {
                effects |= SettingsChangeEffects.MarkUnsaved;
                schedulePersistence = true;
            }
            if (propertyName == nameof(FreeformHelperViewModel.ApplyAppVisualPreferencesOnProjectLoad))
            {
                schedulePersistence = true;
            }
            if (!TryResolveLayoutProperty(propertyName, context, ref effects, ref actions))
            {
                if (propertyName != nameof(FreeformHelperViewModel.CadOutputFwDiffIndexAnchorCadId) || context.IsIndexAnchorAccepted)
                {
                    effects |= ResolveStepProperty(propertyName, ref invalidateNotchFinalProjection);
                }
            }
            if (context.IsSettingsWindowApply && propertyName is not
                (nameof(FreeformHelperViewModel.ActiveAreaPixelsX) or nameof(FreeformHelperViewModel.ActiveAreaPixelsY)))
            {
                effects |= SettingsChangeEffects.PersistAppGeneralNow;
                if (propertyName != nameof(FreeformHelperViewModel.ApplyAppVisualPreferencesOnProjectLoad))
                {
                    effects |= SettingsChangeEffects.MarkUnsaved;
                }
            }
        }

        return new SettingsApplyPlan(effects, invalidateNotchFinalProjection, actions,
            schedulePersistence && !effects.HasFlag(SettingsChangeEffects.PersistAppGeneralNow));
    }

    private static bool TryResolveLayoutProperty(
        string propertyName,
        SettingsChangeContext context,
        ref SettingsChangeEffects effects,
        ref SettingsOrchestrationActions actions)
    {
        switch (propertyName)
        {
            case nameof(FreeformHelperViewModel.ResetAllSettingsToDefaults):
                effects |= SettingsChangeEffects.InvalidateNotchCompensationCache |
                           SettingsChangeEffects.RefreshDxfRegularSourceHint |
                           SettingsChangeEffects.TriggerGridRebuildWithFit;
                actions |= SettingsOrchestrationActions.NotifyIsDxfLayerRegularSource |
                           SettingsOrchestrationActions.RefilterForRegularSource |
                           SettingsOrchestrationActions.InvalidateNotchValidationCache |
                           SettingsOrchestrationActions.ShowSettingsResetStatus;
                break;

            case nameof(FreeformHelperViewModel.ActiveAreaWidth):
            case nameof(FreeformHelperViewModel.ActiveAreaHeight):
            case nameof(FreeformHelperViewModel.GridPaddingPercent):
                effects |= Behavioral(SettingsChangeKind.GridRebuildWithFit);
                break;

            case nameof(FreeformHelperViewModel.PanelBiasX):
            case nameof(FreeformHelperViewModel.PanelBiasY):
                if (context.IsPanelAlignment)
                {
                    effects |= Behavioral(SettingsChangeKind.GridRebuildWithFit);
                }
                break;

            case nameof(FreeformHelperViewModel.SelectedScanOrder):
                effects |= SettingsChangeEffects.UpdateCadOutputFwDiffIndexing |
                           SettingsChangeEffects.TriggerGridRebuild;
                break;

            case nameof(FreeformHelperViewModel.GridAlignmentMode):
                effects |= Behavioral(SettingsChangeKind.GridRebuildWithFit);
                actions |= SettingsOrchestrationActions.NotifyIsPanelAlignment;
                break;

            case nameof(FreeformHelperViewModel.RegularSourceMode):
                effects |= SettingsChangeEffects.RefreshDxfRegularSourceHint |
                           SettingsChangeEffects.TriggerGridRebuildWithFit;
                actions |= SettingsOrchestrationActions.NotifyIsDxfLayerRegularSource |
                           SettingsOrchestrationActions.RefilterForRegularSource;
                break;

            case nameof(FreeformHelperViewModel.SelectedRegularSourceLayerOption):
                effects |= SettingsChangeEffects.RefreshDxfRegularSourceHint;
                if (context.IsDxfLayerRegularSource)
                {
                    effects |= SettingsChangeEffects.MarkUnsaved | SettingsChangeEffects.TriggerGridRebuildWithFit;
                    actions |= SettingsOrchestrationActions.RefilterForRegularSource;
                }

                break;

            case nameof(FreeformHelperViewModel.SelectedBoundLayerOption):
                if (!context.IsPanelAlignment)
                {
                    effects |= Behavioral(SettingsChangeKind.GridRebuildWithFit);
                }
                break;

            case nameof(FreeformHelperViewModel.CascadeIcSettings):
                effects |= SettingsChangeEffects.MarkUnsaved |
                           SettingsChangeEffects.RefreshDxfRegularSourceHint |
                           SettingsChangeEffects.TriggerGridRebuildWithFit;
                if (context.IsSettingsWindowApply)
                {
                    effects |= SettingsChangeEffects.RebuildCascadeSettings;
                }
                break;

            default:
                return false;
        }

        return true;
    }

    private static SettingsChangeEffects ResolveStepProperty(string propertyName, ref bool invalidateNotchFinalProjection)
    {
        var effects = SettingsChangeEffects.None;
        switch (propertyName)
        {
            case nameof(FreeformHelperViewModel.XChannels):
            case nameof(FreeformHelperViewModel.YChannels):
            case nameof(FreeformHelperViewModel.CascadeNum):
                effects |= Behavioral(SettingsChangeKind.LayoutRefresh) |
                           Behavioral(SettingsChangeKind.GridRebuildWithFit);
                break;

            case nameof(FreeformHelperViewModel.UseLocalSizing):
            case nameof(FreeformHelperViewModel.IsWidthRowLocal):
            case nameof(FreeformHelperViewModel.IsHeightColumnLocal):
                effects |= Behavioral(SettingsChangeKind.GridRebuild);
                break;

            case nameof(FreeformHelperViewModel.FreeformAxisThreshold):
            case nameof(FreeformHelperViewModel.EnableAutoDetectXy):
            case nameof(FreeformHelperViewModel.EnableFreeformEdgeSpecialization):
                effects |= Behavioral(SettingsChangeKind.Step2Detection);
                break;

            case nameof(FreeformHelperViewModel.EnableToRegular):
            case nameof(FreeformHelperViewModel.EnableToFullRuleEngine):
            case nameof(FreeformHelperViewModel.EnableToFullRuleTrace):
            case nameof(FreeformHelperViewModel.ToFullStrictOverlapPercent):
            case nameof(FreeformHelperViewModel.EnableBoundaryVirtualAreaCap):
            case nameof(FreeformHelperViewModel.BoundaryVirtualAreaCapPercent):
                effects |= Behavioral(SettingsChangeKind.Step3Notch);
                break;

            case nameof(FreeformHelperViewModel.EnableToFull):
            case nameof(FreeformHelperViewModel.SelectedNotchCompensationModelOption):
                effects |= Behavioral(SettingsChangeKind.Step3NotchWithOverlay);
                break;

            case nameof(FreeformHelperViewModel.CadOutputFwDiffIndexStart):
            case nameof(FreeformHelperViewModel.CadOutputFwDiffAutoMode):
            case nameof(FreeformHelperViewModel.CadOutputFwDiffIndexAnchorCadId):
                effects |= Behavioral(SettingsChangeKind.Step4Indexing);
                break;

            case nameof(FreeformHelperViewModel.RecalcBoundsOnLayerFilter):
                effects |= Behavioral(SettingsChangeKind.RecalcBoundsOnLayerFilter);
                break;

            default:
                effects |= ResolvePresentationProperty(propertyName, ref invalidateNotchFinalProjection);
                break;
        }

        return effects;
    }

    private static SettingsChangeEffects ResolvePresentationProperty(string propertyName, ref bool invalidateNotchFinalProjection)
    {
        switch (propertyName)
        {
            case nameof(FreeformHelperViewModel.EnableTargetCoverageGuard):
            case nameof(FreeformHelperViewModel.TargetCoverageCapPercent):
            case nameof(FreeformHelperViewModel.EnableV21):
            case nameof(FreeformHelperViewModel.EnableV22):
            case nameof(FreeformHelperViewModel.NullValue):
            case nameof(FreeformHelperViewModel.NotchThresholdQ7):
            case nameof(FreeformHelperViewModel.NotchThresholdPercent):
            case nameof(FreeformHelperViewModel.LinkNotchThresholds):
            case nameof(FreeformHelperViewModel.SelectedNotchExportProfileOption):
            case nameof(FreeformHelperViewModel.SelectedNotchExportFileTypeOption):
                invalidateNotchFinalProjection = true;
                return SettingsChangeEffects.None;

            case nameof(FreeformHelperViewModel.MappingWeightIou):
            case nameof(FreeformHelperViewModel.MappingWeightCentroidDistance):
            case nameof(FreeformHelperViewModel.MappingWeightAreaRatio):
            case nameof(FreeformHelperViewModel.MappingLowConfidenceThreshold):
            case nameof(FreeformHelperViewModel.MappingAmbiguousMargin):
            case nameof(FreeformHelperViewModel.MappingCandidateNumber):
                return Behavioral(SettingsChangeKind.MappingScoring);

            default:
                return SettingsChangeEffects.None;
        }
    }

    private static SettingsChangeEffects Behavioral(SettingsChangeKind kind)
    {
        return SettingsChangePolicy.Resolve(kind) & ~NonBehaviorEffects;
    }
}
