using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Analyzes DXF pads against a regular grid to derive a one-to-one mapping suggestion
/// and a set of issues that require manual verification.
/// </summary>
public sealed partial class DxfRegularMappingAnalyzer
{
    /// <summary>Builds one-to-one CAD-to-regular suggestions and diagnostic issues. Null overrides and assignment maps supply no prior choices; a null progress callback disables progress reports.</summary>
    public static DxfRegularMappingResult Analyze(
        CadPadSet cad,
        RegularGrid grid,
        IndexMappingSettings settings,
        IReadOnlyDictionary<int, int>? manualOverrides = null,
        IReadOnlyDictionary<int, int>? expectedDiffIndexByCadId = null,
        Action<double>? reportProgress = null,
        IReadOnlyDictionary<int, int>? cadIcIndexByCadId = null)
    {
        // Defer conversion until overrides are applied, after candidate progress callbacks.
        return AnalyzeCore(cad, grid, settings,
            manualOverrides is null ? null : new LegacyManualOverrides(manualOverrides),
            new CurrentCadAssignments(expectedDiffIndexByCadId, cadIcIndexByCadId), reportProgress);
    }

    /// <summary>
    /// Analyzes with typed override identities. A distinct name preserves legacy null-literal calls.
    /// </summary>
    public static DxfRegularMappingResult AnalyzeWithTypedOverrides(
        CadPadSet cad,
        RegularGrid grid,
        IndexMappingSettings settings,
        IReadOnlyDictionary<CadPadId, RegularPadId>? manualOverrides,
        IReadOnlyDictionary<int, int>? expectedDiffIndexByCadId = null,
        Action<double>? reportProgress = null,
        IReadOnlyDictionary<int, int>? cadIcIndexByCadId = null)
    {
        return AnalyzeCore(cad, grid, settings, manualOverrides,
            new CurrentCadAssignments(expectedDiffIndexByCadId, cadIcIndexByCadId), reportProgress);
    }

    private static DxfRegularMappingResult AnalyzeCore(
        CadPadSet cad,
        RegularGrid grid,
        IndexMappingSettings settings,
        IReadOnlyCollection<KeyValuePair<CadPadId, RegularPadId>>? manualOverrides,
        CurrentCadAssignments current,
        Action<double>? reportProgress)
    {
        var expectedDiffIndexByCadId = current.DiffIndexByCadId;
        ReportProgress(reportProgress, 0.0);
        settings ??= new IndexMappingSettings();
        settings.ValidateOrThrow();

        ArgumentNullException.ThrowIfNull(cad);
        ArgumentNullException.ThrowIfNull(grid);

        var cadPads = cad.Pads;
        var regPads = grid.Pads;

        var scan = ScanCandidates(cad, grid, settings, reportProgress);
        ReportProgress(reportProgress, 0.60);

        var assignment = AssignPairs(cadPads, regPads, settings, manualOverrides, scan, reportProgress);
        var mappedPairs = BuildMappedPairs(cadPads, regPads, assignment, expectedDiffIndexByCadId);

        // --- Build report ---
        var inputs = new ReportInputs(cadPads, regPads, settings, scan, assignment, current, reportProgress);
        var tally = CollectIssues(inputs);
        var report = BuildReport(inputs, mappedPairs.Count, tally);

        ReportProgress(reportProgress, 1.0);
        return new DxfRegularMappingResult(mappedPairs, report);
    }

    private static CandidateScan ScanCandidates(
        CadPadSet cad,
        RegularGrid grid,
        IndexMappingSettings settings,
        Action<double>? reportProgress)
    {
        var cadPads = cad.Pads;
        var cadCount = cadPads.Count;
        var regCount = grid.Pads.Count;

        var padding = Math.Max(0, settings.CandidatePaddingCells);
        var candidateNumber = Math.Max(1, settings.GetEffectiveCandidateNumber());
        var diagnosticTopK = Math.Max(1, settings.DiagnosticTopK);
        var limits = new CandidateLimits(padding, candidateNumber, diagnosticTopK, Math.Max(candidateNumber, diagnosticTopK));

        var estimatedCandidatesPerCad = Math.Max(1, (2 * padding + 1) * (2 * padding + 1));
        var scan = new CandidateScan(
            new List<CandidatePair>(cadCount * Math.Min(estimatedCandidatesPerCad, limits.RetainCount)),
            new List<DxfRegularMappingCandidate>[cadCount],
            new double[cadCount],
            new double[cadCount],
            new bool[cadCount],
            new bool[regCount]);

        for (var c = 0; c < cadCount; c++)
        {
            ScanCadCandidates(scan, c, cadPads[c], grid, settings, limits);

            MaybeReportProgress(
                reportProgress,
                0.05 + (0.55 * (c + 1) / Math.Max(1, cadCount)),
                c + 1,
                cadCount,
                interval: 4);
        }

        return scan;
    }

