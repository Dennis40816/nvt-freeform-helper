// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Settings;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.ViewModelPropertyTestHarness;

namespace FreeformHelper.Tests;

/// <summary>Pins Step 1 transitions through the root entries before moving their ownership.</summary>
[Collection("HeadlessUiSerial")]
[Trait("Category", "Characterization")]
public sealed class MatchingStep1SettingsCharacterizationTests
{
    private static readonly string[] _scopeNames =
    [
        nameof(FreeformHelperViewModel.UseLocalSizing),
        nameof(FreeformHelperViewModel.IsWidthRowLocal),
        nameof(FreeformHelperViewModel.IsHeightColumnLocal),
    ];

    private static readonly string[] _pitchNames =
    [
        nameof(FreeformHelperViewModel.XChannels), nameof(FreeformHelperViewModel.YChannels),
        nameof(FreeformHelperViewModel.CascadeIcSettings),
        nameof(FreeformHelperViewModel.ActiveAreaWidth), nameof(FreeformHelperViewModel.ActiveAreaHeight),
        nameof(FreeformHelperViewModel.PitchSizeX), nameof(FreeformHelperViewModel.PitchSizeY),
        nameof(FreeformHelperViewModel.PitchSizeXSummary), nameof(FreeformHelperViewModel.PitchSizeYSummary),
    ];

    private static readonly string[] _optionNames =
    [
        nameof(FreeformHelperViewModel.SelectedScanOrder), nameof(FreeformHelperViewModel.SelectedScanOrderOption),
        nameof(FreeformHelperViewModel.GridAlignmentMode), nameof(FreeformHelperViewModel.SelectedGridAlignmentOption),
        nameof(FreeformHelperViewModel.RegularSourceMode), nameof(FreeformHelperViewModel.SelectedRegularSourceModeOption),
        nameof(FreeformHelperViewModel.IsPanelAlignment), nameof(FreeformHelperViewModel.IsDxfLayerRegularSource),
    ];

    private static readonly (string Name, object Seed, object Input, object Normalized)[] _normalizations =
    [
        (nameof(FreeformHelperViewModel.CoordinatePixelWidth), 17m, 0.4m, 1m),
        (nameof(FreeformHelperViewModel.CoordinatePixelHeight), 19m, 2.6m, 3m),
        (nameof(FreeformHelperViewModel.CoordinatePreferredAaOutlineLayerName), "Previous AA", "  AA ", "AA"),
    ];

    private static readonly (string Name, string Proxy, object Value, bool Undo, string? Dependent)[] _options =
    [
        (nameof(FreeformHelperViewModel.SelectedScanOrder), nameof(FreeformHelperViewModel.SelectedScanOrderOption),
            ScanOrder.RightToLeft_TopToBottom, true, null),
        (nameof(FreeformHelperViewModel.GridAlignmentMode), nameof(FreeformHelperViewModel.SelectedGridAlignmentOption),
            GridAlignmentMode.FromPanelAa, true, nameof(FreeformHelperViewModel.IsPanelAlignment)),
        (nameof(FreeformHelperViewModel.RegularSourceMode), nameof(FreeformHelperViewModel.SelectedRegularSourceModeOption),
            RegularSourceMode.FromDxfLayer, false, nameof(FreeformHelperViewModel.IsDxfLayerRegularSource)),
    ];

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NormalizationPublishesBothNestedTransitionsAndDirtyBeforeTheOuterChanged(int index)
    {
        using var scope = new SettingsDraftTestScope();
        var vm = scope.Owner;
        var (name, seed, input, normalized) = _normalizations[index];
        Write(vm, name, seed);
        vm.HasUnsavedChanges = false;
        using var trace = new RootTrace<object>(vm, () => Read(vm, name), [name]);

        Write(vm, name, input);

        trace.Expect(
            new("changing:" + name, seed, false, false),
            new("changing:" + name, input, false, false),
            new("changed:" + name, normalized, false, false),
            new("changing:HasUnsavedChanges", normalized, false, false),
            new("changed:HasUnsavedChanges", normalized, false, true),
            new("changed:" + name, normalized, false, true));
    }

