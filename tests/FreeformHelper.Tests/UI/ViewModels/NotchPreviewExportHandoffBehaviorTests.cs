// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Export;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.ViewModelPropertyTestHarness;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchPreviewExportHandoffBehaviorTests
{
    [Fact]
    public void ExportSelection_ChangesHandoffTypeProfileAndVersionAndNotifiesBindings()
    {
        using var culture = TestCulture.UseEnUs();
        var vm = new FreeformHelperViewModel { NotchPreviewAutoPlayEnabled = false };
        vm.SelectedNotchExportFileTypeOption = vm.NotchExportFileTypeOptions.Single(
            static option => option.Value == FreeformHelperViewModel.NotchExportFileType.Cv22);
        var changed = new ConcurrentQueue<string?>();
        vm.PropertyChanged += (_, args) => changed.Enqueue(args.PropertyName);

        vm.SelectedNotchExportFileTypeOption = vm.NotchExportFileTypeOptions.Single(
            static option => option.Value == FreeformHelperViewModel.NotchExportFileType.Cv21);
        vm.SelectedNotchExportProfileOption = vm.NotchExportProfileOptions.Single(
            static option => option.Value == NotchExportProfile.Debug);

        Assert.Equal("C v2.1 (.c)", vm.NotchExportHandoffFileText);
        Assert.Equal("v2.1", vm.NotchExportHandoffVersionText);
        Assert.Equal("Debug (trace + sim mask)", vm.NotchExportHandoffProfileText);
        Assert.Contains(nameof(vm.NotchExportHandoffFileText), changed);
        Assert.Contains(nameof(vm.NotchExportHandoffVersionText), changed);
        Assert.Contains(nameof(vm.NotchExportHandoffProfileText), changed);

        vm.SelectedNotchExportFileTypeOption = vm.NotchExportFileTypeOptions.Single(
            static option => option.Value == FreeformHelperViewModel.NotchExportFileType.Csv);
        vm.SelectedNotchExportProfileOption = vm.NotchExportProfileOptions.Single(
            static option => option.Value == NotchExportProfile.Release);

        Assert.Equal("CSV review (.csv)", vm.NotchExportHandoffFileText);
        Assert.Equal("Review window selection", vm.NotchExportHandoffVersionText);
        Assert.Equal("Release (minimal FW)", vm.NotchExportHandoffProfileText);

        vm.SelectedNotchExportFileTypeOption = vm.NotchExportFileTypeOptions.Single(
            static option => option.Value == FreeformHelperViewModel.NotchExportFileType.Cv22);

        Assert.Equal("C v2.2 (.c)", vm.NotchExportHandoffFileText);
        Assert.Equal("v2.2", vm.NotchExportHandoffVersionText);
    }

    [Fact]
    public void InitializeExportOptionsDoesNotInvokeChangeCallbacks()
    {
        var callbacks = new List<string>();
        var workspace = new NotchWorkspaceViewModel(
            validationOperations: null!, focusValidation: null!, previewOperations: null!,
            playbackOperations: null!, detailOperations: null!,
            exportOperations: new NotchExportOperations(
                CreatePorts: null!, WorkflowOperations: null!, GenerateAsync: null!,
                ReadSafetyAudit: null!, GetSelectionDialog: null!, AttachEditing: null!,
                PreviewRow: null!, ApplyVersion: null!,
                FileTypeChanged: _ => callbacks.Add("fileType"),
                ProfileChanged: _ => callbacks.Add("profile"),
                InvalidateProjection: null!, DropGeneratedTable: null!, ClearGenerationCache: null!));

        workspace.InitializeExportOptions();

        Assert.Equal(workspace.NotchExportFileTypeOptions[0], workspace.SelectedNotchExportFileTypeOption);
        Assert.Equal(workspace.NotchExportProfileOptions[0], workspace.SelectedNotchExportProfileOption);
        Assert.Empty(callbacks);
    }

    [AvaloniaTheory]
    [InlineData(nameof(FreeformHelperViewModel.SelectedNotchExportFileTypeOption),
        nameof(FreeformHelperViewModel.NotchExportHandoffFileText))]
    [InlineData(nameof(FreeformHelperViewModel.SelectedNotchExportProfileOption),
        nameof(FreeformHelperViewModel.NotchExportHandoffProfileText))]
    public void ExportOptionChangeCallsBackBetweenNotificationsAndSameValueIsSilent(string propertyName, string callbackProperty)
    {
        using var culture = TestCulture.UseEnUs();
        using var scope = new SettingsDraftTestScope();
        var vm = scope.Owner;
        var oldValue = Read(vm, propertyName);
        object newValue = propertyName == nameof(vm.SelectedNotchExportFileTypeOption)
            ? Assert.Single(vm.NotchExportFileTypeOptions,
                static option => option.Value == FreeformHelperViewModel.NotchExportFileType.Cv21)
            : Assert.Single(vm.NotchExportProfileOptions, static option => option.Value == NotchExportProfile.Debug);
        var raised = new ConcurrentQueue<(string Phase, string? Name, object? Sender, object Value)>();
        vm.PropertyChanging += (sender, args) =>
            raised.Enqueue(("Changing", args.PropertyName, sender, Read(vm, propertyName)));
        vm.PropertyChanged += (sender, args) =>
            raised.Enqueue(("Changed", args.PropertyName, sender, Read(vm, propertyName)));

        Write(vm, propertyName, newValue);

        // Each callback publishes its handoff text before the selected option's Changed event.
        Assert.Equal(
            [("Changing", propertyName, (object?)vm, oldValue),
             ("Changed", callbackProperty, vm, newValue),
             ("Changed", propertyName, vm, newValue)],
            raised.Where(entry => entry.Name == propertyName || entry.Name == callbackProperty));
        raised.Clear();

        Write(vm, propertyName, newValue);

        Assert.Empty(raised);
    }
}
