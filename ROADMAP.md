# FreeformHelper Roadmap

This file is the single plan for FreeformHelper. It replaces the former task list in `TODO.md` and `docs/guides/refactor-roadmap-1.3.x.md`; their history stays in git.

Work runs on three lines:

1. **Fix line**: hotfixes for the latest release.
2. **Product features**: product work on the development line.
3. **Core integration**: adopting NVT Core packages and modules.

Core integration must never block the fix line.

## How to use this file

- Each item states its target version, status and PR or issue link.
- Status is one of: `Not started`, `In progress`, `Blocked: <reason>`, `Waiting for owner`, `Done`.
- Keep the existing IDs (`R13.*`, `S15.*`, `S11.*`). The `13` in `R13` is a historical number, not a version. Commits and PRs refer to them as `Refs: ROADMAP.md <ID>` until the item has an issue; then use `Refs #N`.
- When you find new work, add it here under the right line at once.
- When a release ships, delete its done items. Git history keeps them.
- `pwsh .agents/skills/repo-optimizer-loop/scripts/list_pending_todo.ps1 -TodoPath ROADMAP.md` lists the open items.

Links of the form `Dennis40816/FreeformHelper/issues/N` point to the archived private repository. They stay readable after the archive.

## Release state

| Item | Value |
|---|---|
| Development line | Version line `1.0.x` (`VERSION` = 1.0.0-g.5). The branch is `main` |
| Next customer release | `1.0.0`, after handoff group g8, the items of section 2.7 and UI-REDESIGN (owner decision, 2026-12-15); no fixed date (owner decision, 2026-11-30; it replaces the 2026-11-27 target before 2026-12-10) |
| Latest customer release in this repository | None yet |
| Latest release overall | `1.2`, tagged only in the archived private repository. It was never shipped to customers |
| Work state | Active since 2026-12-22 (owner decision: 「另外額度有剩下的話，請也納入 NFH 作為開工範圍」, "if there is quota left, include NFH in the work"). NFH was paused from 2026-12-04. It runs after NFC in priority |

### Version rules

These rules follow the owner decisions of 2026-10-07.

- **Customer releases**: only a version shipped to customers gets a release tag and a GitHub Release. The number is set at release time. Customer version numbers are continuous.
- **Minor and patch**: raise the minor version only for a large set of features. Otherwise raise the patch version.
- **Release branch**: to ship a customer release, cut a branch named after the version line, for example `1.0.x`, from `main`. It freezes the content and takes fixes only. `main` keeps moving.
- **Internal names follow the next customer release**: `VERSION` and handoff names match the next customer release. No internal number may be larger than the next customer release. The next customer release is `1.0.0`, so the version line is `1.0.x`. The trunk is always `main`; the version line is not a branch name.
- **Development version format** (owner decision, 2026-10-18): `X.Y.Z` is the next customer release. While it is in development, `VERSION` holds `X.Y.Z-g.N`, for example `1.0.0-g.4`. A customer release removes only the suffix. The next commit after the release starts the next version at `-g.1`. `scripts/verify.ps1` checks the format.
- **Handoff groups and internal tags**: work is grouped in handoff order. When a whole group has merged into the trunk, the GitHub App creates one annotated internal tag `vX.Y.Z-g.N`, for example `v1.0.0-g.4`, and the tag message names the group. The next commit raises `N` by 1 in `VERSION`. Internal tags get no Release. The older format `dev/<line>/g<n>-<name>` is retired. The existing `dev/` tag stays.
- **Skipped versions**: a customer who skips versions must still be able to update. Settings and user data migrate from every customer release directly. The release notes list the accumulated changes.

## 1. Fix line

- A hotfix branch starts from the latest customer release tag.
- The fix ships as a patch release and then merges back into the release branch or `main`.
- This repository has no customer release yet. The fix line starts with `1.0.0`. Until then, ask the owner before you start a hotfix.

Open hotfixes: none.

## 2. Product features

Status of the handoff groups before `1.0.0`. The group order is fixed; a group cannot skip the exit of the one before it. Slice order inside a group may change with a recorded reason. Group exits are owner decisions. The gates and slice specs are in `docs/reference/refactor-contract.md`.

Groups g1 to g7 were named 1.3.0 to 1.3.5 before 2026-10-07. Older commits, PRs and review documents use the old names.

