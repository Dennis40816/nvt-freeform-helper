# Behavior inventory

## Screen naming (1.0.0)

| Old screen text | Current screen text |
| --- | --- |
| Compensation model | Allocation area |
| Current (Gain) | Expanded area |
| Conservative (No Gain) | Overlap area |
| To Full | Expand to empty |
| To Regular(Undo NF) | Area restore |
| Disabled (compensation) | Off (baseline) |
| Combine (V2.2 row) | Total % |
| Combined (Pad Info) | Total coverage |
| Combine / split (DXF) | Merge / Split |
| Target coverage guard / cap | Target cap |
| Boundary virtual-area cap / ToFull area cap | Expand limit |
| Multi-owner strict overlap (%) | Min overlap (%) |
| Keep To Full trace | Expand reasons |
| Use To Full rule engine | Use Expand to empty rules |
| Notch gate TH | Min share |
| v2.1 / v2.2 (format pickers) | V2.1 (per target) / V2.2 (per source) |
| Release / Debug | Release / Debug (unchanged) |
| MAIN / CONT (screen rows) | Main / More |

Only presentation names change. Project JSON, Runtime CLI keys and outputs, firmware fields, raw flags and exported bytes keep their existing names. Preview labels use Expand Preview / Expand overlay / Expand layer stage; trace labels use Expand reasons.

Last updated: 2026-11-30

Current document baseline: FreeformHelper g1 current-state audit, production evidence commit `ef08945`. Historical stale-checks preserve decision context; the R13.005 calibration sections represent the current owner/result/reader state.

## S10.10 stale-check（2026-03-08）
- DXF edit behavior has been extended to the full project state:
  - `Save Project` saves the `Hidden / Merged / Layer move` state of DXF edits.
  - `Load Project` replays the same DXF edit state, rather than restoring only hidden.
- Left-side `DXF edits` contract:
  - The `Hidden / Merged / Moved` summary badges are clickable entries that open the `DXF edit details` modal.
  - `Reset all DXF edits` resets all three types of changes: hidden, combined, and layer move, rather than restoring only hidden.
  - `Remove combined` clears only the currently selected combined group, not all groups.
- `DXF edit details` modal contract:
  - Displays currently modified CAD pads in tabs by `Hidden / Merged / Moved` type.
  - Each row can `Focus` on AA/canvas and can also restore an individual change:
    - `Hidden` → restore hidden
    - `Merged` → clear combine group
    - `Moved` → restore original layer
- `Layers On / Off` contract:
  - This is an aggregate state display + batch action, not a single layer toggle.
  - `On` is considered active only when all layers are visible.
  - `Off` is considered active only when all layers are hidden.
- Layer search contract:
  - The `Search layers` box above the layer list filters the rows by name (every term, case-insensitive) and highlights the matches. It is the same control as in the layer image export window.
  - It only filters the list. Layer visibility and the bounds source layer do not change, and `Layers On / Off` still applies to all layers.
- Layer rename contract:
  - The row menu and F2 open the same editor. Enter or the check mark accepts a trimmed, nonempty name unique among the other rows regardless of case. Escape or the cross cancels.
  - A rename marks the project dirty and adds one undo entry. Like a layer move it closes pad info, clears selection, refilters CAD, resets Match and rebuilds without fitting the view.
  - The project maps original DXF names to current names in `dxfLayerRenames`. Restoring an original name removes its entry. Both DXF sources apply the map before pad edit replay. The source file stays untouched.
  - Export, reference and bounds use current names. Layer categories, saved visibility and shared image and Coordinate preferences use original names. A renamed row shows its original name in the tooltip.
  - `Esc` in the box and the clear button remove the query.
- `Export Notch Rows` hide / restore contract:
  - The panel can temporarily `Hide panel (inspect AA)`, while AA remains usable in the main view.
  - The restore methods are fixed:
    - `Restore` at the top right of the workspace
    - `Ctrl+Shift+E`
  - A top toast shows the restore methods when the panel is hidden.
  - Export blocks a table invalidated while row selection, the save dialog, or serialization is pending, reports "Notch table changed. Export again.", and writes no file; confirmed file type and version choices remain allowed. "Invalidated" means that the app reset the Step 5 result: running "Analyze mapping" does that even when the mapping does not change. When a Step 1 or Step 2 prerequisite is no longer met, the existing prerequisite message is reported instead, and no file is written.

## S11.18 stale-check（2026-03-10）
- The concrete UI host for `DXF edit details` is fixed as `DxfEditChangeListWindow`:
  - The only user entry is the left-side `DXF edits > Hidden / Merged / Moved` summary badges.
  - The window only projects the existing DXF edit project state and handles restore/focus actions; it should not contain another set of DXF edit logic.
- The `CAD load overlay` contract is fixed to a single path:
  - The only user-visible entries are `Open DXF` and `Load Project`.
  - Both workflows must be wrapped in a `RunWithCadLoadCanvasOverlayAsync(...)` scope, allowing the UI to render one frame before DXF load/apply/rebuild.
  - Display state depends only on `IsCadLoadCanvasOverlayVisible`; nested scopes must keep the overlay until the outermost scope ends.
  - The presentation container is fixed as the transparent top-level `CadLoadSpinnerWindow` launched by `CadLoadSpinnerProcessHost` (a separate helper process); the main window only sends show/hide through `IsCadLoadCanvasOverlayVisible`.
  - The spinner visibility guard must cover "overlay visible + spinner dash offset continuously changing + window hidden after the scope ends".

## S11.72 stale-check（2026-03-22）
- The `SeeRegular.csv` regular visibility mask contract now requires explicit import in `Step 1 · Geometry match`:
  - The entries are fixed:
    - `Import Regular Visibility Mask (SeeRegular.csv)`
    - `Use Regular Visibility Mask`
    - `Clear mask`
  - After `Load Project`, `SeeRegular.csv` is no longer automatically searched for or loaded from the same folder; only the mask path / embedded mask explicitly saved in the project snapshot can be restored.
- The regular visibility mask state is project-restored workflow state:
  - `Load Project` can restore the mask path / toggle in the project snapshot; an embed project prefers the embedded SeeRegular mask, which can still be restored when the path is invalid.
  - When the saved mask file is missing and the project has no embedded mask, `Load Project` reports a warning in the status text and in the Step 1 note. The toggle keeps its saved value, and `Step 4` and `Simulation` use the full grid.
  - Importing a mask while another one is enabled updates the CAD Output FW Diff assignment at once. Importing a mask with the same active pads keeps the current results.
  - After `Open DXF` succeeds, it clears the previously manually selected mask path and loaded result.
  - `Step 4` reads the current workflow snapshot mask directly; Notch generation consumes the CAD Output FW Diff assignment after the mask has been applied.
  - `Simulation` also uses the jointly generated notch table and intersects regular grid IDs with the active mask to form the active surface; it cannot currently be described as "Simulation only reads the table".
- `RegularVisibilityMaskUi.Summary` contract:
  - `not loaded`: not yet manually imported
  - `loaded but disabled`: imported, but the toggle is off
  - `enabled`: imported and currently constraining `Step 4 / Simulation`
  - `not found`: the selected mask file no longer exists and no embedded copy is available
  - `incompatible / failed`: CSV dimensions or parsing failed; this is diagnostic only and should not silently fall back to enabled

## S11 draw pipeline rewrite（2026-03-08）
- The per-frame data model of `PadCanvas` has converged on three layers:
  - `PadCanvasViewFrameSnapshot`
    - Single source: zoom / pan / bounds size / world viewport / world-to-screen transform.
  - `visible draw cache`
    - query cache: affected only by viewport and CAD/Regular data revision.
    - draw-list cache: affected only by query revision, selection/highlight/resource, and decimation conditions.
  - `PadCanvasRenderFrame`
    - Resolves `showRegular / showCad / lowDetail / secondaryVisualsDeferred / opacity / outline width` at the start of each frame's render.
