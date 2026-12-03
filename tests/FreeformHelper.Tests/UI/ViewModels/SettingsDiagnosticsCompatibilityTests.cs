// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SettingsDiagnosticsCompatibilityTests
{
    [AvaloniaTheory]
    [InlineData("[21]", true, false)]
    [InlineData("[30]", false, true)]
    [InlineData("[21,30]", true, true)]
    [InlineData("[]", true, true)]
    public async Task OldProjectKeepsNormalizedHiddenValuesAndAuthoritativeVersionsAsync(
        string versions, bool v21, bool v22)
    {
        using var files = new LoadingModeTestScope();
        using (var original = new SettingsDraftTestScope(files.CreateViewModel()))
        {
            await original.Owner.OpenDxfCommand.ExecuteAsync(null);
            await original.Owner.WaitForGridRebuildIdleAsync();
            Assert.True(await original.Owner.SaveProjectAsync(), original.Owner.StatusText);
        }
        var path = files.PathFor("project.json");
        var json = JsonNode.Parse(await TestFiles.ReadContentAsync(path, TestContext.Current.CancellationToken))!.AsObject();
        var settings = json["settings"]!.AsObject();
        settings.Remove("activeAreaPixels");
        settings["notch"]!["enabledVersions"] = JsonNode.Parse(versions);
        var mapping = settings["indexMapping"]!.AsObject();
        mapping.Remove("candidateNumber");
        mapping["candidatePaddingCells"] = 2;
        mapping["weightIou"] = 2.5;
        mapping["weightCentroidDistance"] = 0.7;
        mapping["weightAreaRatio"] = 0.3;
        mapping["lowConfidenceThreshold"] = 0.4;
        mapping["ambiguousMargin"] = 0.09;
        var view = json["uiSnapshot"]!["view"]!.AsObject();
        view.Remove("coordinatePixelWidth");
        view.Remove("coordinatePixelHeight");
        json["uiSnapshot"]!["notch"]!["enabledVersions"] = JsonNode.Parse(v21 ? """["V22"]""" : """["V21"]""");
        await TestFiles.WriteTextAsync(path, json.ToJsonString(), TestContext.Current.CancellationToken);
        using var scope = new SettingsDraftTestScope(files.CreateViewModel());
        var owner = scope.Owner;
        using var shell = new ShellViewModel(owner) { IsDevPageAvailable = false };
        var work = new RecordingBackgroundWorkRunner();
        shell.BackgroundWork.Runner = work;
        // Start from V21 only, so a V22-only project has to switch both versions.
        owner.EnableV22 = false;
        var sawNoVersion = false;
        owner.PropertyChanged += (_, e) => sawNoVersion |=
            e.PropertyName is nameof(owner.EnableV21) or nameof(owner.EnableV22) &&
            !owner.EnableV21 && !owner.EnableV22;

        await WorkspaceCompatibilityTestScope.LoadAsync(owner, path);
        await DrainAsync(work);
        Assert.False(sawNoVersion);
        Assert.Equal((v21, v22), (owner.EnableV21, owner.EnableV22));
        Assert.Equal((owner.XChannels, owner.YChannels), (owner.CoordinatePixelWidth, owner.CoordinatePixelHeight));
        Assert.Equal((0m, 0m), (owner.ActiveAreaPixelsX, owner.ActiveAreaPixelsY));
        var draft = owner.CreateSettingsWindowViewModel();
        draft.NullValue = 42m;
        draft.SaveCommand.Execute(null);
        Assert.True(owner.AppGeneralPersistenceForTests.DeferAfterProjectLoad);
        Assert.Equal((2.5m, 0.7m, 0.3m, 0.4m, 0.09m, 25m),
            (owner.MappingWeightIou, owner.MappingWeightCentroidDistance, owner.MappingWeightAreaRatio,
                owner.MappingLowConfidenceThreshold, owner.MappingAmbiguousMargin, owner.MappingCandidateNumber));
        Assert.True(await owner.SaveProjectAsync(), owner.StatusText);
        Assert.False(owner.AppGeneralPersistenceForTests.HasDeferredChanges);
        var saved = JsonProjectStore.Load(path);
        Assert.Equal(v21, saved.Settings.Notch.EnabledVersions.Contains(NotchAlgorithmVersion.V21));
        Assert.Equal(v22, saved.Settings.Notch.EnabledVersions.Contains(NotchAlgorithmVersion.V22));
        Assert.Equal(IndexMappingSettings.CandidateNumberFromPadding(2), saved.Settings.IndexMapping.GetEffectiveCandidateNumber());
        await WorkspaceCompatibilityTestScope.LoadAsync(owner, path);
        await DrainAsync(work);
        Assert.Equal((v21, v22, 42m), (owner.EnableV21, owner.EnableV22, owner.NullValue));
        Assert.Equal((2.5m, 25m), (owner.MappingWeightIou, owner.MappingCandidateNumber));
    }

    private static async Task DrainAsync(RecordingBackgroundWorkRunner work)
    {
        int started;
        do
        {
            started = work.StartedCount(ShellViewModel.WorkspaceSourceChangeDrainWorkName);
            await work.LastStartedAsync(ShellViewModel.WorkspaceSourceChangeDrainWorkName)
                .WaitAsync(TestContext.Current.CancellationToken);
            await HeadlessUiPump.FlushQueueAsync();
        }
        while (work.StartedCount(ShellViewModel.WorkspaceSourceChangeDrainWorkName) != started);
    }
}
