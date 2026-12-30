using System.Diagnostics;
using System.Runtime.ExceptionServices;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

public sealed partial class NotchTableGenerator
{

    private static IReadOnlyList<NotchTableRow> BuildV22DiffCentricRows(
        IReadOnlyDictionary<(int IcIndex, int DiffIndex), List<V22CadCandidate>> candidatesByDiff,
        int nullValue,
        bool applyTargetCoverageGuard,
        int targetCoverageCapPercent,
        NotchV22ExplanationCollector? explanationCollector = null,
        IReadOnlySet<(int IcIndex, int DiffIndex)>? electrodeTargets = null,
        ICollection<string>? diagnostics = null)
    {
        if (candidatesByDiff.Count == 0)
        {
            return Array.Empty<NotchTableRow>();
        }

        var selectedCandidates = candidatesByDiff
            .OrderBy(static item => item.Key.IcIndex)
            .ThenBy(static item => item.Key.DiffIndex)
            .Where(static entry => entry.Value.Count > 0)
            .Select(entry => SelectV22CandidateWithDiagnostics(entry.Value, diagnostics))
            .ToList();
        if (applyTargetCoverageGuard)
        {
            selectedCandidates = ApplyTargetCoverageGuard(
                selectedCandidates,
                targetCoverageCapPercent,
                explanationCollector,
                electrodeTargets?.Where(target => target.DiffIndex != nullValue).ToHashSet());
        }

        var rows = new List<NotchTableRow>();
        foreach (var selected in selectedCandidates)
        {
            var firstRowIndex = rows.Count;
            var continuationSubtraction = AppendV22CandidateRows(selected, nullValue, rows);
            explanationCollector?.CaptureRows(selected.IcIndex, selected.DiffIndex, selected.CadPadId,
                candidatesByDiff[(selected.IcIndex, selected.DiffIndex)].Select(static candidate => candidate.CadPadId),
                selected.CombinePercent, continuationSubtraction, nullValue, rows.Skip(firstRowIndex));
        }

        return rows;
    }

    private static int AppendV22CandidateRows(V22CadCandidate selected, int nullValue, List<NotchTableRow> rows)
    {
        var orderedLegs = selected.Legs
            .OrderByDescending(leg => Math.Abs(leg.RatioPercent))
            .ThenBy(leg => leg.TargetDiffIndex)
            .ToList();

        if (orderedLegs.Count == 0)
        {
            rows.Add(BuildV22NoTargetRow(selected, nullValue));
            return 0;
        }

        var continuationSubtraction = orderedLegs.Skip(2).Sum(static leg => leg.RatioPercent);
        var mainCombinePercent = selected.CombinePercent - continuationSubtraction;
        for (var i = 0; i < orderedLegs.Count; i += 2)
        {
            var isContinuation = i > 0;
            var leg1 = orderedLegs[i];
            var hasLeg2 = i + 1 < orderedLegs.Count;
            var leg2 = hasLeg2 ? orderedLegs[i + 1] : null;
            var combinePercent = isContinuation ? 100 : mainCombinePercent;
            var flags = isContinuation ? V22ContinuationFlag : 0;
            var commentTag = isContinuation ? "CONT" : "MAIN";
            var node = new NotchV22Node(
                AnchorDiffIndex: selected.DiffIndex,
                CombinePercent: combinePercent,
                TargetDiffIndex1: leg1.TargetDiffIndex,
                TargetRatioPercent1: Math.Clamp(leg1.RatioPercent, -100, 100),
                TargetDiffIndex2: hasLeg2 ? leg2!.TargetDiffIndex : nullValue,
                TargetRatioPercent2: hasLeg2 ? Math.Clamp(leg2!.RatioPercent, -100, 100) : 0,
                Flags: Math.Max(0, flags));
            rows.Add(new NotchTableRow(
                selected.IcIndex,
                selected.DiffIndex,
                selected.RegularPadId,
                selected.CadPadId,
                node,
                $"{selected.CommentPrefix} {commentTag} L={orderedLegs.Count}"));
        }

        return continuationSubtraction;
    }

