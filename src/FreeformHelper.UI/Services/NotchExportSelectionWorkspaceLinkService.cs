using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Services;

internal static class NotchExportSelectionWorkspaceLinkService
{
    public static NotchExportSelectionWorkspaceLinkSnapshot Build(
        IReadOnlyList<NotchExportRowItemViewModel> visibleRows,
        IReadOnlyList<int> workspaceCadIds,
        IReadOnlyList<int> workspaceRegularIndices,
        NotchExportRowItemViewModel? selectedRow,
        NotchExportProjectionCounts counts)
    {
        IReadOnlyList<NotchExportRowItemViewModel> linkedRows = NotchExportSelectionProjectionBuilder.BuildWorkspaceLinkedRows(
            visibleRows, workspaceCadIds, workspaceRegularIndices, counts);
        return new NotchExportSelectionWorkspaceLinkSnapshot(linkedRows, linkedRows.Count > 0 ? linkedRows[0] : selectedRow);
    }
}

internal sealed record NotchExportSelectionWorkspaceLinkSnapshot(
    IReadOnlyList<NotchExportRowItemViewModel> LinkedRows,
    NotchExportRowItemViewModel? PreferredSelectedRow);
