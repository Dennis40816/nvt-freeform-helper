# Notch V22 Algorithm Details

## Screen naming (1.0.0)

| Old screen text | Current screen text |
| --- | --- |
| Compensation model | Allocation area |
| Current (Gain) | Expanded area |
| Conservative (No Gain) | Overlap area |
| To Full | Expand to empty |
| To Regular(Undo NF) | Area restore |
| Disabled (compensation) | Off (baseline) |
| Combine (V2.2 row) | Total % |
| Combined (Pad Info) | Total coverage |
| Combine / split (DXF) | Merge / Split |
| Target coverage guard / cap | Target cap |
| Boundary virtual-area cap / ToFull area cap | Expand limit |
| Multi-owner strict overlap (%) | Min overlap (%) |
| Keep To Full trace | Expand reasons |
| Notch gate TH | Min share |
| v2.1 / v2.2 (format pickers) | V2.1 (per target) / V2.2 (per source) |
| Release / Debug | Release / Debug (unchanged) |
| MAIN / CONT (screen rows) | Main / More |

Only presentation names change. Project JSON, Runtime CLI keys and outputs, firmware fields, raw flags and exported bytes keep their existing names. `Use To Full rule engine`, its tooltip and summary are unchanged. Preview labels use Expand Preview / Expand overlay / Expand layer stage; trace labels use Expand reasons.

> Canonical reference：[`docs/reference/notch-system-reference.md`](../reference/notch-system-reference.md)
> This file retains the v2.2 algorithm deep-dive; the canonical reference governs flow truth and export contracts.

Last updated: 2026-11-28

V22 uses the shared CadAllocation compensation, target-allocation and canonical candidate pipeline. `NotchV22FirmwareProjector` performs the final percent-based firmware projection.

## 1. Main Path Entry Points

- `src/FreeformHelper.Application/Services/NotchV22CompensationService.cs`
- `src/FreeformHelper.Application/Services/NotchV22TargetAllocationService.cs`
- `src/FreeformHelper.Application/Services/NotchTableGenerator.Generation.V22.cs`
- `src/FreeformHelper.Domain/Notch/NotchV22Node.cs`

## 2. Three Core Ratios in the Main Path

### 2.1 Area restore (`ToRegular`)
- Source: the area relationship between the CAD and all overlapped regulars
- Ratio: `sum(overlapArea / regularArea)`
- Note: this is a diagnostic CAD-level total area coverage and should no longer be treated as a source-wide gain multiplied into all target shares.
- Actual v2.2 rows use per-target regular coverage:
  - Overlap area:`overlapAreaOnTarget / targetRegularArea`
  - Expanded area:`stage3EffectiveAreaOnTarget / targetRegularArea`

### 2.2 Expand to empty (`ToFull`)
- Source: final area after Stage3 compensation / original CAD area
- Expansion occurs only after passing the rule gate

### 2.3 Total % (`Combine`)
- Main path formula after beta0.9:

```text
CombinePercent = retainedCoveragePercent + Σ(targetLegCoveragePercent)
```

- `Expanded area`: coverage comes from `stage3EffectiveAreaOnTarget / targetRegularArea`
- `Overlap area`: coverage comes from `overlapAreaOnTarget / targetRegularArea`
- `R` / `F` remain in diagnostics/comment, but are no longer combined into a source-wide gain and then redistributed.

Example: in 3635, `CAD4818` covers `REG384/FW1472` by approximately `98.6%` and `REG385/FW1473` by approximately `58.8%`, giving diagnostic `R≈157.4%`. The v2.2 row does not multiply `R` back into target shares; the Overlap area row should output `diff1472 leg≈99%`, `diff1473 retained≈59%`, and `C≈158%`. The corresponding row in the current `example/BOE36.35/notch_export_v22_current.c` is `{ 1473, 158, 1472, 99, ... }`, with `NODE KEEP=59% MOVE=99%`.

## 3. `ToFull` Gates

Each overlapped regular is evaluated for:
- Sufficient source area?
- multi-owner？
- blocker？
- really has expansion？

Common gate codes:
- `GATE_TOFULL_DISABLED`
- `GATE_NOT_BOUNDARY` (the name and its text remain; the engine does not emit it)
- `GATE_SOURCE_EMPTY`
- `GATE_MULTI_OWNER`
- `NO_EXPANSION_NEEDED`
- `EXPAND_CLEAR_PATH`
- `EXPAND_SHARED_REACHABLE`

Being a boundary regular is not a gate.

Rule engine:
- `src/FreeformHelper.Application/Services/NotchToFullRuleEngine.cs`

## 4. Stage1 / Stage2 / Stage3

### 4.1 Stage1
- seed overlap
- The area where the CAD actually overlaps the regular

### 4.2 Stage2
- candidate regular boundary
- A candidate regular for possible expansion

### 4.3 Stage3
- final to-full result
- The union / outline after actual application

UI, RuntimeQuery, and Inspector must all read the same resolved result and must not derive it independently.

## 5. Target allocation

The `V22` main output considers not only the anchor itself but also calculates target legs.

Target allocation rules:
- Bucket by `(IC, Diff)`
- Exclude the anchor diff
- Pass the strict threshold
- Form `target diff + ratio`
- `Expanded area`: target legs directly use Stage3 target coverage, no longer `CombinePercent * share`.
- `Overlap area`: target legs directly use source-overlap target coverage; Expand to empty serves only as support/cap/allowance.
- If a single target coverage exceeds `100%`, split it into multiple <=100% chunks when necessary.

Main service:
- `src/FreeformHelper.Application/Services/NotchV22TargetAllocationService.cs`

## 6. `NotchV22Node` 7 Columns

Main output payload:

1. `AnchorDiffIndex`
2. `CombinePercent`
3. `TargetDiffIndex1`
4. `TargetRatioPercent1`
5. `TargetDiffIndex2`
6. `TargetRatioPercent2`
7. `Flags`

### 6.1 continuation row

If an anchor has more than two target legs:
- The first (MAIN) row uses `CombinePercent = original CombinePercent - sum(CONT leg percentages)`, so firmware retains only the anchor coverage after subtracting MAIN's two legs.
- Continuation rows use a fixed `CombinePercent = 100`
- Set the continuation bit in `Flags`

## 7. Shared version eligibility
`NotchTableGenerator.Eligibility.cs` owns `CanBuildVersionRow`. V21 accepts non-None freeforms; V22 requires a CAD and XWay/YWay. Removing the legacy builders does not change current-path eligibility. Old project mode `0` is migrated to CadAllocation before validation; old `lenScale` values are ignored.

## 8. Contracts to Preserve When Making Changes

1. `Combine` always comes from the per-target regular coverage sum
- UI / export / simulation must not calculate it independently.
- `Area restore * Expand to empty` remains only a CAD-level diagnostic concept and must not be used to derive the row payload.

2. Stage overlays are only display projections
- They must not feed back as business truth.

3. `NotchV22Node` is the single source of the Step5 main output
- The legacy 9-column format is only for compatibility, not the main path.

More detailed Stage / UI contracts:
- `docs/core/notch-2.2-spec.md`
