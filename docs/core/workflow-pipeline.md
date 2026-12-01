# Workflow Pipeline (Non-Notch Architecture)
Last updated: 2026-08-08

## Purpose
- Centralize Step dependencies, downstream invalidation cleanup, and automatic replay rules after Load Project.
- Reduce scattered conditional branches in the ViewModel so that future AI agents/people can trace the flow through a single rule table.

## Current Single Source
- `src/FreeformHelper.UI/Services/WorkflowPipelineService.cs`

## Rule One: Downstream Invalidation
- Step1 changes: clear Step2~Step5
- Step2 changes: clear Step3~Step5
- Step3 changes: clear Step4~Step5
- Step4 changes: clear Step5

## Rule Two: Step Expansion Focus on the Right
- `BuildExpansionState(activeStep)` determines that only the current step is expanded and the others are collapsed.
- The VM no longer manually defines multiple sets of `IsStepXExpanded = ...`.

## Rule Two Supplement: Main Flow After Success
- Expand Step2 after Step1 succeeds.
- Expand Step3 after Step2 succeeds, because Step3 currently includes compensation guards that affect Simulation / Step5 C export.
- Expand Step4 after Step3 succeeds.
- Expand Step5 after Step4 succeeds.
- Step4 remains optional diagnostics; Step3 is not merely a debug step and cannot simply be skipped in the main flow.

This describes current g1 production behavior, not the final operator-flow contract. `WorkflowStepGateService` already allows Step5 to be independent of Step4, so the R13.305 target is to expand Step5 directly after Step3 succeeds; Step4 mapping diagnostics and Step6 validation move to an unnumbered Diagnostics/Inspector entry. That UI move must wait until the R13.301/R13.302 draft/typed invalidation owner is stable; this documentation calibration must not pretend it has already been implemented.

## Rule Three: Single Entry for Step Execution/Clearing
- The VM provides unified entries:
  - `RunWorkflowStepAsync(WorkflowStepId)` (currently supports Step1~Step4)
  - `ClearWorkflowStep(WorkflowStepId)` (supports Step1~Step5)
- Runtime CLI delegates through `RunWorkflowStepAsync`; the right-side UI commands still call each Step handler directly. Both share the same underlying handlers and pipeline policy, but do not yet share a single execution entry, and `RunWorkflowStepAsync` is still a switch. Clear actions already share `ClearWorkflowStep`.
- Benefits:
  - Consistent behavior (consistent state updates, step expansion, and clearing side effects)
  - Lower debugging costs caused by CLI/UI behavior differences

Step1-4 readiness is projected from `WorkflowExecutionState`, owned by the workflow coordinator. Each accepted run captures project identity, input revision and execution revision. Successful empty results are Completed. Input changes mark the affected result and its dependents Stale; failed, cancelled and superseded runs do not publish current results. Publication rechecks the accepted revision after awaiting the calculation; only the publisher records Completed after committing its payload. Direct commands and project replay publish through the same owners. The existing nonempty-match export prerequisite is retained separately from execution completion. Step4 scoring invalidation, open-report currency and Step5 presentation remain R13.302 item 4.

## Rule Four: Load Project Auto Replay
- Entry: `BuildProjectLoadReplayPlan(autoReplayStep2AfterLoad)`
- Current plan:
  - Always attempt Step1 replay
  - Also attempt Step2 replay when `AutoReplayStep2AfterProjectLoad=true`
- Each replay step reports:
  - Whether replay actually succeeded (`replayed`)
  - Elapsed milliseconds (`elapsed ms`)
  - Reason for skipping (such as the setting being disabled or prerequisites not being met)

## CLI Observability (load-project)
- `query load-project --path ...` returns `timings.stepReplay`:
  - `step1ReplayElapsedMs`
  - `step2ReplayElapsedMs`
  - `step1Replayed`
  - `step2Replayed`

## Recommendations for Future Extensions
- When adding Step6/Step7, do not add if/else directly in the VM; extend `WorkflowPipelineService` first.
- New replay conditions (such as Step3 preview replay) should also extend the replay plan instead of being hardcoded in the `LoadProject` flow.