- invalidation / refresh contract:
  - `RequestViewRefresh(...)` and `RequestVisualRefresh(...)` share a coalesced queue.
  - `ViewChanged` is raised only on paths that require it; visual-only changes should not synchronously trigger `ViewChanged`.
  - selection/highlight/resource changes invalidate only the draw-list cache and do not query viewport candidates again.
  - Only CAD/Regular data or viewport changes invalidate the query cache.
- navigation hot path contract:
  - Brief `transient low-detail` is allowed during zoom / pan / fit / focus.
  - `diff index overlay`、`notch preview overlays`、`match/notch ratio labels`、`axis labels`、`hover debug overlay`
    - Drawing may be deferred during the active navigation window.
    - A coalesced refresh draws them after navigation ends; the final result must be consistent.
  - `selection overlay`, box-selection rectangle, and core CAD/Regular geometry remain on the main drawing hot path.

## S11.8 Notch 2.2 per-CAD result path (R13.005 calibration)
- `NotchV22CompensationResult` is the primary result of the current UI/RuntimeQuery per-CAD numeric kernel:
  - `ToRegularRatio`
  - `ToFullRatio`
  - `CombinedRatio`
  - `IsToFullEnabled`
  - `Stage3Area`
- `IsToFullEnabled` contract:
  - Depends only on `RegularDebugInfos.Any(info => info.IsToFullApplied)`.
  - `IsToFullBoundaryCandidate` must no longer be used as a substitute.
- `Stage3Area` / `ToFullRatio` contract:
  - `Stage3Area = cadArea + Σ(max(0, ReachableArea - OverlapArea))`, counting only regulars with `IsToFullApplied`.
  - `ToFullRatio = max(1.0, Stage3Area / cadArea)`。
  - `CombinedRatio = ToRegularRatio * ToFullRatio` is a CAD-level diagnostic; the v2.2 row payload must not use it directly as a source-wide gain.
- `Target allocation` contract:
  - `NotchV22TargetAllocationService` must read `compensation.Stage3Area` and must not recalculate it through a path other than `cadArea * ToFullRatio` on its own.
  - `Expanded area` must use per-target Stage3 coverage: `stage3EffectiveAreaOnTarget / targetRegularArea`.
  - `Overlap area` must use per-target source overlap coverage: `overlapAreaOnTarget / targetRegularArea`; Expand to empty does not directly increase the target amount.
  - `ToRegularRatio = Σ(overlapArea / targetRegularArea)` is retained only as a CAD-level diagnostic; the whole-CAD `R` must no longer be aggregated first and then multiplied into each target share.
- `Per-IC CAD allocation pool` contract:
  - ordinary admission must use the Q7-positive predicate shared by `NotchAllocationService` and `BuildAllocations`; raw overlap quantized to Q7=0 does not constitute ordinary membership in that IC.
  - An IC mismatch must be excluded before geometry intersection; the membership query may short-circuit at the first positive Q7 allocation without building complete allocations/candidates.
  - A cross-IC CAD may enter every IC pool where it actually has a positive Q7 allocation and must not be excluded based only on its primary IC assignment. The existing empty-pool all-visible and selected-target inclusion fallbacks remain; the ordinary predicate must not be miswritten as an unconditional `iff`.
  - The actual pool is sorted by CAD ID; the pool component of cache identity uses ordered IDs and includes the count, and a same-count member swap must invalidate it.
  - For the A `[0,5]`, B `[5,15]` fixture, UI `ToRegular / ToFull / Combined` was deliberately corrected from `0.5 / 2 / 1` on the old primary-IC-only path to `0.5 / 1 / 0.5`, matching the generator.
- `Resolved result` contract:
  - `NotchV22ResolvedResultService` is the per-CAD projection entry for UI/query; it is not the repository-wide export source-of-truth.
  - `PadInspector`, `Notch preview`, and `RuntimeQuery query notch` read only the resolved result and must not independently rebuild `enabled / stage2 / stage3 / target allocation`. Notch Detail rows read generation explanations and the projected export table; its raw overlap allocation/Q7/freeform remains the existing view projection and is outside the target-allocation resolved model.
  - current boundary: normal `CadAllocation` export already has a separate Application-owned output-request-neutral candidate batch; matching export does not rebuild candidates because of versions, threshold, `NullValue`, or target guard/cap. Phases 1～3 resolution and phase 4 final projection are separated; concurrent Export/Simulation with the same CAD/grid/Step3/computation identity and generation epoch share one in-flight resolution task, while each caller still projects with the final request frozen at its own entry. A fingerprint hit still performs full computation-settings equality; a fault removes the task for retry; final-only changes retain the task/batch, while full invalidation advances the epoch, detaches the old task, and rejects its store/publish. Live UI guard/cap-only changes also retain Step3 revision, per-CAD sparse identity, and this batch, clearing only the current Step5 table/validation and notifying Simulation source revision; only a full Step5 clear evicts the batch and resets operation state. A generation request freezes cache generation epoch, Step5 final-projection revision, and Simulation source revision; completion may commit row count, last table, progress/flow, and caller continuation only when all three are still current, and the Simulation session also retains the accepted source revision from that request. The CurrentGain target guard reserves the original 100% only for row-less targets with an electrode in the same CAD output assignment used by export; targets with their own rows keep their retained-coverage calculation before Release no-op filtering. The V22 C exporter and simulation also share final node normalization from `NotchV22FirmwareProjector`; a batch request can reuse the exact resolved instance for the current single selected CAD, or return at most one identity-bound result after cold resolution and promote it back to the existing per-CAD owner after validating currentness. The batch still stores only compact candidate evidence, not polygons/debug results for all CADs. R13.101e makes normal generator/UI compensation build a complete `NotchV22CompensationContext` first; allocation/boundary/active/strict-query/policy evidence is no longer assembled from partial nullable values by the caller to control stage order; the old public API acts only as an adapter, explicitly empty allocations do not fall back to geometry, and final-output state still does not enter the context. Old numeric computation mode `0` is converted before validation, with a persistent English load notice also sent to the console. Old `lenScale` values are ignored. Only the current resolved-batch cache remains; V21 firmware output is preserved. V22 Notch Detail reads uncached generation evidence; compatibility and unsupported-mode detail retain the standalone resolved projection.

## S11.9 Notch 2.2 shared display projection（2026-03-09）
- `NotchDisplayProjector` is the single path for Notch 2.2 display strings:
  - normal anchored target-coverage combined ratio/overflow only formats `NotchV22TargetCoverageProjection`; target summary/compact line/card role consume only the `(IcIndex, DiffIndex)` membership of `EmittedTargets`; target admission, per-group rounding, and risk must not be recalculated in the UI.
  - `NotchV22TargetAllocationPolicy` owns the old all-target ratio fallback for unanchored compatibility and non-target-coverage modes; when `RawCombinedPercent == null`, target summary/line/role retain the existing strict-only display, while diagnostic target rows still display all targets.
  - `ToRegularRatioText`
  - `ToFullRatioText`
  - `CombinedRatioText`
  - `ToRegularValueText`
  - `ToFullValueText`
  - `CombinedValueText`
  - `Expand to empty reason`（short / full）
  - `Stage3AreaText`
  - `TargetAllocationSummaryText`
  - `TargetAllocationLines`
  - `OwnerSummaryText`
  - `formatted diagnostics`
- `PadInspector` contract:
  - `Reason / Area restore / Combined` must read the shared display projection and must not independently parse `diagnostics` or reconstruct ratio text.
- `PadInfo` contract:
  - The notch section of `CadPadInfoViewModel` (ratio / reason / stage3 / target summary / owner summary) must read the shared display projection.
