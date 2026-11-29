// Copyright (c) 2026 Dennis Liu. All rights reserved.
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class DuplicateIdentityCharacterizationTests
{
    private static readonly int[] _padIds = [90, 0, 70, 30, 60, 80, 50, 40];
    private static readonly (int, int)[] _expectedKeys = [(0, 0), (1, 0)];
    private static readonly int[] _firstMembers = [0, 30, 40, 40];
    private static readonly int[] _secondMembers = [70, 90];
    private static readonly int[] _duplicateIds = [0, 30, 40, 70, 90];
    private static readonly string[] _titles = ["IC1 · diff 0", "IC2 · diff 0"];
    private static readonly (int, int)[] _diffOrderedKeys = [(0, 3), (0, 7)];

    [Fact]
    public void DuplicateIdentity_SplitsAndOrdersGroupsByDiffInsideOneIc()
    {
        int[] ids = [1, 2, 3, 4];
        var pads = ids.Select(id => TestGeometryFactory.CreateCadPad(id, "SIG", 0, 0, 1, 1)).ToArray();
        var diffs = new Dictionary<int, int> { [1] = 7, [2] = 7, [3] = 3, [4] = 3 };
        var ics = ids.ToDictionary(static id => id, static _ => 0);

        var groups = CadOutputFwDiffIndexDuplicateReviewService.BuildGroups(pads, diffs, ics);

        Assert.Equal(_diffOrderedKeys, groups.Select(group => (group.IcIndex, group.DiffIndex)));
        Assert.Equal(ids[2..], groups[0].Entries.Select(entry => entry.CadPadId));
        Assert.Equal(ids[..2], groups[1].Entries.Select(entry => entry.CadPadId));
    }

    [Fact]
    public void DuplicateIdentity_PreservesIcDiffGroupsAcrossAuditAndPanel()
    {
        var pads = _padIds
            .Select(id => TestGeometryFactory.CreateCadPad(id, "SIG", 0, 0, 1, 1)).ToArray();
        var diffs = new Dictionary<int, int>
        {
            [90] = 0,
            [0] = 0,
            [70] = 0,
            [30] = 0,
            [60] = 0,
            [80] = 0,
            [40] = 0,
        };
        var ics = new Dictionary<int, int>
        {
            [90] = 1,
            [0] = 0,
            [70] = 1,
            [30] = 0,
            [60] = 2,
            [50] = 0,
            [40] = 0,
        };
        // Repeated visible members count, while missing either map excludes a member.
        var visible = pads.Append(pads.Single(pad => pad.Id == 40)).ToArray();
        var links = new Dictionary<int, IReadOnlyList<PadMatchLink>>();
        var decisions = DxfRegularMaskAuditService.BuildAssignmentDecisions(
            visible, links, new Dictionary<int, RegularPad>(), ics, null, diffs);
        var groups = CadOutputFwDiffIndexDuplicateReviewService.BuildGroups(visible, diffs, ics);
        Assert.Equal(_expectedKeys, groups.Select(group => (group.IcIndex, group.DiffIndex)));
        Assert.Equal(_firstMembers, groups[0].Entries.Select(entry => entry.CadPadId));
        Assert.Equal(_secondMembers, groups[1].Entries.Select(entry => entry.CadPadId));
        Assert.Equal(_duplicateIds, decisions.Values
            .Where(row => row.ReasonCode == CadOutputFwDiffAssignmentReasonCode.DuplicateConflict)
            .Select(row => row.CadPadId).Order());
        var panel = DxfDuplicateGroupBuilder.Build(visible, new DxfDuplicateGroupInputs(
            diffs, decisions, ics, links, null), null);
        Assert.Equal(groups.Select(group => group.Entries.Select(entry => entry.CadPadId).ToArray()),
            panel.Groups.Select(group => group.CadPadIds.ToArray()));
        Assert.Equal(_titles, panel.Groups.Select(group => group.TitleText));
    }
}
