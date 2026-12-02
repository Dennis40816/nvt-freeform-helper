// Copyright (c) 2026 Dennis Liu. All rights reserved.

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