- `Notch detail` contract:
  - The existing command and CAD Pad Info action open a scrollable detail window after uncached background generation. A changed project discards the pending result.
  - V22 MAIN/CONT rows and reasons project collector evidence and the export table, including FW diff projection and shared version/profile policy. No export cache is read or written.
  - The preview labels shares and neighbors; exact, emitted, omitted and guarded values explain each target. Multiple winning IC/source pairs use a selector; losing/ineligible CAD pads show the reason. Legacy or disabled V22 retains the preview and Q7 allocations with a prerequisite message.
  - Q7 allocations are collapsed initially; their values and the below-threshold warning are unchanged. ViewModels bind immutable presentations without recalculating allocation, rounding or candidate ordering.
- `RuntimeQuery` contract:
  - `query pad` / `query notch` may retain raw numeric payloads.
  - Display-oriented text output must be produced through the shared display projection rather than assembling strings independently.

## R13.005 result / reader matrix

There are currently two source-of-truth result scopes and a Simulation review projection derived from the generated table; they have not yet been combined into one repository-wide model:

| Result scope | Current owner / entry | Readers | Current second-pass debt |
| --- | --- | --- | --- |
| Per-CAD diagnostics | `NotchV22ResolvedResultService`; root VM revision/cache; combined-overflow and normal target effective membership are projected by `NotchV22TargetAllocationPolicy` | Step3 preview/Canvas, deferred Inspector, CAD PadInfo, RuntimeQuery `pad/notch/notch-stage/multi-owner` | normal UI readers and `query multi-owner` already consume the revisioned per-CAD result; public compatibility `NotchDetailUseCase.Build` still retains unanchored standalone behavior; `GetCrossIcOwnerSharesForRegularPad` still derives from geometry, and the display projector still parses diagnostics (R13.102/104) |
| Generated firmware artifact | `GenerateCurrentNotchTableAsync` -> `NotchExportGenerationCacheService` -> `NotchTableGenerator`; `NotchV22FirmwareProjector` owns final V22 node normalization | UI Step5 export, Notch Detail (uncached generation), Runtime export adapter, Simulation workspace, Step6/Runtime validation | The normal `CadAllocation` cache stores a compact output-request-neutral candidate batch; phases 1～3 are resolved once by an identity/epoch-bound task, and concurrent full-table consumers share the task before each performs phase 4 final projection. final-only changes do not detach the task; full invalidation detaches it and rejects old stores; faults can be retried, and fingerprint collisions still reject incorrect joins through full settings identity. Generation completion also checks currentness using the captured cache epoch, final-projection revision, and source revision. The V22 exporter and simulation now share the `SourceRows`/`NodesByIc` projection; the selected sparse bridge lets the batch reuse a warm result or return at most one CAD + anchor-keyed resolved result when cold, promoting it back to the same per-CAD owner after validating currentness, without retaining complete diagnostics for the other candidates. R13.101e has consolidated the complete evidence and policy for normal generator/UI compensation into a single context/compute path; the compatibility adapter and explicit-empty correction do not change the final request, row projection, or schema. V21/V22 final projectors and Step6/Runtime validation share an Application-owned `0..65535` null-sentinel guard; an invalid sentinel fails fast in the VM/direct UseCase, actual IPC returns the exact message through the existing `IPC_ERROR` envelope, and default-sentinel C is unchanged. Old mode `0` is migrated to mode `1` with a visible/console notice after load. The legacy row builders and request-specific table cache are removed. V21 firmware output is preserved |
| Simulation review | `NotchApplySimulationReviewUseCase` -> `NotchApplySimulationResult` / `SimulationSafetyAuditResult`; the EMS after-cap decision is owned by `SimulationSafetyAuditService.IsEmsAfterCapViolation`, and workspace/overview/export base severity, no-cell cap text, Copper replay severity, and Notch cap/target-cap guidance are owned respectively by `SimulationSafetyTextProjector.BuildStatusText`/`FormatEmsAfterCap`/`BuildReplayStatusText`/guidance builders; overview and physical-only export summary share `BuildPhysicalAuditSummaryText` evidence | `SimulationWorkspaceUseCase`, Simulation VM/overlay/validation, `CopperPillarPathReplayArtifactService`, export selection safety badge/summary, Step 3/5 Notch guidance, Runtime Query simulation regular snapshot, cell/overview/high-risk projections | This scope is a valid projection of the generated table; the active-surface mask is an additional explicit input, not a recalculation of Notch geometry. R13.104a-1 has consolidated the EMS predicate, a-4 through a-8 have consolidated workspace/overview/replay/export status and physical evidence, a-9 makes active Step 3/5 guidance read the current overview cap together, and a-10 further makes active Step 3 target-cap help use current target/EMS caps through the shared template. The guard editors and their help now appear only in the right Step 3 panel; the Settings draft properties remain for compatibility. The complete EMS-blocked dialog text retains the existing contract, the artifact row synchronizes the JSON-ignored global-flow fact, and the serialized schema is unchanged. Overview-only stale/unavailable remains at the boundary, `HasRisk` means only EMS danger, `NeedsAttention` also includes physical/stale, and `MarginToCap` serves only as numeric evidence; other hard-coded cap and cell/high-risk/export/replay display/text debt still awaits the R13.104 parent. |

Reader assessment:

- `Validation` only projects the generated `NotchTable` into DIRECT/IN/OUT trace and does not recalculate compensation, making it an acceptable single-result reader.
- `Runtime export` delegates to the same UI `ExportNotchCommand` through `RuntimeQueryUseCase`, making it an acceptable multi-entry/single-export-path.
- R13.102b-2 consolidated `query multi-owner` so that each request obtains only one revisioned `NotchV22ResolvedResult` built from the current setting or override; the visible-CAD guard prevents fallback calculation, the metadata snapshot does not build a default-threshold result, and rows/summary/rule trace are all projected from `resolved.Compensation.RegularDebugInfos`. R13.102a-2b-2 further connects the current selected result to the full batch session through a bounded bridge; the Runtime payload schema and query entry are unchanged.
- `GenerateCurrentNotchTableAsync` completion may publish only results whose epoch/projection/source identity captured at entry is still current; only current completion updates cache row count, last generated table, and the outer workflow, and the accepted Simulation session uses the captured source revision from that request rather than rereading the current revision at completion.
- CAD-level diagnostic `CombinedRatio`, firmware `CombinePercent`, and target-coverage projection remain distinct fields: normal anchored display reads the shared final-eligibility projection; unanchored/non-target compatibility display retains the Application-owned all-target fallback. Raw values must not be interchanged because of similar names.

## S4.6 stale-check（2026-03-05）
- This round was confirmed as "structural reorganization with unchanged behavior": `FreeformHelperViewModel.Selection*` and `NotchV22CompensationService*` have been split into partials, but their external contracts are unchanged.
- The deferred app settings contract still holds:
  - Enter deferred mode after `Load Project`: `MarkProjectLoadedForAppGeneralPersistence()` (called in `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Persistence.Project.cs`, defined in `src/FreeformHelper.UI/Services/AppGeneralPersistenceCoordinator.cs`)
  - Flush only after `Save Project` succeeds: `FlushDeferredAppGeneralSettingsIfNeeded()` (`src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Persistence.Project.cs` / `src/FreeformHelper.UI/Services/AppGeneralPersistenceCoordinator.cs`)
- The `Ctrl+S` contract still holds:
  - shortcut handler：`src/FreeformHelper.UI/Views/FreeformHelperView.InputAndShortcuts.cs`
  - Calls `SaveProjectAsync()` and displays a top toast: `SaveProjectFromShortcutAsync(...)` (same file)
- The runtime query single-entry contract still holds:
  - The IPC server entry still goes through `RuntimeQueryUseCase.ExecuteAsync(...)`: `src/FreeformHelper.UI/Services/RuntimeQueryIpcHost.cs`

