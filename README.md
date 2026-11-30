# OCRA Quest Warehouse — returns inspection workcell

**Unity target:** 6000.6.5f1  
**Primary study task:** e-commerce returns inspection, weighing, disposition, repackaging and relabelling  
**Study data:** timestamped action-event and cycle CSVs; motion-capture recorder remains a separate input

This repository contains the Unity warehouse project and editor scripts. The repair branch changes the existing packing-cell task without rebuilding the facility.

## Apply the repair to the existing scene

1. Open the project in Unity 6000.6.5f1 and allow Package Manager to resolve `Packages/manifest.json`.
2. Open `Assets/OCRA/Scenes/OCRA_Manufacturing_Warehouse.unity`.
3. Run **OCRA Lab → 2026 Scope Repair → Apply layout, collision, route and wayfinding repair** once.
4. Review the repaired packing cells, save the scene, and test in Play Mode.

The editor command is an in-place scene pass. It removes obsolete floating reach/calibration markers, seats floor markings on the slab, grounds the raised stands, and builds the returns equipment under both existing packing cells. It also attaches the desktop worker controller and disables the unrelated commissioning-carton spawner. It does not rebuild the warehouse or replace the active scene.

Use **OCRA Lab → Build NEW Manufacturing Warehouse** only when creating a fresh baseline. Do not run the baseline builder over an in-progress scene.

## Physical task sequence

The scene represents a manual e-commerce returns station, adapted from documented reverse-logistics practice. The task is not the former repetitive SKU pick-and-put demo.

1. **Receive and identify:** pick one item from the infeed tote and scan the return ID at the barcode terminal.
2. **Inspect:** manually turn the item on the inspection turntable through at least three quarter-turns so multiple faces can be checked.
3. **Weigh:** transfer the item to the digital scale and confirm the reading.
4. **Disposition:** select the physically marked route:
   - **A — Restock:** the existing outfeed tote.
   - **B — Refurbishment:** the `REFURBISHMENT_BIN`.
   - **C — Quarantine:** the `QUARANTINE_BIN`.
5. **Prepare and identify:** contact the tape dispenser, repack/seal the item, and apply a new label at the label-printer output.
6. **Route:** release the item into the selected destination bin. An incomplete cycle returns to the infeed tote and is not counted as a completed cycle.

The return ID scanner, weighing readout, and label application are represented as task interactions, not integrations to vendor hardware or warehouse-management software. The study item is modelled at **0.65 kg**; this is an explicit experimental design assumption, not a published mass for a real returns facility. The project’s 5 kg ceiling remains a scenario parameter, not an OCRA pass/fail threshold or a universal safe-lifting limit.

## Desktop controls

Move with **W/A/S/D**, click inside the Game view once to capture the mouse, then look by moving the mouse (press Escape to release), and use:

| Input | Action |
|---|---|
| `E` | Pick an item; after all stages are complete, place into the selected bin |
| `F` | Move the right hand to the return-ID scanner and confirm scan |
| `R` | Rotate the item by 90° for inspection (repeat at least three times) |
| `Q` | Move the item to the scale, wait for the reading, and return it to the turntable |
| `1` / `2` / `3` | Select grade A / B / C after inspection and weighing |
| `T` | Animate the tape and label application sequence |
| `Left Shift` | Slow / precise walk |
| `C` | Crouch |

There is no in-game instruction paragraph or text-heavy wall board. The sequence is represented by the physical scanner, turntable, scale, tape/label equipment, colour-coded destination bins and work-surface route arrows.

## Quest hand interaction

The Quest path reads the XR Hands joint stream when OpenXR hand tracking is active. The visible glove is built from separate finger-joint segments and follows the tracked palm/finger poses. Pinch distance is used to initiate grasp; tracked palm position and rotation drive the held item and inspection-turn measurement.

When optical hand tracking is unavailable, the code uses Touch-controller grip/trigger values to create a visibly synthetic fallback finger pose. Controller input is **not** represented as measured finger-joint kinematics. Controller buttons are used for task confirmations: trigger at the scanner, menu button while the item is over the scale, primary button while at a disposition bin, and secondary button at the tape dispenser followed by the label-printer output. Release while over the selected destination to complete the cycle.

A physical ring scanner, scale SDK, label printer, WMS connection and motion-capture vendor SDK are not integrated by this code change.

## OCRA study boundary and output

`OCRAWorkCycleRecorder` writes two files under `Application.persistentDataPath/OCRA_WorkCycles`:

- `OCRA_Cycles_*.csv`: completed-cycle time, interval, study condition, item ID and nominal item mass.
- `OCRA_TaskEvents_*.csv`: timestamped reach, grip, scan, inspection-turn, weight, grade, repack/label and placement/cancellation events.

The completion gate requires scan, at least three inspection turns, scale confirmation, one A/B/C disposition and repack/label completion. The event stream provides task timing and sequence data for later ergonomic analysis. The separate motion-capture path must be configured and calibrated for joint/posture analysis.

**This project does not calculate a validated OCRA Index or OCRA Checklist score.** OCRA assessment also requires defensible exposure duration, action frequency, force, awkward posture, stereotypy, recovery and complementary-factor assessment. Use the INAIL method and an appropriately qualified evaluator; do not infer a score from the CSV event count or the 0.65 kg modelling mass alone.

## Scope and validation status

The warehouse remains an engineering reconstruction, not a surveyed digital twin of a named facility. The dimensions, fixture locations and 0.65 kg study item are modelling choices and must be replaced with measured site/task data before making site-specific claims.

Source edits in this branch have been inspected through GitHub. They have **not** been compiled in Unity, opened in the Unity Editor, tested in Play Mode, deployed to a Quest headset, or validated against the laboratory tracking equipment in this environment. Apply the editor command and perform those checks in the project’s target Unity installation before collecting participant data.

## Research and method references

See [Assets/OCRA/REFERENCES.md](Assets/OCRA/REFERENCES.md) for the 2025 reverse-logistics case study, OCRA method references and interpretation limits.
