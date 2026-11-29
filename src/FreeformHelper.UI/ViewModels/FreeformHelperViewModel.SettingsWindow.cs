using FreeformHelper.Application.Settings;
using FreeformHelper.Infrastructure.Project;
using FreeformHelper.UI.Logging;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    public SettingsWindowViewModel CreateSettingsWindowViewModel()
    {
        var window = new SettingsWindowViewModel(this);
        window.ActiveAreaPixels.Load(ActiveAreaWidth, ActiveAreaHeight, ActiveAreaPixelsX, ActiveAreaPixelsY, _projectFile);
        window.MarkOpened();
        return window;
    }

    /// <summary>
    /// Checks that a settings window draft still belongs to the project that is loaded now.
    /// A draft of a replaced project is refused with a status message and nothing is applied.
    /// A draft that recorded no project (not made by <see cref="CreateSettingsWindowViewModel"/>) is accepted.
    /// </summary>
    /// <param name="draftProject">The project the draft recorded when it was created.</param>
    /// <returns><see langword="true"/> when the draft may be applied.</returns>
    internal bool TryAcceptSettingsWindowDraft(object? draftProject)
    {
        if (draftProject is null || ReferenceEquals(draftProject, _projectFile)) return true;

        SetStatus("Settings not saved: another project was loaded after this window opened. Reopen Settings to edit the current project.");
        return false;
    }

    internal void ApplySettingsWindowDraft(SettingsWindowViewModel draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (!IsProjectEditingEnabled) return;

        var changes = draft.OpeningSnapshot.PrepareApply(this)
            .Where(change => !change.IsPixel || ReferenceEquals(draft.ActiveAreaPixels.ProjectIdentity, _projectFile))
            .ToArray();
        var changedProperties = changes.Where(static change => !change.IsPixel)
            .Select(static change => change.Name).ToHashSet(StringComparer.Ordinal);
        using (_settingsSuppression.EnterSettingsLoading())
        {
            foreach (var change in changes.Where(static change => !change.IsPixel)) change.Apply();
        }
        if (changedProperties.Contains(nameof(SelectedLogLevelOption)))
        {
            var appliedLevelName = LoggingBootstrapper.ApplyMinimumLevel(SelectedLogLevelOption.Value);
            var normalized = LogLevelOptions.FirstOrDefault(o =>
                string.Equals(o.Value, appliedLevelName, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(normalized.Display) &&
                !normalized.Equals(SelectedLogLevelOption))
            {
                using (_settingsSuppression.EnterSettingsLoading())
                {
                    SelectedLogLevelOption = normalized;
                }
            }
        }
        if (changedProperties.Contains(nameof(CadOutputFwDiffIndexAnchorCadId)) &&
            !TryCommitCadOutputFwDiffIndexAnchorCadIdFromCurrentValue())
        {
            changedProperties.Remove(nameof(CadOutputFwDiffIndexAnchorCadId));
        }

        ApplySettingsWindowOrchestration(changedProperties);
        foreach (var change in changes.Where(static change => change.IsPixel)) change.Apply();

        return;
    }

    internal void ReplaceSettingsDraftChannels(IReadOnlyList<int> xChannels, IReadOnlyList<int> yChannels) =>
        _projectFile.Settings.Grid.ReplacePerIcChannels(xChannels, yChannels);

    internal void ResetAllSettingsToDefaults()
    {
        var defaultsSettings = new ProjectSettings();
        var defaultsUi = new ProjectUiSnapshot();

        _projectFile.Settings = defaultsSettings;
        _projectFile.UiSnapshot = defaultsUi;
        _projectFile.CadOutputFwDiffIndexAnchorCadPadByIc.Clear();
        _projectFile.CadOutputFwDiffIndexAnchorCadPadId = null;

        _appGeneralPersistence.SuppressPersistence = true;
        try
        {
            ApplyAppVisualPreferencesOnProjectLoad = true;
            LoadSettingsToUi(defaultsSettings);
            ApplyViewSnapshot(defaultsUi.View);
            ApplyImportSnapshot(defaultsUi.Import);
            RebuildCascadeSettings();
        }
        finally
        {
            _appGeneralPersistence.SuppressPersistence = false;
        }

        InvalidateNotchCompensationCache();
        InvalidateNotchValidationCache();
        HasUnsavedChanges = true;
        SetStatus("Settings reset to defaults.");
        _ = TriggerGridRebuildAsync(requestFit: true);

        PersistAppGeneralSettingsNow();
    }
}
