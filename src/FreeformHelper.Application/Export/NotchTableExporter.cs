using System.Globalization;
using System.Text;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Export;

/// <summary>Serializes a notch table to text: a CSV listing or FW-style C source.</summary>
public sealed class NotchTableExporter
{
    private const int CsvPayloadColumnCount = 9;

    /// <summary>Writes all rows of the table as CSV text with one header line.</summary>
    /// <param name="table">The table to write. A table without rows gives only the header line.</param>
    /// <returns>
    /// The rows ordered by IC index, diff index, version, regular pad ID and CAD pad ID, rows without a CAD pad last.
    /// <c>row_number</c> and <c>ic_number</c> are one-based; <c>ic_index</c> is zero-based. <c>payload_width</c> is the
    /// number of row values. There are nine payload columns: missing values stay empty and further values are not written.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="table"/> is null.</exception>
    public static string ExportAsCsv(NotchTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        var orderedRows = table.Rows
            .OrderBy(r => r.IcIndex)
            .ThenBy(r => r.DiffIndex)
            .ThenBy(r => (int)r.Version)
            .ThenBy(r => r.RegularPadIndex)
            .ThenBy(r => r.CadPadId ?? int.MaxValue)
            .ToList();

        var sb = new StringBuilder();
        sb.Append("row_number,version,version_code,ic_index,ic_number,fw_diff_idx,regular_pad_id,cad_pad_id,payload_width");
        for (var index = 0; index < CsvPayloadColumnCount; index++)
        {
            sb.Append(CultureInfo.InvariantCulture, $",payload_{index + 1:00}");
        }

        sb.AppendLine(",comment");

        for (var rowIndex = 0; rowIndex < orderedRows.Count; rowIndex++)
        {
            var row = orderedRows[rowIndex];
            var values = row.Values ?? Array.Empty<int>();
            sb.Append(rowIndex + 1).Append(',')
              .Append(ToCsvVersionLabel(row.Version)).Append(',')
              .Append((int)row.Version).Append(',')
              .Append(row.IcIndex).Append(',')
              .Append(row.IcIndex + 1).Append(',')
              .Append(row.DiffIndex).Append(',')
              .Append(row.RegularPadIndex).Append(',')
              .Append(row.CadPadId?.ToString(CultureInfo.InvariantCulture) ?? "")
              .Append(',')
              .Append(values.Length);

            for (var index = 0; index < CsvPayloadColumnCount; index++)
            {
                sb.Append(',');
                if (index < values.Length)
                {
                    sb.Append(values[index]);
                }
            }

            sb.Append(',');
            CsvField.Append(sb, row.Comment ?? string.Empty, endOfRow: true);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Exports the table as FW-style C source. <paramref name="activeRegularPadIds"/> is ignored: the C export no
    /// longer depends on the active regular set. The parameter stays so the public signature does not change.
    /// </summary>
    public static string ExportAsCInitializer(
        NotchTable table,
        CadPadSet cad,
        RegularGrid grid,
        ProjectSettings settings,
        NotchExportProfile profile = NotchExportProfile.Release,
        IReadOnlySet<int>? activeRegularPadIds = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(cad);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(settings);

        if (table.Rows.Count == 0)
        {
            return "// Notch table is empty.\n";
        }

        return NotchFirmwareCExporter.Export(table, grid, settings, profile);
    }

    private static string ToCsvVersionLabel(NotchAlgorithmVersion version)
    {
        var display = version.ToDisplayLabel();
        return display.StartsWith("v", StringComparison.OrdinalIgnoreCase)
            ? display[1..]
            : display;
    }
}
