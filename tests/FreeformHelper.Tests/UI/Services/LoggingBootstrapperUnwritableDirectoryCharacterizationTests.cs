// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Logging;
using NLog;
using NLog.Common;
using Xunit;

namespace FreeformHelper.Tests;

[CollectionDefinition("AppContextBaseDirectorySerial", DisableParallelization = true)]
public sealed class AppContextBaseDirectoryCollectionDefinition;

/// <summary>
/// Covers where the logs go and what logging setup does when that folder cannot be created (issue #64,
/// inventory finding SHELL-D06). <c>Program.Main</c> calls <c>Configure</c> before it registers the exception
/// handlers, so a failure there would end the process with no window.
/// </summary>
[Collection("AppContextBaseDirectorySerial")]
public sealed class LoggingBootstrapperUnwritableDirectoryCharacterizationTests
{
    [Fact]
    public void Configure_LogDirectoryCannotBeCreated_StillConfiguresLogging()
    {
        var root = TestFiles.CreateTempDirectory();
        var previousConfiguration = LogManager.Configuration;
        var previousInternalLogFile = InternalLogger.LogFile;
        try
        {
            // A file where the product folder belongs blocks the log folder.
            var blockingEntry = Path.Combine(root.FullName, "FreeformHelper");
            File.Create(blockingEntry).Dispose();
            var baseDirectory = Path.Combine(root.FullName, "delivered") + Path.DirectorySeparatorChar;

            var failure = Record.Exception(() => LoggingBootstrapper.Configure(baseDirectory, root.FullName));

            Assert.Null(failure);
            Assert.NotNull(LogManager.Configuration);
            Assert.True(File.Exists(blockingEntry));
        }
        finally
        {
            GlobalDiagnosticsContext.Remove("logDir");
            InternalLogger.LogFile = previousInternalLogFile;
            LogManager.Configuration = previousConfiguration;
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void Configure_DeliveredCopy_PointsNLogAtTheChosenFolder()
    {
        var root = TestFiles.CreateTempDirectory();
        var previousConfiguration = LogManager.Configuration;
        var previousInternalLogFile = InternalLogger.LogFile;
        try
        {
            var baseDirectory = Path.Combine(root.FullName, "delivered") + Path.DirectorySeparatorChar;
            var expected = Path.Combine(root.FullName, "FreeformHelper", "logs");

            LoggingBootstrapper.Configure(baseDirectory, root.FullName);

            Assert.True(Directory.Exists(expected));
            Assert.Equal(expected, GlobalDiagnosticsContext.Get("logDir", CultureInfo.InvariantCulture));
            Assert.Equal(Path.Combine(expected, "nlog-internal.log"), InternalLogger.LogFile);
        }
        finally
        {
            GlobalDiagnosticsContext.Remove("logDir");
            InternalLogger.LogFile = previousInternalLogFile;
            LogManager.Configuration = previousConfiguration;
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolveLogDirectory_DeliveredCopy_UsesTheLocalApplicationData()
    {
        var root = TestFiles.NewTempFilePath("delivered-", string.Empty);
        var baseDirectory = Path.Combine(root, "Downloads", "package", "package") + Path.DirectorySeparatorChar;
        var localApplicationData = Path.Combine(root, "local");

        var logDirectory = LoggingBootstrapper.ResolveLogDirectory(baseDirectory, localApplicationData);

        Assert.Equal(Path.Combine(localApplicationData, "FreeformHelper", "logs"), logDirectory);
    }

    [Theory]
    [InlineData("")]
    [InlineData("win-x64")]
    public void ResolveLogDirectory_RepositoryBuild_KeepsTheRepositoryLogFolder(string runtime)
    {
        var root = TestFiles.NewTempFilePath("repo-", string.Empty);
        var build = Path.Combine(root, "build");
        var baseDirectory = Path.Combine(build, "bin", "FreeformHelper.UI", "Debug", "net10.0", runtime)
            .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

        var logDirectory = LoggingBootstrapper.ResolveLogDirectory(baseDirectory, root);

        Assert.Equal(Path.Combine(build, "logs"), logDirectory);
    }
}
