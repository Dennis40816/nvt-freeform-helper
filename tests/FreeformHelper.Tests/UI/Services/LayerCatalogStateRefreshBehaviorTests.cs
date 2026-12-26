// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using FreeformHelper.Infrastructure.Dxf;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Interaction;
using FreeformHelper.UI.Services;
using NLog;
using NLog.Config;
using NLog.Targets;
using Xunit;

namespace FreeformHelper.Tests.UI.Services;

[Collection("HeadlessUiSerial")]
public sealed class LayerCatalogStateRefreshBehaviorTests
{
    /// <summary>Project imports announce path catalogs only and seed the cache for standalone loads.</summary>
    [Fact]
    public void ProjectImportsLogOnlyPathCountsAndSeedStandaloneCatalogLoads()
    {
        string path = WriteFile(CreateDxf("SIGNAL_A"), DateTime.UnixEpoch);
        byte[] data = TestFiles.ReadBytes(path);
        DxfLayerCatalog catalog = DxfLayerCatalogReader.ReadFromPath(path);
        DxfLayerCatalog reopened = DxfLayerCatalogReader.ReadFromPath(path);
        var state = new LayerCatalogStateService(new DxfLayerCatalogReader());
        IDxfLayerCatalog service = state;
        LoggingConfiguration? previous = LogManager.Configuration;
        using var target = new MemoryTarget { Layout = "${level}|${message}" };
        var configuration = new LoggingConfiguration();
        configuration.AddRule(LogLevel.Debug, LogLevel.Info, target, typeof(LayerCatalogStateService).FullName!);
        try
        {
            LogManager.Configuration = configuration;
            service.SetFromProject(path, null, catalog);
            service.Clear();
            service.SetFromProject(path, null, reopened);
            Assert.Same(reopened, service.Catalog);
            service.Clear();
            state.TryLoadFromPath(path);
            Assert.Same(reopened, service.Catalog);
            service.SetFromPath(path, catalog);

            service.SetFromProject(null, data, catalog);
            Assert.Same(catalog, service.Catalog);
            service.Clear();
            service.SetFromProject(null, data.ToArray(), reopened);
            Assert.Same(reopened, service.Catalog);
            service.Clear();
            state.TryLoadFromEmbedded(data);
            Assert.Same(reopened, service.Catalog);
            state.TryLoadFromEmbedded(Encoding.UTF8.GetBytes(CreateDxf("GROUND_B")));

            Assert.Collection(target.Logs,
                message => Assert.Equal("Info|DXF layer catalog loaded from path (1 layers).", message),
                message => Assert.Equal("Info|DXF layer catalog loaded from path (1 layers).", message),
                message => Assert.Equal($"Debug|DXF layer catalog cache hit for path: {path}", message),
                message => Assert.Equal("Info|DXF layer catalog loaded from path (1 layers).", message),
                message => Assert.Equal($"Debug|DXF layer catalog cache hit for embedded bytes (len={data.Length}).", message),
                message => Assert.Equal("Info|DXF layer catalog loaded from embedded bytes (1 layers).", message));
        }
        finally
        {
            LogManager.Configuration = previous;
        }
    }

    [Fact]
    public void TryLoadFromPath_SameLengthEditWithNewWriteTime_RefreshesLayerNames()
    {
        var path = TestFiles.NewTempFilePath("cov77-layer-refresh-", ".dxf");
        TestFiles.WriteText(path, CreateDxf("SIGNAL_A"));
        var file = new FileInfo(path);
        var originalWriteTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        file.LastWriteTimeUtc = originalWriteTime;
        var originalLength = file.Length;
        var service = new LayerCatalogStateService(new DxfLayerCatalogReader());
        service.TryLoadFromPath(path);
        Assert.Equal("SIGNAL_A", Assert.Single(service.Catalog.Layers).Name);

        TestFiles.WriteText(path, CreateDxf("GROUND_B"));
        file.LastWriteTimeUtc = originalWriteTime.AddMinutes(1);
        file.Refresh();
        Assert.Equal(originalLength, file.Length);
        service.TryLoadFromPath(path);

        var layer = Assert.Single(service.Catalog.Layers);
        Assert.Equal("GROUND_B", layer.Name);
        Assert.Equal(1, layer.EntityCount);
        Assert.True(layer.HasEntitySectionContent);
    }

