namespace FreeformHelper.Application.Services;

internal static class ProgressReporting
{
    internal static void Report(Action<double>? reportProgress, double value)
    {
        reportProgress?.Invoke(Math.Clamp(value, 0.0, 1.0));
    }

    internal static void ReportIfDue(
        Action<double>? reportProgress,
        double value,
        long processed,
        long total,
        int interval)
    {
        if (processed >= total || processed % interval == 0)
        {
            Report(reportProgress, value);
        }
    }
}
