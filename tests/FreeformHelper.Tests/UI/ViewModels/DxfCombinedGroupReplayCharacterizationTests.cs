// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using FreeformHelper.Application.CadEditing;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.CadEditing;
using FreeformHelper.UI.ViewModels;
using NLog;
using NLog.Config;
using NLog.Targets;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class DxfCombinedGroupReplayCharacterizationTests
{
    private static readonly int[] _idsOne = [1];
    private static readonly int[] _idsOneTwo = [1, 2];
    private static readonly int[] _idsEleven = [11];
    private static readonly int[] _idsTwelve = [12];
    private static readonly int[] _idsOneTwoTen = [1, 2, 10];
    private static readonly int[] _idsOneTwoTenEleven = [1, 2, 10, 11];
    private static readonly int[] _idsOneTwoTenElevenTwelve = [1, 2, 10, 11, 12];

    [AvaloniaFact]
    public void EqualGroupIdsKeepInputOrderAndOverwriteMembershipOnly()
    {
        using var files = new LoadingModeTestScope();
        var vm = CreateViewModel(files);
        var result = Replay(vm, Group(7, [2, 1, 2], Output(10)), Group(7, [1], Output(11)));

        Assert.Empty(result.SkippedGroups);
        Assert.Equal(_idsOneTwoTenEleven, vm.CadDocument.Cad!.Pads.Select(pad => pad.Id));
        Assert.Equal(_idsOne, vm.CadDocument.Combined.Groups[7].SourceCadIds);
        Assert.Equal(_idsEleven, vm.CadDocument.Combined.Groups[7].OutputCadIds);
        Assert.Equal(7, vm.CadDocument.Combined.GroupIdByOutputCadId[10]);
        Assert.Equal(7, vm.CadDocument.Combined.GroupIdBySourceCadId[2]);
        Assert.True(result.CombinedSourceCadIds.SetEquals([1, 2]));
    }

    [AvaloniaFact]
    public void SourceIdsAreSortedAndDeduplicatedAndMayBeReused()
    {
        using var files = new LoadingModeTestScope();
        var vm = CreateViewModel(files);
        Replay(vm, Group(8, [1], Output(11)), Group(7, [2, 1, 2], Output(10)));

        Assert.Equal(_idsOneTwo, vm.CadDocument.Combined.Groups[7].SourceCadIds);
        Assert.Equal(8, vm.CadDocument.Combined.GroupIdBySourceCadId[1]);
        Assert.Equal(7, vm.CadDocument.Combined.GroupIdBySourceCadId[2]);
    }

    [AvaloniaFact]
    public void MissingDependencyIsNotRetriedAfterItsProducer()
    {
        using var files = new LoadingModeTestScope();
        var vm = CreateViewModel(files);
        var dependent = Group(3, [10], Output(11));
        var result = Replay(vm, Group(9, [1], Output(10)), dependent);

        Assert.Same(dependent, Assert.Single(result.SkippedGroups));
        Assert.Equal(_idsOneTwoTen, vm.CadDocument.Cad!.Pads.Select(pad => pad.Id));
        Assert.Equal(10, vm.CadDocument.Combined.NextGroupId);
    }

    [AvaloniaFact]
    public void NonpositiveGroupIdsAllocateBeforeExplicitIdsAndMayCollide()
    {
        using var files = new LoadingModeTestScope();
        var vm = CreateViewModel(files);
        Replay(vm, Group(1, [2], Output(12)), Group(0, [1], Output(11)), Group(-3, [1], Output(10)));

        Assert.Equal(_idsOneTwoTenElevenTwelve, vm.CadDocument.Cad!.Pads.Select(pad => pad.Id));
        Assert.Equal(_idsTwelve, vm.CadDocument.Combined.Groups[1].OutputCadIds);
        Assert.Equal(_idsEleven, vm.CadDocument.Combined.Groups[2].OutputCadIds);
        Assert.Equal(3, vm.CadDocument.Combined.NextGroupId);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectedOutputsReleaseIdsButKeepAllocatorAdvance(bool invalidGeometry)
    {
        using var files = new LoadingModeTestScope();
        var vm = CreateViewModel(files);
        var first = Output(CombinedCadState.FirstPadId + 40);
        var failed = invalidGeometry ? new ProjectCadPadSnapshot { Id = first.Id + 1 } : Output(first.Id);
        var rejected = Group(23, [1], first, failed);
        var result = Replay(vm, rejected, Group(24, [1], Output(first.Id)));

        Assert.Same(rejected, Assert.Single(result.SkippedGroups));
        Assert.Equal(first.Id + 1, vm.CadDocument.Combined.NextPadId);
        Assert.Equal(24, vm.CadDocument.Combined.GroupIdByOutputCadId[first.Id]);
        Assert.Equal(3, vm.CadDocument.Cad!.Pads.Count);
    }

    [AvaloniaTheory]
    [InlineData("empty", null)]
    [InlineData("missing", "DXF edit replay skipped merged group 7: source pad missing in baseline.")]
    [InlineData("invalid", "DXF edit replay skipped merged group 7: output pad snapshot invalid.")]
    [InlineData("conflict", "DXF edit replay skipped merged group 7: output pad id 1 conflicts.")]
    public void RejectionLogsKeepTheirTextAndValidationPriority(string damage, string? expected)
    {
        using var files = new LoadingModeTestScope();
        var vm = CreateViewModel(files);
        var output = damage == "conflict" ? Output(1) : new ProjectCadPadSnapshot { Id = 1 };
        var sources = damage switch { "empty" => Array.Empty<int>(), "missing" => [99], _ => [1] };
        var group = Group(7, sources, output);
        var previous = LogManager.Configuration;
        using var target = new MemoryTarget { Layout = "${message}" };
        var configuration = new LoggingConfiguration();
        configuration.AddRule(LogLevel.Warn, LogLevel.Warn, target, "FreeformHelper.UI.Services.CadEditing.CadEditReplay");
        LogManager.Configuration = configuration;
        try
        {
            var result = Replay(vm, group);

            Assert.Same(group, Assert.Single(result.SkippedGroups));
            if (expected is null) Assert.Empty(target.Logs);
            else Assert.Equal(expected, Assert.Single(target.Logs));
            var warnings = new List<string>();
            result.ReportWarnings(warnings.Add, _ => { });
            Assert.Equal("Warning: Merged DXF groups could not be restored: 7. They stay in the project file.", Assert.Single(warnings));
        }
        finally
        {
            LogManager.Configuration = previous;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullOutputIsOnlyReadAfterMembershipValidationAndOtherExceptionsEscape(bool missingSource)
    {
        using var files = new LoadingModeTestScope();
        var vm = CreateViewModel(files);
        var group = Group(7, [missingSource ? 99 : 1], [null!]);
        if (missingSource)
        {
            Assert.Same(group, Assert.Single(Replay(vm, group).SkippedGroups));
        }
        else
        {
            Assert.Throws<NullReferenceException>(() => Replay(vm, group));
            Assert.Empty(vm.CadDocument.Combined.Groups);
            Assert.Equal(2, vm.CadDocument.Cad!.Pads.Count);
        }
    }

    [AvaloniaFact]
    public void OutputConflictWithEarlierGroupKeepsTheEarlierGroup()
    {
        using var files = new LoadingModeTestScope();
        var vm = CreateViewModel(files);
        var rejected = Group(8, [2], Output(10));
        var result = Replay(vm, rejected, Group(7, [1], Output(10)));

        Assert.Same(rejected, Assert.Single(result.SkippedGroups));
        Assert.Equal(7, vm.CadDocument.Combined.GroupIdByOutputCadId[10]);
        Assert.DoesNotContain(2, result.CombinedSourceCadIds);
    }

    private static FreeformHelperViewModel CreateViewModel(LoadingModeTestScope files)
    {
        var vm = files.CreateViewModel();
        vm.CadDocument.Cad = new CadPadSet([Output(1).ToCadPad(), Output(2).ToCadPad()]);
        return vm;
    }

    private static FreeformHelper.UI.UseCases.ProjectLoad.DxfCombinedGroupReplayResult Replay(
        FreeformHelperViewModel vm, params ProjectDxfCombinedCadGroup[] groups) =>
        vm.ApplyCapturedDxfEditProjectState(new PersistedDxfEditProjectState([], [], [], [], [.. groups]))!;

    private static ProjectDxfCombinedCadGroup Group(int id, int[] sources, params ProjectCadPadSnapshot[] outputs) =>
        new() { GroupId = id, SourceCadIds = [.. sources], OutputPads = [.. outputs] };

    private static ProjectCadPadSnapshot Output(int id) => new()
    {
        Id = id,
        Name = "saved",
        Layer = "signal",
        Vertices = [new Point2(0, 0), new Point2(2, 0), new Point2(0, 2)],
    };
}