    [Fact]
    public void TryLoadFromEmbedded_OneByteTruncatedDxf_ReplacesOldLayersAndAllowsNextImport()
    {
        var service = new LayerCatalogStateService(new DxfLayerCatalogReader());
        service.TryLoadFromEmbedded(Encoding.UTF8.GetBytes(CreateDxf("SIGNAL_A")));
        Assert.Equal("SIGNAL_A", Assert.Single(service.Catalog.Layers).Name);

        service.TryLoadFromEmbedded([(byte)'0']);

        Assert.Empty(service.Catalog.Layers);

        service.TryLoadFromEmbedded(Encoding.UTF8.GetBytes(CreateDxf("GROUND_B")));

        Assert.Equal("GROUND_B", Assert.Single(service.Catalog.Layers).Name);
    }

    [Fact]
    public void TryLoadFromPath_HitIgnoresPathCase_AndAnotherPathOrLengthMisses()
    {
        var reads = 0;
        var service = CountingService(() => reads++);
        var writeTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var path = WriteFile("abc", writeTime);
        var twin = WriteFile("abc", writeTime);

        service.TryLoadFromPath(path);
        service.TryLoadFromPath(path.ToUpperInvariant());
        Assert.Equal(1, reads);

        service.TryLoadFromPath(twin);
        Assert.Equal(2, reads);

        TestFiles.WriteText(twin, "abcd");
        File.SetLastWriteTimeUtc(twin, writeTime);
        service.TryLoadFromPath(twin);
        Assert.Equal(3, reads);
    }

    [Fact]
    public void LoadFromTheOtherSource_ForgetsThePreviousKey()
    {
        var reads = 0;
        var service = CountingService(() => reads++);
        var path = WriteFile("abc", DateTime.UnixEpoch);
        byte[] bytes = [1, 2, 3];

        service.TryLoadFromPath(path);
        service.TryLoadFromEmbedded(bytes);
        service.TryLoadFromPath(path);
        service.TryLoadFromEmbedded(bytes);

        Assert.Equal(4, reads);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedRead_ForgetsTheCatalogCachedFromTheOtherSource(bool failPath)
    {
        var reads = 0;
        var fail = false;
        var service = CountingService(() =>
        {
            reads++;
            if (fail)
            {
                throw new InvalidOperationException("read failed");
            }
        });
        var path = WriteFile("abc", DateTime.UnixEpoch);
        Action loadPath = () => service.TryLoadFromPath(path);
        Action loadEmbedded = () => service.TryLoadFromEmbedded([1, 2, 3]);
        var (loadCached, loadFailing) = failPath ? (loadEmbedded, loadPath) : (loadPath, loadEmbedded);

        loadCached();
        fail = true;
        loadFailing();
        fail = false;
        loadCached();

        Assert.Equal(3, reads);
        Assert.NotEmpty(service.Catalog.Layers);
    }

    [Fact]
    public void SetFromPath_SeedsTheCache_AndAnEmptyCatalogNeverHits()
    {
        var reads = 0;
        var service = CountingService(() => reads++);
        var path = WriteFile("abc", DateTime.UnixEpoch);
        var seeded = CreateCatalog();

        service.SetFromPath(path, seeded);
        service.Clear();
        service.TryLoadFromPath(path);
        Assert.Same(seeded, service.Catalog);
        Assert.Equal(0, reads);

        service.SetFromPath(path, DxfLayerCatalog.Empty);
        service.TryLoadFromPath(path);
        Assert.Equal(1, reads);
    }

    [Fact]
    public void TryLoadFromEmbedded_AnEmptyCatalogNeverHits()
    {
        var reads = 0;
        DxfLayerCatalog Read()
        {
            reads++;
            return DxfLayerCatalog.Empty;
        }

        var service = new LayerCatalogStateService(_ => Read(), _ => Read());

        service.TryLoadFromEmbedded([1, 2, 3]);
        service.TryLoadFromEmbedded([1, 2, 3]);

        Assert.Equal(2, reads);
    }

    private static LayerCatalogStateService CountingService(Action onRead)
    {
        DxfLayerCatalog Read()
        {
            onRead();
            return CreateCatalog();
        }

        return new LayerCatalogStateService(_ => Read(), _ => Read());
    }

    private static DxfLayerCatalog CreateCatalog() =>
        new([new DxfLayerCatalogItem("SIGNAL_A", true, default, 1)]);

    private static string WriteFile(string content, DateTime writeTimeUtc)
    {
        var path = TestFiles.NewTempFilePath("layer-cache-", ".dxf");
        TestFiles.WriteText(path, content);
        File.SetLastWriteTimeUtc(path, writeTimeUtc);
        return path;
    }

    private static string CreateDxf(string layer) =>
        "0\r\nSECTION\r\n2\r\nENTITIES\r\n0\r\nLINE\r\n8\r\n" + layer +
        "\r\n10\r\n0\r\n20\r\n0\r\n11\r\n1\r\n21\r\n1\r\n0\r\nENDSEC\r\n0\r\nEOF\r\n";
}