    private static List<V22CadCandidate> ApplyTargetCoverageGuard(
        IReadOnlyList<V22CadCandidate> candidates,
        int targetCoverageCapPercent,
        NotchV22ExplanationCollector? explanationCollector,
        IReadOnlySet<(int IcIndex, int DiffIndex)>? electrodeTargets)
    {
        var capPercent = Math.Clamp(targetCoverageCapPercent, 0, NotchV22TargetAllocationPolicy.MaxCombinedPercent);
        if (capPercent <= 0 || candidates.Count == 0)
        {
            return candidates.ToList();
        }

        // Row-less electrodes retain their original 100%; only incoming shares can be scaled.
        // Use the same source assignments as export, including CADs omitted from the row set.
        var implicitTargets = electrodeTargets?.Except(
            candidates.Select(static candidate => (candidate.IcIndex, candidate.DiffIndex))).ToHashSet() ?? [];
        var coverageByTarget = implicitTargets.ToDictionary(static key => key, static _ => 100);
        foreach (var candidate in candidates)
        {
            var legSum = candidate.Legs.Sum(static leg => Math.Max(0, leg.RatioPercent));
            var retainedPercent = Math.Max(0, candidate.CombinePercent - legSum);
            AddCoverage((candidate.IcIndex, candidate.DiffIndex), retainedPercent);
            foreach (var leg in candidate.Legs)
            {
                AddCoverage((candidate.IcIndex, leg.TargetDiffIndex), Math.Max(0, leg.RatioPercent));
            }
        }

        var scaleByTarget = coverageByTarget
            .Where(item => item.Value > capPercent &&
                           (!implicitTargets.Contains(item.Key) || item.Value > 100))
            .ToDictionary(
                static item => item.Key,
                item => implicitTargets.Contains(item.Key)
                    ? Math.Max(0, capPercent - 100) / Math.Max(1.0, item.Value - 100)
                    : capPercent / Math.Max(1.0, item.Value));
        if (scaleByTarget.Count == 0)
        {
            return candidates.ToList();
        }

        return candidates
            .Select(candidate => ApplyTargetCoverageScale(candidate, scaleByTarget, explanationCollector))
            .ToList();

        void AddCoverage((int IcIndex, int DiffIndex) key, int percent)
        {
            if (percent <= 0)
            {
                return;
            }

            coverageByTarget[key] = coverageByTarget.GetValueOrDefault(key) + percent;
        }
    }

    private static V22CadCandidate ApplyTargetCoverageScale(
        V22CadCandidate candidate,
        IReadOnlyDictionary<(int IcIndex, int DiffIndex), double> scaleByTarget,
        NotchV22ExplanationCollector? explanationCollector)
    {
        var legSum = candidate.Legs.Sum(static leg => Math.Max(0, leg.RatioPercent));
        var retainedPercent = Math.Max(0, candidate.CombinePercent - legSum);
        var anchorScale = scaleByTarget.GetValueOrDefault((candidate.IcIndex, candidate.DiffIndex), 1.0);
        var scaledRetainedPercent = ScaleCoveragePercent(retainedPercent, anchorScale);
        var scaling = explanationCollector is null ? null : new List<NotchV22GuardExplanation>
        {
            new(candidate.DiffIndex, true, retainedPercent, anchorScale, scaledRetainedPercent),
        };
        var scaledLegs = candidate.Legs
            .GroupBy(static leg => leg.TargetDiffIndex)
            .SelectMany(group =>
            {
                var rawPercent = group.Sum(static leg => leg.RatioPercent);
                var targetScale = scaleByTarget.GetValueOrDefault((candidate.IcIndex, group.Key), 1.0);
                var scaledPercent = ScaleCoveragePercent(rawPercent, targetScale);
                scaling?.Add(new NotchV22GuardExplanation(group.Key, false, rawPercent, targetScale, scaledPercent));
                var hasToFullCoverage = group.Any(static leg => leg.HasToFullCoverage);
                return SplitRatioPercent(scaledPercent)
                    .Select(chunk => new V22DiffLeg(group.Key, chunk, hasToFullCoverage));
            })
            .Where(static leg => leg.RatioPercent != 0)
            .ToList();
        var scaledLegSum = scaledLegs.Sum(static leg => Math.Max(0, leg.RatioPercent));
        var scaledCombinePercent = Math.Clamp(scaledRetainedPercent + scaledLegSum, 0, NotchV22TargetAllocationPolicy.MaxCombinedPercent);
        explanationCollector?.CaptureGuard(candidate.IcIndex, candidate.DiffIndex, scaling!);
        return candidate with
        {
            CombinePercent = scaledCombinePercent,
            CommentPrefix = $"{candidate.CommentPrefix} TG={scaledCombinePercent}%",
            Legs = scaledLegs
        };
    }

