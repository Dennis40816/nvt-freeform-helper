// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.Interaction;

internal sealed record NotchValidationTraceInput(
    int RegularPadId,
    int IcIndex,
    int DiffIndex,
    int DirectRowCount,
    int IncomingRowCount,
    int OutgoingRowCount,
    IReadOnlyList<NotchValidationTraceRow> AllRows,
    IReadOnlyList<NotchValidationTraceRow> DirectRows,
    IReadOnlyList<NotchValidationTraceRow> IncomingRows,
    IReadOnlyList<NotchValidationTraceRow> OutgoingRows);