Marker descriptions:
- [Rebuild] Triggers TriggerGridRebuildAsync / RebuildGridAsync
- [View] Triggers FitToContent / ZoomAt / pan changes
- [Clear selection] Clears the current selection
- [Set selection] Sets selection programmatically
- [Undo] Pushes or performs undo
- [Status] Updates StatusText or console/log display

Notes:
- RebuildGridAsync clears selection unless the selection holder flag SuppressClearOnRebuild is true.
- RebuildGridAsync updates StatusText and may call FitToContent depending on requestFit/initial load.

## Completed feature baseline (2026-02)

### Import, save, and project consistency
- Save/Load has converged on the ProjectDocument/Snapshot path; UI settings roundtrip does not require manual mapping page by page.
- Build output and log directories have been centralized under `build/`, reducing pollution in `src/`.
- Schema migration is append-only (retaining old fields without breaking old project files).
- After `Load Project`, app-level settings switch to deferred persistence (app settings are not written immediately).
- Deferred app settings are flushed together after the next successful `Save Project`.
- DXF edit state is also within the project roundtrip scope: `hidden / combined / layer move` is restored through project save/load.
- `Open DXF` / `Load Project` share the CAD load overlay scope; the visual presentation is a separate spinner helper window (transparent top-level + centered spinner).

### DXF and Grid
- Regular grid now supports creation from a specified bound layer, independently of layer visibility.
- Layer filtering, DXF edit (hide/restore), and rebuild are connected; visible/all DXF can be exported.
- The left-side `Layers On / Off` has converged on aggregate state + batch action; the active state means "all visible" or "all hidden".
- The left-side `DXF edits` summary badges open `DxfEditChangeListWindow` (the `DXF edit details` modal), supporting individual focus / restore / clear group / restore layer.
- Grid channel limits have been removed (X<=255 / IC<=16 are no longer imposed).

### Mapping, diagnostics, and manual overrides
- CAD↔Regular mapping now has a separate diagnostics window (the summary remains on the right, while details move to the report window).
- Diagnostics now support best/second/margin and top candidates, with locate and apply/clear override.
- Overlap check is now non-blocking, with progress, highlight, selection, and a detailed report.

### Freeform and Notch
- Freeform auto-detection now supports XWay/YWay, with the option to enable XYWay auto-detection.
- Notch generation has one flow. The Legacy flow and its mode switch are removed. Loading a project that used Legacy mode shows a notice that exported results can differ.
- AFEIndex has been retired; core keys have converged on `(IcIndex, DiffIndex)` and geometry allocation.
- Step3 overlay has converged on layer policy (`ToRegularLabel / ToFullSeed / ToFullCandidate / ToFullFinal`).
- The Step3 stage display contract is mutually exclusive:
  - `Stage 1` displays only `ToFullSeed`
  - `Stage 2` displays only `ToFullCandidate`
  - `Stage 3` displays only `ToFullFinal`
  - Previous stage overlays are no longer displayed cumulatively.
- Step3 display toggles are separated into `Show Area restore labels` and `Show Expand overlay` (affecting only AA display, not computation).
- If Step1 match results are updated and a CAD is already selected, Step3 preview refreshes immediately (without manually pressing Step3 again).
- The Step3 layer legend shows `Active/Hidden` state, and stage/autoplay controls are enabled only when the Expand overlay is visible.
- Step6 Validation quick trace is now a panel grouped by `DIRECT / IN / OUT`, using the same source data from `NotchValidationTraceService`.
- The Step3 Expand to empty gate has been split into a rule engine (with a legacy switch), `rule trace` can be toggled, and `query notch` / `query multi-owner` can return per-regular trace.

### Step3 Recompute / Compensation trigger timing (N0.4)
- Definitions:
  - `Compensation computation`: the `NotchV22CompensationService.Compute(...)` path (the source of Area restore / Expand to empty ratios and stage overlays).
  - `Recompute selected (Step 3)`: `ExecuteStep3PreviewWorkflow()`, which first clears Step3 downstream and then recalculates the preview for the currently selected CAD.
  - `Display toggle`: affects only canvas overlay visibility, without changing compensation algorithm results.
- Automatic triggers (without pressing Recompute):
  - Selection changes (CAD): `ApplySelection(...)` refreshes notch preview (immediate for single selection, deferred for multiple selection).
  - Step1 Match completes while a CAD is currently selected: refreshes Step3 preview immediately.
  - Step3 computation toggle/parameter changes (`EnableToRegular`, `EnableToFull`, `EnableToFullRuleEngine`, `EnableToFullRuleTrace`, `ToFullStrictOverlapPercent`):
    - invalidation cache + downstream invalidate + refresh preview (if prerequisites are met).
- Display-only effects (no recomputation):
  - `Show Area restore labels`
  - `Show Expand overlay`
  - `NotchPreviewVisualizationStep`（Stage 1/2/3）
  - `NotchPreviewAutoPlayEnabled` / interval
  - The above only trigger overlay visibility notifications and `CanvasHost.Invalidate()`.
- The Step 3 preview recompute has no command and no production XAML binding. The CLI/internal entry is `RunWorkflowStepAsync(WorkflowStepId.Step3NotchPreview)`. The normal user flow has no clickable manual Recompute button; ordinary parameter/selection changes are handled by automatic refresh.
- Main code entries:
  - `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.WorkflowSteps.cs`
  - `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Settings.cs`
  - `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchDetails.cs`

### Step5 Notch row contract and no-op row (U0.3)
- no-op row definition (v2.2):
  - `anchor_diff = D`
  - `combine = 100`
  - `target1 = nullDiff and ratio1 = 0`
  - `target2 = nullDiff and ratio2 = 0`
  - The effect is "keep the anchor diff without switching targets".
- Why it must exist:
  - Exported rows align with diff/IC: downstream receives complete anchor mapping without filling gaps itself.
  - Compatibility with existing parsers: preserves the fixed data contract, preventing downstream from misinterpreting "missing rows" as lost data.
- UI display strategy (Select notch rows):
  - The default is `Rows shown = Transfer-only`, hiding no-op rows to focus on rows with actual transfers.
  - Users can switch to `All rows` to inspect the complete output contract (including no-op rows).
  - Export content is based on the currently visible and checked rows; the default behavior reduces reading noise while retaining an entry to the complete view.

