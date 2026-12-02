// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.Tests.TestInfrastructure;

internal static class SimulationWorkspaceTestData
{
    private const int NullDiffValue = 65535;
    private static readonly int[] _sampleDiffIndices = [10, 11];
    private static readonly int[] _duplicateDiffIndices = [10, 10];

    public static SimulationWorkspaceUseCase CreateUseCase() => new(new NotchApplySimulationReviewUseCase());

    public static SimulationWorkspaceViewModel CreateViewModel(SimulationWorkspaceSession session) =>
        new(CreateUseCase(), session);

    public static SimulationWorkspaceSession CreateSession(
        RegularGrid grid, NotchTable? table = null, int sourceRevision = 1)
    {
        return new SimulationWorkspaceSession(
            grid, table ?? new NotchTable([]), NullDiffValue, sourceRevision,
            ActiveRegularPadIds: grid.Pads.Select(static pad => pad.RegularPadId).ToHashSet());
    }

    public static NotchTable CreateSampleTable()
    {
        return new NotchTable(new[]
        {
            new NotchTableRow(0, 10, 0, 313,
                new NotchV22Node(10, 94, 11, 44, NullDiffValue, 0, 0), "sample"),
        });
    }

    public static NotchTable CreateHalfGainTable()
    {
        return new NotchTable(new[]
        {
            new NotchTableRow(0, 10, 0, 313,
                new NotchV22Node(10, 50, NullDiffValue, 0, NullDiffValue, 0, 0), "half gain"),
        });
    }

    public static SimulationWorkspaceSession CreateSampleSession()
    {
        return CreateCopperSession(CreateSampleGrid(), CreateSampleTable(), cadIcIndexSelector: static col => col);
    }

    public static SimulationWorkspaceSession CreateSampleSessionWithoutCopper()
    {
        return CreateSession(CreateSampleGrid(), CreateSampleTable()) with
        {
            CadPadsForCopperProjection = Array.Empty<CadPad>(),
            CadOutputFwDiffIndexByCadId = new Dictionary<int, int>(),
            CadIcIndexByCadId = new Dictionary<int, int>(),
        };
    }

    public static SimulationWorkspaceSession CreateCopperSession(
        RegularGrid grid, NotchTable table, int sourceRevision = 1, Func<int, int>? cadIcIndexSelector = null)
    {
        var columns = Enumerable.Range(0, grid.Cols).ToArray();
        return CreateSession(grid, table, sourceRevision) with
        {
            CadPadsForCopperProjection = columns.Select(static col =>
                TestGeometryFactory.CreateCadPad(100 + col, "SENSOR", col, 0d, col + 1d, 1d)).ToArray(),
            CadOutputFwDiffIndexByCadId = columns.ToDictionary(static col => 100 + col, static col => 10 + col),
            CadIcIndexByCadId = columns.ToDictionary(static col => 100 + col, col => cadIcIndexSelector?.Invoke(col) ?? 0),
        };
    }

    public static SimulationWorkspaceViewModel CreateEmptyWorkspace(IReadOnlyList<int> diffIndices)
    {
        return CreateViewModel(CreateSession(TestGeometryFactory.CreateLinearRegularGrid(diffIndices)));
    }

    public static SimulationWorkspaceSession CreateDuplicateDiffSession(int combinePercent, string comment)
    {
        var grid = TestGeometryFactory.CreateLinearRegularGrid(_duplicateDiffIndices);
        var table = new NotchTable(new[]
        {
            new NotchTableRow(0, 10, 0, 313,
                new NotchV22Node(10, combinePercent, NullDiffValue, 0, NullDiffValue, 0, 0), comment),
        });
        return CreateSession(grid, table);
    }

    private static RegularGrid CreateSampleGrid() =>
        TestGeometryFactory.CreateLinearRegularGrid(_sampleDiffIndices, icIndexSelector: static col => col);

    public static string WriteSingleFrameCsv()
    {
        return TestFiles.WriteTempCsv(
            """
            LogVer:"1.0",Xch:"2",Ych:"1",
            timestamp(mm:ss:nnn):"09:14:165",Frame index:"0",Break point index:"0",DiffData:
            100,50
            """);
    }

    public static string WriteTwoFrameCsv()
    {
        return TestFiles.WriteTempCsv(
            """
            LogVer:"1.0",Xch:"2",Ych:"1",
            timestamp(mm:ss:nnn):"09:14:165",Frame index:"0",Break point index:"0",DiffData:
            100,50
            timestamp(mm:ss:nnn):"09:14:265",Frame index:"1",Break point index:"0",DiffData:
            200,80
            """);
    }

    public static string WriteIncompatibleFrameCsv()
    {
        return TestFiles.WriteTempCsv(
            """
            LogVer:"1.0",Xch:"3",Ych:"1",
            timestamp(mm:ss:nnn):"09:14:265",Frame index:"0",Break point index:"0",DiffData:
            7,7,7
            """);
    }
}
