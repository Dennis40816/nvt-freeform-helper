# Settings Entry Matrix (M11 Phase 1~3)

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

Last updated: 2026-12-02

Current documentation baseline: R13.305 after the merged R13.301/R13.302 draft and settings-apply owners. The full persistence schema remains distinct from the normal operator-facing editors.

## S11.18 stale-check (2026-03-10, spinner items 2 and 3 updated 2026-10-31)
1. The `DXF edits > Hidden / Merged / Moved` summary badge on the left specifically opens `DxfEditChangeListWindow`, a modal view entry point for DXF edit project state, not a settings fork.
2. `Open DXF` / `Load Project` share the `RunWithCadLoadCanvasOverlayAsync(...) -> IsCadLoadCanvasOverlayVisible / IsModalLoadingSpinnerVisible -> FreeformHelperView.CadLoadSpinner.cs` path. It shows `CadLoadSpinnerWindow`, a borderless window in a separate process (`CadLoadSpinnerProcessHost`) placed over the main window; this is a fixed workflow contract, not a settings entry point.
3. The CAD load spinner is the only loading window for CAD load. It must not fork into a second loading window or appear in Display popup / SettingsWindow / Right panel.

## S11.72 stale-check (2026-03-22)
1. The `SeeRegular.csv` regular visibility mask is not automatically searched for in adjacent directories during `Load Project`; only the path/toggle explicitly saved in the project snapshot is restored, and embedded projects prefer the embedded mask.
2. The single user entry point for the regular visibility mask is fixed at `RightWorkflowPanel > Step 1 · Geometry match`:
   - `Import Regular Visibility Mask (SeeRegular.csv)`
   - `Use Regular Visibility Mask`
   - `Clear mask`
3. This path is project-restored workflow state: `ProjectUiSnapshot.Import` saves the mask source path/toggle, and embedded projects can save the mask payload; it is outside the app-general whitelist.
4. `Step 4` diagnostics reads the current session mask directly; `Simulation` builds its active surface from `regular grid ∩ active mask`, while still using only the notch table generated through the shared path for compensation.
5. The mask therefore affects both upstream assignment and the Simulation active surface; do not describe it as taking effect only indirectly through the notch table.

## S11.147 stale-check (2026-04-23)
1. The single project source for Step5 notch version selection is `Project.Settings.Notch.EnabledVersions`.
2. `UiNotchSnapshot.EnabledVersions` is only a deserialization compatibility field for old project JSON and is no longer written by the current `BuildUiSnapshot()`.
3. Load/Save must not infer `EnableV21/EnableV22` from the UI snapshot, to prevent a second source alongside `Settings.Notch.EnabledVersions`.

## S10.10 stale-check (2026-03-08)
1. The `DXF Settings` panel on the left now provides frequent entry points for the DXF edit session, beyond layer visibility.
2. The `DXF edits > Hidden / Merged / Moved` summary badge opens the `DXF edit details` modal, supporting per-item focus and restoration.
3. `Layers > On / Off` is aggregate state + batch action:
   - `On` = all layers are enabled
   - `Off` = all layers are disabled
4. `Export Notch Rows` hide / restore is not a setting, but is a fixed workflow contract:
   - restore entry point: `Restore` at the top right of the workspace
   - shortcut: `Ctrl+Shift+E`

## S4.6 stale-check (2026-03-05)
1. This refactor iteration only splits structure (selection/notch services into partials), without changing settings entry roles or the single source.
2. The app-level settings deferred policy remains unchanged:
   - Defer after `Load Project`: `MarkProjectLoadedForAppGeneralPersistence()` (called in `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Persistence.Project.cs`, defined in `src/FreeformHelper.UI/Services/AppGeneralPersistenceCoordinator.cs`)
   - Flush after successful `Save Project`: `FlushDeferredAppGeneralSettingsIfNeeded()` (called in `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Persistence.Project.cs`, defined in `src/FreeformHelper.UI/Services/AppGeneralPersistenceCoordinator.cs`)
3. The `Ctrl+S -> SaveProjectAsync() -> top toast` contract remains unchanged (shortcut handler: `src/FreeformHelper.UI/Views/FreeformHelperView.InputAndShortcuts.cs`).
4. The runtime query single-entry (IPC -> `RuntimeQueryUseCase.ExecuteAsync`) remains unchanged: `src/FreeformHelper.UI/Services/RuntimeQueryIpcHost.cs`.

