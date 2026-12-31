// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Export;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ProjectSaveLoadUserWorkRoundTripTests
{
    [AvaloniaFact]
    public async Task BackupKeepsImportedDxfWithTheEditsAfterAnExternalRevisionAsync()
    {
        using var files = new LoadingModeTestScope();
        var original = await DxfCharacterizationWorkspace.OpenAsync(files);
        original.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        var path = files.PathFor("input.dxf");
        TestFiles.CopyOverwriting(CreateTempDxfFile(ReversedPads(original)), path);
        var loaded = await LoadFreshAsync(files);
        await HidePadAsync(loaded, 0);
        var expected = Assert.Single(loaded.CadPads).Layer;
        var next = files.PathFor("next.json");
        await new JsonProjectStore().SaveAsync(next, new ProjectFile(), TestContext.Current.CancellationToken);
        loaded.PickLoadProjectPathAsync = () => Task.FromResult<string?>(next);
        loaded.ProjectDialogs.ConfirmSaveBeforeLoadAsync = _ => Task.FromResult<bool?>(false);

        await loaded.LoadProjectCommand.ExecuteAsync(null);

        var backup = UnsavedProjectBackup.PathFor(files.AppStore.SettingsPath);
        Assert.NotNull(JsonProjectStore.Load(backup).EmbeddedDxf);
        var recovered = files.CreateViewModel(backup);
        await recovered.LoadProjectCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(recovered);
        Assert.Equal(expected, Assert.Single(recovered.CadPads).Layer);
    }

    [AvaloniaFact]
    public async Task EmbedKeepsImportedDxfWhenTheFileChangesDuringEditingAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var reordered = CreateTempDxfFile(ReversedPads(vm));
        await HidePadAsync(vm, 0);
        TestFiles.CopyOverwriting(reordered, files.PathFor("input.dxf"));
        vm.ConfirmEmbedDxfAsync = () => Task.FromResult(true);

        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);

        var loaded = await LoadFreshAsync(files);
        Assert.Equal(Assert.Single(vm.CadPads).Layer, Assert.Single(loaded.CadPads).Layer);
    }

    private static (string Layer, double MinX, double MinY, double MaxX, double MaxY)[] ReversedPads(FreeformHelperViewModel vm) =>
        vm.CadPads.Reverse().Select(static pad =>
            (pad.Layer, pad.Bounds.MinX, pad.Bounds.MinY, pad.Bounds.MaxX, pad.Bounds.MaxY)).ToArray();

    private static async Task HidePadAsync(FreeformHelperViewModel vm, int index)
    {
        await SelectCadPadsAsync(vm, [vm.CadPads[index].Id]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Single(vm.CadPads);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DxfChangedAfterSkipKeepsEditsUntilTheOriginalReturnsAsync(bool unusableCopy)
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        var path = files.PathFor("input.dxf");
        var original = TestFiles.ReadBytes(path);
        var reordered = CreateTempDxfFile(ReversedPads(vm));
        await HidePadAsync(vm, 0);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        if (unusableCopy)
        {
            await StoreUnusableDxfAsync(files, legacy: false);
        }

        TestFiles.CopyOverwriting(reordered, path);

        var loaded = await LoadFreshAsync(files);

        Assert.Empty(loaded.CadPads);
        Assert.Contains("changed", loaded.StatusText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("kept", loaded.StatusText, StringComparison.Ordinal);
        loaded.PickOpenDxfPathAsync = () => Task.FromResult<string?>(path);
        await loaded.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(loaded);
        Assert.Empty(loaded.CadPads);
        Assert.True(await loaded.SaveProjectAsync(), loaded.StatusText);
        Assert.Empty((await LoadFreshAsync(files)).CadPads);
        TestFiles.WriteBytes(path, original);
        Assert.Equal(CaptureVisibleCad(vm), CaptureVisibleCad(await LoadFreshAsync(files)));
    }

    [AvaloniaFact]
    public async Task UnusableEmbeddedDxfFallsBackToTheOriginalFileForPadEditsAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await DxfCharacterizationWorkspace.OpenAsync(files);
        await HidePadAsync(vm, 0);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        await StoreUnusableDxfAsync(files, legacy: true);

        var loaded = await LoadFreshAsync(files);

        Assert.Equal(CaptureVisibleCad(vm), CaptureVisibleCad(loaded));
        Assert.Contains("external DXF", loaded.StatusText, StringComparison.Ordinal);
    }

    [AvaloniaTheory]
    [InlineData("original")]
    [InlineData("missing")]
    [InlineData("older")]
    [InlineData("unreadable")]
    public async Task LegacyBackupKeepsHiddenPadMissingFromEmbeddedDrawingAsync(string external)
    {
        using var files = new LoadingModeTestScope();
        var edited = await DxfCharacterizationWorkspace.OpenAsync(files);
        int hiddenId = edited.CadPads[1].Id;
        await HidePadAsync(edited, 1);
        Assert.True(await edited.SaveProjectAsync(), edited.StatusText);

        // An old backup could still embed the drawing from before the second pad was added.
        var path = files.PathFor("project.json");
        var backup = JsonProjectStore.Load(path);
        backup.DxfSourceSha256 = null;
        string older = CreateTempDxfFile(ReversedPads(edited));
        backup.EmbeddedDxf = TestFiles.ReadBytes(older);
        backup.LastDxfPath = external switch
        {
            "missing" => files.PathFor("missing.dxf"),
            "older" => older,
            "unreadable" => CreateTempDxfFile(),
            _ => backup.LastDxfPath
        };

        await new JsonProjectStore().SaveAsync(path, backup, TestContext.Current.CancellationToken);
        var loaded = await LoadFreshAsync(files);

        if (external == "original")
        {
            Assert.Equal(CaptureVisibleCad(edited), CaptureVisibleCad(loaded));
            Assert.Equal(1, loaded.DeletedCadPadCount);
            Assert.Contains("external DXF", loaded.StatusText, StringComparison.Ordinal);
        }
        else
        {
            Assert.Empty(loaded.CadPads);
            Assert.Contains("missing pads", loaded.StatusText, StringComparison.Ordinal);
            Assert.Contains("The saved DXF edits are kept", loaded.StatusText, StringComparison.Ordinal);
        }

        Assert.True(await loaded.SaveProjectAsync(), loaded.StatusText);
        Assert.Equal(hiddenId, Assert.Single(JsonProjectStore.Load(path).HiddenCadPadIds));
    }

    private static async Task StoreUnusableDxfAsync(LoadingModeTestScope files, bool legacy)
    {
        var path = files.PathFor("project.json");
        var project = JsonProjectStore.Load(path);
        if (legacy)
        {
            project.DxfSourceSha256 = null;
        }

        project.EmbeddedDxf = TestFiles.ReadBytes(CreateTempDxfFile());
        await new JsonProjectStore().SaveAsync(path, project, TestContext.Current.CancellationToken);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReopeningAfterDxfReorderUsesEmbeddedDrawingOnlyForPadEditsAsync(bool hidePad)
    {
        using var files = new LoadingModeTestScope();
        var original = await DxfCharacterizationWorkspace.OpenAsync(files);
        var reversed = ReversedPads(original);
        if (hidePad)
        {
            await HidePadAsync(original, 0);
        }

        original.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        var revised = await DxfCharacterizationWorkspace.OpenAsync(files, pads: reversed);
        var loaded = await LoadFreshAsync(files);

        var expected = hidePad ? original : revised;
        Assert.Equal(CaptureVisibleCad(expected), CaptureVisibleCad(loaded));
        Assert.Equal(await ExportDxfAsync(expected, files.PathFor("before.dxf")),
            await ExportDxfAsync(loaded, files.PathFor("after.dxf")));

        loaded.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        Assert.True(await loaded.SaveProjectAsync(), loaded.StatusText);
        File.Delete(files.PathFor("input.dxf"));
        Assert.Equal(CaptureVisibleCad(expected), CaptureVisibleCad(await LoadFreshAsync(files)));
    }

    [AvaloniaFact]
    public async Task EmbeddingAfterDxfFallbackKeepsTheUsableDrawingAsync()
    {
        using var files = new LoadingModeTestScope();
        var original = await DxfCharacterizationWorkspace.OpenAsync(files);
        original.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        TestFiles.CopyOverwriting(CreateTempDxfFile(), files.PathFor("input.dxf"));

        var loaded = await LoadFreshAsync(files);
        Assert.Contains("Using the DXF copy stored in the project", loaded.StatusText, StringComparison.Ordinal);
        loaded.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        Assert.True(await loaded.SaveProjectAsync(), loaded.StatusText);

        Assert.Equal(CaptureVisibleCad(original), CaptureVisibleCad(await LoadFreshAsync(files)));
    }

    [AvaloniaFact]
    public async Task SaveLoadKeepsEditsOnTheSamePadsAfterImportChoicesChangeAsync()
    {
        using var files = new LoadingModeTestScope();
        // An open polyline comes between the two closed pads in this drawing.
        var path = DxfSinglePassImportTests.WriteTempDxf(0);
        try
        {
            var vm = files.CreateViewModel();
            vm.ImportOnlyClosedPolylines = true;
            vm.ImportBlockPolylines = false;
            vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(path);
            await vm.OpenDxfCommand.ExecuteAsync(null);
            await WaitForGridRebuildAsync(vm);
            Assert.Equal(2, vm.CadPads.Count);
            await SelectCadPadsAsync(vm, [vm.CadPads.Max(static pad => pad.Id)]);
            vm.DeleteSelectedCadPadsCommand.Execute(null);
            await WaitForGridRebuildAsync(vm);
            var visible = CaptureVisibleCad(vm);
            Assert.Single(visible);

            vm.ImportOnlyClosedPolylines = false;
            vm.ImportBlockPolylines = true;
            Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
            var loaded = await LoadFreshAsync(files);

            Assert.Equal(visible, CaptureVisibleCad(loaded));
            Assert.True(loaded.ImportOnlyClosedPolylines);
            Assert.False(loaded.ImportBlockPolylines);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public async Task SaveLoadPreservesEditedDxfExportAndManualRegularWorkAsync()
    {
        using var files = new LoadingModeTestScope();
        var original = await OpenAsync(files,
            ("signal", 0, 0, 8, 20), ("signal", 10, 0, 20, 20),
            ("signal", 18, 0, 28, 20), ("signal", 30, 0, 40, 20), ("aux", 0, 25, 8, 30));
        await EditDxfAsync(original);
        await ApplyManualRegularWorkAsync(original);
        var expectedPads = CaptureVisibleCad(original);
        var expectedGrid = CaptureRegularWork(original);
        var expectedCounts = CaptureEditCounts(original);
        var overrideId = original.CadPads[0].Id;
        var expectedDxf = await ExportDxfAsync(original, files.PathFor("before.dxf"));
        Assert.Equal(2, expectedPads.Length);
        Assert.Equal((3, 1, 1, 1), expectedCounts);
        Assert.Contains("LWPOLYLINE", expectedDxf, StringComparison.Ordinal);
        Assert.DoesNotContain("\naux\n", expectedDxf.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);

        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        var loaded = await LoadFreshAsync(files);

        Assert.Equal(expectedPads, CaptureVisibleCad(loaded));
        Assert.Equal(expectedGrid, CaptureRegularWork(loaded));
        Assert.Equal(expectedCounts, CaptureEditCounts(loaded));
        Assert.True(loaded.TryGetCadOutputFwDiffIndex(overrideId, out var diff));
        Assert.Equal(37, diff);
        Assert.Equal(expectedDxf, await ExportDxfAsync(loaded, files.PathFor("after.dxf")));
    }

    [AvaloniaFact]
    public async Task SaveLoadManualSizesTagsAndFwDiffProduceTheSameNotchFileAsync()
    {
        using var files = new LoadingModeTestScope();
        var original = await OpenAsync(files, ("signal", 7, 3.5, 13, 6.5));
        // The export refuses a diff outside the 2x2 panel, so this round trip uses one inside it.
        const int panelDiff = 2;
        await ApplyManualRegularWorkAsync(original, panelDiff);
        var expectedGrid = CaptureRegularWork(original);
        var cadId = Assert.Single(original.CadPads).Id;
        var expected = await ExportNotchProfileAsync(original, NotchExportProfile.Release, files.PathFor("before.c"));
        Assert.Contains("//   Sections: v2.1=empty, v2.2=present", expected, StringComparison.Ordinal);

        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        var loaded = await LoadFreshAsync(files);
        var actual = await ExportNotchProfileAsync(loaded, NotchExportProfile.Release, files.PathFor("after.c"));

        Assert.Equal(expectedGrid, CaptureRegularWork(loaded));
        Assert.Equal(panelDiff, loaded.GetCadOutputFwDiffIndexOverride(cadId));
        Assert.True(loaded.TryGetCadOutputFwDiffIndex(cadId, out var diff));
        Assert.Equal(panelDiff, diff);
        Assert.Equal(expected, actual);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveLoadKeepsTheStep3PreviewOfAToFullPadAsync(bool replayStep2)
    {
        using var files = new LoadingModeTestScope();
        var original = await OpenAsync(files, ("signal", 7, 3.5, 13, 6.5));
        original.AutoReplayStep2AfterProjectLoad = replayStep2;
        await original.MatchCommand.ExecuteAsync(null);
        var cadId = Assert.Single(original.CadPads).Id;
        original.ShowNotchCanvasPreview = true;
        await SelectCadPadsAsync(original, [cadId]);
        await original.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview);
        Assert.True(original.NotchCanvasPreviewItems.Count == 1, "before save: " + original.StatusText);
        var expected = original.NotchCanvasPreviewItems[0];
        Assert.True(expected.IsToFullEnabled);
        Assert.NotEmpty(expected.ToFullFinalOutlinePolygons);

        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        var loaded = await LoadFreshAsync(files);
        await SelectCadPadsAsync(loaded, [cadId]);
        var step = await loaded.RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview);

        Assert.True(loaded.NotchCanvasPreviewItems.Count == 1,
            $"after load: ready={step.IsReady}, show={loaded.ShowNotchCanvasPreview}, status={loaded.StatusText}");
        var actual = loaded.NotchCanvasPreviewItems[0];
        Assert.True(actual.IsToFullEnabled);
        Assert.Equal(expected.ToFullRatio, actual.ToFullRatio, 9);
        Assert.Equal(expected.ToFullFinalOutlinePolygons.Select(CaptureVertices),
            actual.ToFullFinalOutlinePolygons.Select(CaptureVertices));
    }

    [AvaloniaFact]
    public async Task SaveLoadWithReplayPreservesManualNoneAndXAndYAndXYAsync()
    {
        using var files = new LoadingModeTestScope();
        var original = await OpenAsync(files, ("signal", 0, 0, 40, 20));
        original.AutoReplayStep2AfterProjectLoad = true;
        original.EnableAutoDetectXy = true;
        await original.MatchCommand.ExecuteAsync(null);
        await original.AutoDetectFreeformsCommand.ExecuteAsync(null);
        Assert.All(original.RegularPads, static pad => Assert.Equal(FreeformType.XYWay, pad.Freeform));
        ApplyManualTags(original);
        Assert.Equal([FreeformType.None, FreeformType.XWay, FreeformType.YWay, FreeformType.XYWay],
            original.RegularPads.OrderBy(static pad => pad.Index).Select(static pad => pad.Freeform));

        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        var loaded = await LoadFreshAsync(files);

        Assert.Equal([FreeformType.None, FreeformType.XWay, FreeformType.YWay, FreeformType.XYWay],
            loaded.RegularPads.OrderBy(static pad => pad.Index).Select(static pad => pad.Freeform));
        Assert.Contains("Step 2 freeform restored", loaded.StatusText, StringComparison.Ordinal);
        var nonePad = Assert.Single(loaded.RegularPads, static pad => pad.Freeform == FreeformType.None);
        var snapshot = loaded.BuildRegularPadInspectorSnapshot(nonePad.RegularPadId,
            includeMatchDetails: true, includeRuleTrace: true);
        var regular = Assert.IsType<RegularPadInspectorSnapshot>(snapshot?.Regular);
        Assert.Equal("Override", regular.FreeformSource);
        var trace = Assert.Single(regular.RuleTrace, static entry => entry.Rule == "Freeform");
        Assert.Contains("Source: Override", trace.Detail, StringComparison.Ordinal);

        var legacy = JsonProjectStore.Load(files.PathFor("project.json"));
        Assert.True(legacy.FreeformOverrides.Remove(nonePad.Index));
        await new JsonProjectStore().SaveAsync(files.PathFor("project.json"), legacy, TestContext.Current.CancellationToken);
        var legacyLoaded = await LoadFreshAsync(files);
        Assert.Equal([FreeformType.XYWay, FreeformType.XWay, FreeformType.YWay, FreeformType.XYWay],
            legacyLoaded.RegularPads.OrderBy(static pad => pad.Index).Select(static pad => pad.Freeform));
    }

    [AvaloniaFact]
    public async Task SaveLoadWithoutReplayPreservesManualNoneForLaterReplayAsync()
    {
        using var files = new LoadingModeTestScope();
        var original = await OpenAsync(files, ("signal", 0, 0, 40, 20));
        original.EnableAutoDetectXy = true;
        var padIndex = original.RegularPads.Min(static pad => pad.Index);
        original.ApplyCanvasSelection([], [padIndex]);
        original.SetFreeformNoneCommand.Execute(null);

        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        var loaded = await LoadFreshAsync(files);

        Assert.False(loaded.AutoReplayStep2AfterProjectLoad);
        Assert.All(loaded.RegularPads, static pad => Assert.Equal(FreeformType.None, pad.Freeform));
        var savedOverride = Assert.Single(JsonProjectStore.Load(files.PathFor("project.json")).FreeformOverrides);
        Assert.Equal(padIndex, savedOverride.Key);
        Assert.Equal(FreeformType.None, savedOverride.Value);
        loaded.AutoReplayStep2AfterProjectLoad = true;
        Assert.True(await loaded.SaveProjectAsync(), loaded.StatusText);

        var replayed = await LoadFreshAsync(files);

        Assert.Equal([FreeformType.None, FreeformType.XYWay, FreeformType.XYWay, FreeformType.XYWay],
            replayed.RegularPads.OrderBy(static pad => pad.Index).Select(static pad => pad.Freeform));
        Assert.Contains("Step 2 freeform restored", replayed.StatusText, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task SaveTwiceWithoutEditsPreservesAllContentExceptSaveTimestampAsync()
    {
        using var files = new LoadingModeTestScope();
        var vm = await OpenAsync(files, ("signal", 0, 0, 40, 20));
        await ApplyManualRegularWorkAsync(vm);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        var first = await ReadProjectWithoutSaveTimestampAsync(files);

        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        var second = await ReadProjectWithoutSaveTimestampAsync(files);

        Assert.Equal(first, second);
        Assert.False(vm.HasUnsavedChanges);
    }

    [AvaloniaFact]
    public async Task MissingUnembeddedDxfWarnsAndResavingPreservesDxfEditsAndManualRegularWorkAsync()
    {
        using var files = new LoadingModeTestScope();
        var original = await OpenAsync(files, ("signal", 0, 0, 40, 20), ("signal", 50, 0, 60, 20));
        await SelectCadPadsAsync(original, [original.CadPads[1].Id]);
        original.DeleteSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(original);
        await ApplyManualRegularWorkAsync(original);
        var expectedGrid = CaptureRegularWork(original);
        var cadId = Assert.Single(original.CadPads).Id;
        Assert.True(await original.SaveProjectAsync(), original.StatusText);
        var before = JsonProjectStore.Load(files.PathFor("project.json"));
        Assert.Single(before.HiddenCadPadIds);
        Assert.Null(before.EmbeddedDxf);
        File.Delete(files.PathFor("input.dxf"));

        var loaded = await LoadFreshAsync(files);

        Assert.Empty(loaded.CadPads);
        Assert.Equal(expectedGrid, CaptureRegularWork(loaded));
        Assert.Equal(37, loaded.GetCadOutputFwDiffIndexOverride(cadId));
        Assert.StartsWith("Warning: The DXF file was not found:", loaded.StatusText, StringComparison.Ordinal);
        Assert.Contains(before.LastDxfPath!, loaded.StatusText, StringComparison.Ordinal);
        Assert.Contains("The saved DXF edits are kept", loaded.StatusText, StringComparison.Ordinal);
        loaded.MatchThreshold = 0.42m;
        Assert.True(await loaded.SaveProjectAsync(), loaded.StatusText);
        var after = JsonProjectStore.Load(files.PathFor("project.json"));
        Assert.Equal(before.LastDxfPath, after.LastDxfPath);
        Assert.Equal(before.FreeformOverrides.OrderBy(static pair => pair.Key),
            after.FreeformOverrides.OrderBy(static pair => pair.Key));
        Assert.Equal(37, after.CadOutputFwDiffIndexOverrides[cadId]);
        Assert.True(before.HiddenCadPadIds.SetEquals(after.HiddenCadPadIds));
        Assert.Equal(0.42, after.Settings.Matching.MatchThreshold);
        Assert.Equal(expectedGrid, CaptureRegularWork(await LoadFreshAsync(files)));
    }

    private static async Task<FreeformHelperViewModel> OpenAsync(LoadingModeTestScope files,
        params (string Layer, double MinX, double MinY, double MaxX, double MaxY)[] pads)
    {
        var generatedPath = CreateTempDxfFile(pads);
        try
        {
            TestFiles.CopyOverwriting(generatedPath, files.PathFor("input.dxf"));
        }
        finally
        {
            File.Delete(generatedPath);
        }

        var vm = files.CreateViewModel();
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(files.PathFor("input.dxf"));
        vm.ActiveAreaWidth = 40;
        vm.ActiveAreaHeight = 20;
        vm.GridPaddingPercent = 0;
        vm.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
        vm.AutoReplayStep2AfterProjectLoad = false;
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = 2;
        cascade.YChannels = 2;
        vm.EnableV21 = false;
        vm.EnableV22 = true;
        vm.SelectedNotchExportFileTypeOption = Assert.Single(vm.NotchExportFileTypeOptions,
            static option => option.Value == FreeformHelperViewModel.NotchExportFileType.Cv22);
        await WaitForGridRebuildAsync(vm);
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Equal(pads.Length, vm.CadPads.Count);
        Assert.Equal(4, vm.RegularPads.Count);
        return vm;
    }

    private static async Task<FreeformHelperViewModel> LoadFreshAsync(LoadingModeTestScope files)
    {
        var loaded = files.CreateViewModel();
        await loaded.LoadProjectCommand.ExecuteAsync(null);
        await WaitForGridRebuildAsync(loaded);
        Assert.Equal(ProjectSessionMode.Ready, loaded.SessionMode);
        Assert.False(loaded.HasUnsavedChanges);
        return loaded;
    }

    private static async Task EditDxfAsync(FreeformHelperViewModel vm)
    {
        var ids = vm.CadPads.Where(static pad => pad.Layer == "signal")
            .OrderBy(static pad => pad.Bounds.MinX).Select(static pad => pad.Id).ToArray();
        await SelectCadPadsAsync(vm, [ids[0]]);
        vm.DeleteSelectedCadPadsCommand.Execute(null);
        await SelectCadPadsAsync(vm, [ids[1], ids[2]]);
        vm.CombineSelectedCadPadsCommand.Execute(null);
        await SelectCadPadsAsync(vm, [ids[3]]);
        vm.DxfEditRotationDegrees = 30m;
        vm.RotateSelectedCadPadsCommand.Execute(null);
        await SelectCadPadsAsync(vm, [ids[3]]);
        vm.DxfEditNewLayerName = "manual";
        vm.CreateLayerAndMoveSelectedCadPadsCommand.Execute(null);
        await WaitForGridRebuildAsync(vm);
        Assert.Single(vm.LayerToggles, static layer => layer.Name == "aux").IsSelected = false;
        await WaitForGridRebuildAsync(vm);
    }

    private static async Task ApplyManualRegularWorkAsync(FreeformHelperViewModel vm, int fwDiff = 37)
    {
        vm.ApplySizingToCells([0], [0], 6m, 7m);
        await WaitForGridRebuildAsync(vm);
        var resized = Assert.Single(vm.RegularPads, static pad => pad.Row == 0 && pad.Col == 0);
        Assert.Equal(6, resized.Bounds.Width, 6);
        Assert.Equal(7, resized.Bounds.Height, 6);
        await vm.MatchCommand.ExecuteAsync(null);
        ApplyManualTags(vm);
        Assert.False(vm.TryGetCadOutputFwDiffIndex(vm.CadPads[0].Id, out var automatic) && automatic == fwDiff);
        vm.SetCadOutputFwDiffIndexOverride(vm.CadPads[0].Id, fwDiff);
        Assert.True(vm.TryGetCadOutputFwDiffIndex(vm.CadPads[0].Id, out var diff));
        Assert.Equal(fwDiff, diff);
    }

    private static void ApplyManualTags(FreeformHelperViewModel vm)
    {
        var pads = vm.RegularPads.OrderBy(static pad => pad.Index).ToArray();
        vm.ApplyCanvasSelection([], [pads[0].Index]);
        vm.SetFreeformXYCommand.Execute(null);
        vm.SetFreeformNoneCommand.Execute(null);
        vm.ApplyCanvasSelection([], [pads[1].Index]);
        vm.SetFreeformXCommand.Execute(null);
        vm.ApplyCanvasSelection([], [pads[2].Index]);
        vm.SetFreeformYCommand.Execute(null);
        vm.ApplyCanvasSelection([], [pads[3].Index]);
        vm.SetFreeformXYCommand.Execute(null);
        Assert.Equal([FreeformType.None, FreeformType.XWay, FreeformType.YWay, FreeformType.XYWay],
            pads.Select(static pad => pad.Freeform));
    }

    private static string[] CaptureVisibleCad(FreeformHelperViewModel vm) => vm.CadPads.OrderBy(static pad => pad.Id)
        .Select(static pad => FormattableString.Invariant($"{pad.Id}:{pad.Layer}:{CaptureVertices(pad.Polygon)}"))
        .ToArray();

    private static string[] CaptureRegularWork(FreeformHelperViewModel vm) => vm.RegularPads.OrderBy(static pad => pad.Index)
        .Select(static pad => FormattableString.Invariant(
            $"{pad.Index}:{pad.Row}:{pad.Col}:{pad.Freeform}:{CaptureVertices(pad.Polygon)}"))
        .ToArray();

    private static string CaptureVertices(Polygon2 polygon) => string.Join(";",
        polygon.Vertices.Select(static point => FormattableString.Invariant($"{point.X:R},{point.Y:R}")));

    private static (int Hidden, int Combined, int Relayered, int Rotated) CaptureEditCounts(FreeformHelperViewModel vm) =>
        (vm.DeletedCadPadCount, vm.CombinedCadPadCount, vm.RelayeredCadPadCount, vm.RotatedCadPadCount);

    private static async Task<string> ExportDxfAsync(FreeformHelperViewModel vm, string path)
    {
        vm.PickSaveExportPathAsync = (_, _) => Task.FromResult<string?>(path);
        await vm.ExportDxfVisibleCommand.ExecuteAsync(null);
        Assert.True(File.Exists(path), vm.StatusText);
        return await TestFiles.ReadContentAsync(path, TestContext.Current.CancellationToken);
    }

    private static async Task<string> ReadProjectWithoutSaveTimestampAsync(LoadingModeTestScope files)
    {
        var text = await TestFiles.ReadContentAsync(files.PathFor("project.json"), TestContext.Current.CancellationToken);
        // JsonProjectStore updates savedAt on every save; compare every other character as written.
        const string key = "\"savedAt\": \"";
        var valueStart = text.IndexOf(key, StringComparison.Ordinal);
        Assert.True(valueStart >= 0, text);
        valueStart += key.Length;
        var valueEnd = text.IndexOf('"', valueStart);
        Assert.True(valueEnd > valueStart, text);
        return string.Concat(text.AsSpan(0, valueStart), "<savedAt>", text.AsSpan(valueEnd));
    }
}
