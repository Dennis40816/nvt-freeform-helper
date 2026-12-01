using System.Globalization;
using System.Text.RegularExpressions;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Parses To Full diagnostic rows for notch details and the pad inspector trace.
/// </summary>
public static class NotchToFullDiagnosticLine
{
    public const string Pattern =
        @"IC(?<ic>\d+)\/diff(?<diff>-?\d+)\s+reg(?<reg>\d+)\s*:\s*" +
        @"ov=(?<ov>[-\d.]+),\s*" +
        @"src=(?<src>[-\d.]+),\s*" +
        @"blk=(?<blk>[-\d.]+),\s*" +
        @"reach=(?<reach>[-\d.]+),\s*" +
        @"blocker=(?<blocker>\d+)," +
        @"(?:\s*owners=(?<owners>[^,]+),)?" +
        @"(?:\s*ownerCnt=\d+,)?" +
        @"(?:\s*ownerShare=(?<ownershare>[^,]+),)?" +
        @"\s*boundary=(?<boundary>[YN])," +
        @"(?:\s*candidate=(?<candidate>[YN]),)?" +
        @"\s*tofull=(?<tofull>[YN])" +
        @"(?:\s*\((?<rule>[A-Z_]+)\))?";

    private static readonly char[] _diagnosticOwnerSeparators = ['|', ';'];

    public static bool TryParse(string line, out NotchToFullDiagnosticEntry parsed)
    {
        var match = Regex.Match(line, Pattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            parsed = default;
            return false;
        }

        if (!int.TryParse(match.Groups["ic"].Value, out var icIndex) ||
            !int.TryParse(match.Groups["diff"].Value, out var diffIndex) ||
            !int.TryParse(match.Groups["reg"].Value, out var regularPadId) ||
            !double.TryParse(match.Groups["ov"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var overlapArea) ||
            !double.TryParse(match.Groups["src"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var sourceArea) ||
            !double.TryParse(match.Groups["blk"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var blockedArea) ||
            !double.TryParse(match.Groups["reach"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var reachableArea) ||
            !int.TryParse(match.Groups["blocker"].Value, out var blockerCount))
        {
            parsed = default;
            return false;
        }

        var owners = new List<int>();
        var ownersToken = match.Groups["owners"].Success
            ? match.Groups["owners"].Value
            : string.Empty;
        if (!string.IsNullOrWhiteSpace(ownersToken) && !string.Equals(ownersToken.Trim(), "-", StringComparison.Ordinal))
        {
            foreach (var token in ownersToken.Split(_diagnosticOwnerSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (int.TryParse(token, out var ownerId))
                {
                    owners.Add(ownerId);
                }
            }
        }

        var ownerShareText = match.Groups["ownershare"].Success
            ? match.Groups["ownershare"].Value.Trim()
            : string.Empty;

        parsed = new NotchToFullDiagnosticEntry(
            IcIndex: icIndex,
            DiffIndex: diffIndex,
            RegularPadId: regularPadId,
            OverlapArea: overlapArea,
            SourceArea: sourceArea,
            BlockedArea: blockedArea,
            ReachableArea: reachableArea,
            BlockerCount: blockerCount,
            OwnerCadPadIds: owners,
            OwnerShareText: ownerShareText,
            IsBoundary: string.Equals(match.Groups["boundary"].Value, "Y", StringComparison.OrdinalIgnoreCase),
            IsCandidate: !match.Groups["candidate"].Success ||
                         string.Equals(match.Groups["candidate"].Value, "Y", StringComparison.OrdinalIgnoreCase),
            IsToFull: string.Equals(match.Groups["tofull"].Value, "Y", StringComparison.OrdinalIgnoreCase),
            RuleCode: match.Groups["rule"].Success ? match.Groups["rule"].Value : string.Empty);
        return true;
    }
}

public readonly record struct NotchToFullDiagnosticEntry(
    int IcIndex,
    int DiffIndex,
    int RegularPadId,
    double OverlapArea,
    double SourceArea,
    double BlockedArea,
    double ReachableArea,
    int BlockerCount,
    IReadOnlyList<int> OwnerCadPadIds,
    string OwnerShareText,
    bool IsBoundary,
    bool IsCandidate,
    bool IsToFull,
    string RuleCode);