## Purpose
- Inventory the UI entry points that currently allow settings changes (Display popup / SettingsWindow / Right panel).
- Explicitly mark the single source to avoid rule drift for the same setting across multiple entry points.
- Serve as the input baseline for subsequent `M11` convergence (Phase 2~4).

## Entry point roles (current state)
| Entry point | Role | Application method |
| --- | --- | --- |
| `WorkspaceHeader` Display popup | Frequent, immediate visual adjustments | Direct TwoWay binding to `FreeformHelperViewModel`, effective immediately |
| `SettingsWindow` | General and Step1/2/3/5, followed by unnumbered Diagnostics | Original snapshot plus dirty-field merge; applied only on `Save` |
| `RightWorkflowPanel` | Settings tab: read-only Overview and Step1/2/3/5 actions; Inspector: pad details and Diagnostics | Overview links to General; numbered steps keep required shortcuts; mapping and validation run from Inspector |
| `Left DXF panel` | DXF import/check/edit, layer visibility and category On/Off, DXF edit session maintenance | Immediate operations; category rows belong to `DxfEditViewModel` and use the existing layer selection transaction |

## Currently fixed contracts (2026-03-04)
1. After `Load Project`, app-level general settings enter deferred mode without immediately overwriting user app settings.
2. App-level general settings flush only after the next successful `Save Project`.
3. `Ctrl+S` triggers `SaveProjectAsync()` and displays the result in a top toast in `MainWindow`.
4. Numbered sections contain normal operator decisions. Coordinate calibration stays in Coordinate; mapping tuning and rule/trace controls are in Settings > Diagnostics. Hidden settings keep their existing owners, defaults and project roundtrip.
5. Validation appears as `Validation Quick Trace` under Inspector > Diagnostics; its internal Step6 identifier remains unchanged.

## Single Source (current state)
1. `FreeformHelperViewModel` is live UI projection/orchestration, not the durable owner of all settings.
2. `SettingsWindow` path: `CreateSettingsWindowViewModel` -> `SettingsWindowViewModel` (draft) -> `ApplySettingsWindowDraft`. The draft retains its opening snapshot and merges only edited fields into current live values. The draft records the project it was created for (`ActiveAreaPixels.ProjectIdentity`). `Save` on a draft of a replaced project is refused with a status message (`TryAcceptSettingsWindowDraft`).
3. `RightWorkflowPanel` deep-link path: `OpenSettingsRequested` -> `FreeformHelperView.OpenSettingsWindowCore(section)` -> `SettingsWindow.NavigateToSection(section)`.
4. `Display popup` path: `src/FreeformHelper.UI/Controls/WorkspaceHeader.axaml` binds directly to VM properties.

## 1.0.x normal-flow classification (normative)

| Classification | Allowed in numbered flow | Examples | Persistence rules |
| --- | --- | --- | --- |
| Flow-required | Yes | Grid/AA/source, Step2 detect, Step3 review, Step5 output target/profile | Applied through the normal editor, with full project roundtrip |
| Advanced/diagnostic | No; only in unnumbered Diagnostics/dedicated workspaces | Coordinate calibration, Step4 mapping analyze/report, trace/score tuning | Editable or read-only as determined by the diagnostic surface; schema/default/consumer retained |
| Internal/compatibility | No editor | legacy aliases, internal limits, retired matching fields | Lossless or explicitly defined canonicalized roundtrip; hiding UI does not delete fields |

Firm decision: `CoordinatePixelWidth/Height`, `MappingWeight*`, and candidate/confidence/ambiguous thresholds are outside the normal operator flow. R13.305 relocates their surfaces without changing defaults, consumers or the persistence schema. Normal Settings has no coordinate pixel editors and no immediate layer category actions.