    [AvaloniaFact]
    public void LocalSizingPublishesEachNestedScopeBeforeItsOuterChanged()
    {
        using var scope = new SettingsDraftTestScope();
        var vm = scope.Owner;
        using var trace = ObserveScopes(vm);

        vm.UseLocalSizing = false;

        trace.Expect(
            new("changing:UseLocalSizing", (true, true, true), false, false),
            new("changing:IsWidthRowLocal", (false, true, true), false, false),
            new("changed:IsWidthRowLocal", (false, false, true), false, false),
            new("changing:HasUnsavedChanges", (false, false, true), false, false),
            new("changed:HasUnsavedChanges", (false, false, true), false, true),
            new("changing:IsHeightColumnLocal", (false, false, true), false, true),
            new("changed:IsHeightColumnLocal", (false, false, false), false, true),
            new("changed:UseLocalSizing", (false, false, false), false, true));
    }

    [AvaloniaTheory]
    [InlineData(nameof(FreeformHelperViewModel.IsWidthRowLocal), false, true)]
    [InlineData(nameof(FreeformHelperViewModel.IsHeightColumnLocal), true, false)]
    public void IndividualScopePublishesTheCombinedFlagInsideItsOwnTransition(string name, bool width, bool height)
    {
        using var scope = new SettingsDraftTestScope();
        var vm = scope.Owner;
        using var trace = ObserveScopes(vm);

        Write(vm, name, false);

        trace.Expect(
            new("changing:" + name, (true, true, true), false, false),
            new("changing:UseLocalSizing", (true, width, height), false, false),
            new("changed:UseLocalSizing", (false, width, height), false, false),
            new("changing:HasUnsavedChanges", (false, width, height), false, false),
            new("changed:HasUnsavedChanges", (false, width, height), false, true),
            new("changed:" + name, (false, width, height), false, true));
    }

    [AvaloniaFact]
    public void ReentrantScopeEditKeepsTheOuterSynchronizationSuppressedUntilItReturns()
    {
        using var scope = new SettingsDraftTestScope();
        var vm = scope.Owner;
        using var trace = ObserveScopes(vm);
        using var edit = LoadingModeTestScope.OnNextChange(vm, nameof(vm.IsWidthRowLocal), () => vm.UseLocalSizing = true);

        vm.UseLocalSizing = false;

        trace.Expect(
            new("changing:UseLocalSizing", (true, true, true), false, false),
            new("changing:IsWidthRowLocal", (false, true, true), false, false),
            new("changed:IsWidthRowLocal", (false, false, true), false, false),
            new("changing:UseLocalSizing", (false, false, true), false, false),
            new("changed:UseLocalSizing", (true, false, true), false, false),
            new("changing:HasUnsavedChanges", (true, false, true), false, false),
            new("changed:HasUnsavedChanges", (true, false, true), false, true),
            new("changing:IsHeightColumnLocal", (true, false, true), false, true),
            new("changed:IsHeightColumnLocal", (true, false, false), false, true),
            new("changed:UseLocalSizing", (true, false, false), false, true));
        Assert.True(edit.WasInvoked);
        trace.Events.Clear();

        vm.IsWidthRowLocal = true;

        trace.Expect(
            new("changing:IsWidthRowLocal", (true, false, false), false, true),
            new("changing:UseLocalSizing", (true, true, false), false, true),
            new("changed:UseLocalSizing", (false, true, false), false, true),
            new("changed:IsWidthRowLocal", (false, true, false), false, true));
    }

