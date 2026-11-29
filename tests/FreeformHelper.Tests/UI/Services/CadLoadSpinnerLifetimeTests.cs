// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.Views;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class CadLoadSpinnerLifetimeTests
{
    private static TimeSpan Watchdog => TimeSpan.FromSeconds(30);

    [AvaloniaFact]
    public async Task PipeRequestsShowThenHideThenShutdownAsync()
    {
        using var session = new SpinnerSession();
        await session.WaitForWarmupAsync();

        await session.SendAsync(new CadLoadSpinnerRequest(CadLoadSpinnerIpcProtocol.ShowCommand, 0, 0, 800, 600));
        await HeadlessUiPump.WaitUntilAsync(() => session.Window.IsVisible, "The pipe Show did not show the spinner.");
        await HeadlessUiPump.FlushQueueAsync();
        Assert.True(session.Window.IsVisible);

        await session.SendAsync(new CadLoadSpinnerRequest(CadLoadSpinnerIpcProtocol.HideCommand));
        await HeadlessUiPump.WaitUntilAsync(() => !session.Window.IsVisible, "The pipe Hide did not hide the spinner.");

        await session.SendAsync(new CadLoadSpinnerRequest(CadLoadSpinnerIpcProtocol.ShutdownCommand));
        await session.WaitForClosedAsync();
        Assert.False(session.Window.IsVisible);
        await session.AssertPipeReleasedAsync();
    }

    [AvaloniaFact]
    public async Task CloseWhileWaitingForPipeConnectionReleasesTheEndpointAsync()
    {
        using var session = new SpinnerSession();
        await session.WaitForWarmupAsync();

        session.Window.Close();

        await session.WaitForClosedAsync();
        await session.AssertPipeReleasedAsync();
    }

    [AvaloniaFact]
    public async Task CloseWhileReadingAnIncompleteRequestDisconnectsTheClientAsync()
    {
        using var session = new SpinnerSession();
        await session.WaitForWarmupAsync();
        await using (var client = await session.ConnectAsync())
        {
            // No newline: the server must keep reading until close cancels the request.
            await client.WriteAsync(Encoding.UTF8.GetBytes("{"), TestContext.Current.CancellationToken);
            await WaitForRequestReadAsync(client);

            session.Window.Close();

            await session.WaitForClosedAsync();
            await WaitForServerDisconnectAsync(client);
        }
        await session.AssertPipeReleasedAsync();
    }

    [AvaloniaFact]
    public async Task DisposeTwiceAfterCloseKeepsTheEndpointReleasedAsync()
    {
        using var session = new SpinnerSession();
        await session.WaitForWarmupAsync();
        session.Window.Close();
        await session.WaitForClosedAsync();

        session.Window.Dispose();
        session.Window.Dispose();

        Assert.False(session.Window.IsVisible);
        await session.AssertPipeReleasedAsync();
    }

    [AvaloniaFact]
    public async Task MissingParentProcessClosesTheWindowAsync()
    {
        using var window = new CadLoadSpinnerWindow(new CadLoadSpinnerWindowOptions(int.MaxValue, string.Empty));
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        try
        {
            window.Show();

            await closed.Task.WaitAsync(Watchdog, TestContext.Current.CancellationToken);
            Assert.False(window.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    private static async Task WaitForRequestReadAsync(NamedPipeClientStream client)
    {
        // The Windows drain signal proves the reader consumed the partial line. Keep the native wait off the UI thread.
        await Task.Run(() =>
        {
            if (OperatingSystem.IsWindows())
            {
                client.WaitForPipeDrain();
            }
        }, TestContext.Current.CancellationToken).WaitAsync(Watchdog, TestContext.Current.CancellationToken);
    }

    private static async Task WaitForServerDisconnectAsync(NamedPipeClientStream client)
    {
        using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        watchdog.CancelAfter(Watchdog);
        var incompleteRequest = Encoding.UTF8.GetBytes(" ");
        try
        {
            while (true)
            {
                await client.WriteAsync(incompleteRequest, watchdog.Token);
                await Task.Yield();
            }
        }
        catch (IOException)
        {
            // A broken pipe is the client's observable acknowledgement that the server closed its read end.
        }
    }

    private sealed class SpinnerSession : IDisposable
    {
        private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string PipeName { get; } = "nfh-spinner-lifetime-" + Guid.NewGuid().ToString("N");

        public CadLoadSpinnerWindow Window { get; }

        public SpinnerSession()
        {
            Assert.SkipUnless(OperatingSystem.IsWindows(), "Pipe namespace observation requires Windows.");
            Window = new CadLoadSpinnerWindow(new CadLoadSpinnerWindowOptions(Environment.ProcessId, PipeName));
            Window.Closed += (_, _) => _closed.TrySetResult();
            Window.Show();
        }

        public async Task WaitForWarmupAsync()
        {
            await HeadlessUiPump.FlushQueueAsync();
            Assert.False(Window.IsVisible);
            await HeadlessUiPump.WaitUntilAsync(PipeExists, "The spinner pipe did not start listening.");
        }

        public Task WaitForClosedAsync() => _closed.Task.WaitAsync(Watchdog, TestContext.Current.CancellationToken);

        public async Task<NamedPipeClientStream> ConnectAsync()
        {
            var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.Asynchronous);
            try
            {
                await client.ConnectAsync(TestContext.Current.CancellationToken)
                    .WaitAsync(Watchdog, TestContext.Current.CancellationToken);
                return client;
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }

        public async Task SendAsync(CadLoadSpinnerRequest request)
        {
            await using var client = await ConnectAsync();
            await using var writer = new StreamWriter(client, new UTF8Encoding(false), leaveOpen: true);
            var json = JsonSerializer.Serialize(request, CadLoadSpinnerIpcProtocol.JsonOptions);
            await writer.WriteLineAsync(json.AsMemory(), TestContext.Current.CancellationToken);
            await writer.FlushAsync(TestContext.Current.CancellationToken);
        }

        public async Task AssertPipeReleasedAsync()
        {
            await HeadlessUiPump.WaitUntilAsync(() => !PipeExists(), "The closed spinner still owns its pipe.");
            using var replacement = new NamedPipeServerStream(
                PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            Assert.False(replacement.IsConnected);
        }

        public void Dispose()
        {
            Window.Close();
            Window.Dispose();
            GC.SuppressFinalize(this);
        }

        private bool PipeExists() => Directory.EnumerateFiles(@"\\.\pipe\", PipeName).Any();
    }
}
