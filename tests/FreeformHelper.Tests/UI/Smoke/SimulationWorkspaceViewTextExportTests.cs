// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

/// <summary>Pins the result and the toast of each text export request that the simulation view answers.</summary>
[Collection("HeadlessUiSerial")]
public sealed class SimulationWorkspaceViewTextExportTests
{
    private static readonly int[] _diffIndices = [10, 11];
    private static readonly string[] _textPatterns = ["*.txt"];

    [AvaloniaFact]
    public async Task CopyAndCancelledSaveReportTheirResultAndToastAsync()
    {
        var viewModel = SimulationWorkspaceTestData.CreateViewModel(SimulationWorkspaceTestData.CreateCopperSession(
            TestGeometryFactory.CreateLinearRegularGrid(_diffIndices),
            SimulationWorkspaceTestData.CreateSampleTable(),
            sourceRevision: 0));
        var window = new MainWindow { Content = new SimulationWorkspaceView { DataContext = viewModel } };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();

            Assert.True(await viewModel.RequestSetClipboardTextAsync!("copper path"));
            Assert.Equal("copper path", await window.Clipboard!.TryGetTextAsync());

            // The headless platform has a storage provider whose save dialog returns no file.
            Assert.False(await viewModel.RequestSaveTextFileAsync!(
                new SimulationWorkspaceViewModel.SimulationTextExportRequest(
                    "Export", "copper.txt", "txt", "Text", _textPatterns, "copper path")));
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal(
                ["Copied copper path replay.", "Copper path replay export cancelled."],
                window.GetVisualDescendants().OfType<NotificationCard>()
                    .Select(static card => Assert.IsAssignableFrom<INotification>(card.Content).Message)
                    .Order(StringComparer.Ordinal));
        }
        finally
        {
            window.Close();
        }
    }
}
