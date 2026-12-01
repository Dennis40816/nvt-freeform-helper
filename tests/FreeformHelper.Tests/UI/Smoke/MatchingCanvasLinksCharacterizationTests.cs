// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using FreeformHelper.Application.Services;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class MatchingCanvasLinksCharacterizationTests
{
    private static readonly string[] _expectedNotificationNames =
    [
        "Changing:MatchLinksForCanvas",
        "Changed:MatchLinksForCanvas",
        "Changed:WorkspaceMatchSummary",
    ];

    [AvaloniaFact]
    public void SameReferenceDoesNotNotify()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var vm = new FreeformHelperViewModel();
        IReadOnlyList<PadMatchLink> links = [new(11, 101, 4, 0.5, 1)];
        vm.MatchLinksForCanvas = links;
        var notifications = Observe(vm);

        vm.MatchLinksForCanvas = links;

        Assert.Same(links, vm.MatchLinksForCanvas);
        Assert.Empty(notifications);
    }

    [AvaloniaFact]
    public void NewReferencePublishesOldThenNewValueBeforeWorkspaceSummary()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var vm = new FreeformHelperViewModel();
        IReadOnlyList<PadMatchLink> previous = [new(11, 101, 4, 0.5, 1)];
        IReadOnlyList<PadMatchLink> replacement = [.. previous];
        vm.MatchLinksForCanvas = previous;
        var notifications = Observe(vm);

        vm.MatchLinksForCanvas = replacement;

        Assert.Equal(_expectedNotificationNames, notifications.Select(static entry => entry.Name));
        Assert.Same(previous, notifications[0].Links);
        Assert.Same(replacement, notifications[1].Links);
        Assert.Same(replacement, notifications[2].Links);
        Assert.Same(replacement, vm.MatchLinksForCanvas);
        Assert.All(notifications, entry => Assert.Same(vm, entry.Sender));
    }

    [AvaloniaFact]
    public async Task MatchClearAndReloadKeepCanvasAndWorkspaceSummaryInStepAsync()
    {
        using var project = new SyntheticWorkflowProjectScope();
        var vm = await project.LoadAsync();
        vm.ClearStep1ResultCommand.Execute(null);
        var view = new FreeformHelperView { DataContext = vm };
        var window = new Window { Content = view, Width = 1200, Height = 900 };
        try
        {
            window.Show();
            await HeadlessUiPump.FlushQueueAsync();
            var canvas = Assert.Single(view.GetVisualDescendants().OfType<PadCanvas>());
            AssertCanvasAndSummary(vm, canvas, ready: false);

            var notifications = Observe(vm);
            await vm.MatchCommand.ExecuteAsync(null);
            await HeadlessUiPump.FlushQueueAsync();
            AssertCanvasAndSummary(vm, canvas, ready: true);
            AssertLinkPublication(notifications, "Overlap links are ready.");
            var matched = vm.MatchLinksForCanvas.ToArray();
            vm.PickSaveProjectPathAsync = () => Task.FromResult<string?>(project.PathFor("matched.json"));
            // The view asks in a dialog whether to embed the DXF; no one can answer it in a headless run.
            vm.ConfirmEmbedDxfAsync = () => Task.FromResult(true);
            Assert.True(await vm.SaveProjectAsync(), vm.StatusText);

            notifications.Clear();
            vm.ClearStep1ResultCommand.Execute(null);
            await HeadlessUiPump.FlushQueueAsync();
            AssertCanvasAndSummary(vm, canvas, ready: false);
            AssertLinkPublication(notifications, "Build CAD↔Regular overlap links with Match overlaps.");

            notifications.Clear();
            Assert.True((await vm.LoadProjectFromPathAsync(project.PathFor("matched.json"))).IsLoaded, vm.StatusText);
            await vm.WaitForGridRebuildIdleAsync();
            await HeadlessUiPump.FlushQueueAsync();
            AssertCanvasAndSummary(vm, canvas, ready: true);
            Assert.Equal(matched, vm.MatchLinksForCanvas);
            AssertLinkPublication(notifications, "Overlap links are ready.");
        }
        finally
        {
            window.Close();
        }
    }

    private static List<Notification> Observe(FreeformHelperViewModel vm)
    {
        var notifications = new List<Notification>();
        vm.PropertyChanging += (sender, args) =>
            notifications.Add(new("Changing:" + args.PropertyName, sender, vm.MatchLinksForCanvas, vm.WorkspaceMatchSummary));
        vm.PropertyChanged += (sender, args) =>
            notifications.Add(new("Changed:" + args.PropertyName, sender, vm.MatchLinksForCanvas, vm.WorkspaceMatchSummary));
        return notifications;
    }

    private static void AssertLinkPublication(List<Notification> notifications, string summary)
    {
        var publication = notifications.Where(static entry => entry.Name is
            "Changing:MatchLinksForCanvas" or "Changed:MatchLinksForCanvas" or "Changed:WorkspaceMatchSummary").ToArray();
        Assert.Equal(_expectedNotificationNames, publication.Select(static entry => entry.Name));
        Assert.NotSame(publication[0].Links, publication[1].Links);
        Assert.Same(publication[1].Links, publication[2].Links);
        Assert.Equal(summary, publication[1].Summary);
        Assert.Equal(summary, publication[2].Summary);
    }

    private static void AssertCanvasAndSummary(FreeformHelperViewModel vm, PadCanvas canvas, bool ready)
    {
        Assert.Same(vm.MatchLinksForCanvas, canvas.PadMatchLinks);
        Assert.Equal(ready, vm.GetWorkflowStateSnapshot().HasStep1Result);
        Assert.Equal(ready, vm.MatchLinksForCanvas.Count > 0);
        Assert.Equal(ready ? "Overlap links are ready." : "Build CAD↔Regular overlap links with Match overlaps.",
            vm.WorkspaceMatchSummary);
    }

    private sealed record Notification(string Name, object? Sender, IReadOnlyList<PadMatchLink> Links, string Summary);
}
