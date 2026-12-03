using System.Globalization;
using System.Text.RegularExpressions;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Parses To Full diagnostic rows for notch details and the pad inspector trace.
/// </summary>
public static class NotchToFullDiagnosticLine
{
    /// <summary>
    /// Regular expression for one To Full diagnostic line, with one named group per field. The owners,
    /// owner count, owner share, candidate and rule parts are optional.
    /// </summary>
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

    /// <summary>Parses the first diagnostic entry found in the text, ignoring letter case. Text before or after the match is allowed.</summary>
    /// <param name="line">One diagnostic line.</param>
    /// <param name="parsed">The parsed entry, or the default value when parsing fails.</param>
    /// <returns>False when the text does not match <see cref="Pattern"/> or a required number cannot be parsed.</returns>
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

/// <summary>The fields of one parsed To Full diagnostic line. Areas are in squared coordinate units of the pads.</summary>
/// <param name="IcIndex">The IC number as written in the line. The application writes it one-based.</param>
/// <param name="DiffIndex">Diff index of the regular pad within its IC.</param>
/// <param name="RegularPadId">ID of the regular pad.</param>
/// <param name="OverlapArea">The <c>ov</c> field: area where the CAD pad overlaps the regular pad.</param>
/// <param name="SourceArea">The <c>src</c> field: source area of the expansion.</param>
/// <param name="BlockedArea">The <c>blk</c> field: area blocked from expansion.</param>
/// <param name="ReachableArea">The <c>reach</c> field: area reachable by the CAD pad. The application writes at least the overlap area, and exactly it when To Full is not applied.</param>
/// <param name="BlockerCount">The <c>blocker</c> field. The application writes the number of blocker candidate CAD pads.</param>
/// <param name="OwnerCadPadIds">
/// Integer tokens of the <c>owners</c> field, split at <c>|</c> or <c>;</c>. Empty when the field is absent or <c>-</c>.
/// Other tokens are skipped. A signed token such as a <c>+N</c> truncation marker is read as a number.
/// </param>
/// <param name="OwnerShareText">The trimmed <c>ownerShare</c> text, kept unparsed; empty when the field is absent.</param>
/// <param name="IsBoundary">True when the <c>boundary</c> flag is Y.</param>
/// <param name="IsCandidate">True when the <c>candidate</c> flag is Y or is absent.</param>
/// <param name="IsToFull">True when the <c>tofull</c> flag is Y.</param>
/// <param name="RuleCode">The rule code in parentheses, or an empty string when absent.</param>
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
