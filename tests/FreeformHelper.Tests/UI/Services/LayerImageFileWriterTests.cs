// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using Avalonia.Headless.XUnit;
using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.CadExport;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using FreeformHelper.UI.Views;
using SkiaSharp;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class LayerImageFileWriterTests
{
    [AvaloniaTheory]
    [InlineData(LayerImageOutputMode.OneImage, 1)]
    [InlineData(LayerImageOutputMode.OnePerLayer, 20)]
    public async Task SizingPreviewAndOutputReadEachPadBoundsOnceAsync(LayerImageOutputMode mode, int expectedFiles)
    {
        CadPad[] pads = Enumerable.Range(0, 40).Select(static id => LayerImageTestSupport.CreateSquare(
            id, FormattableString.Invariant($"Layer{id % 20}"), id * 12, 0, 10)).ToArray();
        using var files = new LoadingModeTestScope();
        FreeformHelperViewModel vm = files.CreateViewModel();
        vm.ActiveAreaPixelsX = 480;
        vm.ActiveAreaPixelsY = 10;
        await vm.WaitForGridRebuildIdleAsync();
        CadPad hidden = LayerImageTestSupport.CreateSquare(40, "Deleted", 500, 0, 10);
        var cad = new CadPadSet([.. pads, hidden]);
        vm.CadDocument.Cad = cad;
        vm.CadDocument.SetHiddenPads([hidden.Id]);
        string output = files.PathFor("panel.png");
        vm.PickSaveExportPathAsync = (_, _) => Task.FromResult<string?>(output);
        HashSet<CadPad> observed = cad.Pads.ToHashSet();
        var reads = new ConcurrentQueue<CadPad>();
        int preparationReads = 0;
        byte[]? preview = null;
        IReadOnlyList<string> paths = [];
        async Task<IReadOnlyList<string>> WriteImagesAsync(LayerImageWriteRequest write)
        {
            paths = await LayerImageExportWindowHost.WriteAsync(write);
            return paths;
        }

        async Task<LayerImageExportRequest?> PickExportAsync(LayerImageExportContext context)
        {
            preparationReads = reads.Count;
            string[] names = context.Entries.Select(static entry => entry.Name).ToArray();
            LayerImageSize size = context.CreateDefaultSize(names);
            LayerImageRenderRequest request = LayerImageRenderRequest.FromSize(names.Select(context.ReadLayer).ToArray(), size, 1m, false);
            preview = await LayerImagePreviewService.RenderPngAsync(request, 480, TestContext.Current.CancellationToken);
            context.WriteLayerImagesAsync = WriteImagesAsync;
            return new LayerImageExportRequest(names, size, 1m, false, DxfLayerImageFormat.Png,
                mode == LayerImageOutputMode.OnePerLayer, output);
        }

        vm.OpenDxfLayerImageExportAsync = PickExportAsync;
        CadPad.BoundsRead = pad =>
        {
            if (observed.Contains(pad))
            {
                reads.Enqueue(pad);
            }
        };
        try
        {
            await vm.ExportDxfLayerImageCommand.ExecuteAsync(null);
        }
        finally
        {
            CadPad.BoundsRead = null;
        }

        Assert.Equal(pads.Length, preparationReads);
        Assert.NotNull(preview);
        Assert.Equal(expectedFiles, paths.Count);
        Assert.All(paths, static path => Assert.True(File.Exists(path)));
        Assert.Equal(pads, reads.OrderBy(static pad => pad.Id));
    }

    [Fact]
    public async Task WriteSingleJob_WhenEncodedDataCannotBeRead_PreservesThePreviousFile()
    {
        string path = TestFiles.NewTempFilePath("layer-image-", ".png");
        var jobs = LayerImageOutputPlanner.Plan(["A"], LayerImageOutputMode.OneImage, Path.GetFileNameWithoutExtension(path));
        TestFiles.WriteText(path, "previous image");
        var png = LayerImageTestSupport.EncodingFor(DxfLayerImageFormat.Png);
        var encoding = new LayerImageFileEncoding(png.Extension, (bitmap, output) =>
        {
            // An encoder that closes its output leaves no readable stream for the file write.
            using (output)
            {
                png.Encode(bitmap, output);
            }
        });

        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            LayerImageFileWriter.WriteAsync(jobs, CreateLayer, CreateSize(), 2m, false, encoding, path));

        Assert.Equal("previous image", TestFiles.ReadContent(path));
    }

    [Theory]
    [InlineData(LayerImageOutputMode.OneImage)]
    [InlineData(LayerImageOutputMode.OnePerLayer)]
    public async Task WriteSingleJobUsesExactlyTheChosenPath(LayerImageOutputMode mode)
    {
        string chosenPath = TestFiles.NewTempFilePath("layer-image-single-", ".png");
        var jobs = LayerImageOutputPlanner.Plan(new List<string> { "Top Metal" }, mode, Path.GetFileNameWithoutExtension(chosenPath));
        string derivedPath = Path.Combine(Path.GetDirectoryName(chosenPath)!, Path.GetFileNameWithoutExtension(chosenPath) + "_Top_Metal.png");
        byte[] original = [1, 2, 3];
        var size = CreateSize();
        try
        {
            TestFiles.WriteBytes(chosenPath, original);
            TestFiles.WriteBytes(derivedPath, original);

            var paths = await LayerImageFileWriter.WriteAsync(
                jobs, CreateLayer, size, 2m, false, LayerImageTestSupport.EncodingFor(DxfLayerImageFormat.Png), chosenPath);

            Assert.Equal(chosenPath, Assert.Single(paths));
            Assert.Equal(original, TestFiles.ReadBytes(derivedPath));
            Assert.True(File.Exists(chosenPath));
            using var bitmap = SKBitmap.Decode(chosenPath);
            Assert.NotNull(bitmap);
            Assert.Equal(size.OutputWidth, bitmap.Width);
            Assert.Equal(size.OutputHeight, bitmap.Height);
        }
        finally
        {
            LayerImageTestSupport.DeleteTempFile(chosenPath);
            LayerImageTestSupport.DeleteTempFile(derivedPath);
        }
    }

    [Theory]
    [InlineData(DxfLayerImageFormat.Png, ".png")]
    [InlineData(DxfLayerImageFormat.Bmp, ".bmp")]
    [InlineData(DxfLayerImageFormat.Jpg, ".jpg")]
    public async Task WriteThreeJobsUsesOrderedStemsAndFormatExtension(DxfLayerImageFormat format, string extension)
    {
        string chosenPath = TestFiles.NewTempFilePath("layer-image-stems-", ".chosen");
        var jobs = LayerImageOutputPlanner.Plan(
            new List<string> { "B", "A", "C" }, LayerImageOutputMode.OnePerLayer, Path.GetFileNameWithoutExtension(chosenPath));
        string folder = Path.GetDirectoryName(chosenPath)!;
        var expected = jobs.Select(job => Path.Combine(folder, job.FileStem + extension)).ToArray();
        try
        {
            var paths = await LayerImageFileWriter.WriteAsync(
                jobs, CreateLayer, CreateSize(), 2m, false, LayerImageTestSupport.EncodingFor(format), chosenPath);

            Assert.Equal(expected, paths);
            Assert.All(paths, path => Assert.True(File.Exists(path)));
            Assert.False(File.Exists(chosenPath));
        }
        finally
        {
            foreach (string file in expected)
            {
                LayerImageTestSupport.DeleteTempFile(file);
            }

            LayerImageTestSupport.DeleteTempFile(chosenPath);
        }
    }

    [Fact]
    public async Task SeparateImagesKeepEachSquareAtItsCombinedPreviewPosition()
    {
        DirectoryInfo directory = TestFiles.CreateTempDirectory();
        try
        {
            IReadOnlyList<LayerImageOutputJob> jobs = LayerImageOutputPlanner.Plan(["A", "B"], LayerImageOutputMode.OnePerLayer, "panel");
            var size = LayerImageSize.CreateDefault(30, 10, 120, 40);
            IReadOnlyList<string> paths = await LayerImageFileWriter.WriteAsync(jobs, CreateLayer, size, 2m, false,
                LayerImageTestSupport.EncodingFor(DxfLayerImageFormat.Png), Path.Combine(directory.FullName, "panel.png"));
            LayerImageLayer[] layers = [CreateLayer("A"), CreateLayer("B")];
            using SKBitmap preview = LayerImageRenderer.Render(LayerImageRenderRequest.FromSize(layers, size, 2m, false));
            using var left = SKBitmap.Decode(paths[0]);
            using var right = SKBitmap.Decode(paths[1]);

            Assert.NotNull(left);
            Assert.NotNull(right);
            for (int y = 0; y < preview.Height; y++)
            {
                for (int x = 0; x < preview.Width; x++)
                {
                    bool drawn = preview.GetPixel(x, y) != SKColors.White;
                    Assert.Equal(drawn && x < preview.Width / 2, left.GetPixel(x, y) != SKColors.White);
                    Assert.Equal(drawn && x >= preview.Width / 2, right.GetPixel(x, y) != SKColors.White);
                }
            }
        }
        finally
        {
            LayerImageTestSupport.DeleteTempDirectory(directory.FullName);
        }
    }

    [Fact]
    public async Task WriteKeepsAnExistingSiblingFileAndUsesAnUnusedName()
    {
        string chosenPath = TestFiles.NewTempFilePath("layer-image-keep-", ".png");
        var jobs = LayerImageOutputPlanner.Plan(
            new List<string> { "A", "B" }, LayerImageOutputMode.OnePerLayer, Path.GetFileNameWithoutExtension(chosenPath));
        string folder = Path.GetDirectoryName(chosenPath)!;
        string existing = Path.Combine(folder, jobs[0].FileStem + ".png");
        byte[] original = [1, 2, 3];
        TestFiles.WriteBytes(existing, original);
        var written = new List<string>();
        try
        {
            TestFiles.WriteBytes(chosenPath, original);
            var paths = await LayerImageFileWriter.WriteAsync(
                jobs, CreateLayer, CreateSize(), 2m, false, LayerImageTestSupport.EncodingFor(DxfLayerImageFormat.Png), chosenPath);
            written.AddRange(paths);

            Assert.Equal(original, TestFiles.ReadBytes(existing));
            Assert.Equal(original, TestFiles.ReadBytes(chosenPath));
            Assert.Equal(Path.Combine(folder, jobs[0].FileStem + " (2).png"), paths[0]);
            Assert.Equal(Path.Combine(folder, jobs[1].FileStem + ".png"), paths[1]);
            Assert.All(paths, path => Assert.True(File.Exists(path)));
        }
        finally
        {
            LayerImageTestSupport.DeleteTempFile(existing);
            LayerImageTestSupport.DeleteTempFile(chosenPath);
            foreach (string file in written)
            {
                LayerImageTestSupport.DeleteTempFile(file);
            }
        }
    }

    [Fact]
    public async Task WriteKeepsASiblingFileThatAppearsAfterTheNamesAreChosen()
    {
        string chosenPath = TestFiles.NewTempFilePath("layer-image-race-", ".png");
        var jobs = LayerImageOutputPlanner.Plan(
            new List<string> { "A", "B" }, LayerImageOutputMode.OnePerLayer, Path.GetFileNameWithoutExtension(chosenPath));
        string folder = Path.GetDirectoryName(chosenPath)!;
        string racing = Path.Combine(folder, jobs[0].FileStem + ".png");
        byte[] original = [4, 5, 6];
        bool created = false;
        var written = new List<string>();
        try
        {
            // The pad lookup runs after the destinations were resolved and before the file is opened.
            var paths = await LayerImageFileWriter.WriteAsync(
                jobs,
                name =>
                {
                    if (!created)
                    {
                        TestFiles.WriteBytes(racing, original);
                        created = true;
                    }

                    return CreateLayer(name);
                },
                CreateSize(), 2m, false, LayerImageTestSupport.EncodingFor(DxfLayerImageFormat.Png), chosenPath);
            written.AddRange(paths);

            Assert.Equal(original, TestFiles.ReadBytes(racing));
            Assert.Equal(Path.Combine(folder, jobs[0].FileStem + " (2).png"), paths[0]);
            Assert.Equal(Path.Combine(folder, jobs[1].FileStem + ".png"), paths[1]);
            Assert.All(paths, path => Assert.True(File.Exists(path)));
        }
        finally
        {
            LayerImageTestSupport.DeleteTempFile(racing);
            foreach (string file in written)
            {
                LayerImageTestSupport.DeleteTempFile(file);
            }
        }
    }

    [Theory]
    [InlineData(DxfLayerImageFormat.Bmp, ".bmp", new byte[] { 0x42, 0x4D })]
    [InlineData(DxfLayerImageFormat.Jpg, ".jpg", new byte[] { 0xFF, 0xD8 })]
    public async Task WriteEncodesTheRequestedFormat(DxfLayerImageFormat format, string extension, byte[] signature)
    {
        string chosenPath = TestFiles.NewTempFilePath("layer-image-format-", extension);
        var jobs = LayerImageOutputPlanner.Plan(
            new List<string> { "A" }, LayerImageOutputMode.OneImage, Path.GetFileNameWithoutExtension(chosenPath));
        try
        {
            await LayerImageFileWriter.WriteAsync(jobs, CreateLayer, CreateSize(), 2m, false, LayerImageTestSupport.EncodingFor(format), chosenPath);

            await using var stream = File.OpenRead(chosenPath);
            var actual = new byte[signature.Length];
            await stream.ReadExactlyAsync(actual, TestContext.Current.CancellationToken);
            Assert.Equal(signature, actual);
        }
        finally
        {
            LayerImageTestSupport.DeleteTempFile(chosenPath);
        }
    }

    [Fact]
    public async Task WriteCombinedJobMatchesRendererAndPreservesLayerOrder()
    {
        string chosenPath = TestFiles.NewTempFilePath("layer-image-combined-", ".png");
        var names = new List<string> { "B", "A" };
        var jobs = LayerImageOutputPlanner.Plan(names, LayerImageOutputMode.OneImage, Path.GetFileNameWithoutExtension(chosenPath));
        var visited = new List<string>();
        var size = CreateSize();
        try
        {
            var png = LayerImageTestSupport.EncodingFor(DxfLayerImageFormat.Png);
            await LayerImageFileWriter.WriteAsync(jobs, name =>
            {
                visited.Add(name);
                return CreateLayer(name);
            }, size, 3.5m, true, png, chosenPath);

            Assert.Equal(names, visited);
            LayerImageLayer[] layers = names.Select(CreateLayer).ToArray();
            using var expected = LayerImageRenderer.Render(LayerImageRenderRequest.FromSize(layers, size, 3.5m, true));
            using var expectedBytes = new MemoryStream();
            png.Encode(expected, expectedBytes);
            byte[] bytes = TestFiles.ReadBytes(chosenPath);
            Assert.Equal(expectedBytes.ToArray(), bytes);
            using var actual = SKBitmap.Decode(bytes);
            Assert.NotNull(actual);
            Assert.Equal(expected.Width, actual.Width);
            Assert.Equal(expected.Height, actual.Height);
            Assert.Equal(expected.Pixels, actual.Pixels);
        }
        finally
        {
            LayerImageTestSupport.DeleteTempFile(chosenPath);
        }
    }

    [Fact]
    public async Task WriteCreatesTheDestinationFolder()
    {
        var directory = TestFiles.CreateTempDirectory();
        string chosenPath = Path.Combine(directory.FullName, "new", "chosen.png");
        var jobs = LayerImageOutputPlanner.Plan(new List<string> { "A" }, LayerImageOutputMode.OneImage, "chosen");
        try
        {
            await LayerImageFileWriter.WriteAsync(
                jobs, CreateLayer, CreateSize(), 2m, false, LayerImageTestSupport.EncodingFor(DxfLayerImageFormat.Png), chosenPath);

            Assert.True(File.Exists(chosenPath));
        }
        finally
        {
            LayerImageTestSupport.DeleteTempDirectory(directory.FullName);
        }
    }

    [Fact]
    public async Task WriteLeavesEarlierFilesAndPropagatesTheOriginalFailure()
    {
        string chosenPath = TestFiles.NewTempFilePath("layer-image-failure-", ".png");
        var jobs = LayerImageOutputPlanner.Plan(
            new List<string> { "A", "B", "C" }, LayerImageOutputMode.OnePerLayer, Path.GetFileNameWithoutExtension(chosenPath));
        var expected = jobs.Select(job => Path.Combine(Path.GetDirectoryName(chosenPath)!, job.FileStem + ".png")).ToArray();
        var failure = new InvalidOperationException("Layer encoding failed.");
        LayerImageFileEncoding png = LayerImageTestSupport.EncodingFor(DxfLayerImageFormat.Png);
        int encoded = 0;
        var encoding = new LayerImageFileEncoding(png.Extension, (bitmap, stream) =>
        {
            if (++encoded == 2)
            {
                throw failure;
            }

            png.Encode(bitmap, stream);
        });
        try
        {
            var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => LayerImageFileWriter.WriteAsync(
                jobs, CreateLayer, CreateSize(), 2m, false, encoding, chosenPath));

            Assert.Same(failure, actual);
            Assert.True(File.Exists(expected[0]));
            Assert.False(File.Exists(expected[1]));
            Assert.False(File.Exists(expected[2]));
        }
        finally
        {
            foreach (string file in expected)
            {
                LayerImageTestSupport.DeleteTempFile(file);
            }

            LayerImageTestSupport.DeleteTempFile(chosenPath);
        }
    }

    private static LayerImageSize CreateSize() =>
        LayerImageSize.CreateDefault(2, 1, 64, 48).WithPaddingX(5).WithPaddingY(3);

    private static LayerImageLayer CreateLayer(string layer)
    {
        int x = layer switch { "B" => 20, "C" => 40, _ => 0 };
        return new LayerImageLayer(layer, [LayerImageTestSupport.CreateSquare(1, layer, x, 0, 10)]);
    }
}
