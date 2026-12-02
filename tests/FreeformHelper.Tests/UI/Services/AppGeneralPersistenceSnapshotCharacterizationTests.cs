// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Trait("Category", "Characterization")]
public sealed class AppGeneralPersistenceSnapshotCharacterizationTests
{
    [Fact]
    public void LoadCapturesBothSnapshotsBeforeApplyingSettingsAndIsolatesBothBoundaries()
    {
        var state = new FreeformHelperViewModel.AppGeneralPersistenceState();
        using var host = new PersistenceHost
        {
            LoadDocument = new AppGeneralSettingsDocument
            {
                View = CreateView(112),
                Import = new UiImportSnapshot { OnlyClosedPolylines = false }
            },
            EnteringSettingsLoading = () => AssertSnapshots(state, 112, false)
        };
        var coordinator = new AppGeneralPersistenceCoordinator(host, state);

        coordinator.TryApplyAppGeneralSettingsLayer();

        var applied = Assert.IsType<ProjectUiSnapshot>(host.AppliedProjectSnapshot);
        Assert.Equal(112d, applied.View.GlobalFontSizePercent);
        Assert.False(applied.Import.OnlyClosedPolylines);
        Assert.True(Assert.Single(applied.View.LayerSelections).IsSelected);
        host.LoadDocument.View.GlobalFontSizePercent = 128;
        host.LoadDocument.Import.OnlyClosedPolylines = true;
        Assert.Single(host.LoadDocument.View.LayerSelections).IsSelected = false;
        host.LoadDocument.View.LayerSelections.Add(new LayerSelectionSnapshot { Name = "EXTRA" });
        AssertSnapshots(state, 112, false);
        Assert.True(Assert.Single(state.Snapshot.View.LayerSelections).IsSelected);
        applied.View.GlobalFontSizePercent = 136;
        applied.Import.OnlyClosedPolylines = true;
        Assert.Single(applied.View.LayerSelections).IsSelected = false;
        applied.View.LayerSelections.Clear();
        AssertSnapshots(state, 112, false);
        Assert.True(Assert.Single(state.Snapshot.View.LayerSelections).IsSelected);
    }

    [Fact]
    public void SaveCapturesBothSnapshotsAfterTheWriteAndIsolatesBothBoundaries()
    {
        var state = new FreeformHelperViewModel.AppGeneralPersistenceState();
        using var host = new PersistenceHost
        {
            UiSnapshot = new ProjectUiSnapshot
            {
                View = CreateView(112),
                Import = new UiImportSnapshot { OnlyClosedPolylines = false }
            }
        };
        var coordinator = new AppGeneralPersistenceCoordinator(host, state);
        coordinator.PersistAppGeneralSettingsNow();
        host.UiSnapshot.View.GlobalFontSizePercent = 128;
        host.Saving = document =>
        {
            AssertSnapshots(state, 112, false);
            document.View.GlobalFontSizePercent = 136;
            document.Import.OnlyClosedPolylines = true;
            Assert.Single(document.View.LayerSelections).Name = "SAVED";
        };

        coordinator.PersistAppGeneralSettingsNow();

        AssertSnapshots(state, 136, true);
        Assert.Equal(128d, host.UiSnapshot.View.GlobalFontSizePercent);
        Assert.False(host.UiSnapshot.Import.OnlyClosedPolylines);
        Assert.Equal("APP", Assert.Single(host.UiSnapshot.View.LayerSelections).Name);
        host.UiSnapshot.View.GlobalFontSizePercent = 144;
        host.UiSnapshot.Import.OnlyClosedPolylines = true;
        host.UiSnapshot.View.LayerSelections.Clear();
        var saved = Assert.IsType<AppGeneralSettingsDocument>(host.SavedDocument);
        saved.View.GlobalFontSizePercent = 160;
        saved.Import.OnlyClosedPolylines = false;
        Assert.Single(saved.View.LayerSelections).Name = "CHANGED";
        saved.View.LayerSelections.Clear();
        AssertSnapshots(state, 136, true);
        Assert.Equal("SAVED", Assert.Single(state.Snapshot.View.LayerSelections).Name);
    }

