using System.Collections.Concurrent;
using System.Collections.Frozen;
using FreeformHelper.Domain.Geometry;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class NotchV22CompensationService
{
    /// <summary>Finds the CAD pads that intersect a regular pad. Results are cached by regular pad index, so use one instance with one regular grid. The caches are concurrent.</summary>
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

        /// <summary>Fraction of the regular pad area that an overlap must exceed for a CAD pad to count as an owner.</summary>
        public double StrictOverlapRatio { get; }

        /// <summary>Gets the CAD pads whose overlap with the bounds of a regular pad exceeds the strict threshold.</summary>
        /// <param name="regular">Regular pad to query.</param>
        /// <returns>CAD pads with distinct IDs, ordered by ID.</returns>
        public IReadOnlyList<CadPad> GetStrictOwnerCadPads(RegularPad regular)
        {
            return _ownerCadPadsByRegularIndex.GetOrAdd(regular.Index, _ =>
            {
                var threshold = Math.Max(AreaEpsilon, regular.Area * StrictOverlapRatio);
                return BuildIntersectingCadPads(regular, threshold);
            });
        }

        /// <summary>Gets the other CAD pads that intersect the bounds of a regular pad by more than a tiny area, without the strict threshold.</summary>
        /// <param name="regular">Regular pad to query.</param>
        /// <param name="currentCadPadId">ID of the CAD pad to leave out.</param>
        /// <returns>A new array of CAD pads, ordered by ID.</returns>
        public CadPad[] GetBlockingCadPads(RegularPad regular, int currentCadPadId)
        {
            var cached = _blockingCadPadsByRegularIndex.GetOrAdd(regular.Index, _ =>
            {
                return BuildIntersectingCadPads(regular, AreaEpsilon);
            });

            return cached
                .Where(pad => pad.Id != currentCadPadId)
                .ToArray();
        }

        private CadPad[] BuildIntersectingCadPads(RegularPad regular, double areaThreshold)
        {
            var candidates = _cadBoundsIndex?.Query(regular.Bounds) ?? _allCadPads;
            var pads = new List<CadPad>();
            var seenPadIds = new HashSet<int>();
            foreach (var pad in candidates)
            {
                if (Polygon2.IntersectionAreaWithRect(pad.Polygon, regular.Bounds) <= areaThreshold)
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

    private sealed class StageBBoundaryContext
    {
        private readonly FrozenSet<int> _effectiveBoundaryRegularIndices;

        public StageBBoundaryContext(
            NotchV22BoundaryQueryContext boundaryQueryContext,
            IEnumerable<int> effectiveBoundaryRegularIndices)
        {
            BoundaryQueryContext = boundaryQueryContext ?? throw new ArgumentNullException(nameof(boundaryQueryContext));
            _effectiveBoundaryRegularIndices = effectiveBoundaryRegularIndices.ToFrozenSet();
        }

        private NotchV22BoundaryQueryContext BoundaryQueryContext { get; }

        public double StrictOverlapRatio => BoundaryQueryContext.StrictOverlapRatio;

        public FrozenSet<int> EffectiveBoundaryRegularIndices => _effectiveBoundaryRegularIndices;

        public IReadOnlyList<CadPad> GetStrictOwnerCadPads(RegularPad regular)
        {
            return BoundaryQueryContext.GetStrictOwnerCadPads(regular);
        }

        public CadPad[] GetBlockingCadPads(RegularPad regular, int currentCadPadId)
        {
            return BoundaryQueryContext.GetBlockingCadPads(regular, currentCadPadId);
        }
    }
}
