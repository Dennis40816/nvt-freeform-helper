using System.Globalization;
using FreeformHelper.Application.Services;
using NLog;
using NLog.Common;
using Nvt.Core.Hosting;

namespace FreeformHelper.UI.Logging;

/// <summary>
/// Provides static methods to configure and manage the NLog logging framework
/// for the application.
/// </summary>
public static class LoggingBootstrapper
{
    private static readonly LogLevel[] _supportedLevels =
    {
        LogLevel.Trace,
        LogLevel.Debug,
        LogLevel.Info,
        LogLevel.Warn,
        LogLevel.Error,
        LogLevel.Fatal,
    };

    private static LogLevel _currentMinimumLevel = LogLevel.Info;

    /// <summary>
    /// Gets the list of supported minimum log levels that can be selected in UI.
    /// </summary>
    public static IReadOnlyList<string> SupportedMinimumLevels { get; } =
        _supportedLevels.Select(static level => level.Name).ToList();

    /// <summary>
    /// Configures the NLog logging system.
    /// It attempts to load logging settings from an "NLog.config" file.
    /// If the file is not found, NLog will operate with its default configuration or no configuration.
    /// </summary>
    public static void Configure() =>
        Configure(AppContext.BaseDirectory, KnownFolders.GetLocalApplicationData());

    internal static void Configure(string baseDirectory, string localApplicationData)
    {
        var logDirectory = ResolveLogDirectory(baseDirectory, localApplicationData);
        var failure = TryCreateDirectory(logDirectory);

        // NLog.config reads this global item. Unlike a configuration variable, it survives autoReload.
        GlobalDiagnosticsContext.Set("logDir", logDirectory);
        InternalLogger.LogFile = Path.Combine(logDirectory, "nlog-internal.log");

        // Set up NLog configuration:
        // - Load configuration from NLog.config file.
        // - 'optional: true' means the application will still run if the file is missing.
        LogManager.Setup().LoadConfigurationFromFile("NLog.config", optional: true);
        _currentMinimumLevel = DetectCurrentMinimumLevel();

        // Get a logger for the current class and log a message indicating initialization.
        // This helps confirm that logging has started successfully.
        var logger = LogManager.GetCurrentClassLogger();
        if (failure is not null)
        {
            // A missing log file must not stop the application. The in-app console still receives this line.
            logger.Warn(failure, CultureInfo.InvariantCulture, "The log folder cannot be created. dir={0}", logDirectory);
            return;
        }

        logger.Info(CultureInfo.InvariantCulture, "Logging initialized. dir={0}", logDirectory);
    }

    /// <summary>
    /// Shuts down the NLog logging system.
    /// This should be called when the application is exiting to ensure all buffered
    /// log messages are flushed and resources are released.
    /// </summary>
    public static void Shutdown()
    {
        // Gracefully shut down NLog.
        LogManager.Shutdown();
    }

    /// <summary>
    /// Gets the current global minimum log level name.
    /// </summary>
    public static string GetCurrentMinimumLevelName()
    {
        return _currentMinimumLevel.Name;
    }

    /// <summary>
    /// Applies a global minimum log level to all configured logging rules.
    /// Returns the normalized level name actually applied.
    /// </summary>
    public static string ApplyMinimumLevel(string? levelName)
    {
        var resolvedLevel = ResolveMinimumLevel(levelName);
        var configuration = LogManager.Configuration;
        if (configuration is null)
        {
            _currentMinimumLevel = resolvedLevel;
            return _currentMinimumLevel.Name;
        }

        foreach (var rule in configuration.LoggingRules)
        {
            rule.DisableLoggingForLevels(LogLevel.Trace, LogLevel.Fatal);
            rule.EnableLoggingForLevels(resolvedLevel, LogLevel.Fatal);
        }

        LogManager.ReconfigExistingLoggers();
        _currentMinimumLevel = resolvedLevel;
        return _currentMinimumLevel.Name;
    }

    // A repository build runs from build/bin/ and keeps its logs in the repository, where the perf scripts read
    // them. Any other place is a delivered copy, whose parent folders the user may not be allowed to write.
    internal static string ResolveLogDirectory(string baseDirectory, string localApplicationData)
    {
        for (var folder = new DirectoryInfo(baseDirectory); folder.Parent is { } parent; folder = parent)
        {
            if (string.Equals(folder.Name, "bin", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(parent.Name, "build", StringComparison.OrdinalIgnoreCase))
            {
                return Path.Combine(parent.FullName, "logs");
            }
        }

        return Path.Combine(localApplicationData, "FreeformHelper", "logs");
    }

    private static Exception? TryCreateDirectory(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            return null;
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            return ex;
        }
    }

    private static LogLevel ResolveMinimumLevel(string? levelName)
    {
        if (!string.IsNullOrWhiteSpace(levelName))
        {
            var match = _supportedLevels.FirstOrDefault(level =>
                string.Equals(level.Name, levelName, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }

        return LogLevel.Info;
    }

    private static LogLevel DetectCurrentMinimumLevel()
    {
        var configuration = LogManager.Configuration;
        if (configuration is null)
        {
            return LogLevel.Info;
        }

        LogLevel? minimum = null;
        foreach (var rule in configuration.LoggingRules)
        {
            foreach (var level in _supportedLevels)
            {
                if (!rule.IsLoggingEnabledForLevel(level))
                {
                    continue;
                }

                minimum = minimum is null || level.Ordinal < minimum.Ordinal
                    ? level
                    : minimum;
                break;
            }
        }

        return minimum ?? LogLevel.Info;
    }
}
