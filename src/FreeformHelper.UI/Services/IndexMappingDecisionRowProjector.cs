using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Services;

internal static class IndexMappingDecisionRowProjector
{
    public static List<IndexMappingDecisionRowViewModel> Build(
        IReadOnlyList<IndexMappingReportIssueViewModel> issues,
        IReadOnlyList<IndexMappingMaskAuditRowViewModel> maskRows)
    {
        return issues
            .Select(IndexMappingDecisionRowViewModel.FromIssue)
            .Concat(maskRows
                .Where(row => row.IsDecisionRelevant)
                .Select(IndexMappingDecisionRowViewModel.FromMaskAudit))
            .ToList();
    }
}
