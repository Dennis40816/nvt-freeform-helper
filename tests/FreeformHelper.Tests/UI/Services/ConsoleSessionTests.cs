using System.Globalization;
using System.Text;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Converters;
using FreeformHelper.UI.Services;
using Nvt.Core.LogConsole;
using Nvt.Core.Threading;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class ConsoleSessionTests
{
    [AvaloniaFact]
    public async Task ConsolePreservesNamesContainingAlgorithmTerms()
    {
        const string message = "Loaded panel combined (2).dxf; layer ToFull; CAD DXF combine.";
        using var store = await ConsoleLogTestSupport.CreateSeededStoreAsync("naming", message);
        using var session = new ConsoleSession(store,
            new UiEventRunner(static (_, _) => { }, static (_, _) => { }), new ConsoleLinkOpener());

        await ConsoleLogTestSupport.WaitForProjectionAsync(session.Controller, projection => projection.Rows.Length == 1);

        Assert.Equal(message, Assert.Single(ConsoleLogTestSupport.RowTexts(session.Controller.Projection)));
        Assert.Equal(message, new AlgorithmNameConverter().Convert(message, typeof(string), null, CultureInfo.InvariantCulture));
    }

    [AvaloniaFact]
    public async Task CopyVisibleCommand_WithAClipboard_WritesTheVisibleRowsOnce()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var sourceId = $"session-copy-{Guid.NewGuid():N}";
        using var store = new LogStore();
        store.Add(LogLevel.Info, sourceId, "first line", new DateTimeOffset(2026, 10, 13, 1, 2, 3, TimeSpan.Zero));
        store.Add(LogLevel.Error, sourceId, "second line", new DateTimeOffset(2026, 10, 13, 1, 2, 4, TimeSpan.Zero));
        using var session = new ConsoleSession(store, new UiEventRunner(static (_, _) => { }, static (_, _) => { }), new ConsoleLinkOpener());
        string? copied = null;
        session.RequestSetClipboardTextAsync = text =>
        {
            copied = text;
            return Task.FromResult(true);
        };

        await session.CopyVisibleCommand.ExecuteAsync(null);

        Assert.NotNull(copied);
        Assert.Contains("first line", copied, StringComparison.Ordinal);
        Assert.Contains("second line", copied, StringComparison.Ordinal);
        Assert.Contains(sourceId, copied, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task CopyVisibleCommand_WithoutAClipboard_DoesNothing()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var store = new LogStore();
        store.Add(LogLevel.Info, "session-none", "line", DateTimeOffset.UnixEpoch);
        using var session = new ConsoleSession(store, new UiEventRunner(static (_, _) => { }, static (_, _) => { }), new ConsoleLinkOpener());

        var exception = await Record.ExceptionAsync(() => session.CopyVisibleCommand.ExecuteAsync(null));

        Assert.Null(exception);
    }

    [AvaloniaFact]
    public async Task SaveLogCommand_WithAStream_WritesTheVisibleRowsAndDisposesTheStream()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var store = new LogStore();
        store.Add(LogLevel.Warn, "session-save", "saved line", new DateTimeOffset(2026, 10, 13, 1, 2, 3, TimeSpan.Zero));
        using var session = new ConsoleSession(store, new UiEventRunner(static (_, _) => { }, static (_, _) => { }), new ConsoleLinkOpener());
        using var stream = new TrackingStream();
        session.RequestOpenLogStreamAsync = () => Task.FromResult<Stream?>(stream);

        await session.SaveLogCommand.ExecuteAsync(null);

        Assert.Contains("saved line", Encoding.UTF8.GetString(stream.Written), StringComparison.Ordinal);
        Assert.True(stream.WasDisposed);
    }

    [AvaloniaFact]
    public async Task SaveLogCommand_WhenThePickerIsCancelled_AsksOnceAndWritesNothing()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var store = new LogStore();
        using var session = new ConsoleSession(store, new UiEventRunner(static (_, _) => { }, static (_, _) => { }), new ConsoleLinkOpener());
        var requests = 0;
        session.RequestOpenLogStreamAsync = () =>
        {
            requests++;
            return Task.FromResult<Stream?>(null);
        };

        await session.SaveLogCommand.ExecuteAsync(null);

        Assert.Equal(1, requests);
    }

    [AvaloniaFact]
    public async Task CopyVisibleCommand_WhenTheClipboardThrows_ReportsTheFailureInsteadOfThrowing()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var store = new LogStore();
        var reported = new List<string>();
        var uiEvents = new UiEventRunner((name, _) => reported.Add(name), static (_, _) => { });
        using var session = new ConsoleSession(store, uiEvents, new ConsoleLinkOpener());
        session.RequestSetClipboardTextAsync = _ => throw new IOException("The clipboard is locked.");

        var exception = await Record.ExceptionAsync(() => session.CopyVisibleCommand.ExecuteAsync(null));

        Assert.Null(exception);
        Assert.Equal("Console.CopyVisible", Assert.Single(reported));
    }

    [AvaloniaFact]
    public async Task SaveLogCommand_WhenThePickerThrows_ReportsTheFailureInsteadOfThrowing()
    {
        HeadlessAppBootstrap.EnsureInitialized();
        using var store = new LogStore();
        var reported = new List<string>();
        var uiEvents = new UiEventRunner((name, _) => reported.Add(name), static (_, _) => { });
        using var session = new ConsoleSession(store, uiEvents, new ConsoleLinkOpener());
        session.RequestOpenLogStreamAsync = () => throw new IOException("The file is locked.");

        var exception = await Record.ExceptionAsync(() => session.SaveLogCommand.ExecuteAsync(null));

        Assert.Null(exception);
        Assert.Equal("Console.SaveLog", Assert.Single(reported));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConsoleCopyAndSaveUseSystemLocalTimeWhenIncluded(bool includeTime)
    {
        HeadlessAppBootstrap.EnsureInitialized();
        var timestamp = new DateTimeOffset(2026, 10, 13, 23, 2, 3, TimeSpan.Zero);
        using var store = new LogStore();
        store.Add(LogLevel.Info, "local-time", "saved line", timestamp);
        using var session = new ConsoleSession(store,
            new UiEventRunner(static (_, _) => { }, static (_, _) => { }), new ConsoleLinkOpener());
        var controller = session.Controller;
        if (!includeTime) controller.ToggleExportTimeCommand.Execute(null);
        var copies = new List<string>();
        session.RequestSetClipboardTextAsync = text =>
        {
            copies.Add(text);
            return Task.FromResult(true);
        };
        using var stream = new TrackingStream();
        session.RequestOpenLogStreamAsync = () => Task.FromResult<Stream?>(stream);
        await ConsoleLogTestSupport.WaitForProjectionAsync(controller, projection => projection.Rows.Length == 1);
        var row = Assert.Single(controller.Projection.Rows);
        controller.RequestViewState(controller.ViewState with
        {
            Selection = controller.ViewState.Selection.Add(row.MemberSequences[0])
        });
        await HeadlessUiPump.FlushQueueAsync();

        await session.CopyVisibleCommand.ExecuteAsync(null);
        controller.CopySelectionCommand.Execute(null);
        await HeadlessUiPump.FlushQueueAsync();
        await session.SaveLogCommand.ExecuteAsync(null);

        var time = includeTime ? timestamp.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " : string.Empty;
        var expected = time + "[Info] [local-time] saved line";
        Assert.Equal([expected, expected], copies);
        Assert.Equal(expected, Encoding.UTF8.GetString(stream.Written));
    }

    private sealed class TrackingStream : MemoryStream
    {
        public bool WasDisposed { get; private set; }

        public byte[] Written { get; private set; } = [];

        protected override void Dispose(bool disposing)
        {
            if (!WasDisposed)
            {
                Written = ToArray();
                WasDisposed = true;
            }

            base.Dispose(disposing);
        }
    }
}
