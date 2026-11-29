// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Logging;
using FreeformHelper.UI.ViewModels;
using NLog;
using NLog.Config;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class LegacyProjectMigrationTests
{
    private const string Notice = "This project used the removed legacy computation mode. It now uses the current mode, so exported results can differ.";

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(int.MaxValue)]
    public async Task Load_ObsoleteLengthScale_IsIgnoredAndNotSaved(int value)
    {
        var path = TestFiles.NewTempFilePath("obsolete-length-", ".json");
        try
        {
            TestFiles.WriteText(path, System.Text.Json.JsonSerializer.Serialize(new
            {
                settings = new { notch = new { computationMode = 0, lenScale = value } },
                uiSnapshot = new { notch = new { lenScale = value } },
            }));
            var loaded = JsonProjectStore.Load(path);
            Assert.Equal(NotchComputationMode.CadAllocation, loaded.Settings.Notch.ComputationMode);
            await new JsonProjectStore().SaveAsync(path, loaded, TestContext.Current.CancellationToken);
            using var json = System.Text.Json.JsonDocument.Parse(TestFiles.ReadBytes(path));
            Assert.False(json.RootElement.GetProperty("settings").GetProperty("notch").TryGetProperty("lenScale", out _));
            Assert.False(json.RootElement.GetProperty("uiSnapshot").GetProperty("notch").TryGetProperty("lenScale", out _));
            Assert.Null(JsonProjectStore.Load(path).MigrationNotice);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Load_ModeZero_NotifiesAfterSuccessAndSavesCurrentMode(bool fromPath)
    {
        var source = TestFiles.NewTempFilePath("legacy-mode-", ".json");
        var saved = TestFiles.NewTempFilePath("current-mode-", ".json");
        var previousLogging = LogManager.Configuration;
        using var target = new InAppConsoleTarget { Layout = "${message}" };
        var logging = new LoggingConfiguration();
        logging.AddRule(LogLevel.Info, LogLevel.Fatal, target);
        LogManager.Configuration = logging;
        try
        {
            using var files = new CurrentNotchGenerationTestScope();
            await WriteLegacyProjectAsync(files, source);
            var loaded = JsonProjectStore.Load(source);
            Assert.Equal(NotchComputationMode.CadAllocation, loaded.Settings.Notch.ComputationMode);
            Assert.Equal(Notice, loaded.MigrationNotice);
            using var beforeLoad = await ConsoleLogTestSupport.CaptureAsync();
            var priorNotices = beforeLoad.Entries.Count(entry => ConsoleLogTestSupport.Read(entry.TextContent) == Notice);
            var vm = new FreeformHelperViewModel
            {
                PickLoadProjectPathAsync = () => Task.FromResult<string?>(source),
            };
            var statuses = new List<string>();
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(vm.StatusText)) statuses.Add(vm.StatusText);
            };
            if (fromPath)
            {
                Assert.True((await vm.LoadProjectFromPathAsync(source)).IsLoaded);
            }
            else
            {
                await vm.LoadProjectCommand.ExecuteAsync(null);
            }
            Assert.Contains(statuses, text => text.StartsWith("Project loaded:", StringComparison.Ordinal));
            Assert.Equal(Notice, vm.StatusText);
            Assert.Equal(Notice, statuses[^1]);
            Assert.NotEmpty(vm.MatchLinksForCanvas);
            Assert.All(vm.RegularPads, pad => Assert.Equal(FreeformType.XWay, pad.Freeform));
            using var beforeSave = await ConsoleLogTestSupport.CaptureAsync();
            var notices = beforeSave.Entries.Count(entry => ConsoleLogTestSupport.Read(entry.TextContent) == Notice);
            Assert.Equal(priorNotices + 1, notices);
            vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(saved);
            vm.ConfirmEmbedDxfAsync = () => Task.FromResult(false);
            Assert.True(await vm.SaveProjectAsync());
            var reloaded = JsonProjectStore.Load(saved);
            Assert.Equal(NotchComputationMode.CadAllocation, reloaded.Settings.Notch.ComputationMode);
            Assert.Equal(new[] { NotchAlgorithmVersion.V22 }, reloaded.Settings.Notch.EnabledVersions);
            Assert.Null(reloaded.MigrationNotice);
            Assert.True((await vm.LoadProjectFromPathAsync(saved)).IsLoaded);
            Assert.DoesNotContain(Notice, vm.StatusText, StringComparison.Ordinal);
            using var afterReload = await ConsoleLogTestSupport.CaptureAsync();
            Assert.Equal(notices, afterReload.Entries.Count(entry => ConsoleLogTestSupport.Read(entry.TextContent) == Notice));
        }
        finally
        {
            LogManager.Configuration = previousLogging;
            File.Delete(source);
            File.Delete(saved);
        }
    }

    private static async Task WriteLegacyProjectAsync(CurrentNotchGenerationTestScope files, string path)
    {
        var seed = await files.CreateAsync();
        seed.AutoReplayStep2AfterProjectLoad = true;
        seed.PickSaveProjectPathAsync = () => Task.FromResult<string?>(path);
        seed.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
        Assert.True(await seed.SaveProjectAsync());
        var json = JsonNode.Parse(TestFiles.ReadBytes(path))!;
        json["settings"]!["notch"]!["computationMode"] = 0;
        json["settings"]!["notch"]!["lenScale"] = -1;
        TestFiles.WriteText(path, json.ToJsonString());
    }

}
