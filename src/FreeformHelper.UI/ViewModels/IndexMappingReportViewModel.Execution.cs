// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class IndexMappingReportViewModel
{
    internal IDisposable TrackExecution(WorkflowExecutionState execution)
        => _presentation.Attach(execution, () =>
        {
            RefreshVerificationSteps();
            OnPropertyChanged(string.Empty);
        });
}
