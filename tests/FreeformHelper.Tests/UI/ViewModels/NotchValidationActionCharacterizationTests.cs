// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Export;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;
using static FreeformHelper.Tests.FreeformHelperViewModelTests;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchValidationActionCharacterizationTests
{
    [AvaloniaFact]
    public async Task UseSelected_MultipleRegulars_UsesPadOrderAndPreservesTableAndUndo()
    {
        await WithGeneratedAsync(vm =>
        {
            vm.RegularPads.Move(1, 0);
            var first = vm.RegularPads[0];
            var second = vm.RegularPads[1];
            vm.ApplyCanvasSelection([], [second.RegularPadId, first.RegularPadId]);
            vm.NotchValidationRegularPadId = int.MaxValue;
            var table = Assert.IsType<NotchTable>(vm.NotchCacheForTests.LastGeneratedTable);
            var values = table.Rows.Select(row => row.Values.ToArray()).ToArray();
            vm.ShowCad = !vm.ShowCad;
            var showCad = vm.ShowCad;
            Assert.True(vm.CanUndo);

            vm.UseSelectedRegularForNotchValidationCommand.Execute(null);

            Assert.Equal((decimal)first.RegularPadId, vm.NotchValidationRegularPadId);
            Assert.NotEmpty(vm.NotchValidationDirectItems);
            Assert.All(vm.NotchValidationDirectItems, row => Assert.Equal(first.RegularPadId, row.SourceRegularPadId));
            vm.AnalyzeNotchValidationCommand.Execute(null);
            vm.FocusNotchValidationItemCommand.Execute(vm.NotchValidationItems[0]);
            vm.ClearNotchValidationCommand.Execute(null);
            Assert.Same(table, vm.NotchCacheForTests.LastGeneratedTable);
            Assert.Equal(values.Length, table.Rows.Count);
            for (var index = 0; index < values.Length; index++)
                Assert.Equal(values[index], table.Rows[index].Values);
            Assert.True(vm.CanUndo);
            vm.UndoCommand.Execute(null);
            Assert.Equal(!showCad, vm.ShowCad);
            Assert.False(vm.CanUndo);
        });
    }

    [AvaloniaFact]
    public async Task Analyze_Success_PublishesGroupsThenChangedCountsThenSummaryAndStatus()
    {
        await WithGeneratedAsync(vm =>
        {
            SeedDisplay(vm);
            vm.NotchValidationOutgoingItems.Add(CreateItem());
            SeedDistinctValidationGroups(vm);
            vm.NotchValidationRegularPadId = vm.RegularPads[0].RegularPadId;
            vm.StatusText = "Previous status";
            var events = Observe(vm);

            vm.AnalyzeNotchValidationCommand.Execute(null);

            Assert.Equal((2, 3, 1), (vm.NotchValidationDirectCount, vm.NotchValidationIncomingCount,
                vm.NotchValidationOutgoingCount));
            AssertAnalyzedRows(vm);
            Assert.Equal(CollectionEvents().Concat(CountEvents()).Concat(
                ["changing:NotchValidationSummaryText", "NotchValidationSummaryText", "ValidationTraceHint",
                    "changing:StatusText", "StatusText"]), events);
            events.Clear();
            vm.AnalyzeNotchValidationCommand.Execute(null);
            Assert.Equal(CollectionEvents(), events);
        });
    }

    [AvaloniaTheory]
    [InlineData(0.5, 0)]
    [InlineData(1.5, 2)]
    [InlineData(2.5, 2)]
    public async Task Analyze_HalfInteger_UsesRoundToEven(double value, int expectedId)
    {
        await WithGeneratedAsync(vm =>
        {
            vm.NotchValidationRegularPadId = (decimal)value;
            var success = vm.TryGetNotchValidationReportForRegularPad(expectedId, out var report, out _,
                out _, out var failure);

            vm.AnalyzeNotchValidationCommand.Execute(null);

            if (success)
                Assert.StartsWith($"REG {report.RegularPadId} |", vm.NotchValidationSummaryText, StringComparison.Ordinal);
            else
                Assert.Equal(failure, vm.NotchValidationSummaryText);
            Assert.False(vm.CanUndo);
            Assert.False(vm.HasUnsavedChanges);
        });
    }

    [AvaloniaFact]
    public async Task Analyze_InvalidSettingsBeforeReadiness_ThrowsWithoutClearingOrPublishing()
    {
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        await vm.WaitForGridRebuildIdleAsync();
        SeedDisplay(vm);
        vm.StatusText = "Previous status";
        FreeformHelperViewModelPrivateAccess.ProjectFile(vm).Settings.Notch.NullValue = ushort.MaxValue + 1;
        var items = vm.NotchValidationItems;
        var events = Observe(vm);

        var error = Assert.Throws<InvalidOperationException>(() => vm.AnalyzeNotchValidationCommand.Execute(null));

        Assert.Equal("NullValue must be in [0,65535].", error.Message);
        Assert.Same(items, vm.NotchValidationItems);
        Assert.Equal("Previous summary", vm.NotchValidationSummaryText);
        Assert.Equal("Previous status", vm.StatusText);
        Assert.Empty(events);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClearOrFailure_RootEventsKeepLayoutInterleavingAndPublicationOrder(bool fail)
    {
        using var files = new LoadingModeTestScope();
        var vm = files.CreateViewModel();
        await vm.WaitForGridRebuildIdleAsync();
        SeedDisplay(vm);
        vm.StatusText = "Previous status";
        vm.HasUnsavedChanges = false;
        var events = Observe(vm);

        if (fail) vm.AnalyzeNotchValidationCommand.Execute(null);
        else vm.ClearNotchValidationCommand.Execute(null);

        var summary = new[] { "changing:NotchValidationSummaryText", "NotchValidationSummaryText", "ValidationTraceHint" };
        var groups = CollectionEvents().Concat(CountEvents());
        var expected = fail
            ? groups.Concat(summary).Concat(["changing:StatusText", "StatusText"])
            : summary.Concat(groups);
        Assert.Equal(expected, events);
        Assert.Empty(vm.NotchValidationItems);
        Assert.Equal(0, vm.NotchValidationDirectCount);
        Assert.Equal(0, vm.NotchValidationIncomingCount);
        Assert.Equal(0, vm.NotchValidationOutgoingCount);
        Assert.False(vm.HasUnsavedChanges);
        Assert.False(vm.CanUndo);
        if (!fail) Assert.Equal("Previous status", vm.StatusText);
    }

    [AvaloniaTheory]
    [InlineData("visible")]
    [InlineData("invisible")]
    [InlineData("absent")]
    public async Task Focus_UsesVisibleTargetsAndStatusWithoutChangingTableOrUndo(string target)
    {
        await WithGeneratedAsync(vm =>
        {
            var canvas = new SelectionLayerCanvasProbe();
            vm.CanvasHost = canvas;
            vm.ApplyCanvasSelection([], [vm.RegularPads[1].RegularPadId]);
            var previous = vm.SelectedRegularPadIndices.ToArray();
            var table = vm.NotchCacheForTests.LastGeneratedTable;
            var item = CreateItem() with
            {
                CadPadId = target == "visible" ? vm.CadPads[0].Id : target == "absent" ? -1 : int.MaxValue,
                SourceRegularPadId = target == "visible" ? vm.RegularPads[0].RegularPadId : -1,
                TargetRegularPadId = target == "visible" ? vm.RegularPads[1].RegularPadId : -1,
            };

            vm.FocusNotchValidationItemCommand.Execute(item);

            if (target == "visible")
            {
                Assert.Equal(item.CadPadId, Assert.Single(canvas.SelectedCadIds));
                Assert.Equal(new[] { item.SourceRegularPadId, item.TargetRegularPadId }, canvas.SelectedRegularIds);
                Assert.Equal(1, canvas.FocusWithMinZoomCount);
                Assert.Equal("Validation focus: DIRECT #1 (CAD=1, REG=2).", vm.StatusText);
            }
            else
            {
                Assert.Equal(previous, vm.SelectedRegularPadIndices);
                Assert.Equal(0, canvas.FocusWithMinZoomCount);
                Assert.Equal(target == "absent"
                    ? "Validation focus skipped: no target pad available."
                    : "Validation focus: target pads are not visible.", vm.StatusText);
            }
            Assert.Same(table, vm.NotchCacheForTests.LastGeneratedTable);
            Assert.False(vm.CanUndo);
            Assert.False(vm.HasUnsavedChanges);
        });
    }

    private static async Task WithGeneratedAsync(Action<FreeformHelperViewModel> action)
    {
        using var culture = TestCulture.UseEnUs();
        var path = CreateTempDxfFile(("signal", 0, 0, 15, 10), ("signal", 5, 0, 20, 10),
            ("signal", 0, 0, 14, 10));
        var output = TestFiles.NewTempFilePath("notch-validation-actions-", ".c");
        try
        {
            var vm = await CreateNotchExportCacheViewModelAsync(path);
            vm.NotchPreviewAutoPlayEnabled = false;
            await ExportNotchProfileAsync(vm, NotchExportProfile.Release, output);
            while (FreeformHelperViewModelPrivateAccess.UndoService(vm).TryPop(out _)) { }
            vm.HasUnsavedChanges = false;
            action(vm);
        }
        finally
        {
            File.Delete(path);
            File.Delete(output);
        }
    }

    private static List<string> Observe(FreeformHelperViewModel vm)
    {
        var events = new List<string>();
        vm.PropertyChanging += (sender, args) =>
        {
            Assert.Same(vm, sender);
            if (IsObserved(args.PropertyName)) events.Add("changing:" + args.PropertyName);
        };
        vm.PropertyChanged += (sender, args) =>
        {
            Assert.Same(vm, sender);
            if (IsObserved(args.PropertyName)) events.Add(args.PropertyName!);
        };
        return events;
    }

    private static bool IsObserved(string? name) => name is not null &&
        (name.Contains("NotchValidation", StringComparison.Ordinal) || name is "ValidationTraceHint" or "StatusText");

    private static string[] CollectionEvents() =>
    [
        "changing:NotchValidationItems", "HasNotchValidationItems", "ValidationTraceHint",
        "IsNotchValidationItemsEmpty", "NotchValidationItems",
        "changing:NotchValidationDirectItems", "HasNotchValidationDirectItems", "IsNotchValidationDirectEmpty",
        "NotchValidationDirectItems", "changing:NotchValidationIncomingItems", "HasNotchValidationIncomingItems",
        "IsNotchValidationIncomingEmpty", "NotchValidationIncomingItems", "changing:NotchValidationOutgoingItems",
        "HasNotchValidationOutgoingItems", "IsNotchValidationOutgoingEmpty", "NotchValidationOutgoingItems",
    ];

    private static string[] CountEvents() =>
        ["NotchValidationDirectCount", "NotchValidationIncomingCount", "NotchValidationOutgoingCount"];

    private static void SeedDistinctValidationGroups(FreeformHelperViewModel vm)
    {
        var first = vm.RegularPads[0];
        var second = vm.RegularPads[1];
        var nullDiff = FreeformHelperViewModelPrivateAccess.ProjectFile(vm).Settings.Notch.NullValue;
        var rows = new List<NotchTableRow>
        {
            new(NotchAlgorithmVersion.V22, first.IcIndex, first.DiffIndex, first.RegularPadId, 901,
                [first.DiffIndex, 120, second.DiffIndex, 25, nullDiff, 0, 0], "direct"),
            new(NotchAlgorithmVersion.V21, first.IcIndex, first.DiffIndex, first.RegularPadId, 902,
                [7, 8, 9], "legacy"),
        };
        foreach (var ratio in new[] { 30, 40, 50 })
            rows.Add(new NotchTableRow(NotchAlgorithmVersion.V22, second.IcIndex, second.DiffIndex,
                second.RegularPadId, 903, [second.DiffIndex, 100, first.DiffIndex, ratio, nullDiff, 0, 0],
                $"incoming-{ratio}"));
        vm.NotchCacheForTests.LastGeneratedTable = new NotchTable(rows);
    }

    private static void AssertAnalyzedRows(FreeformHelperViewModel vm)
    {
        var first = vm.RegularPads[0];
        var second = vm.RegularPads[1];
        var nullDiff = FreeformHelperViewModelPrivateAccess.ProjectFile(vm).Settings.Notch.NullValue;
        var direct = CreateItem() with
        {
            VersionText = "v2.2",
            SourceText = $"IC1/diff{first.DiffIndex}",
            TargetText = $"IC1/diff{first.DiffIndex}",
            RatioText = "-",
            AreaText = "-",
            ValuesText = $"{first.DiffIndex}, 120, {second.DiffIndex}, 25, {nullDiff}, 0, 0",
            CommentText = "direct",
            NoteText = $"REG {first.RegularPadId}, CAD 901",
            SourceRegularPadId = first.RegularPadId,
            TargetRegularPadId = first.RegularPadId,
            CadPadId = 901,
            SourceDiffIndex = first.DiffIndex,
            TargetDiffIndex = first.DiffIndex,
        };
        var legacy = direct with
        {
            RowText = "#2",
            VersionText = "v2.1",
            CadPadId = 902,
            ValuesText = "7, 8, 9",
            CommentText = "legacy",
            NoteText = $"REG {first.RegularPadId}, CAD 902",
        };
        Assert.Equal(new[] { direct, legacy }, vm.NotchValidationDirectItems);
        var incoming = new[] { (Row: 5, Ratio: 50), (Row: 4, Ratio: 40), (Row: 3, Ratio: 30) }
            .Select(input => direct with
            {
                KindText = "IN",
                RowText = $"#{input.Row}",
                SourceText = $"IC1/diff{second.DiffIndex}",
                RatioText = $"{input.Ratio}%",
                ValuesText = $"{second.DiffIndex}, 100, {first.DiffIndex}, {input.Ratio}, {nullDiff}, 0, 0",
                CommentText = $"incoming-{input.Ratio}",
                NoteText = $"REG {second.RegularPadId} -> diff {first.DiffIndex}",
                SourceRegularPadId = second.RegularPadId,
                SourceDiffIndex = second.DiffIndex,
                CadPadId = 903,
                IsDirect = false,
                IsIncoming = true,
            }).ToArray();
        Assert.Equal(incoming, vm.NotchValidationIncomingItems);
        var outgoing = direct with
        {
            KindText = "OUT",
            TargetText = $"IC1/diff{second.DiffIndex}",
            RatioText = "25%",
            NoteText = $"REG {first.RegularPadId} -> diff {second.DiffIndex}",
            TargetRegularPadId = second.RegularPadId,
            TargetDiffIndex = second.DiffIndex,
            IsDirect = false,
            IsOutgoing = true,
        };
        Assert.Equal(outgoing, Assert.Single(vm.NotchValidationOutgoingItems));
        Assert.Equal(vm.NotchValidationDirectItems.Concat(incoming).Append(outgoing), vm.NotchValidationItems);
    }

    private static void SeedDisplay(FreeformHelperViewModel vm)
    {
        vm.NotchValidationSummaryText = "Previous summary";
        vm.NotchValidationItems = [CreateItem()];
        vm.NotchValidationDirectItems = [CreateItem()];
        vm.NotchValidationIncomingItems = [CreateItem()];
        vm.NotchValidationOutgoingItems = [CreateItem()];
    }

    private static NotchValidationDisplayItem CreateItem() => new(
        KindText: "DIRECT",
        RowText: "#1",
        VersionText: "2.2",
        IcText: "IC 1",
        SourceText: "REG 1",
        TargetText: "REG 2",
        RatioText: "100%",
        AreaText: "1.0",
        ValuesText: "100,0,0",
        CommentText: string.Empty,
        NoteText: string.Empty,
        SourceRegularPadId: 1,
        TargetRegularPadId: 2,
        CadPadId: 1,
        IcIndex: 0,
        SourceDiffIndex: 10,
        TargetDiffIndex: 20,
        IsDirect: true,
        IsIncoming: false,
        IsOutgoing: false);
}
