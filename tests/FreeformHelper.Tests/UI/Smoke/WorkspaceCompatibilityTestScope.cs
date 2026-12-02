// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using FreeformHelper.Application.Settings;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Small disk-backed projects shared by the workspace reload scenarios.</summary>
internal sealed class WorkspaceCompatibilityTestScope : IDisposable
{
    private readonly DirectoryInfo _directory = TestFiles.CreateTempDirectory();
    // UI thread only; the scope releases each shell's workspace subscriptions.
    private readonly List<ShellViewModel> _shells = [];

    public string PathFor(string name) => Path.Combine(_directory.FullName, name);

    public AppGeneralSettingsStore AppStore => new(PathFor("app.json"));

    public FreeformHelperViewModel CreateViewModel()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var vm = new FreeformHelperViewModel(AppStore)
        {
            ApplyAppVisualPreferencesOnProjectLoad = false,
            AutoReplayStep2AfterProjectLoad = false,
            NotchPreviewAutoPlayEnabled = false,
            ConfirmEmbedDxfAsync = () => Task.FromResult(false),
        };
        _shells.Add(new ShellViewModel(vm) { IsDevPageAvailable = false });
        return vm;
    }

    public ShellViewModel ShellOf(FreeformHelperViewModel vm) =>
        _shells.Single(shell => ReferenceEquals(shell.FreeformHelper, vm));

    public async Task<string> SaveProjectAsync(string name, bool replacement, bool preview = false)
    {
        var vm = CreateViewModel();
        var minY = preview ? 3 : 0;
        var maxY = preview ? 7 : 10;
        var generated = replacement
            ? FreeformHelperViewModelTests.CreateTempDxfFile(
                ("B-left", 0, minY, preview ? 24 : 30, maxY), ("B-right", 30, minY, preview ? 54 : 60, maxY))
            : FreeformHelperViewModelTests.CreateTempDxfFile(("A", 0, minY, preview ? 12 : 20, maxY));
        var dxf = PathFor(name + ".dxf");
        TestFiles.CopyOverwriting(generated, dxf);
        File.Delete(generated);
        vm.ActiveAreaWidth = replacement ? 60 : 20;
        vm.ActiveAreaHeight = 10;
        vm.GridPaddingPercent = 0;
        vm.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
        vm.RecalcBoundsOnLayerFilter = false;
        vm.EnableV21 = false;
        vm.EnableV22 = true;
        vm.EnableToFull = true;
        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = replacement ? 4 : 2;
        cascade.YChannels = 1;
        vm.PickOpenDxfPathAsync = () => Task.FromResult<string?>(dxf);
        await vm.WaitForGridRebuildIdleAsync();
        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(replacement ? 2 : 1, vm.CadPads.Count);
        var project = PathFor(name + ".json");
        vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(project);
        Assert.True(await vm.SaveProjectAsync(), vm.StatusText);
        // A project load stops this writer's pending app settings timer, so it cannot write app.json later.
        await LoadAsync(vm, project);
        return project;
    }

    public static async Task LoadAsync(FreeformHelperViewModel vm, string path)
    {
        Assert.True((await vm.LoadProjectFromPathAsync(path)).IsLoaded, vm.StatusText);
        await vm.WaitForGridRebuildIdleAsync();
        await HeadlessUiPump.FlushQueueAsync();
    }

    public static async Task MatchAndDetectAsync(FreeformHelperViewModel vm)
    {
        await vm.MatchCommand.ExecuteAsync(null);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);
        Assert.True(vm.GetWorkflowStateSnapshot().HasStep2Result, vm.StatusText);
        await HeadlessUiPump.FlushQueueAsync();
    }

    public static async Task<JsonElement> QueryAsync(RuntimeQueryUseCase query, string command, params (string Key, string Value)[] args)
    {
        var response = await query.ExecuteAsync(new(RuntimeQueryProtocol.Version, command,
            args.ToDictionary(static pair => pair.Key, static pair => pair.Value)));
        Assert.True(response.Ok, $"{response.Error?.Code}: {response.Error?.Message}");
        return JsonSerializer.SerializeToElement(response.Data, RuntimeQueryProtocol.CompactJsonOptions);
    }

    public void Dispose()
    {
        foreach (var shell in _shells)
        {
            shell.Dispose();
        }

        _directory.Delete(recursive: true);
    }
}
