namespace FreeformHelper.Application.Settings;

/// <summary>
/// Specifies how notch rows are selected before algorithm-specific row construction.
/// </summary>
public enum NotchComputationMode
{
    /// <summary>
    /// CAD-centric path: derive notch candidates from CAD-to-regular weighted allocation.
    /// </summary>
    CadAllocation = 1,
}