### UI structure and consistency
- Since #867 (R13.305), mapping parameters are in the unnumbered Settings `Diagnostics` section, and index diagnostics and validation are in the Inspector `Diagnostics` area.
- The right-side Panel is now split into `Settings / Inspector` tabs; Inspector and Step settings no longer share the same scrolling content.
- `RightWorkflowPanel > General Settings` retains editable shortcut fields (Grid/AA/source/alignment) and shares a single source with `SettingsWindow`.
- Step3 boundary virtual-area and target coverage guard editors and their summaries are available only in the right workflow panel. `SettingsWindow` retains the Area restore/Expand to empty summary chips and the multi-owner Min overlap input; guard settings and persisted fields remain unchanged.
- The `WorkspaceHeader` Display popup retains frequent real-time visual items; `SettingsWindow` should handle only necessary operator-facing settings, without aiming to make the entire persistence schema editable.
- Important controls now use tokens (colors, spacing, borders, shadows), with layout guard tests added.
- ScrollViewer/Scrollbar now use a unified style, reducing inconsistent interaction across pages.
- The Terminal contract is fixed:
  - `ConsolePanel` composes the Core `Nvt.Core.Avalonia.LogConsole` controls (`ConsoleHeader`, `ConsoleToolbar`, `ConsoleListView`, `ConsoleEmptyState`) over one `ConsoleController` that `ShellViewModel.ConsoleSession` owns.
  - The Core theme tokens (`ThemeTokens.axaml`) stay an app-level include in `App.axaml`. The two console style files (`LogConsoleStyles.axaml` and `ConsoleListStyles.axaml`) load in the `Styles` of `ConsolePanel` and reach only its subtree. Their button and scroll styles use the NFH class names, so an app-level load would change controls outside the console. `ConsoleStyleScopeTests` guards this.
  - The terminal is expanded by default, with the initial dimensions `ConsolePanelRowHeight=300` and `ConsolePanelMinHeight=232`.
  - The console list zooms from 80% to 300% in steps of 10% (Core 0.9.4). Ctrl and plus, Ctrl and minus, and Ctrl and 0 work while the list has focus. Ctrl and the mouse wheel work over the list with or without focus. The zoom scales the row height, the column widths and the text of the rows. It does not scale the toolbar, the header or the jump button. `ConsoleSession` keeps the value for the session of the shell, and the panel assigns it to the list when it creates the list. The value is not saved to the project or to the app settings, so it returns to 100% at the next start. The old terminal changed a font size in points with Ctrl +/-. That value no longer exists. The base font follows the Core Body font role. Zoom is session-only, as before: the old terminal font size was not persisted either. Persisting the zoom across restarts is a follow-up (`TODO.md`).
  - On Core 0.9.11, Copy row, Copy visible, Copy selection and Save log write the time in the system local time zone when Include time is enabled. Earlier Core versions wrote UTC. The list and the RuntimeQuery `terminal` command already show local time and are unchanged.
  - A link opens on Ctrl+click or Ctrl+Enter. A plain click only selects the row. This is the Core 0.9.1 behavior. The old terminal opened a link on a plain click.
  - The Core scanner treats text as a link when it is an http or https URL or a path with a separator or a location suffix. A bare file name with neither (for example `notch_review.csv`) is not a link. A path with a separator is a link whatever its extension, because the old extension allowlist is gone. The repository-root search for a relative path starts from the current folder and the application folder only.
  - The old header line with the line counts (`Lines N`, rendered and retained rows, deduplicated and source counts) is gone. Core shows a count per level and the dedupe count in its menu instead.
  - The list selects whole rows. The old terminal selected and copied any text range. Copy selection stops at 65,536 characters.
  - The list has no horizontal scroll bar. A long row ends with an ellipsis and expands on demand. The old terminal scrolled sideways.
  - Search covers the message and the source of a row. It does not cover the time or the level. With `Only matches` enabled, displayed timestamps alone do not match; the query can still match message or source text. `Only matches` is on by default, so search hides the rows without a hit. The old filter default was off, and the old search covered the whole formatted line.
  - Dedupe groups equal messages (same source, same level, same text) across the retained history, not only consecutive ones, and orders the groups by their latest event. The lines `A, B, A` show as `B, A x2`. The old terminal folded only consecutive equal lines. `ConsoleDedupeContractTests` pins this.
  - A link opens only when it is an http or https URL, or a file or folder that exists. A file or folder link is selected in Explorer. A network path (a UNC path in any separator form) is never probed.

## Commands

R13.401 shell boundary: `FreeformHelperViewModel` retains composition, project session,
navigation, canvas/view callbacks and the public compatibility facade. Existing owners
remain `ProjectSessionState` / `ProjectPersistenceCoordinator`, `DxfEditViewModel` /
`CadExportViewModel`, `GridMatchingOwner` / `GridRebuildOwner`, `SettingsStateViewModel`,
`FwAssignmentSettingsViewModel`, `CanvasAppearanceState` and `RegularMaskViewModel`.
Notch state stays on the root. No state moves in this slice.

Navigation takes `IDxfWorkspace`, `IMatchingWorkspace` and `INotchWorkspace` for the
original async command instances. `WorkflowDispatchCoordinator` takes the same
operation contracts for run/clear; `IWorkflowDispatchPort` retains only snapshot,
status, readiness, expansion, status publication and canvas invalidation.
`DxfWorkspaceViewModel` implements `IDxfWorkspace`, `MatchingWorkspaceViewModel`
implements `IMatchingWorkspace` and `NotchWorkspaceViewModel` implements
`INotchWorkspace`. Bindings and RuntimeQuery keep the root facade.

### FreeformHelperViewModel compatibility facade

Command names below include the `Command` suffix; braces expand to each listed name.
The existing `Commands.cs`, `DxfEditing.cs`, `NotchDetails.cs`, `ProjectSession.cs`,
`Selection.cs` and `WorkflowSteps.cs` partials expose these entries.

| Boundary | Commands and current owner |
| --- | --- |
| DXF load/export/diagnostics | `OpenDxfCommand`; `ExportDxf{Visible,All,LayerImage}Command` -> `CadExport`; `CheckDxfQualityCommand`, `SelectDxfOverlapPadsCommand`, `ClearDxfOverlapHighlightsCommand`, `ShowDxfOverlapDetailsCommand`, `AnalyzeIndexMappingCommand`, `OffsetSelectedCadOutputFwDiffIndicesCommand`, `SelectStep4DuplicateDiffGroupCommand` -> root adapters / mapping owners |
| DXF editing | `DeleteSelectedCadPadsCommand`, `RestoreLastDeletedCadPadsCommand`, `RestoreAllHiddenCadPadsCommand`, `CombineSelectedCadPadsCommand`, `ClearCombinedCadPadsCommand`, `ResetAllDxfEditsCommand`, `Open{Hidden,Duplicate,Combined,Moved,Rotated}DxfEditChangeListCommand`, `MoveSelectedCadPadsToLayerCommand`, `CreateLayerAndMoveSelectedCadPadsCommand`, `RotateSelectedCadPadsCommand` -> `DxfEdit` |
| Matching/tagging | `MatchCommand`, `AutoDetectFreeformsCommand`, `SetFreeform{None,X,Y,XY}Command` -> `GridMatching`; `{Import,Clear}RegularVisibilityMaskCommand` -> `RegularMask` |
| Notch | `ExportNotchCommand`, `ShowNotchDetailCommand`, `UseSelectedRegularForNotchValidationCommand`, `AnalyzeNotchValidationCommand`, `ClearNotchValidationCommand`, `FocusNotchValidationItemCommand`, `{Previous,Next}NotchPreviewStageCommand` -> existing export/detail/validation/preview owners |
| Shell/workflow | `{Save,Load}ProjectCommand`, `FitCommand`, `UndoCommand`, `ClearSelectionCommand`, `QuickFocusCommand`, `ClearStep{1,2,3,4,5}ResultCommand`; computed `WorkspacePrimaryActionCommand` returns Open DXF without CAD, Match at Step1, Detect at Step2, Export at Step3/5 |

Current operation effects (the commands above retain their editing/session guards):

- OpenDxfCommand → OpenDxfAsync (src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.CadLoad.cs)
  - [Status] [Rebuild] [View] [Clear selection]
  - Also updates layer toggles, CadPads, RegularPads, and MarkUnsaved.
  - `CadLoadWorkflowService` internally wraps import / apply / rebuild in `RunWithCadLoadCanvasOverlayAsync(...)`.
- MatchCommand → MatchAsync
  - Publishes match/index/links, clears Steps2/3/4/5 in order, advances to Step2,
    refreshes selected-CAD preview, then status/source/canvas. Keeps selection; no fit.
- AutoDetectFreeformsCommand → AutoDetectFreeformsAsync
  - Clears Steps3/4/5 before replacing tags, updates statistics and selected-CAD preview,
    advances to Step3, then status/source/canvas. Keeps selection; no fit. Zero tags
    still mean Step2 is not ready under the existing content-derived predicate.
- SaveProjectCommand → SaveProjectAsync (src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Persistence.Project.cs)
  - [Status] (writes the project and clears HasUnsavedChanges)
- LoadProjectCommand → LoadProjectAsync
  - [Status] [Rebuild] [View] [Clear selection]
  - Reloads DXF, settings, and layers, and applies the UI snapshot.
  - If the project includes DXF reload, DXF load/apply/rebuild must also use the same canvas overlay scope.
- ExportNotchCommand → ExportNotchAsync
  - [Status]
- FitCommand → CanvasHost.FitToContent
  - [View]
