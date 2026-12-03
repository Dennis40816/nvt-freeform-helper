using System.Globalization;
using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.UI.Presentation;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    internal static string ResolveSuggestedNotchExportBaseName(string requestedBaseName, string extension, NotchTable table)
        => NotchExportText.ResolveSuggestedNotchExportBaseName(requestedBaseName, extension, table);

    private void ApplyNotchExportVersionSelection(NotchExportVersionOption selectedOption, string exportKind)
    {
        // "All versions" means keep current project settings as-is.
        if (!selectedOption.Value.HasValue)
        {
            return;
        }

        var version = selectedOption.Value.Value;
        var nextEnableV21 = version == NotchAlgorithmVersion.V21;
        var nextEnableV22 = version == NotchAlgorithmVersion.V22;
        if (!nextEnableV21 && !nextEnableV22)
        {
            return;
        }

        if (EnableV21 == nextEnableV21 &&
            EnableV22 == nextEnableV22)
        {
            return;
        }

        SetEnabledVersions(nextEnableV21, nextEnableV22);

        _logger.Info(
            CultureInfo.InvariantCulture,
            "{0} export stage 3 switched notch version scope to {1} (persist-on-save).",
            exportKind,
            selectedOption.Display);
    }

    // The version that stays on is set first: no observer sees both versions off,
    // and the guard on the last enabled version never rejects the change.
    private void SetEnabledVersions(bool enableV21, bool enableV22)
    {
        if (enableV21)
        {
            EnableV21 = true;
            EnableV22 = enableV22;
        }
        else
        {
            EnableV22 = enableV22;
            EnableV21 = false;
        }
    }

    private void PreviewNotchExportRowSelection(NotchTableRow row)
    {
        var cadIds = row.CadPadId.HasValue
            ? new[] { row.CadPadId.Value }
            : Array.Empty<int>();
        var regularIndices = row.RegularPadIndex >= 0
            ? new[] { row.RegularPadIndex }
            : Array.Empty<int>();

        TryLocateSelection(
            cadIds,
            regularIndices,
            focusSelection: true,
            notVisibleStatus: "Notch row preview target is not visible.",
            successStatusBuilder: (cadCount, regularCount) =>
                $"Notch row focused: CAD={cadCount}, REG={regularCount}.",
            minZoomOverride: NotchExportPreviewFocusMinZoom);
    }

    private static ProjectSettings CreateExportSettingsSnapshot(ProjectSettings source)
        => NotchComputationSettingsSnapshotFactory.Create(source);

}
