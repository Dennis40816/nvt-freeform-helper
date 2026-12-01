// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using GuideGenerationMode = FreeformHelper.UI.ViewModels.CoordinatePlannerWorkspaceViewModel.CoordinatePlannerGuideGenerationMode;

namespace FreeformHelper.UI.ViewModels;

internal static class CoordinatePlannerGuideModeMapper
{
    internal static CoordinateGuideGenerationMode ToApplicationGuideMode(GuideGenerationMode mode) =>
        mode switch
        {
            GuideGenerationMode.Pitch => CoordinateGuideGenerationMode.Pitch,
            GuideGenerationMode.ExplicitPositions => CoordinateGuideGenerationMode.ExplicitPositions,
            _ => CoordinateGuideGenerationMode.Count,
        };
}