    private static void ScanCadCandidates(
        CandidateScan scan,
        int c,
        CadPad cp,
        RegularGrid grid,
        IndexMappingSettings settings,
        CandidateLimits limits)
    {
        var regPads = grid.Pads;
        var (rowMin, rowMax, colMin, colMax) = RegularGridCandidateQuery.GetCandidateRange(grid, cp.Bounds, limits.Padding);

        var best = 0.0;
        var second = 0.0;
        var retainedCandidates = new List<CandidatePair>(limits.RetainCount);

        for (var r = rowMin; r <= rowMax; r++)
        {
            var rowBase = r * grid.Cols;
            for (var col = colMin; col <= colMax; col++)
            {
                var regIndex = rowBase + col;
                var reg = regPads[regIndex];
                var score = ScoreBuilder.Compute(cp, reg, settings);
                if (score <= 0)
                {
                    continue;
                }

                scan.CadHasOverlapEvidence[c] = true;
                scan.RegularHasOverlapEvidence[regIndex] = true;

                CandidateDiagnosticsBuilder.UpdateTopCandidates(retainedCandidates, c, regIndex, score, limits.RetainCount);

                if (score > best)
                {
                    second = best;
                    best = score;
                }
                else if (score > second)
                {
                    second = score;
                }
            }
        }

        scan.Best[c] = best;
        scan.Second[c] = second;
        scan.TopCandidates[c] = CandidateDiagnosticsBuilder.BuildCandidateDiagnostics(
            retainedCandidates.Take(Math.Min(limits.DiagnosticTopK, retainedCandidates.Count)).ToList(),
            regPads);

        foreach (var retained in retainedCandidates.Take(Math.Min(limits.CandidateNumber, retainedCandidates.Count)))
        {
            scan.Pairs.Add(retained);
        }
    }

    private static PadAssignment AssignPairs(
        IReadOnlyList<CadPad> cadPads,
        IReadOnlyList<RegularPad> regPads,
        IndexMappingSettings settings,
        IReadOnlyCollection<KeyValuePair<CadPadId, RegularPadId>>? manualOverrides,
        CandidateScan scan,
        Action<double>? reportProgress)
    {
        var assignment = new PadAssignment(
            Enumerable.Repeat(-1, cadPads.Count).ToArray(),
            Enumerable.Repeat(-1, regPads.Count).ToArray(),
            new double[cadPads.Count]);

        ManualOverrideApplier.Apply(
            manualOverrides,
            cadPads,
            regPads,
            settings,
            assignment.CadToReg,
            assignment.RegToCad,
            assignment.CadAssignedScore);

        var pairs = scan.Pairs;
        pairs.Sort((a, b) =>
        {
            var score = b.Score.CompareTo(a.Score);
            if (score != 0) return score;
            var cadId = cadPads[a.CadIndex].Id.CompareTo(cadPads[b.CadIndex].Id);
            return cadId != 0 ? cadId : regPads[a.RegularPadIndex].RegularPadId.CompareTo(regPads[b.RegularPadIndex].RegularPadId);
        });
        var pairCount = pairs.Count;
        for (var i = 0; i < pairCount; i++)
        {
            var p = pairs[i];
            if (assignment.CadToReg[p.CadIndex] < 0 && assignment.RegToCad[p.RegularPadIndex] < 0)
            {
                assignment.CadToReg[p.CadIndex] = p.RegularPadIndex;
                assignment.RegToCad[p.RegularPadIndex] = p.CadIndex;
                assignment.CadAssignedScore[p.CadIndex] = p.Score;
            }

            MaybeReportProgress(
                reportProgress,
                0.60 + (0.20 * (i + 1) / Math.Max(1, pairCount)),
                i + 1,
                pairCount,
                interval: 2048);
        }

        if (pairCount == 0)
        {
            ReportProgress(reportProgress, 0.80);
        }

        return assignment;
    }

