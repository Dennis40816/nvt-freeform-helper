// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Geometry;
using Nvt.Core.IO;

namespace FreeformHelper.UI.Services;

/// <summary>Renders and writes planned layer images in job order.</summary>
public static class LayerImageFileWriter
{
    /// <summary>Writes the chosen path for one job, or sibling stem files for several jobs.</summary>
    /// <remarks>Failures propagate unchanged; files written by earlier jobs remain on disk.</remarks>
    public static async Task<IReadOnlyList<string>> WriteAsync(
        IReadOnlyList<LayerImageOutputJob> jobs,
        Func<string, LayerImageLayer> readLayer,
        LayerImageSize size,
        decimal lineWidthPixels,
        bool useDarkTheme,
        LayerImageFileEncoding encoding,
        string chosenPath)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(readLayer);
        ArgumentNullException.ThrowIfNull(size);
        ArgumentNullException.ThrowIfNull(encoding);
        ArgumentException.ThrowIfNullOrWhiteSpace(chosenPath);
        string extension = "." + encoding.Extension;
        string? directory = Path.GetDirectoryName(chosenPath);
        string folder = string.IsNullOrEmpty(directory) ? "." : directory;
        var destinations = LayerImageOutputPaths.Resolve(jobs, folder, extension, chosenPath, File.Exists);
        var reserved = new HashSet<string>(destinations, StringComparer.OrdinalIgnoreCase);
        LayerImageLayer[][] layersByJob = jobs.Select(job => job.Layers
            .Select(readLayer).ToArray()).ToArray();
        Rect2 bounds = LayerImageRenderer.ComputeBounds(layersByJob.SelectMany(layers => layers).ToArray());
        var writtenPaths = new List<string>(jobs.Count);
        for (int index = 0; index < jobs.Count; index++)
        {
            string path = destinations[index];
            var request = LayerImageRenderRequest.FromSize(layersByJob[index], size, lineWidthPixels, useDarkTheme);
            using var bitmap = LayerImageRenderer.RenderCore(request, bounds, CancellationToken.None);
            using var encoded = new MemoryStream();
            encoding.Encode(bitmap, encoded);
            if (jobs.Count == 1)
            {
                await AtomicOutput.WriteBytesAsync(path, encoded.GetBuffer().AsMemory(0, (int)encoded.Length)).ConfigureAwait(false);
            }
            else
            {
                Directory.CreateDirectory(folder);
                using var stream = OpenSibling(ref path, jobs[index].FileStem, folder, extension, reserved);
                encoded.WriteTo(stream);
            }

            writtenPaths.Add(path);
        }

        return writtenPaths.AsReadOnly();
    }

    // If a file appeared after the names were chosen, try the next free numbered name.
    private static FileStream OpenSibling(
        ref string path,
        string stem,
        string folder,
        string extension,
        HashSet<string> reserved)
    {
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            }
            catch (IOException) when (File.Exists(path))
            {
                path = LayerImageOutputPaths.NextFree(folder, stem, extension, reserved, File.Exists);
                reserved.Add(path);
            }
        }
    }
}
