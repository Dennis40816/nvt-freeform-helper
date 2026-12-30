using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadEditing;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Single entry point for project file persistence (save/load).
/// Handles disk I/O and schema-compatible round-tripping; UI is responsible for status updates and applying loaded state.
/// </summary>
public sealed class ProjectPersistenceUseCase
{
    private readonly JsonProjectStore _store;

    internal static Action<string>? ReadingSource { get; set; }
    internal CadDocumentSession? CadDocument { get; init; }
    internal Func<Func<Task>, Task> RunWithOverlayAsync { get; init; } = static work => work();

    /// <summary>Uses the supplied store for atomic project publication.</summary>
    public ProjectPersistenceUseCase(JsonProjectStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>Captures the current workspace before prompting for the save destination.</summary>
    public async Task<ProjectSaveResult> SaveAsync(ProjectSaveRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ProjectFile project = request.Project;
        ProjectFile file = await CaptureSaveSnapshotAsync(request);
        string? path = await request.PickSaveProjectPathAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return ProjectSaveResult.Cancelled();
        }

        bool? embed = request.HasCadLoaded && request.ConfirmEmbedDxfAsync is not null
            ? await request.ConfirmEmbedDxfAsync()
            : null;
        string? warning = null;
        byte[]? priorDxf = file.EmbeddedDxf;
        byte[]? priorMask = file.EmbeddedRegularVisibilityMask;
        try
        {
            await RunWithOverlayAsync(() => Task.Run(async () =>
            {
                warning = ProjectOverrideSavePolicy.CombineWarnings(
                    TryEmbedDxf(file, embed), TryEmbedRegularVisibilityMask(file, embed));
                await _store.SaveAsync(path, file, CancellationToken.None).ConfigureAwait(false);
            }));
        }
        finally
        {
            // A failed mask read still keeps a completed DXF read. Retained copies keep their identity.
            if (!ReferenceEquals(priorDxf, file.EmbeddedDxf))
            {
                project.EmbeddedDxf = file.EmbeddedDxf;
            }

            if (!ReferenceEquals(priorMask, file.EmbeddedRegularVisibilityMask))
            {
                project.EmbeddedRegularVisibilityMask = file.EmbeddedRegularVisibilityMask;
            }

            project.EmbeddedDxfName = file.EmbeddedDxfName;
            project.EmbeddedRegularVisibilityMaskName = file.EmbeddedRegularVisibilityMaskName;
            project.SavedAt = file.SavedAt;
            project.SchemaVersion = file.SchemaVersion;
        }

        return ProjectSaveResult.Saved(path, warning);
    }

    private async Task<ProjectFile> CaptureSaveSnapshotAsync(ProjectSaveRequest request)
    {
        ProjectFile project = request.Project;
        request.ApplyUiToSettings(project.Settings);
        PadOverrideService.Capture(project, request.Grid, request.CadPadCustomValues);
        ProjectUiSnapshot snapshot = request.BuildUiSnapshot();
        if (!request.HasCadLoaded && !string.IsNullOrWhiteSpace(project.LastDxfPath))
        {
            snapshot.View.LayerSelections = project.UiSnapshot.View.LayerSelections;
        }

        project.UiSnapshot = snapshot;
        ProjectFile file = CreateSaveSnapshot(project);
        if (CadDocument is not null && DxfEditStateCapture.Capture(CadDocument, file) is { } capture)
        {
            await RunWithOverlayAsync(async () =>
            {
                PersistedDxfEditProjectState edits = await Task.Run(() =>
                {
                    capture();
                    return DxfEditStateCapture.CaptureProjectState(file);
                });
                // The picker and a cancelled save both expose the captured edits on the current document.
                ApplyCadEdits(edits, project);
            });
        }
        else
        {
            ApplyCadEdits(DxfEditStateCapture.CaptureProjectState(project), file);
        }

        return file;
    }

    private static ProjectFile CreateSaveSnapshot(ProjectFile project)
    {
        ProjectSettings source = project.Settings;
        ProjectSettings settings = NotchComputationSettingsSnapshotFactory.Create(source);
        settings.Grid = source.Grid.Copy();
        settings.Matching = source.Matching.Copy();
        settings.View = source.View.Copy();
        settings.IndexMapping = source.IndexMapping.Copy();
        settings.ActiveAreaPixels = source.ActiveAreaPixels.Copy();
        return new ProjectFile
        {
            Settings = settings,
            UiSnapshot = project.UiSnapshot.Copy(),
            SchemaVersion = project.SchemaVersion,
            SavedAt = project.SavedAt,
            LastDxfPath = project.LastDxfPath,
            EmbeddedDxf = project.EmbeddedDxf?.ToArray(),
            EmbeddedDxfName = project.EmbeddedDxfName,
            EmbeddedRegularVisibilityMask = project.EmbeddedRegularVisibilityMask?.ToArray(),
            EmbeddedRegularVisibilityMaskName = project.EmbeddedRegularVisibilityMaskName,
            FreeformOverrides = project.FreeformOverrides,
            CadPadCustomValues = project.CadPadCustomValues,
            DxfLayerRenames = project.DxfLayerRenames,
            DxfRegularMappingOverrides = project.DxfRegularMappingOverrides,
            CadOutputFwDiffIndexOverrides = project.CadOutputFwDiffIndexOverrides,
            CadOutputFwDiffIndexAnchorCadPadId = project.CadOutputFwDiffIndexAnchorCadPadId,
            CadOutputFwDiffIndexAnchorCadPadByIc = project.CadOutputFwDiffIndexAnchorCadPadByIc,
            ExtensionData = project.ExtensionData,
        };
    }

