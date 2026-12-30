// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfWorkspaceCompatibilityCharacterizationTests
{
    [AvaloniaFact]
    public async Task RetainedCommandsUseTheNewlyLoadedDocument()
    {
        using var files = new WorkspaceCompatibilityTestScope();
        var a = await files.SaveProjectAsync("a", replacement: false);
        var b = await files.SaveProjectAsync("b", replacement: true);
        var savedA = TestFiles.ReadContent(a);
        var vm = files.CreateViewModel();
        await WorkspaceCompatibilityTestScope.LoadAsync(vm, a);
        var move = vm.CreateLayerAndMoveSelectedCadPadsCommand;
        var undo = vm.UndoCommand;
        var export = vm.ExportDxfAllCommand;
        await WorkspaceCompatibilityTestScope.LoadAsync(vm, b);
        var before = vm.CadPads.OrderBy(static pad => pad.Bounds.MinX).ToArray();
        vm.ApplyCanvasSelection([before[0].Id], []);
        vm.DxfEditNewLayerName = "B-edited";

        move.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal("B-edited", Assert.Single(vm.CadPads, pad => pad.Id == before[0].Id).Layer);
        var output = files.PathFor("current.dxf");
        vm.PickSaveExportPathAsync = (_, _) => Task.FromResult<string?>(output);
        await export.ExecuteAsync(null);
        CadPadSet exported = DxfPadImporter.ImportForCadLoad(output, new DxfImportOptions()).Cad;
        Assert.Equal(2, exported.Pads.Count);
        var edited = Assert.Single(exported.Pads, static pad => pad.Layer == "B-edited");
        Assert.Equal(before[0].Polygon.Vertices, edited.Polygon.Vertices);
        Assert.Equal(30, edited.Bounds.MaxX);
        Assert.Single(exported.Pads, static pad => pad.Layer == "B-right" && pad.Bounds.MaxX == 60);

        undo.Execute(null);
        await vm.WaitForGridRebuildIdleAsync();
        Assert.Equal(before.Select(static pad => (pad.Layer, pad.Bounds)),
            vm.CadPads.OrderBy(static pad => pad.Bounds.MinX).Select(static pad => (pad.Layer, pad.Bounds)));
        Assert.Equal(savedA, TestFiles.ReadContent(a));
    }
}