- ClearSelectionCommand → CanvasHost.ClearSelection
  - [Clear selection]
- UndoCommand → Undo (src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Undo.cs)
  - [Undo] [Status]
- SetFreeformNone/X/Y/XY → SetFreeformForSelection (src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Overrides.cs)
  - `GridMatchingOwner` writes tags/manual overrides, invalidates Steps3/4/5, updates
    stats/preview, advances to Step3, publishes status/source/canvas, then marks dirty.
    Keeps selection; no fit.
- CheckDxfQualityCommand → CheckDxfQualityAsync (src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.DxfQuality.cs)
  - [Status]
- `RunWorkflowStepAsync(Step3NotchPreview)` invalidates Steps4/5 before refreshing
  preview/status, and advances to Step5 only when the preview succeeds. There is no manual
  preview command.
- `ClearWorkflowStep` clears the requested result, then downstream results in numeric
  order, applies expansion, then final status. Step1 first clears preview, then match
  links/assignments; Step2 also clears saved manual overrides. Step3 clears preview/cache;
  Step4 resets diagnostics/progress; Step5 resets table, validation, progress and generation
  cache. These clears keep selection and never fit. Step5 clear preserves Step4.
- Dirty is still driven by existing persisted-setting notifications and explicit edits;
  clears/preview can trigger those notifications. In the selected-CAD characterization
  fixture, re-matching after Save marks dirty; explicit preview refresh after Save keeps
  it clean. This slice does not add a new dirty or fit policy.

### ShellViewModel (src/FreeformHelper.UI/ViewModels/ShellViewModel.cs)
- ShowWorkspaceCommand / ShowHowToUseCommand / ShowDevCommand
  - Switches CurrentViewModel and page visibility