    private static int ScaleCoveragePercent(int percent, double scale)
    {
        if (percent == 0)
        {
            return 0;
        }

        if (scale >= 1.0)
        {
            return percent;
        }

        var sign = Math.Sign(percent);
        var scaledMagnitude = (int)Math.Floor(Math.Abs(percent) * Math.Clamp(scale, 0.0, 1.0));
        return sign * scaledMagnitude;
    }

    private static IReadOnlyList<NotchTableRow> ProjectV22RowsToV21Rows(
        IReadOnlyList<NotchTableRow> canonicalV22Rows,
        int nullValue)
    {
        if (canonicalV22Rows.Count == 0)
        {
            return Array.Empty<NotchTableRow>();
        }

        var continuationLegSums = canonicalV22Rows
            .Select(static row => (row.IcIndex, row.DiffIndex, Node: row.V22Node ?? NotchV22Node.FromValues(row.Values)))
            .Where(static row => (row.Node.Flags & V22ContinuationFlag) != 0)
            .GroupBy(static row => (row.IcIndex, row.DiffIndex))
            .ToDictionary(static group => group.Key,
                static group => group.Sum(static row => row.Node.TargetRatioPercent1 + row.Node.TargetRatioPercent2));
        var projected = new List<NotchTableRow>(canonicalV22Rows.Count);
        foreach (var row in canonicalV22Rows)
        {
            var node = row.V22Node ?? NotchV22Node.FromValues(row.Values);
            // V21 also subtracts continuation legs from the source, so preserve its full MAIN combine.
            var combinePercent = node.CombinePercent + ((node.Flags & V22ContinuationFlag) == 0
                ? continuationLegSums.GetValueOrDefault((row.IcIndex, row.DiffIndex))
                : 0);
            var values = new int[9];
            values[0] = node.AnchorDiffIndex;
            values[1] = Math.Clamp(combinePercent, 0, NotchV22TargetAllocationPolicy.MaxCombinedPercent);
            values[2] = Math.Clamp(combinePercent, 0, NotchV22TargetAllocationPolicy.MaxCombinedPercent);
            FillLegacyLeg(
                targetDiffIndex: node.TargetDiffIndex1,
                ratioPercent: node.TargetRatioPercent1,
                targetSlot: 3,
                typeSlot: 4,
                ratioSlot: 5);
            FillLegacyLeg(
                targetDiffIndex: node.TargetDiffIndex2,
                ratioPercent: node.TargetRatioPercent2,
                targetSlot: 6,
                typeSlot: 7,
                ratioSlot: 8);

            projected.Add(new NotchTableRow(
                NotchAlgorithmVersion.V21,
                row.IcIndex,
                row.DiffIndex,
                row.RegularPadIndex,
                row.CadPadId,
                values,
                row.Comment));

            void FillLegacyLeg(int targetDiffIndex, int ratioPercent, int targetSlot, int typeSlot, int ratioSlot)
            {
                var clampedPercent = Math.Clamp(ratioPercent, -100, 100);
                if (targetDiffIndex == nullValue || clampedPercent == 0)
                {
                    values[targetSlot] = nullValue;
                    values[typeSlot] = NotchV21Q7Codec.TypeNone;
                    values[ratioSlot] = 0;
                    return;
                }

                values[targetSlot] = targetDiffIndex;
                values[typeSlot] = clampedPercent > 0
                    ? NotchV21Q7Codec.TypeAdd
                    : NotchV21Q7Codec.TypeSub;
                values[ratioSlot] = NotchV21Q7Codec.EncodePercentMagnitude(clampedPercent);
            }
        }

        return projected;
    }

