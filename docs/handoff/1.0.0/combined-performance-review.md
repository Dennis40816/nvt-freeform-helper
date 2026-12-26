# Combined performance review corrections

## Scope and baseline

Worktree `cmdr-integrate`, branch `fix/project/combined-fixes`, target `main`. Baseline and HEAD are `4999144be81dee780f4201fe19d303dbc3f899d6`. The review covered `940afd746..cc4e4280`. Read AGENTS.md, docs/generated/project-dependency-graph.md, docs/agents/domain.md, docs/reference/refactor-contract.md, docs/reference/notch-system-reference.md and ROADMAP.md first.

Codex worked offline on Windows with PowerShell. The caller reserves heavy-work slots. Runtime settings have not been exercised. The scope is the eleven reported normal-use problems. Preserve display and file order, selection, undo, and all values except the incorrect cross-IC coverage calculation.

## Checkpoint 2026-12-26

Status is local, uncommitted. All edits are against the HEAD above. No build, tests, package operations, network access, commit or push in this run.

- 2 and 1. Generation and detail share effective grid and Notch settings. The two-IC regression expects a 50% transfer with a 130% cap. Renamed the comparer.
- 3. Share exact panel and pool signatures, boundary sets and queries within a cold preview. The inspector and session now use the same request. Verify both cold construction counts and warm hits.
- 4 and 9. Match consumes published display and IC groups. Check cell resolutions on layer switch and Undo, then grid publication, replay order and actual links after loading edited projects.
- 5. Reuse the path and embedded catalog stamps for the original Info and Debug decisions.
- 6 and 10. Count linked row sorting and use visible selection totals in one hidden count calculation.
- 7 and 11. Export the selected pads directly. Count bounds reads from command through preview and files. Wait for the actual window on open and reopen.
- 8. Measure allocations for the entire sized grid snapshot and keep copy independence assertions.

`git diff --check` passed. `git diff --shortstat -- src` reported 37 files, 407 insertions and 549 deletions. `git diff --shortstat -- tests` reported 17 files, 258 insertions and 41 deletions. Strict UTF-8 decoding and `git ls-files --eol` confirmed CRLF for all 53 remaining tracked files. The removed request file is listed below. No ledger entries were edited. The affected partial type file counts are unchanged.

## Left and next command

The caller must run the following commands inside a reserved slot, starting with the first command. Confirm compiler and analyzer diagnostics and the regression results before committing. No open design decision.

```powershell
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -p:UseAppHost=false --filter "FullyQualifiedName~NotchDetail|FullyQualifiedName~NotchElectrodeCoverageGuardTests|FullyQualifiedName~NotchGenerationCharacterizationTests|FullyQualifiedName~NotchComputation|FullyQualifiedName~NotchPreviewTimingCharacterizationTests|FullyQualifiedName~NotchV22Compensation|FullyQualifiedName~NotchV22BoundaryQueryBehaviorTests|FullyQualifiedName~NotchV22ResolvedResultServiceTests|FullyQualifiedName~NotchTableGeneratorTests|FullyQualifiedName~NotchResolvedSnapshotTests|FullyQualifiedName~PadInspectorDeferred|FullyQualifiedName~CurrentNotchGenerationBehaviorTests"
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -p:UseAppHost=false --filter "FullyQualifiedName~LayerSelectionBatchEffectsBehaviorTests|FullyQualifiedName~DxfImportOrchestrationCharacterizationTests|FullyQualifiedName~IndexMappingDataRulesCharacterizationTests|FullyQualifiedName~DxfIndexAssigner|FullyQualifiedName~CadOutputFwDiff|FullyQualifiedName~DxfIcResolverTests|FullyQualifiedName~SmallUiRuleOwnershipTests|FullyQualifiedName~DxfIndexRebuildPublication|FullyQualifiedName~LayeringBaselineTests|FullyQualifiedName~LayerCatalogState|FullyQualifiedName~OpenDxfSinglePassTests"
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -p:UseAppHost=false --filter "FullyQualifiedName~NotchExportSelection|FullyQualifiedName~NotchExportHiddenRowsHint|FullyQualifiedName~NotchExportRowSelectionCharacterizationTests|FullyQualifiedName~LayerImageFileWriterTests|FullyQualifiedName~CadExportCharacterizationTests|FullyQualifiedName~DxfLayerImageExportSettingsBehaviorTests|FullyQualifiedName~DxfLayerImageExportWindowOutcomeTests"
```

## Working tree

This note is untracked. The following edits are local and must be preserved together.