    private static void ApplyCadEdits(PersistedDxfEditProjectState edits, ProjectFile target)
    {
        target.HiddenCadPadIds = edits.HiddenCadPadIds;
        target.VisibleDuplicateCadPadIds = edits.VisibleDuplicateCadPadIds;
        target.DxfCadLayerOverrides = edits.CadLayerOverrides;
        target.DxfCadGeometryOverrides = edits.CadGeometryOverrides;
        target.DxfCombinedCadGroups = edits.CombinedCadGroups;
    }

    /// <summary>Loads, migrates and validates the chosen project before returning it to the UI.</summary>
    public static async Task<ProjectLoadResult> LoadAsync(ProjectLoadRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.CanProceedWithPendingEdits())
        {
            return ProjectLoadResult.Cancelled();
        }

        string? path = await request.PickLoadProjectPathAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return ProjectLoadResult.Cancelled();
        }

        ProjectFile file = await Task.Run(() => JsonProjectStore.Load(path));
        return ProjectLoadResult.Loaded(path, file);
    }

    private static string? TryEmbedDxf(ProjectFile file, bool? embed)
    {
        var sourcePath = file.LastDxfPath;
        var plan = ProjectOverrideSavePolicy.PlanDxfEmbedding(
            embed, embed is true && !string.IsNullOrWhiteSpace(sourcePath) && File.Exists(sourcePath),
            file.EmbeddedDxf, file.EmbeddedDxfName);
        file.EmbeddedDxf = plan.ReadSource ? ReadFileBytes(sourcePath!) : plan.Content;
        file.EmbeddedDxfName = plan.ReadSource ? Path.GetFileName(sourcePath) : plan.Name;
        return plan.Warning;
    }

    private static string? TryEmbedRegularVisibilityMask(ProjectFile file, bool? embed)
    {
        var sourcePath = embed is true ? file.UiSnapshot.Import.RegularVisibilityMaskSourcePath : null;
        var plan = ProjectOverrideSavePolicy.PlanRegularVisibilityMaskEmbedding(
            embed, embed is true && !string.IsNullOrWhiteSpace(sourcePath) && File.Exists(sourcePath), sourcePath,
            file.EmbeddedRegularVisibilityMask, file.EmbeddedRegularVisibilityMaskName);
        file.EmbeddedRegularVisibilityMask = plan.ReadSource ? ReadFileBytes(sourcePath!) : plan.Content;
        file.EmbeddedRegularVisibilityMaskName = plan.ReadSource ? Path.GetFileName(sourcePath) : plan.Name;
        return plan.Warning;
    }

    private static byte[] ReadFileBytes(string path)
    {
        ReadingSource?.Invoke(path);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var content = new MemoryStream();
        stream.CopyTo(content);
        return content.ToArray();
    }
}

public sealed record ProjectSaveRequest(
    ProjectFile Project,
    RegularGrid? Grid,
    IReadOnlyDictionary<int, double> CadPadCustomValues,
    Func<Task<string?>> PickSaveProjectPathAsync,
    Func<Task<bool>>? ConfirmEmbedDxfAsync,
    Func<ProjectUiSnapshot> BuildUiSnapshot,
    Action<ProjectSettings> ApplyUiToSettings,
    bool HasCadLoaded);

public sealed record ProjectSaveResult(bool IsSaved, bool IsCancelled, string? Path, string? EmbedWarning)
{
    public static ProjectSaveResult Cancelled() => new(false, true, null, null);
    public static ProjectSaveResult Saved(string path, string? embedWarning) => new(true, false, path, embedWarning);
}

public sealed record ProjectLoadRequest(
    Func<Task<string?>> PickLoadProjectPathAsync,
    Func<bool> CanProceedWithPendingEdits);

public sealed record ProjectLoadResult(bool IsLoaded, bool IsCancelled, string? Path, ProjectFile? Project)
{
    public static ProjectLoadResult Cancelled() => new(false, true, null, null);
    public static ProjectLoadResult Loaded(string path, ProjectFile project) => new(true, false, path, project);
}
