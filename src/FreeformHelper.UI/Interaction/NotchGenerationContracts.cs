// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.Interaction;

internal sealed record NotchTableGenerationResult(
    NotchTable Table,
    RegularGrid EffectiveGrid,
    NotchTable RawTable,
    RegularGrid RawGrid,
    NotchTable CadOutputFwDiffTable,
    RegularGrid CadOutputFwDiffGrid,
    ProjectSettings ExportSettings,
    CrossIcMismatchSnapshot CrossIcMismatch,
    int SourceRevision);

internal readonly record struct CrossIcMismatchSnapshot(
    int CadCount,
    int RegularCount,
    string SampleCadText);

internal sealed record NotchResolvedResultRequest(
    CadPad CadPad, RegularGrid Grid, ProjectSettings Settings,
    IReadOnlyList<CadPad> AllCadPads,
    IReadOnlySet<int>? ActiveRegularPadIds,
    NotchCompensationModel CompensationModel,
    bool EnableToRegular, bool EnableToFull,
    bool EnableToFullRuleEngine, bool EnableToFullRuleTrace,
    double StrictOverlapRatio, int? AnchorIcIndex, int? AnchorDiffIndex,
    NotchV22TargetAllocationAreaMode AllocationAreaMode,
    NotchV22CompensationResult? PrecomputedCompensation = null);
