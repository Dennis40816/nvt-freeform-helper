// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;

namespace FreeformHelper.Application.Services;

/// <summary>Takes copies of the project settings that notch computation and export use.</summary>
public static class NotchComputationSettingsSnapshotFactory
{
    /// <summary>Creates new project settings that carry over only selected notch settings of the source.</summary>
    /// <param name="source">The settings to copy from. They are not changed or validated.</param>
    /// <returns>
    /// New settings with the computation, compensation, version, threshold, null value, ToRegular, ToFull, overlap,
    /// guard and export profile values of the source. The enabled version set is a separate copy. All other settings
    /// have their defaults.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    public static ProjectSettings Create(ProjectSettings source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new ProjectSettings
        {
            Notch = new NotchSettings
            {
                ComputationMode = source.Notch.ComputationMode,
                CompensationModel = source.Notch.CompensationModel,
                EnabledVersions = new HashSet<NotchAlgorithmVersion>(source.Notch.EnabledVersions),
                NullValue = source.Notch.NullValue,
                ThresholdQ7 = source.Notch.ThresholdQ7,
                ThresholdPercentV22 = source.Notch.ThresholdPercentV22,
                LinkVersionThresholds = source.Notch.LinkVersionThresholds,
                EnableToRegular = source.Notch.EnableToRegular,
                EnableToFull = source.Notch.EnableToFull,
                MultiOwnerStrictOverlapPercent = source.Notch.MultiOwnerStrictOverlapPercent,
                EnableToFullRuleEngine = source.Notch.EnableToFullRuleEngine,
                EnableToFullRuleTrace = source.Notch.EnableToFullRuleTrace,
                EnableBoundaryVirtualAreaCap = source.Notch.EnableBoundaryVirtualAreaCap,
                BoundaryVirtualAreaCapRatio = source.Notch.BoundaryVirtualAreaCapRatio,
                EnableTargetCoverageGuard = source.Notch.EnableTargetCoverageGuard,
                TargetCoverageCapPercent = source.Notch.TargetCoverageCapPercent,
                ExportProfile = source.Notch.ExportProfile
            }
        };
    }
}