    private static int ResolveCadSequenceIndex(
        IReadOnlyList<CadPad> cadPads,
        IReadOnlyDictionary<int, int>? expectedDiffIndexByCadId,
        int cadIndex)
    {
        if (expectedDiffIndexByCadId is not null &&
            expectedDiffIndexByCadId.TryGetValue(cadPads[cadIndex].Id, out var mapped))
        {
            return mapped;
        }

        return cadIndex;
    }

    private static List<DxfRegularMappingPair> BuildMappedPairs(
        IReadOnlyList<CadPad> cadPads,
        IReadOnlyList<RegularPad> regPads,
        PadAssignment assignment,
        IReadOnlyDictionary<int, int>? expectedDiffIndexByCadId)
    {
        var cadCount = cadPads.Count;
        var mappedPairs = new List<DxfRegularMappingPair>(Math.Min(cadCount, regPads.Count));
        for (var c = 0; c < cadCount; c++)
        {
            var regIndex = assignment.CadToReg[c];
            if (regIndex < 0)
            {
                continue;
            }

            var reg = regPads[regIndex];
            var cadSequenceIndex = ResolveCadSequenceIndex(cadPads, expectedDiffIndexByCadId, c);
            mappedPairs.Add(new DxfRegularMappingPair(
                DxfIndex: cadSequenceIndex,
                CadPadId: cadPads[c].Id,
                RegularPadIndex: reg.RegularPadId,
                IcIndex: reg.IcIndex,
                DiffIndex: reg.DiffIndex,
                Score: assignment.CadAssignedScore[c]));
        }

        return mappedPairs;
    }

    private static IssueTally CollectIssues(ReportInputs inputs)
    {
        var cadCount = inputs.CadPads.Count;
        var regCount = inputs.RegPads.Count;
        var tally = new IssueTally(Math.Min(inputs.Settings.MaxReportIssues, cadCount + regCount + 1));

        if (cadCount != regCount)
        {
            tally.Issues.Add(new DxfRegularMappingIssue(
                DxfRegularMappingIssueKind.CountMismatch,
                $"visible DXF pads={cadCount}, regular pads={regCount}."));
        }

        AddPerCadIssues(inputs, tally);

        if (cadCount == 0)
        {
            ReportProgress(inputs.ReportProgress, 0.95);
        }

        AddDuplicateDiffIssues(inputs, tally);
        AddUnmappedRegularIssues(inputs, tally);

        if (regCount == 0)
        {
            ReportProgress(inputs.ReportProgress, 0.99);
        }

        return tally;
    }

    private static void AddPerCadIssues(ReportInputs inputs, IssueTally tally)
    {
        var cadCount = inputs.CadPads.Count;
        for (var c = 0; c < cadCount; c++)
        {
            var regIndex = inputs.Assignment.CadToReg[c];
            if (regIndex < 0)
            {
                AddUnmappedCadIssue(inputs, tally, c);
                continue;
            }

            AddMappedCadIssues(inputs, tally, c, inputs.RegPads[regIndex]);

            MaybeReportProgress(
                inputs.ReportProgress,
                0.80 + (0.15 * (c + 1) / Math.Max(1, cadCount)),
                c + 1,
                cadCount,
                interval: 64);
        }
    }

    private static void AddUnmappedCadIssue(ReportInputs inputs, IssueTally tally, int c)
    {
        if (!inputs.Scan.CadHasOverlapEvidence[c])
        {
            return;
        }

        var cadId = inputs.CadPads[c].Id;
        var cadSequenceIndex = ResolveCadSequenceIndex(inputs.CadPads, inputs.ExpectedDiffIndexByCadId, c);
        tally.Issues.Add(new DxfRegularMappingIssue(
            DxfRegularMappingIssueKind.UnmappedCad,
            $"Expected diff idx {cadSequenceIndex} (CAD id {cadId}).",
            DxfIndex: cadSequenceIndex,
            CadPadId: cadId,
            BestScore: inputs.Scan.Best[c],
            SecondScore: inputs.Scan.Second[c],
            Margin: inputs.Scan.Best[c] - inputs.Scan.Second[c],
            TopCandidates: inputs.Scan.TopCandidates[c]));
    }

