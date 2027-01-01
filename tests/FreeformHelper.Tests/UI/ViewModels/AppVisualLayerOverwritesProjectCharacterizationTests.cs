// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>
/// App display preferences can override project visibility while the project owns its calibration.
/// </summary>
[Collection("HeadlessUiSerial")]
public sealed class AppVisualLayerOverwritesProjectCharacterizationTests
{
    private const decimal ProjectWidth = 300m;
    private const decimal ProjectHeight = 200m;
    private const decimal AppWidth = 640m;
    private const decimal AppHeight = 480m;
    private const string ProjectLayerName = "AA_PROJECT";
    private const string AppLayerName = "AA_APP";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoadProject_KeepsProjectCalibrationWithEitherVisualPreference(bool applyAppVisuals)
    {
        var directory = TestFiles.CreateTempDirectory();
        try
        {
            var appStore = new AppGeneralSettingsStore(Path.Combine(directory.FullName, "app-settings.json"));
            appStore.Save(new AppGeneralSettingsDocument
            {
                View = new UiViewSnapshot
                {
                    ShowCad = false,
                    CoordinatePixelWidth = (double)AppWidth,
                    CoordinatePixelHeight = (double)AppHeight,
                    CoordinatePreferredAaOutlineLayerName = AppLayerName,
                },
                Behavior = new AppGeneralBehaviorSettings { ApplyVisualPreferencesOnProjectLoad = applyAppVisuals },
            });
            var projectPath = Path.Combine(directory.FullName, "project.json");
            var saver = new FreeformHelperViewModel(appStore)
            {
                ShowCad = true,
                CoordinatePixelWidth = ProjectWidth,
                CoordinatePixelHeight = ProjectHeight,
                CoordinatePreferredAaOutlineLayerName = ProjectLayerName,
                PickSaveProjectPathAsync = () => Task.FromResult<string?>(projectPath),
                ConfirmEmbedDxfAsync = () => Task.FromResult(false),
            };
            Assert.True(await saver.SaveProjectAsync());

            var loader = new FreeformHelperViewModel(appStore)
            {
                PickLoadProjectPathAsync = () => Task.FromResult<string?>(projectPath),
            };
            await loader.LoadProjectCommand.ExecuteAsync(null);

            Assert.Equal(!applyAppVisuals, loader.ShowCad);
            Assert.Equal(ProjectWidth, loader.CoordinatePixelWidth);
            Assert.Equal(ProjectHeight, loader.CoordinatePixelHeight);
            Assert.Equal(ProjectLayerName, loader.CoordinatePreferredAaOutlineLayerName);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