    private static V22CadCandidate SelectPrimaryV22Candidate(IReadOnlyList<V22CadCandidate> candidates)
    {
        return NotchV22CandidateSelection.Select(candidates, static candidate => new NotchV22CandidateSelection.Rank(
            candidate.HasToFullInfluence,
            candidate.Legs.Count > 0, candidate.IsAnchorMatchedCad, candidate.SourceAreaScore,
            candidate.CombinePercent, candidate.CadPadId));
    }

    private static V22CadCandidate SelectV22CandidateWithDiagnostics(
        IReadOnlyList<V22CadCandidate> candidates, ICollection<string>? diagnostics)
    {
        var selected = SelectPrimaryV22Candidate(candidates);
        var droppedCadIds = candidates.Select(static candidate => candidate.CadPadId)
            .Distinct().Where(cadId => cadId != selected.CadPadId).Order().ToArray();
        if (droppedCadIds.Length > 0)
        {
            diagnostics?.Add($"V22 duplicate source IC{selected.IcIndex + 1}/diff{selected.DiffIndex}: " +
                $"selected CAD {selected.CadPadId}; dropped CAD {string.Join(", ", droppedCadIds)}.");
        }

        return selected;
    }

    private static V22CadCandidate BuildV22CadCandidate(
        RegularPad anchor,
        int sourceDiffIndex,
        CadAllocationProfile profile,
        CadAllocationGenerationContext context,
        CandidateTimingAccumulator? timingAccumulator,
        out NotchV22ResolvedResult? selectedResolvedResult)
    {
        selectedResolvedResult = null;
        var cadPad = profile.CadPad;
        var buildCadCandidateStopwatch = Stopwatch.StartNew();
        var candidateCadPool = context.CadPoolByIc.TryGetValue(anchor.IcIndex, out var sameIcCadPads) &&
                               sameIcCadPads.Count > 0
            ? sameIcCadPads
            : context.CadPads;
        context.BoundaryQueryContextsByIc.TryGetValue(anchor.IcIndex, out var sharedBoundaryQueryContext);
        NotchV22CompensationStageTimings compensationStageTimings = NotchV22CompensationStageTimings.Empty;
        var compensationComputeStopwatch = Stopwatch.StartNew();
        var (isSelectedResult, reusableResolved, selectedIdentity) = ResolveSelectedV22CandidateIdentity(
            cadPad,
            anchor,
            sourceDiffIndex,
            context,
            candidateCadPool);

        var compensation = reusableResolved?.Compensation ?? NotchV22CompensationService.Compute(
            new NotchV22CompensationContext(
                cadPad,
                profile.Allocations,
                context.BoundaryRegularIndices,
                context.ActiveRegularPadIds,
                sharedBoundaryQueryContext ?? NotchV22CompensationService.CreateBoundaryQueryContext(
                    candidateCadPool,
                    context.ResolutionSettings.StrictOverlapRatio),
                context.ResolutionSettings.EnableToRegular,
                context.ResolutionSettings.EnableToFull,
                context.ResolutionSettings.EnableToFullRuleEngine,
                context.ResolutionSettings.EnableToFullRuleTrace,
                context.ResolutionSettings.EnableBoundaryVirtualAreaCap,
                context.ResolutionSettings.BoundaryVirtualAreaCapRatio),
            timingReporter: timings => compensationStageTimings = timings);
        compensationComputeStopwatch.Stop();
        var toRegularPercent = context.ResolutionSettings.EnableToRegular
            ? NotchV22CompensationService.ToPercentRounded(compensation.ToRegularRatio)
            : 100;
        // Keep v2.2 export aligned with inspector: both consume the same compensation output.
        var toFullPercent = context.ResolutionSettings.EnableToFull
            ? NotchV22CompensationService.ToPercentRounded(compensation.ToFullRatio)
            : 100;
        var allocation = BuildV22CandidateAllocation(
            reusableResolved,
            isSelectedResult,
            cadPad,
            compensation,
            context,
            anchor,
            sourceDiffIndex,
            selectedIdentity,
            out selectedResolvedResult);
        var candidate = CreateV22CadCandidate(
            anchor,
            sourceDiffIndex,
            profile,
            context,
            cadPad,
            compensation,
            allocation,
            toRegularPercent,
            toFullPercent);
        buildCadCandidateStopwatch.Stop();
        timingAccumulator?.Add(
            buildCadCandidateStopwatch.ElapsedMilliseconds,
            compensationComputeStopwatch.ElapsedMilliseconds,
            compensationStageTimings);
        return candidate;
    }

