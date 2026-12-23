// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Reflection;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.Services;
using Xunit;

namespace FreeformHelper.Tests;

[Trait("Category", "Characterization")]
public sealed class AppGeneralPersistenceSnapshotCharacterizationTests
{
    [Fact]
    public void LoadCapturesBothSnapshotsBeforeApplyingSettingsAndIsolatesBothBoundaries()
    {
        using var host = new PersistenceHost
        {
            LoadDocument = new AppGeneralSettingsDocument
            {
                View = CreateView(112),
                Import = new UiImportSnapshot { OnlyClosedPolylines = false }
            }
        };
        var coordinator = new AppGeneralPersistenceCoordinator(host);
        host.EnteringSettingsLoading = () => AssertSnapshots(coordinator, 112, false);

        coordinator.TryApplyAppGeneralSettingsLayer();

        var applied = Assert.IsType<ProjectUiSnapshot>(host.AppliedProjectSnapshot);
        Assert.Equal(112d, applied.View.GlobalFontSizePercent);
        Assert.False(applied.Import.OnlyClosedPolylines);
        Assert.True(Assert.Single(applied.View.LayerSelections).IsSelected);
        host.LoadDocument.View.GlobalFontSizePercent = 128;
        host.LoadDocument.Import.OnlyClosedPolylines = true;
        Assert.Single(host.LoadDocument.View.LayerSelections).IsSelected = false;
        host.LoadDocument.View.LayerSelections.Add(new LayerSelectionSnapshot { Name = "EXTRA" });
        AssertSnapshots(coordinator, 112, false);
        Assert.True(Assert.Single(coordinator.Snapshot.View.LayerSelections).IsSelected);
        applied.View.GlobalFontSizePercent = 136;
        applied.Import.OnlyClosedPolylines = true;
        Assert.Single(applied.View.LayerSelections).IsSelected = false;
        applied.View.LayerSelections.Clear();
        AssertSnapshots(coordinator, 112, false);
        Assert.True(Assert.Single(coordinator.Snapshot.View.LayerSelections).IsSelected);
    }

    [Fact]
    public void SaveCapturesBothSnapshotsAfterTheWriteAndIsolatesBothBoundaries()
    {
        using var host = new PersistenceHost
        {
            UiSnapshot = new ProjectUiSnapshot
            {
                View = CreateView(112),
                Import = new UiImportSnapshot { OnlyClosedPolylines = false }
            }
        };
        var coordinator = new AppGeneralPersistenceCoordinator(host);
        coordinator.PersistAppGeneralSettingsNow();
        host.UiSnapshot.View.GlobalFontSizePercent = 128;
        host.Saving = document =>
        {
            AssertSnapshots(coordinator, 112, false);
            document.View.GlobalFontSizePercent = 136;
            document.Import.OnlyClosedPolylines = true;
            Assert.Single(document.View.LayerSelections).Name = "SAVED";
        };

        coordinator.PersistAppGeneralSettingsNow();

        AssertSnapshots(coordinator, 136, true);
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
        AssertSnapshots(coordinator, 136, true);
        Assert.Equal("SAVED", Assert.Single(coordinator.Snapshot.View.LayerSelections).Name);
    }

    [Fact]
    public void FailedSaveKeepsBothLoadedSnapshotsAndPendingChanges()
    {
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
        var coordinator = new AppGeneralPersistenceCoordinator(host);
        coordinator.TryApplyAppGeneralSettingsLayer();
        coordinator.HasDeferredChanges = true;

        coordinator.PersistAppGeneralSettingsNow();

        Assert.IsType<IOException>(host.Failure);
        AssertSnapshots(coordinator, 112, false);
        Assert.True(coordinator.HasDeferredChanges);
    }

