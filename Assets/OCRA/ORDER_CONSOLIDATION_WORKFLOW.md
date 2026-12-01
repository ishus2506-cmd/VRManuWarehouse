# Four-carton order consolidation

## One order cycle

1. Four distinct 5 kg cartons are staged, separated, inside the open source tote.
2. The worker picks the cartons one at a time using a bilateral side power-grip.
3. Each carton is lifted clear of the source tote, carried to the output tote, moved above its open top, and lowered vertically into an available slot.
4. A carton is released only when it is supported inside the output tote.
5. The four cartons remain visible in the output tote while the conveyor is stopped.
6. Only after all four cartons are consolidated is one completed outbound parcel queued.
7. P starts/stops the belt only. When the belt is running, the queued parcel enters the existing conveyor route.
8. The source tote is replenished for the next order only when the completed parcel is actually dispatched.

## Desktop controls

- WASD: walk
- Mouse: look
- Left Shift: slow/precise walk
- C: crouch
- E: pick/place
- P: start/stop conveyor only
- O: emergency stop
- L: reset emergency stop
- Esc: release/capture mouse

## Quest interaction

Tracked grip picks the carton and opening the grip releases it only when its collider is fully supported inside the open output tote. The tracked hand pose drives the held carton; it is not attached to an arbitrary scripted camera offset.

## Physical layout

Each packing cell has one open source tote, four separated cartons, and one open output tote with four placement slots. The output tote is open at the operator-facing and conveyor-facing ends. The carton placement path travels above the tote before lowering through its open top, avoiding diagonal movement through the bench or tote walls.

## Conveyor logic

- No carton is spawned by pressing P.
- A completed outbound parcel is queued only after the fourth carton is consolidated.
- If the belt is stopped, the four cartons remain in the output tote and the completed parcel remains queued.
- When the belt starts, one completed parcel enters the existing conveyor path.
- The next four-carton source batch is replenished only after that parcel has been dispatched.

## Assessment

The nominal carton mass is 5 kg. The action recorder captures pick, grip, lift/transfer, placement and release events, carton identity, and cycle timing. Hand height and reach samples are experimental inputs to the OCRA assessment; this project does not claim to calculate a validated OCRA Index automatically.