- ConsoleSession.Controller.ClearCommand (Core `ConsoleController`)
  - [Status] (clears `AppConsoleLog.Store`; the store's writer drops queued writes from before the clear)
  - The terminal is expanded by default at startup; the controller captures the store snapshot when it is created and refreshes on every store change.
  - Each stored entry appears once. With dedupe on, entries with the same source, level and full message merge into one row with a count.

### Pad Info ViewModels (src/FreeformHelper.UI/ViewModels/PadInfo/)
- CadPadInfoViewModel.ApplyChangesCommand → SetCadPadCustomValues
  - [Undo] [Status] (MarkUnsaved)
- CadPadInfoViewModel.DiscardChangesCommand
  - No external side effects
- RegularPadInfoViewModel.ResetPadSizeCommand → ResetSizingForCells
  - [Rebuild] [View] [Undo] [Status]
- RegularPadInfoViewModel.ApplyChangesCommand → ApplySizingToCells
  - [Rebuild] [View] [Undo] [Status]
- RegularPadInfoViewModel.DiscardChangesCommand
  - No external side effects

## Settings and property-change triggers

### FreeformHelperViewModel.Settings*.cs (Settings.cs, Settings.PropertyCallbacks.*.cs, Settings.NotchPreview.cs; MatchThreshold is in State.Configuration.cs)

R13.401 callback coverage also includes the callbacks below. These route through
`ApplySettingsOrchestration` -> `SettingsApplyPlanBuilder` -> `ApplySettingsChangeEffects`
for rebuild, indexing, cache/final projection, downstream invalidation and preview effects. Dirty
state does not come from this route: the `OnPropertyChanged` override marks it for the names in
`SettingsStateViewModel.IsDirtySetting`, and the settings window apply path marks it for its own saves:
`OnRegularSourceModeChanged`, `OnSelectedRegularSourceLayerOptionChanged`; Step2's
`OnFreeformAxisThresholdChanged`, `OnEnableAutoDetectXyChanged`,
`OnEnableFreeformEdgeSpecializationChanged`; Notch's `OnSelectedNotchCompensationModelOptionChanged`,
`OnEnableToRegularChanged`, `OnToFullStrictOverlapPercentChanged`, and the boundary/target guard
and cap callbacks.

These do not take that route:
- `OnSelectedBoundLayerOptionChanged` calls `TriggerGridRebuildAsync(requestFit: true)` itself, and
  only when the alignment mode is `FromCadBounds`.
- `OnCoordinatePixelWidthChanged`, `OnCoordinatePixelHeightChanged` and
  `OnCoordinatePreferredAaOutlineLayerNameChanged` only normalize the value.
- `OnSelectedNotchExportFileTypeOptionChanged` only raises dependent property notifications.
- `OnSelectedNotchExportProfileOptionChanged` raises a notification and writes
  `_projectFile.Settings.Notch.ExportProfile` directly, so export reads the new profile at once.
- `OnNotchThresholdQ7Changed`, `OnNotchThresholdPercentChanged` and `OnLinkNotchThresholdsChanged`
  clamp and keep the two linked threshold values in step.
- The `IsNotchExporting` and `NotchExportProgress` setters in `NotchWorkspaceViewModel.Generation.cs`
  also raise the progress visibility notification.
- `OnApplyAppVisualPreferencesOnProjectLoadChanged` schedules app settings persistence, unless loading
  settings.
- `OnGlobalFontSizePercentChanged` clamps the value and raises the font scale and base size
  notifications.
- `OnDxfOverlapResultChanged` and `OnFreeformAutoDetectResultChanged` forward notifications for the
  fields of their result that changed.
- `OnNotchCanvasPreviewItemsChanged` refreshes the overlay visibility and the preview playback.
- `OnInteractionSelectionChanged` applies the interaction selection to the selection owner.

`IndexAssignmentOwner` owns the override and anchor hint lists, and `FwAssignmentSettingsViewModel`
as its `Settings`. The settings own the `CadOutputFwDiffIndexStart`, `CadOutputFwDiffAutoMode` and
`CadOutputFwDiffIndexAnchorCadId` setter callbacks, including clamp/suppression/notifications, the
anchor commit and the settings load/write. Appearance setters remain on
`CanvasAppearanceState`; inspector expansion, status/hints, panel selection and
`SimulationSafetyOverview` publication remain shared presentation callbacks.

- OnActiveAreaWidthChanged / OnActiveAreaHeightChanged
  - [Rebuild] [View] [Status]
- OnPanelBiasXChanged / OnPanelBiasYChanged (when IsPanelAlignment)
  - [Rebuild] [View] [Status]
- `CanvasStrokeFillState.CadLineOpacity` / `RegularLineOpacity` setters
  - [Visual] (canvas invalidation without rebuilding geometry)
- OnSelectedScanOrderChanged (SelectedScanOrderOption is derived from the value)
  - [Rebuild] [Status]
- OnGridAlignmentModeChanged (SelectedGridAlignmentOption is derived from the value)
  - [Rebuild] [View] [Status]
- OnXChannelsChanged / OnYChannelsChanged / OnCascadeNumChanged / OnGridPaddingPercentChanged
  - [Rebuild] [View] [Status]
  - `GridPaddingPercent` requests one rebuild with fit through `TriggerGridRebuildAsync(requestFit: true)` and `GridRebuildUseCase`, including selection clear. Tests change this setting and await `WaitForGridRebuildIdleAsync`.
- MatchThreshold
  - [Visual] [Status] (only redraws unmatched highlight; does not rebuild the grid or change links)
- `Mode` / centroid fallback / `NearestK`
  - [Compatibility] Not read by the current overlap matcher; has no normal-flow editor or live ViewModel owner, and is only round-tripped unchanged by the project persistence adapter
- OnRecalcBoundsOnLayerFilterChanged
  - [Rebuild] [View] [Status] (MarkUnsaved)
- `CanvasAppearanceState.ShowCad` / `ShowRegular` / `HighlightUnmatched` / `HighlightFreeform` / `ColorCadByArea` setters
  - `SetToggle` synchronizes `WorkspaceToggleRegistry` + [Undo] + root notifications
- OnShowNotchCanvasPreviewChanged / OnShowNotchToRegularLabelsChanged / OnNotchPreviewVisualizationStepChanged
  - Updates overlay visibility + triggers CanvasHost.Invalidate (immediate AA overlay refresh)
- OnEnableToFullChanged
  - Updates `CanShowToFullPreviewToggle` + overlay visibility + Step3 downstream invalidation + immediate preview recomputation
- OnEnableToFullRuleEngineChanged / OnEnableToFullRuleTraceChanged
  - Step3 compensation cache invalidation + downstream invalidation + immediate preview recomputation
- OnNotchPreviewAutoPlayEnabledChanged / OnNotchPreviewAutoPlayIntervalMsChanged
  - Synchronizes autoplay summary text; restarts the autoplay loop when the interval changes
- `CanvasAppearanceState.CadLineColorHex` / `RegularLineColorHex` / `RegularSelectedColorHex` setters
  - `EditableCanvasColor.HexText` parses/synchronizes ARGB and publishes root notifications + [Undo]
- `CanvasStrokeFillState.RegularSelectedFillOpacity` setter
  - Clamps opacity and publishes root notifications + [Undo]
- OnCascadeSettingChanged (per-IC X/Y changes)
  - [Rebuild] [View] [Status]
- OnCascadeSettingChanging
  - [Undo]
- `OnLayerToggleChanging` / `OnLayerToggleChanged` (`DxfWorkspaceViewModel.LayerSelection.cs`)
  - [Undo] marks dirty and calls `FilterCadPadsByLayer`, which refilters the visible CAD pads, updates
    indexing, clears the match result with the Regular assignments and resets the workflow from Step1.
    The grid is rebuilt only when `RecalcBoundsOnLayerFilter` is on. Loading settings skips the reset
    and the rebuild.
  - Suppressed toggle events return immediately. A change to the reference eye alone (including
    undo, solo or bulk changes) updates the drawing and visibility state without clearing Match,
    indexing or the grid. Category rows count sensor layers. All on and solo include the reference eye.
  - Settings and the layer menu use the same source mode and layer option. Changing the effective
    reference layer refilters CAD before the settings rebuild. GridSourceRules supplies the reference
    geometry and the count warning even when the grid cannot be built.
  - Reference pads remain available to DXF edits. Selection excludes them from sensor counts, index
    assignment and Notch. A mixed merge is refused. Moving or restoring pads cannot break a correct
    source count. Visible DXF export still appends active reference pads when sensor output exists.
  - Unselected reference outlines appear only outside visible sensor pad geometry, below the regular grid; a selected reference pad is drawn whole on top, with a faint fill.
  - A click picks the sensor or regular grid pad first. Click the same position again to select the
    visible reference pad under it. A reference pad outside the grid is picked on the first click.
    Alt+click still picks only regular grid pads.
- OnPropertyChanged（_dirtySettingNames）
  - `SettingsStateViewModel.IsDirtySetting` -> MarkUnsaved and scheduled app settings
    persistence, unless loading settings. Deferred writes still flush only after successful Save.
  - Bounds source edits mark the project unsaved even in panel AA mode; programmatic option refreshes and Notch generation (including background prewarm) preserve the unsaved state.

### FreeformHelperViewModel.State*.cs (FreeformHelperViewModel.State.cs and FreeformHelperViewModel.State.Configuration.cs)
- OnUseLocalSizingChanged / OnIsWidthRowLocalChanged / OnIsHeightColumnLocalChanged
  - [Rebuild] [Status]
- OnStatusTextChanged
  - [Status] (updates StatusDisplayText/HasStatusDisplay)

### ManualSizingOwner (root ManualSizing.cs facade)
- OnManualRowsRangeChanged / OnManualColsRangeChanged / OnPendingColumnWidthChanged / OnPendingRowHeightChanged
  - TryApplyManualSizingAsync
  - [Clear selection] when ranges are cleared
  - May synchronize selection [Set selection]
  - [Rebuild] [View] [Status] during ApplySizingToCells

### FreeformHelperViewModel.UndoHooks.cs
- Various *Changing hooks (toggles, styles, grid, match, notch, manual sizing)
  - [Undo]（TrackUndo）

## View / Control events

### FreeformHelperView (src/FreeformHelper.UI/Views/FreeformHelperView*.cs)
- OnAttachedToVisualTree（Lifecycle.cs; the setup below runs in AttachViewModel, Pickers.cs）
  - Sets CanvasHost, subscribes to InteractionState, ConfigureFilePickers
  - EnsureInitialGrid → [Rebuild]
  - EnsureInitialFit → [View]
- OnTopLevelKeyDown（FreeformHelperView.InputAndShortcuts.cs）
  - Ctrl+Z → UndoCommand [Undo] [Status]
  - Ctrl+S → SaveProjectAsync (save result displayed in a top toast) [Status]
  - Delete → DeleteSelectedCadPadsCommand (only when focus is outside text input) [Status]
- F / Ctrl+A → globally forwarded to Fit / SelectAll (only when focus is outside text input and the source is not the canvas) [View]/[Set selection]
  - Global shortcuts are not handled when text input (TextBox/ComboBox/NumberScrubber) has focus or when focus is inside the console panel
- OnRootPointerPressed
  - An outside click closes pad info / otherwise focuses the canvas
- WireCanvasEvents（Canvas.cs）
  - SelectionChanged → InteractionState.SetSelection [Set selection]
  - ViewChanged → UpdatePadInfoLayout
  - CadPadContextRequested / RegularPadContextRequested → opens pad info
- PadInfoPopover wiring
  - ApplyCloseRequested / DiscardCloseRequested → ClosePadInfoViaState
  - CloseConfirmDismissed → re-enable hit testing
- Console controls（ConsolePanel.axaml.cs）
  - ConsoleListView.ViewStateRequested → ConsoleController.RequestViewState (follow, pause, selection, expansion)
  - Copy visible / Save log → `ConsoleSession` commands; the panel supplies the clipboard writer and the file picker
- Panel buttons（Panels.cs）
  - Left/right panel show/hide (layout only)
- `MainWindow` owns the project save picker and the Embed DXF confirmation
  so Save and exit works on every tab. The workspace owns the other file pickers.
- `OnDetachedFromVisualTree` / `DetachViewModel` remove the canvas/interaction/picker
  hooks; `OnObservedViewModelPropertyChanged` observes the CAD load spinner.
- `OpenSettingsWindow_Click` / `OnRightPanelOpenSettingsRequested` open Settings;
  reset/DXF reset confirmations keep the existing view delegates.
- `HandleDirtyPadInfo` / `EnsureNoPendingEdits` retain the PadInfo commit/discard guard.
  `ShowNotchExportSelectionWindowAsync`, `HideNotchExportSelectionWindowForInspect`,
  `RestoreNotchExportSelectionWindowIfHidden` retain export selection hide/restore.
  Leaving the workspace cancels a hidden selection. A visible selection stays open
  without the hide action because only the original workspace can restore it.

### RuntimeQuery readers

`RuntimeQueryUseCase.ExecuteAsync` remains the IPC entry. `RuntimeQueryStatusCommands`
reads status/selection; `RuntimeQueryWorkflowCommands` calls load/run/clear/select/set-tofull;
`RuntimeQueryPadCommands` reads pad snapshots; `RuntimeQueryNotchCommands` reads resolved
Notch/stages/validation; `RuntimeQueryMultiOwnerCommands` reads resolved multi-owner
results; `RuntimeQueryOutputCommands` handles Simulation/export through existing owners
and `ExportNotchCommand`. They retain root facade readers and numeric payloads.
Terminal/help remain shell/protocol concerns. These are acceptable multiple entries
converging on the same operation/result owners, without a second computation path.

### PadInfoPopover (src/FreeformHelper.UI/Views/PadInfoPopover.axaml.cs)
- ApplyAndClose_Click
  - Executes ApplyChangesCommand (corresponding CAD/Regular side effects)
- DiscardAndClose_Click
  - Executes DiscardChangesCommand
- OnPopoverPointerPressed
  - Dismisses close confirm

### WorkspaceHeader (src/FreeformHelper.UI/Controls/WorkspaceHeader.axaml.cs)
- Display menu hover/pin handlers
  - Toggles the popup with no model side effects

### NumberScrubber (src/FreeformHelper.UI/Controls/NumberScrubber.axaml.cs)
- Wheel / scrub / input
  - Triggers Value changes (downstream property changes and side effects)

### MainWindow (src/FreeformHelper.UI/MainWindow.axaml.cs)
- OnClosing (runs SaveBeforeClosingAsync)
  - Displays ConfirmDialog and starts the save command (TryStartSaveProjectCommandAsync, which runs SaveProjectAsync) after confirmation

### ConfirmDialog (src/FreeformHelper.UI/Views/ConfirmDialog.axaml.cs)
- ConfirmButton_Click / CancelButton_Click
  - Closes the dialog with result

## PadCanvas interaction

### Input and selection (src/FreeformHelper.UI/Controls/PadCanvas.Input.cs and src/FreeformHelper.UI/Controls/PadCanvas.Input.Selection.cs)
- Left click: select / Ctrl/Shift additive / toggle
  - Click blank space without a modifier → [Clear selection]
- Box selection (drag)
  - ApplyBoxSelection → [Set selection]
- Right click
  - Adjusts selection based on the hit result + triggers the CAD/Regular context menu
- Double click
  - Selects first if needed, then triggers the context menu
- Row/Col/IC label click
  - Directly selects regular pads in that row/col/IC (additive supported) [Set selection]
- SelectionChanged event (declared in PadCanvas.cs, raised in PadCanvas.Input.Selection.cs)
  - Emits SelectionChanged (selected IDs/indices)

### View control (src/FreeformHelper.UI/Controls/PadCanvas.View.cs)
- FitToContent
  - [View]
- ZoomAt（mouse wheel）
  - [View]
- Pan (middle mouse button or spacebar; started in PadCanvas.Input.cs)
  - [View] + ViewChanged event

### Keyboard shortcuts (src/FreeformHelper.UI/Controls/PadCanvas.Input.Navigation.cs)
- F → FitToContent [View]
- Ctrl+A → SelectAllPads [Set selection]
- Shift+Arrow → pan nudge [View]
- Note: The same F/Ctrl+A also have TopLevel global entries to maintain consistent behavior when the canvas is not focused.

### Programmatic selection (PadCanvas.Input.Selection.cs)
- ClearSelection() → [Clear selection]
- SetSelection() → [Set selection]

### Resource / Theme initialization (src/FreeformHelper.UI/Controls/PadCanvas.Lifecycle.cs)
- ResourcesChanged / ActualThemeVariantChanged (OnResourcesChanged / OnActualThemeVariantChanged → RefreshThemeResources)
  - Clears cache + ApplyThemeDefaults + RequestVisualRefresh
  - Prevents color/font failures caused by resource initialization timing

### ViewChanged event (PadCanvas.cs)
- Triggered when pan/zoom changes; FreeformHelperView uses it to reposition pad info popovers

---

## Current owners of the seven planned UseCase responsibilities (R13.005 calibration)

The seven responsibilities listed in the original draft are not currently "all complete"; six are partially converged and one is not implemented. The table names the current owners, including direct Application services. `SelectionCoordinator` and status/undo are additional coordination components and are not counted among these seven responsibilities.

| Current owner | Status | Converged responsibilities | Responsibilities / owners not yet converged |
| --- | --- | --- | --- |
| `GridRebuildUseCase` | Partial | All rebuild requests go through `TriggerGridRebuildAsync -> RequestAsync -> RebuildGridAsync` and coalesce pending requests | `preserveSelection/reason` is not yet a typed request; selection clear, fit, and status are still owned by the VM low-level rebuild (R13.302/R13.403) |
| `ManualSizingUseCase` | Partial | range parse, validation, and action plan | The VM calls `ManualSizingService` for mutation, converting nullable decimal UI dimensions to nullable doubles; mixed state, Undo, rebuild, and fit have not formed a single result/side-effect owner (R13.402) |
| `LayerFilterUseCase` | Partial | pure allowed-layer / visible-CAD result | toggle, workflow reset, FW diff assignment, and rebuild/fit are still owned by VM orchestration (R13.403) |
| `CadLoadUseCase` | Partial | raw DXF/project import; Open DXF shares the outcome through `CadLoadWorkflowService` | Project load replay, layers, selection, and rebuild side effects are still orchestrated by persistence/VM (R13.403) |
| `ManualFreeformTagging` / `FreeformDetector` | Partial | manual/auto assignment mutation through Application implementations | manual/auto each handle override, Undo, dirty, preview, and status (R13.403) |
| `ManualSizingService` | Partial | regular sizing apply/reset | CAD custom edit uses its separate sizing flow; Undo/status/rebuild/dirty are still owned by the UI sizing workflow (R13.402) |
| `CanvasViewUseCase` | Not implemented | None | Fit/Reset/Zoom remain distributed across commands, rebuild, and `PadCanvas` input/view; R13.302 must first define the fit side-effect policy before deciding whether a new type is needed |

## Existing coordination components and side-effect owners

| Behavior | Current convergence | Explicit side effects / debt |
| --- | --- | --- |
| Selection | `SelectionCoordinator`: canvas, manual range, programmatic locate, clear | Synchronizes selection state/Canvas; more converged than the draft, but not one of the seven UseCases above |
| Workflow policy | `WorkflowPipelineService`: next step, invalidation, expansion, project replay plan | VM `WorkflowSteps` applies clear/invalidation; Step1-4 completion is projected from project/input/run revisions; empty success is Completed, changed inputs are Stale, and superseded runs cannot publish |
| Workflow execution | UI commands call Step handlers directly; Runtime CLI goes through the `RunWorkflowStepAsync` switch | Both share underlying handlers/pipeline policy but do not yet share the same execution entry; clear actions already share `ClearWorkflowStep` |
| Status / Undo | `UiOperationStatusReporter` / `UndoService` already exist | Calls and text assembly remain scattered across multiple VM paths; subsequent workspace slices will converge them gradually, without creating a speculative facade |
| Settings apply | `SettingsWindowViewModel` draft -> `ApplySettingsWindowDraft` -> orchestration plan | Save merges normalized net changes against the opening snapshot into current live settings; untouched and reverted fields preserve live edits. Per-IC leaves merge by IC/axis. Project identity refusal and deferred app writes remain. Revisioned execution state covers Step1-4; mapping-input invalidation and Step5 presentation remain R13.302 item 4 |

## Current workflow and target

- The main navigation is Step1 -> Step2 -> Step3 -> Step5. Mapping diagnostics (internal step id Step4) are optional, and Step5 in `WorkflowStepGateService` does not depend on them. A successful mapping analysis keeps its card open and moves to no other step.
- `RunWorkflowStepAsync` still delegates to underlying handlers through a switch; the documentation may only claim that UI/CLI share handlers/policy, not that the switch has been eliminated or that there is already a unique execution entry.
- R13.305 (#867): a successful Step3 proceeds directly to Step5, and mapping and validation are in unnumbered Diagnostics/Inspector areas. R13.302 replaced the readiness guesses for Step1-4, which were based on row count, preview count, freeform value, or summary string, with revisioned `Completed/Stale`.
- Regular Visibility Mask is a required explicit input of Step1 and may remain in the normal flow; Step4 Analyze is the optional diagnostics.

Freeform evidence: null match results or empty CAD-to-regular links produce no assignments. Explicit Step 2 requires nonempty Step 1 links; project-load replay skips Step 2 without them. Primary matched IDs and scores are insufficient evidence.
