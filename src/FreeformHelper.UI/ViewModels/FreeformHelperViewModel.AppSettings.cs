using System.Globalization;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel : IAppGeneralPersistenceHost
{
    private readonly AppGeneralSettingsStore _appGeneralSettingsStore;
    private readonly AppGeneralPersistenceCoordinator _appGeneralPersistenceCoordinator;

    /// <summary>Gets the app general settings persistence owner for tests.</summary>
    internal AppGeneralPersistenceCoordinator AppGeneralPersistenceForTests => _appGeneralPersistenceCoordinator;

    private void SchedulePersistAppGeneralSettings() => _appGeneralPersistenceCoordinator.SchedulePersistAppGeneralSettings();

    internal void PersistAppGeneralSettingsNow(bool forceWhenDeferred = false) =>
        _appGeneralPersistenceCoordinator.PersistAppGeneralSettingsNow(forceWhenDeferred);

    bool IAppGeneralPersistenceHost.IsLoadingSettings => _isLoadingSettings;

    bool IAppGeneralPersistenceHost.ApplyAppVisualPreferencesOnProjectLoad
    {
        get => ApplyAppVisualPreferencesOnProjectLoad;
        set => ApplyAppVisualPreferencesOnProjectLoad = value;
    }

    IDisposable IAppGeneralPersistenceHost.EnterSettingsLoading() => _settingsSuppression.EnterSettingsLoading();

    AppGeneralSettingsDocument? IAppGeneralPersistenceHost.LoadAppGeneralSettings() => _appGeneralSettingsStore.TryLoad();

    void IAppGeneralPersistenceHost.SaveAppGeneralSettings(AppGeneralSettingsDocument document) => _appGeneralSettingsStore.Save(document);

    ProjectUiSnapshot IAppGeneralPersistenceHost.BuildUiSnapshot() => BuildUiSnapshot();

    void IAppGeneralPersistenceHost.ReplaceProjectUiSnapshot(ProjectUiSnapshot snapshot) => _projectFile.UiSnapshot = snapshot;

    void IAppGeneralPersistenceHost.ApplyViewSnapshot(UiViewSnapshot snapshot) =>
        ApplyViewSettings(snapshot, applyCalibration: false);

    void IAppGeneralPersistenceHost.ReportAppGeneralSettingsLoaded() =>
        _logger.Info(CultureInfo.InvariantCulture, "App general settings loaded: {0}", _appGeneralSettingsStore.SettingsPath);

    void IAppGeneralPersistenceHost.ReportAppGeneralSettingsPersisted() =>
        _logger.Debug(CultureInfo.InvariantCulture, "App general settings persisted: {0}", _appGeneralSettingsStore.SettingsPath);

    void IAppGeneralPersistenceHost.ReportAppGeneralPersistenceFailure(Exception exception) =>
        _logger.Warn(exception, "Persist app general settings failed.");

    void IAppGeneralPersistenceHost.ReportAppVisualPreferencesApplied() =>
        _logger.Info(CultureInfo.InvariantCulture, "Load project: app visual preferences layer applied.");
}
