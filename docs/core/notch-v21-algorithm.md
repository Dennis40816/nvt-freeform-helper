# Notch V21 Firmware Projection

> Canonical reference: [Notch system reference](../reference/notch-system-reference.md)

V2.1 firmware export remains supported. It is a final projection of the shared CadAllocation canonical result. The removed regular-anchor computation mode is not a firmware version.

## Calculation and projection

- `NotchTableGenerator.Generation.V22.cs` projects canonical rows to the V21 source representation.
- `NotchV21FirmwareProjector` converts source rows to destination-oriented ABI nodes. Export formats these nodes; `NotchV21FirmwareEvaluator` executes the same nodes for simulation.
- Source-oriented simulation Actions use the projected source rows. Cells and audit use the same quantized firmware baseline.
- `NotchTableGenerator.Eligibility.cs` owns the unchanged version eligibility rule: V21 accepts any non-None freeform anchor. V22 requires a CAD and XWay/YWay.

## Firmware contract

- Payload ratio magnitudes are UINT8 Q7: `128 = 100%`, legal range `0..255`. ADD/SUB fields carry the sign.
- Encoding rounds away from zero and saturates at the ABI boundary. Firmware transfer uses `(source * magnitudeQ7) >> 7` and INT16 narrowing.
- The independent V21 threshold gate remains Q7 `0..128`.
- Release/Debug C bytes, header comments, firmware fields and Runtime CLI keys are preserved.

## Old projects

`ProjectFileMigrator` converts old computation mode `0` to CadAllocation (`1`) before validation. Both load entries show and log the English migration notice after completion. Saving writes mode `1`; reload has no notice. Old `lenScale` values are ignored. There is no legacy geometry builder or length-scale setting.