```text
M	src/FreeformHelper.Application/Services/CadOutputFwDiffIndexAssignmentService.Conflicts.cs
M	src/FreeformHelper.Application/Services/CadOutputFwDiffIndexAssignmentService.Grouping.cs
M	src/FreeformHelper.Application/Services/CadOutputFwDiffIndexAssignmentService.cs
M	src/FreeformHelper.Application/Services/DxfIndexAssigner.cs
M	src/FreeformHelper.Application/Services/LayerImageExport/LayerImageLayer.cs
M	src/FreeformHelper.Application/Services/NotchTableGenerator.Generation.V22.cs
M	src/FreeformHelper.Application/Services/NotchV22CompensationService.Boundary.cs
M	src/FreeformHelper.Application/Services/NotchV22CompensationService.SpatialIndex.cs
M	src/FreeformHelper.Application/Services/NotchV22CompensationService.Stages.cs
M	src/FreeformHelper.Application/Services/NotchV22CompensationService.cs
M	src/FreeformHelper.Application/Services/NotchV22ResolvedResultService.cs
M	src/FreeformHelper.Domain/FreeformHelper.Domain.csproj
M	src/FreeformHelper.Domain/Pads/CadPad.cs
M	src/FreeformHelper.Domain/Pads/CadPadSet.cs
M	src/FreeformHelper.UI/CadEditing/CadDocumentSession.cs
M	src/FreeformHelper.UI/Interaction/IDxfLayerCatalog.cs
M	src/FreeformHelper.UI/Interaction/NotchGenerationContracts.cs
M	src/FreeformHelper.UI/Services/CadExportWorkflow.cs
M	src/FreeformHelper.UI/Services/LayerCatalogStateService.cs
D	src/FreeformHelper.UI/Services/Notch/NotchComputationRequest.cs
M	src/FreeformHelper.UI/Services/Notch/NotchComputationSession.cs
M	src/FreeformHelper.UI/Services/NotchDetailUseCase.cs
M	src/FreeformHelper.UI/Services/NotchExportSelectionProjectionBuilder.cs
M	src/FreeformHelper.UI/Services/NotchExportSelectionSummaryProjector.cs
M	src/FreeformHelper.UI/Services/NotchExportSelectionWorkspaceLinkService.cs
M	src/FreeformHelper.UI/ViewModels/DxfWorkspaceViewModel.Import.cs
M	src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchDetails.Compensation.cs
M	src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchDetails.cs
M	src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchTableGeneration.cs
M	src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.PadInspectorDeferred.cs
M	src/FreeformHelper.UI/ViewModels/Grid/GridMatchingOwner.cs
M	src/FreeformHelper.UI/ViewModels/Inspector/InspectorDeferredRefreshOwner.cs
M	src/FreeformHelper.UI/ViewModels/Inspector/InspectorDeferredRefreshPorts.cs
M	src/FreeformHelper.UI/ViewModels/Mapping/IndexAssignmentOwner.cs
M	src/FreeformHelper.UI/ViewModels/Notch/NotchComputationInputs.cs
M	src/FreeformHelper.UI/ViewModels/NotchExportSelectionViewModel.Selection.cs
M	src/FreeformHelper.UI/ViewModels/NotchExportSelectionViewModel.Workspace.cs
M	tests/FreeformHelper.Tests/Application/Notch/NotchTableGeneratorTests.A1Facts.cs
M	tests/FreeformHelper.Tests/Application/Notch/NotchTableGeneratorTests.CadAllocationReuse.cs
M	tests/FreeformHelper.Tests/Application/Notch/NotchTableGeneratorTests.cs
M	tests/FreeformHelper.Tests/UI/Services/LayerCatalogStateRefreshBehaviorTests.cs
M	tests/FreeformHelper.Tests/UI/Services/LayerImageFileWriterTests.cs
M	tests/FreeformHelper.Tests/UI/Services/NotchComputationSessionTests.cs
M	tests/FreeformHelper.Tests/UI/Services/NotchExportSelectionProjectionSearchTests.cs
M	tests/FreeformHelper.Tests/UI/Services/NotchExportSelectionSummaryProjectorTests.cs
M	tests/FreeformHelper.Tests/UI/Services/NotchExportSelectionWorkspaceLinkServiceTests.cs
M	tests/FreeformHelper.Tests/UI/Smoke/DxfLayerImageExportWindowOutcomeTests.cs
M	tests/FreeformHelper.Tests/UI/ViewModels/CurrentNotchGenerationBehaviorTests.cs
M	tests/FreeformHelper.Tests/UI/ViewModels/DxfImportOrchestrationCharacterizationTests.cs
M	tests/FreeformHelper.Tests/UI/ViewModels/IndexMappingDataRulesCharacterizationTests.cs
M	tests/FreeformHelper.Tests/UI/ViewModels/LayerSelectionBatchEffectsBehaviorTests.cs
M	tests/FreeformHelper.Tests/UI/ViewModels/NotchDetailOpeningCharacterizationTests.cs
M	tests/FreeformHelper.Tests/UI/ViewModels/NotchExportRowSelectionCharacterizationTests.cs
M	tests/FreeformHelper.Tests/UI/ViewModels/NotchPreviewTimingCharacterizationTests.cs
```
