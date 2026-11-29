// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.Services;

/// <summary>The owner operations that the settings plan runs.</summary>
internal readonly record struct SettingsEffectSink(
    Action<SettingsOrchestrationActions> RunAction,
    Action<SettingsChangeEffects> RunEffect,
    Action<bool> InvalidateFinalProjection,
    Action SchedulePersistence);

/// <summary>Executes the existing settings plan once, preserving workflow and persistence policies.</summary>
internal static class SettingsApplyCoordinator
{
    internal static void Apply(SettingsEffectSink sink, SettingsApplyPlan plan)
    {
        if (plan.Effects == SettingsChangeEffects.None && plan.Actions == SettingsOrchestrationActions.None &&
            !plan.InvalidateNotchFinalProjection && !plan.ScheduleAppGeneralPersistence) return;
        foreach (var action in new[]
        {
            SettingsOrchestrationActions.NotifyIsPanelAlignment,
            SettingsOrchestrationActions.NotifyIsDxfLayerRegularSource,
            SettingsOrchestrationActions.ApplyRegularSourceLayerAutoHidePolicy,
            SettingsOrchestrationActions.InvalidateNotchValidationCache,
            SettingsOrchestrationActions.ShowSettingsResetStatus,
        })
        {
            if (plan.Actions.HasFlag(action)) sink.RunAction(action);
        }

        ApplyEffects(sink, plan.Effects,
        [
            SettingsChangeEffects.RebuildCascadeSettings,
            SettingsChangeEffects.RefreshDxfRegularSourceHint,
            SettingsChangeEffects.UpdateCadOutputFwDiffIndexing,
            SettingsChangeEffects.InvalidateNotchCompensationCache,
        ]);
        if (plan.InvalidateNotchFinalProjection)
        {
            sink.InvalidateFinalProjection(
                !plan.Effects.HasFlag(SettingsChangeEffects.InvalidateNotchCompensationCache));
        }

        var rebuildsGrid = plan.Effects.HasFlag(SettingsChangeEffects.TriggerGridRebuildWithFit) ||
                           plan.Effects.HasFlag(SettingsChangeEffects.TriggerGridRebuild);
        // Grid publication (including an empty/failed build) already clears all downstream results.
        if (!rebuildsGrid)
        {
            // The earliest invalidation already clears every later result.
            foreach (var effect in new[]
            {
                SettingsChangeEffects.InvalidateStep2,
                SettingsChangeEffects.InvalidateStep3,
                SettingsChangeEffects.InvalidateStep4,
            })
            {
                if (!plan.Effects.HasFlag(effect)) continue;
                sink.RunEffect(effect);
                break;
            }
        }
        ApplyEffects(sink, rebuildsGrid ? plan.Effects & ~SettingsChangeEffects.RefreshNotchCanvasPreview : plan.Effects,
        [
            SettingsChangeEffects.NotifyNotchOverlayVisibility,
            SettingsChangeEffects.RefreshNotchCanvasPreview,
            SettingsChangeEffects.MarkUnsaved,
            SettingsChangeEffects.PersistAppGeneralNow,
        ]);
        if (plan.ScheduleAppGeneralPersistence) sink.SchedulePersistence();
        var rebuild = plan.Effects.HasFlag(SettingsChangeEffects.TriggerGridRebuildWithFit)
            ? SettingsChangeEffects.TriggerGridRebuildWithFit
            : SettingsChangeEffects.TriggerGridRebuild;
        if (plan.Effects.HasFlag(rebuild)) sink.RunEffect(rebuild);
    }

    private static void ApplyEffects(
        SettingsEffectSink sink, SettingsChangeEffects effects, ReadOnlySpan<SettingsChangeEffects> orderedEffects)
    {
        foreach (var effect in orderedEffects)
        {
            if (effects.HasFlag(effect)) sink.RunEffect(effect);
        }
    }
}
