namespace FreeformHelper.Infrastructure.Project;

/// <summary>
/// Central place for project file schema constants.
/// Append-only policy: prefer adding new fields and migrating in place.
/// </summary>
public static class ProjectSchema
{
    /// <summary>The default schema tag for new project documents and missing tags filled during migration.</summary>
    public const string CurrentVersion = "2";
}

