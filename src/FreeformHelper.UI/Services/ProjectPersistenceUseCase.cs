using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Single entry point for project file persistence (save/load).
/// Handles disk I/O and schema-compatible round-tripping; UI is responsible for status updates and applying loaded state.
/// </summary>
public sealed class ProjectPersistenceUseCase
{
    private readonly JsonProjectStore _store;

    public ProjectPersistenceUseCase(JsonProjectStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public async Task<ProjectSaveResult> SaveAsync(ProjectSaveRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        request.ApplyUiToSettings(request.Project.Settings);
        PadOverrideService.Capture(request.Project, request.Grid, request.CadPadCustomValues);
        ProjectUiSnapshot snapshot = request.BuildUiSnapshot();
        if (!request.HasCadLoaded && !string.IsNullOrWhiteSpace(request.Project.LastDxfPath))
        {
            snapshot.View.LayerSelections = request.Project.UiSnapshot.View.LayerSelections;
        }

        request.Project.UiSnapshot = snapshot;

        var path = await request.PickSaveProjectPathAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return ProjectSaveResult.Cancelled();
        }

        bool? embed = request.HasCadLoaded && request.ConfirmEmbedDxfAsync is not null
            ? await request.ConfirmEmbedDxfAsync()
            : null;
        var embedWarning = ProjectOverrideSavePolicy.CombineWarnings(
            TryEmbedDxf(request, embed),
            request.HasLoadedEmbeddedMask ? null : TryEmbedRegularVisibilityMask(request.Project, embed));

        await _store.SaveAsync(path, request.Project, CancellationToken.None);
        return ProjectSaveResult.Saved(path, embedWarning);
    }

    public static async Task<ProjectLoadResult> LoadAsync(ProjectLoadRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.CanProceedWithPendingEdits())
        {
            return ProjectLoadResult.Cancelled();
        }

        var path = await request.PickLoadProjectPathAsync();
        if (string.IsNullOrWhiteSpace(path))
        {
            return ProjectLoadResult.Cancelled();
        }

        var file = JsonProjectStore.Load(path);
        return ProjectLoadResult.Loaded(path, file);
    }

    private static string? TryEmbedDxf(ProjectSaveRequest request, bool? embed)
    {
        var file = request.Project;
        // A backup keeps the project's embedding choice, but its drawing must match the current edits.
        var loaded = embed is true || file.EmbeddedDxf is not null ? request.LoadedDxf : default;
        var sourcePath = loaded.Content is null ? file.LastDxfPath : null;
        var plan = ProjectOverrideSavePolicy.PlanDxfEmbedding(
            embed, embed is true && !string.IsNullOrWhiteSpace(sourcePath) && File.Exists(sourcePath),
            loaded.Content ?? file.EmbeddedDxf, loaded.Name ?? file.EmbeddedDxfName);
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
    bool HasCadLoaded,
    (byte[]? Content, string? Name) LoadedDxf = default,
    bool HasLoadedEmbeddedMask = false);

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
