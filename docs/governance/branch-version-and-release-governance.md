# Branch, Version, and Release Governance

Status: Documentation for the `main` trunk, the 1.0.x version line and existing gates; release automation remains part of `ROADMAP.md S15.005e`. The version rules are in `ROADMAP.md`, section "Version rules".

## Choose Versions by Product Impact

`ROADMAP.md` holds the version order, target versions and progress on three lines: fixes, product features and Core integration. `docs/reference/refactor-contract.md` defines the gates and exit criteria for the handoff groups g1～g7. Do not skip the exit criteria of the preceding group; correctness work that requires output changes must not be mixed into zero-difference refactor/UI commits. NVT Core adoption starts in g4 (owner decision, 2026-10-05); this replaces the provisional 2026-10-02 goal that 2.0.0 starts the shared core architecture.

## Maintain a Single Version Identity

While a version is in development, `VERSION` holds `X.Y.Z-g.N`. The format is defined in the "Version rules" of `ROADMAP.md` and checked by `scripts/verify.ps1`. For the `VERSION` value and the repository-external test area, see `ROADMAP.md` S15.005a. This repository cannot currently claim that the template mappings among `VERSION`, tag, package, manifest, and Catalog are in effect; the formal policy for version identity and release artifacts must be decided as part of `S15.005e`.

## Branch Authority and Work Direction

- `main` is the default branch and the trunk. The version line `1.0.x` names the next customer release, `1.0.0`, and is not a branch. A release branch `X.Y.x` is cut from `main` only when a customer release ships. It freezes the content and takes fixes only.
- Independent work uses `<type>/<scope>/<topic>` branches with `main` as the PR target. The type is one of `feature`, `fix`, `refactor`, `docs`, `test`, `build`, `ci` or `chore`. The scope is a component name and never a version number.
- Do not keep `backup/` or `codex/` branches; use tags. Delete branches only from a list the owner approved.
- Work on 1.0.x first addresses the `S15.*` baseline fixes and alignment with the public template, then proceeds to unfinished `R13.*`; the owner has decided that `R13` can begin when only owner-only `S15` items remain.
- This repository has not yet completed the execution contract for release branches, tags, and release workflows; until `S15.005e` is complete, assess work completion using the current CI and roadmap gates, without citing the template release commands.

## Include Work in Versions and PRs

Each PR describes the outcome, associated issue/TODO, affected workflow/contract, and verification. Review and merge requirements follow the ["Merge boundaries" in the contribution guide](../../CONTRIBUTING.md#merge-boundaries-owner-decision-2026-10-02).

## Release Recovery and release notes

This repository's release workflow, rehearsal, recovery steps, and release notes format have not yet been implemented under `S15.005e`. Current work may report only completed local verification and CI evidence; do not treat the template tag recovery, signing, package, or release closure procedures as approved repository policy.

## Release Approval

A release needs the owner's agreement in chat (owner decision, 2026-12-15). The repository has no `release` environment and no environment-gated release check. The release PR or the release notes quote the owner's own words and the time. A message relayed by another session counts only when it quotes the owner's words. Without that quote the release does not start.

## Post-Release PR and Branch Cleanup

This repository has not yet decided the authorization and steps for bulk PR closure, remote branch deletion, and release merge-back; also see `ROADMAP.md S15.005e`.
