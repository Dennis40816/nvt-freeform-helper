// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class CoordinatePlannerWorkspaceViewCharacterizationTests
{
    private static readonly JsonSerializerOptions _exportJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [AvaloniaFact]
    public async Task CornerInputEditsReachTableOverlayAndExportAndKeepTheSelectedRowAsync()
    {
        var vm = CreateViewModel();
        vm.CopperPillarDiameter = 0m;
        vm.ShowCustomArray = true;
        vm.SortArtifactRowsCommand.Execute("Label");
        vm.SortArtifactRowsCommand.Execute("Label");
        var order = vm.ArtifactRows.Select(static row => row.Key).ToArray();
        var view = new CoordinatePlannerWorkspaceView { DataContext = vm };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();

            Assert.True(vm.BeginCustomArrayCornerEdit("array-tl"));
            Assert.Equal("array-tl", Assert.IsType<CoordinateArtifactRow>(vm.SelectedArtifactRow).Key);
            // The X and Y inputs of the selected handle bind to these two properties.
            vm.SelectedCustomArrayCornerMachineX = 40m;
            vm.SelectedCustomArrayCornerMachineY = 30m;
            await HeadlessUiPump.FlushQueueAsync();

            var published = await AssertCornerPublicationAsync(view, vm, order);
            Assert.Same(published, vm.SelectedArtifactRow);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ASettingThatChangesTheSelectedRowKeepsItSelectedAndAVanishedRowClearsItAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateViewModel();
        viewModel.CopperPillarDiameter = 0m;
        var view = new CoordinatePlannerWorkspaceView { DataContext = viewModel };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var table = Assert.Single(view.GetVisualDescendants().OfType<ListBox>(),
                static control => control.Name == "CoordinateArtifactList");
            var before = Assert.Single(viewModel.ArtifactRows, static row => row.Key == "aa-tl");
            table.SelectedItem = before;
            await HeadlessUiPump.FlushQueueAsync();
            Assert.Same(before, viewModel.SelectedArtifactRow);

            viewModel.CopperPillarDiameter = 2m;
            await HeadlessUiPump.FlushQueueAsync();

            var changed = Assert.Single(viewModel.ArtifactRows, static row => row.Key == "aa-tl");
            Assert.NotEqual(before, changed);
            Assert.Same(changed, viewModel.SelectedArtifactRow);
            Assert.Same(changed, table.SelectedItem);

            table.SelectedItem = Assert.Single(viewModel.ArtifactRows, static row => row.Key == "bist-center");
            await HeadlessUiPump.FlushQueueAsync();
            viewModel.ShowBistRectangle = false;
            await HeadlessUiPump.FlushQueueAsync();

            Assert.DoesNotContain(viewModel.ArtifactRows, static row => row.Key == "bist-center");
            Assert.Null(viewModel.SelectedArtifactRow);
            Assert.Null(table.SelectedItem);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task HostCallbacksAreAssignedWhileAttachedAndClearedWhenDataContextIsRemovedAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateViewModel();
        var view = new CoordinatePlannerWorkspaceView { DataContext = viewModel };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();

            Assert.NotNull(viewModel.RequestArtifactDetailAsync);
            Assert.NotNull(viewModel.RequestExportPreviewPngAsync);
            Assert.NotNull(viewModel.RequestSetClipboardTextAsync);
            Assert.NotNull(viewModel.RequestSaveTextFileAsync);

            view.DataContext = null;
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Null(viewModel.RequestArtifactDetailAsync);
            Assert.Null(viewModel.RequestExportPreviewPngAsync);
            Assert.Null(viewModel.RequestSetClipboardTextAsync);
            Assert.Null(viewModel.RequestSaveTextFileAsync);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task OverlayDrawsSnapshotAndClearsBothCanvasesWhenDataContextIsRemovedAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var view = new CoordinatePlannerWorkspaceView { DataContext = CreateViewModel() };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var shapes = Assert.IsType<Canvas>(view.FindControl<Canvas>("CoordinateOverlayCanvas"));
            var labels = Assert.IsType<Canvas>(view.FindControl<Canvas>("CoordinateOverlayLabelCanvas"));

            Assert.NotEmpty(shapes.Children);
            Assert.NotEmpty(labels.Children);

            view.DataContext = null;
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Empty(shapes.Children);
            Assert.Empty(labels.Children);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ArrayCornerDragUpdatesMachineCoordinatesAndCompletesEditOnReleaseAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var viewModel = CreateViewModel();
        viewModel.CopperPillarDiameter = 0m;
        viewModel.CustomArrayColumnCount = 0m;
        viewModel.CustomArrayRowCount = 0m;
        viewModel.CustomArrayTopLeftMachineX = 20m;
        viewModel.CustomArrayTopLeftMachineY = 10m;
        viewModel.ShowCustomArray = true;
        viewModel.SortArtifactRowsCommand.Execute("Label");
        viewModel.SortArtifactRowsCommand.Execute("Label");
        var order = viewModel.ArtifactRows.Select(static row => row.Key).ToArray();
        var view = new CoordinatePlannerWorkspaceView { DataContext = viewModel };
        var window = CreateWindow(view);
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var overlay = Assert.IsType<Canvas>(view.FindControl<Canvas>("CoordinateOverlayCanvas"));
            var handle = Assert.Single(overlay.Children.OfType<Ellipse>(),
                static ellipse => ToolTip.GetTip(ellipse) is "Array TL" or TextBlock { Text: "Array TL" });
            Assert.NotNull(handle.Cursor);
            Assert.Equal(20m, viewModel.CustomArrayTopLeftMachineX);
            Assert.Equal(10m, viewModel.CustomArrayTopLeftMachineY);
            var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("CoordinatePadCanvas"));
            var start = handle.TranslatePoint(new Point(handle.Bounds.Width / 2d, handle.Bounds.Height / 2d), window)!.Value;
            var end = canvas.TranslatePoint(canvas.WorldToScreen(new Point2(4d, 2d)), window)!.Value;

            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal("array-tl", viewModel.SelectedCustomArrayCornerOption.Key);
            Assert.Equal(40m, viewModel.CustomArrayTopLeftMachineX);
            Assert.Equal(30m, viewModel.CustomArrayTopLeftMachineY);

            window.MouseUp(end, MouseButton.Left);
            await HeadlessUiPump.FlushQueueAsync();

            Assert.Equal(40m, viewModel.SelectedCustomArrayCornerMachineX);
            Assert.Equal(30m, viewModel.SelectedCustomArrayCornerMachineY);
            Assert.Equal("array-tl", Assert.IsType<CoordinateArtifactRow>(viewModel.SelectedArtifactRow).Key);
            Assert.Equal("4-point array TL set to (40, 30) mm.", viewModel.StatusText);
            var published = await AssertCornerPublicationAsync(view, viewModel, order);
            Assert.Same(published, viewModel.SelectedArtifactRow);
        }
        finally
        {
            window.Close();
        }
    }

    private static Window CreateWindow(Control content) => new() { Content = content, Width = 1400, Height = 900 };

    private static async Task<CoordinateArtifactRow> AssertCornerPublicationAsync(
        CoordinatePlannerWorkspaceView view, CoordinatePlannerWorkspaceViewModel vm, string[] expectedOrder)
    {
        Assert.Equal("Label", vm.ArtifactSortKey);
        Assert.True(vm.ArtifactSortDescending);
        Assert.Equal(expectedOrder, vm.ArtifactRows.Select(static row => row.Key));
        var table = Assert.Single(view.GetVisualDescendants().OfType<ListBox>(),
            static control => control.Name == "CoordinateArtifactList");
        Assert.Equal(vm.ArtifactRows, Assert.IsAssignableFrom<IEnumerable<CoordinateArtifactRow>>(table.ItemsSource));
        var row = Assert.Single(vm.ArtifactRows, static row => row.Key == "array-tl");
        Assert.Equal((40d, 30d, 400d, 300d, 4d, 2d),
            (row.MachineX, row.MachineY, row.PixelX, row.PixelY, row.WorldX, row.WorldY));
        Assert.Equal((40d, 30d), (row.SafeMachineX, row.SafeMachineY));
        var point = Assert.Single(vm.Snapshot.Points, static point => point.Key == "array-tl");
        Assert.Equal(new Point2(4d, 2d), point.World);
        Assert.Equal(new Point2(4d, 2d), point.SafeWorld);
        var canvas = Assert.IsType<PadCanvas>(view.FindControl<PadCanvas>("CoordinatePadCanvas"));
        var overlay = Assert.IsType<Canvas>(view.FindControl<Canvas>("CoordinateOverlayCanvas"));
        var handle = Assert.Single(overlay.Children.OfType<Ellipse>(),
            static ellipse => ToolTip.GetTip(ellipse) is "Array TL" or TextBlock { Text: "Array TL" });
        var expected = canvas.TranslatePoint(canvas.WorldToScreen(new Point2(4d, 2d)), overlay)!.Value;
        Assert.Equal(expected.X, Canvas.GetLeft(handle) + handle.Width / 2d, 6);
        Assert.Equal(expected.Y, Canvas.GetTop(handle) + handle.Height / 2d, 6);
        CoordinatePlannerWorkspaceViewModel.CoordinatePlannerTextExportRequest? export = null;
        vm.RequestSaveTextFileAsync = request =>
        {
            export = request;
            return Task.FromResult(true);
        };

        await vm.ExportArtifactsJsonCommand.ExecuteAsync(null);

        var request = Assert.IsType<CoordinatePlannerWorkspaceViewModel.CoordinatePlannerTextExportRequest>(export);
        var exported = Assert.IsType<CoordinateArtifactSnapshot>(
            JsonSerializer.Deserialize<CoordinateArtifactSnapshot>(request.Content, _exportJsonOptions));
        Assert.Equal(vm.ArtifactRows, exported.Rows);
        Assert.Equal(expectedOrder, exported.Rows.Select(static row => row.Key));
        Assert.Equal(row, Assert.Single(exported.Rows, static row => row.Key == "array-tl"));
        return row;
    }

    private static CoordinatePlannerWorkspaceViewModel CreateViewModel() => new(
        new CoordinatePlannerWorkspaceUseCase(),
        new CoordinatePlannerWorkspaceSession(
            TestGeometryFactory.CreateRegularGrid(1, 1, cellWidth: 10d, cellHeight: 5d),
            [], [], SourceRevision: 0,
            DefaultMachineWidth: 100d, DefaultMachineHeight: 50d,
            DefaultPixelWidth: 1000, DefaultPixelHeight: 500));
}
