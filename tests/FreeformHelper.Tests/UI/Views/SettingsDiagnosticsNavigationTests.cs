// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FreeformHelper.Application.Services;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using FreeformHelper.UI.Views.RightWorkflowSections;
using FreeformHelper.UI.Views.WorkflowSteps;
using Nvt.Core.Avalonia.Panels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class SettingsDiagnosticsNavigationTests
{
    private static readonly Type[] _normalSteps =
    [
        typeof(RightWorkflowStep1View), typeof(RightWorkflowStep2View),
        typeof(RightWorkflowStep3View), typeof(RightWorkflowStep5View),
    ];

    [AvaloniaTheory]
    [InlineData("Step2Block")]
    [InlineData("Step3Block")]
    [InlineData("Step5Block")]
    public void ExpandingSettingsStepRequestsItsBlockIntoView(string blockName)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var scope = new SettingsDraftTestScope();
        var tab = new RightWorkflowSettingsTabView { DataContext = scope.Owner };
        var host = new Window { Width = 480, Height = 400, Content = new ScrollViewer { Content = tab } };
        HeadlessSessionGuardAttribute.CloseAtTestEnd(host);
        host.Show();
        HeadlessUiPump.Drain(host);
        var block = Assert.IsAssignableFrom<UserControl>(tab.FindControl<Control>(blockName));
        var panel = Assert.IsType<CollapsiblePanel>(block.FindControl<Control>(blockName));
        panel.IsExpanded = false;
        HeadlessUiPump.Drain(host);
        var requests = new List<object?>();
        tab.AddHandler(Control.RequestBringIntoViewEvent, (_, args) => requests.Add(args.TargetObject),
            RoutingStrategies.Bubble, handledEventsToo: true);

        panel.IsExpanded = true;
        HeadlessUiPump.Drain(host);

        Assert.True(panel.IsExpanded);
        Assert.Contains(block, requests);
    }

    [AvaloniaFact]
    public void DiagnosticsMoveToInspectorAndTheirSettingsLinkKeepsTheExistingSection()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var scope = new SettingsDraftTestScope();
        var owner = scope.Owner;
        var panel = new RightWorkflowPanel { DataContext = owner };
        var host = new Window { Width = 480, Height = 900, Content = new ScrollViewer { Content = panel } };
        var settings = new SettingsWindow { DataContext = owner.CreateSettingsWindowViewModel() };
        HeadlessSessionGuardAttribute.CloseAtTestEnd(host);
        HeadlessSessionGuardAttribute.CloseAtTestEnd(settings);
        host.Show();
        settings.Show();
        HeadlessUiPump.Drain(host);
        var normal = Assert.Single(panel.GetVisualDescendants().OfType<RightWorkflowSettingsTabView>());
        Assert.Equal(_normalSteps, normal.GetVisualDescendants().OfType<UserControl>()
            .Select(control => control.GetType()).Where(type => _normalSteps.Contains(type)));
        Assert.Empty(normal.GetVisualDescendants().OfType<RightWorkflowStep4View>());
        var inspector = Assert.Single(panel.GetVisualDescendants().OfType<RightWorkflowInspectorView>());
        Assert.NotNull(inspector.FindControl<Control>("Step6Block"));
        Assert.Empty(owner.SelectedCadPadIds);
        Assert.Empty(owner.SelectedRegularPadIndices);
        var workflow = owner.GetWorkflowStateSnapshot();
        owner.IsStep4Expanded = true;
        HeadlessUiPump.Drain(host);
        Assert.True(owner.IsRightPanelInspectorTab);
        Assert.Contains(inspector.GetVisualDescendants().OfType<SelectableTextBlock>(), text => text.Text == "Diagnostics");
        var mapping = Assert.Single(inspector.GetVisualDescendants().OfType<RightWorkflowStep4View>());
        panel.OpenSettingsRequested += (_, args) => settings.NavigateToSection(args.Section);
        var link = Assert.Single(mapping.GetVisualDescendants().OfType<Button>(),
            button => Equals(button.Tag, nameof(SettingsWindowSection.Step4IndexDiagnostics)));
        link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        HeadlessUiPump.Drain(settings);
        var draft = Assert.IsType<SettingsWindowViewModel>(settings.DataContext);
        Assert.Equal(SettingsWindowSection.Step4IndexDiagnostics, draft.SelectedSection);
        Assert.Equal("Diagnostics", draft.SettingsSelectedSectionTitle);
        Assert.Equal("Diagnostics", settings.FindControl<ToggleButton>("Step4NavButton")!.Content);
        Assert.True(settings.FindControl<ToggleButton>("Step5NavButton")!.Bounds.Y <
            settings.FindControl<ToggleButton>("Step4NavButton")!.Bounds.Y);
        Assert.Equal(workflow, owner.GetWorkflowStateSnapshot());
        owner.IsRightPanelSettingsTab = true;
        owner.IsStep6Expanded = true;
        HeadlessUiPump.Drain(host);
        Assert.True(owner.IsRightPanelInspectorTab);
    }

    [AvaloniaFact]
    public async Task DiagnosticsRunWithoutPadSelectionAndDoNotBecomeAnExportPrerequisiteAsync()
    {
        using var files = new NotchDataEditExportTestScope();
        using var scope = new SettingsDraftTestScope(await files.CreateAsync());
        var owner = scope.Owner;
        owner.ApplyCanvasSelection([], []);
        owner.IsStep4Expanded = true;
        Assert.True(owner.AnalyzeIndexMappingCommand.CanExecute(null));
        await owner.AnalyzeIndexMappingCommand.ExecuteAsync(null);
        Assert.True(owner.GetWorkflowStateSnapshot().HasStep4Result);
        Assert.True(owner.IsStep4Expanded);
        Assert.False(owner.IsStep5Expanded);
        Assert.NotNull(await owner.CreateSimulationWorkspaceSessionAsync(silent: true));
        owner.NotchValidationRegularPadId = owner.RegularPads[0].RegularPadId;
        Assert.True(owner.AnalyzeNotchValidationCommand.CanExecute(null));
        owner.AnalyzeNotchValidationCommand.Execute(null);
        Assert.StartsWith("Validation updated:", owner.StatusText, StringComparison.Ordinal);
        Assert.Empty(owner.SelectedCadPadIds);
        Assert.Empty(owner.SelectedRegularPadIndices);
        var draft = owner.CreateSettingsWindowViewModel();
        draft.SelectedSection = SettingsWindowSection.Step4IndexDiagnostics;
        draft.MappingWeightIou += 1m;
        draft.SaveCommand.Execute(null);
        var state = owner.GetWorkflowStateSnapshot();
        Assert.Equal(WorkflowResultStatus.Stale, state.Step4.Status);
        Assert.True(WorkflowStepGateService.Validate(WorkflowStepId.Step5Export, state).IsAllowed);
    }

    [AvaloniaFact]
    public async Task CategoryActionsAppearOnlyInDxfAndTrackIndividualTogglesAndUndoAsync()
    {
        using var files = new LoadingModeTestScope();
        using var scope = new SettingsDraftTestScope(files.CreateViewModel());
        var owner = scope.Owner;
        await owner.OpenDxfCommand.ExecuteAsync(null);
        await owner.WaitForGridRebuildIdleAsync();
        var panel = new LeftDxfPanel { DataContext = owner };
        var host = new Window { Width = 480, Height = 900, Content = panel };
        var settings = new SettingsWindow { DataContext = owner.CreateSettingsWindowViewModel() };
        HeadlessSessionGuardAttribute.CloseAtTestEnd(host);
        HeadlessSessionGuardAttribute.CloseAtTestEnd(settings);
        host.Show();
        settings.Show();
        HeadlessUiPump.Drain(host);
        HeadlessUiPump.Drain(settings);
        Assert.Contains(panel.GetVisualDescendants().OfType<SelectableTextBlock>(),
            text => text.Text == "Layer categories");
        Assert.DoesNotContain(settings.GetVisualDescendants().OfType<SelectableTextBlock>(),
            text => text.Text == "Layer categories");
        var items = Assert.Single(panel.GetVisualDescendants().OfType<ItemsControl>(),
            control => ReferenceEquals(control.ItemsSource, owner.DxfEdit.LayerCategoryRows));
        Assert.Equal(1, Assert.Single(owner.DxfEdit.LayerCategoryRows).SelectedCount);

        owner.ApplyLayerSelection(Assert.Single(owner.LayerToggles), soloSelect: false);
        await owner.WaitForGridRebuildIdleAsync();
        HeadlessUiPump.Drain(host);

        Assert.Equal(0, Assert.Single(owner.DxfEdit.LayerCategoryRows).SelectedCount);
        Assert.Same(owner.DxfEdit.LayerCategoryRows, items.ItemsSource);
        owner.Undo();
        await owner.WaitForGridRebuildIdleAsync();
        HeadlessUiPump.Drain(host);
        Assert.Equal(1, Assert.Single(owner.DxfEdit.LayerCategoryRows).SelectedCount);
        Assert.Same(owner.DxfEdit.LayerCategoryRows, items.ItemsSource);
    }

}
