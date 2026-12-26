# Combined fixes, second review

## 2026-12-26 checkpoint

Local changes in `cmdr-integrate` on `fix/project/combined-fixes` at `cc4e4280197440e6f00e34574ce7ce3c92656186`, targeting main. The review covered `940afd746`. Read AGENTS.md, docs/generated/project-dependency-graph.md, ROADMAP.md, docs/reference/refactor-contract.md and docs/reference/notch-system-reference.md first. This was an offline Codex source correction. The caller owns the reserved heavy-work slot.

### Done

- F1, F9, F11. Project thresholds retain midpoint-to-even rounding. The linked Step 5 percent editor binds to Q7. The local scrubber snaps wheel and drag results. Coverage includes persisted settings and UI snapshot fields, reopening and Undo, and v2.2 generation with a 17 to 15 split after unlinking a project with the earlier saved values.
- F2 to F4. An external drawing reopened at the saved path while CAD is unavailable shares project replay. Preserve pending sources and visibility during a missing-file save. Drop drawing-specific overrides on replacement.
- F5, F8. Validate the final visible pads for a restore before accepting the batch and recording one Undo.
- F6, F7. Compare grid inputs around layer changes, reset and their undo. Preserve a later source selection and restore lost layer choices.
- F10, F11. A Shift click with a missing anchor emits one selection event.

### Left and next command

Local source checks only. No commit, push, download, build, analyzer run or test execution. No ledger edits. In the reserved slot run the following commands in order. Verify the real Step 5 editor with linked Q7 3 and Alt+wheel up, then check missing-file recovery and Undo on an authorized small drawing. Include the untracked converter when committing.

```powershell
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore --filter "FullyQualifiedName~SettingsNumberScrubberInitializationRegressionTests|FullyQualifiedName~NumberScrubberEntryTests|FullyQualifiedName~SettingsFlatLayoutTests|FullyQualifiedName~SettingsNotchExportOwnerCharacterizationTests|FullyQualifiedName~SettingsWindowDraftSummaryBehaviorTests|FullyQualifiedName~SettingsSynchronizationBehaviorTests|FullyQualifiedName~NotchEligibilityBehaviorTests|FullyQualifiedName~NotchTableGenerationBehaviorCoverageTests|FullyQualifiedName~PadCanvasPointerReleasedTests"
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore --filter "FullyQualifiedName~ProjectMissingDxfEditPreservationTests|FullyQualifiedName~CombinedCadGroupLoadWarningTests|FullyQualifiedName~DxfImportOrchestrationCharacterizationTests|FullyQualifiedName~CadImportLayerQualityCharacterizationTests|FullyQualifiedName~ProjectPersistenceUseCaseTests"
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore --filter "FullyQualifiedName~DxfEditChangeListActionBehaviorTests|FullyQualifiedName~DxfEditTransactionCharacterizationTests|FullyQualifiedName~DxfEditUndoRestorationBehaviorTests|FullyQualifiedName~DxfResetUndoCoverageTests|FullyQualifiedName~CadDocumentEngineCharacterizationTests|FullyQualifiedName~DxfNestedCombineClearCharacterizationTests|FullyQualifiedName~DxfChangeListRepeatedActionTests|FullyQualifiedName~ReferenceLayerTests|FullyQualifiedName~DxfEditBoundaryBehaviorTests"
```

### Working tree

`git diff --check` passed. The source delta including the untracked converter is -82 nonblank lines. All changed files are UTF-8 with CRLF. The following paths are modified except for the new converter. This note is also untracked.

```text
src/FreeformHelper.Application/Settings/NotchSettings.cs
src/FreeformHelper.UI/CadEditing/CadDocumentSession.cs
src/FreeformHelper.UI/CadEditing/CadEditContracts.cs
src/FreeformHelper.UI/CadEditing/IDxfEditActions.cs
src/FreeformHelper.UI/Controls/NumberScrubber.Scrub.cs
src/FreeformHelper.UI/Controls/PadCanvasClickReleaseHandler.cs
src/FreeformHelper.UI/Interaction/DxfCadLoadOperations.cs
src/FreeformHelper.UI/Services/CadEditing/CadEditWorkflow.Combine.cs
src/FreeformHelper.UI/Services/CadEditing/CadEditWorkflow.Hidden.cs
src/FreeformHelper.UI/Services/CadEditing/CadEditWorkflow.cs
src/FreeformHelper.UI/Services/CadEditing/DxfEditWorkflow.Reset.cs
src/FreeformHelper.UI/Services/CadEditing/DxfEditWorkflow.cs
src/FreeformHelper.UI/Services/CadLoadWorkflowService.cs
src/FreeformHelper.UI/Services/ProjectPersistenceUseCase.cs
src/FreeformHelper.UI/ViewModels/DxfEditViewModel.ChangeList.cs
src/FreeformHelper.UI/ViewModels/DxfWorkspaceViewModel.Import.cs
src/FreeformHelper.UI/ViewModels/DxfWorkspaceViewModel.LayerFiltering.cs
src/FreeformHelper.UI/ViewModels/DxfWorkspaceViewModel.LayerSelection.cs
src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.CadLoad.cs
src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Core.cs
src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.DxfEditing.cs
src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Operations.LayerSelection.cs
src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Persistence.Project.cs
src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Settings.Sync.cs
src/FreeformHelper.UI/ViewModels/Settings/SettingsNotchDraftOwner.cs
src/FreeformHelper.UI/Views/SettingsSections/SettingsStep5SectionView.axaml
tests/FreeformHelper.Tests/UI/Canvas/PadCanvasPointerReleasedTests.cs
tests/FreeformHelper.Tests/UI/Controls/NumberScrubberEntryTests.cs
tests/FreeformHelper.Tests/UI/ViewModels/DxfEditChangeListActionBehaviorTests.Hidden.cs
tests/FreeformHelper.Tests/UI/ViewModels/DxfEditChangeListActionBehaviorTests.Layers.cs
tests/FreeformHelper.Tests/UI/ViewModels/DxfEditTransactionCharacterizationTests.cs
tests/FreeformHelper.Tests/UI/ViewModels/ProjectMissingDxfEditPreservationTests.cs
tests/FreeformHelper.Tests/UI/Views/SettingsFlatLayoutTests.cs
tests/FreeformHelper.Tests/UI/Views/SettingsNumberScrubberInitializationRegressionTests.cs
src/FreeformHelper.UI/Converters/LinkedThresholdPercentConverter.cs
```
