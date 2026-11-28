namespace FreeformHelper.Application.Settings;

/// <summary>
/// Identifies the current computation pipeline in persisted projects and export metadata.
/// </summary>
public enum NotchComputationMode
{
    /// <summary>
    /// CAD-centric path: derive notch candidates from CAD-to-regular weighted allocation.
    /// </summary>
    CadAllocation = 1,
}
