using System.Collections.ObjectModel;
using System.Text;
using Avalonia.Threading;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI;
using FreeformHelper.UI.Controls;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

public sealed partial class FreeformHelperViewModelTests
{
    private static readonly double[] _singlePadGridXEdges = [0.0, 10.0];
    private static readonly double[] _singlePadGridYEdges = [0.0, 10.0];
    private static readonly double[] _twoPadGridXEdges = [0.0, 10.0, 20.0];
    private static readonly int[] _selectedCad101 = [101];
    private static readonly int[] _selectedCad101And102 = [101, 102];
    private static readonly int[] _selectedCad72 = [72];
    private static readonly int[] _selectedCad4809 = [4809];
    private static readonly int[] _selectedRegular200 = [200];
    private static readonly int[] _selectedRegular4616 = [4616];

    private static FreeformHelperViewModel CreateViewModelWithStep3PreviewReady()
    {
        var cad = CreateRectCad(101, 0, 3, 3, 7);
        var regular = CreateRectRegular(0, 0, 1001, 0, 0, 10, 10);
        var vm = new FreeformHelperViewModel
        {
            CadPads = new ObservableCollection<CadPad>(new[] { cad }),
            RegularPads = new ObservableCollection<RegularPad>(new[] { regular }),
            EnableToFull = true,
            ShowNotchCanvasPreview = true,
            ShowNotchToRegularLabels = true,
            NotchPreviewVisualizationStep = 3m,
            NotchPreviewAutoPlayEnabled = false,
        };

        FreeformHelperViewModelPrivateAccess.Cad(vm) = new CadPadSet(new[] { cad });
        FreeformHelperViewModelPrivateAccess.Grid(vm) = new RegularGrid(
            rows: 1,
            cols: 1,
            xEdges: _singlePadGridXEdges,
            yEdges: _singlePadGridYEdges,
            pads: new[] { regular });

        SetPadMatchResult(vm, cadPadId: 101, regularPadId: 1001);
        vm.ApplyCanvasSelection(_selectedCad101, Array.Empty<int>());
        return vm;
    }

    private static CadPad CreateSquareCad(int id, double area)
    {
        var side = Math.Sqrt(area);
        var polygon = new Polygon2(new[]
        {
            new Point2(0, 0),
            new Point2(side, 0),
            new Point2(side, side),
            new Point2(0, side),
        });

        return new CadPad(id, $"CAD{id}", "L1", polygon);
    }

    private static CadPad CreateRectCad(int id, double minX, double minY, double maxX, double maxY)
    {
        var polygon = new Polygon2(new[]
        {
            new Point2(minX, minY),
            new Point2(maxX, minY),
            new Point2(maxX, maxY),
            new Point2(minX, maxY),
        });

        return new CadPad(id, $"CAD{id}", "L1", polygon);
    }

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

    private static RegularPad CreateRectRegular(int row, int col, int index, double minX, double minY, double maxX, double maxY)
    {
        var polygon = new Polygon2(new[]
        {
            new Point2(minX, minY),
            new Point2(maxX, minY),
            new Point2(maxX, maxY),
            new Point2(minX, maxY),
        });

        return new RegularPad(row, col, index, polygon);
    }

    private static void SetPadMatchResult(FreeformHelperViewModel vm, int cadPadId, int regularPadId)
    {
        SetPadMatchResults(vm, [(cadPadId, regularPadId)]);
    }

    private static void SetPadMatchResults(FreeformHelperViewModel vm, params (int CadPadId, int RegularPadId)[] matches)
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

    private static void SetCadOutputFwDiff(FreeformHelperViewModel vm, int cadPadId, int diffIndex, int icIndex)
    {
        vm.CadIndexMaps.OutputFwDiffIndexByCadId[cadPadId] = diffIndex;
        vm.CadIndexMaps.IcIndexByCadId[cadPadId] = icIndex;
    }

    private static NotchValidationDisplayItem CreateValidationDisplayItem(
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

    private static async Task WaitForConditionAsync(Func<bool> predicate, int timeoutMs = 1500)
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

    private sealed class TestCanvasHost : ICanvasHost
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
