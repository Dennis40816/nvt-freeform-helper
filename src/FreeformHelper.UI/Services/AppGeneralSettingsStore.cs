using System.Text.Json;
using FreeformHelper.Application.Services;
using FreeformHelper.Infrastructure.Project;
using NLog;
using Nvt.Core.Hosting;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Persists app-level general settings (cross-project defaults) between app runs.
/// Layer priority: Project file settings > App general settings > Built-in defaults.
/// </summary>
public sealed class AppGeneralSettingsStore
{
    public const string SettingsPathOverrideEnvironmentVariable = "FREEFORMHELPER_APP_GENERAL_SETTINGS_PATH";

    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;
    private readonly Func<string, string?>? _readTextOverride;
    private readonly Action<AppGeneralSettingsDocument>? _saveOverride;

    public AppGeneralSettingsStore(string? settingsPath = null)
    {
        _settingsPath = string.IsNullOrWhiteSpace(settingsPath)
            ? BuildDefaultSettingsPath()
            : settingsPath;
    }

    /// <summary>
    /// Creates a store whose file read and file write are replaced, so a test can script what they return or throw
    /// without a disk.
    /// </summary>
    /// <param name="settingsPath">The settings path, or null for the default path.</param>
    /// <param name="readTextOverride">Returns the file text, or null when the file does not exist.</param>
    /// <param name="saveOverride">Receives the document instead of the file write.</param>
    internal AppGeneralSettingsStore(
        string? settingsPath,
        Func<string, string?>? readTextOverride,
        Action<AppGeneralSettingsDocument>? saveOverride)
        : this(settingsPath)
    {
        _readTextOverride = readTextOverride;
        _saveOverride = saveOverride;
    }

    public string SettingsPath => _settingsPath;

    public AppGeneralSettingsDocument? TryLoad()
    {
        try
        {
            var json = _readTextOverride is null ? AppGeneralSettingsFile.Read(_settingsPath) : _readTextOverride(_settingsPath);
            return AppGeneralSettingsCodec.ParseDocument(json, _jsonOptions);
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            if (AppGeneralSettingsFile.TryBackUpCorrupt(_settingsPath, ex, isFileRead: _readTextOverride is null) != CorruptBackupResult.NotCorrupt)
            {
                return null;
            }

            _logger.Warn(ex, "Failed to load app general settings from '{0}'.", _settingsPath);
            return null;
        }
    }

    public void Save(AppGeneralSettingsDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (_saveOverride is not null)
        {
            _saveOverride(document);
            return;
        }

        document.SchemaVersion = AppGeneralSettingsDocument.CurrentSchemaVersion;
        document.SavedAtUtc = TimeProvider.System.GetUtcNow();
        var json = JsonSerializer.Serialize(document, _jsonOptions);
        EnsureInvalidOriginalIsPreserved();
        AppGeneralSettingsFile.WriteAtomically(_settingsPath, json);
    }

    // Copies with the options of the settings file, so the copy holds what a save and a load keep.
    internal static UiViewSnapshot CopyView(UiViewSnapshot view) => AppGeneralSettingsCodec.CopyView(view, _jsonOptions);

    // A damaged file is replaced only after a backup of it exists. If the backup fails, the save fails.
    private void EnsureInvalidOriginalIsPreserved()
    {
        try
        {
            AppGeneralSettingsCodec.ParseDocument(AppGeneralSettingsFile.Read(_settingsPath), _jsonOptions);
        }
        catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))
        {
            if (AppGeneralSettingsFile.TryBackUpCorrupt(_settingsPath, ex, isFileRead: true) == CorruptBackupResult.Failed)
            {
                throw new IOException($"The invalid app general settings in '{_settingsPath}' could not be backed up, so they were not overwritten.", ex);
            }
        }
    }

    private static string BuildDefaultSettingsPath()
    {
        var overridePath = HostEnvironment.GetVariable(SettingsPathOverrideEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            return ExpandOverridePathTemplate(overridePath.Trim());
        }

        var appDataRoot = KnownFolders.GetLocalApplicationData();
        var appDir = Path.Combine(appDataRoot, "FreeformHelper");
        return Path.Combine(appDir, "app-general-settings.json");
    }

    private static string ExpandOverridePathTemplate(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        var resolved = path
            .Replace("{pid}", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            .Replace("{guid}", Guid.NewGuid().ToString("N"), StringComparison.OrdinalIgnoreCase);
        return resolved;
    }
}
