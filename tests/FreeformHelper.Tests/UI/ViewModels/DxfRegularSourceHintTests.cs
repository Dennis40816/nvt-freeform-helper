// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfRegularSourceHintTests
{
    [AvaloniaTheory]
    [InlineData(false, null, 0, "DXF regular source: load DXF first.")]
    [InlineData(true, null, 0, "DXF regular source: select a reference layer.")]
    [InlineData(true, " ", 0, "DXF regular source: select a reference layer.")]
    [InlineData(true, "missing", 0, "Reference layer 'missing' has no visible pads.")]
    [InlineData(true, "regular", 1, "Reference layer 'regular' has no visible pads.")]
    [InlineData(true, "regular", 2, "Reference layer 'regular' has no visible pads.")]
    [InlineData(true, "REGULAR", 0, "Reference layer 'REGULAR': pads=1, matches X*Y=1*1.")]
    public void Refresh_KeepsSourceOutcomeText(bool hasCad, string? layer, int hiddenKind, string expected)
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        using var loading = FreeformHelperViewModelPrivateAccess.SettingsSuppression(vm).EnterSettingsLoading();
        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        vm.SelectedRegularSourceLayerOption = new(layer, layer ?? "Select layer");
        vm.XChannels = vm.YChannels = 1;
        vm.CadDocument.Cad = hasCad ? CreatePads(1) : null;
        if (hiddenKind == 1) vm.CadDocument.Edit.HiddenCadPadIds.Add(0);
        if (hiddenKind == 2) vm.CadDocument.Edit.AutoHiddenDuplicateCadPadIds.Add(0);

        FreeformHelperViewModelPrivateAccess.RefreshDxfRegularSourceHint(vm);

        Assert.Equal(expected, vm.DxfRegularSourceHint);
    }

    [AvaloniaTheory]
    [InlineData(4.5, 2.5, 3.5, "Reference layer pads=10, current X*Y=4*2=8. " +
        "Keep Y=2 -> set X=5. Closest exact pair: X=5, Y=2. With Cascade=4, suggested per-IC X: 2/1/1/1.")]
    [InlineData(0, -1, 0, "Reference layer pads=10, current X*Y=1*1=1. " +
        "Keep Y=1 -> set X=10. Keep X=1 -> set Y=10. Closest exact pair: X=2, Y=5.")]
    [InlineData(4.5, 2.5, 9.5, "Reference layer pads=10, current X*Y=4*2=8. " +
        "Keep Y=2 -> set X=5. Closest exact pair: X=5, Y=2. Cascade=10 exceeds suggested X=5; set Cascade <= 5.")]
    public void Refresh_MismatchUsesRoundedPendingValuesWhileRebuildUsesSettings(double x, double y, double cascade, string expected)
    {
        using var culture = TestCulture.UseEnUs();
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        using var loading = FreeformHelperViewModelPrivateAccess.SettingsSuppression(vm).EnterSettingsLoading();
        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        vm.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
        vm.SelectedRegularSourceLayerOption = new("regular", "regular");
        vm.CadDocument.Cad = CreatePads(10);
        vm.XChannels = (decimal)x;
        vm.YChannels = (decimal)y;
        vm.CascadeNum = (decimal)cascade;
        var settings = FreeformHelperViewModelPrivateAccess.ProjectFile(vm).Settings.Grid;
        settings.XChannels = 3;
        settings.YChannels = 2;
        settings.CascadeNum = 2;

        FreeformHelperViewModelPrivateAccess.RefreshDxfRegularSourceHint(vm);
        var rebuilt = GridRebuildOrchestrator.Build(FreeformHelperViewModelPrivateAccess.CreateGridRebuildBuildRequestSnapshot(vm));

        Assert.Equal(expected, vm.DxfRegularSourceHint);
        const string rebuildHint = "Reference layer pads=10, current X*Y=3*2=6. " +
            "Keep Y=2 -> set X=5. Closest exact pair: X=5, Y=2. With Cascade=2, suggested per-IC X: 3/2.";
        Assert.False(rebuilt.Success);
        Assert.Null(rebuilt.Grid);
        Assert.Equal(rebuildHint, rebuilt.DxfRegularSourceHint);
        Assert.Equal("DXF regular source mismatch. " + rebuildHint, rebuilt.StatusText);
        Assert.Equal("Regular source count mismatch.\n" + rebuildHint, rebuilt.CanvasHint);
        Assert.Equal((3, 2, 2), (settings.XChannels, settings.YChannels, settings.CascadeNum));
    }

    [AvaloniaFact]
    public void Refresh_AndRebuildSnapshotExcludeTheSameManualAndAutomaticHiddenPads()
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        using var loading = FreeformHelperViewModelPrivateAccess.SettingsSuppression(vm).EnterSettingsLoading();
        vm.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        vm.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
        vm.SelectedRegularSourceLayerOption = new("REGULAR", "REGULAR");
        vm.XChannels = vm.YChannels = 1;
        vm.CadDocument.Cad = CreatePads(3);
        vm.CadDocument.Edit.HiddenCadPadIds.UnionWith([0, 99]);
        vm.CadDocument.Edit.AutoHiddenDuplicateCadPadIds.UnionWith([0, 1]);
        var settings = FreeformHelperViewModelPrivateAccess.ProjectFile(vm).Settings.Grid;
        settings.XChannels = settings.YChannels = 1;

        FreeformHelperViewModelPrivateAccess.RefreshDxfRegularSourceHint(vm);
        var request = FreeformHelperViewModelPrivateAccess.CreateGridRebuildBuildRequestSnapshot(vm);
        var selected = GridSourceRules.SelectDxfLayer(
            request.Cad, request.RegularSourceLayerName, request.HiddenCadPadIds, request.Settings);

        Assert.Equal("Reference layer 'REGULAR': pads=1, matches X*Y=1*1.", vm.DxfRegularSourceHint);
        Assert.Equal("Ready.", selected.StatusText);
        Assert.Null(selected.CanvasHint);
        Assert.Null(selected.DxfRegularSourceHint);
        Assert.Equal(2, Assert.Single(Assert.IsType<CadPadSet>(selected.Cad).Pads).Id);
        foreach (var id in new[] { 0, 1, 2, 99 })
        {
            Assert.Equal(vm.CadDocument.IsEffectivelyHidden(id), request.HiddenCadPadIds.Contains(id));
        }
    }

    [AvaloniaFact]
    public void Refresh_GeneratedSourceClearsTheHint()
    {
        using var lifetime = new SettingsDraftTestScope();
        var vm = lifetime.Owner;
        using var loading = FreeformHelperViewModelPrivateAccess.SettingsSuppression(vm).EnterSettingsLoading();
        vm.RegularSourceMode = RegularSourceMode.GeneratedGrid;
        vm.DxfRegularSourceHint = "previous hint";

        FreeformHelperViewModelPrivateAccess.RefreshDxfRegularSourceHint(vm);

        Assert.Equal(string.Empty, vm.DxfRegularSourceHint);
    }

    private static CadPadSet CreatePads(int count) => new(Enumerable.Range(0, count)
        .Select(id => TestGeometryFactory.CreateCadPad(id, "regular", id * 2, 0, id * 2 + 1, 1)).ToArray());
}
