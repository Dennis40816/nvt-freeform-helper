using Nvt.Core.RuntimeQuery;

namespace FreeformHelper.UI.Services;

/// <summary>
/// Argument answers that several runtime query commands share.
/// </summary>
internal static class RuntimeQueryCommandArguments
{
    /// <summary>Builds the failure for a required argument that the request does not give.</summary>
    public static RuntimeQueryResponseEnvelope Missing(string name, string command, string hint = "") =>
        RuntimeQueryResponseEnvelope.Failure(
            code: "INVALID_ARGUMENTS",
            message: $"Argument '--{name}' is required for query {command}.{hint}");

    /// <summary>
    /// Reads an optional integer argument. An absent argument gives <paramref name="fallback"/>.
    /// Returns the failure for an argument that the parser rejects.
    /// </summary>
    public static RuntimeQueryResponseEnvelope? ReadOptionalInt(
        IReadOnlyDictionary<string, string>? args,
        string name,
        int min,
        int max,
        int fallback,
        out int value)
    {
        if (RuntimeQueryArgumentParser.TryGetIntArg(args, name, min, max, out var parsed, out var error))
        {
            value = parsed;
            return null;
        }

        value = fallback;
        return error;
    }
}
