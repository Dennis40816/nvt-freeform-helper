// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using Avalonia.Threading;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public abstract class FreeformHelperViewModelTestBase
{
    protected static void InvalidateWorkflowDataSnapshot(FreeformHelperViewModel vm)
    {
        vm.InvalidateWorkflowDataSnapshot();
    }
    protected static readonly int[] _pairCadSelection = [1, 2];

    protected static CadPad CreateCad(int id, string layer, double minX, double minY, double maxX, double maxY)
        => TestGeometryFactory.CreateCadPad(id, layer, minX, minY, maxX, maxY);

    protected static void InitializeDxfEditCadState(FreeformHelperViewModel vm, IReadOnlyList<CadPad> source)
    {
        var cad = new CadPadSet(source);

        FreeformHelperViewModelPrivateAccess.Cad(vm) = cad;
        FreeformHelperViewModelPrivateAccess.ResetDxfEditBaseline(vm, cad);
        FreeformHelperViewModelPrivateAccess.UpdateLayerToggles(vm, cad);
    }

    protected static CadPadSet GetCurrentCadPadSet(FreeformHelperViewModel vm)
    {
        return Assert.IsType<CadPadSet>(FreeformHelperViewModelPrivateAccess.Cad(vm));
    }

    protected static string CreateResolvedSnapshotDxfFile()
    {
        return CreateTempDxfFile(
            ("frame", 0, 0, 1, 1),
            ("signal-a", 12, 12, 18, 18),
            ("signal-b", 22, 12, 28, 18),
            ("frame", 29, 29, 30, 30));
    }

    protected static async Task<FreeformHelperViewModel> CreateSingleCadNotchPreviewViewModelAsync(string dxfPath)
    {
        var vm = new FreeformHelperViewModel
        {
            PickOpenDxfPathAsync = () => Task.FromResult<string?>(dxfPath),
            ActiveAreaWidth = 30,
            ActiveAreaHeight = 30,
            GridPaddingPercent = 0,
        };

        var cascade = Assert.Single(vm.CascadeIcSettings);
        cascade.XChannels = 3;
        cascade.YChannels = 3;
        await WaitForGridRebuildAsync(vm);

        await vm.OpenDxfCommand.ExecuteAsync(null);
        await vm.MatchCommand.ExecuteAsync(null);
        await vm.AutoDetectFreeformsCommand.ExecuteAsync(null);

        Assert.Equal(9, vm.RegularPads.Count);
        var signalCadIds = vm.CadPads
            .Where(static pad => pad.Layer.StartsWith("signal-", StringComparison.Ordinal))
            .Select(static pad => pad.Id)
            .ToHashSet();
        var matchedRegulars = vm.RegularPads
            .Where(regular => regular.MatchedCadPadId is int cadId && signalCadIds.Contains(cadId))
            .ToArray();
        Assert.Equal(2, matchedRegulars.Length);
        foreach (var regular in matchedRegulars)
        {
            regular.Freeform = FreeformType.XWay;
        }

        return vm;
    }

    protected static CadPad CreateRectCad(int id, double minX, double minY, double maxX, double maxY)
        => TestGeometryFactory.CreateCadPad(id, "L1", minX, minY, maxX, maxY);

    internal static string CreateTempDxfFile(params (string Layer, double MinX, double MinY, double MaxX, double MaxY)[] pads)
    {
        var path = TestFiles.NewTempFilePath("freeformhelper-test-", ".dxf");
        var builder = new StringBuilder();
        builder.AppendLine("0");
        builder.AppendLine("SECTION");
        builder.AppendLine("2");
        builder.AppendLine("ENTITIES");
        foreach (var pad in pads)
        {
            builder.AppendLine("0");
            builder.AppendLine("LWPOLYLINE");
            builder.AppendLine("8");
            builder.AppendLine(pad.Layer);
            builder.AppendLine("70");
            builder.AppendLine("1");
            builder.AppendLine("90");
            builder.AppendLine("4");
            AppendVertex(pad.MinX, pad.MinY);
            AppendVertex(pad.MaxX, pad.MinY);
            AppendVertex(pad.MaxX, pad.MaxY);
            AppendVertex(pad.MinX, pad.MaxY);
        }

        builder.AppendLine("0");
        builder.AppendLine("ENDSEC");
        builder.AppendLine("0");
        builder.AppendLine("EOF");
        TestFiles.WriteText(path, builder.ToString(), Encoding.UTF8);
        return path;

        void AppendVertex(double x, double y)
        {
            builder.AppendLine("10");
            builder.AppendLine(x.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.AppendLine("20");
            builder.AppendLine(y.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    protected static RegularPad CreateRectRegular(int row, int col, int index, double minX, double minY, double maxX, double maxY)
        => TestGeometryFactory.CreateRegularPad(row, col, index, minX, minY, maxX, maxY);

    protected static void SetPadMatchResult(FreeformHelperViewModel vm, int cadPadId, int regularPadId)
    {
        SetPadMatchResults(vm, [(cadPadId, regularPadId)]);
    }

    protected static void SetPadMatchResults(FreeformHelperViewModel vm, params (int CadPadId, int RegularPadId)[] matches)
    {
        var cadToRegular = new Dictionary<int, IReadOnlyList<PadMatchLink>>();
        var regularToCad = new Dictionary<int, IReadOnlyList<PadMatchLink>>();
        foreach (var (cadPadId, regularPadId) in matches)
        {
            cadToRegular[cadPadId] = new[]
            {
                new PadMatchLink(cadPadId, regularPadId, 20.0, 0.8, 0.9)
            };
            regularToCad[regularPadId] = new[]
            {
                new PadMatchLink(cadPadId, regularPadId, 20.0, 0.8, 0.9)
            };
        }

        vm.WorkflowDataForTests.LatestPadMatch = new PadMatchResult(cadToRegular, regularToCad);
        FreeformHelperViewModelPrivateAccess.CompleteWorkflowStep(vm, WorkflowStepId.Step1Match);
        // As the product does after a Match run: only a result with links can be exported.
        FreeformHelperViewModelPrivateAccess.WorkflowDispatch(vm)
            .Execution(WorkflowStepId.Step1Match).SetExportEligibility(matches.Length > 0);
    }

    protected static void SetCadOutputFwDiff(FreeformHelperViewModel vm, int cadPadId, int diffIndex, int icIndex)
    {
        vm.CadIndexMaps.OutputFwDiffIndexByCadId[cadPadId] = diffIndex;
        vm.CadIndexMaps.IcIndexByCadId[cadPadId] = icIndex;
    }

    protected static NotchValidationDisplayItem CreateValidationDisplayItem(
        string kindText,
        bool isDirect = false,
        bool isIncoming = false,
        bool isOutgoing = false)
    {
        return new NotchValidationDisplayItem(
            KindText: kindText,
            RowText: "#1",
            VersionText: "2.2",
            IcText: "IC 1",
            SourceText: "REG 1 / diff 10",
            TargetText: "REG 2 / diff 20",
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
            IsDirect: isDirect,
            IsIncoming: isIncoming,
            IsOutgoing: isOutgoing);
    }

    // DXF edit commands start a grid rebuild they do not await, and its completion clears the selection.
    // Wait for it first, so the selection made here is the one the next command sees.
    internal static async Task SelectCadPadsAsync(FreeformHelperViewModel vm, IReadOnlyList<int> cadPadIds)
    {
        await WaitForGridRebuildAsync(vm);
        vm.ApplyCanvasSelection(cadPadIds, Array.Empty<int>());
    }

    // A rebuild that never finishes must fail here with its state, not stall the whole run.
    internal static async Task WaitForGridRebuildAsync(FreeformHelperViewModel vm)
    {
        var rebuild = vm.WaitForGridRebuildIdleAsync();
        try
        {
            await rebuild.WaitAsync(TimeSpan.FromSeconds(30));
        }
        catch (TimeoutException) when (!rebuild.IsCompleted)
        {
            throw new TimeoutException($"Grid rebuild did not finish within 30 s (status: '{vm.StatusText}').");
        }
    }

    protected static async Task WaitForConditionAsync(Func<bool> predicate, int timeoutMs = 1500)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        watchdog.CancelAfter(timeoutMs);
        try
        {
            while (!predicate())
            {
                watchdog.Token.ThrowIfCancellationRequested();
                if (SynchronizationContext.Current is AvaloniaSynchronizationContext)
                {
                    await HeadlessUiPump.FlushQueueAsync().WaitAsync(watchdog.Token);
                }
                else
                {
                    await Task.Yield();
                }
            }
        }
        catch (OperationCanceledException exception) when (!TestContext.Current.CancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Timed out waiting for test condition.", exception);
        }
    }

    protected sealed class TestCanvasHost : ICanvasHost
    {
        public IReadOnlyCollection<int> SelectedCadIds { get; private set; } = Array.Empty<int>();
        public IReadOnlyCollection<int> SelectedRegularIds { get; private set; } = Array.Empty<int>();
        public int FocusWithMinZoomCount { get; private set; }
        public int FitToContentCount { get; private set; }
        public int InvalidateCount { get; private set; }
        public double LastMinZoom { get; private set; }

        public void FitToContent()
        {
            FitToContentCount++;
        }

        public void ResetView()
        {
        }

        public void Invalidate()
        {
            InvalidateCount++;
        }

        public void ClearSelection()
        {
            SelectedCadIds = Array.Empty<int>();
            SelectedRegularIds = Array.Empty<int>();
        }

        public void SetSelection(IReadOnlyCollection<int> cadPadIds, IReadOnlyCollection<int> regularPadIndices)
        {
            SelectedCadIds = cadPadIds.ToArray();
            SelectedRegularIds = regularPadIndices.ToArray();
        }

        public void FocusSelection()
        {
        }

        public void FocusSelectionWithMinZoom(double minZoom)
        {
            FocusWithMinZoomCount++;
            LastMinZoom = minZoom;
        }

        public PadCanvasSelectionPerfSnapshot GetSelectionPerfSnapshot()
        {
            return default;
        }

        public PadCanvasVisibleDrawPerfSnapshot GetVisibleDrawPerfSnapshot()
        {
            return default;
        }

        public void ResetCounters()
        {
            FocusWithMinZoomCount = 0;
            FitToContentCount = 0;
            InvalidateCount = 0;
            LastMinZoom = 0;
        }
    }
}
