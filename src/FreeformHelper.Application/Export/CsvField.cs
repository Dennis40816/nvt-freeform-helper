using System.Text;

namespace FreeformHelper.Application.Export;

internal static class CsvField
{
    public static void Append(StringBuilder builder, string value, bool endOfRow = false)
    {
        builder.Append('"').Append(value.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
        if (endOfRow)
        {
            builder.AppendLine();
            return;
        }

        builder.Append(',');
    }
}