    private static List<V22DiffLeg> BuildV22DiffLegs(
        IReadOnlyList<NotchV22TargetAllocation> targets,
        NotchCompensationModel model) =>
        NotchV22TargetAllocationPolicy.UsesTargetRegularCoverage(model)
            ? BuildTargetCoverageLegs(targets)
            : BuildSourceAreaDominantLegs(targets);

    private static List<V22DiffLeg> BuildSourceAreaDominantLegs(
        IReadOnlyList<NotchV22TargetAllocation> targets) =>
        BuildV22Legs(targets, static ratioPercent => new[] { Math.Clamp(ratioPercent, -100, 100) });

    private static List<V22DiffLeg> BuildV22Legs(
        IReadOnlyList<NotchV22TargetAllocation> targets,
        Func<int, IEnumerable<int>> projectRatio)
    {
        var legs = new List<V22DiffLeg>();
        foreach (var target in targets)
        {
            foreach (var chunk in projectRatio(target.RatioPercentRounded))
            {
                if (chunk == 0)
                {
                    continue;
                }

                legs.Add(new V22DiffLeg(
                    TargetDiffIndex: target.DiffIndex,
                    RatioPercent: chunk,
                    HasToFullCoverage: target.ToFullAppliedRegularCount > 0));
            }
        }

        return legs;
    }

    private static List<V22DiffLeg> BuildTargetCoverageLegs(
        IReadOnlyList<NotchV22TargetAllocation> targets) =>
        BuildV22Legs(targets, SplitRatioPercent);

    private static IEnumerable<int> SplitRatioPercent(int ratioPercent)
    {
        var sign = Math.Sign(ratioPercent);
        var remaining = Math.Abs(ratioPercent);
        while (remaining > 0)
        {
            var chunk = Math.Min(100, remaining);
            yield return chunk * sign;
            remaining -= chunk;
        }
    }

    private sealed record V22CadCandidate(
        int IcIndex,
        int DiffIndex,
        int RegularPadId,
        int CadPadId,
        double MaxRatio,
        string? ProjectionError,
        int CombinePercent,
        string CommentPrefix,
        double SourceAreaScore,
        bool IsAnchorMatchedCad,
        bool HasToFullInfluence,
        List<V22DiffLeg> Legs);

    private sealed record V22DiffLeg(
        int TargetDiffIndex,
        int RatioPercent,
        bool HasToFullCoverage);

