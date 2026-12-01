// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Reflection;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Every draft setting must participate in the public window lifecycle, including persistence.</summary>
[Collection("HeadlessUiSerial")]
public sealed partial class SettingsDraftFieldMatrixTests
{
    private static readonly string[] _leafFields = ["PixelsX", "PixelsY", "Ic1X", "Ic1Y"];

    // These fields persist in the project, outside the app View/Import/Behavior whitelist.
    private static readonly string[] _projectOnlyFields =
    [
        "XChannels",
        "YChannels",
        "CascadeNum",
        "GridPaddingPercent",
        "ActiveAreaWidth",
        "ActiveAreaHeight",
        "PanelBiasX",
        "PanelBiasY",
        "RecalcBoundsOnLayerFilter",
        "SelectedScanOrderOption",
        "MatchThreshold",
        "FreeformAxisThreshold",
        "EnableAutoDetectXy",
        "EnableFreeformEdgeSpecialization",
        "AutoReplayStep2AfterProjectLoad",
        "SelectedRegularSourceModeOption",
        "SelectedRegularSourceLayerOption",
        "CadOutputFwDiffIndexStart",
        "CadOutputFwDiffIndexAnchorCadId",
        "SelectedCadOutputFwDiffAutoModeOption",
        "EnableToRegular",
        "EnableToFull",
        "EnableToFullRuleEngine",
        "EnableToFullRuleTrace",
        "EnableBoundaryVirtualAreaCap",
        "BoundaryVirtualAreaCapPercent",
        "EnableTargetCoverageGuard",
        "TargetCoverageCapPercent",
        "SelectedNotchCompensationModelOption",
        "ToFullStrictOverlapPercent",
        "SelectedGridAlignmentOption",
        "SelectedNotchExportProfileOption",
        "MappingWeightIou",
        "MappingWeightCentroidDistance",
        "MappingWeightAreaRatio",
        "MappingLowConfidenceThreshold",
        "MappingAmbiguousMargin",
        "MappingCandidateNumber",
        "UseLocalSizing",
        "EnableV21",
        "EnableV22",
        "NullValue",
        "NotchThresholdQ7",
        "NotchThresholdPercent",
        "LinkNotchThresholds",
        "PixelsX",
        "PixelsY",
        "Ic1X",
        "Ic1Y",
    ];

    public static IEnumerable<object[]> Fields() => typeof(SettingsWindowViewModel)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(static property => property.SetMethod is { IsPublic: true })
        .Where(static property => property.Name is not (nameof(SettingsWindowViewModel.SelectedSection)
            or nameof(SettingsWindowViewModel.DxfRegularSourceHint) or nameof(SettingsWindowViewModel.LayerCategoryRows)
            or nameof(SettingsWindowViewModel.CascadeIcSettings)))
        .Where(static property => !property.Name.EndsWith("SectionSelected", StringComparison.Ordinal))
        .Select(static property => new object[] { property.Name })
        .Concat(_leafFields.Select(static name => new object[] { name }));

