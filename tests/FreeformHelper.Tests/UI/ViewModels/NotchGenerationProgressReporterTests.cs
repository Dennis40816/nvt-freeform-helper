// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.Presentation;
using Nvt.Core.TestSupport;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed class NotchGenerationProgressReporterTests
{
    [global::Avalonia.Headless.XUnit.AvaloniaFact]
    public void FirstNonFinalUpdateIsPublishedAtTimestampZero()
    {
        using var dispatch = new NotchGenerationTestContext();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var published = new List<NotchGenerationProgress>();
        var reporter = NotchGenerationProgressReporter.Create(static () => true, published.Add, clock);
        var progress = new NotchGenerationProgress(1, 4, 1, null, null);

        reporter.Report(progress);
        Assert.Empty(published);
        dispatch.Drain();

        Assert.Equal([progress], published);
    }

    [global::Avalonia.Headless.XUnit.AvaloniaFact]
    public void FinalUpdateBypassesThrottle()
    {
        using var dispatch = new NotchGenerationTestContext();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var published = new List<NotchGenerationProgress>();
        var reporter = NotchGenerationProgressReporter.Create(static () => true, published.Add, clock);
        var partial = new NotchGenerationProgress(1, 4, 1, null, null);
        var final = new NotchGenerationProgress(4, 4, 3, null, null, "Scan CAD", 1, 3);

        reporter.Report(partial);
        reporter.Report(final);
        dispatch.Drain();

        Assert.Equal([partial, final], published);
    }

    [global::Avalonia.Headless.XUnit.AvaloniaFact]
    public void IndependentReportersPublishTheirOwnFirstUpdate()
    {
        using var dispatch = new NotchGenerationTestContext();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var exportUpdates = new List<NotchGenerationProgress>();
        var step5Updates = new List<NotchGenerationProgress>();
        var export = NotchGenerationProgressReporter.Create(static () => true, exportUpdates.Add, clock);
        var step5 = NotchGenerationProgressReporter.Create(static () => true, step5Updates.Add, clock);
        var progress = new NotchGenerationProgress(1, 4, 1, null, null);

        export.Report(progress);
        step5.Report(progress);
        dispatch.Drain();

        Assert.Equal([progress], exportUpdates);
        Assert.Equal([progress], step5Updates);
    }

    [global::Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData(1)]
    [InlineData(4)]
    public void StaleUpdateDoesNotPublish(int processed)
    {
        using var dispatch = new NotchGenerationTestContext();
        var published = new List<NotchGenerationProgress>();
        var reporter = NotchGenerationProgressReporter.Create(static () => false, published.Add,
            new ManualTimeProvider(DateTimeOffset.UnixEpoch));

        reporter.Report(new NotchGenerationProgress(processed, 4, 1, null, null));
        dispatch.Drain();

        Assert.Empty(published);
    }

    [global::Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData(1)]
    [InlineData(4)]
    public void CurrentnessIsRecheckedAfterPosting(int processed)
    {
        using var dispatch = new NotchGenerationTestContext();
        var published = new List<NotchGenerationProgress>();
        bool current = true;
        var reporter = NotchGenerationProgressReporter.Create(() => current, published.Add,
            new ManualTimeProvider(DateTimeOffset.UnixEpoch));

        reporter.Report(new NotchGenerationProgress(processed, 4, 1, null, null));
        current = false;
        dispatch.Drain();

        Assert.Empty(published);
    }

    [global::Avalonia.Headless.XUnit.AvaloniaTheory]
    [InlineData(0, 0, false)]
    [InlineData(1, 0, true)]
    [InlineData(0, -4, false)]
    [InlineData(1, -4, true)]
    [InlineData(-2, 4, false)]
    [InlineData(9, 4, true)]
    public void FinalDetectionNormalizesTotalAndProcessedCounts(int processed, int total, bool expected)
    {
        using var dispatch = new NotchGenerationTestContext();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var published = new List<NotchGenerationProgress>();
        var reporter = NotchGenerationProgressReporter.Create(static () => true, published.Add, clock);
        reporter.Report(new NotchGenerationProgress(1, 4, 1, null, null));
        dispatch.Drain();
        published.Clear();

        reporter.Report(new NotchGenerationProgress(processed, total, 3, null, null));
        dispatch.Drain();

        Assert.Equal(expected, published.Count == 1);
    }
}