## Settings entry matrix (current-state inventory)
| Settings group | Main properties (single source) | Display popup | SettingsWindow | Right panel / diagnostic workspace | Notes |
| --- | --- | --- | --- | --- | --- |
| Display toggles | `ShowCad`/`ShowRegular`/`HighlightUnmatched`/`HighlightFreeform`/`ColorCadByArea` | Yes | No | No | `Display` is the frequent-use entry point |
| CAD/Regular visual styles | `CadLineWidth`/`RegularLineWidth`/`CadLineColorHex`/`RegularLineColorHex`/`RegularSelectedColorHex`/`CadFillOpacity`/`CadLineOpacity`/`RegularFillOpacity`/`RegularLineOpacity`/`RegularSelectedFillOpacity` | Yes | Partial (currently only `HighlightStrokeWidthAdjust`) | No | `Display` remains the main style entry point |
| Highlight line width | `HighlightStrokeWidthAdjust` | Yes | Yes | No | The missing Settings field has been restored |
| Grid / AA / source / alignment | `CascadeNum`/`XChannels`/`YChannels`/`GridPaddingPercent`/`SelectedScanOrderOption`/`SelectedRegularSourceModeOption`/`SelectedRegularSourceLayerOption`/`ActiveAreaWidth`/`ActiveAreaHeight`/`SelectedGridAlignmentOption`/`PanelBiasX`/`PanelBiasY` | No | Yes | Read-only Overview + Open Settings | General editing uses the Settings draft |
| AA pixel counts (optional) | `ActiveAreaPixelsX`/`ActiveAreaPixelsY` | No | Yes (AA geometry) | No | Optional panel pixel count of the AA; 0 means not set and is saved as null. Does not rebuild the grid. Stored directly in the project settings (`ActiveAreaPixels`); the settings window edits a draft and applies on Save. The status text comes from `ActiveAreaPixelPitch.Evaluate`; `CadExportWorkflow.BuildLayerImageExportContext` reads the values for the default layer image export size |
| Import / behavior toggles | `ImportOnlyClosedPolylines`/`ImportBlockPolylines`/`RecalcBoundsOnLayerFilter`/`ApplyAppVisualPreferencesOnProjectLoad` | No | Yes | No | Full entry point in General |
| Coordinate calibration | `CoordinatePixelWidth`/`CoordinatePixelHeight` | No | No | Coordinate > Calibration > Pixel X / Pixel Y | The sole editor publishes through `ApplyCoordinatePlannerPreferences`; project/app-view compatibility values and consumers are retained |
| Step1 parameters | `MatchThreshold` | No | Yes | Summary + Open Settings | No direct editing in Right panel |
| Step1 regular visibility mask workflow | `RegularVisibilityMaskUi.Summary` / `RegularVisibilityMaskUi.IsEnabled` (session state) | No | No | Yes | `Import Regular Visibility Mask (SeeRegular.csv)` / `Use Regular Visibility Mask` / `Clear mask`; no search for adjacent files, but restoration from project snapshot/embedded mask is supported |
| Step2 parameters | `FreeformAxisThreshold`/`EnableAutoDetectXy`/`EnableFreeformEdgeSpecialization`/`AutoReplayStep2AfterProjectLoad` | No | Yes | Summary + Open Settings | Right panel retains execution and override actions |
| Step3 parameters | `SelectedNotchCompensationModelOption`/`ToFullStrictOverlapPercent`/`ShowNotchCanvasPreview`/`ShowNotchToRegularLabels`/`NotchPreviewVisualizationStep`/`NotchPreviewAutoPlayEnabled`/`NotchPreviewAutoPlayIntervalMs` | No | Yes | Partial (stage/autoplay shortcuts) | The disabled derived rows are removed; semantic summaries and Min overlap remain. Rule engine/trace controls and engine summaries move to Diagnostics. Shortcuts and Settings draft Save share the settings plan |
| Step3 export-critical guards | `EnableBoundaryVirtualAreaCap`/`BoundaryVirtualAreaCapPercent`/`EnableTargetCoverageGuard`/`TargetCoverageCapPercent` | No | No | Yes (TwoWay) | Guard editors and their summaries are kept only in the right Step3 panel; settings and persisted fields remain. Boundary cap is part of Step3 computation invalidation, while target guard/cap invalidates only the final Step5 projection and preserves Step3/export batch |
| Mapping diagnostics settings | `MappingWeight*`/`MappingCandidateNumber`/`MappingLowConfidenceThreshold`/`MappingAmbiguousMargin`/`SelectedCadOutputFwDiffAutoModeOption`/`CadOutputFwDiffIndexStart`/`CadOutputFwDiffIndexAnchorCadId`/`ShowDiffIndexOverlay` | No | Diagnostics | Inspector > Diagnostics: Analyze/report/manual index changes + Open Settings | The same dirty-field draft and apply plan invalidate mapping diagnostics immediately on scoring edits; defaults and calculation paths stay unchanged |
| Rule engine and trace | `EnableToFullRuleEngine`/`EnableToFullRuleTrace` | No | Diagnostics | Inspector > Diagnostics: engine summary | Existing notch settings owner and rule trace readers remain; no new diagnostic cache |
| Step5 parameters | `EnableV21`/`EnableV22(v2.2)`/`SelectedNotchExportFileTypeOption`/`SelectedNotchExportProfileOption`/`NullValue`/`NotchThresholdQ7`/`NotchThresholdPercent`/`LinkNotchThresholds` | No | Yes | Summary + Open Settings | Right panel retains Export actions. One `NotchSettings.HasEnabledVersion` predicate guards draft edits, direct edits and the final merged pair; the last enabled version cannot be disabled. Invalid merges keep Settings open without applying any field. Valid single-version swaps publish atomically; old-project normalization is unchanged |
| Validation diagnostics (internal Step6) | `NotchValidationRegularPadId` | No | No | Inspector > Diagnostics | Existing validation action/session; no pad selection is required when a REG id is entered |
| DXF edit session | `HiddenCadPadIds`/`DxfCombinedCadGroups`/`DxfCadLayerOverrides` (project state) | No | No | No | `DXF edits` actions on the left; the summary badge opens `DxfEditChangeListWindow` |
| CAD load overlay workflow | `IsCadLoadCanvasOverlayVisible` (transient UI state) | No | No | No | `Open DXF` / `Load Project` share `RunWithCadLoadCanvasOverlayAsync(...)`; `FreeformHelperView` displays only an inline centered spinner |
| Layer names | `DxfLayerRenames` (project only) | No | No | No | DXF > Layers > Rename or F2. Settings shows the current reference and bounds names. The shared view snapshot keeps DXF names for visibility, layer images and Coordinate. |
| Layer visibility and categories | `LayerToggles` | No | No | No | DXF > Layers contains aggregate visibility and Polyline/Block/Text On/Off. `DxfEditViewModel` projects current catalog/selection state and uses `ApplyLayerCategorySelection`; load, individual toggles, actions and undo refresh the rows. Settings Cancel has no category operation to roll back |

