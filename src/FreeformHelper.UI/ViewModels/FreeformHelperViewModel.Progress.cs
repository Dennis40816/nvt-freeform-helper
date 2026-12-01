using System.Diagnostics;
using System.Globalization;
using FreeformHelper.Application.Services;
using NLog;
using Nvt.Core.Avalonia.Threading;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    internal Task RunUiProgressOperationAsync(
        string operationName,
        Action<bool> setBusy,
        Action<double> setProgress,
        Func<Action<double>, Task> operationAsync,
        Action<Exception> onError,
        Action? onStart = null,
        bool showModalSpinner = true) =>
        BackgroundOperations.RunUiProgressOperationAsync(
            operationName, setBusy, setProgress, operationAsync, onError, onStart, showModalSpinner);

    internal Task RunUiOperationAsync(
        string operationName,
        Func<Task> operationAsync,
        Action<Exception> onError,
        Action? onStart = null,
        bool showModalSpinner = true) =>
        BackgroundOperations.RunUiOperationAsync(operationName, operationAsync, onError, onStart, showModalSpinner);

    internal Task<TResult> RunUiOperationAsync<TResult>(
        string operationName,
        Func<Task<TResult>> operationAsync,
        Func<Exception, TResult> onError,
        Action? onStart = null,
        bool showModalSpinner = true) =>
        BackgroundOperations.RunUiOperationAsync(operationName, operationAsync, onError, onStart, showModalSpinner);
}

/// <summary>
/// Shared helpers for progress reporting across long-running UI operations.
/// </summary>
internal sealed partial class BackgroundOperationsViewModel
{
    private readonly Logger _logger;
    private const double ProgressUiMinDelta = 0.01;

    internal BackgroundOperationsViewModel(Logger logger)
    {
        _logger = logger;
    }

    private static Action<double> CreateUiProgressReporter(Action<double> setProgress, double minDelta = ProgressUiMinDelta)
    {
        ArgumentNullException.ThrowIfNull(setProgress);

        var lastProgress = -1.0;
        return progress =>
        {
            var clamped = Math.Clamp(progress, 0.0, 1.0);
            if (clamped < 1.0 && clamped - lastProgress < minDelta)
            {
                return;
            }

            lastProgress = clamped;
            if (UiThread.TryGetRunningDispatcher(out var dispatcher))
            {
                dispatcher!.Post(() => setProgress(clamped));
            }
            else
            {
                setProgress(clamped);
            }
        };
    }

    internal async Task RunUiProgressOperationAsync(
        string operationName,
        Action<bool> setBusy,
        Action<double> setProgress,
        Func<Action<double>, Task> operationAsync,
        Action<Exception> onError,
        Action? onStart = null,
        bool showModalSpinner = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);
        ArgumentNullException.ThrowIfNull(setBusy);
        ArgumentNullException.ThrowIfNull(setProgress);
        ArgumentNullException.ThrowIfNull(operationAsync);
        ArgumentNullException.ThrowIfNull(onError);

        async Task ExecuteCoreAsync()
        {
            var timer = Stopwatch.StartNew();
            try
            {
                setBusy(true);
                setProgress(0.0);
                onStart?.Invoke();

                var reportProgress = CreateUiProgressReporter(setProgress);
                await operationAsync(reportProgress);
            }
            catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
            {
                onError(ex);
            }
            finally
            {
                timer.Stop();
                setProgress(1.0);
                setBusy(false);
                _logger.Info(CultureInfo.InvariantCulture, "{0} finished in {1} ms.", operationName, timer.ElapsedMilliseconds);
            }
        }

        if (showModalSpinner)
        {
            await RunWithModalLoadingSpinnerAsync(ExecuteCoreAsync);
            return;
        }

        await ExecuteCoreAsync();
    }

    internal async Task RunUiOperationAsync(
        string operationName,
        Func<Task> operationAsync,
        Action<Exception> onError,
        Action? onStart = null,
        bool showModalSpinner = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);
        ArgumentNullException.ThrowIfNull(operationAsync);
        ArgumentNullException.ThrowIfNull(onError);

        async Task ExecuteCoreAsync()
        {
            var timer = Stopwatch.StartNew();
            try
            {
                onStart?.Invoke();
                await operationAsync();
            }
            catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
            {
                onError(ex);
            }
            finally
            {
                timer.Stop();
                _logger.Info(CultureInfo.InvariantCulture, "{0} finished in {1} ms.", operationName, timer.ElapsedMilliseconds);
            }
        }

        if (showModalSpinner)
        {
            await RunWithModalLoadingSpinnerAsync(ExecuteCoreAsync);
            return;
        }

        await ExecuteCoreAsync();
    }

    internal async Task<TResult> RunUiOperationAsync<TResult>(
        string operationName,
        Func<Task<TResult>> operationAsync,
        Func<Exception, TResult> onError,
        Action? onStart = null,
        bool showModalSpinner = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);
        ArgumentNullException.ThrowIfNull(operationAsync);
        ArgumentNullException.ThrowIfNull(onError);

        // The Task overload owns the catch, the finish log and the spinner scope. This overload only carries the value.
        TResult result = default!;

        async Task CaptureResultAsync()
        {
            result = await operationAsync();
        }

        await RunUiOperationAsync(operationName, CaptureResultAsync, ex => result = onError(ex), onStart, showModalSpinner);
        return result;
    }
}