    private static (
        bool IsSelectedResult,
        NotchV22ResolvedResult? ReusableResolved,
        NotchV22ResolvedResultIdentity? SelectedIdentity) ResolveSelectedV22CandidateIdentity(
            CadPad cadPad,
            RegularPad anchor,
            int sourceDiffIndex,
            CadAllocationGenerationContext context,
            IReadOnlyList<CadPad> candidateCadPool)
    {
        var selectedRequest = context.SelectedSparseResultRequest;
        var isSelectedResult = selectedRequest is not null &&
                               selectedRequest.CadPadId == cadPad.Id &&
                               selectedRequest.AnchorIcIndex == anchor.IcIndex &&
                               selectedRequest.AnchorDiffIndex == sourceDiffIndex;
        var reusableResolved = isSelectedResult ? selectedRequest!.ReusableResult : null;
        var selectedIdentity = isSelectedResult
            ? NotchV22ResolvedResultService.CreateIdentity(
                cadPad,
                NotchV22ResolvedResultService.BuildPanelSignatures(context.Grid, context.ActiveRegularPadIds),
                NotchV22ResolvedResultService.BuildPoolSignature(candidateCadPool),
                context.ResolutionSettings.CompensationModel,
                context.ResolutionSettings.EnableToRegular,
                context.ResolutionSettings.EnableToFull,
                context.ResolutionSettings.EnableToFullRuleEngine,
                context.ResolutionSettings.EnableToFullRuleTrace,
                context.ResolutionSettings.EnableBoundaryVirtualAreaCap,
                context.ResolutionSettings.BoundaryVirtualAreaCapRatio,
                context.ResolutionSettings.StrictOverlapRatio,
                anchor.IcIndex,
                sourceDiffIndex,
                context.TargetAllocationAreaMode)
            : null;
        if (reusableResolved is not null && reusableResolved.Identity != selectedIdentity)
        {
            throw new ArgumentException(
                "Reusable selected CadAllocation result does not match the current computation identity.",
                nameof(context));
        }

        return (isSelectedResult, reusableResolved, selectedIdentity);
    }

    private static NotchV22TargetAllocationSummary BuildV22CandidateAllocation(
        NotchV22ResolvedResult? reusableResolved,
        bool isSelectedResult,
        CadPad cadPad,
        NotchV22CompensationResult compensation,
        CadAllocationGenerationContext context,
        RegularPad anchor,
        int sourceDiffIndex,
        NotchV22ResolvedResultIdentity? selectedIdentity,
        out NotchV22ResolvedResult? selectedResolvedResult)
    {
        selectedResolvedResult = null;
        NotchV22TargetAllocationSummary allocation;
        if (reusableResolved is not null)
        {
            selectedResolvedResult = reusableResolved;
            allocation = reusableResolved.TargetAllocation;
        }
        else if (isSelectedResult)
        {
            selectedResolvedResult = NotchV22ResolvedResultService.Build(
                cadPad,
                compensation,
                context.ResolutionSettings.StrictOverlapRatio,
                anchorIcIndex: anchor.IcIndex,
                anchorDiffIndex: sourceDiffIndex,
                allocationAreaMode: context.TargetAllocationAreaMode,
                identity: selectedIdentity);
            allocation = selectedResolvedResult.TargetAllocation;
        }
        else
        {
            allocation = NotchV22TargetAllocationService.Build(
                cadPad,
                compensation,
                context.ResolutionSettings.StrictOverlapRatio,
                anchorIcIndex: anchor.IcIndex,
                anchorDiffIndex: sourceDiffIndex,
                areaMode: context.TargetAllocationAreaMode);
        }

        return allocation;
    }