    private static void AddMappedCadIssues(ReportInputs inputs, IssueTally tally, int c, RegularPad reg)
    {
        var scan = inputs.Scan;
        var settings = inputs.Settings;
        var cadId = inputs.CadPads[c].Id;
        var cadSequenceIndex = ResolveCadSequenceIndex(inputs.CadPads, inputs.ExpectedDiffIndexByCadId, c);
        var assignedScore = inputs.Assignment.CadAssignedScore[c];
        var margin = scan.Best[c] - scan.Second[c];

        if (assignedScore < settings.LowConfidenceThreshold)
        {
            tally.LowConfidenceCount++;
            tally.Issues.Add(new DxfRegularMappingIssue(
                DxfRegularMappingIssueKind.LowConfidence,
                $"Expected diff idx {cadSequenceIndex} (CAD id {cadId}) -> diff{reg.DiffIndex} (IC{reg.IcIndex}, regId {reg.RegularPadId}), score={assignedScore:0.###}.",
                DxfIndex: cadSequenceIndex,
                CadPadId: cadId,
                RegularPadIndex: reg.RegularPadId,
                IcIndex: reg.IcIndex,
                DiffIndex: reg.DiffIndex,
                Score: assignedScore,
                BestScore: scan.Best[c],
                SecondScore: scan.Second[c],
                Margin: margin,
                TopCandidates: scan.TopCandidates[c]));
        }

        if (scan.Best[c] > 0 && margin >= 0 && margin < settings.AmbiguousMargin)
        {
            tally.AmbiguousCount++;
            tally.Issues.Add(new DxfRegularMappingIssue(
                DxfRegularMappingIssueKind.Ambiguous,
                $"Expected diff idx {cadSequenceIndex} (CAD id {cadId}) best={scan.Best[c]:0.###}, second={scan.Second[c]:0.###}, margin={margin:0.###}.",
                DxfIndex: cadSequenceIndex,
                CadPadId: cadId,
                RegularPadIndex: reg.RegularPadId,
                IcIndex: reg.IcIndex,
                DiffIndex: reg.DiffIndex,
                Score: assignedScore,
                BestScore: scan.Best[c],
                SecondScore: scan.Second[c],
                Margin: margin,
                TopCandidates: scan.TopCandidates[c]));
        }
    }

    // The Step 4 panel lists the same groups, so every visible CAD pad counts, paired or not.
    private static void AddDuplicateDiffIssues(ReportInputs inputs, IssueTally tally)
    {
        var current = inputs.Current;
        if (current.DiffIndexByCadId is null || current.IcIndexByCadId is null)
        {
            return;
        }

        var duplicateGroups = CadOutputFwDiffIndexDuplicateReviewService.BuildGroups(
            inputs.CadPads, current.DiffIndexByCadId, current.IcIndexByCadId);
        tally.DuplicateDiffCount = duplicateGroups.Sum(static group => group.Entries.Count);
        var cadIndexById = Enumerable.Range(0, inputs.CadPads.Count)
            .ToLookup(c => inputs.CadPads[c].Id);
        foreach (var group in duplicateGroups)
        {
            var cadIdsText = string.Join(", ", group.Entries.Select(static entry => entry.CadPadId));
            var message = $"Current diff idx {group.DiffIndex} in IC{group.IcIndex + 1} is shared by CAD {cadIdsText}.";
            foreach (var entry in group.Entries)
            {
                tally.Issues.Add(BuildDuplicateDiffIssue(inputs, cadIndexById[entry.CadPadId].First(), entry, message));
            }
        }
    }

