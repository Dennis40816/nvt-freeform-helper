# Temporary Core source follow-up

- [x] After the Core release that ships `UiEventRunner` (0.9.1), delete the CoreSource project, drop `NVT_CORE_SOURCE_CONSUMPTION`, and bump the Core package pin. Remove copy-specific integrity guards and exclusions. Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).

# Settings Save with a grid rebuild (R13.302 review)

- [ ] No deadline. A Save that changes a step 3 setting (for example To Regular) together with a grid value keeps the old notch preview until the rebuild publishes, and keeps it if the rebuild fails. `SettingsApplyCoordinator` drops `RefreshNotchCanvasPreview` while a rebuild is pending, and `InvalidateStep3` clears only steps 4 and 5. Clear the preview at once and add a test that changes no step 2 setting. Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).

# Spinner process sites without tests

- [ ] No deadline. `CadLoadSpinnerProcessHost.EnsureProcessStartedAsync`, the warmup `catch` in `QueueStateSync` and `CleanupProcess` have no test. Reaching them needs a real spinner process, and the only seam is `Process.Start` (`CadLoadSpinnerProcessHost.cs`). Moving that statement behind a delegate makes the ledger count a new banned-API fingerprint (RS0030), which it refuses. When the ledger tool stops treating a move as a new fingerprint, put `Process.Start` behind a delegate and test these sites.
- [x] The pipe server loop of `CadLoadSpinnerWindow` used a bare `catch`. It now uses `catch (Exception ex) when (ExceptionPolicy.IsRecoverable(ex))`, so an out-of-memory exception in the request handling is no longer swallowed there. It now ends the loop instead (see the next item). `bareCatch` went from 1 to 0 and `catchException` is unchanged.
- [ ] No deadline. The spinner's IPC loop fails silently when the pipe cannot be created or `WaitForConnectionAsync` fails with anything other than cancellation: the `NamedPipeServerStream` constructor in `RunIpcLoopAsync` is outside every `try`, and `CadLoadSpinnerWindow` keeps the faulted task in `_ipcLoopTask` without observing it. The same silent end also happens when an out-of-memory exception escapes the request handling: the loop ends, the unobserved task faults, nothing is logged, and the spinner stops answering IPC until its process ends. Handle and log all of these in a separate behavior PR. Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).

# Legacy console follow-up

- [x] The Core console list replaced the legacy console panel. The text buffer of `ShellViewModel.Console.cs`, its gate and the `OnLogEntriesChanged` hook are deleted. Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).
- [x] Core 0.9.4 is pinned and the console zoom is connected. `ConsoleSession` keeps the zoom value (Core does not store it), the panel assigns it when it creates the list, and the `ZoomChanged` event saves it (range 80% to 300%). Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).
- [ ] Refresh the stale locations in `eng/code-health/baseline.json`. Four entity locations of `FreeformHelperView` still name the deleted console partials (`FreeformHelperView.Console.cs`, `.Console.Events.cs`, `.Console.Rendering.cs` and `.ConsoleLinks.cs`), and the surviving `Logger` finding names `FreeformHelperView.Console.cs` although the field now lives in `ConsoleHost.cs`. Do it when `LowerBaseline` can refresh a location without a new fingerprint or a higher count. Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).
- [ ] Decide whether the console zoom should persist across restarts. It lasts for the session now. A persisted value needs an app-level setting and a rule for the deferred settings flush. Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).

# Test seams that the ledger fingerprints make expensive

- [ ] No deadline. `AppGeneralPersistenceForTests`, `NotchCacheForTests`, `WorkflowDataForTests` and `RegularVisibilityMaskForTests` (`FreeformHelperViewModel`) expose private state objects to tests. Removing them means rewriting about 12 tests to go through public commands. Renaming them does not lower any ledger number.
- [ ] With ST3 and ST5. Decide whether field moves need a test seam: tests reach private view model and canvas names through `*PrivateAccess` helpers with `[UnsafeAccessor]`. A read-only seam would add members that only tests call, which the test rules do not allow. A separate change can pin the `[UnsafeAccessor]` counts with a ratchet test. The November 2026 counts are in git history, removed with the CS0 documents.

