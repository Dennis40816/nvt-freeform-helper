// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;

namespace FreeformHelper.Application.Services;

/// <summary>Projects Notch model and switch values into their shared explanations.</summary>
public static class NotchModelTextProjector
{
    /// <summary>Formats the expansion rule engine and trace state.</summary>
    public static string BuildToFullRuleEngineSummary(bool enabled, bool trace) => enabled
        ? (trace
            ? "Expand to empty rules: ON (reasons ON)"
            : "Expand to empty rules: ON (reasons OFF)")
        : "Expand to empty rules: OFF (older check)";

    /// <summary>Formats the selected model label and the independent compensation switches.</summary>
    public static string BuildEffectiveModelSummary(
        string modelDisplay,
        bool enableToRegular,
        bool enableToFull) =>
        $"{modelDisplay} · Area restore {(enableToRegular ? "ON" : "OFF")} · Expand to empty {(enableToFull ? "ON" : "OFF")}";

    /// <summary>Describes the allocation area used by the selected model.</summary>
    public static string BuildAllocationModelSummary(NotchCompensationModel model) =>
        model switch
        {
            NotchCompensationModel.CurrentGain => "Allocation area: Expanded area; expanded target coverage determines each share.",
            NotchCompensationModel.ConservativeNoGain => "Allocation area: Overlap area; expansion provides support without increasing each share.",
            NotchCompensationModel.Disabled => "Allocation area: Off (baseline).",
            _ => string.Empty,
        };

    /// <summary>Formats the short allocation area label.</summary>
    public static string BuildAllocationModelShortText(NotchCompensationModel model) =>
        model switch
        {
            NotchCompensationModel.CurrentGain => "Expanded area",
            NotchCompensationModel.ConservativeNoGain => "Overlap area",
            NotchCompensationModel.Disabled => "Off (baseline)",
            _ => string.Empty,
        };

    /// <summary>Describes the area restoration switch.</summary>
    public static string BuildToRegularSemanticSummary(bool enabled) => enabled
        ? "Area restore: undo NF area flattening and restore area-proportional signal before redistribution."
        : "Area restore: disabled for baseline comparison.";

    /// <summary>Formats the short area restoration explanation.</summary>
    public static string BuildToRegularShortText(bool enabled) => enabled
        ? "ON - restore area signal"
        : "OFF - baseline";

    /// <summary>Describes the expansion switch.</summary>
    public static string BuildToFullSemanticSummary(bool enabled) => enabled
        ? "Expand to empty: expands pads into reachable free area."
        : "Expand to empty: disabled for baseline comparison.";

    /// <summary>Formats the short expansion explanation.</summary>
    public static string BuildToFullShortText(bool enabled) => enabled
        ? "ON - expand free area"
        : "OFF - no expansion";

    /// <summary>Describes the boundary virtual area cap using the current culture.</summary>
    public static string BuildBoundaryVirtualAreaCapSummary(bool enabled, decimal percent) => enabled
        ? $"Expand limit: virtual Expand to empty area <= inside overlap x {percent:0.#}%."
        : "Expand limit: OFF; Stage3 uses raw Expand to empty reachable area.";

    /// <summary>Formats the short boundary cap label using the current culture.</summary>
    public static string BuildBoundaryVirtualAreaCapShortText(bool enabled, decimal percent) => enabled
        ? $"Expand limit {percent:0.#}%"
        : "Expand limit OFF";

    /// <summary>Formats the short target coverage cap label using the current culture.</summary>
    public static string BuildTargetCoverageGuardShortText(bool enabled, decimal percent) => enabled
        ? $"Target cap {percent:0.#}%"
        : "Target cap OFF";
}