    [Fact]
    public void VisualPreferencesReadTheLatestSnapshotAndReturnAnIsolatedView()
    {
        using var host = new PersistenceHost
        {
            LoadDocument = new AppGeneralSettingsDocument { View = CreateView(112) },
            UiSnapshot = new ProjectUiSnapshot { View = CreateView(136) }
        };
        var coordinator = new AppGeneralPersistenceCoordinator(host);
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

    [Fact]
    public void EveryViewValueSurvivesTheLoadSaveAndApplyBoundaries()
    {
        var expected = CreateViewWithoutDefaults();
        using var host = new PersistenceHost
        {
            LoadDocument = new AppGeneralSettingsDocument { View = expected },
            UiSnapshot = new ProjectUiSnapshot { View = expected }
        };
        var coordinator = new AppGeneralPersistenceCoordinator(host);

        coordinator.TryApplyAppGeneralSettingsLayer();
        AssertSameValues(expected, Assert.IsType<ProjectUiSnapshot>(host.AppliedProjectSnapshot).View);

        coordinator.TryApplyAppGeneralVisualPreferencesAfterProjectLoad();
        AssertSameValues(expected, Assert.IsType<UiViewSnapshot>(host.AppliedViewSnapshot));

        coordinator.PersistAppGeneralSettingsNow();
        AssertSameValues(expected, Assert.IsType<AppGeneralSettingsDocument>(host.SavedDocument).View);
        AssertSameValues(expected, coordinator.Snapshot.View);
    }

    [Fact]
    public void NonFiniteValuesAreKeptAsTheyAre()
    {
        using var host = new PersistenceHost
        {
            LoadDocument = new AppGeneralSettingsDocument
            {
                View = new UiViewSnapshot
                {
                    GlobalFontSizePercent = double.PositiveInfinity,
                    CadFillOpacity = double.NaN
                }
            }
        };

        new AppGeneralPersistenceCoordinator(host).TryApplyAppGeneralSettingsLayer();

        var applied = Assert.IsType<ProjectUiSnapshot>(host.AppliedProjectSnapshot).View;
        Assert.Equal(double.PositiveInfinity, applied.GlobalFontSizePercent);
        Assert.Equal(double.NaN, applied.CadFillOpacity);
    }

    // A view property of a new kind fails here, so a new list or object on the view cannot be shared unnoticed.
    private static UiViewSnapshot CreateViewWithoutDefaults()
    {
        var view = new UiViewSnapshot
        {
            LayerSelections =
            [
                new LayerSelectionSnapshot { Name = "APP", IsSelected = true },
                new LayerSelectionSnapshot { Name = "OFF", IsSelected = false }
            ]
        };
        foreach (var (property, index) in ScalarViewProperties().Select(static (property, index) => (property, index)))
        {
            object value = property.GetValue(view) switch
            {
                bool current => !current,
                int current => current + index + 1,
                double current => current + index + 0.1,
                string current => $"{current}-{property.Name}",
                _ => throw new InvalidOperationException($"No test value for {property.Name}.")
            };
            property.SetValue(view, value);
        }

        return view;
    }

    private static void AssertSameValues(UiViewSnapshot expected, UiViewSnapshot actual)
    {
        foreach (var property in ScalarViewProperties())
        {
            Assert.Equal(property.GetValue(expected), property.GetValue(actual));
        }

        Assert.Equal(
            expected.LayerSelections.Select(static layer => (layer.Name, layer.IsSelected)),
            actual.LayerSelections.Select(static layer => (layer.Name, layer.IsSelected)));
    }

    private static IEnumerable<PropertyInfo> ScalarViewProperties() =>
        typeof(UiViewSnapshot).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(static property => property.Name != nameof(UiViewSnapshot.LayerSelections));

    private static UiViewSnapshot CreateView(double fontSizePercent) => new()
    {
        GlobalFontSizePercent = fontSizePercent,
        LayerSelections = [new LayerSelectionSnapshot { Name = "APP", IsSelected = true }]
    };

    private static void AssertSnapshots(
        AppGeneralPersistenceCoordinator coordinator,
        double fontSizePercent,
        bool onlyClosedPolylines)
    {
        Assert.Equal(fontSizePercent, coordinator.Snapshot.View.GlobalFontSizePercent);
        Assert.Equal(onlyClosedPolylines, coordinator.Snapshot.Import.OnlyClosedPolylines);
    }

    private sealed class PersistenceHost : IAppGeneralPersistenceHost, IDisposable
    {
        public AppGeneralSettingsDocument? LoadDocument { get; init; }
        public ProjectUiSnapshot UiSnapshot { get; init; } = new();
        public Action? EnteringSettingsLoading { get; set; }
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
