# Large panel reuse

## Local checkpoint, 2026-12-26

Worktree `cmdr-integrate` on `fix/project/combined-fixes`, based on `940afd746e0059f2398bae9be6b4a2d567cc2a7d`. The target is the current combined branch. Changes are local and uncommitted. Read `AGENTS.md`, `docs/generated/project-dependency-graph.md`, `docs/agents/domain.md`, `docs/reference/refactor-contract.md`, `ROADMAP.md` and the task restrictions first.

The caller requested reuse of known results in nine normal-use paths. Keep values, selection, undo history, row order, framing and file content identical. Work scheduling changes for items 6, 9, 10 and 12 are outside this batch. The session used local source and syntax inspection only. Model settings are unknown. No external writes, downloads, builds, tests, workspace preparation, ledger edits or commits. No pending product decisions.

## Done and left

Source inspection confirmed all nine paths on this head. Changes and count assertions are local. The caller still needs to build, run the tests in a reserved slot, exercise a permitted real panel and check the health ledgers. No speedup or runtime test pass is claimed. No test was removed. The cold embedded load test retains its two-read reference and separately checks the single-pass project path against that reference. The importer wrapper and its test accessor were removed. Tests use the validated importer or the load outcome. Image tests now use the prepared layer. Existing geometry, group, visibility, cache, undo, selection and file comparisons remain in place.

`git diff --check` passed. PowerShell parsed all 76 surviving changed C# files with Roslyn CSharpSyntaxTree.ParseText, with no syntax diagnostics. Strict UTF-8 decoding and `git ls-files --eol` found 76 worktree files with CRLF. The new handoff is untracked and uses UTF-8 CRLF. The source delta from `git diff -U0 -- src` is +26 nonblank lines. The next commands for the caller in a reserved slot follow.

```powershell
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -p:UseAppHost=false --filter "FullyQualifiedName~NotchComputationInputs|FullyQualifiedName~NotchPreviewTiming|FullyQualifiedName~NotchCompensationCache|FullyQualifiedName~DxfImportOrchestration|FullyQualifiedName~LayerSelectionBatchEffects|FullyQualifiedName~DxfIndexAssigner|FullyQualifiedName~CadOutputFwDiffIndexAssignment|FullyQualifiedName~CadLayerUiSnapshot|FullyQualifiedName~OpenDxfSinglePass|FullyQualifiedName~DxfSinglePassImport|FullyQualifiedName~LayerCatalogState|FullyQualifiedName~CadLoadUseCase|FullyQualifiedName~DxfCadLoadValidation|FullyQualifiedName~DxfWorkspaceCompatibility|FullyQualifiedName~CombinedCadGroupLoadWarning|FullyQualifiedName~DxfDuplicate|FullyQualifiedName~DxfEditChain|FullyQualifiedName~DxfEditPersistenceGroupIdentity|FullyQualifiedName~DxfEditReplayPersistence|FullyQualifiedName~DxfExportContentEdits|FullyQualifiedName~ProjectLoadCompatibility|FullyQualifiedName~ProjectLoadDxfFallbackWarning|FullyQualifiedName~ProjectRoundTripViewModel"
dotnet test tests/FreeformHelper.Tests/FreeformHelper.Tests.csproj --no-restore -p:UseAppHost=false --filter "FullyQualifiedName~CurrentNotchGeneration|FullyQualifiedName~ManualSizing|FullyQualifiedName~GridRebuild|FullyQualifiedName~GridSettings|FullyQualifiedName~NotchExportSelection|FullyQualifiedName~LayerImage|FullyQualifiedName~CadExportCharacterization|FullyQualifiedName~ProjectSnapshotMapping"
```

No specific inventory adjustment was established by static checks. For `eng/code-health/baseline.json` and `eng/code-health/test-debt.json`, check with `pwsh -NoProfile -File eng/core-health/repo-health.ps1 -Mode Verify -Repo nfh -Root . -Solution FreeformHelper.sln -BaseRef origin/main`. If the existing debt decreased, the regeneration command is `pwsh -NoProfile -File eng/core-health/repo-health.ps1 -Mode LowerBaseline -Repo nfh -Root . -Solution FreeformHelper.sln -BaseRef origin/main`. Do not edit counts by hand. No project references changed.

## File map and short statistics

All paths are relative to the worktree. The totals below count each path once. Item statistics are from git diff --shortstat scoped to the paths listed in each section. They include the complete diff of shared files, so do not add the item statistics together.

- src — 46 files changed, 554 insertions(+), 508 deletions(-)

- tests — 31 files changed, 396 insertions(+), 89 deletions(-)

## 1. Notch input preparation

One ordered visible list and one matched-ID set per preview. One membership pass per IC. Check ordered results and resolved hits on repeat.

src — 4 files changed, 120 insertions(+), 95 deletions(-)

- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchDetails.Compensation.Inputs.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchDetails.Compensation.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchDetails.cs` (also 8)
- `src/FreeformHelper.UI/ViewModels/Notch/NotchComputationInputs.cs`

tests — 2 files changed, 49 insertions(+), 16 deletions(-)

- `tests/FreeformHelper.Tests/UI/ViewModels/NotchComputationInputsTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/NotchPreviewTimingCharacterizationTests.cs`

## 2. Fitted direct DXF rebuild

Publish imported layers without requesting an early rebuild. Count build status, grid and index publications, selection clear and fit with both settings.

src — 3 files changed, 25 insertions(+), 31 deletions(-)

- `src/FreeformHelper.UI/ViewModels/DxfWorkspaceViewModel.LayerCatalog.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.CadLoad.cs` (also 13, 7)
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Operations.LayerSelection.cs`

tests — 2 files changed, 73 insertions(+)

- `tests/FreeformHelper.Tests/TestInfrastructure/SelectionLayerCanvasProbe.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/DxfImportOrchestrationCharacterizationTests.cs` (also 7)

## 3. Display order and grid cells

Reuse scan order when it equals display order and pass resolved cells to grouping. Check both directions and undo with 20 layers.

src — 3 files changed, 42 insertions(+), 23 deletions(-)

- `src/FreeformHelper.Application/Services/CadOutputFwDiffIndexAssignmentService.Grouping.cs`
- `src/FreeformHelper.Application/Services/DxfIndexAssigner.cs`
- `src/FreeformHelper.UI/ViewModels/Mapping/IndexAssignmentOwner.cs`

tests — 1 file changed, 37 insertions(+)

- `tests/FreeformHelper.Tests/UI/ViewModels/LayerSelectionBatchEffectsBehaviorTests.cs`

## 13. DXF catalog from the import

Pass the catalog through the validated path and stream outcomes. Count pair reads and catalog builds on cold loads.

src — 12 files changed, 86 insertions(+), 121 deletions(-)

- `src/FreeformHelper.Infrastructure/Dxf/DxfLayerCatalogReader.cs`
- `src/FreeformHelper.Infrastructure/Dxf/DxfPadImporter.CadLoad.cs`
- `src/FreeformHelper.UI/Interaction/DxfCadLoadOperations.cs` (also 7)
- `src/FreeformHelper.UI/Interaction/IDxfLayerCatalog.cs`
- `src/FreeformHelper.UI/Services/CadLoadUseCase.cs`
- `src/FreeformHelper.UI/Services/CadLoadWorkflowService.cs`
- Deleted `src/FreeformHelper.UI/Services/DxfImportService.cs`
- `src/FreeformHelper.UI/Services/LayerCatalogStateService.cs`
- `src/FreeformHelper.UI/ViewModels/DxfWorkspaceViewModel.Import.cs` (also 7)
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.CadLoad.cs` (also 2, 7)
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Core.cs` (also 7)
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Persistence.Project.cs` (also 7)

tests — 20 files changed, 73 insertions(+), 53 deletions(-)

- `tests/FreeformHelper.Tests/Application/Cad/Cad3635LoadBenchmarkTests.cs`
- `tests/FreeformHelper.Tests/Application/Cad/CadLoadUseCaseFailureTests.cs`
- `tests/FreeformHelper.Tests/Application/Cad/CadLoadUseCaseFallbackWarningTests.cs`
- `tests/FreeformHelper.Tests/Application/Cad/CadLoadUseCaseTests.cs`
- `tests/FreeformHelper.Tests/Application/Cad/CadLoadUseCaseUnavailableInputTests.cs`
- `tests/FreeformHelper.Tests/TestInfrastructure/FreeformHelperViewModelPrivateAccess.cs` (also 7)
- `tests/FreeformHelper.Tests/UI/Services/DxfCadLoadValidationTests.cs`
- `tests/FreeformHelper.Tests/UI/Smoke/DxfWorkspaceCompatibilityCharacterizationTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/CadExportCharacterizationTests.cs` (also 11)
- `tests/FreeformHelper.Tests/UI/ViewModels/CombinedCadGroupLoadWarningTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/DxfDuplicateGroupBuilderTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/DxfDuplicateVisibilityTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/DxfEditChainCharacterizationTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/DxfEditPersistenceGroupIdentityBehaviorTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/DxfEditReplayPersistenceBehaviorTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/DxfExportContentEditsTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/OpenDxfSinglePassTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/ProjectLoadCompatibilityTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/ProjectLoadDxfFallbackWarningTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/ProjectRoundTripViewModelTests.cs`

## 7. Effective CAD publication after replay

Install the baseline and replay saved edits before publishing effective layers. Check edited and unedited projects, grid publication and match progress.

src — 7 files changed, 53 insertions(+), 64 deletions(-)

- `src/FreeformHelper.UI/Interaction/DxfCadLoadOperations.cs` (also 13)
- `src/FreeformHelper.UI/Services/CadEditing/CadEditReplay.cs`
- `src/FreeformHelper.UI/Services/CadLayerUiSnapshotBuilder.cs`
- `src/FreeformHelper.UI/ViewModels/DxfWorkspaceViewModel.Import.cs` (also 13)
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.CadLoad.cs` (also 2, 13)
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Core.cs` (also 13)
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.Persistence.Project.cs` (also 13)

