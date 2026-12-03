// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using Nvt.Core.Progress;

namespace FreeformHelper.UI.Presentation;

internal static class NotchGenerationProgressReporter
{
    internal static IProgress<NotchGenerationProgress> Create(
        Func<bool> isCurrent,
        Action<NotchGenerationProgress> publish,
        TimeProvider? timeProvider = null)
    {
        var reporter = new Progress<NotchGenerationProgress>(progress =>
        {
            if (isCurrent())
            {
                publish(progress);
            }
        });
        return new ThrottledProgress<NotchGenerationProgress>(
            reporter,
            TimeSpan.FromMilliseconds(120),
            static progress => progress.ProcessedCount >= Math.Max(progress.TotalCount, 1),
            timeProvider);
    }
}
