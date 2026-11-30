# Manual returns inspection, functional test and disposition

## Implemented task

The active Unity task is a repeated reverse-logistics operation. It is not the previous two-item order-consolidation exercise.

### One return cycle
1. Receive one 1.2 kg returned electrical/electromechanical product from the incoming tote.
2. Bilaterally grasp and lift the product onto the existing weighing-scale surface.
3. Rotate the product at least once and visually inspect its housing and visible condition.
4. Confirm the visual inspection.
5. Connect/place the product on the functional-test fixture. The fixture simulates a product-specific functional test and displays a pass/fail indicator.
6. Select a permitted disposition:
   - Restock: only if the functional test passes and severe damage is not present.
   - Rework: permitted for a failed functional test unless severe damage is flagged.
   - Recycle: required for severe damage and permitted for other returns.
7. Pick the product from the inspection surface and place it in the matching output tote.
8. The product follows a supported gravity chute onto the returns roller spur, merges onto the powered transfer conveyor, passes the existing inspection point and is routed to restock, rework staging or recycle.
9. A new product is added to the incoming tote until the 24-product study batch is exhausted.

The pass/fail and severe-damage flags are preassigned experimental scenario inputs. The simulation is not an electrical safety tester and must not be used to diagnose real products.

## Workstation and material flow

- The existing inspection bench and weighing scale are reused.
- The old scanner pedestal and reject tote are disabled because they overlap the new task geometry and are not part of this scenario.
- The two old order-packing cells are disabled at runtime; their saved scene geometry is not deleted.
- The incoming tote is on the operator's left.
- The weighing scale is the inspection surface.
- The test fixture is immediately to the right/rear of the scale.
- Three separate disposition totes sit on the right side of the bench.
- Each output tote has a gravity chute to its powered roller spur. The three spurs merge into the common returns transfer conveyor, which joins the existing powered conveyor at the transfer section.
- Rework has a separate downstream branch and supported staging tote. Recycle uses the existing reject branch. Restock continues on the accepted conveyor route.

## Controls

### Desktop
- WASD: walk
- Mouse: look
- Left Shift: slow walk
- C: crouch
- E: pick / place
- R: rotate the product by 90 degrees while it is on the inspection surface
- I: confirm visual inspection (at least one R rotation is required)
- T: run the functional test
- 1: restock
- 2: rework
- 3: recycle
- P: start/stop the conveyor
- O: emergency stop
- L: reset emergency stop
- F10: queue one explicit commissioning carton for conveyor-only testing
- Esc: release/capture mouse

### Quest controllers
- Right grip: pick / place
- Right A: rotate product while on the inspection surface
- Right B: confirm visual inspection after rotating
- Left A: run the functional test
- Left trigger: restock
- Left B: rework
- Left A after test: recycle (release and press again after the test has completed)
- Conveyor panel: physical start, stop, emergency stop and reset controls

The legacy unrestricted XR hand-grab scripts are disabled while the returns task controller is active, so they cannot bypass the inspection and disposition states.

## OCRA data captured

- Pick start and product identity/mass
- Bilateral grip establishment
- Lift/transfer start
- Manual product reorientation count
- Visual inspection confirmation
- Functional-test connection and pass/fail
- Disposition choice
- Controlled release and total cycle duration
- Sampled left/right hand height, 3D distance from trunk/head proxy, horizontal reach, forward reach and lateral reach

The current monitor does not automatically calculate a validated OCRA Index. Force rating, recovery periods, total daily exposure duration, observed shoulder/elbow/wrist posture and additional factors must be measured and entered from the experimental protocol / calibrated motion-capture observations. The 1.2 kg product mass is a simulation parameter, not an OCRA threshold.

## Current-practice basis

- ASCM / APICS, CSCP 2026 Module 4, “Disposition of Returned Products”: receipt, condition/defect assessment, repair/reuse decisions and downstream disposition.
- Opendock, “How a Reverse Logistics Warehouse Works” (10 June 2026): returns receiving, inspection and routing to resale, refurbishment, vendor return, recycling, liquidation or disposal.
- FHI, “Designing Reverse Logistics Workflows That Don’t Disrupt Forward Fulfillment” (26 February 2026): standard inspection/grading work, disposition rules and defined hand-offs.

See [README.md](../../README.md) and [REFERENCES.md](REFERENCES.md) for the source links.
