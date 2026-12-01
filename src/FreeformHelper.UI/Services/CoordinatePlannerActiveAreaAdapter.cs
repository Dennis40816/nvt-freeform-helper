using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.Services;

public static class CoordinatePlannerActiveAreaAdapter
{
    public static CoordinatePlannerActiveAreaResolution Resolve(
        CoordinatePlannerWorkspaceSession session,
        string? requestedLayerName)
    {
        ArgumentNullException.ThrowIfNull(session);
        return CoordinatePlannerActiveAreaResolver.Resolve(
            session.Grid, session.CadPads, session.VisibleLayerNames, requestedLayerName);
    }
}