    private static DxfRegularMappingIssue BuildDuplicateDiffIssue(
        ReportInputs inputs,
        int c,
        CadOutputFwDiffIndexDuplicateReviewEntry entry,
        string message)
    {
        var scan = inputs.Scan;
        var regIndex = inputs.Assignment.CadToReg[c];
        var reg = regIndex < 0 ? null : inputs.RegPads[regIndex];
        return new DxfRegularMappingIssue(
            DxfRegularMappingIssueKind.DuplicateDiff,
            message,
            DxfIndex: entry.CurrentDiffIndex,
            CadPadId: entry.CadPadId,
            RegularPadIndex: reg?.RegularPadId,
            IcIndex: entry.IcIndex,
            DiffIndex: reg?.DiffIndex,
            Score: reg is null ? null : inputs.Assignment.CadAssignedScore[c],
            BestScore: scan.Best[c],
            SecondScore: scan.Second[c],
            Margin: scan.Best[c] - scan.Second[c],
            TopCandidates: scan.TopCandidates[c]);
    }

    private static void AddUnmappedRegularIssues(ReportInputs inputs, IssueTally tally)
    {
        var regCount = inputs.RegPads.Count;
        for (var i = 0; i < regCount; i++)
        {
            if (inputs.Assignment.RegToCad[i] >= 0)
            {
                continue;
            }

            if (!inputs.Scan.RegularHasOverlapEvidence[i])
            {
                continue;
            }

            var reg = inputs.RegPads[i];
            tally.Issues.Add(new DxfRegularMappingIssue(
                DxfRegularMappingIssueKind.UnmappedRegular,
                $"diff{reg.DiffIndex} (IC{reg.IcIndex}, regId {reg.RegularPadId}).",
                RegularPadIndex: reg.RegularPadId,
                IcIndex: reg.IcIndex,
                DiffIndex: reg.DiffIndex));

            MaybeReportProgress(
                inputs.ReportProgress,
                0.95 + (0.04 * (i + 1) / Math.Max(1, regCount)),
                i + 1,
                regCount,
                interval: 128);
        }
    }

    private static DxfRegularMappingReport BuildReport(ReportInputs inputs, int mappedCount, IssueTally tally)
    {
        var settings = inputs.Settings;
        var cadCount = inputs.CadPads.Count;
        var regCount = inputs.RegPads.Count;
        var unmappedCadCount = cadCount - mappedCount;
        var unmappedRegularCount = inputs.Assignment.RegToCad.Count(x => x < 0);

        var issues = tally.Issues;
        var totalIssueCount = issues.Count;
        var issuesTruncated = issues.Count > settings.MaxReportIssues;
        if (issuesTruncated)
        {
            issues = TruncateKeepingDuplicates(issues, settings.MaxReportIssues);
        }

        var sampleIssues = issues.Take(Math.Min(settings.MaxSampleIssues, issues.Count)).ToList();

        var hasIssues = issues.Count > 0;

        var summary = $"mapped={mappedCount}, unmappedCad={unmappedCadCount}, unmappedRegular={unmappedRegularCount}, lowConf={tally.LowConfidenceCount}, ambiguous={tally.AmbiguousCount}, duplicateDiff={tally.DuplicateDiffCount}";

        return new DxfRegularMappingReport(
            cadCount,
            regCount,
            mappedCount,
            unmappedCadCount,
            unmappedRegularCount,
            tally.LowConfidenceCount,
            tally.AmbiguousCount,
            hasIssues,
            summary,
            TotalIssueCount: totalIssueCount,
            IssuesTruncated: issuesTruncated,
            Issues: issues,
            sampleIssues,
            DuplicateDiffCount: tally.DuplicateDiffCount);
    }

    // The report counts its rows, so duplicate rows take their slots first. Otherwise a truncated report reads
    // "no duplicate" while the Step 4 panel lists groups. The order of the kept rows does not change.
    private static List<DxfRegularMappingIssue> TruncateKeepingDuplicates(List<DxfRegularMappingIssue> issues, int maxCount)
    {
        var duplicateSlots = Math.Min(maxCount, issues.Count(static issue => issue.Kind == DxfRegularMappingIssueKind.DuplicateDiff));
        var otherSlots = maxCount - duplicateSlots;
        var kept = new List<DxfRegularMappingIssue>(maxCount);
        foreach (var issue in issues)
        {
            if (issue.Kind == DxfRegularMappingIssueKind.DuplicateDiff)
            {
                if (duplicateSlots-- > 0)
                {
                    kept.Add(issue);
                }
            }
            else if (otherSlots-- > 0)
            {
                kept.Add(issue);
            }
        }

        return kept;
    }

