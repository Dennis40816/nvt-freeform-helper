# DXF layer rename · #64

## 2026-12-25 · Local checkpoint

The `reference-layer` worktree is on `feat/ui/reference-layer`, targeting `main`. The implementation
is `bde76f87` on top of `5e97e682`. This note is the only later change in this run. Read `AGENTS.md`,
the DXF sections of `docs/reference/behavior-inventory.md` and `DXF-RENAME` in `ROADMAP.md` first.

## Done

The row menu and F2 open one editor. Project load applies the name map before pad edits. Rename
and undo update both the document and its moved-pad baseline. The catalog, visibility and shared
preferences retain DXF names. The source DXF is unchanged. The two pad layer replacement loops
now share one implementation. Net production growth was 182 lines.

Codex ran locally under the owner's offline restrictions. Roslyn parsed 23 changed C# files.
XML parsing and handler-name checks covered the changed AXAML. `git diff --check` passed on
the implementation. No implementation files remain uncommitted. The pre-existing submodule
change was excluded. Nothing was published.

## Left

The owner will build and run tests using the heavy-work queue and an assigned slot. Focus on
`LeftDxfLayerSearchTests`, `DxfExportContentEditsTests` and `LayerCategoryBoundaryCoverageTests`.
Check the actual panel against the approved image and compare DXF, Match and Notch output with
no renames. Verify renamed DXF and image output. No build, lint, tests or real-input checks ran here.

## Next command

Review the implementation before following up on the owner's results.

```powershell
git diff --stat 5e97e682 bde76f87 -- src tests
```
