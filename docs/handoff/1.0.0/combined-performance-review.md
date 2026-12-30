# Combined performance review corrections

## Scope and baseline

Worktree `cmdr-integrate`, branch `fix/project/combined-fixes`, target `main`. The behavior baseline is `4999144b`. The first review covered `940afd746..cc4e4280`. The follow-up is local on `36756ead`. Read AGENTS.md, docs/generated/project-dependency-graph.md, docs/agents/domain.md, docs/reference/refactor-contract.md, docs/reference/notch-system-reference.md and ROADMAP.md first.

Codex worked offline on Windows with PowerShell. The caller reserves heavy-work slots. Runtime settings have not been exercised. The eleven performance changes must preserve display and file order, selection notifications, project logs, undo, all computed values and exports.

## Combined changes after review

The initial batch is in `36756ead`. The last checkpoint lists the local follow-up.

- 2 and 1. Detail and generation share the Notch settings capture. The snapshot keeps the default single-IC grid used at `4999144b`. The two-IC CurrentGain case with ToFull off and a 130% cap keeps a 30% transfer and a 130% total. Simulation and export use the same generated table.
- 3. Share exact panel and pool signatures, boundary sets and queries within a cold preview. The inspector and session use the same request. `NotchInputCounts` measures each construction once on a cold preview and zero additional constructions on a warm hit.
- 4 and 9. Match consumes published display and IC groups. After a layer switch and Undo, Match must publish links without resolving grid cells again. Project replay also checks ordering and links.
- 5. Project imports log the path layer count at Info even on reopen. Embedded imports store the catalog and stamp silently. Standalone loads keep their Info and Debug messages.
- 6 and 10. Count linked row sorting and use visible selection totals in one hidden count calculation. With Show Selected Only off, publish the parent count and update its summary before notifying groups.
- 7 and 11. Export the selected pads directly. Count bounds reads from command through preview and files. Wait for the actual window on open and reopen.
- 8. Measure allocations for the entire sized grid snapshot and keep copy independence assertions.

For the initial batch, `git diff --check` passed. `git diff --shortstat -- src` reported 37 files, 407 insertions and 549 deletions. `git diff --shortstat -- tests` reported 17 files, 258 insertions and 41 deletions. Strict UTF-8 decoding and `git ls-files --eol` confirmed CRLF for all 53 remaining tracked files. The removed request file is listed below. No ledger entries were edited. The affected partial type file counts are unchanged.

## Left and next command

Run the following commands in a reserved heavy-work slot, starting with the first command. Check compiler and analyzer diagnostics and regression results before committing. Applying the effective grid to the Notch snapshot would change the guarded output and needs a separate decision.

```powershell
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -p:UseAppHost=false --filter "FullyQualifiedName~NotchDetail|FullyQualifiedName~NotchElectrodeCoverageGuardTests|FullyQualifiedName~NotchGenerationCharacterizationTests|FullyQualifiedName~NotchComputation|FullyQualifiedName~NotchPreviewTimingCharacterizationTests|FullyQualifiedName~NotchV22Compensation|FullyQualifiedName~NotchV22BoundaryQueryBehaviorTests|FullyQualifiedName~NotchV22ResolvedResultServiceTests|FullyQualifiedName~NotchTableGeneratorTests|FullyQualifiedName~NotchResolvedSnapshotTests|FullyQualifiedName~PadInspectorDeferred|FullyQualifiedName~CurrentNotchGenerationBehaviorTests|FullyQualifiedName~NotchPreviewExportHandoffBehaviorTests"
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -p:UseAppHost=false --filter "FullyQualifiedName~LayerSelectionBatchEffectsBehaviorTests|FullyQualifiedName~DxfImportOrchestrationCharacterizationTests|FullyQualifiedName~IndexMappingDataRulesCharacterizationTests|FullyQualifiedName~DxfIndexAssigner|FullyQualifiedName~CadOutputFwDiff|FullyQualifiedName~DxfIcResolverTests|FullyQualifiedName~SmallUiRuleOwnershipTests|FullyQualifiedName~DxfIndexRebuildPublication|FullyQualifiedName~LayeringBaselineTests|FullyQualifiedName~LayerCatalogState|FullyQualifiedName~OpenDxfSinglePassTests"
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -p:UseAppHost=false --filter "FullyQualifiedName~NotchExportSelection|FullyQualifiedName~NotchExportHiddenRowsHint|FullyQualifiedName~NotchExportRowSelectionCharacterizationTests|FullyQualifiedName~LayerImageFileWriterTests|FullyQualifiedName~CadExportCharacterizationTests|FullyQualifiedName~DxfLayerImageExportSettingsBehaviorTests|FullyQualifiedName~DxfLayerImageExportWindowOutcomeTests"
```

## Initial batch in `36756ead`

The list covers source and test changes relative to `4999144b`.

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

## Checkpoint 2026-12-26 after independent review

Local changes against `36756ead` include this note and the following files. No build, test, restore, network operation or commit was attempted during this follow-up.

- `FreeformHelperViewModel.NotchTableGeneration.cs` and `NotchDetailOpeningCharacterizationTests.cs` retain the baseline guard calculation and compare all output fields between detail and generation. The row-less electrode on the other IC still reserves 100% at the same local diff.
- `NotchExportSelectionViewModel.Selection.cs` and `NotchExportSelectionProjectionSearchTests.cs` restore and assert parent-first selection notifications.
- `LayerCatalogStateService.cs` and `LayerCatalogStateRefreshBehaviorTests.cs` restore project logging and check cache reuse by subsequent standalone loads.
- `LayerSelectionBatchEffectsBehaviorTests.cs` compares cell resolution counts immediately around Match for both scan directions.
- `NotchComputationInputs.cs` and `NotchPreviewTimingCharacterizationTests.cs` use the workspace counters. The thread-static counters are gone from `NotchV22ResolvedResultService.cs`, `NotchV22CompensationService.cs`, `NotchV22CompensationService.Boundary.cs` and `NotchV22CompensationService.SpatialIndex.cs`.

`git diff --check` passed. `git diff --shortstat -- src` reported 8 files, 44 insertions and 29 deletions. `git diff --shortstat -- tests` reported 5 files, 52 insertions and 13 deletions. Strict UTF-8 decoding and `git ls-files --eol` confirmed CRLF in the worktree. The next step is the first `dotnet test` command under **Left and next command**. Runtime verification is pending.
