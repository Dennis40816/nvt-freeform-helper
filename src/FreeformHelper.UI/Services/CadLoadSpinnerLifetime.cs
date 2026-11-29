// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using Nvt.Core.Avalonia.Threading;

namespace FreeformHelper.UI.Services;

internal sealed class CadLoadSpinnerLifetime : IDisposable
{
    private readonly Window _window;
    private readonly CadLoadSpinnerWindowOptions? _options;
    private readonly Action<CadLoadSpinnerRequest> _applyRequest;

    // Lifecycle writes and timer ticks run on the UI thread. The IPC worker reads its token at startup.
    private DispatcherTimer? _parentMonitorTimer;
    private Process? _parentProcess;
    private CancellationTokenSource? _ipcCts;
    private bool _hasStarted;

    internal CadLoadSpinnerLifetime(
        Window window,
        CadLoadSpinnerWindowOptions? options,
        Action<CadLoadSpinnerRequest> applyRequest)
    {
        _window = window;
        _options = options;
        _applyRequest = applyRequest;
    }

    internal void Start()
    {
        // Avalonia raises Opened again every time Show() follows a Hide(). The start-up work (the hide after
        // the warm-up open, the parent monitor and the pipe server) must run once, or each Show hides the window again.
        if (_hasStarted)
        {
            return;
        }

        _hasStarted = true;
        SpinnerWindowStyles.ApplyWindowPresentationContract(_window);
        StartParentMonitor();
        StartIpcServer();
        if (_options is not null)
        {
            _window.Dispatcher.Post(() =>
            {
                if (_window.IsVisible)
                {
                    _window.Hide();
                }
            }, DispatcherPriority.Loaded);
        }
    }

    public void Dispose()
    {
        StopIpcServer();
        StopParentMonitor();
        GC.SuppressFinalize(this);
    }

    private void StartParentMonitor()
    {
        if (_options is null || _options.ParentProcessId <= 0)
        {
            return;
        }

        if (!SpinnerParentProcess.TryGet(_options.ParentProcessId, out _parentProcess))
        {
            _window.Close();
            return;
        }

        _parentMonitorTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250),
        };
        _parentMonitorTimer.Tick += OnParentMonitorTick;
        _parentMonitorTimer.Start();
    }

    private void StopParentMonitor()
    {
        if (_parentMonitorTimer is not null)
        {
            _parentMonitorTimer.Tick -= OnParentMonitorTick;
            _parentMonitorTimer.Stop();
            _parentMonitorTimer = null;
        }

        _parentProcess?.Dispose();
        _parentProcess = null;
    }

    private void OnParentMonitorTick(object? sender, EventArgs e)
    {
        if (_parentProcess is null || _parentProcess.HasExited)
        {
            _window.Close();
        }
    }

    private void StartIpcServer()
    {
        if (_options is null || string.IsNullOrWhiteSpace(_options.PipeName))
        {
            return;
        }

        _ipcCts = new CancellationTokenSource();
        _ = Task.Run(() => RunIpcLoopAsync(_options.PipeName, _ipcCts.Token));
    }

    private void StopIpcServer()
    {
        var cts = _ipcCts;
        _ipcCts = null;
        if (cts is null)
        {
            return;
        }

        cts.Cancel();
        cts.Dispose();
    }

    private async Task RunIpcLoopAsync(string pipeName, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(
                pipeName,
                PipeDirection.In,
                maxNumberOfServerInstances: 1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);

            try
            {
                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                using var reader = new StreamReader(
                    pipe,
                    Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: false,
                    bufferSize: 1024,
                    leaveOpen: true);
                var requestJson = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(requestJson))
                {
                    continue;
                }

                var request = JsonSerializer.Deserialize<CadLoadSpinnerRequest>(requestJson, CadLoadSpinnerIpcProtocol.JsonOptions);
                if (request is null)
                {
                    continue;
                }

                if (!UiThread.TryGetRunningDispatcher(out var dispatcher))
                {
                    break;
                }

                await dispatcher!.InvokeAsync(
                    () => _applyRequest(request),
                    DispatcherPriority.Render,
                    cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex) when (FreeformHelper.Application.Services.ExceptionPolicy.IsRecoverable(ex))
            {
                // Best-effort helper process. Ignore malformed requests and keep serving.
            }
        }
    }
}