    [AvaloniaTheory]
    [MemberData(nameof(Fields))]
    public async Task Save_ReopenAndProjectRoundTripPreserveEachEditedFieldAsync(string name)
    {
        using var files = new LoadingModeTestScope();
        files.AppStore.Save(new AppGeneralSettingsDocument
        {
            Behavior = new AppGeneralBehaviorSettings { ApplyVisualPreferencesOnProjectLoad = false },
        });
        using var scope = new SettingsDraftTestScope(files.CreateViewModel());
        var owner = scope.Owner;
        await PrepareAsync(owner, name);
        var draft = owner.CreateSettingsWindowViewModel();
        var opening = Read(draft, name);
        Assert.Equal(ReadLive(owner, name), opening);
        Edit(draft, owner, name);
        var edited = Read(draft, name);
        Assert.NotEqual(opening, edited);
        Assert.True(draft.IsEdited(DirtyName(name)), $"{name} has no dirty binding.");
        Assert.Equal(opening, ReadLive(owner, name));

        draft.SaveCommand.Execute(null);
        await owner.WaitForGridRebuildIdleAsync();
        Assert.Equal(edited, Read(owner.CreateSettingsWindowViewModel(), name));
        Assert.True(await owner.SaveProjectAsync(), owner.StatusText);
        var savedApp = JsonSerializer.Serialize(files.AppStore.TryLoad());
        Assert.True((await owner.LoadProjectFromPathAsync(files.PathFor("project.json"))).IsLoaded);
        await owner.WaitForGridRebuildIdleAsync();
        Assert.Equal(edited, Read(owner.CreateSettingsWindowViewModel(), name));

        // After project load every setting must defer app writes until a successful project Save.
        var second = owner.CreateSettingsWindowViewModel();
        Edit(second, owner, name);
        second.SaveCommand.Execute(null);
        await owner.WaitForGridRebuildIdleAsync();
        Assert.Equal(savedApp, JsonSerializer.Serialize(files.AppStore.TryLoad()));
        Assert.True(await owner.SaveProjectAsync(), owner.StatusText);
        AssertAppWhitelist(files, owner, name);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Fields))]
    public async Task Cancel_ReopenKeepsEachOpeningFieldAsync(string name)
    {
        using var files = new LoadingModeTestScope();
        files.AppStore.Save(new AppGeneralSettingsDocument
        {
            Behavior = new AppGeneralBehaviorSettings { ApplyVisualPreferencesOnProjectLoad = false },
        });
        using var scope = new SettingsDraftTestScope(files.CreateViewModel());
        var owner = scope.Owner;
        await PrepareAsync(owner, name);
        var draft = owner.CreateSettingsWindowViewModel();
        var opening = Read(draft, name);
        Edit(draft, owner, name);
        Assert.True(draft.IsEdited(DirtyName(name)), $"{name} has no dirty binding.");

        draft.CancelCommand.Execute(null);

        Assert.Equal(opening, Read(owner.CreateSettingsWindowViewModel(), name));
    }

    private static async Task PrepareAsync(FreeformHelperViewModel owner, string name)
    {
        if (name is nameof(SettingsWindowViewModel.CadOutputFwDiffIndexAnchorCadId)
            or nameof(SettingsWindowViewModel.SelectedRegularSourceLayerOption))
        {
            await owner.OpenDxfCommand.ExecuteAsync(null);
        }
        await owner.WaitForGridRebuildIdleAsync();
    }

    private static string DirtyName(string name) => name is "Ic1X" or "Ic1Y"
        ? nameof(SettingsWindowViewModel.CascadeIcSettings) : name;

    private static object Read(SettingsWindowViewModel draft, string name) => name switch
    {
        "PixelsX" => draft.ActiveAreaPixels.PixelsX,
        "PixelsY" => draft.ActiveAreaPixels.PixelsY,
        "Ic1X" => draft.CascadeIcSettings[0].XChannels,
        "Ic1Y" => draft.CascadeIcSettings[0].YChannels,
        _ => typeof(SettingsWindowViewModel).GetProperty(name)!.GetValue(draft)!,
    };

    private static object ReadLive(FreeformHelperViewModel owner, string name) => name switch
    {
        "PixelsX" => owner.ActiveAreaPixelsX,
        "PixelsY" => owner.ActiveAreaPixelsY,
        "Ic1X" => owner.CascadeIcSettings[0].XChannels,
        "Ic1Y" => owner.CascadeIcSettings[0].YChannels,
        _ => typeof(FreeformHelperViewModel).GetProperty(name)!.GetValue(owner)!,
    };

    private static void Edit(SettingsWindowViewModel draft, FreeformHelperViewModel owner, string name)
    {
        switch (name)
        {
            case "PixelsX": draft.ActiveAreaPixels.PixelsX = draft.ActiveAreaPixels.PixelsX == 1200m ? 600m : 1200m; return;
            case "PixelsY": draft.ActiveAreaPixels.PixelsY = draft.ActiveAreaPixels.PixelsY == 600m ? 300m : 600m; return;
            case "Ic1X":
            case nameof(draft.XChannels): draft.CascadeIcSettings[0].XChannels += 3m; return;
            case "Ic1Y":
            case nameof(draft.YChannels): draft.CascadeIcSettings[0].YChannels += 2m; return;
            case nameof(draft.CadOutputFwDiffIndexAnchorCadId): draft.CadOutputFwDiffIndexAnchorCadId = owner.CadPads[0].Id; return;
        }
        var property = typeof(SettingsWindowViewModel).GetProperty(name)!;
        var opening = property.GetValue(draft)!;
        if (opening is bool flag)
        {
            property.SetValue(draft, !flag);
            return;
        }
        if (opening is decimal number)
        {
            var next = Number(name);
            property.SetValue(draft, next == number ? next + 1m : next);
            return;
        }
        Assert.EndsWith("Option", name, StringComparison.Ordinal);
        var catalogName = name["Selected".Length..^"Option".Length] + "Options";
        var options = (System.Collections.IEnumerable)typeof(SettingsWindowViewModel).GetProperty(catalogName)!.GetValue(draft)!;
        property.SetValue(draft, options.Cast<object>().First(option => !Equals(option, opening)));
    }

    private static decimal Number(string name) => name switch
    {
        nameof(SettingsWindowViewModel.CascadeNum) => 2m,
        nameof(SettingsWindowViewModel.CoordinatePixelWidth) => 1234m,
        nameof(SettingsWindowViewModel.CoordinatePixelHeight) => 567m,
        nameof(SettingsWindowViewModel.GridPaddingPercent) => 12m,
        nameof(SettingsWindowViewModel.ActiveAreaWidth) => 123m,
        nameof(SettingsWindowViewModel.ActiveAreaHeight) => 456m,
        nameof(SettingsWindowViewModel.PanelBiasX) => 2m,
        nameof(SettingsWindowViewModel.PanelBiasY) => 3m,
        nameof(SettingsWindowViewModel.MatchThreshold) => 0.37m,
        nameof(SettingsWindowViewModel.FreeformAxisThreshold) => 0.42m,
        nameof(SettingsWindowViewModel.CadOutputFwDiffIndexStart) => 7m,
        nameof(SettingsWindowViewModel.BoundaryVirtualAreaCapPercent) => 33m,
        nameof(SettingsWindowViewModel.TargetCoverageCapPercent) => 77m,
        nameof(SettingsWindowViewModel.NotchPreviewVisualizationStep) => 2m,
        nameof(SettingsWindowViewModel.ToFullStrictOverlapPercent) => 35m,
        nameof(SettingsWindowViewModel.NotchPreviewAutoPlayIntervalMs) => 750m,
        nameof(SettingsWindowViewModel.MappingWeightIou) => 2.5m,
        nameof(SettingsWindowViewModel.MappingWeightCentroidDistance) => 3.5m,
        nameof(SettingsWindowViewModel.MappingWeightAreaRatio) => 4.5m,
        nameof(SettingsWindowViewModel.MappingLowConfidenceThreshold) => 0.4m,
        nameof(SettingsWindowViewModel.MappingAmbiguousMargin) => 0.09m,
        nameof(SettingsWindowViewModel.MappingCandidateNumber) => 9m,
        nameof(SettingsWindowViewModel.GlobalFontSizePercent) => 123m,
        nameof(SettingsWindowViewModel.HighlightStrokeWidthAdjust) => 2m,
        nameof(SettingsWindowViewModel.NullValue) => 42m,
        nameof(SettingsWindowViewModel.NotchThresholdQ7) => 64m,
        nameof(SettingsWindowViewModel.NotchThresholdPercent) => 50m,
        _ => throw new InvalidOperationException($"Add a lifecycle case for {name}."),
    };

    private static void AssertAppWhitelist(LoadingModeTestScope files, FreeformHelperViewModel owner, string name)
    {
        var app = files.AppStore.TryLoad();
        Assert.NotNull(app);
        var viewProperty = typeof(UiViewSnapshot).GetProperty(name);
        if (viewProperty is not null)
        {
            var saved = viewProperty.GetValue(app.View);
            var live = ReadLive(owner, name);
            Assert.Equal(live, live is decimal ? Convert.ToDecimal(saved, System.Globalization.CultureInfo.InvariantCulture) : saved);
            return;
        }
        switch (name)
        {
            case nameof(SettingsWindowViewModel.ImportOnlyClosedPolylines):
                Assert.Equal(owner.ImportOnlyClosedPolylines, app.Import.OnlyClosedPolylines); break;
            case nameof(SettingsWindowViewModel.ImportBlockPolylines):
                Assert.Equal(owner.ImportBlockPolylines, app.Import.IncludeBlockPolylines); break;
            case nameof(SettingsWindowViewModel.SelectedLogLevelOption):
                Assert.Equal(owner.SelectedLogLevelOption.Value, app.Import.LogLevel); break;
            case nameof(SettingsWindowViewModel.SelectedNotchExportFileTypeOption):
                Assert.Equal(owner.SelectedNotchExportFileTypeOption.Value.ToString(), app.View.NotchExportFileType); break;
            case nameof(SettingsWindowViewModel.ApplyAppVisualPreferencesOnProjectLoad):
                Assert.Equal(owner.ApplyAppVisualPreferencesOnProjectLoad, app.Behavior.ApplyVisualPreferencesOnProjectLoad); break;
            default:
                Assert.Contains(name, _projectOnlyFields); break;
        }
    }
}
