// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Services;

/// <summary>
/// Signal ranges shared by the simulation canvas and legend.
/// Empty overlay data produces zero for all three values.
/// </summary>
/// <param name="Minimum">The least displayed value in the selected view, in signal units.</param>
/// <param name="Maximum">The greatest displayed value in the selected view, in signal units.</param>
/// <param name="MaximumAbsDelta">The largest absolute After minus Before change, in signal units.</param>
public readonly record struct SimulationScaleRange(
    double Minimum,
    double Maximum,
    double MaximumAbsDelta)
{
    /// <summary>
    /// Returns true for Delta or Changed Only views, or when a Before/After minimum is below -1e-9 signal units.
    /// </summary>
    /// <param name="isBeforeAfterView">True for Before or After; false for Delta or Changed Only.</param>
    public bool UsesSignedScale(bool isBeforeAfterView) => !isBeforeAfterView || Minimum < -1e-9;

    /// <summary>Returns color scale limits in signal units, including zero.</summary>
    /// <param name="isBeforeAfterView">True for Before or After; false for Delta or Changed Only.</param>
    /// <param name="isThresholdMode">True to use the threshold; false to use the recorded ranges.</param>
    /// <param name="threshold">The scale extent in signal units. Negative values are treated as zero.</param>
    /// <returns>
    /// Threshold limits are symmetric for a signed scale and start at zero otherwise.
    /// Other limits use the displayed range for Before/After or symmetric delta limits.
    /// </returns>
    public (double Minimum, double Maximum) GetColorBounds(bool isBeforeAfterView, bool isThresholdMode, double threshold)
    {
        if (isThresholdMode)
        {
            var extent = Math.Max(0d, threshold);
            return (UsesSignedScale(isBeforeAfterView) ? -extent : 0d, extent);
        }

        return isBeforeAfterView
            ? (Math.Min(Minimum, 0d), Math.Max(Maximum, 0d))
            : (-MaximumAbsDelta, MaximumAbsDelta);
    }
}
