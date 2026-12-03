namespace FreeformHelper.Application.Services;

/// <summary>
/// Centralized workflow step dependency rules.
/// Keeps step gating logic in one place to avoid scattered ad-hoc checks.
/// </summary>
public sealed class WorkflowStepGateService
{
    // An unexecuted optional Step 2 is still allowed. A previously published tag set must be current.
    /// <summary>Allows unused optional freeform tags, but blocks a previously published tag result unless it is current.</summary>
    public static WorkflowStepGateResult ValidateNotchTagSource(WorkflowExecutionResult step2)
        => !step2.HasPublishedResult || step2.IsCurrent
            ? WorkflowStepGateResult.Allowed()
            : WorkflowStepGateResult.Blocked("Step 5: run Step 2 (Auto-detect freeforms) again before using stale tags.");

    /// <summary>Checks the selected step prerequisites and returns the reason when blocked. An unknown step is blocked.</summary>
    public static WorkflowStepGateResult Validate(WorkflowStepId step, in WorkflowStateSnapshot snapshot)
    {
        return step switch
        {
            WorkflowStepId.Step1Match => ValidateStep1(snapshot),
            WorkflowStepId.Step2Freeform => ValidateStep2(snapshot),
            WorkflowStepId.Step3NotchPreview => ValidateStep3(snapshot),
            WorkflowStepId.Step4IndexDiagnostics => ValidateStep4(snapshot),
            WorkflowStepId.Step5Export => ValidateStep5(snapshot),
            _ => WorkflowStepGateResult.Blocked("Unknown workflow step."),
        };
    }

    private static WorkflowStepGateResult ValidateStep1(in WorkflowStateSnapshot s)
    {
        if (!s.HasGrid || !s.HasCad)
        {
            return WorkflowStepGateResult.Blocked("Step 1: import DXF and build grid first.");
        }

        return WorkflowStepGateResult.Allowed();
    }

    private static WorkflowStepGateResult ValidateStep2(in WorkflowStateSnapshot s)
    {
        var step1 = ValidateStep1(s);
        if (!step1.IsAllowed)
        {
            return WorkflowStepGateResult.Blocked("Step 2: import DXF and run Step 1 first.");
        }

        if (!s.HasStep1Result)
        {
            return WorkflowStepGateResult.Blocked("Step 2: run Step 1 (Match) first.");
        }

        return WorkflowStepGateResult.Allowed();
    }

    private static WorkflowStepGateResult ValidateStep3(in WorkflowStateSnapshot s)
    {
        var step1 = ValidateStep1(s);
        if (!step1.IsAllowed)
        {
            return WorkflowStepGateResult.Blocked("Step 3: import DXF and build grid first.");
        }

        if (!s.HasStep1Result)
        {
            return WorkflowStepGateResult.Blocked("Step 3: run Step 1 (Match) first.");
        }

        return WorkflowStepGateResult.Allowed();
    }

    private static WorkflowStepGateResult ValidateStep4(in WorkflowStateSnapshot s)
    {
        var step1 = ValidateStep1(s);
        if (!step1.IsAllowed)
        {
            return WorkflowStepGateResult.Blocked("Step 4: import DXF and build grid first.");
        }

        if (!s.HasStep1Result)
        {
            return WorkflowStepGateResult.Blocked("Step 4: run Step 1 (Match) first.");
        }

        return WorkflowStepGateResult.Allowed();
    }

    private static WorkflowStepGateResult ValidateStep5(in WorkflowStateSnapshot s)
    {
        var step1 = ValidateStep1(s);
        if (!step1.IsAllowed)
        {
            return WorkflowStepGateResult.Blocked("Step 5: import DXF and run Step 1 first. Step 4 is optional diagnostics.");
        }

        if (!s.HasMatchLinks)
        {
            return WorkflowStepGateResult.Blocked("Step 5: run Step 1 (Match) first. Step 4 diagnostics is optional.");
        }

        return WorkflowStepGateResult.Allowed();
    }
}

/// <summary>The workflow action whose prerequisites are being checked.</summary>
public enum WorkflowStepId
{
    /// <summary>Match CAD pads to the regular grid.</summary>
    Step1Match = 1,
    /// <summary>Detect regular-pad freeform tags from matches.</summary>
    Step2Freeform = 2,
    /// <summary>Build the compensation preview.</summary>
    Step3NotchPreview = 3,
    /// <summary>Run optional index mapping diagnostics.</summary>
    Step4IndexDiagnostics = 4,
    /// <summary>Export generated output.</summary>
    Step5Export = 5,
}

/// <summary>Inputs and current result availability used to gate workflow actions.</summary>
/// <param name="HasCad">Whether CAD input is available.</param>
/// <param name="HasGrid">Whether a regular grid is available.</param>
/// <param name="HasStep1Result">Whether Match has a current result.</param>
/// <param name="HasStep2Result">Whether freeform detection has a current result.</param>
/// <param name="HasStep3Result">Whether preview generation has a current result.</param>
/// <param name="HasStep4Result">Whether index diagnostics has a current result.</param>
public readonly record struct WorkflowStateSnapshot(
    bool HasCad,
    bool HasGrid,
    bool HasStep1Result,
    bool HasStep2Result,
    bool HasStep3Result,
    bool HasStep4Result)
{
    /// <summary>Whether the current Match result contains links that permit export.</summary>
    public bool CanExportMatch { get; init; } = true;
    /// <summary>A current Match run that also found links. A completed run can be empty.</summary>
    internal bool HasMatchLinks => HasStep1Result && CanExportMatch;
    /// <summary>The latest execution result for matching.</summary>
    public WorkflowExecutionResult Step1 { get; init; }
    /// <summary>The latest execution result for freeform detection.</summary>
    public WorkflowExecutionResult Step2 { get; init; }
    /// <summary>The latest execution result for preview generation.</summary>
    public WorkflowExecutionResult Step3 { get; init; }
    /// <summary>The latest execution result for index diagnostics.</summary>
    public WorkflowExecutionResult Step4 { get; init; }
    /// <summary>The latest execution result for export.</summary>
    public WorkflowExecutionResult Step5 { get; init; }
}

/// <summary>Whether a workflow action may proceed and the reason when blocked.</summary>
/// <param name="IsAllowed">Whether the action may proceed.</param>
/// <param name="Message">The blocking explanation, or null for an allowed result.</param>
public readonly record struct WorkflowStepGateResult(bool IsAllowed, string? Message)
{
    /// <summary>Creates an allowed result with no message.</summary>
    public static WorkflowStepGateResult Allowed() => new(true, null);

    /// <summary>Creates a blocked result with a required nonblank explanation.</summary>
    public static WorkflowStepGateResult Blocked(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new WorkflowStepGateResult(false, message);
    }
}
