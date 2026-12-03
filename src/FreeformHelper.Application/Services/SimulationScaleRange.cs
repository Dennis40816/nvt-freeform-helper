// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Services;

public readonly record struct SimulationScaleRange(
    double Minimum,
    double Maximum,
    double MaximumAbsDelta)
{
    public bool UsesSignedScale(bool isBeforeAfterView) => !isBeforeAfterView || Minimum < -1e-9;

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
