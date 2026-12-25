// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using CommunityToolkit.Mvvm.Input;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.CadExport;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.UseCases.ProjectLoad;
using FreeformHelper.UI.ViewModels.Project;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfWorkspaceViewModel
{
    /// <summary>Gets the existing edit child, composed once with the session ports.</summary>
    public DxfEditViewModel DxfEdit { get; internal set; } = null!;

    /// <summary>Gets the existing export child, retaining its guarded command instances.</summary>
    public CadExportViewModel CadExport { get; internal set; } = null!;

    /// <summary>Gets the guarded command that opens a DXF file.</summary>
    public IAsyncRelayCommand OpenDxfCommand { get; internal set; } = null!;

    private CadImportChoices ImportChoices { get; set; } = null!;

    internal IDxfLayerCatalog CatalogSource { get; set; } = null!;

    internal void InitializeImportChoices(Action<bool, bool, Action<bool>, string> trackUndo) =>
        ImportChoices = new CadImportChoices(trackUndo, OnPropertyChanging, OnPropertyChanged);

    /// <summary>Gets or sets whether import accepts only closed polylines.</summary>
    public bool ImportOnlyClosedPolylines
    {
        get => ImportChoices.ImportOnlyClosedPolylines;
        set => ImportChoices.ImportOnlyClosedPolylines = value;
    }

    /// <summary>Gets or sets whether import includes block polylines.</summary>
    public bool ImportBlockPolylines
    {
        get => ImportChoices.ImportBlockPolylines;
        set => ImportChoices.ImportBlockPolylines = value;
    }

    internal DxfImportOptions BuildDxfOptions() => new()
    {
        OnlyClosedPolylines = ImportOnlyClosedPolylines,
        IncludeBlockPolylines = ImportBlockPolylines,
    };

    internal void ClearLayerCatalog() => CatalogSource.Clear();

    internal Task TryLoadLayerCatalogFromPathAsync(string path) =>
        Task.Run(() => CatalogSource.TryLoadFromPath(path));

    internal Task TryLoadLayerCatalogFromEmbeddedAsync(byte[]? data) =>
        Task.Run(() => CatalogSource.TryLoadFromEmbedded(data));

    internal async Task OpenDxfAsync(
        Func<Func<Task<string?>>?> getPickPathAsync,
        Func<bool> canProceedWithPendingEdits,
        Action<string> setStatus,
        ProjectPersistenceCoordinator persistence,
        Func<string, Func<DxfImportOptions>, Task> importAsync)
    {
        if (getPickPathAsync() is null)
        {
            setStatus("Open DXF: dialog handler not wired.");
            return;
        }

        if (!canProceedWithPendingEdits())
        {
            return;
        }

        await persistence.OpenDxfAsync(getPickPathAsync()!, path => importAsync(path, BuildDxfOptions));
    }

    internal async Task<(long DxfElapsedMs, DxfCombinedGroupReplayResult? CombinedGroupReplay)> LoadProjectCadAsync(
        ProjectFile file,
        Action<string> reportProgress,
        DxfProjectCadOperations operations)
    {
        var dxfOptions = BuildDxfOptions();
        var dxfLoadSw = Stopwatch.StartNew();
        var loaded = await Task.Run(() => operations.TryLoad(dxfOptions));
        dxfLoadSw.Stop();
        var dxfElapsedMs = dxfLoadSw.ElapsedMilliseconds;
        if (loaded is null)
        {
            // Nothing rebuilds the index map without CAD, so the previous project's summary would stay.
            operations.ClearVisibleIndexMap();
            return (dxfElapsedMs, operations.KeepEditsWithoutCad());
        }

        var persistedDxfEditState = DxfEditStateCapture.CaptureProjectState(file);
        if (loaded.CatalogPath is { } catalogPath)
        {
            await TryLoadLayerCatalogFromPathAsync(catalogPath);
        }
        else
        {
            await TryLoadLayerCatalogFromEmbeddedAsync(file.EmbeddedDxf);
        }

        await loaded.ApplyAsync();
        operations.ApplyImportSnapshot();
        var combinedGroupReplay = operations.ReplayEdits(persistedDxfEditState, loaded.FallbackWarning);
        reportProgress(loaded.BuildStatus());
        loaded.LogOutcome();
        return (dxfElapsedMs, combinedGroupReplay);
    }

    internal async Task ApplyCadLoadAsync(
        CadPadSet cad,
        CadPadExactDuplicateSanitizationResult duplicates,
        CadDocumentSession document,
        DxfCadLoadOperations operations)
    {
        operations.ReplaceDocumentAndResetMask(cad);
        document.ClearAutoHiddenDuplicates();
        operations.ClearRuntimeEdits();
        operations.SetAutoHiddenDuplicates(duplicates);
        operations.ResetBaseline(cad);
        operations.SyncHidden();
        operations.SyncCombined();
        operations.SyncDuplicates();
        document.InvalidateFilteredCad();

        await operations.PublishLayersAsync(() => CatalogSource.Catalog);
    }
}
