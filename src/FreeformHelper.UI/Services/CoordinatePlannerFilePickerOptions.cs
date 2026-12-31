using Avalonia.Platform.Storage;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Builds the file picker options for the coordinate planner exports: the coordinate text files and the preview image.
/// The view only passes the options to the platform picker.
/// </summary>
internal static class CoordinatePlannerFilePickerOptions
{
    private static readonly string[] _pngFilePatterns = ["*.png"];
    private static readonly string[] _bmpFilePatterns = ["*.bmp"];

    public static FilePickerSaveOptions SaveTextExport(
        string title,
        string defaultExtension,
        string suggestedFileName,
        string fileTypeName,
        IReadOnlyList<string> patterns) => FilePickerOptionFactory.Save(
            title,
            defaultExtension,
            suggestedFileName,
            new FilePickerFileType(fileTypeName) { Patterns = patterns },
            FilePickerOptionFactory.AllFiles());

    public static FilePickerSaveOptions SaveCornerCircleImage(int pixelWidth, int pixelHeight) => SaveImage(
        "Export Corner Circle Image",
        string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"corner_circles_{pixelWidth}x{pixelHeight}.png"));

    public static FilePickerSaveOptions SavePreviewImage() =>
        SaveImage("Export Coordinate Preview", "coordinate_planner.png");

    private static FilePickerSaveOptions SaveImage(string title, string suggestedFileName) => FilePickerOptionFactory.Save(
        title,
        "png",
        suggestedFileName,
        new FilePickerFileType("PNG") { Patterns = _pngFilePatterns },
        new FilePickerFileType("BMP") { Patterns = _bmpFilePatterns },
        FilePickerOptionFactory.AllFiles());
}
