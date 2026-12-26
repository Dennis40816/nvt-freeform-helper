using System.Runtime.CompilerServices;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Nvt.Core.Lifecycle;
using Nvt.Core.Progress;

namespace FreeformHelper.Tests.TestInfrastructure;

/// <summary>Typed access to private state of <see cref="FreeformHelperViewModel"/>.</summary>
internal static class FreeformHelperViewModelPrivateAccess
{
    private const string NotchTableGenerationTaskType = "System.Threading.Tasks.Task`1[[FreeformHelper.UI.Interaction.NotchTableGenerationResult, FreeformHelper.UI]]";

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnWorkflowStepCompleted")]
    public static extern void CompleteWorkflowStep(FreeformHelperViewModel viewModel, WorkflowStepId step,
        bool invalidateDownstream = false, bool moveToNextStep = false);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_workflowDispatch")]
    public static extern ref WorkflowDispatchCoordinator WorkflowDispatch(FreeformHelperViewModel viewModel);

    public static ref CadPadSet? Cad(FreeformHelperViewModel viewModel) => ref viewModel.CadDocument.Cad;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_undoSuppression")]
    public static extern ref UndoSuppression UndoSuppression(FreeformHelperViewModel viewModel);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_settingsSuppression")]
    public static extern ref SettingsSuppressionScopes SettingsSuppression(FreeformHelperViewModel viewModel);

    public static LayerCatalogStateService LayerCatalogState(FreeformHelperViewModel viewModel) =>
        (LayerCatalogStateService)viewModel.DxfWorkspace.CatalogSource;

    public static ref RegularGrid? Grid(FreeformHelperViewModel viewModel) => ref Matching(viewModel).Grid;

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Matching")]
    public static extern MatchingWorkspaceViewModel Matching(FreeformHelperViewModel viewModel);

    public static ProjectFile ProjectFile(FreeformHelperViewModel viewModel) => viewModel.ProjectSession.Document;

    public static void ReplaceProjectFile(FreeformHelperViewModel viewModel, ProjectFile document)
        => viewModel.ProjectSession.Document = document;

    public static CadEditState CadEdit(FreeformHelperViewModel viewModel) => viewModel.CadDocument.Edit;

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_dxfImportService")]
    public static extern ref DxfImportService DxfImportService(FreeformHelperViewModel viewModel);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_undoService")]
    public static extern ref UndoService UndoService(FreeformHelperViewModel viewModel);

    public static ref LoadingScopeCoordinator CadLoadOverlayScope(FreeformHelperViewModel viewModel) =>
        ref CadLoadOverlayScope(viewModel.BackgroundOperations);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_cadLoadOverlayScope")]
    private static extern ref LoadingScopeCoordinator CadLoadOverlayScope(BackgroundOperationsViewModel viewModel);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "BuildDxfOptions")]
    public static extern DxfImportOptions BuildDxfOptions(FreeformHelperViewModel viewModel);

    public static void UpdateLayerToggles(FreeformHelperViewModel viewModel, CadPadSet cad)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        viewModel.UpdateLayerToggles(cad);
        viewModel.DxfWorkspace.FilterCadPadsByLayer();
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ResetDxfEditBaseline")]
    public static extern void ResetDxfEditBaseline(FreeformHelperViewModel viewModel, CadPadSet? cad);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ApplyCadLoadOutcomeAsync")]
    public static extern Task ApplyCadLoadOutcomeAsync(FreeformHelperViewModel viewModel, CadLoadOutcome outcome, UiViewSnapshot? snapshot);

    public static void RefreshDxfRegularSourceHint(FreeformHelperViewModel viewModel) =>
        viewModel.DxfWorkspace.RefreshDxfRegularSourceHint();

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "CreateGridRebuildBuildRequestSnapshot")]
    public static extern GridRebuildBuildRequest CreateGridRebuildBuildRequestSnapshot(FreeformHelperViewModel viewModel);

    public static List<DxfEditChangeListEntry> BuildDxfEditChangeEntries(FreeformHelperViewModel viewModel) =>
        viewModel.DxfEdit.BuildDxfEditChangeEntries();

    public static void ApplyDxfEditChangeEntry(FreeformHelperViewModel viewModel, DxfEditChangeListEntry entry)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        viewModel.DxfEdit.ApplyDxfEditChangeEntries([entry]);
    }

    public static void RestoreHiddenCadPad(FreeformHelperViewModel viewModel, int cadPadId)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        DxfEditChangeListEntry hidden = BuildDxfEditChangeEntries(viewModel)
            .Single(entry => entry.Kind == DxfEditChangeKind.Hidden && entry.CadPadId == cadPadId);
        ApplyDxfEditChangeEntry(viewModel, hidden);
    }

    public static CadPadSet? BuildActiveCadPadSet(FreeformHelperViewModel viewModel) => viewModel.CadDocument.BuildActiveCad();

    public static CadPadSet? BuildFilteredCadPadSet(FreeformHelperViewModel viewModel) => viewModel.DxfWorkspace.BuildFilteredCadPadSet();

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "UpdateCadOutputFwDiffIndexing")]
    public static extern void UpdateCadOutputFwDiffIndexing(FreeformHelperViewModel viewModel, IReadOnlyList<CadPad> visiblePads);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ApplyViewSnapshot")]
    public static extern void ApplyViewSnapshot(FreeformHelperViewModel viewModel, UiViewSnapshot snapshot);

    // The real return type is Task<NotchTableGenerationResult?>, an internal interaction record, so it is named by string and returned as object.
    // The object is always a Task; callers read its result by public property name.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GenerateCurrentNotchTableAsync")]
    [return: UnsafeAccessorType(NotchTableGenerationTaskType)]
    public static extern object GenerateCurrentNotchTable(
        FreeformHelperViewModel viewModel,
        CadPadSet cad,
        RegularGrid grid,
        string operationLabel,
        IProgress<NotchGenerationProgress>? progress,
        WorkflowDataSnapshot? workflowSnapshot,
        bool reportStep5Progress,
        bool projectToCadOutputFwDiff,
        Action<string>? progressTextReporter);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "BuildWorkflowDataSnapshot")]
    public static extern WorkflowDataSnapshot BuildWorkflowDataSnapshot(FreeformHelperViewModel viewModel);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RefreshStep4DuplicateDiffGroups")]
    public static extern void RefreshStep4DuplicateDiffGroups(FreeformHelperViewModel viewModel,
        IReadOnlyList<CadPad>? orderedVisiblePads = null, WorkflowDataSnapshot? workflowSnapshot = null);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "BumpNotchExportGridFingerprint")]
    public static extern void BumpNotchExportGridFingerprint(FreeformHelperViewModel viewModel);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "CreateExportSettingsSnapshot")]
    public static extern ProjectSettings CreateExportSettingsSnapshot(FreeformHelperViewModel? owner, ProjectSettings source);
}