    private static void ReportProgress(Action<double>? reportProgress, double value)
    {
        if (reportProgress is null)
        {
            return;
        }

        reportProgress(Math.Clamp(value, 0.0, 1.0));
    }

    private static void MaybeReportProgress(
        Action<double>? reportProgress,
        double value,
        int processed,
        int total,
        int interval)
    {
        if (reportProgress is null || total <= 0)
        {
            return;
        }

        if (processed >= total || processed % interval == 0)
        {
            ReportProgress(reportProgress, value);
        }
    }

    private readonly record struct CandidateLimits(int Padding, int CandidateNumber, int DiagnosticTopK, int RetainCount);

    private readonly record struct CandidateScan(
        List<CandidatePair> Pairs,
        List<DxfRegularMappingCandidate>[] TopCandidates,
        double[] Best,
        double[] Second,
        bool[] CadHasOverlapEvidence,
        bool[] RegularHasOverlapEvidence);

    private readonly record struct PadAssignment(int[] CadToReg, int[] RegToCad, double[] CadAssignedScore);

    private readonly record struct ReportInputs(
        IReadOnlyList<CadPad> CadPads,
        IReadOnlyList<RegularPad> RegPads,
        IndexMappingSettings Settings,
        CandidateScan Scan,
        PadAssignment Assignment,
        CurrentCadAssignments Current,
        Action<double>? ReportProgress)
    {
        public IReadOnlyDictionary<int, int>? ExpectedDiffIndexByCadId => Current.DiffIndexByCadId;
    }

    private readonly record struct CurrentCadAssignments(
        IReadOnlyDictionary<int, int>? DiffIndexByCadId,
        IReadOnlyDictionary<int, int>? IcIndexByCadId);

    private sealed class IssueTally(int capacity)
    {
        public List<DxfRegularMappingIssue> Issues { get; } = new(capacity);

        public int LowConfidenceCount { get; set; }

        public int AmbiguousCount { get; set; }

        public int DuplicateDiffCount { get; set; }
    }
}

/// <summary>Suggested pad pairs and their mapping diagnostics.</summary>
/// <param name="Pairs">The accepted one-to-one pairs in CAD source order.</param>
/// <param name="Report">Counts, issues and optional visibility-mask audit rows.</param>
public sealed record DxfRegularMappingResult(
    IReadOnlyList<DxfRegularMappingPair> Pairs,
    DxfRegularMappingReport Report);

/// <summary>One accepted CAD-to-regular mapping suggestion.</summary>
/// <param name="DxfIndex">The current output diff index when supplied, otherwise the zero-based CAD input position.</param>
/// <param name="CadPadId">The stable CAD pad ID.</param>
/// <param name="RegularPadIndex">The stable regular pad ID.</param>
/// <param name="IcIndex">The zero-based regular IC index.</param>
/// <param name="DiffIndex">The zero-based regular diff index within the IC.</param>
/// <param name="Score">The geometric score from zero to one; higher values rank first.</param>
public sealed record DxfRegularMappingPair(
    int DxfIndex,
    int CadPadId,
    int RegularPadIndex,
    int IcIndex,
    int DiffIndex,
    double Score);