## Persistence hierarchy (comparison)
- Project (full snapshot): `ProjectSettings + ProjectUiSnapshot` (save/load round-trip).
- Project (DXF edit session): `HiddenCadPadIds + DxfCombinedCadGroups + DxfCadLayerOverrides`.
- App General (whitelist): `UiViewSnapshot + UiImportSnapshot + Behavior.ApplyVisualPreferencesOnProjectLoad`.
- Coordinate pixel X/Y currently exists in both project `UiViewSnapshot` and the app-general view clone; when the app visual preference overlay is enabled, app-general values can override the project view. R13.305 preserves that precedence and both persistence paths.
- Step4 scoring is stored only in `ProjectSettings.IndexMapping`; legacy `CandidatePaddingCells` is canonicalized to `CandidateNumber`, and the analyzer still consumes the remaining weights/thresholds/internal limits.
- App General write timing: deferred after `Load Project`; flushed to app settings only after the next successful `Save Project`.
- Default: program defaults (when neither of the first two levels applies).

## Current flow and target flow

- The numbered flow is `Step1 -> Step2 -> Step3 -> Step5`. Step3 already advanced directly to Step5 before R13.305.
- Mapping and validation now live under Inspector > Diagnostics. The Settings link opens the existing `Step4IndexDiagnostics` section, displayed as Diagnostics after Step5 Export.
- R13.301 supplies project-identity rejection and dirty-field merge; R13.302 supplies typed invalidation. Moving a control does not clear selection, rebuild geometry, change undo/zoom or run diagnostics.

## M11 Phase 2 convergence results
1. `RightWorkflowPanel > Overview` is read-only and links to Settings > General for Grid / AA / source / alignment.
2. `Display popup` is for frequent, immediate visual items; M11 treated `SettingsWindow` as the full entry point at the time, but that conclusion has been superseded by the R13.305 operator-facing target.
3. Step3 keeps workflow shortcuts (stage/autoplay) in the right panel; fields that are not normal manual decisions move to advanced/diagnostic or remain only in persistence, with "the entire schema is editable" no longer the goal.
4. Phase 3 added UI guard + ViewModel draft/apply tests to lock in entry contracts (including the Settings draft and right-panel navigation).

Project compatibility: computation mode `0` migrates to `CadAllocation` (`1`) before validation. Both load entries retain an English conversion notice after success and log it to the console. Old `lenScale` fields are ignored and are not saved. V2.1 output and its settings remain supported.
