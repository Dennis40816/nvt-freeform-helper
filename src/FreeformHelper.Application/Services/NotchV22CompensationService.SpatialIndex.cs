using System.Collections.Concurrent;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class NotchV22CompensationService
{
    public sealed class NotchV22BoundaryQueryContext
    {
        private const int MinCadCountForSpatialIndex = 64;
        private readonly IReadOnlyList<CadPad> _allCadPads;
        private readonly ConcurrentDictionary<int, IReadOnlyList<CadPad>> _blockingCadPadsByRegularIndex = new();
        private readonly ConcurrentDictionary<int, IReadOnlyList<CadPad>> _ownerCadPadsByRegularIndex = new();
        private readonly CadBoundsSpatialIndex? _cadBoundsIndex;

        internal NotchV22BoundaryQueryContext(
            IReadOnlyList<CadPad> allCadPads,
            double strictOverlapRatio)
        {
            _allCadPads = allCadPads;
            _cadBoundsIndex = allCadPads.Count >= MinCadCountForSpatialIndex
                ? new CadBoundsSpatialIndex(allCadPads)
                : null;
            StrictOverlapRatio = strictOverlapRatio;
        }

        public double StrictOverlapRatio { get; }

        public IReadOnlyList<CadPad> GetStrictOwnerCadPads(RegularPad regular)
        {
            return _ownerCadPadsByRegularIndex.GetOrAdd(regular.Index,
                _ => BuildIntersectingCadPads(regular, StrictOverlapRatio));
        }

        public CadPad[] GetBlockingCadPads(RegularPad regular, int currentCadPadId)
        {
            var cached = _blockingCadPadsByRegularIndex.GetOrAdd(regular.Index,
                _ => BuildIntersectingCadPads(regular, 0));

            return cached
                .Where(pad => pad.Id != currentCadPadId)
                .ToArray();
        }

        private CadPad[] BuildIntersectingCadPads(RegularPad regular, double overlapRatio)
        {
            var candidates = _cadBoundsIndex?.Query(regular.Bounds) ?? _allCadPads;
            var pads = new List<CadPad>();
            var seenPadIds = new HashSet<int>();
            foreach (var pad in candidates)
            {
                var overlap = PolygonOverlap.Measure(pad.Polygon, regular.Polygon);
                if (overlap.Intersection <= Math.Max(AreaEpsilon, overlap.ClipArea * overlapRatio))
                {
                    continue;
                }

                if (!seenPadIds.Add(pad.Id))
                {
                    continue;
                }

                pads.Add(pad);
            }

            pads.Sort(static (left, right) => left.Id.CompareTo(right.Id));
            return pads.ToArray();
        }
    }

    private readonly record struct StageBBoundaryContext(
        NotchV22BoundaryQueryContext Query, IReadOnlySet<int> RegularIndices);
}
