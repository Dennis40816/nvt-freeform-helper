using FreeformHelper.Domain.Notch;

namespace FreeformHelper.Application.Services;

public sealed partial class NotchTableGenerator
{
    private static NotchToFullCoverageAudit BuildToFullCoverageAudit(
        IReadOnlyDictionary<(int IcIndex, int DiffIndex), List<V22CadCandidate>> candidatesByDiff,
        IReadOnlyList<NotchTableRow> canonicalRows,
        int nullValue)
    {
        if (candidatesByDiff.Count == 0)
        {
            return NotchToFullCoverageAudit.Empty;
        }

        var expectedTargetsByBucket = new Dictionary<(int IcIndex, int DiffIndex), Dictionary<int, HashSet<int>>>();
        foreach (var entry in candidatesByDiff)
        {
            Dictionary<int, HashSet<int>>? expectedTargets = null;
            foreach (var candidate in entry.Value)
            {
                foreach (var leg in candidate.Legs.Where(static leg => leg.HasToFullCoverage))
                {
                    expectedTargets ??= new Dictionary<int, HashSet<int>>();
                    if (!expectedTargets.TryGetValue(leg.TargetDiffIndex, out var cadPadIds))
                    {
                        cadPadIds = new HashSet<int>();
                        expectedTargets[leg.TargetDiffIndex] = cadPadIds;
                    }

                    cadPadIds.Add(candidate.CadPadId);
                }
            }

            if (expectedTargets is not null && expectedTargets.Count > 0)
            {
                expectedTargetsByBucket[entry.Key] = expectedTargets;
            }
        }

        if (expectedTargetsByBucket.Count == 0)
        {
            return NotchToFullCoverageAudit.Empty;
        }

        var expected = new List<NotchToFullCoverageGap>();
        foreach (var bucket in expectedTargetsByBucket
                     .OrderBy(static entry => entry.Key.IcIndex)
                     .ThenBy(static entry => entry.Key.DiffIndex))
        {
            foreach (var target in bucket.Value.OrderBy(static entry => entry.Key))
            {
                expected.Add(new NotchToFullCoverageGap(
                    bucket.Key.IcIndex,
                    bucket.Key.DiffIndex,
                    target.Key,
                    target.Value.OrderBy(static cadPadId => cadPadId).ToArray()));
            }
        }

        return NotchExportRowSelectionPolicy.EvaluateCoverage(
            expectedTargetsByBucket.Count, expected, canonicalRows, nullValue);
    }
}