    private static V22CadCandidate CreateV22CadCandidate(
        RegularPad anchor,
        int sourceDiffIndex,
        CadAllocationProfile profile,
        CadAllocationGenerationContext context,
        CadPad cadPad,
        NotchV22CompensationResult compensation,
        NotchV22TargetAllocationSummary allocation,
        int toRegularPercent,
        int toFullPercent)
    {
        var hasToFullInfluenceOnAnchorIc = allocation.Targets
            .Any(target => target.ToFullAppliedRegularCount > 0);
        var targetCoverageProjection = allocation.TargetCoverageProjection;
        var legs = BuildV22DiffLegs(
            targetCoverageProjection.EmittedTargets,
            context.ResolutionSettings.CompensationModel);
        var rawCombinedPercent = targetCoverageProjection.RawCombinedPercent ??
                                 NotchSettings.ResolveCombinedPercent(
                                     context.ResolutionSettings.CompensationModel,
                                     toRegularPercent,
                                     toFullPercent);
        var hasCombinedOverflowRisk = targetCoverageProjection.RawCombinedPercent.HasValue
            ? targetCoverageProjection.HasCombinedOverflowRisk
            : NotchV22TargetAllocationPolicy.HasCombinedOverflowRisk(rawCombinedPercent);
        var projectionError = hasCombinedOverflowRisk
            ? $"Combine ratio exceeds {NotchV22TargetAllocationPolicy.MaxCombinedPercent}% at IC{anchor.IcIndex + 1}/diff{sourceDiffIndex} " +
              $"(CAD {cadPad.Id}): toRegular={toRegularPercent}%, toFull={toFullPercent}%, raw={rawCombinedPercent}%."
            : null;
        var combinedPercent = Math.Clamp(rawCombinedPercent, 0, NotchV22TargetAllocationPolicy.MaxCombinedPercent);

        var anchorSourceArea = allocation.Targets
            .SingleOrDefault(target => target.IsAnchorDiff)?.EffectiveArea ?? compensation.OverlapAreaTotal;
        var isAnchorMatchedCad = anchor.MatchedCadPadId.HasValue && anchor.MatchedCadPadId.Value == cadPad.Id;
        var crossIcText = profile.IcIndices.Count > 1
            ? $" XIC={string.Join("/", profile.IcIndices.Select(ic => ic + 1))}"
            : string.Empty;
        var commentPrefix =
            $"CAD={cadPad.Id} R={toRegularPercent}% F={toFullPercent}% C={combinedPercent}%{crossIcText}";
        var candidate = new V22CadCandidate(
            anchor.IcIndex,
            sourceDiffIndex,
            anchor.RegularPadId,
            cadPad.Id,
            profile.MaxRatio,
            projectionError,
            combinedPercent,
            commentPrefix,
            anchorSourceArea,
            isAnchorMatchedCad,
            hasToFullInfluenceOnAnchorIc,
            legs);
        context.ExplanationCollector?.CaptureCandidate(anchor.IcIndex, sourceDiffIndex,
            new NotchV22CandidateExplanation(cadPad.Id, anchor.RegularPadId, hasToFullInfluenceOnAnchorIc,
                legs.Count > 0, isAnchorMatchedCad, anchorSourceArea, combinedPercent, profile.MaxRatio),
            compensation, allocation, context.ResolutionSettings.CompensationModel.ToString(),
            toRegularPercent, toFullPercent,
            legs.Select(static leg => new NotchV22ExplanationLeg(leg.TargetDiffIndex, leg.RatioPercent)));
        return candidate;
    }

    private static NotchTableRow BuildV22NoTargetRow(V22CadCandidate selected, int nullValue)
    {
        var node = new NotchV22Node(
            AnchorDiffIndex: selected.DiffIndex,
            CombinePercent: selected.CombinePercent,
            TargetDiffIndex1: nullValue,
            TargetRatioPercent1: 0,
            TargetDiffIndex2: nullValue,
            TargetRatioPercent2: 0,
            Flags: 0);
        return new NotchTableRow(
            selected.IcIndex,
            selected.DiffIndex,
            selected.RegularPadId,
            selected.CadPadId,
            node,
            $"{selected.CommentPrefix} NT");
    }

    private static CanonicalCandidateBuildResult CompleteEmptyCanonicalCandidateBuild(
        IProgress<NotchGenerationProgress>? progress,
        int candidatePhaseStep,
        int mergePhaseStep,
        int phaseStepCount)
    {
        ReportGenerationProgress(
            progress,
            1,
            1,
            0,
            null,
            null,
            GenerationPhaseBuildCanonicalCandidates,
            phaseStep: candidatePhaseStep,
            phaseStepCount: phaseStepCount);
        ReportGenerationProgress(
            progress,
            1,
            1,
            0,
            null,
            null,
            GenerationPhaseMergeCanonicalCandidates,
            phaseStep: mergePhaseStep,
            phaseStepCount: phaseStepCount);
        return CanonicalCandidateBuildResult.Empty;
    }