/// <summary>Counts and issues shown by the mapping verification report.</summary>
/// <param name="CadCount">The input CAD pad count.</param>
/// <param name="RegularCount">The input regular pad count.</param>
/// <param name="MappedCount">The accepted pair count.</param>
/// <param name="UnmappedCadCount">The number of CAD pads without a pair.</param>
/// <param name="UnmappedRegularCount">The number of regular pads without a pair.</param>
/// <param name="LowConfidenceCount">The count of assigned pairs below the score threshold.</param>
/// <param name="AmbiguousCount">The count of CAD pads whose leading candidates are too close.</param>
/// <param name="HasIssues">Whether the retained issue list is nonempty.</param>
/// <param name="Summary">The readable mapping-count summary.</param>
/// <param name="TotalIssueCount">The issue count before report truncation.</param>
/// <param name="IssuesTruncated">Whether issue rows were dropped by the configured limit.</param>
/// <param name="Issues">Retained issues, with duplicate-diff rows given priority when truncating.</param>
/// <param name="SampleIssues">The limited leading sample of retained issues.</param>
/// <param name="MaskAuditRows">Optional visibility-mask audit rows; null when the mask audit was not attached.</param>
/// <param name="MaskChangedCount">The number of seeds changed by the visibility mask.</param>
/// <param name="MaskRemovedCount">The number of seeds removed by the visibility mask.</param>
/// <param name="DuplicateDiffCount">The count of visible CAD pads sharing a current IC and diff index.</param>
public sealed record DxfRegularMappingReport(
    int CadCount,
    int RegularCount,
    int MappedCount,
    int UnmappedCadCount,
    int UnmappedRegularCount,
    int LowConfidenceCount,
    int AmbiguousCount,
    bool HasIssues,
    string Summary,
    int TotalIssueCount,
    bool IssuesTruncated,
    IReadOnlyList<DxfRegularMappingIssue> Issues,
    IReadOnlyList<DxfRegularMappingIssue> SampleIssues,
    IReadOnlyList<DxfRegularMaskAuditRow>? MaskAuditRows = null,
    int MaskChangedCount = 0,
    int MaskRemovedCount = 0,
    int DuplicateDiffCount = 0);

/// <summary>The reason a mapping needs manual review.</summary>
public enum DxfRegularMappingIssueKind
{
    /// <summary>The CAD and regular pad counts differ.</summary>
    CountMismatch = 0,
    /// <summary>A CAD pad has no assigned regular pad.</summary>
    UnmappedCad = 1,
    /// <summary>A regular pad with overlap evidence has no assigned CAD pad.</summary>
    UnmappedRegular = 2,
    /// <summary>The assigned geometric score is below the configured threshold.</summary>
    LowConfidence = 3,
    /// <summary>The leading candidate scores are too close under the configured margin.</summary>
    Ambiguous = 4,
    /// <summary>Visible CAD pads share the same current IC and diff index.</summary>
    DuplicateDiff = 5,
}

/// <summary>A mapping diagnostic with the evidence available for that issue.</summary>
/// <param name="Kind">The review reason.</param>
/// <param name="Message">The readable diagnostic message.</param>
/// <param name="DxfIndex">The current output diff index or zero-based CAD input position; null when not applicable.</param>
/// <param name="CadPadId">The CAD pad ID, or null when not applicable.</param>
/// <param name="RegularPadIndex">The regular pad ID, or null when no regular pad is associated.</param>
/// <param name="IcIndex">The zero-based IC index, or null when not applicable.</param>
/// <param name="DiffIndex">The zero-based per-IC diff index, or null when not applicable.</param>
/// <param name="Score">The assigned geometric score from zero to one, or null when absent.</param>
/// <param name="BestScore">The highest candidate score, or null when not supplied.</param>
/// <param name="SecondScore">The second-highest candidate score, or null when not supplied.</param>
/// <param name="Margin">The highest score minus the second-highest score, or null when not supplied.</param>
/// <param name="TopCandidates">Ranked candidate details, or null when not supplied.</param>
public sealed record DxfRegularMappingIssue(
    DxfRegularMappingIssueKind Kind,
    string Message,
    int? DxfIndex = null,
    int? CadPadId = null,
    int? RegularPadIndex = null,
    int? IcIndex = null,
    int? DiffIndex = null,
    double? Score = null,
    double? BestScore = null,
    double? SecondScore = null,
    double? Margin = null,
    IReadOnlyList<DxfRegularMappingCandidate>? TopCandidates = null);

/// <summary>A ranked regular-pad candidate for a CAD pad.</summary>
/// <param name="RegularPadIndex">The stable regular pad ID.</param>
/// <param name="IcIndex">The zero-based IC index.</param>
/// <param name="DiffIndex">The zero-based diff index within the IC.</param>
/// <param name="Score">The geometric score from zero to one; higher values rank first.</param>
public sealed record DxfRegularMappingCandidate(
    int RegularPadIndex,
    int IcIndex,
    int DiffIndex,
    double Score);
