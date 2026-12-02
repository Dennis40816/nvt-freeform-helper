// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.Application.Services;

public readonly record struct SimulationScaleRange(
    double Minimum,
    double Maximum,
    double MaximumAbsDelta,
    double AutoNegativeClampAbs,
    double AutoPositiveClamp);