    [Fact]
    public void FailedSaveKeepsBothLoadedSnapshotsAndPendingChanges()
    {
        var state = new FreeformHelperViewModel.AppGeneralPersistenceState();
        using var host = new PersistenceHost
        {
            LoadDocument = new AppGeneralSettingsDocument
            {
                View = CreateView(112),
                Import = new UiImportSnapshot { OnlyClosedPolylines = false }
            },
            UiSnapshot = new ProjectUiSnapshot
            {
                View = CreateView(136),
                Import = new UiImportSnapshot { OnlyClosedPolylines = true }
            },
            Saving = _ => throw new IOException("App settings write failed.")
        };
        var coordinator = new AppGeneralPersistenceCoordinator(host, state);
        coordinator.TryApplyAppGeneralSettingsLayer();
        state.HasDeferredChanges = true;

        coordinator.PersistAppGeneralSettingsNow();

        Assert.IsType<IOException>(host.Failure);
        AssertSnapshots(state, 112, false);
        Assert.True(state.HasDeferredChanges);
    }

    [Fact]
    public void VisualPreferencesReadTheLatestSnapshotAndReturnAnIsolatedView()
    {
        var state = new FreeformHelperViewModel.AppGeneralPersistenceState();
        using var host = new PersistenceHost
        {
            LoadDocument = new AppGeneralSettingsDocument { View = CreateView(112) },
            UiSnapshot = new ProjectUiSnapshot { View = CreateView(136) }
        };
        var coordinator = new AppGeneralPersistenceCoordinator(host, state);
        coordinator.TryApplyAppGeneralSettingsLayer();
        coordinator.TryApplyAppGeneralVisualPreferencesAfterProjectLoad();
        var first = Assert.IsType<UiViewSnapshot>(host.AppliedViewSnapshot);
        Assert.Equal(112d, first.GlobalFontSizePercent);
        first.GlobalFontSizePercent = 128;
        Assert.Single(first.LayerSelections).IsSelected = false;
        first.LayerSelections.Clear();

        coordinator.TryApplyAppGeneralVisualPreferencesAfterProjectLoad();

        var second = Assert.IsType<UiViewSnapshot>(host.AppliedViewSnapshot);
        Assert.Equal(112d, second.GlobalFontSizePercent);
        Assert.True(Assert.Single(second.LayerSelections).IsSelected);
        coordinator.PersistAppGeneralSettingsNow();
        coordinator.TryApplyAppGeneralVisualPreferencesAfterProjectLoad();
        Assert.Equal(136d, Assert.IsType<UiViewSnapshot>(host.AppliedViewSnapshot).GlobalFontSizePercent);
    }

    private static UiViewSnapshot CreateView(double fontSizePercent) => new()
    {
        GlobalFontSizePercent = fontSizePercent,
        LayerSelections = [new LayerSelectionSnapshot { Name = "APP", IsSelected = true }]
    };

    private static void AssertSnapshots(
        FreeformHelperViewModel.AppGeneralPersistenceState state,
        double fontSizePercent,
        bool onlyClosedPolylines)
    {
        Assert.Equal(fontSizePercent, state.Snapshot.View.GlobalFontSizePercent);
        Assert.Equal(onlyClosedPolylines, state.Snapshot.Import.OnlyClosedPolylines);
    }

    private sealed class PersistenceHost : IAppGeneralPersistenceHost, IDisposable
    {
        public AppGeneralSettingsDocument? LoadDocument { get; init; }
        public ProjectUiSnapshot UiSnapshot { get; init; } = new();
        public Action? EnteringSettingsLoading { get; init; }
        public Action<AppGeneralSettingsDocument>? Saving { get; set; }
        public AppGeneralSettingsDocument? SavedDocument { get; private set; }
        public ProjectUiSnapshot? AppliedProjectSnapshot { get; private set; }
        public UiViewSnapshot? AppliedViewSnapshot { get; private set; }
        public Exception? Failure { get; private set; }
        public bool IsLoadingSettings => false;
        public bool ApplyAppVisualPreferencesOnProjectLoad { get; set; } = true;

        public AppGeneralSettingsDocument? LoadAppGeneralSettings() => LoadDocument;

        public void SaveAppGeneralSettings(AppGeneralSettingsDocument document)
        {
            Saving?.Invoke(document);
            SavedDocument = document;
        }

        public IDisposable EnterSettingsLoading()
        {
            EnteringSettingsLoading?.Invoke();
            return this;
        }

        public ProjectUiSnapshot BuildUiSnapshot() => UiSnapshot;
        public void ReplaceProjectUiSnapshot(ProjectUiSnapshot snapshot) => AppliedProjectSnapshot = snapshot;
        public void ApplyViewSnapshot(UiViewSnapshot snapshot) => AppliedViewSnapshot = snapshot;
        public void ReportAppGeneralPersistenceFailure(Exception exception) => Failure = exception;
        public void ReportAppGeneralSettingsLoaded() { }
        public void ReportAppGeneralSettingsPersisted() { }
        public void ReportAppVisualPreferencesApplied() { }
        public void Dispose() { }
    }
}