| Group | Old name | Theme | Output policy | Status | Internal tag |
|---|---|---|---|---|---|
| g1 | 1.3.0 | Trusted gates and numeric contracts | Zero difference after the signed R13.002 correction | Done | None. Its commits are only in the archived private repository |
| g2 | 1.3.1 | Notch single-result pipeline | Zero difference | Done. The owner closed it with A1/A2 on 2026-10-04; B1/B2 are accepted exceptions | None, for the same reason |
| g3 | 1.3.2 | Matching and domain state | Zero difference | Done. The owner closed it with the delivered scope on 2026-10-06 | `dev/1.0.x/g3-matching-domain` (the retired format, kept) at the closing merge of [#39](https://github.com/Dennis40816/nvt-freeform-helper/pull/39) |
| g4 | 1.3.3, first part | Core integration (line 3) and the state batch-0 fixes | Zero data difference; the look PR changes appearance with owner approval | Done: the owner passed the exit on 2026-11-30 | `v1.0.0-g.4`, at `88cc089f` |
| g5 | 1.3.3, second part | Settings and presentation | Zero data difference. The normal-theme maximum opacity stays 0.88 | In progress. R13.303 is merged. R13.305 and the group exit remain open | `v1.0.0-g.5` |
| g6 | 1.3.4 | Workspace ViewModel split | Zero difference | In progress. R13.401 and R13.406 are done. R13.402 to R13.405 have merged slices and open acceptance work below. The group exit waits for g5 | `v1.0.0-g.6` |
| g7 | 1.3.5 | UI structure and token cleanup | Zero data difference | Items done: R13.501 to R13.507. The group exit waits for the g6 exit | `v1.0.0-g.7` |
| g8 | - | State refactor ST1 to ST5 | Zero difference | In progress. ST2, ST4 and ST5 are done. ST1 and ST3 have merged slices. The group exit waits for g7 and the g8 gates | `v1.0.0-g.8` |

A B-level change with no screen difference may merge before the exit of the group in front of it (owner decision, 2026-11-30).

`1.0.0` ships after g8, the items of section 2.7 and UI-REDESIGN (owner decision, 2026-12-15). g5 to g8 are all part of `1.0.0` (owner decisions, 2026-11-27 16:3x and 16:54). The code size and layering items of section 2.7 are also part of `1.0.0`, and the release has no fixed date (owner decision, 2026-11-30). g8 no longer waits for the NVT Core 1.0.0 release (owner decision, 2026-11-27 16:54).

Order rules:

- NFH, Core and LDRA are all main lines (owner decision, 2026-10-27). The limit that NFH product work was urgent fixes only has ended.
- Do one `R13.*` slice at a time.
- Zero-difference rule: `V21_before == V21_after` and `V22_before == V22_after`. Work that must change Firmware C bytes leaves the refactor plan as a separate behavior item.

### 2.0 Abstraction first

Owner, 2026-12-01: 「這種 taste 才是真正可以降低 code size 的方案 但你之前都沒有想，怎麼做才能讓你有種 sense 持續在開發中優化」 ("This kind of taste is what really reduces code size, but you did not think of it before. How can you get this sense and keep optimizing while you develop?"). The owner made it priority 1.

One concept has one implementation. Every pull request, feature work included, merges the copies it touches and states the copies it adds and removes. Each merged concept gets a guard that stops the copy from coming back. The inventory was read on `main` at `78997ac2`; the line numbers are estimates, and the list is not proven complete.

- [x] **AB1 One handler for opening Settings at a section, 6 copies to 1** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `c7812ec`) · PR: [#785](https://github.com/Dennis40816/nvt-freeform-helper/pull/785)
- [x] **AB2 One file name rule for layer image export, 2 to 1; spaces become `_` and a single layer is not named twice (owner approved the file name change on 2026-12-01)** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `dec86cd`) · PR: [#786](https://github.com/Dennis40816/nvt-freeform-helper/pull/786)
- [x] **AB3 One index range text, 3 to 1; takes over the formatter part of LY2** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `37f5874`) · PR: [#798](https://github.com/Dennis40816/nvt-freeform-helper/pull/798)
- [x] **AB4 One Freeform assignment button group, 2 to 1; changes the screen** · Target: 1.0.0 · Status: Done: merged on 2026-12-03 (merge commit `1b3255d`) · PR: [#837](https://github.com/Dennis40816/nvt-freeform-helper/pull/837)
  - The owner chose one row of four buttons with equal width on 2026-12-02.
- [x] **AB5 One parser for the To Full diagnostic rows, 2 to 1** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `73f530f`) · PR: [#800](https://github.com/Dennis40816/nvt-freeform-helper/pull/800)
- [x] **AB6 One description text for the Notch model and its switches, 2 to 1; after R13.302** · Target: 1.0.0 · Status: Done: merged on 2026-12-02 (merge commit `e27ae54`) · PR: [#819](https://github.com/Dennis40816/nvt-freeform-helper/pull/819)
- [x] **AB7 One match detail text of the inspector and Pad Info, 2 to 1; this is CS4 in section 2.7** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `73f530f`) · PR: [#800](https://github.com/Dennis40816/nvt-freeform-helper/pull/800)
- [x] **AB8 One CSV text cell encoder, 3 to 1** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `9e3bbc5`) · PR: [#784](https://github.com/Dennis40816/nvt-freeform-helper/pull/784)
- [x] **AB9 One inspector row template with a marker, 2 to 1** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `ee0dfe9`) · PR: [#793](https://github.com/Dennis40816/nvt-freeform-helper/pull/793)
- [x] **AB10 One bucketed spatial index for CAD bounds, 2 to 1; the largest and highest risk item** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `45ca3ed`) · PR: [#791](https://github.com/Dennis40816/nvt-freeform-helper/pull/791)
- [x] **AB11 One shared style set for the two layer image export layouts** · Target: 1.0.0 · Status: Done: merged on 2026-12-02 (merge commit `66f6505a`) · PR: [#821](https://github.com/Dennis40816/nvt-freeform-helper/pull/821)
- [x] **AB12 One drawing loop for the Notch overlay polygons, 3 to 1** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `fe4edc0`) · PR: [#797](https://github.com/Dennis40816/nvt-freeform-helper/pull/797)
- [x] **AB13 One conversion from a polygon to screen geometry, 2 to 1** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `fe4edc0`) · PR: [#797](https://github.com/Dennis40816/nvt-freeform-helper/pull/797)
- [ ] **AB14 One definition for settings that the side panel or toolbar and the Settings window each declare** · Target: 1.0.0 · Status: In progress · PR: [#832](https://github.com/Dennis40816/nvt-freeform-helper/pull/832), [#836](https://github.com/Dennis40816/nvt-freeform-helper/pull/836)
  - The preview auto-play interval shares one field definition after #832.
  - The highlight width adjustment shares one field definition after #836.
  - The remaining settings definitions still need an inventory before this item can close.
- [x] **AB15 One color scale rule for the simulation canvas and its legend, 2 to 1** · Target: 1.0.0 · Status: Done: merged on 2026-12-03 (merge commit `f1dde241`) · PR: [#833](https://github.com/Dennis40816/nvt-freeform-helper/pull/833), [#865](https://github.com/Dennis40816/nvt-freeform-helper/pull/865)
  - The canvas and legend share the scale range type and construction code.
  - #865 replaces the fixed legend bands with samples from the canvas color builder.
  - Both use `SimulationRegularFillBrushBuilder` for color mapping.

### 2.1 Waiting for the owner

The owner closed these parents on 2026-10-07 because their work is delivered: R13.101, R13.102 and R13.103 (parent spec [#27](https://github.com/Dennis40816/nvt-freeform-helper/issues/27)), S15.005 with S15.005a, and S15.009 with S15.009d. V21 firmware output remains supported. [#747](https://github.com/Dennis40816/nvt-freeform-helper/pull/747) removes `LegacyRegularAnchor`, its generator path and `LenScale`.

- [ ] **R13.104 Converge the Notch display and EMS safety predicate and text** · Target: g2 · Status: In progress: the owner decided the scope on 2026-12-15 · PR: -
  - R13.104a-1 to a-14 are done.
  - Owner, 2026-12-15: the remaining scope is one source for the `255` cap now spread over Step 3 XAML, settings sync, generator, exporter and formatter. The item closes when that is done. The separate Simulation, replay and Dev texts are not part of it.
- [ ] **P-MASK Behavior for a missing saved mask path and for importing a mask while enabled** · Target: 1.0.0 · Status: Not started: the owner decided on 2026-12-15 · PR: [#22](https://github.com/Dennis40816/nvt-freeform-helper/pull/22) (merged, characterization tests only)
  - Owner, 2026-12-15: fix both as defects. (a) A saved mask file that is missing and not embedded: warn the user on load. Today the mask stays enabled with 0 active regular rows and the simulation uses the full grid. (b) Importing a new mask while one is enabled: apply it at once and update the CAD output diff index.
  - Before the work starts, post before and after images (light and dark) for the owner. The tests of #22 change to the new behavior (tier A).
- [ ] **P-V21 Remove V21 firmware output** · Target: after g7 · Status: Waiting for owner (scope) · PR: -
  - V21 firmware removal still waits for an owner decision. The legacy computation removal in [#747](https://github.com/Dennis40816/nvt-freeform-helper/pull/747) converts old project mode `0` to `CadAllocation` with a load notice. Planning notes: `docs/reviews/v21-*-2026-10.md`.
- [x] **NOTCH-EXPORT-RANGE The Notch C export wrote wrong firmware data for out-of-range input** · Target: - · Status: Done: merged on 2026-11-05 (merge commit `a9e9689`) · PR: [#265](https://github.com/Dennis40816/nvt-freeform-helper/pull/265)
  - Found by the cloud edge-case run (2026-11-05). A diff index of -1 became 65535 (`NHC_DIFF_NONE`), a V21 row with fewer than nine values became a node on diff 0, and 256 or more ICs, more than 65535 nodes in one IC and V22 flags outside a byte were truncated. A line break or trailing backslash in a row comment turned comment text into source (MISRA C:2012 rules 3.1 and 3.2).
  - The export now refuses these inputs before it builds any C text (`NotchExportRangeCheck`) and sanitizes row comments. Output for valid tables is unchanged. MISRA F4 (signed shift in generated code) waits for an owner decision.
- [x] **P-IDXMAP-CLEAR What Clear in the Index mapping report should remove** · Target: - · Status: Done: merged on 2026-11-30 (merge commit `bf9308d`) · PR: [#757](https://github.com/Dennis40816/nvt-freeform-helper/pull/757)
  - Clear removed the Regular mapping only, so a repaired FW diff value stayed. Clear now also removes the pad's FW diff override. Found by the repair effect tests (2026-11-08). The owner chose this on 2026-11-27.
- [x] **P-IDXMAP-STALE When an open decision updates after a repair** · Target: - · Status: Done: merged on 2026-11-30 (merge commit `bf9308d`) · PR: [#757](https://github.com/Dennis40816/nvt-freeform-helper/pull/757)
  - An open report showed the old result until the user analyzed again. The report now updates itself after a repair. Found by the repair effect tests (2026-11-08). The owner chose this on 2026-11-27.
- [x] **P-LOAD-NONE Manual None freeform tag after a project load with replay** · Target: - · Status: Done: merged on 2026-11-08 (merge commit `b26d948`) · PR: [#404](https://github.com/Dennis40816/nvt-freeform-helper/pull/404)
  - A pad that the user set to None was detected as XY again after Save and Load when replay was on. The pad now stays None. Found by the project round trip tests (2026-11-08).
- [x] **P-LOAD-MISSING-DXF Loading a project whose un-embedded DXF is missing** · Target: - · Status: Done: merged on 2026-11-08 (merge commit `7e7b00c`) · PR: [#403](https://github.com/Dennis40816/nvt-freeform-helper/pull/403)
  - The load showed no warning, and saving again cleared the saved DXF edits. The load now warns, and saving keeps the edits. Found by the project round trip tests (2026-11-08).
- [x] **P-LAYERIMG-CANCEL Cancel in the DXF layer image export gives no message** · Target: - · Status: Done: merged on 2026-11-29 (merge commit `245829f`) · PR: [#756](https://github.com/Dennis40816/nvt-freeform-helper/pull/756)
  - Cancel closed the window, wrote no file and kept the old status text. The status bar now says `Layer image export cancelled.` Found by the window tests (2026-11-08).
- [x] **P-PREVIEW-WRAP Notch preview previous and next stage wrap around** · Target: - · Status: Done: no change. The owner decided on 2026-11-18 to keep the wrap · PR: -
  - Today Previous on stage 1 goes to stage 3 and Next on stage 3 goes to stage 1. The tests lock this. Suggested: keep the wrap, because three stages are few and the buttons stay always usable. Stopping at the ends would disable a button. Changing it changes visible behaviour (tier A).
- [ ] **P-PREVIEW-TICK A queued auto-play tick can still advance the Notch preview after a restart** · Target: after 1.0.0 · Status: Not started · PR: -
  - The work that auto-play queues on the UI thread checks only that auto-play is on and the preview is visible. It does not check that its own loop is still the current one. So a stop and restart can be followed by one extra step from the old loop. Found in the review of the R13.404 plan (2026-11-30), from reading the code. It was not reproduced.
- [x] **P-RESET-SIZING Reset sizing does not give back equal cells** · Target: - · Status: Done: merged on 2026-11-29 (merge commit `245829f`) · PR: [#756](https://github.com/Dennis40816/nvt-freeform-helper/pull/756)
  - Reset on a RowLocal width or a ColumnLocal height did not make the freed cells equal. The cells that are no longer fixed now share the remaining space equally. Found by the tests that came before the refactor of `ManualSizingService.ResetSizing` (2026-11-08).
- [ ] **P-LOAD-STEP3-PREVIEW Step 3 shows no preview after a project load** · Target: - · Status: Blocked: not reproduced. A regression test is in place. Reopen when it appears again · PR: [#756](https://github.com/Dennis40816/nvt-freeform-helper/pull/756) (test only)
  - Reported from the Runtime query contract tests (2026-11-08): after Load Project, Step 3 said `Notch 2.2 preview: selected CAD has no effective To Full result.` although Step 1 and Step 2 had results. On 2026-11-29 a To Full pad showed the same Step 3 preview before and after Save and Load, with and without Step 2 replay.
- [ ] **P-RESET-ZERO-SIZE A zero size saved by an old reset is rescaled later** · Target: after 1.0.0 · Status: Not started · PR: -
  - A project saved after a grid-wide reset in an older version can hold a zero size. A later size entry on a neighbour is then rescaled by the grid builder. Another reset of that column removes the zero. This predates #756.
- [ ] **P-RESET-ROW-FIXED A row-scope width entry treats grid-wide fixed columns as free** · Target: after 1.0.0 · Status: Not started · PR: -
  - Entering a width in the row scope still treats grid-wide fixed columns as free in that row. This predates #756. Changing it changes visible behaviour (tier A).
- [ ] **P-GRID-TILING Tell the user when manual sizes leave gaps or overlaps in the grid** · Target: after 1.0.0 · Status: Not started · PR: -
  - [#748](https://github.com/Dennis40816/nvt-freeform-helper/pull/748) fixed a related problem: matching missed overlapped cells on grids with local sizes. A notice would change visible behaviour (tier A).

### 2.2 g5 settings and presentation

- [x] **R13.301 Settings draft snapshot with per-field Apply, Discard and round-trip tests. Save only dirty fields** · Target: g5 · Status: Done · PR: [#801](https://github.com/Dennis40816/nvt-freeform-helper/pull/801), [#825](https://github.com/Dennis40816/nvt-freeform-helper/pull/825), [#827](https://github.com/Dennis40816/nvt-freeform-helper/pull/827)
  - The settings draft work merged in #801 on 2026-12-02.
  - #825 waits for each grid rebuild in the draft test.
  - #827 records the failure detail of that test in CI.
- [x] **R13.302 One apply plan and side-effect owner for all settings entries; typed Step 2/4/5 invalidation** · Target: g5 · Status: Done: merged on 2026-12-02 (merge commit `279d834`) · PR: [#801](https://github.com/Dennis40816/nvt-freeform-helper/pull/801)
  - Open follow-up in `TODO.md`: a Save that changes a step 3 setting together with a grid value keeps the old notch preview until the rebuild publishes.
- [x] **R13.303 Converge the simulation color and opacity scale, brush cache and token fallback** · Target: g5 · Status: Done · PR: [#830](https://github.com/Dennis40816/nvt-freeform-helper/pull/830), [#833](https://github.com/Dennis40816/nvt-freeform-helper/pull/833)
  - #830 shares the brush cache lookup and sets the missing-resource opacity fallback to 0.9.
  - #833 shares the scale range type and construction code.
  - This does not mean the range is computed only once per overlay update.
  - The remaining canvas and legend color mapping work is AB15.
  - The owner approved the 0.9 opacity fallback on 2026-10-04. That record expected a visual change and updated snapshots.
  - For opacity, #830 changed only the missing-resource fallback, from 0.92 to 0.9. The normal theme still supplies `NotchApplySimulationAaMaxOpacity` as 0.88, so its opacity did not change.
- [x] **R13.304 Structured console dedup; one action path for both hosted modes** · Target: g5 · Status: Closed: superseded by C-CONSOLE (owner decision, 2026-10-07) · PR: -
- [ ] **R13.305 Reduce normal Settings to routine parameters and use unnumbered diagnostics** · Target: g5 · Status: In progress. The settings reduction is not merged · PR: -
  - The existing main flow already advances from Step 3 to Step 5.
  - Mapping and validation have unnumbered headings after Step 5.
  - Coordinate calibration and mapping parameters remain in normal Settings.
  - Layer-category actions remain in the Settings window.
  - Moving these entries and guarding the last enabled firmware version remain open.
  - The owner confirmed on 2026-10-03 that Step 4 mapping and Step 6 validation diagnostics move to an unnumbered diagnostics area.

### 2.3 g6 and g7

- [x] **R13.401 Root project-session shell and child ViewModel compatibility contract** · Target: g6 · Status: Done: merged on 2026-11-30 (merge commit `6ed9aaa`) · PR: [#772](https://github.com/Dennis40816/nvt-freeform-helper/pull/772)
- [ ] **R13.402 Move `DxfWorkspaceViewModel` orchestration** · Target: g6 · Status: In progress · PR: [#781](https://github.com/Dennis40816/nvt-freeform-helper/pull/781), [#802](https://github.com/Dennis40816/nvt-freeform-helper/pull/802), [#840](https://github.com/Dennis40816/nvt-freeform-helper/pull/840), [#852](https://github.com/Dennis40816/nvt-freeform-helper/pull/852), [#855](https://github.com/Dennis40816/nvt-freeform-helper/pull/855), [#860](https://github.com/Dennis40816/nvt-freeform-helper/pull/860), [#862](https://github.com/Dennis40816/nvt-freeform-helper/pull/862)
  - Overlap, layer and import orchestration are merged.
  - #840 moves the indexing progress and report flow into the child.
  - The same PR shares the visible CAD pad projection.
  - #852 moves the layer source selection record and its five properties into the child.
  - The root still implements `IDxfWorkspace` and composes the operation ports.
  - [#855](https://github.com/Dennis40816/nvt-freeform-helper/pull/855) moves the publication of a layer snapshot into the child.
  - [#860](https://github.com/Dennis40816/nvt-freeform-helper/pull/860) locks the project CAD load order, and [#862](https://github.com/Dennis40816/nvt-freeform-helper/pull/862) moves that order into the child.
  - Still open after R13.305: the mapping tuning record and its properties, the layer filter and bounds order with the source layer auto-hide, and the owner of the FW assignment settings and override lists.
  - The final operation-contract handover and g6 acceptance remain open.
- [ ] **R13.403 Move `MatchingWorkspaceViewModel` orchestration** · Target: g6 · Status: In progress · PR: [#783](https://github.com/Dennis40816/nvt-freeform-helper/pull/783), [#789](https://github.com/Dennis40816/nvt-freeform-helper/pull/789), [#820](https://github.com/Dennis40816/nvt-freeform-helper/pull/820), [#840](https://github.com/Dennis40816/nvt-freeform-helper/pull/840), [#841](https://github.com/Dennis40816/nvt-freeform-helper/pull/841), [#844](https://github.com/Dennis40816/nvt-freeform-helper/pull/844), [#859](https://github.com/Dennis40816/nvt-freeform-helper/pull/859)
  - Canvas links, commands, the matching lifecycle, Step 1 progress and Step 2 statistics are merged.
  - The child already owns `GridMatchingOwner` and its rebuild owner.
  - #840 moves MatchThreshold, Step 2 settings and the replay toggle into the child.
  - #841 moves cascade and remaining Step 1 settings, mask and sizing ownership, and clear flows.
  - #844 moves grid publication and the rebuild request and idle flow.
  - [#859](https://github.com/Dennis40816/nvt-freeform-helper/pull/859) releases the mapping report subscription when the report window closes.
  - The root still composes operation ports and implements `IMatchingWorkspace`.
  - The g6 acceptance remains open. It must verify UI actions, IPC, shortcuts and project save and load behavior. Gates G2 through G5 must pass.
- [ ] **R13.404 Move `NotchWorkspaceViewModel` orchestration** · Target: g6 · Status: In progress. All seven planned code slices are merged · PR: [#781](https://github.com/Dennis40816/nvt-freeform-helper/pull/781), [#814](https://github.com/Dennis40816/nvt-freeform-helper/pull/814), [#826](https://github.com/Dennis40816/nvt-freeform-helper/pull/826), [#834](https://github.com/Dennis40816/nvt-freeform-helper/pull/834), [#838](https://github.com/Dennis40816/nvt-freeform-helper/pull/838), [#855](https://github.com/Dennis40816/nvt-freeform-helper/pull/855), [#866](https://github.com/Dennis40816/nvt-freeform-helper/pull/866)
  - #826 moves detail opening into the child.
  - #834 moves generation into a UI service and progress into the child.
  - #838 moves export selection state and flow into the child.
  - [#855](https://github.com/Dennis40816/nvt-freeform-helper/pull/855) locks two export option callback contracts.
  - #866 fixes the To Full diagnostic row. It now lists every owner ID instead of ending with `;+N`, which the reader treated as a CAD pad.
  - Shared caches, accepted tables and algorithm settings stay with their existing owners under `docs/reviews/r13-404-plan.md`.
  - Real-input, keyboard, visual and G2 to G5 acceptance remain unverified for the complete milestone.
- [ ] **R13.405 Converge the `ProjectSessionViewModel` facade, Save/Load/IPC and cross-workspace tests** · Target: g6 · Status: In progress · PR: [#693](https://github.com/Dennis40816/nvt-freeform-helper/pull/693), [#697](https://github.com/Dennis40816/nvt-freeform-helper/pull/697), [#766](https://github.com/Dennis40816/nvt-freeform-helper/pull/766), [#840](https://github.com/Dennis40816/nvt-freeform-helper/pull/840), [#841](https://github.com/Dennis40816/nvt-freeform-helper/pull/841), [#844](https://github.com/Dennis40816/nvt-freeform-helper/pull/844), [#854](https://github.com/Dennis40816/nvt-freeform-helper/pull/854), [#855](https://github.com/Dennis40816/nvt-freeform-helper/pull/855), [#862](https://github.com/Dennis40816/nvt-freeform-helper/pull/862)
  - Session identity and commands moved into owners in #693.
  - Save and load coordination moved into owners in #697.
  - #766 adds cross-workspace coverage for query load, UI edits, Ctrl+S, deferred settings and query export.
  - #840, #841 and #844 update the DXF and matching facade delegates.
  - [#854](https://github.com/Dennis40816/nvt-freeform-helper/pull/854) keeps a loaded project saved while the background Notch prewarm runs.
  - [#855](https://github.com/Dennis40816/nvt-freeform-helper/pull/855) uses one line opacity rule on UI snapshot load, and [#862](https://github.com/Dennis40816/nvt-freeform-helper/pull/862) moves the project CAD load order into the DXF child.
  - Still open after R13.305: the app settings save state, the CAD custom values, and the read and write of the Matching settings.
  - Final root-state cleanup and the g6 compatibility acceptance remain open.
- [x] **R13.406 Remaining typed-ID chains (from R13.203) and RegularPad writer transitions (from R13.204)** · Target: g6 · Status: Done: merged on 2026-11-30 (merge commit `15dea89`) · PR: [#773](https://github.com/Dennis40816/nvt-freeform-helper/pull/773)
  - Convert one API chain at a time and keep the integer adapters. Persistence, export, CSV, CLI and IPC stay numeric.
  - First verify four single-source risks: best-match identity, duplicate (IC, diff) grouping, matched-identity lookup and anchor identity.
- [x] **R13.501 Split Controls.Core responsibilities; scoped BasedOn and template dedup** · Target: g7 · Status: Done: the style file is split and the last template pair is merged · PR: [#738](https://github.com/Dennis40816/nvt-freeform-helper/pull/738), [#771](https://github.com/Dennis40816/nvt-freeform-helper/pull/771)
  - The UI project has no `ControlTheme`, so `BasedOn` has nothing to apply to and none is added.
- [x] **R13.502 Split the DevView preview sections; keep the action-role laboratory** · Target: g7 · Status: Done · PR: [#734](https://github.com/Dennis40816/nvt-freeform-helper/pull/734)
- [x] **R13.503 Shared layout shell for Simulation and Coordinate** · Target: g7 · Status: Done: the column splitters share one style; the inventory found nothing else identical, so nothing else is extracted · PR: [#743](https://github.com/Dennis40816/nvt-freeform-helper/pull/743)
- [x] **R13.504 Converge synonym tokens and legacy aliases** · Target: g7 · Status: Done: merged on 2026-11-30 · PR: [#767](https://github.com/Dennis40816/nvt-freeform-helper/pull/767)
  - Banner first, bulk alias second.
- [x] **R13.505 Explicit NumberScrubber init contract** · Target: g7 · Status: Done: the explicit contract and its control tests are in [#728](https://github.com/Dennis40816/nvt-freeform-helper/pull/728); the Settings UI regression test is in [#766](https://github.com/Dennis40816/nvt-freeform-helper/pull/766) · PR: [#728](https://github.com/Dennis40816/nvt-freeform-helper/pull/728), [#766](https://github.com/Dennis40816/nvt-freeform-helper/pull/766)
- [x] **R13.506 Narrow testable seams for the PadCanvas selection and visible-draw engines** · Target: g7 · Status: Done · PR: [#729](https://github.com/Dennis40816/nvt-freeform-helper/pull/729)
- [x] **R13.507 One CadAreaBucketService membership for selection and coloring** · Target: g7 · Status: Done · PR: [#636](https://github.com/Dennis40816/nvt-freeform-helper/pull/636)

### 2.4 State refactor (g8)

- [x] **H2 One shell navigation selection with computed binding projections** · Target: 1.0.0 (g4 health tasks) · Status: Done · PR: [#70](https://github.com/Dennis40816/nvt-freeform-helper/pull/70) · Issue: [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64)
  - The authorized H2 slice precedes the larger state batches below; it preserves workspace build, source refresh and prewarm ordering.

These five batches are group g8 and part of `1.0.0`. The owner first scheduled them after the NVT Core 1.0.0 release and removed that condition on 2026-11-27 16:54. Each batch is one PR, and each starts with tests that pin the current behavior. The g8 exit criteria are in section 10a of `docs/reference/refactor-contract.md`.

- [ ] **ST1 Compute derived values instead of storing them in `FreeformHelperViewModel`** · Target: g8 · Status: In progress · PR: [#196](https://github.com/Dennis40816/nvt-freeform-helper/pull/196), [#831](https://github.com/Dennis40816/nvt-freeform-helper/pull/831), [#842](https://github.com/Dennis40816/nvt-freeform-helper/pull/842)
  - #196 makes `HasStep4DuplicateDiffGroups` a computed value.
  - #831 replaces the duplicate Step 4 groups and summary storage with one result.
  - Related canvas cleanup in #842 derives revisions from published snapshots and removes redundant cache-key revisions.
  - A read on 2026-12-03 covered all root partials, retained state holders and owned child view models. It found no further stored value that can be computed with the same reads, the same change notifications and less code.
  - Read candidates in files of open pull requests again after those merge: the selected Notch compensation model option, the linked Notch thresholds and the CAD pad publication.
  - The g8 acceptance remains open.
- [x] **ST2 Nesting-safe suppression guards, a view-model mode enum and a PadCanvas gesture enum** · Target: g8 · Status: Done: the suppression scopes and the `ProjectSessionMode` enum came first under [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64); the PadCanvas gesture flags and the last two `_suppress*` flags followed on 2026-11-30 · PR: [#95](https://github.com/Dennis40816/nvt-freeform-helper/pull/95), [#100](https://github.com/Dennis40816/nvt-freeform-helper/pull/100), [#54](https://github.com/Dennis40816/nvt-freeform-helper/pull/54), [#770](https://github.com/Dennis40816/nvt-freeform-helper/pull/770)
  - The owner decided that editing is blocked while a project loads.
- [ ] **ST3 Group fields that always change together into records** · Target: g8 · Status: In progress · PR: [#164](https://github.com/Dennis40816/nvt-freeform-helper/pull/164), [#165](https://github.com/Dennis40816/nvt-freeform-helper/pull/165), [#168](https://github.com/Dennis40816/nvt-freeform-helper/pull/168), [#171](https://github.com/Dennis40816/nvt-freeform-helper/pull/171), [#198](https://github.com/Dennis40816/nvt-freeform-helper/pull/198), [#199](https://github.com/Dennis40816/nvt-freeform-helper/pull/199), [#200](https://github.com/Dennis40816/nvt-freeform-helper/pull/200), [#828](https://github.com/Dennis40816/nvt-freeform-helper/pull/828)
  - Earlier slices under [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64) moved fields into state holders.
  - #828 replaces the app-general View and Import snapshots together through `AppGeneralSettingsSnapshot`.
  - Moving the existing `GridAndMatchSettings` record in #840 adds no new grouping.
  - The remaining field inventory and g8 acceptance are open.
- [x] **ST4 Extract five child view models: DxfEditState, NotchValidationPanel, PadInspector, SimulationSafetyOverview and the background operations** · Target: g8 · Status: Done: the DXF edit state (#700, R13.402), the Notch validation panel (#781), the Pad Inspector (#688, #702), the simulation safety overview (#799) and the background operations (#808) are merged · PR: [#688](https://github.com/Dennis40816/nvt-freeform-helper/pull/688), [#700](https://github.com/Dennis40816/nvt-freeform-helper/pull/700), [#702](https://github.com/Dennis40816/nvt-freeform-helper/pull/702), [#781](https://github.com/Dennis40816/nvt-freeform-helper/pull/781), [#799](https://github.com/Dennis40816/nvt-freeform-helper/pull/799), [#808](https://github.com/Dennis40816/nvt-freeform-helper/pull/808)
- [x] **ST5 Coordinate planner corners and guides, PadCanvas selection ownership, and view code-behind copies** · Target: g8 · Status: Done · PR: [#776](https://github.com/Dennis40816/nvt-freeform-helper/pull/776), [#780](https://github.com/Dennis40816/nvt-freeform-helper/pull/780)
- [ ] **P-COORD-SELECT The Coordinate table loses its selected row when a setting change alters that row** · Target: 1.0.0; it does not block g5 · Status: Not started · PR: - · Issue: [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64)
  - Reproduced on 2026-11-30 on `main` (`8ec2a007`) with a temporary headless test: with the top-left AA row selected, a change of `CopperPillarDiameter` cleared the selection. A change of `MachineWidth`, which leaves that row equal, kept it.
  - `CoordinatePresentationOwner.Rebuild` restores the selection before it raises the `ArtifactRows` change, and the table then writes null back. A corner edit through the X and Y boxes leaves the edited corner row selected, because it selects that row again after the rebuild (same test). Dragging a corner also leaves the edited corner row selected (a test from [#649](https://github.com/Dennis40816/nvt-freeform-helper/pull/649), extended in [#776](https://github.com/Dennis40816/nvt-freeform-helper/pull/776)). The fix changes screen behavior, so it needs owner approval (tier A).

### 2.5 Repository, CI and release

- [ ] **S15.002 Remove the full-suite timeouts in `FreeformHelperViewModelTests`, then make the `viewmodel` CI shard required again** · Target: - · Status: Blocked: needs a new failure trace for root cause six (headless dispatcher race) · PR: -
  - Root causes 1 to 5, 7 and 8 are fixed. The earlier analysis predates Avalonia 12.1.1 and xUnit v3.
  - On 2026-10-28 three CI test groups (`ui-snapshots`, `notch-core`, `ui-stable`) ended with test host exit 1 and zero results, the cause is unknown, and [#210](https://github.com/Dennis40816/nvt-freeform-helper/pull/210) now prints fixed host-error labels so that the next failure can be traced.
  - The commit that added the note above (`52c6622`) was pushed without its verification in the commit body and without a `lint.ps1` run before it. Lint ran afterwards on the same tree and passed (exit 0). The results are in the checks of [#211](https://github.com/Dennis40816/nvt-freeform-helper/pull/211), and the commit is not rewritten, as `docs/agents/issue-tracker.md` allows.
- [x] **R13.306-F1 Give the four main-window tests a fake CAD load spinner host** · Target: - · Status: Done: merged on 2026-11-08 (merge commit `36ff672`) · PR: [#390](https://github.com/Dennis40816/nvt-freeform-helper/pull/390)
- [ ] **PERF-E2E Follow up the end-to-end slowdown since the end of 1.3.2 (`2d6aa754`)** · Target: - · Status: Not started: no product code changes for speed before the layering refactor of section 2.7 is done; performance is still measured (PC-Commander, 2026-11-30) · PR: [#753](https://github.com/Dennis40816/nvt-freeform-helper/pull/753) · Issue: [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64)
  - Measured on 2026-11-29 against `main` at `4165f359`: one PC, Release build, headless software rendering, 8 alternating rounds, control transitions cleared on both sides. The baseline is `2d6aa754`, the commit that ended 1.3.2 on 2026-10-06. It is not a customer release. End to end is 1.15 times the baseline (1388 ms to 1598 ms). Project load takes most of it (817 ms to 990 ms). Export is not slower. Release notes will use 1.15 times and +0.17 s on load, and will name this baseline.
  - An earlier ratio of 1.41 included button color animations that the benchmark captured. #753 fixes the benchmark.
  - Grid rebuild stage of project load: +54 ms since [#716](https://github.com/Dennis40816/nvt-freeform-helper/pull/716) (Core 0.9.7 and the move to Core styles). It happens only with a window. The grid rebuild task itself is not slower. The package update and the style move are not measured apart.
  - DXF read: +21 ms without a window. A static reading points to the added completeness and number validation, which is a safety check. That cause is not measured.
  - Step 1 auto replay during project load: about +30 ms, first seen with [#711](https://github.com/Dennis40816/nvt-freeform-helper/pull/711). The Match command alone is not slower. Cause not found.
  - Background simulation workspace build: about 125 ms to 253 ms with the same candidate count. Cause not found.
  - Core button color transitions (120 ms, used since #711): measure on a machine with a GPU before any change. A change is visible, belongs to Core and needs the owner.
  - Next step if load time matters: profile project load with a window.
- [ ] **H-LEDGER Lower the code-health ledgers in small slices** · Target: - · Status: In progress · PR: [#207](https://github.com/Dennis40816/nvt-freeform-helper/pull/207), [#842](https://github.com/Dennis40816/nvt-freeform-helper/pull/842) · Issue: [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64)
  - T1, L1 and U1 merged in [#207](https://github.com/Dennis40816/nvt-freeform-helper/pull/207), [#209](https://github.com/Dennis40816/nvt-freeform-helper/pull/209) and [#212](https://github.com/Dennis40816/nvt-freeform-helper/pull/212).
  - U2a, S1a and U2b merged in [#213](https://github.com/Dennis40816/nvt-freeform-helper/pull/213), [#214](https://github.com/Dennis40816/nvt-freeform-helper/pull/214) and [#215](https://github.com/Dennis40816/nvt-freeform-helper/pull/215).
  - [#219](https://github.com/Dennis40816/nvt-freeform-helper/pull/219), [#220](https://github.com/Dennis40816/nvt-freeform-helper/pull/220) and [#224](https://github.com/Dennis40816/nvt-freeform-helper/pull/224) are merged.
  - S7 merged in [#223](https://github.com/Dennis40816/nvt-freeform-helper/pull/223).
  - F2 PR-A and PR-B merged in [#229](https://github.com/Dennis40816/nvt-freeform-helper/pull/229) and [#230](https://github.com/Dennis40816/nvt-freeform-helper/pull/230).
  - #842 merged on 2026-12-03. It groups planner corners, removes redundant canvas revisions and reuses the GCC process runner. It also lowers both debt ledgers.
  - #853 merged on 2026-12-03. It documents the public members of Domain and Infrastructure, which no longer suppress CS1591, and lowers `baseline.json`.
  - The `FreeformHelperViewModelTests` split moves 91 tests into 16 serial topic classes that share `FreeformHelperViewModelTestBase`. The type is down from 19 to 8 partial files, so its entry leaves `baseline.json`. The same pull request removes three `WorkspaceHeader` properties that nothing read. Target `1.0.0`, issue #64.
  - Open ledger items, target `1.0.0`, issue #64. Ready to do: the forwarding-only `Compensation.Diagnostics` partial of `FreeformHelperViewModel`, and the repeated inline editor visibility check of the Simulation workspace view. Waiting for R13.305: the workflow data snapshot revision. Waiting for NVT Core test support: the headless builder setup, the shared temporary directory helper and the `RS0030` seam. Kept: the two `_sourceRevision` copies, because their owners synchronize at different moments.
  - Commit-body exceptions on the U1 branch ([#212](https://github.com/Dennis40816/nvt-freeform-helper/pull/212)). Three commits were pushed before their verification was complete, so that the work is not lost. None is rewritten or force-pushed, as `docs/agents/issue-tracker.md` allows. The complete verification is in the body of commit `cab51eed49ac1f0bfe2646372357dda0b6434a57` and in the pull request description.
    - `7040979528523e71ea843cbd0a6641fa3b78b016`: the code change only. Its body says it was not built, linted or tested, and the ledger was not lowered.
    - `1773343662e3f9934c4d88bcae473138be32f183`: removes one unused using. Its body says only the UI build ran. Lint, tests, LowerBaseline and Verify were still to do.
    - `41123340d10c670d673df0cecfbf6c4a4c481d5d`: lowers the ledger and adds this note. Its body says Verify had not run yet. Its body also says the note is under the H-LEDGER row, but the note sat under the H2 row by mistake. Commit `1f4904de6868f3807cc424a4e7ef87b01a8bcfb0` moves it here.
  - Commit-body exceptions on the U2a branch ([#213](https://github.com/Dennis40816/nvt-freeform-helper/pull/213)). Six commits were pushed before their verification was complete. None is rewritten or force-pushed, as `docs/agents/issue-tracker.md` allows. The first complete verification is in the body of commit `8911ee9d0c3e16464281d14e66cd9aed20256b68`. After #212 merged, the complete verification on the merged branch is in the body of `39f394b6b6ed9c45ec34884a754d35a52dc9adcb` and in the pull request description.
    - `fa14b230bf12ae60e744b91b553d8ce13b0991d7`: the code change only. Its body says it was not built, linted or tested, and the ledger was not lowered. Three statements in it are wrong or without source: the two removed comments did not describe only the removed fields (one also described the kept field `_gridBuilder`), `_padOverrideService` is a field and not a constructor parameter, and the reason it gives about power for pushing early has no source.
    - `a4f2ae69da40b8f54b2a6ec1499b06c559be6560`: removes one unused using. Its body says lint, targeted tests, the Architecture tests, LowerBaseline and Verify follow. Lint had not run before the commit.
    - `fa25d4ff2d17b20e799d5fbe9742c5335097191f`: moves eight Architecture keys. Its body says the broader targeted tests, LowerBaseline and Verify follow, and does not state a lint run.
    - `544fc69c26a8e9bf86217a7f949fc6fd056a06fe`: merges `main` after #212 into the branch. Its body says no verification ran on it and that the ledger files take the version of `main`, so the ledger is not lowered for U2a in this commit. Its body also says "The next commit runs LowerBaseline again and lowers it". That is wrong: the next commit is `9cdf96e`, and `39f394b` lowers the ledger.
    - `9cdf96e9f48ccf5931ed8129d3a0bd1e2062b7c7`: this ROADMAP list and three small leftovers (two blank lines, one comment). Its body says build, lint, tests, LowerBaseline and Verify run on the next commits. The verification is in the body of `39f394b6b6ed9c45ec34884a754d35a52dc9adcb`.
    - `504e8af860bb67907d594e638fba031549bf92f6`: adds the two later commits to this list, `ROADMAP.md` only. Its body does not record a pre-commit lint run, which `CONTRIBUTING.md` requires also for a documentation commit. Its body also says "after the rebase", but `544fc69` merged `main` and nothing was rebased. The body of `96374f39d9ac3870a5218ce30ad6eb80e8e1d8a1` says the body of `504e8af` "states no lint run". That overstates it: the body does not record one. The lint run is on the tree of `96374f39`, and its body records the result.
  - Done in [#224](https://github.com/Dennis40816/nvt-freeform-helper/pull/224): the follow-up from [#219](https://github.com/Dennis40816/nvt-freeform-helper/pull/219) to remove the unused `padOverrideService` parameter of `ProjectPersistenceUseCase` together with the class-level `SuppressMessage(CA1822)`.
  - Follow-up from the review of [#224](https://github.com/Dennis40816/nvt-freeform-helper/pull/224) (P3): `JsonProjectStore.Load(path)` is static, but `SaveAsync(path, file, cancellationToken)` is an instance method. Unify them into one Load/Save pair of the same kind, with the call sites of `ProjectPersistenceUseCase` and the tests.
  - F2 from the feature inventory of 2026-10-31: delete the commands and members that have no UI binding and no production caller. Tests that used them move to the production entry, with the same assertions. Three changes, one at a time: PR-A ([#229](https://github.com/Dennis40816/nvt-freeform-helper/pull/229), merged, left panel and inspector: quick-locate, manual range from selection, select-all layers, issue previous/next, coordinate planner copy, inspector trace flags, the unused Dxf change list entry commands and the Step 3 preview commands), PR-B ([#230](https://github.com/Dennis40816/nvt-freeform-helper/pull/230), merged, export window: `SelectAllCommand`, `SelectNoneCommand`, `ApplyColumnFilterCommand` with `NotchExportSelectionQuickFilterService`, `ToggleSelectedRowDetailCommand` and the unread text properties), then U15 (`RebuildGridCommand`, the tests wait with `WaitForGridRebuildIdleAsync`). After PR-A, `PadInspectorDisplay.CompensationText` had no production reader. `FreeformHelperViewModel.PadInspectorSummary.cs` built it, and only `PadInspectorDisplayBehaviorTests` read it. [#241](https://github.com/Dennis40816/nvt-freeform-helper/pull/241) removes it; the test now reads `PadInspectorCompensationLines`.
  - Commit-body exceptions on the PR-B branch ([#230](https://github.com/Dennis40816/nvt-freeform-helper/pull/230)). No commit is rewritten or force-pushed, as `docs/agents/issue-tracker.md` allows. `bd4ad738055fe7b7442c1758fc3a4dd9b21084cc` was pushed as work in progress, while the heavy-work queue was paused for the weekly quota, before any check ran. Its body says so and reports only `git diff --check`. Its body also says three strings were removed from `UiLayoutGuardTests`. The commit removes four: `KeyValueDisplayText`, `CommentPreviewText`, `SelectedRowSummaryText` and `SelectedRowAnalysisText`. `148a52fc7bf3b902a02c21d768681c9bcf71bda2` changes one line of this file. Lint did not run before it, because a compile outside the heavy-work queue is not allowed. `CONTRIBUTING.md` asks for lint before every commit, so this is an exception, not a waiver. The checks of the branch (build, lint, 379 tests, `LowerBaseline` twice, `Verify`) ran in queue line 220 on the tree of `e9a57e9c400db578d40c93866f981d2b00d7f334`. The lint of the head that holds this note ran in a later queue line before the commit that added it. The same list is in the pull request description.
  - Commit-body exceptions on the U2b branch ([#215](https://github.com/Dennis40816/nvt-freeform-helper/pull/215)). Two commits were pushed before `LowerBaseline` and `Verify` ran on them. None is rewritten or force-pushed, as `docs/agents/issue-tracker.md` allows. The complete verification is in the body of commit `9368dfb897ff83c3d64e1da27c497419ca618bef` and in the pull request description.
    - `7dcf26bae66746413cfbf0904552c92fe692f9a4`: the code change. Its body says the ledger is not lowered and that `LowerBaseline` and `Verify` follow "in the next commit". That is wrong: they ran after the next commit, and the results are in `9368dfb`. Its body also says the two removed methods are wrappers "that nothing calls". That means no production caller. The tests of the base called both through reflection.
    - `ace0b9f32c1e70238a018323c3a799b9ab742d6b`: the test fix. Its body says the ledger is not lowered and that `LowerBaseline` and `Verify` follow. Its body also says `HasActiveNotchStageOverlay` stays covered by `NotchPreview_KeepsFreeformHatch_WhenStageOverlayVisible` "through `ShouldDrawFreeformHatch`". That call path does not exist: `ShouldDrawFreeformHatch` (`PadCanvas.Rendering.Regular.cs:67`) checks only `HighlightFreeform` and `pad.Freeform`. The real coverage is `NotchPreview_SuppressesFreeformAccentBorder_WhenStageOverlayVisible` (`PadCanvasCacheInvalidationTests.cs:322`), which reaches it through `ShouldSuppressFreeformAccentBorderForNotchPreview`.
  - Commit-body exceptions on the S1a branch ([#214](https://github.com/Dennis40816/nvt-freeform-helper/pull/214)). Four commits were pushed before their verification was complete. None is rewritten or force-pushed, as `docs/agents/issue-tracker.md` allows. The branch no longer removes the field `_ipcLoopTask` of `CadLoadSpinnerWindow`: that removal changed behavior (the log gains an "Unobserved task exception." line when the pipe cannot be created), so it was reverted. The silent IPC failure is a follow-up in `TODO.md`. The complete verification is in the body of the last ledger commit of the branch and in the pull request description.
    - `ddd91c98364f0dcd5a628325f6b87f20a9421100`: the code change only. Its body says it was not built, linted or tested, and the ledger was not lowered. It also says "ProjectPersistenceUseCase has the same unread parameter". That was wrong: the parameter was read (`ProjectPersistenceUseCase.cs:24` at `832b190`) and only the field `_padOverrideService` was unread. [#219](https://github.com/Dennis40816/nvt-freeform-helper/pull/219) later removed the field and left the parameter unused.
    - `517e3453b924026723435bb2488e86f38f7fe228`: moves the DLL search path attribute to the assembly. Its body says only the UI build ran. It does not record a lint run. The Architecture tests, LowerBaseline and Verify were still to do.
    - `b28d6143e9b87b4ae50cdc8a7a327cf2ab6b672b`: moves one Architecture key. Its body says the remaining targeted tests, LowerBaseline and Verify were still to do.
    - `2b1d83fccbfbd232bb7afa9ea0ed51f3e41d6990`: merges `main` into the branch. Its body says no build, lint or test ran on it, and that both ledger files take the version of `main`, so the ledger is not lowered for S1a in this commit.
    - `c61f087e6f2edda036d7fa4c6869eedb805dc720`: reverts the removal of `_ipcLoopTask` and regenerates the ledger. Its body says one entry of the `FreeformHelperView` size ceilings was removed. That is wrong: the entry stays and two ceilings of it go down, `viewTypeLines` 3543 to 3542 and `stateMembers` 48 to 47. The ledger numbers in that body are correct.
    - Later, `main` took [#113](https://github.com/Dennis40816/nvt-freeform-helper/pull/113), which removed the field `_consoleFocusWithinSubscription` with the in-app console. The branch merged that `main` and no longer removes this field. Its numbers in the bodies above are superseded by the last ledger commit of the branch.
  - Commit-body exception on the S7 branch ([#223](https://github.com/Dennis40816/nvt-freeform-helper/pull/223)). Commit `c90210c4444470d8aef909acef9a272aaf7993ba` renames 81 private fields. Its body says that in `baseline.json` and `test-debt.json` each of the 35 files has no entry except the IDE1006 finding of the field, so no ledger entry hashes a statement that uses a renamed field. That is wrong for the `entities` section of `baseline.json`. It has four member entities in three of the files, and three of them hash a statement that uses a renamed field: `DxfLayerImageExportService.ExportLayerImage`, `MatchingBoundedContextContractTests.SameInput_AuditSettingsAndOverridesLeaveOverlapAndHitTestingUnchanged` and `PadInfoViewModelTests.CreateSingleCadPadViewModel`. The ledger is still correct. `Match-Entities` in `eng/core-health/repo-health.ps1` matches entities by location and symbol before it tries the hash, and `LowerBaseline` keeps the stored `contentHash`, so the `entities` section does not change. The commit is not rewritten or force-pushed, as `docs/agents/issue-tracker.md` allows.
  - Commit-body exceptions on the spinner branch ([#220](https://github.com/Dennis40816/nvt-freeform-helper/pull/220)). Three commits were pushed before their verification was complete or without a required record. None is rewritten or force-pushed, as `docs/agents/issue-tracker.md` allows. A missing record does not mean that the command was not run. The verification of head `be9099e831de6e5947e65683de2b9e6b9e8decd9` (tree `3abd25e6dc561d5461676e1fe0c63aef659e7187`) is in the description of #220 and in one comment on [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).
    - `da7cf44be930b6d8b5fa0dddfef93a898fd96be1`: the code change and the ledger. Its body records LowerBaseline and the full test run, but no lint run and no Verify run on this commit. It says Verify and lint run on this commit next. The recorded runs are on the merged head.
    - `09dc9e543658ccbc0a4ca7fca957bac3a1cd57e9`: merges `main` after [#218](https://github.com/Dennis40816/nvt-freeform-helper/pull/218). Its body lists only the conflict. It has no reason, no result, no verification and no separate `Refs #64` line. The conflict is in `eng/code-health/projects.props`: both CA1031 (this branch) and CA2000 (#218) leave the UI list.
    - `be9099e831de6e5947e65683de2b9e6b9e8decd9`: removes the stale `WarningsNotAsErrors:CA1031` entry of `eng/code-health/baseline.json`. Its body gives the reason and the result. It says LowerBaseline removed the entry, but it records no exit status for it and no lint or Verify run. The runs on this tree are in the description of #220.
  - Slices merged from 2026-11-04 to 2026-11-06 (issue [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64)). No slice raises or adds a ledger entry. Slices that touch `eng/code-health/baseline.json` only remove entries.
    - Test side: [#250](https://github.com/Dennis40816/nvt-freeform-helper/pull/250) (headless pump helper), [#251](https://github.com/Dennis40816/nvt-freeform-helper/pull/251), [#254](https://github.com/Dennis40816/nvt-freeform-helper/pull/254) and [#259](https://github.com/Dennis40816/nvt-freeform-helper/pull/259) (`TestFiles`), [#264](https://github.com/Dennis40816/nvt-freeform-helper/pull/264) (`TestEnvironment`), [#257](https://github.com/Dennis40816/nvt-freeform-helper/pull/257), [#258](https://github.com/Dennis40816/nvt-freeform-helper/pull/258), [#261](https://github.com/Dennis40816/nvt-freeform-helper/pull/261), [#275](https://github.com/Dennis40816/nvt-freeform-helper/pull/275), [#279](https://github.com/Dennis40816/nvt-freeform-helper/pull/279) and [#280](https://github.com/Dennis40816/nvt-freeform-helper/pull/280) (`UnsafeAccessor` instead of `BindingFlags.NonPublic`), [#253](https://github.com/Dennis40816/nvt-freeform-helper/pull/253) and [#276](https://github.com/Dennis40816/nvt-freeform-helper/pull/276) (private static field names), [#271](https://github.com/Dennis40816/nvt-freeform-helper/pull/271) (cloud tests for I/O failures, settings bounds and culture), [#284](https://github.com/Dennis40816/nvt-freeform-helper/pull/284) (en-US culture for the pad info construction tests), [#300](https://github.com/Dennis40816/nvt-freeform-helper/pull/300) (24 foreign-task waits go through `WaitAsync`), [#308](https://github.com/Dennis40816/nvt-freeform-helper/pull/308) (five `PadCanvas` nested types made `internal`, so their tests reach them through `UnsafeAccessor`), [#327](https://github.com/Dennis40816/nvt-freeform-helper/pull/327) (the private fixed clock of the atomic save tests replaced by `ManualTimeProvider`) and [#330](https://github.com/Dennis40816/nvt-freeform-helper/pull/330) (three cache lease waits go through `WaitAsync`).
    - Source side: [#252](https://github.com/Dennis40816/nvt-freeform-helper/pull/252) (`CA1822` suppressions on six services), [#273](https://github.com/Dennis40816/nvt-freeform-helper/pull/273) (14 long async and settings-order methods split into helpers of 80 lines or less), [#281](https://github.com/Dennis40816/nvt-freeform-helper/pull/281) (`Dispatcher.UIThread` uses in `src` went from 18 to 1; only the registration in `Program.cs` stays), [#282](https://github.com/Dennis40816/nvt-freeform-helper/pull/282) (`QueryHelp`, `QueryCadNotch`, `BuildDxfEditChangeEntries` and `BuildCadPadInspectorSnapshot` split behind pin tests), [#283](https://github.com/Dennis40816/nvt-freeform-helper/pull/283) (PadCanvas and NotchV22 timing through `TimeProvider.System`) and [#289](https://github.com/Dennis40816/nvt-freeform-helper/pull/289) (the two pad info constructors split behind display records, no mutable member added, `stateMembers` stays at 30), [#295](https://github.com/Dennis40816/nvt-freeform-helper/pull/295) (`ApplyLoadedProjectStateAsync` split into three helpers behind 8 characterization tests; the method went from 121 to 38 lines) and [#296](https://github.com/Dennis40816/nvt-freeform-helper/pull/296) (the 42 `Result` and 3 `Wait` occurrences of `blockingWait` (25 baseline rows) are gone. With the two `VSTHRD002` rows, the baseline went from 243 to 216 findings (27 rows): test waits use `TaskBlock.UntilComplete`, and the snapshot property `Result` is now `SimulationResult`), [#315](https://github.com/Dennis40816/nvt-freeform-helper/pull/315) (`GridRebuildUseCase.WaitForIdleAsync` and the notch batch join go through `WaitAsync`) and [#321](https://github.com/Dennis40816/nvt-freeform-helper/pull/321) (`ManualSizingService`, `ManualSizingUseCase` and `PadEditUseCase` are static classes, so the class-level `SuppressMessage(CA1822)` is gone).
  - Done from this batch. `LoadProjectFromPathCoreAsync` and `ApplyLoadedProjectStateAsync` were left out of [#273](https://github.com/Dennis40816/nvt-freeform-helper/pull/273), because [#267](https://github.com/Dennis40816/nvt-freeform-helper/pull/267) and [#270](https://github.com/Dennis40816/nvt-freeform-helper/pull/270) rewrote them after the first head. [#295](https://github.com/Dennis40816/nvt-freeform-helper/pull/295) split `ApplyLoadedProjectStateAsync`. `LoadProjectFromPathCoreAsync` stays at 75 lines, below the 80-line ceiling, so it has no entry to remove.
  - [#296](https://github.com/Dennis40816/nvt-freeform-helper/pull/296) left three blocking waits in `CadLoadSpinnerProcessHost`. [#732](https://github.com/Dennis40816/nvt-freeform-helper/pull/732) removed the waits in `SendShowRequestCoreLocked` and `TrySendRequest`; [#795](https://github.com/Dennis40816/nvt-freeform-helper/pull/795) then removed the `SendRequest` wait.
  - Open rows of the baseline after [#330](https://github.com/Dennis40816/nvt-freeform-helper/pull/330) (113 rows, 115 findings), and what each one waits for. Counts are findings.
    - Waiting for a Core decision: 14 `RS0030` rows (16 findings) on `Dispatcher.UIThread` (15 in the headless test host `HeadlessSessionGuardTests`, `HeadlessSessionGuardAttribute` and `HeadlessDispatcherSetup`, 1 in `Program.BuildAvaloniaApp`). Core rule R2 allows the property only in a reviewed seam owner, and the NFH test layer list is empty. These sites read the Avalonia global slot on purpose, so `UiThread.TryGetRunningDispatcher` is not a drop-in: it returns false without a current application and it returns the registered dispatcher. The environment variable and folder rows (`AppGeneralSettingsStore`, `Program`, `StartupPerfTracker`) and the `Process.Start` rows need the same kind of seam owner.
    - Waiting for open branches: the `Task.Delay` and `Environment.TickCount64` rows in the tests. For `CadLoadSpinnerProcessHost`, [#732](https://github.com/Dennis40816/nvt-freeform-helper/pull/732) removed two `VSTHRD002` and two `blockingWait` rows. [#795](https://github.com/Dennis40816/nvt-freeform-helper/pull/795) removed the pair in `SendRequest`, and [#803](https://github.com/Dennis40816/nvt-freeform-helper/pull/803) moved `Process.Start` behind the Core process gate. Its `VSTHRD003` and `VSTHRD200` rows are gone: `GetLatestStateSyncTask()` became the property `LatestStateSyncTask`.
    - Test rows left on purpose: `UiEventRunnerTests` tests the synchronous `Run`, so its `VSTHRD103` row stays and the member cannot change without a new fingerprint. `HeadlessSessionGuardAttribute` renames (`IDE1006`, `IDE0330`) edit members that also carry `Dispatcher.UIThread` rows. The five `BindingFlags.NonPublic` uses in `NotchTableGeneratorTests` and `CadLoadSpinnerProcessHostTests` are gone ([#345](https://github.com/Dennis40816/nvt-freeform-helper/pull/345)): one test reaches the Visible state through `Show`, and the other binds the private helpers with `UnsafeAccessor`.
    - Needs a design review first: 23 `generationFields` rows (the review decides which counters are one concept and how they are incremented). The global `NoWarn` of CS1572, CS1573 and CS1591 in `Directory.Build.props` (without it `Domain` alone reports 42 missing XML comments, and each of the 4 source projects and the test project has its own row).
- [x] **SPINNER-SHOW-BLOCK The UI thread can wait up to `ConnectTimeoutMs` in `CadLoadSpinnerProcessHost.Show`** · Target: - · Status: Done · PR: [#732](https://github.com/Dennis40816/nvt-freeform-helper/pull/732)
  - `Show` and `Hide` now queue requests for one background chain in call order. `Dispose` queues shutdown behind a running send. `Show` no longer waits for the send; requests are sent later, in call order, and send failures are logged by the background sync.
  - Four ordering tests were added; all 65 spinner tests passed. With a slow send, the median time for `Show` to return fell from 264 ms to 0.008 ms in the headless harness.
- [ ] **S15.005c Review infrastructure: R0–R3 authority policy, CODEOWNERS, PR and issue templates, review records** · Target: - · Status: Blocked: waits for the shared CI pilot · PR: -
  - The report-only path guard merged in [#21](https://github.com/Dennis40816/nvt-freeform-helper/pull/21) but is not wired into CI. Waiting for owner: the exception and calibration policy, and when it starts to block.
- [x] **S15.005d Owner-only settings: the `release` environment** · Target: - · Status: Done: dropped by the owner decision of 2026-12-15. NFH builds no `release` environment and no environment-gated release check · PR: -
  - Owner, 2026-12-15: 「release 我同意就可以 不需要一個rgithub elease check」 ("My agreement is enough for a release; no GitHub release check is needed").
  - A release starts only after the owner agrees in chat. The release PR or the release notes quote the owner's own words and the time. A message relayed by another session counts only when it quotes the owner's words. Without that quote the release does not start; the author and the reviewer check that the quote is there.
- [ ] **S15.005e Release and rehearsal workflows; tags** · Target: - · Status: Blocked: waits for the first successful manual release · PR: -
  - The first public release tag also starts the fix line (section 1).
  - The release step needs the owner's quoted approval (see S15.005d).
- [ ] **SHARED-CI Shared CI pilot: NFH replaces NFU** · Target: - · Status: Not started; NVT Core will contact NFH · PR: -
- [ ] **GOV-REQ Make the report-only governance checks required** · Target: - · Status: Blocked: deferred by the owner on 2026-12-15 · PR: -
- [ ] **S15.009e Issue migration: rewrite the parent-spec links and final status** · Target: - · Status: Not started: the owner decided on 2026-12-15 · PR: -
  - First step after the pause: list the issues to change and send the list to the owner before any issue is edited.
- [x] **S15.009e Archive the private FreeformHelper repository** · Target: - · Status: Done: the private repository is archived (checked on 2026-12-22) · PR: -
- [ ] **S15.009f Move the test data into `Dennis40816/nvt-private-assets` under `nfh/`, then archive `FreeformHelper-testdata`** · Target: - · Status: Not started; after C-CONSOLE and C-THEME2 · PR: -
  - A submodule links a whole repository, so decide first how `example/` reads the `nfh/` folder.
  - Update the CI deploy key `TESTDATA_DEPLOY_KEY` and the data checks in `scripts/tests/assert-example-data.ps1`.
  - Never copy the data into this repository, a PR, an issue or a log.
- [x] **DOC-TR Translate the remaining Chinese documents** · Target: - · Status: Done (the screen `HowToUseView.axaml` is tracked separately) · PR: [#30](https://github.com/Dennis40816/nvt-freeform-helper/pull/30) (first batch), [#57](https://github.com/Dennis40816/nvt-freeform-helper/pull/57)

### 2.6 UI text and redesign

- [x] **UI-NAMES Rename the algorithm and mode names** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `f983e0f8`) · PR: [#777](https://github.com/Dennis40816/nvt-freeform-helper/pull/777)
  - Owner decision, 2026-11-28: change screen text and six documents only. Project file fields, C output, firmware fields and Runtime CLI keys stay unchanged.
  - #777 adds the old-to-new name table to the six documents: five Markdown files and How To Use. It also renames terms line for line in five other Markdown files.
- [ ] **UI-TEXT1 Shorten the resident texts of the right panel, Step 4 first** · Target: - · Status: In progress · PR: [#724](https://github.com/Dennis40816/nvt-freeform-helper/pull/724), [#720](https://github.com/Dennis40816/nvt-freeform-helper/pull/720)
  - #724 shortens the Step 4 Index diagnostics card and its report. Explanations moved to tooltips.
  - #720 shortens Step 2 and Step 3. The full item remains open.
  - The owner approved Step 4 as the first panel on 2026-10-18. Keep the scope small. Add no new structure for the current layout, because UI-REDESIGN replaces it.
  - Each text PR shows English before-and-after images in the PR conversation.
- [x] **UI-DEVTAB Hide the Dev tab in release builds** · Target: - · Status: Done: merged on 2026-11-01 (merge commit `036cc91`) · PR: [#228](https://github.com/Dennis40816/nvt-freeform-helper/pull/228)
  - Scope: feature inventory 2026-10-31, item F8 (owner question Q147; PC chat Q40, inventory Q1). The default that applies until the owner decides: release builds hide the Dev tab, development builds show it, and the page, `DevView` and `DevViewModel` stay as they are. The `DevView` split is R13.502.
  - A development build is a version with a pre-release suffix (`X.Y.Z-g.N`, see the version rules above). `AppBuildChannel` reads it once. The app start passes it to `ShellViewModel.IsDevPageAvailable`, which is a required property, so every test says which value it wants.
  - Commit-body exceptions on the Dev tab branch ([#228](https://github.com/Dennis40816/nvt-freeform-helper/pull/228)). Five commits were pushed before their verification was complete or without a required record. None is rewritten or force-pushed, as `docs/agents/issue-tracker.md` allows. A missing record does not mean that the command was not run. The verification of the final head is in the body of the last commit of the branch and in the description of #228.
    - `c7f6200c2aba59caf81d66b29f1e5bdb65b4dc8a`: the first code change. Its body has no verification run and no `Refs` line.
    - `1dc093e3fc8ab7be740c9f2eb9a9a6a97ed1ad00`: merges `main` into the branch. It has no body.
    - `a9e867ebea6b0550962008acd8337552fd41fa7e`, `8583de4990ea5c4339b66e635b595729cf7321b6` and `ba3845bee394fe2171671decee634048ac78b80d`: three fixes after failed queue runs (`CA2249`, a closed window drained in the new test, a new `CA1307` finding). Each body says why the earlier run failed. None records the run on its own fix, and none has a `Refs` line. The queue run on `ba3845b` passed the build, 240 tests and the health chain (LowerBaseline, Verify, lint) on 2026-10-31. It is recorded in the description of #228.
- [x] **NOTCH-MISRA-F4 The generated v2.1 C file right-shifted a signed value (MISRA C:2012 Rule 10.1)** · Target: - · Status: Done: merged on 2026-11-06 (merge commit `59c93ce`) · PR: [#274](https://github.com/Dennis40816/nvt-freeform-helper/pull/274)
  - Found by the cloud MISRA audit (2026-11-05), item F4. The v2.1 export wrote `(INT16)((... * ratio) >> 7)` four times, with a deviation comment `NHC-DEV-01` that the project cannot prove exists.
  - Owner decision, 2026-11-05 (Commander relay): fix the generator and write no deviation record. The export now emits one `static INT32 FUNC_NHC_ScaleQ7Floor(INT32 s32Product)` and calls it four times. It returns `(s32Product - s32Bias) / 128` with a bias of 127 for a negative product. That equals `s32Product >> 7` for every INT16 x UINT8 product (a test checks the whole range). The v2.2 export is unchanged.
  - The generator part comes from `cloud/misra-f4-fix` (`f059f92`). The deviation draft on that branch is not used.
  - The signed BOE36.35 v2.1 example in the data repository changes with this output. It needs a re-sign (`scripts/dev/resign-notch-c-golden.ps1`) and a pointer move before CI passes with the example data.
- [x] **GRID-PADDING-LIMIT The Settings window let the user type a grid padding above the saved limit** · Target: - · Status: Done: merged on 2026-11-05 (merge commit `c140dbe`) · PR: [#272](https://github.com/Dennis40816/nvt-freeform-helper/pull/272)
  - Found by the cloud settings audit (2026-11-05). The Grid padding (%) input accepted 0 to 100, but the setting is saved as a ratio clamped to 0 to 0.5. A value above 50 was shown and then written as 50.
  - The input now accepts 0 to 50, the same range as the saved value. A headless test checks the input limit.
- [x] **LOAD-PATH-ERROR Load Project showed nothing when the project file did not exist** · Target: - · Status: Done: merged on 2026-11-06 (merge commit `8ad6123`) · PR: [#270](https://github.com/Dennis40816/nvt-freeform-helper/pull/270)
  - Found by the cloud I/O failure tests (2026-11-05, `cloud/io-failure-tests`). `LoadProjectFromPathCoreAsync` returned `PATH_NOT_FOUND` or `INVALID_ARGUMENTS` without a status message, and the Load command dropped the result. A file deleted after the picker returned, or a typed path that does not exist, failed silently.
  - Both codes now set the status text (`Project file not found: <path>`, `Invalid project path ...`). The result codes for the Runtime CLI do not change. New tests are in `ProjectLoadRejectedPathStatusTests`. The skipped cloud test `LoadProjectCommand_FileDeletedBetweenPickAndLoad_ShowsAnErrorToTheUser` can lose its skip when that branch is rebased on this fix.
- [x] **CATCH-AUDIT-F1-F3 Loading a project dropped combined DXF groups silently, and a corrupt app settings file was overwritten** · Target: - · Status: Done: merged on 2026-11-05 (merge commit `903a9be`) · PR: [#267](https://github.com/Dennis40816/nvt-freeform-helper/pull/267)
  - Found by the cloud catch-block audit (2026-11-05), items F1 and F3. F2 is fixed in the next item.
  - F1: a combined group whose source pads are missing was skipped with a log line only. The load now shows a warning that names the groups it could not restore, and the next save writes those groups back unchanged. The same holds when the project's DXF is missing and not embedded: the saved groups stay in the file.
  - F3: a settings file that could not be parsed was read as empty and the next save overwrote it. The file is now moved to a backup first. The first backup is `<name>.corrupt`; a later one gets a unique suffix, so no backup is overwritten. If the backup fails, the next settings save fails and leaves the file in place. The settings file is written through a temporary file and replaced in one step.
- [x] **CATCH-AUDIT-F2 A project quietly used its stored DXF copy when the DXF path did not work** · Target: - · Status: Done: merged on 2026-11-06 (merge commit `792fbe3`) · PR: [#277](https://github.com/Dennis40816/nvt-freeform-helper/pull/277)
  - Found by the cloud catch-block audit (2026-11-05), item F2. `CadLoadUseCase.TryLoadFromProject` fell back to the DXF stored in the project when the saved path was missing or could not be read, with no message. The load now says so. The outcome carries a `FallbackWarning`, and the project load writes it to the status bar and to the console log: `Warning: The DXF file was not found: <path>. Using the DXF copy stored in the project.` A path that exists but fails to import names the reason. A project without a saved path loads its stored copy without a warning. Owner decision, 2026-11-05 (Commander relay).
- [x] **AA-PIXELS Optional panel pixel counts for the active area (AA)** · Target: - · Status: Done: merged on 2026-11-05 (merge commit `382164b`); the layer image export reads the counts since [#262](https://github.com/Dennis40816/nvt-freeform-helper/pull/262) · PR: [#260](https://github.com/Dennis40816/nvt-freeform-helper/pull/260)
  - Owner request, 2026-11-05: the full AA of the 3635 panel is 6480 x 848 pixels (915.52 x 119.59 mm), and the project should keep that fact.
  - The counts are optional and stored in `settings.activeAreaPixels` (`x`, `y`). `ActiveAreaPixelPitch.Evaluate` is the single check against the AA size. Old project files read as not set. Nothing rebuilds from these values.
- [ ] **AA-PIXELS-TIP The Settings tooltips of the two AA pixel fields still say "Nothing reads it yet"** · Target: 1.0.0 · Status: Not started · PR: -
  - The layer image export reads the fields. The fix changes screen text.
- [x] **SETTINGS-STALE-DRAFT The settings window can write the settings of an earlier project into a later one** · Target: - · Status: Done: merged on 2026-11-05 (merge commit `39a6c32`) · PR: [#263](https://github.com/Dennis40816/nvt-freeform-helper/pull/263)
  - The settings window is not modal and its view model copies the settings when it opens. If another project is loaded while it stays open, saving it writes the old values into the new project. This was already true before AA-PIXELS. The pixel counts are guarded since the draft remembers its project.
  - Fix: the draft records the project it was created for (`ActiveAreaPixels.ProjectIdentity`). `Save` on a draft of a replaced project is refused with a status message. A reload of the same file also replaces the project, so it is refused too.
- [x] **EXPORT-IMG Export layer image: several layers on one sheet, with a live preview** · Target: - · Status: Done: [#262](https://github.com/Dennis40816/nvt-freeform-helper/pull/262) merged on 2026-11-05 (merge commit `dd94576`) and [#383](https://github.com/Dennis40816/nvt-freeform-helper/pull/383) integrated the window layout on 2026-11-08 (merge commit `a318385`) · PR: [#262](https://github.com/Dennis40816/nvt-freeform-helper/pull/262), [#383](https://github.com/Dennis40816/nvt-freeform-helper/pull/383)
  - Replaces the single-layer dropdown window of Export DXF Layer Image. Layers are picked with check marks. The preview updates with every setting. One main action: Export.
  - Single-layer output keeps the same coordinates, colors and encoders (static comparison, no golden file yet). The size can default to the AA pixel counts (AA-PIXELS) when they are set.
- [x] **DXF-IMPORT-ROBUSTNESS The DXF importer hung or aborted on malformed input** · Target: - · Status: Done: merged on 2026-11-05 (merge commit `b165ed7`) · PR: [#266](https://github.com/Dennis40816/nvt-freeform-helper/pull/266)
  - Found by the cloud malformed-input run (2026-11-05). A bad number aborted the whole import with a bare `FormatException`, and `0,5` was read as 5. Infinity and overflowing literals reached the pads, a ring that collapsed to two vertices threw, and an INSERT array count or a nested INSERT chain could expand to billions of pads (hang or out-of-memory).
  - The importer now parses numbers with invariant rules and throws `InvalidDataException` with the group code and text, drops non-finite vertices like NaN, checks the vertex count after the closing vertex is removed, and caps INSERT expansion per axis, per INSERT and per import. A layer table cut before `ENDTAB` (low) is still open.
- [ ] **UI-REDESIGN Redesign the whole NFH UI** · Target: 1.0.0 · Status: Not started: the owner decided on 2026-12-15 that it finishes before `1.0.0` · PR: -
  - Owner, 2026-12-15: 「我希望是在 1.0.0 前完成」 ("I want it finished before 1.0.0").
  - Estimate (2026-12-15): 6 to 8 weeks of UI-REDESIGN work, counted from the day that work starts. About 2 weeks to agree the scope and the mocks, then 4 to 6 weeks to build. Basis: the repository merged 167 PRs in the 6 days from 2026-11-28 to 2026-12-03, and the UI has 74,919 lines of C# and 12,771 lines of axaml (section 2.7). The estimate covers UI-REDESIGN only, not the open g5 to g8 items.
  - Owner, 2026-10-18, on the right-panel text proposal: 「可以，但由於 NFH 是很久之前設計，理論上是整個都要大改」 ("Yes, but NFH was designed long ago, so in principle all of it needs a major redesign").

### 2.7 Code size and layering

Owner, 2026-11-30: 「NFH 不急發布了，把降 code size 和重構邏輯層都包含到 1.0.0」 ("NFH's release is not urgent now; include both the code size reduction and the logic layer refactor in 1.0.0"), after 「將 code size 縮減納入，包含淘汰舊的程式，優化程式寫法等等」 ("Include code size reduction: retire old code, improve how the code is written, and so on") and 「這次發布前 能直接刪的都直接刪掉」 ("Before this release, delete everything that can be deleted outright").

PC-Commander checks every deletion list before anything is deleted. Each change shows with tests that behavior is unchanged. Work that must change a result or the screen becomes a separate item.

Starting point at `8abf3c53`, with the 2026-11-01 value at `60c07be9` in brackets: test C# 154,518 lines (61,133); UI C# 74,919 (63,133); UI axaml 12,771 (15,840); `docs/archive` Markdown 5,194 (5,194). A read-only inventory on 2026-11-30 found far less to remove than the growth suggests: 1,555 lines of unlinked old documents, no code proven safe to delete outright, about 220 to 270 lines of duplicates and covered tests, and about 4,100 lines of UI files that hold logic (part of them stays in the UI).

- [x] **CS0 Delete old documents that nothing links to** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `cc7a3fe`) · PR: [#779](https://github.com/Dennis40816/nvt-freeform-helper/pull/779)
- [x] **CS1 Share the duplicated test fixtures of the export selection and simulation workspace tests** · Target: 1.0.0 · Status: Done: merged on 2026-12-02 (merge commit `79d8a47`) · PR: [#816](https://github.com/Dennis40816/nvt-freeform-helper/pull/816)
- [x] **CS2 Retire three area color characterization tests that `CadAreaBucketServiceTests` covers** · Target: 1.0.0 · Status: Done: closed on 2026-12-02 with no change. The service tests do not check the canvas colors, so all three tests stay · PR: -
- [x] **CS3 One rotation angle normalization** · Target: 1.0.0 · Status: Done: merged on 2026-12-02 (merge commit `1355357`) · PR: [#815](https://github.com/Dennis40816/nvt-freeform-helper/pull/815)
- [x] **CS4 One formatter for the match text of the inspector and Pad Info** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `73f530f`) · PR: [#800](https://github.com/Dennis40816/nvt-freeform-helper/pull/800)
- [ ] **CS5 One handler for the repeated Settings section handlers; after R13.302 and R13.305** · Target: 1.0.0 · Status: Not started · PR: -
  - AB1 (#785) already shares the section lookup in `SettingsSectionLink.Raise`.
  - Still open: the five step views, the settings tab and the right panel each declare and relay `OpenSettingsRequested`.
- [x] **LY1 Move the DXF export formatter to Application** · Target: 1.0.0 · Status: Done · PR: [#787](https://github.com/Dennis40816/nvt-freeform-helper/pull/787), [#845](https://github.com/Dennis40816/nvt-freeform-helper/pull/845)
  - #787 moved the formatter on 2026-12-01.
  - #845 makes the layer image renderer reuse the DXF writer's vertex normalization.
  - The same PR shares BMP path detection and polygon area and rectangle clipping code.
- [x] **LY2 Move manual sizing, selection facts and cascade layout rules to Application, with one index range formatter; after R13.302** · Target: 1.0.0 · Status: Done: merged on 2026-12-02 (merge commit `a35329c`) · PR: [#817](https://github.com/Dennis40816/nvt-freeform-helper/pull/817), [#798](https://github.com/Dennis40816/nvt-freeform-helper/pull/798) (index range formatter)
- [x] **LY3 Move Notch validation and trace to Application; after R13.404** · Target: 1.0.0 · Status: Done: merged on 2026-12-01 (merge commit `7c9bba4`) · PR: [#790](https://github.com/Dennis40816/nvt-freeform-helper/pull/790)
- [x] **LY4 Move the simulation calculation boundary to Application; after ST4** · Target: 1.0.0 · Status: Done: merged on 2026-12-02 (merge commit `1d5e03d`) · PR: [#818](https://github.com/Dennis40816/nvt-freeform-helper/pull/818)
- [x] **LY5 Move the coordinate array math to the Application calculation boundary** · Target: 1.0.0 · Status: Done · PR: [#792](https://github.com/Dennis40816/nvt-freeform-helper/pull/792), [#842](https://github.com/Dennis40816/nvt-freeform-helper/pull/842)
  - #792 moved the calculation boundary on 2026-12-01.
  - #842 replaces eight corner coordinates with four `Point2` values in the planner request.
- [x] **LY6 Move the rules inside `IndexAssignmentOwner` and `SimulationSelectionOwner` to Application** · Target: 1.0.0 · Status: Done: merged on 2026-12-03 (merge commit `b8249c8`) · PR: [#823](https://github.com/Dennis40816/nvt-freeform-helper/pull/823), [#829](https://github.com/Dennis40816/nvt-freeform-helper/pull/829), [#835](https://github.com/Dennis40816/nvt-freeform-helper/pull/835), [#870](https://github.com/Dennis40816/nvt-freeform-helper/pull/870)
  - This item follows R13.402, R13.403 and ST4.
  - #823 moves repair-source rules into Application.
  - #829 moves simulation impact rules and gives the selection panel the audit's complete flow result.
  - #835 moves index maps, grouping, anchor decisions, counts and shift plans into Application.
  - #870 moves the last two rules of the two owners and finds no other result rule in them.
  - The CSV repair auto apply rule sat outside both owners. It now lives in `CadOutputFwDiffIndexAssignmentService`.
- [x] **LY8 Move grid source rules and construction to Application** · Target: 1.0.0 · Status: Done. Merged on 2026-12-02 · PR: [#824](https://github.com/Dennis40816/nvt-freeform-helper/pull/824)
  - Source selection, validation, alignment, correction hints, grid construction and override restore now live in Application.
  - The duplicate source validation in the UI hint refresh is a follow-up in `TODO.md`.
- [x] **N1 One manual sizing flow for width and height** · Target: 1.0.0 · Status: Done: merged with this change · PR: - (pending; [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64))
  - Reset, apply and range parsing take the axis instead of existing once per axis.
  - Pairs that differ in names, labels or notification order stay separate.

## 3. Core integration

- [x] **H09 Adopt the pinned Core C# health bundle and enroll NFH** · Target: 1.0.0 · Status: Done. The baseline was enrolled in [#71](https://github.com/Dennis40816/nvt-freeform-helper/pull/71). The `dotnet / build` job runs Verify against the pull request base since [#75](https://github.com/Dennis40816/nvt-freeform-helper/pull/75) · Issue: [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).

NFH adopts NVT Core from g4: the non-UI library first, then the UI modules after R13.306. A Core module is done only when NFH uses the Core version and deletes its own copy. Each switch keeps the NFH tests passing and the non-UI output identical. Parent: R13.307, issue [#43](https://github.com/Dennis40816/nvt-freeform-helper/issues/43).

Theme adoption follows two steps (owner decision, 2026-10-07): step 1 pins the Core packages with no visual change; step 2 is one look PR with before-and-after images in Light and Dark, approved by the owner. The tool order for step 2 is NFC, NFU, then NFH.

- [x] **C-PKG1 Core packages 0.1.0 and the Core UI-thread helper; NFH's copy deleted** · Target: g4 · Status: Done · PR: [#44](https://github.com/Dennis40816/nvt-freeform-helper/pull/44)
- [x] **R13.307-Q0 Runtime Query characterization tests before the Core move** · Target: g4 · Status: Done · PR: [#47](https://github.com/Dennis40816/nvt-freeform-helper/pull/47)
- [x] **C-THEME1 Theme step 1: pin Core 0.2.0 with no visual change** · Target: g4 · Status: Done · PR: [#50](https://github.com/Dennis40816/nvt-freeform-helper/pull/50)
- [x] **R13.306 Upgrade to Avalonia 12 and net10** · Target: g4 · Status: Done: the owner passed the g4 exit on 2026-11-30. The middle-button drag was not tested; it does not block. Issue [#40](https://github.com/Dennis40816/nvt-freeform-helper/issues/40) was closed on 2026-12-15 (owner decision) · PR: [#41](https://github.com/Dennis40816/nvt-freeform-helper/pull/41)
- [x] **R13.307-Q7 Switch to the Core Runtime Query layers; the test list and outcomes stay equal to 847cc453** · Target: g4 · Status: Done · PR: [#55](https://github.com/Dennis40816/nvt-freeform-helper/pull/55), [#861](https://github.com/Dennis40816/nvt-freeform-helper/pull/861)
  - Same-user pipe access with network logons denied, bounded in-flight shutdown, and pipe-creation failure diagnostic timing are owner-approved behavior changes (owner decision, 2026-10-07: 「接受 Core 的行為 (Recommended)」); every other behavior is unchanged.
  - [#861](https://github.com/Dennis40816/nvt-freeform-helper/pull/861) later replaces the local `query` command line parser with the Core handler.
- [x] **R13.307-M2 Use the Core UiResourceResolver and delete NFH's copy** · Target: g4 · Status: Done · PR: [#58](https://github.com/Dennis40816/nvt-freeform-helper/pull/58)
  - All NFH callers must share one dispatcher registration. See the Core Theme module notes.
- [x] **C-THEME2 Theme step 2: one look PR with the Core tokens, button roles and scroll styles** · Target: g4 · Status: Done: the owner approved the look PR and it merged on 2026-11-27 (merge commit `d4f9789`) · PR: [#711](https://github.com/Dennis40816/nvt-freeform-helper/pull/711)
  - Set only the seven `NfcAccent*` keys for the NFH accent. Delete the local button, scroll and neutral token styles.
  - Map tool-specific button classes to the nearest Core role. Open a Core issue when none fits.
  - This replaces the former steps M3 (scroll styles) and M4 (button roles). It also removes the scroll selectors that match nothing on Avalonia 12 and fixes the neutral text button focus.
  - P1 one-accent and marked selection (target: g4; status: done, [#716](https://github.com/Dennis40816/nvt-freeform-helper/pull/716) merged on 2026-11-28 (merge commit `1f4080c`) with owner approval; issue: [#43](https://github.com/Dennis40816/nvt-freeform-helper/issues/43)): adopt the Core 0.9.7 Tab, List, Toggle and Choice styles, use flat marked navigation and canvas quick toggles, and remove the toolbar fade and local Fit disc. The Core roles now supply disabled and keyboard focus states. Round 2 restores the visible sizing scope and accessible switch name, selects application-wide rest-fill None, preserves 32-DIP switch hosts, and compares real view captures against origin/main. Round 3 restores scoped Soft choice fills and removes the Settings scrubber rest disc. Round 4 gives workspace tabs flat marked roles, adopts Core flat ghost layer rows, uses a Core bulk chip and header templates to eliminate remaining Fluent blue, restores sizing-label clicks, and adds a real-window selection-presenter guard in both themes. Round 6 leaves layer rows unmarked and transparent at rest, with distinct eye glyphs and readable muted text for hidden layers. Dark/Light screenshots and temporary renderers are under ignored `build/p1-shots/` and `build/prep/`; verification is recorded in `build/prep/p1-report.md`.
  - Historical exceptions of [#711](https://github.com/Dennis40816/nvt-freeform-helper/pull/711), recorded by the rule in `docs/agents/issue-tracker.md`. Pushed history is not rewritten. The bodies of `7358b61` and `a5c9d96` have the `Refs #43` text inline instead of a separate line. The verification of the final head is in the description of #711.
- [x] **C-CONSOLE Adopt the redesigned Core Console and delete NFH's console** · Target: g4 (Core 1.0.0) · Status: Done: [#113](https://github.com/Dennis40816/nvt-freeform-helper/pull/113) replaced the in-app console with the Core LogConsole controls on Core 0.9.5 and merged on 2026-10-29 (merge commit `cf8909d`) · PR: [#113](https://github.com/Dennis40816/nvt-freeform-helper/pull/113), design in [Core #82](https://github.com/Dennis40816/nvt_fw_core/pull/82)
  - Historical exceptions of [#113](https://github.com/Dennis40816/nvt-freeform-helper/pull/113), recorded by the rule in `docs/agents/issue-tracker.md`. Pushed history is not rewritten. The bodies of these 21 commits do not record the lint run: `5c73eda`, `e1d8611`, `355393a`, `940506d`, `1ce8868`, `d37d556`, `80f56cc`, `43f78f2`, `4fc1fd7`, `4ef0a12`, `f77a3ab`, `d4e68d4`, `4513f51`, `5c36ebe`, `5af6584`, `77b7952`, `7fe26da`, `2d218b9`, `584663d`, `a77cece`, `82d38b3`. Ten of them also lack the separate `Refs #N` line: `82d38b3`, `a77cece`, `584663d`, `7fe26da`, `77b7952`, `5af6584`, `5c36ebe`, `4513f51`, `d4e68d4`, `f77a3ab`. A missing record does not mean that the command was not run. The verification of the fix tree (head `9c1b824`) is in the description of #113. The body of `940506d` says that the dependency graph stopped listing AvaloniaEdit. That claim is wrong: the commit did not change the graphs, and the graphs list projects, not packages.
  - NFH fixed console review items 01 and 02 in [#49](https://github.com/Dennis40816/nvt-freeform-helper/pull/49). The Core redesign covers items 03 to 21, S15.017 and R13.304.
- [x] **C-CANVAS-FIT Leave room for the layer toggles in the canvas fit** · Target: g4 · Status: Done: [#216](https://github.com/Dennis40816/nvt-freeform-helper/pull/216) merged on 2026-10-29 (merge commit `45caeb0`) · PR: [#216](https://github.com/Dennis40816/nvt-freeform-helper/pull/216)
  - Owner decision 2026-10-29 01:15, chat with PC-Commander: 「q2 => c」. It is option (c) of the "known visual effect" item in #113.
  - Historical exceptions of [#216](https://github.com/Dennis40816/nvt-freeform-helper/pull/216), recorded by the rule in `docs/agents/issue-tracker.md`. Pushed history is not rewritten. The bodies of these five commits lack a required record. A missing record does not mean that the command was not run. The verification of the final head is in the description of #216 and in one comment on [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).
    - `24a00a6`: no verification result and no `Refs #N` line.
    - `be6298d`: no build, lint or test result and no LowerBaseline result.
    - `d81abb6`: postpones build, tests, LowerBaseline, Verify and lint to a later slot.
    - `933b47f`: records the rendered snapshot tests, but not the lint run or the baseline test.
    - `f5d08d2`: no verification result, and the `Refs #64` text is inline instead of a separate line.
- [x] **R13.307-ICON Material Symbols becomes the shared Core icon system** · Target: g4 · Status: Done: the Core font file is adopted and the icon names, including `dark_mode`, `light_mode`, `link` and `link_off`, come from the Core `NvtIcons` constants · PR: [#707](https://github.com/Dennis40816/nvt-freeform-helper/pull/707), [#739](https://github.com/Dennis40816/nvt-freeform-helper/pull/739) ([#43](https://github.com/Dennis40816/nvt-freeform-helper/issues/43))
  - Known issue: since PR #707 the icon `Text` is a private-use code point instead of a word, so a screen reader may read it differently (not verified).
- [x] **R13.307-FONT Adopt the Core font set** · Target: g4 · Status: Done · PR: - (pending; [#43](https://github.com/Dennis40816/nvt-freeform-helper/issues/43))
- [x] **R13.307-LIC Ship the Core license as `licenses/Nvt.Core/LICENSE` and the font licenses (including the Inter OFL text) under `licenses/`** · Target: first NFH release with Core · Status: Done · PR: - (pending; [#43](https://github.com/Dennis40816/nvt-freeform-helper/issues/43))
  - The pinned Fonts 0.1.0 package supplies the Core license, three font license files and Material Symbols NOTICE. It omits a standalone Inter OFL license; the Core packaging follow-up must supply it before customer distribution. NFH already ships its own copy as `licenses/Inter/LICENSE` (`src/FreeformHelper.UI/licenses/Inter/LICENSE`, included by `FreeformHelper.UI.csproj`).
- [x] **C-PKG-0911 Pin NVT Core 0.9.11** · Target: 1.0.0 · Status: Done: merged on 2026-12-03 (merge commit `be6cf58`) · PR: [#849](https://github.com/Dennis40816/nvt-freeform-helper/pull/849)
- [x] **C-LSC Use LoadingScopeCoordinator from the Core non-UI library** · Target: g4 · Status: Done; Core side in [Core #44](https://github.com/Dennis40816/nvt_fw_core/pull/44) · PR: [#61](https://github.com/Dennis40816/nvt-freeform-helper/pull/61)
- [x] **C-NONUI Move CoalescedRefresh and UndoService to the Core non-UI library** · Target: g4 · Status: Done · PR: [#60](https://github.com/Dennis40816/nvt-freeform-helper/pull/60)
- [x] **C-CTRL Move cards, dialogs and input controls to Core** · Target: g4 · Status: Done: the code moves of the 1.0.0 scope are merged. [#740](https://github.com/Dennis40816/nvt-freeform-helper/pull/740) merged without a separate owner review of its pictures; its before and after pictures (light and dark) were part of the g4 exit material, and the owner passed that exit on 2026-11-30 · PR: [#709](https://github.com/Dennis40816/nvt-freeform-helper/pull/709), [#716](https://github.com/Dennis40816/nvt-freeform-helper/pull/716), [#740](https://github.com/Dennis40816/nvt-freeform-helper/pull/740)
  - #709 switches BalancedWrapPanel to Core and removes the unused ReviewWorkspaceShell.
  - #716 uses the Core CollapsiblePanel header roles. InfoLabel, SectionFrame and CollapsiblePanel were to follow C-THEME2 with before-and-after PNG images in Light and Dark approved by the owner. #740 moves InfoLabel and SectionFrame to Core. It merged without an owner review and without attached images. Its description reports identical screenshots outside the Dev page in Light and Dark, and a new preview on the Dev page.
  - Dialogs, NumberScrubber and cards kept the NFH versions in this item (decided 2026-11-26). The decision of 2026-12-03 under C-CTRL-AFTER replaces the part about 1.0.0 for dialogs and NumberScrubber.
  - Core gaps: ConfirmDialog has no consequence text, next-start note or dismiss result; WarningDialog has no scrolling and no Enter or Esc handling; NumberScrubber does not forward the accessible name; there is no card style.
  - Core 0.9.7 closes the header-role gap with `CollapsiblePanel.UseGhostHeader`. P1 removes the duplicate panel template. Round 5 restores `False` and the existing HidePanelBlock header geometry, summary wrapping and foreground, with a narrow checked-presenter override to prevent Fluent blue. Workspace tabs inherit the Core flat mark radius (target: g4; status: done in #716; issue: [#43](https://github.com/Dennis40816/nvt-freeform-helper/issues/43)).
- [ ] **C-CTRL-AFTER Move the dialogs and NumberScrubber to Core and delete the NFH copies** · Target: 1.0.0 · Status: Not started: waiting for Core · PR: -
  - Decided on 2026-12-03, after the owner asked to reduce code and to share it. NFH has no fixed deadline, so a delay of two or three days is accepted.
  - Core must first deliver the NumberScrubber gaps, the dialogs with their button rules, and a synchronous atomic file write.
  - Known NumberScrubber gaps: the accessible name is not forwarded, whole drag steps are missing, and a missing template part is silent.
  - Shared changes that change the screen come before the g6 integrated acceptance.
  - Features that NFH and NFC both have (report list, message center, settings save, startup) change after NFC uses Core. The file picker and the clipboard move into Core first, with NFH as the source.
- [ ] **C-CARDS Move the cards to Core and delete the NFH copies** · Target: after Core has a card style · Status: Not started · PR: -
- [x] **R13.307-GUARD Should Core ship test helpers such as the headless session guard?** · Target: - · Status: Done: the owner decided on 2026-10-06 that Core ships no test helpers in this round; each tool keeps its own (Core `docs/decisions.md`) · PR: -
- [x] **R13.307-HL Test whether an exception in test setup stops the headless loop on Avalonia 12.1.1** · Target: - · Status: Done · PR: [Core commit 9dafc4c](https://github.com/Dennis40816/nvt_fw_core/commit/9dafc4c09822e2b517c7b92542ad131a6b2da16d)
  - Recorded in Core `docs/core/modules/Testing.md`: in both setup-failure probes, the first test failed and the next 15 passed without blocking. Teardown exceptions were not tested.
- Parked: nine more shareable UI candidates stay on the Core candidate list until a second tool needs them.

### UI event failure observation

- [x] H12b — Target 1.0.0; Done. Observe all UI event operations through the canonical Core UiEventRunner, share the save command guard with close handling, and lower both async-void ratchets to zero. [#64](https://github.com/Dennis40816/nvt-freeform-helper/issues/64).

## Owner decisions still in force

Decisions about one item are recorded with that item. These apply across the roadmap.

- **Merge approval (2026-11-26)**: the owner said 「只有畫面修改和重要演算法改再叫我 approve」 ("Ask me to approve only for screen changes and important algorithm changes.") Owner approval on GitHub is needed for a change the user can see on the screen and for a change that can alter DXF parsing, Match or Notch results. It is still needed, as before, for the approval mechanism, a loosened guard, the version, release files and license files. Every other change merges after the independent review and green checks. `CONTRIBUTING.md` holds the full rule. After approval, a commit that only merges trunk cleanly needs no new approval if tests pass. Manual conflict resolution needs approval again (2026-10-05). Integration batches awaiting review have no limit.
- **AGENTS.md and CONTRIBUTING.md (2026-10-04)**: changes need the owner's prior confirmation in chat, not a GitHub review.
- **Review**: an agent this project dispatches (a fresh Claude or Codex) does the independent review.
- **License**: all rights reserved; copyright holder Dennis Liu. Core code, including code moved from NFH, ships under the Core proprietary license.
- **Visual changes in 1.x (2026-10-03)**: 1.x restructures only. A visible change outside the forced structural scope needs an owner decision. The Core look PR (C-THEME2) has that approval. R13.303 has approval for a 0.9 missing-resource opacity fallback. The normal-theme token remains 0.88.
- **V21 firmware output (2026-10-03, 2026-10-04)**: keep it unchanged under the zero-difference gates. Its removal remains after g7 (P-V21). The legacy computation removal in [#747](https://github.com/Dennis40816/nvt-freeform-helper/pull/747) supersedes the earlier retention of `LegacyRegularAnchor`.
- **R13.202 exact ties (2026-10-05)**: keep the status quo; no ID tie-break.
- **Core consumption (2026-10-06)**: NFH downloads the versioned Core `.nupkg` files from Core Releases before restore; `core-packages.json` pins each file's SHA-256.
- **Feature classification (2026-10-05)**: after the Core import, each new feature first gets a proposal, with reasons, that classifies it as Core or project-specific. Plain firmware product logic is project-specific.
- **Documents**: English by default. README has an English and a Traditional Chinese version.
- **Diagnostics**: `dotnet-dump` may be installed to investigate S15.002.