    private static (
        List<KeyValuePair<(int IcIndex, int DiffIndex), V22CadCandidate>>?[] CandidatesByProfile,
        NotchV22ResolvedResult?[] SelectedResolvedByProfile,
        CandidateTimingAccumulator CandidateTimingAccumulator,
        Stopwatch CandidateStopwatch) BuildCanonicalProfileCandidates(
            CadAllocationGenerationContext context,
            IReadOnlyList<CadAllocationProfile> cadProfiles,
            int totalCount,
            IProgress<NotchGenerationProgress>? progress,
            int candidatePhaseStep,
            int phaseStepCount)
    {
        var candidatesByProfile = new List<KeyValuePair<(int IcIndex, int DiffIndex), V22CadCandidate>>?[cadProfiles.Count];
        var selectedResolvedByProfile = new NotchV22ResolvedResult?[cadProfiles.Count];
        var processedInParallel = 0;
        var progressLock = new Lock();
        var candidateTimingAccumulator = new CandidateTimingAccumulator();
        var candidateStopwatch = Stopwatch.StartNew();
        try
        {
            Parallel.For(0, cadProfiles.Count, index =>
            {
                var profile = cadProfiles[index];
                candidatesByProfile[index] = BuildCanonicalCandidatesForProfile(
                    profile,
                    context,
                    candidateTimingAccumulator,
                    out selectedResolvedByProfile[index]);

                // Keep progress numbering and reporting ordered across parallel workers.
                lock (progressLock)
                {
                    var processed = ++processedInParallel;
                    if (ShouldReportGenerationProgress(processed, totalCount))
                    {
                        ReportGenerationProgress(
                            progress,
                            processed,
                            totalCount,
                            0,
                            profile.CadPad.Id,
                            null,
                            GenerationPhaseBuildCanonicalCandidates,
                            phaseStep: candidatePhaseStep,
                            phaseStepCount: phaseStepCount);
                    }
                }
            });
        }
        catch (AggregateException ex) when (ex.InnerExceptions.Count == 1)
        {
            ExceptionDispatchInfo.Capture(ex.InnerExceptions[0]).Throw();
            throw;
        }
        candidateStopwatch.Stop();
        return (candidatesByProfile, selectedResolvedByProfile, candidateTimingAccumulator, candidateStopwatch);
    }

    private static Dictionary<(int IcIndex, int DiffIndex), List<V22CadCandidate>> MergeCanonicalProfileCandidates(
        List<KeyValuePair<(int IcIndex, int DiffIndex), V22CadCandidate>>?[] candidatesByProfile,
        IReadOnlyList<CadAllocationProfile> cadProfiles,
        Dictionary<(int IcIndex, int DiffIndex), List<V22CadCandidate>> candidatesByDiff,
        IProgress<NotchGenerationProgress>? progress,
        int mergePhaseStep,
        int phaseStepCount)
    {
        for (var index = 0; index < candidatesByProfile.Length; index++)
        {
            var candidates = candidatesByProfile[index];
            // Empty profiles report zero even when earlier profiles created buckets.
            var generatedRows = 0;
            if (candidates is not null && candidates.Count > 0)
            {
                foreach (var candidate in candidates)
                {
                    if (!candidatesByDiff.TryGetValue(candidate.Key, out var sameDiffCandidates))
                    {
                        sameDiffCandidates = new List<V22CadCandidate>();
                        candidatesByDiff[candidate.Key] = sameDiffCandidates;
                    }

                    sameDiffCandidates.Add(candidate.Value);
                }

                generatedRows = candidatesByDiff.Count;
            }

            if (ShouldReportGenerationProgress(index + 1, candidatesByProfile.Length))
            {
                ReportGenerationProgress(
                    progress,
                    index + 1,
                    candidatesByProfile.Length,
                    generatedRows,
                    cadProfiles[index].CadPad.Id,
                    null,
                    GenerationPhaseMergeCanonicalCandidates,
                    phaseStep: mergePhaseStep,
                    phaseStepCount: phaseStepCount);
            }
        }

        return candidatesByDiff;
    }
}
