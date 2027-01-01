# Workspace action bar checkpoint

Date: 2027-01-01. Status: local, verified; not integrated or published.

## Outcome and scope

The workspace footer uses one action row: a small next-step caption and bold name on the left, with the primary action centered on the right. Its top divider spans the panel content edge to edge. The filled footer surface is removed. At the minimum panel width the text wraps without clipping or overlapping the action. RestoreHint retains its name, tooltip, event and behavior, on a separate row when visible.

No-DXF wording and wrapping remain unchanged. Export has no caption or hint height. Button texts, commands and visibility rules remain unchanged. Selection, rebuild, zoom, undo and downstream invalidation policies are unchanged.

Branch: `feat/ui/one-line-action-bar`, worktree: `calibration-images`.
Baseline: `origin/main` at `7e4ebf5b540d19269557acd5bda184994c32d1fa`.
Implementation: `93c2a9f6`.
Target: `ROADMAP.md` UI-REDESIGN, version 1.0.0. This is only the footer slice.

Read first: `AGENTS.md`, `docs/agents/domain.md`, `docs/guides/ui-density-token-rules.md`, and the implementation commit. The owner's task selected this design and authorized local commits only. Runtime/model overrides: none.

## Verification

All heavy commands ran through an external PowerShell runner holding a PC-NFH narrow heavy slot, with release in finally. All build/test/format commands used `--no-restore`. No package downloads or workspace preparation scripts ran.

- UI project build: passed, 0 warnings and 0 errors.
- Targeted tests: 83 passed, 0 failed, 0 skipped. Filter: ShortWorkflowPanelTests, ShellNavigationEntryTests, WorkspaceIntegratedLayoutTests, UiLayoutGuardTests and WorkflowPanelStateCharacterizationTests.
- Footer tests cover no DXF, Steps 1 and 2, both export entries, every caption/name/action text, zero export hint height, full-width placement, primary vertical centering and clipping/overlap at panel widths 220 and 360. Restore interaction runs at both widths.
- `scripts/tests/lint.ps1 -UseNoAppHost -SkipNormalizeLineEndings`: passed through a runner that adds `--no-restore` to dotnet invocations. XAML action roles: 0 issues. Format verification passed. Analyzer UI build: 0 warnings and 0 errors.
- Existing test-host RS0030 warnings remain in untouched infrastructure. No warnings were suppressed.
- Changed text files use CRLF; C# files use UTF-8 without BOM. `git diff --check` passed.
- Code-health ledgers and their limits are unchanged. Changed files remain below the file-line limits; no type or member carrying recorded debt was renamed or moved. The full health verifier was not run: no ledger regeneration or PR was requested.

## Visual evidence and temporary files

The owner's external `shots-step-bar` directory contains 20 PNGs: Step 1, Step 2, no DXF, export, and Step 1 at width 220, each in Dark and Light and before/after pairs. Before was captured after `git switch --detach origin/main`; after was captured after switching back to the feature branch. Every PNG was opened and checked. Both themes also passed a rendered Dev-page preview check.

Only public synthetic geometry was used. No private submodule was read. No sample geometry or source filenames appear in the panel captures.

Temporary capture tests were never staged or committed. They were moved outside the worktree, not deleted. Retained external files: `run-stepbar.ps1`, `ZzStepBarCaptureTests.before.cs`, `ZzStepBarCaptureTests.after.cs`, `ZzStepBarCaptureTests.completed.cs`, and the 20 PNGs. Normal ignored build outputs also remain.

## Concept inventory and review

Added calculation copies: zero. The existing navigation presentation remains the sole owner of footer display data, with a forwarding property on the ViewModel. The workflow total comes from `WorkflowStepId`; no second step-count constant was introduced. Existing stepNote/workspaceSectionTitle text styles, spacing and font tokens are reused. The added shared stepCaption style sets only the small font token and is previewed on Dev.

Removed: the old combined step-number/name footer text and the stacked hint/action layout. No shared implementation was deleted. Commands and RestoreRequested retain their existing entries. Metric: the normal footer changes from two stacked content rows to one, and the divider's horizontal inset changes from the parent padding to zero.

Review: implementation and real-input tests, followed by visual inspection; no remaining normal-use defect found. No GitHub write, push, merge or main-checkout change was made.

## Done, left, next command

Done: implementation, targeted tests, lint, both capture revisions, visual inspection, and local implementation commit.
Left: owner review of the local diff and screenshots; no implementation work remains.
Next command: `git show --stat 93c2a9f6`.
