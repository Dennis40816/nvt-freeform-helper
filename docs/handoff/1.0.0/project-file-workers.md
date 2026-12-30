# Project and DXF file workers

## Scope

Items 10 and 12 cover DXF formatting and publication, independent project capture, one CAD baseline pass, source embedding, project JSON I/O and reopening. Preserve file bytes, file names, message order, cancellation, undo, dirty state and the deferred app settings boundary. Reuse the existing overlay and command registry. Leave layer image export, import choices and layer rename replay intact.

## Context

- Worktree `cmdr-main` on `perf/project/work-off-ui-thread`, head `642b196833408ef76a393eb3948ff91490e1af3c`, base `3c50eafd4096`, target `main`.
- Read `AGENTS.md`, `docs/generated/project-dependency-graph.md`, `docs/agents/domain.md`, `docs/reference/refactor-contract.md`, `docs/reference/behavior-inventory.md` and `ROADMAP.md` before continuing.
- Codex local offline work on Windows. No heavy-work slot assigned to this session. The caller runs builds and tests. No commit, network access or publication in this run.
- Acceptance requires the focused tests below and a real panel check in the caller's environment. No pending design decisions.

## 2026-12-26 checkpoint

Status is local at the head above. All edits are uncommitted. `git diff --check` passed. Static review checked the save-before-picker state, retained sources on a failed read, deferred settings, command exclusion, and output order. Both export paths have formatter, encoder, write and byte checks. Save and reopen cover a rotated pad, mask, embedded sources, baseline passes, worker calls, bytes and failed-save settings. No tests were removed.

The next command is the first line below in the caller's reserved slot with dependencies available. Then run the second line. Build, test, analyzer, ledger and actual panel results are pending. Confirm the original statuses, logs, undo and dirty state on save, cancellation and failure.

```powershell
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -c Debug -p:UseAppHost=false --filter "FullyQualifiedName~CadExportCharacterizationTests|FullyQualifiedName~DxfExport|FullyQualifiedName~ProjectEditingSession|FullyQualifiedName~LoadingOverlayScopeTests|FullyQualifiedName~LoadingScopeCoordinatorTests"
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -c Debug -p:UseAppHost=false --filter "FullyQualifiedName~ProjectSave|FullyQualifiedName~ProjectLoad|FullyQualifiedName~ProjectPathResolution|FullyQualifiedName~ProjectPersistence|FullyQualifiedName~ProjectEmbeddedRetention|FullyQualifiedName~ProjectIoFailure|FullyQualifiedName~ProjectMissingDxf|FullyQualifiedName~ProjectRoundTrip|FullyQualifiedName~ReplaceProjectOutcome|FullyQualifiedName~LegacyProjectMigration|FullyQualifiedName~DxfEditStateCapture|FullyQualifiedName~DxfEditReplayPersistence|FullyQualifiedName~DxfEditPersistence|FullyQualifiedName~RegularMask|FullyQualifiedName~RegularVisibilityMask|FullyQualifiedName~CurrentNotchGenerationBehavior|FullyQualifiedName~AppGeneralPersistence|FullyQualifiedName~JsonProjectStore"
```

## Worktree files

### 10. DXF export

- `src/FreeformHelper.Application/Export/DxfExportWriter.cs`
- `src/FreeformHelper.UI/CadExport/CadExportPorts.cs`
- `src/FreeformHelper.UI/Services/CadExportWorkflow.cs`
- `src/FreeformHelper.UI/Services/TextExportWriter.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/CadExportCharacterizationTests.cs`

### Shared busy state and wiring

- `src/FreeformHelper.UI/Services/ProjectEditingSession.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Core.cs`
- `src/FreeformHelper.UI/ViewModels/Project/ProjectSessionState.cs`

### 12. Project persistence

- `src/FreeformHelper.Application/CadEditing/CadEditDeltaRules.cs`
- `src/FreeformHelper.Application/Settings/ActiveAreaPixelsSettings.cs`
- `src/FreeformHelper.Application/Settings/GridSettings.cs`
- `src/FreeformHelper.Application/Settings/IndexMappingSettings.cs`
- `src/FreeformHelper.Application/Settings/MatchingSettings.cs`
- `src/FreeformHelper.Application/Settings/ViewSettings.cs`
- `src/FreeformHelper.Infrastructure/Project/JsonProjectStore.cs`
- `src/FreeformHelper.Infrastructure/Project/ProjectUiSnapshot.cs`
- `src/FreeformHelper.UI/CadEditing/DxfEditStateCapture.cs`
- `src/FreeformHelper.UI/Contracts/IRegularMaskWorkflow.cs`
- `src/FreeformHelper.UI/Services/AppGeneralPersistenceCoordinator.cs`
- `src/FreeformHelper.UI/Services/ProjectPersistenceUseCase.cs`
- `src/FreeformHelper.UI/Services/RegularMaskWorkflow.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.AppSettings.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.GridRebuild.Background.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Persistence.Project.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.UiSnapshot.cs`
- `src/FreeformHelper.UI/ViewModels/Grid/GridOperationPorts.cs`
- `src/FreeformHelper.UI/ViewModels/Grid/GridRebuildOwner.cs`
- `src/FreeformHelper.UI/ViewModels/Project/ProjectApplyPorts.cs`
- `src/FreeformHelper.UI/ViewModels/Project/ProjectLoadApplier.cs`
- `src/FreeformHelper.UI/ViewModels/Project/ProjectPersistenceCoordinator.cs`
- `src/FreeformHelper.UI/ViewModels/Project/ProjectPersistencePorts.cs`
- `tests/FreeformHelper.Tests/Application/Project/JsonProjectStoreAtomicSaveTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/DxfEditStateCaptureTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/ProjectSaveLoadUserWorkRoundTripTests.cs`

The only new file is this handoff record, docs/handoff/1.0.0/project-file-workers.md.
