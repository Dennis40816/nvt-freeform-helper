// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.CadEditing;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.CadEditing;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class DxfEditStateCaptureTests
{
    private static readonly int[] _expectedSortedSourceCadIds = [1, 2, 5];
    private static readonly int[] _expectedOrderedGroupIds = [2, 7];
    private static readonly int[] _expectedUnrestoredSourceCadIds = [5, 2, 5];
    private static readonly int[] _expectedGroupIdsAfterCollisions = [2, 7, 6, 8, 9, 10];
    private static readonly int[] _expectedGroupIdsWithZeroIds = [0, 0, 1, 2];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LayerOverridesWithMissingCadOrBaselineAreEmpty(bool hasCad)
    {
        var pads = new CadPadSet([CreatePad(1)]);

        Dictionary<int, string> overrides = Capture(hasCad ? pads : null, hasCad ? null : pads).DxfCadLayerOverrides;

        Assert.Empty(overrides);
    }

    [Theory]
    [InlineData("Original")]
    [InlineData("original")]
    public void LayerOverridesIgnoreUnchangedAndCaseOnlyChangedLayers(string currentLayer)
    {
        var cad = new CadPadSet([CreatePad(1, currentLayer)]);
        var baseline = new CadPadSet([CreatePad(1)]);

        Dictionary<int, string> overrides = Capture(cad, baseline).DxfCadLayerOverrides;

        Assert.Empty(overrides);
    }

    [Fact]
    public void LayerOverridesCaptureCurrentLayerForChangedPad()
    {
        var cad = new CadPadSet([CreatePad(1, "Changed")]);
        var baseline = new CadPadSet([CreatePad(1)]);

        Dictionary<int, string> overrides = Capture(cad, baseline).DxfCadLayerOverrides;

        var changed = Assert.Single(overrides);
        Assert.Equal(1, changed.Key);
        Assert.Equal("Changed", changed.Value);
    }

    [Fact]
    public void LayerOverridesIgnorePadsAbsentFromBaseline()
    {
        var cad = new CadPadSet([CreatePad(2, "Changed")]);
        var baseline = new CadPadSet([CreatePad(1)]);

        Dictionary<int, string> overrides = Capture(cad, baseline).DxfCadLayerOverrides;

        Assert.Empty(overrides);
    }

    [Fact]
    public void LayerOverridesUseFirstBaselinePadWithDuplicateId()
    {
        var cad = new CadPadSet([CreatePad(1, "Changed")]);
        var baseline = new CadPadSet([CreatePad(1), CreatePad(1, "Changed")]);

        Dictionary<int, string> overrides = Capture(cad, baseline).DxfCadLayerOverrides;

        var changed = Assert.Single(overrides);
        Assert.Equal(1, changed.Key);
        Assert.Equal("Changed", changed.Value);
    }

    [Fact]
    public void CombinedGroupsWithoutCadOrUnrestoredGroupsAreEmpty()
    {
        var combined = new CombinedCadState();
        combined.Groups[7] = new CombinedCadGroupState([1], [10]);

        var groups = DxfEditStateCapture.CapturePersistedCombinedCadGroups(null, combined, []);

        Assert.Empty(groups);
    }

    [Fact]
    public void CombinedGroupsCaptureSortedDistinctSourcesAndPresentOutputSnapshotsInOutputOrder()
    {
        var cad = new CadPadSet([CreatePad(10), CreatePad(12, "Combined")]);
        var combined = new CombinedCadState();
        combined.Groups[7] = new CombinedCadGroupState([5, 2, 5, 1], [12, 99, 10]);

        var groups = DxfEditStateCapture.CapturePersistedCombinedCadGroups(cad, combined, []);

        var group = Assert.Single(groups);
        Assert.Equal(7, group.GroupId);
        Assert.Equal(_expectedSortedSourceCadIds, group.SourceCadIds);
        Assert.Collection(group.OutputPads,
            pad => AssertSnapshot(pad, 12, "Pad 12", "Combined"),
            pad => AssertSnapshot(pad, 10, "Pad 10", "Original"));
    }

    [Fact]
    public void CombinedGroupsAreOrderedByGroupId()
    {
        var cad = new CadPadSet([CreatePad(10), CreatePad(12)]);
        var combined = new CombinedCadState();
        combined.Groups[7] = new CombinedCadGroupState([1], [10]);
        combined.Groups[2] = new CombinedCadGroupState([3], [12]);

        var groups = DxfEditStateCapture.CapturePersistedCombinedCadGroups(cad, combined, []);

        Assert.Equal(_expectedOrderedGroupIds, groups.Select(static group => group.GroupId));
    }

    [Fact]
    public void CombinedGroupsWithoutSourcesAreSkipped()
    {
        var cad = new CadPadSet([CreatePad(10)]);
        var combined = new CombinedCadState();
        combined.Groups[7] = new CombinedCadGroupState([], [10]);

        var groups = DxfEditStateCapture.CapturePersistedCombinedCadGroups(cad, combined, []);

        Assert.Empty(groups);
    }

    [Fact]
    public void CombinedGroupsWithAllOutputPadsMissingAreSkipped()
    {
        var cad = new CadPadSet([CreatePad(10)]);
        var combined = new CombinedCadState();
        combined.Groups[7] = new CombinedCadGroupState([1], [98, 99]);

        var groups = DxfEditStateCapture.CapturePersistedCombinedCadGroups(cad, combined, []);

        Assert.Empty(groups);
    }

    [Fact]
    public void UnrestoredGroupWithFreeIdKeepsIdAndContentsWithoutCad()
    {
        var kept = CreateUnrestoredGroup(6);

        var groups = DxfEditStateCapture.CapturePersistedCombinedCadGroups(null, new CombinedCadState(), [kept]);

        var group = Assert.Single(groups);
        Assert.Equal(6, group.GroupId);
        Assert.Equal(_expectedUnrestoredSourceCadIds, group.SourceCadIds);
        AssertSnapshot(Assert.Single(group.OutputPads), 20, "Kept output", "Saved");
    }

    [Fact]
    public void UnrestoredGroupsWithReusedIdsContinueAfterMaximumUsedId()
    {
        var cad = new CadPadSet([CreatePad(10), CreatePad(12)]);
        var combined = new CombinedCadState();
        combined.Groups[7] = new CombinedCadGroupState([1], [10]);
        combined.Groups[2] = new CombinedCadGroupState([3], [12]);
        ProjectDxfCombinedCadGroup[] unrestored =
        [
            CreateUnrestoredGroup(6), CreateUnrestoredGroup(2),
            CreateUnrestoredGroup(7), CreateUnrestoredGroup(8),
        ];

        var groups = DxfEditStateCapture.CapturePersistedCombinedCadGroups(cad, combined, unrestored);

        Assert.Equal(_expectedGroupIdsAfterCollisions, groups.Select(static group => group.GroupId));
        foreach (var group in groups.Skip(2))
        {
            Assert.Equal(_expectedUnrestoredSourceCadIds, group.SourceCadIds);
            AssertSnapshot(Assert.Single(group.OutputPads), 20, "Kept output", "Saved");
        }
    }

    [Fact]
    public void UnrestoredGroupsWithZeroIdKeepZeroAndDoNotReserveAnId()
    {
        ProjectDxfCombinedCadGroup[] unrestored =
        [
            CreateUnrestoredGroup(0), CreateUnrestoredGroup(0),
            CreateUnrestoredGroup(1), CreateUnrestoredGroup(1),
        ];

        var groups = DxfEditStateCapture.CapturePersistedCombinedCadGroups(null, new CombinedCadState(), unrestored);

        Assert.Equal(_expectedGroupIdsWithZeroIds, groups.Select(static group => group.GroupId));
        foreach (var group in groups)
        {
            Assert.Equal(_expectedUnrestoredSourceCadIds, group.SourceCadIds);
            AssertSnapshot(Assert.Single(group.OutputPads), 20, "Kept output", "Saved");
        }
    }

    [Fact]
    public void RelayeredCountIgnoresCaseOnlyChangesAndPadsAbsentFromBaseline()
    {
        var baseline = new CadPadSet([CreatePad(1), CreatePad(2), CreatePad(3)]);
        var cad = new CadPadSet([CreatePad(1, "original"), CreatePad(2, "Moved"), CreatePad(4, "Moved")]);

        Assert.Equal(1, DxfEditStateCapture.CountRelayeredPads(cad, baseline));
    }

    [Fact]
    public void RelayeredCountMatchesCapturedLayerOverrides()
    {
        var baseline = new CadPadSet([CreatePad(1), CreatePad(2), CreatePad(3)]);
        var cad = new CadPadSet([CreatePad(1, "A"), CreatePad(2), CreatePad(3, "B")]);

        Assert.Equal(
            Capture(cad, baseline).DxfCadLayerOverrides.Count,
            DxfEditStateCapture.CountRelayeredPads(cad, baseline));
    }

    [Fact]
    public void RotatedCountCountsOnlyPadsWithChangedPolygonThatExistInBaseline()
    {
        var baseline = new CadPadSet([CreatePad(1), CreatePad(2), CreatePad(3)]);
        var cad = new CadPadSet([CreatePad(1), CreateRotatedPad(2), CreateRotatedPad(4)]);

        Assert.Equal(1, DxfEditStateCapture.CountRotatedPads(cad, baseline));
    }

    [Fact]
    public void RotatedCountMatchesCapturedGeometryOverrides()
    {
        var baseline = new CadPadSet([CreatePad(1), CreatePad(2)]);
        var cad = new CadPadSet([CreateRotatedPad(1), CreateRotatedPad(2)]);

        Assert.Equal(
            Capture(cad, baseline).DxfCadGeometryOverrides.Count,
            DxfEditStateCapture.CountRotatedPads(cad, baseline));
    }

    /// <summary>Saving a pad edited in both ways reads the captured baseline once.</summary>
    [Fact]
    public void CapturedEditsUseOneBaselinePassForBothOverrides()
    {
        var baseline = new CountingPads([CreatePad(1)]);
        var edited = new CadPad(1, "Pad 1", "Moved", CreateRotatedPad(1).Polygon);
        var document = new CadDocumentSession { Cad = new CadPadSet([edited]) };
        document.Edit.BaselineCad = new CadPadSet(baseline);
        int initialPasses = baseline.Passes;
        var file = new ProjectFile();

        Action? compare = DxfEditStateCapture.Capture(document, file);
        document.Cad = null;
        document.Edit.BaselineCad = null;
        Assert.Equal(initialPasses, baseline.Passes);
        Assert.NotNull(compare);
        compare();

        Assert.Equal(initialPasses + 1, baseline.Passes);
        Assert.Equal("Moved", file.DxfCadLayerOverrides[1]);
        Assert.Equal(edited.Polygon.Vertices, file.DxfCadGeometryOverrides[1].Vertices);
    }

    private static ProjectFile Capture(CadPadSet? cad, CadPadSet? baseline)
    {
        var document = new CadDocumentSession { Cad = cad };
        document.Edit.BaselineCad = baseline;
        var file = new ProjectFile();
        DxfEditStateCapture.Capture(document, file)?.Invoke();
        return file;
    }

    internal sealed class CountingPads(IReadOnlyList<CadPad> pads) : IReadOnlyList<CadPad>
    {
        internal int Passes { get; private set; }
        internal int LastThreadId { get; private set; }
        public int Count => pads.Count;
        public CadPad this[int index] => pads[index];

        public IEnumerator<CadPad> GetEnumerator()
        {
            Passes++;
            LastThreadId = Environment.CurrentManagedThreadId;
            return pads.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    private static CadPad CreateRotatedPad(int id)
        => new(id, $"Pad {id}", "Original", TestGeometryFactory.CreateRect(0, 0, 1, 2));

    private static CadPad CreatePad(int id, string layer = "Original")
        => new(id, $"Pad {id}", layer, TestGeometryFactory.CreateRect(0, 0, 2, 1));

    private static ProjectDxfCombinedCadGroup CreateUnrestoredGroup(int groupId) => new()
    {
        GroupId = groupId,
        SourceCadIds = [5, 2, 5],
        OutputPads =
        [
            new ProjectCadPadSnapshot
            {
                Id = 20,
                Name = "Kept output",
                Layer = "Saved",
                Vertices = [new Point2(0, 0), new Point2(2, 0), new Point2(2, 1), new Point2(0, 1)],
            },
        ],
    };

    private static void AssertSnapshot(ProjectCadPadSnapshot actual, int expectedId, string expectedName, string expectedLayer)
    {
        Assert.Equal(expectedId, actual.Id);
        Assert.Equal(expectedName, actual.Name);
        Assert.Equal(expectedLayer, actual.Layer);
        Assert.Equal(new[] { new Point2(0, 0), new Point2(2, 0), new Point2(2, 1), new Point2(0, 1) }, actual.Vertices);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GeometryOverridesWithMissingCadOrBaselineAreEmpty(bool hasCad)
    {
        var pads = new CadPadSet([CreatePad(1)]);

        Dictionary<int, ProjectCadGeometrySnapshot> overrides = Capture(hasCad ? pads : null, hasCad ? null : pads).DxfCadGeometryOverrides;

        Assert.Empty(overrides);
    }

    [Fact]
    public void GeometryOverridesIgnoreUnchangedPad()
    {
        var cad = new CadPadSet([CreatePad(1)]);
        var baseline = new CadPadSet([CreatePad(1)]);

        Dictionary<int, ProjectCadGeometrySnapshot> overrides = Capture(cad, baseline).DxfCadGeometryOverrides;

        Assert.Empty(overrides);
    }

    [Fact]
    public void GeometryOverridesCaptureCurrentVerticesForRotatedPad()
    {
        var rotated = new CadPad(1, "Pad 1", "Original", new Polygon2(
        [
            new Point2(1.5, -0.5), new Point2(1.5, 1.5), new Point2(0.5, 1.5), new Point2(0.5, -0.5),
        ]));
        var cad = new CadPadSet([rotated]);
        var baseline = new CadPadSet([CreatePad(1)]);

        Dictionary<int, ProjectCadGeometrySnapshot> overrides = Capture(cad, baseline).DxfCadGeometryOverrides;

        var changed = Assert.Single(overrides);
        Assert.Equal(1, changed.Key);
        Assert.Collection(changed.Value.Vertices,
            static vertex => Assert.Equal(new Point2(1.5, -0.5), vertex),
            static vertex => Assert.Equal(new Point2(1.5, 1.5), vertex),
            static vertex => Assert.Equal(new Point2(0.5, 1.5), vertex),
            static vertex => Assert.Equal(new Point2(0.5, -0.5), vertex));
    }

    [Fact]
    public void GeometryOverridesIgnorePadsAbsentFromBaseline()
    {
        var cad = new CadPadSet([CreatePad(2)]);
        var baseline = new CadPadSet([CreatePad(1)]);

        Dictionary<int, ProjectCadGeometrySnapshot> overrides = Capture(cad, baseline).DxfCadGeometryOverrides;

        Assert.Empty(overrides);
    }
}