tests — 2 files changed, 72 insertions(+), 4 deletions(-)

- `tests/FreeformHelper.Tests/TestInfrastructure/FreeformHelperViewModelPrivateAccess.cs` (also 13)
- `tests/FreeformHelper.Tests/UI/ViewModels/DxfImportOrchestrationCharacterizationTests.cs` (also 2)

## 8. Sizing and settings snapshots

Resize only mismatched sizing arrays and let snapshot setters copy once. Check preview, save, snapshot capture, independent rows, flags and growth.

src — 7 files changed, 85 insertions(+), 90 deletions(-)

- `src/FreeformHelper.Application/Services/ManualSizingService.Distribution.cs`
- `src/FreeformHelper.Application/Services/ManualSizingService.cs`
- `src/FreeformHelper.Application/Settings/GridSettings.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchDetails.cs` (also 1)
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.NotchTableGeneration.cs`
- `src/FreeformHelper.UI/ViewModels/FreeformHelperViewModel.PadInspector.Snapshots.cs`
- `src/FreeformHelper.UI/ViewModels/Grid/GridRebuildOwner.cs`

tests — 1 file changed, 48 insertions(+)

- `tests/FreeformHelper.Tests/UI/ViewModels/CurrentNotchGenerationBehaviorTests.cs`

## 4. Search parsing

Parse fields, numeric operands, status and phrases before checking rows. Count candidates and text construction for 30,000 rows.

src — 1 file changed, 84 insertions(+), 79 deletions(-)

- `src/FreeformHelper.UI/Services/NotchExportSelectionProjectionBuilder.cs` (also 5)

tests — 1 file changed, 62 insertions(+)

- `tests/FreeformHelper.Tests/UI/Services/NotchExportSelectionProjectionSearchTests.cs` (also 5)

## 5. Visible rows and counts

Publish visible rows once, keep ordered input, update group counts once and reuse the version summary on search. Check selection, export and preview flags.

src — 5 files changed, 152 insertions(+), 140 deletions(-)

- `src/FreeformHelper.UI/Services/NotchExportSelectionProjectionBuilder.cs` (also 4)
- `src/FreeformHelper.UI/Services/NotchExportSelectionSummaryProjector.cs`
- `src/FreeformHelper.UI/ViewModels/NotchExportSelectionViewModel.Models.cs`
- `src/FreeformHelper.UI/ViewModels/NotchExportSelectionViewModel.Selection.cs`
- `src/FreeformHelper.UI/ViewModels/NotchExportSelectionViewModel.cs`

tests — 1 file changed, 62 insertions(+)

- `tests/FreeformHelper.Tests/UI/Services/NotchExportSelectionProjectionSearchTests.cs` (also 4)

## 11. Layer bounds

Prepare bounds once per layer on the worker. Reuse them for sizing, preview and the shared frame of one or 20 files.

src — 12 files changed, 73 insertions(+), 36 deletions(-)

- `src/FreeformHelper.Application/Services/LayerImageExport/LayerImageBounds.cs`
- `src/FreeformHelper.Application/Services/LayerImageExport/LayerImageExportSource.cs`
- `src/FreeformHelper.Application/Services/LayerImageExport/LayerImageLayer.cs`
- `src/FreeformHelper.UI/CadExport/CadExportPorts.cs`
- `src/FreeformHelper.UI/CadExport/CadExportViewModel.cs`
- `src/FreeformHelper.UI/CadExport/LayerImageExportContext.cs`
- `src/FreeformHelper.UI/CadExport/LayerImageWriteRequest.cs`
- `src/FreeformHelper.UI/Services/CadExportWorkflow.cs`
- `src/FreeformHelper.UI/Services/LayerImageFileWriter.cs`
- `src/FreeformHelper.UI/Services/LayerImagePreviewService.cs`
- `src/FreeformHelper.UI/ViewModels/LayerImageExport/LayerImageExportViewModel.cs`
- `src/FreeformHelper.UI/Views/LayerImageExportWindowHost.cs`

tests — 5 files changed, 63 insertions(+), 27 deletions(-)

- `tests/FreeformHelper.Tests/TestInfrastructure/LayerImageExportViewTestSession.cs`
- `tests/FreeformHelper.Tests/UI/Services/LayerImageFileWriterTests.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/CadExportCharacterizationTests.cs` (also 13)
- `tests/FreeformHelper.Tests/UI/ViewModels/LayerImageExport/LayerImageExportTestData.cs`
- `tests/FreeformHelper.Tests/UI/ViewModels/LayerImageExport/LayerImagePreviewServiceTests.cs`
