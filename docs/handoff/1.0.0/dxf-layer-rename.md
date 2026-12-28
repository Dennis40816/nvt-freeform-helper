# DXF layer rename · #64

## 2026-12-25 · Built and tested

The `reference-layer` worktree is on `feat/ui/reference-layer`, targeting `main`. Read `AGENTS.md`,
the DXF sections of `docs/reference/behavior-inventory.md` and `DXF-RENAME` in `ROADMAP.md` first.

## Done

The row menu and F2 open one editor. Project load applies the name map before pad edits. Rename
and undo update both the document and its moved-pad baseline. The catalog, visibility and shared
preferences retain DXF names. The source DXF is unchanged. The two pad layer replacement loops
share one implementation.

One run of the affected tests covered 2134 tests. Its two failures (rename buttons without
tooltips, visual source baseline) are fixed. The rename, export content, layer category, layout
guard and baseline tests pass after the last change (52 of 52). `lint.ps1 -UseNoAppHost` reports
0 findings. With no renames, DXF export, Match and Notch give the same results as the base on three
local samples.

The panel was compared with the approved design image: the reference layer shows a check mark, the
rename field is filled and its text is centred. The field also keeps the standard keyboard focus
frame of the app.

## Left

Run `repo-health.ps1 -Mode Verify`, have the branch diff reviewed (`src` grows by more than 200
lines), then open the pull request. Renamed layers appear under their new names in exported DXF
files; say so in the pull request.

## Next command

```powershell
git diff --stat origin/main...HEAD -- src tests
```

## 2026-12-28 · Combined with the reference layer and matched to the design

Status: local. Branch `feat/layers/reference-layer-and-rename`, base `a8019497`, code head
`44f6cfba`, target `main`. The branch carries the rename work above and the reference layer work,
and replaces `feat/ui/reference-layer`.

The layer row, its menu, the pad count warning, the dashed reference outlines and the selected
reference pad now follow the approved design images in the dark and light themes. The new row,
warning and canvas tests failed against the previous code first. The reference layer drawing then
moved to `PadCanvasReferencePainter`, and the canvas type ceiling in the ledger dropped to 4674.
The affected tests passed (2504 of 2504) on that code.

One earlier run had a single headless cleanup error (`The calling thread cannot access this
object`) in `DisplaySettingsCanvasEffectTests`. The same set passed on the next run.

Left: full test run, `lint.ps1 -AllFiles`, `repo-health.ps1 -Mode Verify` and an independent
review on the final head, then the pull request. The pull request reports their results.