# Right panel text reduction (owner rule 2026-10-17: important / debug / explanation / delete)

- [x] Inspector tab: two developer-facing texts deleted, the rule trace description is a tooltip, and Snapshot details plus Rule trace sit under one Debug details fold that is closed when the inspector shows another pad (owner answers Q25 to Q27, 2026-10-31 08:54). Proposal: `nfh-pc-notes/proposal-right-panel-debug-fold.md`
- [ ] Overview tab and Step 6 quick trace: apply the four classes word by word (write the text-by-text table first). One PR per panel
- [ ] Step 1, 2, 3, 4 and 5 panels: same, one PR each. Step 3 has the largest block of debug notes (about 75 words) that should fold or become tooltips
- [x] Snapshot details is written twice in `RightWorkflowInspectorView.axaml` (CAD and regular). Merged into one template in [#391](https://github.com/Dennis40816/nvt-freeform-helper/pull/391) (2026-11-08, merge commit `12958ed`). The rendered output is byte-identical in both themes. The new template keeps the old 6 px empty slot (`HasLeadingGap`); removing it moves the content by 6 px and needs an owner decision
- [ ] Decide whether the right panel needs one global "include debug" switch, like the message center, that opens every Debug details fold. Not needed while only the Inspector has a fold
- [ ] When NFH adopts the Core version that ships `CollapsiblePanel`, move `HidePanelBlock` and the `workspaceFoldHeader` accordion to it

# Shell tabs (inventory item F8, owner question Q147)

- [x] Dev tab: release builds hide it, development builds show it. A development build has a pre-release suffix in its version (`X.Y.Z-g.N`, see the version rules in `ROADMAP.md`), and an unknown version counts as development. This is the default of owner question Q147 (inventory F8, PC chat Q40) until the owner decides. `ShellViewModel.IsDevPageAvailable` is a required property: the app start passes `AppBuildChannel.IsDevelopmentBuild` and every test says which value it wants
- [x] The How To Use text (`HowToUseView.axaml`, "Top tabs: Freeform Helper, How To Use, Dev.") still lists the Dev tab, so a release build describes a tab the user cannot see. Fix it in a separate PR together with the other stale texts

# Duplicates and gaps found while moving rules out of the UI project (2026-12-02)

- [x] No deadline. `PadMatcher` and `RegularPadOwnerShares` compute the same coverage ratio from the same raw values and compare it with different thresholds. Decide whether one coverage result should feed both. `NotchRowExplanationProjector.BuildCell` sums `SourceArea / RegularArea` per IC or diff after the reachability and threshold rules, so it may be a different business result. Check that first, and share only the geometry evidence if it is. Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64) Checked on 2026-12-03: no wrong result was found. One threshold drops geometry noise, the other is the Notch minimum overlap, and the projector sums a different result. No change.
- [x] No deadline. `NotchExportWorkflow` (lines 88 to 92) checks readiness again after the dialog closes, but it does not compare the table version. Check whether a table that changed while the dialog was open can be exported.
- [x] No deadline. The test `ProgressCommand_ResetNotificationThrows_FinallyCompletesProgressAndClearsBusy(Match)` in `OperationProgressLifecycleBehaviorTests.cs` failed once in a run with no code change near it. No log was kept. The next time it fails, keep the assertion message and the run link, then find the timing dependence or record it as a known flaky test. [#859](https://github.com/Dennis40816/nvt-freeform-helper/pull/859) drains the queued progress of the first command before the test observes the next one. It is not confirmed that this caused the one failure.
- [ ] No deadline. Known flaky test: `DisplaySettingsCanvasEffectTests.MaxAreaBuckets_ChangesTheNumberOfCadFillColorsAsync` failed once, in the `test (core)` job of [run 52284925640](https://github.com/Dennis40816/nvt-freeform-helper/actions/runs/52284925640) for [#934](https://github.com/Dennis40816/nvt-freeform-helper/pull/934). The CI log kept the test name only, not the assertion message. It did not fail again in 120 local runs of its class: 30 runs idle and 30 runs on four busy cores, each for the CI merge of that pull request and for `main` `eae8874c`. These runs covered the class alone, not the whole shard. Suspected cause, not confirmed: a thread race in the headless test environment (see `HeadlessDispatcherSetup.EnsureRunLoopDispatcher` in `AvaloniaTestApp.cs`). The next time it fails, keep the trx file with the assertion message and the run link, then find the timing dependence. Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64)
- [x] No deadline. The index mapping report keeps its subscription when its window closes. Check that the subscription is dropped on close. Fixed in [#859](https://github.com/Dennis40816/nvt-freeform-helper/pull/859).
- [ ] No deadline. The To Full diagnostic writer prints at most 8 regular rows of one CAD pad and then `+N more regular(s)` (`NotchToFullDiagnostics`), so the owner summaries cover only those rows. Check whether an owner can be missing from a summary. Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64)

# Follow-ups from the main roadmap audit (2026-12-03)

- [ ] No deadline. Restore named-control initialization in `RightWorkflowSettingsTabView`.
  Its handwritten `InitializeComponent` only calls `AvaloniaXamlLoader.Load`.
  Named fields such as `Step2Block` stay null, so the expansion handler returns before `BringIntoView`.
  Found by reading code. Not reproduced in the running application.
  Source: [RightWorkflowSettingsTabView.axaml.cs](src/FreeformHelper.UI/Views/RightWorkflowSections/RightWorkflowSettingsTabView.axaml.cs#L37) and its [expansion handler](src/FreeformHelper.UI/Views/RightWorkflowSections/RightWorkflowSettingsTabView.axaml.cs#L66).
- [x] No deadline. Reuse the DXF regular-source validation in the hint refresh. Shared Application checks; caller messages unchanged.
  `RefreshDxfRegularSourceHint` repeats the missing-DXF, missing-layer, visible-pad and X*Y checks in `GridSourceRules.SelectDxfLayer`.
  The mismatch text already uses the shared builder.
  Keep the existing messages while sharing the source facts.
  Source: [DxfWorkspaceViewModel.LayerFiltering.cs](src/FreeformHelper.UI/ViewModels/DxfWorkspaceViewModel.LayerFiltering.cs#L167) and [GridSourceRules.cs](src/FreeformHelper.Application/Services/GridSourceRules.cs#L11).
- [x] No deadline. Investigate a loaded project becoming unsaved during background Notch table prewarm.
  Simulation prewarm reached `PrepareNotchGenerationInputs`, which called `ApplyUiToSettings` with `markUnsaved: true`.
  Fixed: generation no longer marks the project unsaved, and a bounds source layer edit marks it by itself.
  Covered by `LoadProject_BackgroundPrewarm_KeepsProjectClean`.
  Source: [ShellViewModel.Workspaces.cs](src/FreeformHelper.UI/ViewModels/ShellViewModel.Workspaces.cs#L191), [FreeformHelperViewModel.NotchTableGeneration.cs](src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchTableGeneration.cs#L52), [FreeformHelperViewModel.Settings.Sync.cs](src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Settings.Sync.cs#L215) and [the dirty-state guard](src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Operations.LayerSelection.cs#L25).

# Styles with no user found (interaction state inventory, 2026-12-23)

- [ ] No deadline. A read of the styles found no product view that uses `Button.icon`, `verificationTableRow`,
  `verificationStepRailNode`, `padInfoSectionToggle`, `shellTabStrip` or `BrushToggleChecked*`.
  Prove that each one has no user (XAML, code and tests) before deleting it. Some share a selector with a style in use.
  `docs/guides/ui-density-token-rules.md` still recommends `padInfoSectionToggle`; change it with the deletion.
  Refs [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64)
