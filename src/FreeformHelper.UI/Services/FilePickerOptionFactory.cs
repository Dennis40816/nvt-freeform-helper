using Avalonia.Platform.Storage;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Builds the file picker options (title, default extension, suggested name and file type filters)
/// for every open and save dialog of the app. A view only passes the options to the platform picker.
/// </summary>
internal static class FilePickerOptionFactory
{
    private static readonly string[] _dxfFilePatterns = ["*.dxf"];
    private static readonly string[] _jsonFilePatterns = ["*.json"];
    private static readonly string[] _cFilePatterns = ["*.c"];
    private static readonly string[] _csvFilePatterns = ["*.csv"];
    private static readonly string[] _logFilePatterns = ["*.log"];
    private static readonly string[] _allFilesPatterns = ["*"];

    /// <summary>
    /// Builds <see cref="FilePickerOpenOptions"/> for opening a DXF file.
    /// </summary>
    public static FilePickerOpenOptions OpenDxf() => Open("Open DXF", "DXF", _dxfFilePatterns);

    /// <summary>
    /// Builds <see cref="FilePickerOpenOptions"/> for opening a project file.
    /// </summary>
    public static FilePickerOpenOptions OpenProject() =>
        Open("Open Project", "FreeformHelper Project", _jsonFilePatterns); // Custom project file extension.

    public static FilePickerOpenOptions OpenRegularVisibilityMask() =>
        Open("Import Regular Visibility Mask (SeeRegular.csv)", "CSV", _csvFilePatterns);

    public static FilePickerOpenOptions OpenDiffCsv() =>
        Open("Import Diff CSV", "CSV", _csvFilePatterns, allowMultiple: true);

    /// <summary>
    /// Builds <see cref="FilePickerSaveOptions"/> for saving a project file.
    /// </summary>
    public static FilePickerSaveOptions SaveProject() => Save(
        "Save Project",
        "json",
        "freeform_helper_project.json",
        new FilePickerFileType("FreeformHelper Project") { Patterns = _jsonFilePatterns });

    /// <summary>
    /// Builds <see cref="FilePickerSaveOptions"/> for saving the console log. It offers no "All files" entry.
    /// </summary>
    public static FilePickerSaveOptions SaveConsoleLog() => new()
    {
        Title = "Save console log",
        SuggestedFileName = "freeform-helper-console.log",
        DefaultExtension = "log",
        FileTypeChoices = new[] { new FilePickerFileType("Log file") { Patterns = _logFilePatterns } },
    };

    /// <summary>
    /// Builds <see cref="FilePickerSaveOptions"/> for notch table exports.
    /// </summary>
    /// <param name="baseName">The suggested base name for the file.</param>
    /// <param name="ext">The suggested file extension.</param>
    public static FilePickerSaveOptions SaveNotch(string baseName, string ext)
    {
        var normalizedExt = NormalizeNotchSaveExtension(ext);
        var primary = NotchFileTypeChoice(normalizedExt);
        var secondary = NotchFileTypeChoice(normalizedExt switch
        {
            "csv" => "c",
            "c" => "csv",
            _ => "csv",
        });

        return Save("Save Notch Table", normalizedExt, $"{baseName}.{normalizedExt}", primary, secondary);
    }

    private static FilePickerFileType NotchFileTypeChoice(string ext)
    {
        return ext.ToLowerInvariant() switch
        {
            "c" => new FilePickerFileType("C source (*.c)") { Patterns = _cFilePatterns },
            _ => new FilePickerFileType("CSV (*.csv)") { Patterns = _csvFilePatterns },
        };
    }

    private static string NormalizeNotchSaveExtension(string ext)
    {
        var normalized = NormalizeExtension(ext, "csv");
        return normalized switch
        {
            "c" => "c",
            _ => "csv",
        };
    }

    /// <summary>
    /// Builds <see cref="FilePickerSaveOptions"/> for generic exports such as DXF and images.
    /// </summary>
    /// <param name="baseName">The suggested base name for the file.</param>
    /// <param name="ext">The suggested file extension.</param>
    public static FilePickerSaveOptions SaveExport(string baseName, string ext)
    {
        var normalizedExt = NormalizeExtension(ext, "dat");
        var pattern = $"*.{normalizedExt}";
        var title = ResolveExportDialogTitle(normalizedExt);
        var typeDisplay = ResolveExportFileTypeDisplay(normalizedExt);

        return Save(
            title,
            normalizedExt,
            $"{baseName}.{normalizedExt}",
            new FilePickerFileType(typeDisplay) { Patterns = new[] { pattern } });
    }

    /// <summary>
    /// Builds save options that offer <paramref name="choices"/> in order, then "All files".
    /// </summary>
    public static FilePickerSaveOptions Save(
        string title,
        string defaultExtension,
        string suggestedFileName,
        params FilePickerFileType[] choices)
    {
        return new FilePickerSaveOptions
        {
            Title = title,
            DefaultExtension = defaultExtension,
            SuggestedFileName = suggestedFileName,
            FileTypeChoices = new List<FilePickerFileType>(choices) { AllFiles() },
        };
    }

    private static FilePickerOpenOptions Open(
        string title,
        string typeName,
        IReadOnlyList<string> patterns,
        bool allowMultiple = false)
    {
        return new FilePickerOpenOptions
        {
            AllowMultiple = allowMultiple,
            Title = title,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new FilePickerFileType(typeName) { Patterns = patterns },
                AllFiles(),
            },
        };
    }

    private static FilePickerFileType AllFiles() => new("All files") { Patterns = _allFilesPatterns };

    private static string ResolveExportDialogTitle(string ext)
    {
        return ext switch
        {
            "png" or "bmp" or "jpg" or "jpeg" => "Save Image",
            "dxf" => "Save DXF",
            _ => "Save Export File",
        };
    }

    private static string ResolveExportFileTypeDisplay(string ext)
    {
        return ext switch
        {
            "png" => "PNG image",
            "bmp" => "BMP image",
            "jpg" or "jpeg" => "JPG image",
            "dxf" => "DXF file",
            _ => $"{ext.ToUpperInvariant()} file",
        };
    }

    private static string NormalizeExtension(string ext, string fallback)
    {
        var trimmed = (ext ?? string.Empty).Trim();
        if (trimmed.StartsWith('.'))
        {
            trimmed = trimmed[1..];
        }

        return string.IsNullOrWhiteSpace(trimmed) ? fallback : trimmed.ToLowerInvariant();
    }
}
