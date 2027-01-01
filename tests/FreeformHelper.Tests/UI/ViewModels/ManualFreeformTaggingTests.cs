using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using FreeformHelper.UI.Views.PadInfoSections;
using FreeformHelper.UI.Views.WorkflowSteps;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ManualFreeformTaggingTests
{
    private static readonly double[] _threePadGridXEdges = [0.0, 10.0, 20.0, 30.0];
    private static readonly double[] _threePadGridYEdges = [0.0, 10.0];
    private static readonly int[] _selectedRegular0And2 = [0, 2];

    private static ProjectFile ProjectFileOf(FreeformHelperViewModel viewModel)
        => FreeformHelperViewModelPrivateAccess.ProjectFile(viewModel);

    private static RegularPad CreateRectRegular(int row, int col, int index, double minX, double minY, double maxX, double maxY)
    {
        var polygon = TestGeometryFactory.CreateRect(minX, minY, maxX, maxY);

        return new RegularPad(row, col, index, polygon);
    }

    private static FreeformHelperViewModel CreateViewModelWithThreeRegularPads(out List<RegularPad> pads, FreeformType initial = FreeformType.None)
    {
        var padList = new List<RegularPad>
        {
            CreateRectRegular(row: 0, col: 0, index: 0, minX: 0, minY: 0, maxX: 10, maxY: 10),
            CreateRectRegular(row: 0, col: 1, index: 1, minX: 10, minY: 0, maxX: 20, maxY: 10),
            CreateRectRegular(row: 0, col: 2, index: 2, minX: 20, minY: 0, maxX: 30, maxY: 10),
        };
        padList.ForEach(pad => pad.ApplyFreeform(initial));
        var vm = new FreeformHelperViewModel
        {
            RegularPads = new ObservableCollection<RegularPad>(padList),
        };
        FreeformHelperViewModelPrivateAccess.Grid(vm) = new RegularGrid(rows: 1, cols: 3, xEdges: _threePadGridXEdges, yEdges: _threePadGridYEdges, pads: padList);
        pads = padList;
        return vm;
    }

    [Fact]
    public void SetFreeformCommands_WithoutAGrid_ReportThatTheGridMustBeBuiltFirst()
    {
        var vm = new FreeformHelperViewModel();

        vm.SetFreeformXCommand.Execute(null);

        Assert.Equal("Freeform tagging: build grid first.", vm.StatusText);
        Assert.False(vm.HasUnsavedChanges);
    }

    [Fact]
    public void SetFreeformCommands_WithoutSelectedRegularPads_AskForASelectionAndChangeNothing()
    {
        var vm = CreateViewModelWithThreeRegularPads(out var pads);

        vm.SetFreeformXYCommand.Execute(null);

        Assert.Equal("Freeform tagging: select regular pads first.", vm.StatusText);
        Assert.All(pads, static pad => Assert.Equal(FreeformType.None, pad.Freeform));
        Assert.False(vm.HasUnsavedChanges);
    }

    [Theory]
    [InlineData("X", FreeformType.XWay)]
    [InlineData("Y", FreeformType.YWay)]
    [InlineData("XY", FreeformType.XYWay)]
    public void SetFreeformCommands_TagOnlyTheSelectedPads_AndRecordTheOverrides(string command, FreeformType expected)
    {
        var vm = CreateViewModelWithThreeRegularPads(out var pads);
        vm.ApplyCanvasSelection(Array.Empty<int>(), _selectedRegular0And2);

        switch (command)
        {
            case "X":
                vm.SetFreeformXCommand.Execute(null);
                break;
            case "Y":
                vm.SetFreeformYCommand.Execute(null);
                break;
            default:
                vm.SetFreeformXYCommand.Execute(null);
                break;
        }

        Assert.Equal(expected, pads[0].Freeform);
        Assert.Equal(FreeformType.None, pads[1].Freeform);
        Assert.Equal(expected, pads[2].Freeform);
        Assert.Equal($"Freeform set to {expected} for 2 regular pads.", vm.StatusText);
        Assert.True(vm.HasUnsavedChanges);
        var overrides = ProjectFileOf(vm).FreeformOverrides;
        Assert.Equal(2, overrides.Count);
        Assert.Equal(expected, overrides[0]);
        Assert.Equal(expected, overrides[2]);
        Assert.False(overrides.ContainsKey(1));
    }

    [AvaloniaFact]
    public void SetFreeformNoneCommand_ClearsEarlierTagsAndRemovesTheirOverrides()
    {
        var vm = CreateViewModelWithThreeRegularPads(out var pads);
        vm.ApplyCanvasSelection(Array.Empty<int>(), _selectedRegular0And2);
        vm.SetFreeformXCommand.Execute(null);
        var overrides = ProjectFileOf(vm).FreeformOverrides;
        Assert.Equal(2, overrides.Count);

        vm.ApplyCanvasSelection(Array.Empty<int>(), [2]);
        vm.SetFreeformNoneCommand.Execute(null);

        Assert.Equal(FreeformType.XWay, pads[0].Freeform);
        Assert.Equal(FreeformType.None, pads[2].Freeform);
        Assert.Equal("Freeform set to None for 1 regular pads.", vm.StatusText);
        Assert.Equal(2, overrides.Count);
        Assert.Equal(FreeformType.XWay, overrides[0]);
        Assert.Equal(FreeformType.None, overrides[2]);
        Assert.False(overrides.ContainsKey(1));
    }

    [Fact]
    public async Task SetFreeformCommands_AreNotRunnableWhileProjectEditingIsDisabled()
    {
        var vm = CreateViewModelWithThreeRegularPads(out var pads);
        vm.ApplyCanvasSelection(Array.Empty<int>(), _selectedRegular0And2);
        var editingEnabledDuringLoad = true;
        var setXRunnableDuringLoad = true;
        var setNoneRunnableDuringLoad = true;
        vm.PickLoadProjectPathAsync = () =>
        {
            editingEnabledDuringLoad = vm.IsProjectEditingEnabled;
            setXRunnableDuringLoad = vm.SetFreeformXCommand.CanExecute(null);
            setNoneRunnableDuringLoad = vm.SetFreeformNoneCommand.CanExecute(null);
            return Task.FromResult<string?>(null);
        };

        await vm.LoadProjectCommand.ExecuteAsync(null);

        Assert.False(editingEnabledDuringLoad);
        Assert.False(setXRunnableDuringLoad);
        Assert.False(setNoneRunnableDuringLoad);
        Assert.All(pads, static pad => Assert.Equal(FreeformType.None, pad.Freeform));
    }

    [Fact]
    public void RegularPadInfo_FreeformButtons_ForwardTheTypeAndThePadIdsAndThenClosePadInfo()
    {
        var pads = new List<RegularPad>
        {
            CreateRectRegular(row: 0, col: 0, index: 5, minX: 0, minY: 0, maxX: 10, maxY: 10),
            CreateRectRegular(row: 0, col: 1, index: 6, minX: 10, minY: 0, maxX: 20, maxY: 10),
        };
        var applied = new List<(int[] Ids, FreeformType Type)>();
        var closed = 0;
        var info = new RegularPadInfoViewModel(
            pads: pads,
            toDisplayRow: static row => row,
            getDxfIndex: null,
            getMatchedCadPadIds: null,
            getMatchedCadLinks: null,
            applyPadSize: null,
            resetPadSize: null,
            setFreeform: (ids, type) => applied.Add((ids.ToArray(), type)),
            getCrossIcOwnerShares: null,
            getNotchRowsByRegularPad: null,
            highlightCadOwnerPads: null,
            focusRegularMatches: null,
            highlightRegularMatches: null,
            closePadInfo: () => closed++);

        info.SetFreeformXCommand.Execute(null);
        info.SetFreeformYCommand.Execute(null);
        info.SetFreeformXYCommand.Execute(null);
        info.SetFreeformNoneCommand.Execute(null);

        Assert.Equal(
            [FreeformType.XWay, FreeformType.YWay, FreeformType.XYWay, FreeformType.None],
            applied.Select(static entry => entry.Type));
        Assert.All(applied, static entry => Assert.Equal([5, 6], entry.Ids));
        Assert.Equal(4, closed);
    }

    [Fact]
    public void RegularPadInfo_FreeformButtons_WithoutCallbacks_DoNothingAndDoNotThrow()
    {
        var pad = CreateRectRegular(row: 0, col: 0, index: 5, minX: 0, minY: 0, maxX: 10, maxY: 10);
        var info = new RegularPadInfoViewModel(
            pads: new List<RegularPad> { pad },
            toDisplayRow: static row => row,
            getDxfIndex: null,
            getMatchedCadPadIds: null,
            getMatchedCadLinks: null,
            applyPadSize: null,
            resetPadSize: null,
            setFreeform: null,
            getCrossIcOwnerShares: null,
            getNotchRowsByRegularPad: null,
            highlightCadOwnerPads: null,
            focusRegularMatches: null,
            highlightRegularMatches: null,
            closePadInfo: null);

        var exception = Record.Exception(() => info.SetFreeformXYCommand.Execute(null));

        Assert.Null(exception);
        Assert.Equal(FreeformType.None, pad.Freeform);
    }

    [AvaloniaTheory]
    [InlineData("None", FreeformType.XYWay, FreeformType.None)]
    [InlineData("X", FreeformType.None, FreeformType.XWay)]
    [InlineData("Y", FreeformType.None, FreeformType.YWay)]
    [InlineData("XY", FreeformType.None, FreeformType.XYWay)]
    public async Task StepTwoClickTagsOnlyTheCurrentSelectionAsync(string text, FreeformType initial, FreeformType expected)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var vm = CreateViewModelWithThreeRegularPads(out var pads, initial);
        var host = new RightWorkflowStep2View { DataContext = vm };
        var window = ShowAssignmentHost(host);
        vm.IsStep2Expanded = true;
        vm.ApplyCanvasSelection([], [0, 2]);
        HeadlessUiPump.Drain(window);
        AssertAssignmentPresentation(window, host);
        vm.ApplyCanvasSelection([], [1]);
        await HeadlessUiPump.WaitUntilAsync(
            () => !vm.PadInspectorUi.IsDeferredRefreshPending, "The selected pad inspector did not finish loading.");

        ClickAssignmentButton(window, host, text);

        Assert.Equal([initial, expected, initial], pads.Select(static pad => pad.Freeform));
        var freeform = Assert.Single(vm.PadInspectorCompensationLines, static line => line.Label == "Freeform");
        Assert.Equal(expected.ToString(), freeform.Value);
        Assert.Equal($"Freeform set to {expected} for 1 regular pads.", vm.StatusText);
        Assert.True(vm.HasUnsavedChanges);
    }

    [AvaloniaTheory]
    [InlineData("None", FreeformType.XYWay, FreeformType.None)]
    [InlineData("X", FreeformType.None, FreeformType.XWay)]
    [InlineData("Y", FreeformType.None, FreeformType.YWay)]
    [InlineData("XY", FreeformType.None, FreeformType.XYWay)]
    public void PadInfoClickTagsItsOriginalPadsAndClosesOnceWithoutApplyingSize(
        string text, FreeformType initial, FreeformType expected)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var vm = CreateViewModelWithThreeRegularPads(out var pads, initial);
        var closed = 0;
        var sizesApplied = 0;
        var info = new RegularPadInfoViewModel(
            pads: [pads[0], pads[2]],
            toDisplayRow: static row => row,
            getDxfIndex: null,
            getMatchedCadPadIds: null,
            getMatchedCadLinks: null,
            applyPadSize: (_, _, _, _) => sizesApplied++,
            resetPadSize: null,
            setFreeform: vm.SetFreeformForPadIndices,
            getCrossIcOwnerShares: null,
            getNotchRowsByRegularPad: null,
            highlightCadOwnerPads: null,
            focusRegularMatches: null,
            highlightRegularMatches: null,
            closePadInfo: () => closed++);
        var host = new RegularPadInfoContentView { DataContext = info };
        var window = ShowAssignmentHost(host);
        info.PadWidth += 1m;
        vm.ApplyCanvasSelection([], [1]);
        HeadlessUiPump.Drain(window);
        AssertAssignmentPresentation(window, host);

        ClickAssignmentButton(window, host, text);

        Assert.Equal([expected, initial, expected], pads.Select(static pad => pad.Freeform));
        Assert.Equal(1, closed);
        Assert.Equal(0, sizesApplied);
        Assert.True(info.HasPendingChanges);
    }

    [AvaloniaFact]
    public async Task ProjectLoadingDisablesBothRealAssignmentHostsAsync()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var vm = CreateViewModelWithThreeRegularPads(out var pads);
        var view = new FreeformHelperView { DataContext = vm };
        var window = ShowAssignmentHost(view);
        window.Width = 1400;
        vm.IsStep2Expanded = true;
        vm.ApplyCanvasSelection([], [1]);
        var popover = view.FindControl<PadInfoPopover>("PadInfoPopover")!;
        popover.DataContext = new RegularPadInfoViewModel(
            [pads[0]], static row => row, null, null, null, null, null,
            vm.SetFreeformForPadIndices, null, null, null, null, null);
        view.FindControl<Canvas>("PadInfoOverlay")!.IsVisible = true;
        HeadlessUiPump.Drain(window);
        var step = Assert.Single(view.GetVisualDescendants().OfType<RightWorkflowStep2View>());
        var buttons = AssignmentButtons(step).Concat(AssignmentButtons(popover)).ToArray();
        Assert.Equal(8, buttons.Length);
        Assert.All(buttons, static button => Assert.True(button.IsEffectivelyEnabled));
        var inspected = false;
        vm.PickLoadProjectPathAsync = () =>
        {
            HeadlessUiPump.Drain(window);
            Assert.False(view.IsEnabled);
            Assert.All(buttons, static button => Assert.False(button.IsEffectivelyEnabled));
            Assert.All(AssignmentButtons(step), static button => Assert.False(button.Command!.CanExecute(null)));
            inspected = true;
            return Task.FromResult<string?>(null);
        };

        await vm.LoadProjectCommand.ExecuteAsync(null);

        HeadlessUiPump.Drain(window);
        Assert.True(inspected);
        Assert.All(buttons, static button => Assert.True(button.IsEffectivelyEnabled));
        Assert.All(pads, static pad => Assert.Equal(FreeformType.None, pad.Freeform));
    }

    private static Window ShowAssignmentHost(UserControl host)
    {
        var window = new Window { Content = host, Width = 360, Height = 1000 };
        HeadlessSessionGuardAttribute.CloseAtTestEnd(window);
        window.Show();
        HeadlessUiPump.Drain(window);
        return window;
    }

    private static Button[] AssignmentButtons(UserControl host) => host.GetVisualDescendants().OfType<Button>()
        .Where(static button => button.Content is "None" or "X" or "Y" or "XY" && button.Command is not null).ToArray();

    private static void AssertAssignmentPresentation(Window window, UserControl host)
    {
        var buttons = AssignmentButtons(host);
        Assert.Equal(["None", "X", "Y", "XY"], buttons.Select(static button => button.Content));
        Assert.Equal(["Mark selection as none.", "Mark selection as X-way.", "Mark selection as Y-way.", "Mark selection as XY-way."],
            buttons.Select(static button => Assert.IsType<TextBlock>(ToolTip.GetTip(button)).Text));
        Assert.Equal(["None", "X", "Y", "XY"], buttons.Select(static button => new ButtonAutomationPeer(button).GetName()));
        // Four plain action buttons on one shared, filled segment track: none of them can stay selected.
        Assert.All(buttons, static button =>
        {
            Assert.IsType<Button>(button);
            Assert.Contains("actionGhost", button.Classes);
        });
        var track = Assert.Single(buttons.Select(static button => button.GetVisualAncestors().OfType<Border>()
            .First(static border => border.Classes.Contains("toggleSegmentGroup"))).Distinct());
        Assert.True(Assert.IsAssignableFrom<ISolidColorBrush>(track.Background).Color.A > 0);
        Assert.True(buttons[0].Focus());
        Assert.All(buttons.Skip(1), button =>
        {
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "\t");
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "\t");
            Assert.True(button.IsFocused);
        });
    }

    private static void ClickAssignmentButton(Window window, UserControl host, string text)
    {
        HeadlessUiPump.Drain(window);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var button = Assert.Single(AssignmentButtons(host), button => Equals(button.Content, text));
        Assert.True(button.IsEffectivelyVisible);
        Assert.True(button.IsEffectivelyEnabled);
        var position = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(position, MouseButton.Left);
        window.MouseUp(position, MouseButton.Left);
        HeadlessUiPump.Drain(window);
    }
}
