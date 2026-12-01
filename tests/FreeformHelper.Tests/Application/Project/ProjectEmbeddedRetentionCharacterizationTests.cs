// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class ProjectEmbeddedRetentionCharacterizationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task SaveAsync_WithoutEmbeddingPromptPreservesBothCopiesAsync(bool hasCad, bool hasConfirmation)
    {
        var project = EmbeddedProject();
        var path = TestFiles.NewTempFilePath("ly11-keep-", ".json");
        var request = Request(project, path) with
        {
            HasCadLoaded = hasCad,
            ConfirmEmbedDxfAsync = hasConfirmation ? () => throw new InvalidOperationException("Must not prompt without CAD.") : null,
        };

        var result = await new ProjectPersistenceUseCase(new JsonProjectStore()).SaveAsync(request);

        Assert.True(result.IsSaved);
        Assert.Null(result.EmbedWarning);
        AssertCopies(project, JsonProjectStore.Load(path));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public async Task SaveAsync_EmptyCopiesAreRetainedAndOnlyNullNamesGetDefaultsAsync(string? name)
    {
        var project = new ProjectFile
        {
            EmbeddedDxf = [],
            EmbeddedDxfName = name,
            EmbeddedRegularVisibilityMask = [],
            EmbeddedRegularVisibilityMaskName = name,
        };
        var path = TestFiles.NewTempFilePath("ly11-empty-", ".json");

        var result = await new ProjectPersistenceUseCase(new JsonProjectStore()).SaveAsync(Request(project, path));

        Assert.Null(result.EmbedWarning);
        var saved = JsonProjectStore.Load(path);
        Assert.Empty(Assert.IsType<byte[]>(saved.EmbeddedDxf));
        Assert.Empty(Assert.IsType<byte[]>(saved.EmbeddedRegularVisibilityMask));
        Assert.Equal(name ?? "embedded.dxf", saved.EmbeddedDxfName);
        Assert.Equal(name ?? "SeeRegular.csv", saved.EmbeddedRegularVisibilityMaskName);
    }

    [Fact]
    public async Task SaveAsync_AvailableSourcesReplaceOldCopiesEvenWhenMaskDisabledAsync()
    {
        var project = EmbeddedProject();
        var dxfPath = TestFiles.NewTempFilePath("ly11-source-", ".dxf");
        var maskPath = TestFiles.NewTempFilePath("ly11-source-", ".csv");
        TestFiles.WriteText(dxfPath, "0\r\nSECTION\r\n2\r\nENTITIES\r\n0\r\nENDSEC\r\n0\r\nEOF\r\n");
        TestFiles.WriteText(maskPath, "Xch:\"2\",Ych:\"1\"\r\ntimestamp(0:0:0),DiffData,10,0\r\n");
        project.LastDxfPath = dxfPath;
        var path = TestFiles.NewTempFilePath("ly11-replace-", ".json");
        var snapshot = new ProjectUiSnapshot { Import = new() { RegularVisibilityMaskSourcePath = maskPath, UseRegularVisibilityMask = false } };

        var result = await new ProjectPersistenceUseCase(new JsonProjectStore()).SaveAsync(Request(project, path) with { BuildUiSnapshot = () => snapshot });

        Assert.True(result.IsSaved);
        Assert.Null(result.EmbedWarning);
        var saved = JsonProjectStore.Load(path);
        Assert.Equal(TestFiles.ReadBytes(dxfPath), saved.EmbeddedDxf);
        Assert.Equal(Path.GetFileName(dxfPath), saved.EmbeddedDxfName);
        Assert.Equal(TestFiles.ReadBytes(maskPath), saved.EmbeddedRegularVisibilityMask);
        Assert.Equal(Path.GetFileName(maskPath), saved.EmbeddedRegularVisibilityMaskName);
        Assert.False(saved.UiSnapshot.Import.UseRegularVisibilityMask);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveAsync_LockedSourceThrowsWithoutFallbackAndKeepsEarlierMutationsAsync(bool lockMask)
    {
        var project = EmbeddedProject();
        var dxfPath = TestFiles.NewTempFilePath("ly11-read-", ".dxf");
        var maskPath = TestFiles.NewTempFilePath("ly11-read-", ".csv");
        TestFiles.WriteText(dxfPath, "0\r\nEOF\r\n");
        TestFiles.WriteText(maskPath, "DiffData,10,0\r\n");
        project.LastDxfPath = dxfPath;
        var path = TestFiles.NewTempFilePath("ly11-failure-", ".json");
        var snapshot = new ProjectUiSnapshot { Import = new() { RegularVisibilityMaskSourcePath = maskPath } };
        var request = Request(project, path) with { BuildUiSnapshot = () => snapshot };
        var oldDxf = project.EmbeddedDxf;
        var oldMask = project.EmbeddedRegularVisibilityMask;
        using var locked = new FileStream(lockMask ? maskPath : dxfPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await Assert.ThrowsAsync<IOException>(() => new ProjectPersistenceUseCase(new JsonProjectStore()).SaveAsync(request));

        Assert.False(File.Exists(path));
        Assert.Same(oldMask, project.EmbeddedRegularVisibilityMask);
        Assert.Equal("old.csv", project.EmbeddedRegularVisibilityMaskName);
        Assert.Equal(lockMask ? TestFiles.ReadBytes(dxfPath) : oldDxf, project.EmbeddedDxf);
        Assert.Equal(lockMask ? Path.GetFileName(dxfPath) : "old.dxf", project.EmbeddedDxfName);
    }

    [Fact]
    public async Task SaveAsync_CancelledPickerCapturesStateButNeverPromptsOrChangesCopiesAsync()
    {
        var project = EmbeddedProject();
        var snapshot = new ProjectUiSnapshot();
        var request = Request(project, null) with
        {
            ApplyUiToSettings = settings => settings.Grid.XChannels = 17,
            BuildUiSnapshot = () => snapshot,
            ConfirmEmbedDxfAsync = () => throw new InvalidOperationException("Must not prompt after cancellation."),
        };

        var result = await new ProjectPersistenceUseCase(new JsonProjectStore()).SaveAsync(request);

        Assert.True(result.IsCancelled);
        Assert.Equal(17, project.Settings.Grid.XChannels);
        Assert.Same(snapshot, project.UiSnapshot);
        AssertCopies(EmbeddedProject(), project);
    }

    [Theory]
    [InlineData(null, "Embed DXF skipped: source file not available.")]
    [InlineData(" \t", "Embed DXF skipped: source file not available.")]
    [InlineData("missing.csv", "Embed DXF skipped: source file not available. Embed SeeRegular mask skipped: source file not available.")]
    public async Task SaveAsync_DxfAndMaskDifferOnAbsentPathWarningsAndKeepOrphanNamesAsync(string? maskPath, string warning)
    {
        var project = new ProjectFile { EmbeddedDxfName = "orphan.dxf", EmbeddedRegularVisibilityMaskName = "orphan.csv" };
        var path = TestFiles.NewTempFilePath("ly11-warning-", ".json");
        var snapshot = new ProjectUiSnapshot { Import = new() { RegularVisibilityMaskSourcePath = maskPath } };

        var result = await new ProjectPersistenceUseCase(new JsonProjectStore()).SaveAsync(Request(project, path) with { BuildUiSnapshot = () => snapshot });

        Assert.Equal(warning, result.EmbedWarning);
        var saved = JsonProjectStore.Load(path);
        Assert.Null(saved.EmbeddedDxf);
        Assert.Null(saved.EmbeddedRegularVisibilityMask);
        Assert.Equal("orphan.dxf", saved.EmbeddedDxfName);
        Assert.Equal("orphan.csv", saved.EmbeddedRegularVisibilityMaskName);
    }

    private static ProjectFile EmbeddedProject() => new()
    {
        EmbeddedDxf = [1],
        EmbeddedDxfName = "old.dxf",
        EmbeddedRegularVisibilityMask = [2],
        EmbeddedRegularVisibilityMaskName = "old.csv",
    };

    private static void AssertCopies(ProjectFile expected, ProjectFile actual)
    {
        Assert.Equal(expected.EmbeddedDxf, actual.EmbeddedDxf);
        Assert.Equal(expected.EmbeddedDxfName, actual.EmbeddedDxfName);
        Assert.Equal(expected.EmbeddedRegularVisibilityMask, actual.EmbeddedRegularVisibilityMask);
        Assert.Equal(expected.EmbeddedRegularVisibilityMaskName, actual.EmbeddedRegularVisibilityMaskName);
    }

    private static ProjectSaveRequest Request(ProjectFile project, string? path) => new(
        Project: project, Grid: null, CadPadCustomValues: new Dictionary<int, double>(),
        PickSaveProjectPathAsync: () => Task.FromResult(path), ConfirmEmbedDxfAsync: () => Task.FromResult(true),
        BuildUiSnapshot: () => new ProjectUiSnapshot(), ApplyUiToSettings: _ => { }, HasCadLoaded: true);
}