    [AvaloniaTheory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public void EnumAndOptionEntriesKeepTheirDifferentNotificationOrder(int index, bool throughOption)
    {
        using var scope = new SettingsDraftTestScope();
        var vm = scope.Owner;
        var setting = _options[index];
        var original = (Read(vm, setting.Name), Read(vm, setting.Proxy));
        var option = OptionFor(vm, index);
        using var trace = new RootTrace<(object, object)>(vm,
            () => (Read(vm, setting.Name), Read(vm, setting.Proxy)), _optionNames);

        Write(vm, throughOption ? setting.Proxy : setting.Name, throughOption ? option : setting.Value);

        Assert.Equal(ExpectedOptionTrace(index, throughOption, original, (setting.Value, option)), trace.Events);
    }

    [AvaloniaFact]
    public void ScanOrderMirrorIgnoresAReentrantOptionWriteAndReleasesItsScope()
    {
        using var scope = new SettingsDraftTestScope();
        var vm = scope.Owner;
        var attempted = vm.ScanOrderOptions[2];
        using var trace = new RootTrace<ScanOrder>(vm, () => vm.SelectedScanOrder, _optionNames);
        using var edit = LoadingModeTestScope.OnNextChange(vm, nameof(vm.SelectedScanOrderOption),
            () => vm.SelectedScanOrderOption = attempted);

        vm.SelectedScanOrder = ScanOrder.RightToLeft_TopToBottom;

        trace.Expect(
            new("changed:CanUndo", ScanOrder.LeftToRight_TopToBottom, true, false),
            new("changing:SelectedScanOrder", ScanOrder.LeftToRight_TopToBottom, true, false),
            new("changed:SelectedScanOrderOption", ScanOrder.RightToLeft_TopToBottom, true, false),
            new("changing:HasUnsavedChanges", ScanOrder.RightToLeft_TopToBottom, true, false),
            new("changed:HasUnsavedChanges", ScanOrder.RightToLeft_TopToBottom, true, true),
            new("changed:SelectedScanOrder", ScanOrder.RightToLeft_TopToBottom, true, true));
        Assert.True(edit.WasInvoked);
        vm.SelectedScanOrderOption = attempted;
        Assert.Equal(attempted.Value, vm.SelectedScanOrder);
    }

    [AvaloniaFact]
    public void InitializedOptionsAndFirstChannelEditKeepTheCascadeNormalizationAndPitchTrace()
    {
        using var scope = new SettingsDraftTestScope();
        var vm = scope.Owner;
        Assert.Equal("L->R, T->B|R->L, T->B|L->R, B->T|R->L, B->T", string.Join('|', vm.ScanOrderOptions.Select(o => o.Display)));
        Assert.Equal("Use panel AA|Use DXF bounds", string.Join('|', vm.GridAlignmentOptions.Select(o => o.Display)));
        Assert.Equal("Generated grid|DXF layer pads", string.Join('|', vm.RegularSourceModeOptions.Select(o => o.Display)));
        Assert.Equal(vm.ScanOrderOptions[0], vm.SelectedScanOrderOption);
        Assert.Equal(vm.GridAlignmentOptions[1], vm.SelectedGridAlignmentOption);
        Assert.Equal(vm.RegularSourceModeOptions[0], vm.SelectedRegularSourceModeOption);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
        Assert.Equal(32m, Assert.Single(vm.CascadeIcSettings).XChannels);
        using var trace = new RootTrace<decimal>(vm, () => vm.XChannels, _pitchNames);

        vm.XChannels = 0.4m;

        trace.Expect(
            new("changed:CanUndo", 32m, true, false),
            new("changing:XChannels", 32m, true, false),
            new("changed:PitchSizeX", 0.4m, true, false),
            new("changed:PitchSizeXSummary", 0.4m, true, false),
            new("changed:XChannels", 0.4m, true, false),
            new("changing:CascadeIcSettings", 0.4m, true, false),
            new("changed:CascadeIcSettings", 0.4m, true, false),
            new("changing:XChannels", 0.4m, true, false),
            new("changed:PitchSizeX", 32m, true, false),
            new("changed:PitchSizeXSummary", 32m, true, false),
            new("changed:XChannels", 32m, true, false),
            new("changing:HasUnsavedChanges", 32m, true, false),
            new("changed:HasUnsavedChanges", 32m, true, true));
    }

    [AvaloniaTheory]
    [InlineData(nameof(FreeformHelperViewModel.ActiveAreaWidth), nameof(FreeformHelperViewModel.PitchSizeX), nameof(FreeformHelperViewModel.PitchSizeXSummary))]
    [InlineData(nameof(FreeformHelperViewModel.ActiveAreaHeight), nameof(FreeformHelperViewModel.PitchSizeY), nameof(FreeformHelperViewModel.PitchSizeYSummary))]
    public void ActiveAreaPublishesPitchBeforeItsOwnChanged(string name, string pitch, string summary)
    {
        using var scope = new SettingsDraftTestScope();
        var vm = scope.Owner;
        var original = (decimal)Read(vm, name);
        using var trace = new RootTrace<decimal>(vm, () => (decimal)Read(vm, name), _pitchNames);

        Write(vm, name, 120m);

        trace.Expect(
            new("changed:CanUndo", original, true, false),
            new("changing:" + name, original, true, false),
            new("changed:" + pitch, 120m, true, false),
            new("changed:" + summary, 120m, true, false),
            new("changed:" + name, 120m, true, false),
            new("changing:HasUnsavedChanges", 120m, true, false),
            new("changed:HasUnsavedChanges", 120m, true, true));
    }

    [AvaloniaFact]
    public async Task ProjectLoadPublishesOptionsAndScopesBeforeRebuildPitchAndDropsExistingUndo()
    {
        using var files = new ProjectLoadCharacterizationScope();
        var saved = files.CreateViewModel();
        saved.ActiveAreaWidth = 120m;
        saved.ActiveAreaHeight = 60m;
        saved.IsWidthRowLocal = false;
        saved.SelectedScanOrder = ScanOrder.RightToLeft_TopToBottom;
        saved.GridAlignmentMode = GridAlignmentMode.FromPanelAa;
        saved.RegularSourceMode = RegularSourceMode.FromDxfLayer;
        await saved.WaitForGridRebuildIdleAsync();
        Assert.True(await saved.SaveProjectAsync(), saved.StatusText);
        var vm = files.CreateViewModel();
        vm.ActiveAreaWidth = 110m;
        vm.ActiveAreaHeight = 55m;
        vm.UseLocalSizing = false;
        vm.PendingColumnWidth = 9m;
        vm.PendingRowHeight = 11m;
        await vm.WaitForGridRebuildIdleAsync();
        vm.HasUnsavedChanges = false;
        using var trace = new RootTrace<(decimal, decimal, bool, bool, bool)>(vm,
            () => (vm.ActiveAreaWidth, vm.ActiveAreaHeight, vm.UseLocalSizing, vm.IsWidthRowLocal, vm.IsHeightColumnLocal),
            _pitchNames.Concat(_optionNames).Concat(_scopeNames).ToArray());

        var result = await vm.LoadProjectFromPathAsync(files.PathFor("project.json"));

        Assert.True(result.IsLoaded, result.Message);
        Assert.Equal(ExpectedLoadTrace(), trace.Events);
        Assert.False(vm.CanUndo);
        Assert.False(vm.HasUnsavedChanges);
        Assert.Equal(0m, vm.PendingColumnWidth);
        Assert.Equal(0m, vm.PendingRowHeight);
        Assert.Equal((120m, 60m, false, false, true),
            (vm.ActiveAreaWidth, vm.ActiveAreaHeight, vm.UseLocalSizing, vm.IsWidthRowLocal, vm.IsHeightColumnLocal));
    }

    private static List<Observation<(decimal, decimal, bool, bool, bool)>> ExpectedLoadTrace()
    {
        var initial = (110m, 55m, false, false, false);
        return
        [
            // The load drops the undo history of the previous project before it applies the settings.
            new("changed:CanUndo", initial, false, false),
            new("changing:SelectedScanOrder", initial, false, false),
            new("changed:SelectedScanOrderOption", initial, false, false),
            new("changed:SelectedScanOrder", initial, false, false),
            new("changing:GridAlignmentMode", initial, false, false),
            new("changed:SelectedGridAlignmentOption", initial, false, false),
            new("changed:GridAlignmentMode", initial, false, false),
            new("changing:RegularSourceMode", initial, false, false),
            new("changed:SelectedRegularSourceModeOption", initial, false, false),
            new("changed:RegularSourceMode", initial, false, false),
            new("changed:IsPanelAlignment", initial, false, false),
            new("changed:IsDxfLayerRegularSource", initial, false, false),
            new("changing:ActiveAreaWidth", initial, false, false),
            new("changed:ActiveAreaWidth", (120m, 55m, false, false, false), false, false),
            new("changing:ActiveAreaHeight", (120m, 55m, false, false, false), false, false),
            new("changed:ActiveAreaHeight", (120m, 60m, false, false, false), false, false),
            new("changing:IsHeightColumnLocal", (120m, 60m, false, false, false), false, false),
            new("changed:IsHeightColumnLocal", (120m, 60m, false, false, true), false, false),
            new("changing:CascadeIcSettings", (120m, 60m, false, false, true), false, false),
            new("changed:CascadeIcSettings", (120m, 60m, false, false, true), false, false),
            new("changed:PitchSizeX", (120m, 60m, false, false, true), false, false),
            new("changed:PitchSizeY", (120m, 60m, false, false, true), false, false),
            new("changed:PitchSizeXSummary", (120m, 60m, false, false, true), false, false),
            new("changed:PitchSizeYSummary", (120m, 60m, false, false, true), false, false),
        ];
    }

    private static object OptionFor(FreeformHelperViewModel vm, int index) => index switch
    {
        0 => vm.ScanOrderOptions[1],
        1 => vm.GridAlignmentOptions[0],
        2 => vm.RegularSourceModeOptions[1],
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    private static List<Observation<(object, object)>> ExpectedOptionTrace(
        int index, bool throughOption, (object, object) original, (object, object) next)
    {
        var setting = _options[index];
        var expected = new List<Observation<(object, object)>>();
        if (setting.Undo) expected.Add(new("changed:CanUndo", original, true, false));
        expected.Add(new("changing:" + setting.Name, original, setting.Undo, false));
        expected.Add(new("changed:" + (throughOption ? setting.Name : setting.Proxy), next, setting.Undo, false));
        if (throughOption && setting.Dependent is not null)
            expected.Add(new("changed:" + setting.Dependent, next, setting.Undo, false));
        expected.Add(new("changing:HasUnsavedChanges", next, setting.Undo, false));
        expected.Add(new("changed:HasUnsavedChanges", next, setting.Undo, true));
        expected.Add(new("changed:" + (throughOption ? setting.Proxy : setting.Name), next, setting.Undo, true));
        if (!throughOption && setting.Dependent is not null)
            expected.Add(new("changed:" + setting.Dependent, next, setting.Undo, true));
        return expected;
    }

    private static RootTrace<(bool, bool, bool)> ObserveScopes(FreeformHelperViewModel vm) =>
        new(vm, () => (vm.UseLocalSizing, vm.IsWidthRowLocal, vm.IsHeightColumnLocal), _scopeNames);

    private sealed record Observation<T>(string Event, T State, bool Undo, bool Dirty);

    // Capture every event in the affected property family, including nested events and duplicates.
    // The edits and the trace run on the headless UI thread. A grid rebuild that an edit starts cannot
    // continue before the test body yields. On a plain test thread it continued on another thread and
    // its pitch events reached the trace at random.
    private sealed class RootTrace<T> : IDisposable
    {
        private readonly FreeformHelperViewModel _vm;
        private readonly Func<T> _capture;
        private readonly string[] _names;

        internal RootTrace(FreeformHelperViewModel vm, Func<T> capture, string[] names)
        {
            _vm = vm;
            _capture = capture;
            _names = names;
            vm.PropertyChanging += OnChanging;
            vm.PropertyChanged += OnChanged;
        }

        internal List<Observation<T>> Events { get; } = [];

        // The CI log prints only the first message line, so it names the first difference and no values.
        internal void Expect(params Observation<T>[] expected)
        {
            for (var index = 0; index < Math.Max(expected.Length, Events.Count); index++)
            {
                var wanted = index < expected.Length ? expected[index] : null;
                var actual = index < Events.Count ? Events[index] : null;
                if (!Equals(wanted, actual))
                {
                    var note = wanted?.Event == actual?.Event ? " (same event, different values)" : string.Empty;
                    Assert.Fail($"event {index + 1}: expected {wanted?.Event ?? "none"}, actual {actual?.Event ?? "none"}{note}");
                }
            }
        }

        private void OnChanging(object? sender, PropertyChangingEventArgs args) => Capture(sender, "changing:", args.PropertyName);
        private void OnChanged(object? sender, PropertyChangedEventArgs args) => Capture(sender, "changed:", args.PropertyName);

        private void Capture(object? sender, string phase, string? name)
        {
            Assert.Same(_vm, sender);
            if (name is nameof(_vm.CanUndo) or nameof(_vm.HasUnsavedChanges) || _names.Contains(name))
            {
                Events.Add(new(phase + name, _capture(), _vm.CanUndo, _vm.HasUnsavedChanges));
            }
        }

        public void Dispose()
        {
            _vm.PropertyChanging -= OnChanging;
            _vm.PropertyChanged -= OnChanged;
        }
    }
}
