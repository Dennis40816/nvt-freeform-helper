// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels;

internal delegate bool TryGetCadIcIndexDelegate(int cadPadId, out int icIndex);

internal sealed class NotchComputationInputs
{
    private static readonly IComparer<CadPad> _byId = Comparer<CadPad>.Create(static (a, b) => a.Id.CompareTo(b.Id));
    private readonly Dictionary<int, Pool> _byIc = [];
    private readonly Dictionary<int, CadPad> _visibleById;
    private readonly Pool _visible;
    private readonly RegularGrid? _grid;
    private readonly TryGetCadIcIndexDelegate _tryGetCadIcIndex;
    private readonly Counts _counts;
    private (string Grid, string Active)? _panelSignatures;
    private IReadOnlySet<int>? _boundaryIndices;

    internal NotchComputationInputs(IReadOnlyList<CadPad> source, Func<int, bool> hidden,
        RegularGrid? grid, TryGetCadIcIndexDelegate tryGetCadIcIndex, Counts counts)
    {
        _grid = grid;
        _tryGetCadIcIndex = tryGetCadIcIndex;
        _counts = counts;
        counts.Sorts++;
        _visible = new Pool(source.Where(pad => !hidden(pad.Id)).OrderBy(static pad => pad.Id).ToList(), this);
        _visibleById = _visible.Pads.ToDictionary(static pad => pad.Id);
    }

    internal CadPad? FindTarget(int id, IReadOnlyList<CadPad> source)
    {
        return _visibleById.GetValueOrDefault(id) ?? source.FirstOrDefault(pad => pad.Id == id);
    }

    internal Pool SelectPool(int? targetId)
    {
        if (_grid is null || targetId is not int id || !_tryGetCadIcIndex(id, out int ic))
        {
            return _visible;
        }

        if (!_byIc.TryGetValue(ic, out Pool? pool))
        {
            var pads = new List<CadPad>();
            foreach (CadPad pad in _visible.Pads)
            {
                _counts.MembershipQueries++;
                if (NotchAllocationService.HasQ7PositiveAllocationInIc(pad, _grid, ic))
                {
                    pads.Add(pad);
                }
            }

            pool = pads.Count == 0 ? _visible : new Pool(pads, this);
            _byIc.Add(ic, pool);
        }

        if (!_visibleById.TryGetValue(id, out CadPad? target))
        {
            return pool;
        }

        int index = pool.Pads.BinarySearch(target, _byId);
        if (index >= 0)
        {
            return pool;
        }

        var expanded = new List<CadPad>(pool.Pads);
        expanded.Insert(~index, target);
        return new Pool(expanded, this);
    }

    internal sealed class Pool(List<CadPad> pads, NotchComputationInputs inputs)
    {
        private ulong? _fingerprint;
        private string? _signature;
        private NotchV22CompensationService.NotchV22BoundaryQueryContext? _boundaryQuery;

        internal List<CadPad> Pads { get; } = pads;
        internal ulong Fingerprint => _fingerprint ??= inputs._counts.HashPool(Pads);
        internal string Signature => _signature ??= NotchV22ResolvedResultService.BuildPoolSignature(Pads);

        internal (string Grid, string Active) PanelSignatures(IReadOnlySet<int>? activeIds)
        {
            return inputs._panelSignatures ??= NotchV22ResolvedResultService.BuildPanelSignatures(inputs._grid!, activeIds);
        }

        internal IReadOnlySet<int> BoundaryIndices(IReadOnlySet<int>? activeIds)
        {
            return inputs._boundaryIndices ??= NotchV22CompensationService.BuildBoundaryRegularIndices(inputs._grid!, activeIds);
        }

        internal NotchV22CompensationService.NotchV22BoundaryQueryContext BoundaryQuery(double strictOverlapRatio)
        {
            return _boundaryQuery ??= NotchV22CompensationService.CreateBoundaryQueryContext(Pads, strictOverlapRatio);
        }
    }

    internal sealed class Counts
    {
        internal int Sorts { get; set; }
        internal int MembershipQueries { get; set; }
        internal int ActiveSets { get; set; }
        internal int ActiveHashes { get; private set; }
        internal int PoolHashes { get; private set; }

        internal ulong HashPool(IReadOnlyList<CadPad> pads)
        {
            PoolHashes++;
            return NotchExportFingerprints.ComputeCadPoolFingerprint(pads);
        }

        internal int HashActive(IReadOnlySet<int>? ids)
        {
            ActiveHashes++;
            return NotchExportFingerprints.ComputeActiveRegularHash(ids);
        }
    }
}
