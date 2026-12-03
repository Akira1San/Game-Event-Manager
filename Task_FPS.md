# Task: FPS Controls — First-Person Player Loop (Phase 1 of Deus Ex: HR build)

Goal: turn the Event Manager from a top-down shooter into a first-person player controller
suitable for an immersive sim / Deus Ex: Human Revolution-style game. Depends on Tasks 1–3
(parser, runtime, bridge) being code-complete. Moves the camera with the mouse, resolves movement
relative to view direction, and adds crouch/sprint/jump/stance. All player logic is written in the
event language; the bridge supplies the FPS-specific C# that existing words cannot express.

> Related: `TASKS.md` → Task 4 (Top-Down Shooter) already proves movement/shooting exist; this
> task reframes them for first-person and adds stance/camera words.
> Source of truth for language behavior: `DESIGN.md`, `keywords.html`.
> Target engine: Flax 1.13 via C# scripting (`EventManager/EventManager/`).

## Status
- [x] Phase 1 shipped: mouse look, first-person camera mode, `lock cursor`, `FPS_Player.events`
  and 15 unit checks.
- [x] Phase 2 shipped: `Move Relative To Camera`, `crouch` / `stand` / `toggle crouch` with the
  capsule + pace rules and `my Stance`, plus 13 more checks. `FPS_Temp.scene` prepared for the
  play-check (camera parented under the player, controller added, rig flags ticked).
- [x] Phase 3 shipped: `sprint` / `walk` / `toggle sprint` with the `my Stamina` drain/refill and
  the `my Sprinting` mirror (`Runtime/Sprint.cs` + 7 checks). `jump` / `jump strength` / `jump
  again` and `me is on ground` / `me is airborne` were already shipped by Task 7 G4 phase 3, so the
  sheet now gates Space instead of adding a word.
- [x] Deus Ex Phase 2 (augmentations & Praxis) shipped: `Runtime/AugManager.cs` owns the energy
  pool, the cooldowns and the Praxis purse over flat `my Aug_*` variables (no aug name in C#),
  `GameFiles/Player_Augs.events` buys, switches and computes cloak/speed/jump on existing words,
  and `FlaxActions.StepAugs` wires the two data-driven effects (`_Speed`, `_Hide`). 32 new checks.
- [x] Deus Ex Phase 10 shipped: `GameFiles/Consequences.events` (included from `Game.events`) keeps the run's kill / takedown / alarm
  tally in globals, derives `Playstyle`, resets `GhostBonus` / `SmoothOperator` each level and picks `Ending` at mission end;
  `Runtime/Playstyle.cs` is the same thresholds as a pure rule and `GameFiles/MissionNPC.dialog` gates its greeting on the counters.
  No new words. 57 checks; no scene yet, so the editor play-check is open.
- [ ] Still open: the editor play-checks, and FPS Phases 4–5 (ADS/FOV, gunplay, the acceptance scene).

## Context / reuse (already in repo)
- [ ] `Runtime/PhysicsMovement.cs` (Task 12): `MoveSubject`, body modes (Transform/Dynamic/Kinematic/CharacterController), `MaxStepPerTick`, `MoveStep`, ground check, fall-speed decaying — reusable for the FPS body.
- [ ] `Bridge/FlaxActions.cs`: `MoveSubject`, `turn`, `look at`, `face`, `push`, `goto`, `teleport`, `spawn`, `stop moving` — the movement verbs already exist; FPS needs a camera-relative direction resolver and a look input.
- [ ] `Bridge/EventsManager.cs` + `Bridge/EventSheet.cs`: input edges (`IsKeyHeld`, `GetAction`, `MouseScrollDelta`), polled/pushed trigger split, once-per-tick, `me`/`other` routing.
- [ ] `Runtime/EventRuntime.cs`: tick engine (resume waits → pushed queues → polled), `SheetInstance.UsePhysicsMovement` flag, `EventContext.Sheet`.
- [ ] `Bridge/FlaxWorld.cs` (`IEventWorld`): `NameOf`, `HasLineOfSight`, `DistanceToPoint`, `IsTouching`, `Actors` — sight/sound detection already wired.
- [ ] `Runtime/ValueEvaluator.cs` + `Runtime/EventVariables.cs`: `my Stamina`, `my Health`, `my AugEnergy` vars; `add`/`set`/clamps.
- [ ] `Runtime/WeaponMath`/`Weapons.cs` (Task 16): `WeaponClock`, ammo, reload, spread — reusable for gunplay.
- [ ] `.events` files live in `Source/Game/GameFiles/`; scenes under `Content/scenes/`.
- Project target: `EventManager/EventManager/EventManager.flaxproj` (Flax 1.13; see `Docs/FlaxSetup.md`).

## FPS words to add (event language)

These are the *new* trigger/action/condition words this task introduces. Everything else
(move, spawn, send message, play sound, hide/show, bind, anim) is reused unchanged.

### Triggers
- [ ] `when <axis> is moved` — continuous mouse/analog look input (pitch/yaw delta each tick).
- [ ] `when <key> is pressed / held / released` — already exist; FPS uses W/A/S/D + Shift + Ctrl + Space + mouse buttons.
- [x] `when me is on ground` / `when me is airborne` — shipped earlier (Task 7 G4 phase 3) and reused unchanged; `FPS_Player.events` now gates Space on `me is on ground`.

### Actions
- [ ] `set look sensitivity to <n>` / `set look invert <axis> to true` — camera feel knobs (writes globals `LookSensitivity` / `LookInvertX` / `LookInvertY`).
- [ ] `crouch` / `stand` / `toggle crouch` — stance change; shrinks CharacterController height/radius, slows speed.
- [x] `sprint` / `walk` / `toggle sprint` — pace multiplier (`my SprintSpeed`, default 2, floor 1); drains `my Stamina` while moving, refills it walking, falls back to `walk` at 0. An actor with no `my Stamina` sprints for free, and the pool is only managed on a sheet that used a pace word (or ticked `Sprint Stamina`), so a sheet's own stamina counter stays untouched.
- [x] `jump [strength <n>]` / `jump again` — already shipped (Task 7 G4 phase 3, Task 21 Part A); the FPS sheet only needed the ground gate.
- [ ] `aim down sights` / `stop aiming` — FOV zoom + accuracy (writes `my Aiming` flag).
- [ ] `hide cursor` / `show cursor` / `lock cursor` — FPS mouse capture.

### Conditions
- [ ] `my Stance is "stand" / "crouch" / "prone"` — stance read.
- [ ] `my Aiming is true / false` — ADS state read.
- [ ] `my Stamina is higher/lower than <n>` — sprint gate (existing var read).

## Bridge C# to write

- [x] `Runtime/MouseLook.cs` (pure): yaw/pitch accumulation from mouse delta, pitch clamp (±89°), yaw wrap, sensitivity/invert applied, per tick. Unit tested. (Shipped under this name instead of `FPSLook.cs`.)
- [x] `EventsManager.UpdateFirstPersonCamera()`: reads this frame's mouse movement each tick — `Input.MousePositionDelta` while the pointer is free, `Input.MouseMoveRelative` while it is captured (Flax zeroes the absolute delta by recentring the mouse, so the relative channel is the one that still carries the hand), with the `Mouse X`/`Mouse Y` axes as the fallback — applies yaw to `me.Orientation` (world Y only) and pitch to the player's own camera child (`LocalOrientation`, local X). The mode lives in `CameraState` (`FirstPerson`), so it releases/absorbs the other camera rigs like they do; the child camera is found with `FlaxWorld.FindCameraUnder`. Enabled by the `First Person` tick box on the player's `EventSheet` (not a per-sheet instance field in FlaxActions).
- [x] `Bridge/FlaxActions` direction override: with `MoveRelativeToCamera` on the sheet, `move forward/back/left/right` resolve from the player's camera heading flattened to XZ (`Runtime/CameraRelative.cs`), not the actor's facing; `up`/`down`, `move toward`, `face` and `look at` stay actor-relative. A player with no camera child warns once and falls back to the facing.
- [x] `crouch` / `stand` / `toggle crouch` in `Bridge/FlaxActions`: `Runtime/Stance.cs` keeps the rules (55% capsule height with a 20 cm floor, 0.5× pace, half-the-lost-height sink), the bridge resizes the `CharacterController`, sinks the actor so the feet and the camera child move correctly, writes `my Stance` and leaves the sheet's speed words untouched. An actor with no controller still crouches (head only).
- [x] `Bridge/FlaxActions.Sprint/Walk()`: `SetPace` flips `SheetInstance.Pace` and mirrors `my Sprinting`; `PaceSpeedFactor` applies it next to the crouch factor, so a crouched sprint is 1×. `StepSprint` runs once per tick over every sheet: 50/s drained while sprinting **and** moving (position delta, so tick order cannot skew it), 16/s refilled otherwise up to `my MaxStamina` (default 100), forced back to `walk` at 0. A sheet is skipped unless its first pace word claimed the pool (`SheetInstance.UsesPace`) or its `EventSheet` ticked `Sprint Stamina` — TK_Player's hand-written `my Stamina` is left alone — and a sheet with no `my Stamina` is skipped as well.
- [x] Reuse (controller half): `GameFiles/FPS_Controls.events` is the input half written once — W/A/S/D at `my Pace`, Shift `sprint`/`walk`, Ctrl `crouch`/`stand`, Space `jump` behind `me is on ground`, Escape `toggle cursor lock` — and `FPS_Player.events` is now its own feel (`my Pace`, `my SprintSpeed`, `my Stamina`, `lock cursor`) plus `include "FPS_Controls"`. The new `include` line splices a GameFiles sheet's events in at that position (`Events/ProgramIncludes.cs`, expanded once every file parses), so a second first-person character needs three setup lines and the include instead of a copy of the controller; tests cover ordering, double includes, loops and a missing file.
- [x] `Bridge/FlaxActions.Jump(strength)`: shipped earlier exactly as described here — CharacterController fall-speed write, dynamic `LinearVelocity.Y`, scripted `JumpStep` arc for a bodyless actor; refused while airborne except `jump again`; default 350 cm/s.
- [ ] `Bridge/FlaxActions.AimDownSights()` / `StopAiming()`: writes `my Aiming`, narrows camera FOV (or moves camera closer) and reduces weapon spread while active.

## Files to create / edit
- [x] `Source/Game/GameFiles/FPS_Player.events` — the first-person player sheet (capture + move + run gate + jump; crouch/ADS/shoot pending Phases 2–4).
- [ ] `Source/Game/GameFiles/FPS_Gun.events` (optional, reuses `TK_Bullet.events` pattern) — bullet fired from camera center, muzzle flash, damage on hit.
- [ ] `Content/scenes/FPS_Test.scene` — player actor with `EventSheet → FPS_Player.events`, camera as child, floor + crates + one enemy, `EventsManager` on scene-root `Game`.
- [x] `Source/Game/Runtime/MouseLook.cs` (pure) + unit tests (paths corrected: there is no `Events/Runtime`).
- [x] `Source/Game/Runtime/CameraState.cs` — first-person mode beside follow / at / aim / free.
- [x] `Source/Game/Bridge/EventsManager.cs` — the per-tick look rig; `Source/Game/Bridge/FlaxWorld.cs` — the player's own camera lookup.
- [x] `Crouch/Stand` (Phase 2: `Runtime/Stance.cs` + the bridge handler).
- [x] `Source/Game/Runtime/Sprint.cs` (pure) + the `Sprint/Walk` bridge branch (Phase 3).
- [ ] `AimDownSights` branch (Phase 4).
- [ ] `WordRegistry.cs` — register the new trigger/action/condition entries with examples.
- [ ] `EventParser.cs` — accept the new verb shapes + `set look sensitivity` / `set look invert`.
- [ ] `keywords.html` — add rows for new words.

## FPS phase plan

The Deus Ex track further down numbers its own phases
(`# Phase 2` … `# Phase 10`) and is a separate plan.

### FPS Phase 1 — Camera + look (mouse look)
- [x] `MouseLook.cs` pure rules + unit tests (yaw/pitch clamp, yaw wrap, sensitivity/invert, zero delta).
- [x] Look rig in the bridge: this frame's mouse movement each tick (relative channel while captured), yaw on player Y, pitch on the camera child; `lock cursor` / `unlock cursor` / `toggle cursor lock` (`Screen.CursorLock`, with the toggle for a single key that flips capture), with the drawn cursor suppressed while captured and the pointer always restored on stop.
- [x] `when <axis> is moved` — **deliberately not shipped**: look is continuous state, and a pushed trigger per mouse tick would be noise; the rig polls the delta each tick, which is the project's model.
- [x] `FPS_Player.events`: `when game starts → lock cursor` (plus WASD, a Shift run gate, Space jump and Escape → `toggle cursor lock`, so the pointer is handed back and recaptured on alternate presses).
- [ ] Editor check: look around with the mouse, cursor locked, pitch clamped. (Needs a camera parented under the player with `First Person` ticked.)

### FPS Phase 2 — Camera-relative movement + stance
- [x] `MoveRelativeToCamera` opt-in flag on `SheetInstance` (like `UsePhysicsMovement`), ticked by a new `EventSheet` box; no new word.
- [x] Move direction resolves from the camera forward/right when the flag is set; strafing never touches the actor's rotation.
- [x] `crouch` / `stand` / `toggle crouch` actions + `my Stance` (text) condition; capsule height shrink, actor sink and 0.5× speed clamp.
- [x] `FPS_Player.events`: W/A/S/D → `move ... speed my Pace`; `Left Ctrl` held → `crouch` / `stand`; `Left Shift` → sprint.
- [ ] Editor check: WASD moves relative to where you're looking; crouch lowers the camera/collider. (Run `Content/scenes/FPS_Temp.scene`: it now has the camera parented under the player at eye height, a `CharacterController` on the player, and `First Person` / `Use Physics Movement` / `Move Relative To Camera` ticked.)

### FPS Phase 3 — Sprint/stamina + jump
- [x] `sprint` / `walk` actions; stamina drain/regenerate loop; `my Stamina` gate blocks sprint at 0.
  The drain is per second and only while moving, and the bridge forces `walk` at 0 rather than
  leaving a sprint the sheet believes is still on.
- [x] `jump [strength <n>]` action + `me is on ground` / `me is airborne` conditions: both already
  shipped, so this phase reuses them; `FPS_Player.events` gates Space on `me is on ground`.
- [x] `FPS_Player.events`: Shift → `sprint` / `walk`, one `my Pace` for every move word,
  `my SprintSpeed 1.75` (240 → 420, the feel the old `RunSpeed` block had), Space gated on the
  ground. HUD binds are deliberately not in the sheet: `FPS_Temp.scene` has no UI, and a `bind`
  to a missing label would warn on every load.
- [ ] Editor check: sprint drains stamina, jump only when grounded, no double jump.

### FPS Phase 4 — Aim down sights + gunplay
- [ ] `aim down sights` / `stop aiming` + `my Aiming` condition; FOV zoom + spread reduction.
- [ ] `FPS_Player.events`: Right Mouse held → ADS; Left Mouse → spawn bullet from camera center + `play sound "shot"`.
- [ ] Reuse `TK_Bullet.events` damage-on-contact; `send message "hit"` to nearest enemy.
- [ ] Editor check: ADS zooms, hip vs aimed spread feel different, shooting damages enemy.

### FPS Phase 5 — Acceptance scene
- [ ] `FPS_Test.scene`: floor, cover crates, one `Enemy` (reuse `Enemy.events` hurt-on-contact), `SpawnPoint`, `EventsManager` on root.
- [ ] Play: move, look, crouch, sprint, jump, shoot, kill enemy, see feedback.
- [ ] File any vocabulary friction to `DESIGN.md §9`.

## Done-when (acceptance)
- [ ] Mouse look works: yaw rotates the player, pitch rotates the camera child, pitch clamped, sensitivity/invert knobs change feel.
- [ ] WASD moves relative to camera view; strafing does not rotate the actor.
- [ ] Crouch lowers camera + collider and slows pace; sprint drains `my Stamina` and blocks at 0.
- [ ] Jump works only while `me is on ground`, no chained jumps while holding the key.
- [ ] Aim down sights zooms/narrows spread; firing spawns a bullet from camera center that damages an enemy.
- [ ] All new unit tests green; Flax module build 0 errors; editor play-check in `FPS_Test.scene` clean.

## Risks / open questions
- [x] Flax 1.13 `Input` API for raw mouse delta vs action-mapped axes: `Input.MousePositionDelta` is zero while `Screen.CursorLock = Locked` because the engine recentres the pointer at the end of each input update and caches that centre as the previous position. `Input.MouseMoveRelative` (`Action<Float2>`, sent before the recentre) carries the relative movement, and `Input.GetAxis("Mouse X"/"Mouse Y")` is evaluated before the recentre too (delta × the mapping's sensitivity), so the look rig reads the relative event and divides the axis fallback back down to pixels.
- [ ] Camera-as-child-of-player: pitch rotation must not roll the player; verify the pivot node is a separate child actor so only its local pitch changes.
- [ ] CharacterController height shrink on crouch may intersect the floor; clamp the minimum height or accept a small crouch offset.
- [ ] `move forward` currently resolves from actor facing (DESIGN §5); the camera-relative override is opt-in via `MoveRelativeToCamera` so existing top-down sheets are unchanged.
- [ ] `hide cursor`/`lock cursor`: Flax cursor API surface to confirm (`Input.SetMouseCursorVisible`, cursor lock mode).
- [ ] Note vocabulary friction in `DESIGN.md §9` (e.g. wanting `move relative to camera` as a word instead of a flag).

## Session log hook
- [ ] When parts land, add a line to `Session Log.md` (date, "Task_FPS.md — Phase N", files touched).
- [ ] Update `TASKS.md` to reference `Task_FPS.md` as the FPS build track.

---

# Phase 2 — Augmentations & Praxis (core Deus Ex identity)

Goal: active augs (cloak, speed, jump, wall-punch, taser), passive augs (health, recoil, hacking),
an energy pool, and Praxis points to unlock/upgrade. **No new language keywords.** All aug state
lives in flat per-actor variables (`my Praxis`, `my Aug_Cloak`, `my Aug_Cloak_Active`, `my
Aug_Cloak_Cooldown`, `my AugEnergy`) manipulated with existing `set` / `add` / `when <var> changes`
words. A generic C# `AugManager` reads those variables each tick and applies effects — no aug names
hardcoded in C#.

Depends on Phase 1 (FPS controls) and Task 3 (variables + runtime).

### Variable naming convention (events-side, no new words)

| Variable | Meaning |
|---|---|
| `my Praxis` | Spendable unlock currency |
| `my Aug_<Name>` | Aug level (0 = locked) |
| `my Aug_<Name>_Active` | Active flag (true/false) |
| `my Aug_<Name>_Cooldown` | Seconds remaining before reactivation |
| `my AugEnergy` | Energy pool (0–100) |
| `my Pace`, `my JumpPower` | Computed from aug levels |

### Example events sheet (pure existing words)

```text
# --- Player_Augs.events ---

when me appears
  set my Praxis to 0
  set my Aug_Cloak to 0
  set my Aug_Cloak_Active to false
  set my Aug_Cloak_Cooldown to 0
  set my AugEnergy to 100
  set my Aug_Speed to 0
  set my BaseSpeed to 45
  set my Pace to 45
  set my JumpPower to 350

# Toggle cloak (F key) — unlocked, energy, not on cooldown
when F is pressed
  my Aug_Cloak is higher than 0
  my Aug_Cloak_Cooldown is 0
  my AugEnergy is higher than 10
  unless my Aug_Cloak_Active is true
  set my Aug_Cloak_Active to true

when F is pressed
  my Aug_Cloak_Active is true
  set my Aug_Cloak_Active to false

# Visual: hide/show while cloaked
when my Aug_Cloak_Active becomes true
  hide me

when my Aug_Cloak_Active becomes false
  show me

# Energy drain while any aug is active
when every 0.1 seconds
  my Aug_Cloak_Active is true
  my AugEnergy is higher than 0
  add -1 to my AugEnergy

when every 0.1 seconds
  my Aug_Speed_Active is true
  my AugEnergy is higher than 0
  add -1 to my AugEnergy

# Auto-deactivate at 0 energy
when my AugEnergy becomes 0
  my Aug_Cloak_Active is true
  set my Aug_Cloak_Active to false

when my AugEnergy becomes 0
  my Aug_Speed_Active is true
  set my Aug_Speed_Active to false

# Cooldown tick
when every 0.1 seconds
  my Aug_Cloak_Cooldown is higher than 0
  add -0.1 to my Aug_Cloak_Cooldown
  my Aug_Cloak_Cooldown is lower than 0
  set my Aug_Cloak_Cooldown to 0

# Speed aug computes pace from its level
when my Aug_Speed changes
  set my Pace to my BaseSpeed * (1 + my Aug_Speed * 0.5)

# Jump aug computes jump power from its level
when my Aug_Jump changes
  set my JumpPower to 350 + my Aug_Jump * 100

# Unlock aug with Praxis
when 1 is pressed
  my Praxis is higher than 5
  my Aug_Cloak is 0
  add -5 to my Praxis
  set my Aug_Cloak to 1
```

### New words
- [x] None — all aug logic uses existing `set` / `add` / `when <var> changes` / `hide` / `show` / `move` / `jump`. Nothing was added to `WordRegistry.cs`, `EventParser.cs` or `keywords.html`.

### Bridge C# (generic, no aug names hardcoded)
- [x] `Runtime/AugManager.cs` (pure, unit tested): reads any `my Aug_*` / `my Aug_*_Active` / `my AugEnergy` / `my Praxis` variables through a resolver delegate; drains energy per tick for each active `Aug_*_Active`; auto-writes `false` to that active flag when energy hits 0; ticks cooldowns down. Knows nothing about "Cloak", "Speed", or "Jump" by name. It discovers its augs from the variable names (`Aug_` and not a `_Active` / `_Cooldown` / `_Drain` / `_Speed` / `_Hide` suffix), so `Aug_AnythingAtAll` behaves exactly like `Aug_Cloak`. Also shipped: an optional `_Drain` per aug (default 10/s), pool refill at 4/s with nothing on (`my AugEnergyRegen` overrides, 0 disables), the 10-energy activation floor, `TryActivate` / `CanActivate` / `Deactivate`, `TrySpendPraxis` / `TryUnlock`, and a refusal that writes back `false` for a flag a sheet set while the aug is locked, cooling down or under the floor — the rules hold even when a sheet forgets a gate.
- [x] `Bridge/FlaxActions.Step()`: `StepAugs(dt)` gives every actor that carries aug variables one cached `AugManager`, ticks it each frame and applies the two effects off variable names alone — `my Aug_<Name>_Speed` multiplies every `move` through the existing `PaceSpeedFactor` (beside stance and sprint), and `my Aug_<Name>_Hide` sets the actor's model draw modes to none while the aug is on (cloak without `hide me`: the actor stays active, so its body, sheet and camera child keep working). Managers and hidden models are dropped when the scene goes away.
  - Which effects an aug has is its variables' business, not C#'s: a sheet that only computes `my Pace` itself (as `Player_Augs.events` does) never sets `_Speed`, so the two routes cannot double-count.
- [x] `WordRegistry.cs` + `EventParser.cs`: **no changes needed.**
- [x] `keywords.html`: **no changes needed.**

### Files
- [x] `Source/Game/GameFiles/Player_Augs.events` — full aug sheet (example above), deliberately without the example's `when every 0.1 seconds` drain and cooldown loops: the manager owns those. Ships Praxis purchases (1 Cloak, 2 Speed, 3 Jump, 4 Cloak level 2), F toggles Cloak, G toggles Speed, the passive Jump level raises `my JumpPower` (350 + 100 per level) and the Speed level raises `my Pace` from `my BaseSpeed`. It is pulled into `FPS_Player.events` with `include "Player_Augs"`, and `FPS_Controls.events` now jumps with `jump strength my JumpPower`.
- [x] `Source/Game/Runtime/AugManager.cs` — generic pure logic, unit tested.
- [x] Unit tests (`Tests/Domains/AugTests.cs`): energy drain to 0 auto-deactivates; cooldown ticks down; generic name resolution (no hardcoded aug names); Praxis spend blocked when insufficient; plus two active augs draining their own rates, the activation floor, a locked aug, compound `_Speed` multipliers, `_Hide`, and the shipped sheet played headlessly (start values, pace from the Speed aug on and off, `my JumpPower` from the Jump level, the sheet's own 12/s cloak drain).

### Done-when
- [x] Praxis earned → spent → aug level rises (all in `.events`, no C# unlock gating).
- [x] Activate cloak → player hidden; energy drains continuously; deactivates at 0 energy.
- [x] Speed aug raises `my Pace`; movement reads the new pace.
- [x] Jump aug raises `my JumpPower`; `jump strength my JumpPower` uses the bonus.
- [x] Cooldown blocks reactivation until it reaches 0.
- [x] All new unit tests green (32 new checks, 3263 passed / 3 failed — the 3 are the pre-existing `RpgDataTests` sheet checks); Flax module build 0 errors; no new keywords added.
- [ ] Editor check: run `Content/scenes/FPS_Temp.scene` (its player already plays `FPS_Player.events`, which includes the aug sheet) — 1/2/3/4 spend Praxis and raise a level, F cloaks (the Body model disappears, the pool drops 12/s, it switches itself off at 0), G raises the walk speed and drains, Space jumps higher after a Jump level. Nothing was played.

---

# Phase 3 — Stealth, Detection & Cover

Goal: Deus Ex: HR's four enemy alert states (normal / suspicious / alarmed / hostile), shared
awareness so one guard spotting the player puts others on alert, line-of-sight + sound detection,
shadow/light visibility, cover snap/peek/blind-fire, takedowns (lethal/non-lethal), body dragging
and hiding. Reuses Task 7 (`sees`/`stops seeing`/`near`) and Task 16 Part B (sound bus).

**No new event-language keywords.** Alert state lives as an ordinary per-enemy variable (`my mode` =
`normal`/`suspicious`/`alarmed`/`hostile`), manipulated with existing `set` / `add` / `when <var>
changes` words. A generic C# `AwarenessRegistry` owns shared state that is awkward to do per-actor:
the Last Known Player Position (LKP) that all enemies can investigate, and zone alert levels. The
registry writes to ordinary global variables (`LastKnownPlayerX/Y/Z`, `ZoneAlert`) that `.events`
sheets read — no enemy names hardcoded in C#.

Depends on Phase 1 + Phase 2 (cloak reduces sight radius).

**Status (2026-12-02): Parts A–E shipped.** The sheets and scenes are named with an `_fps`
` suffix — `Guard_fps.events`, `Player_Stealth_fps.events`, `Stealth_Test_fps.scene` — so the
older `Guard.events` draft that other scenes play is untouched and no actor name-matches the
wrong file. New: `Runtime/AwarenessRegistry.cs` (pure `Awareness`), `Runtime/StealthSystem.cs`,
`Bridge/AwarenessRegistry.cs` (the `Game`-actor component plus the one **Stealth Aware** box on
`EventSheet`), `Bridge/CoverCamera.cs`, the two sheets, the scene and 62 checks in
`Tests/Domains/StealthTests.cs`. No keyword was added; the editor play-check is still open.

### Review (2026-12-02) — the draft, audited against the shipped tree; nothing is built yet

The goal holds. Most of the draft's *shapes* do not: three of its verbs would not parse, its example
sheet writes a coordinate no word can read, and the six "bridge verbs" it wants (`SnapToCover`,
`PeekLeft`, `BlindFire`, `PerformTakedown`, `DragBody`, `HideBodyIn`) would each need a keyword —
which this phase forbids. What the tree does give is the state machine (`my mode` + `set` +
`when … changes`), an enter/exit sight edge with a *live* distance, a sound bus, a broadcast
message, `teleport` / `hide` / `parent`, and the takedown seam `Consequences.events` already
documents. Work is ordered **Part A** (alert states + shared last-known position) → **B** (hearing
& suspicion) → **C** (shadow screen) → **D** (cover, takedown, bodies) → **E** (scene + tests).

| The draft said | What the tree has | Where it goes instead |
|---|---|---|
| `goto LastKnownPlayerX,Y,Z` | `goto` takes an actor, `there` (the player's last click) or `nearest player`; no coordinate form exists | a **beacon actor** the registry moves; guards say `goto LastKnown` |
| `set my LastSeenX to PlayerX` | the only coordinate reads are `my aim x` / `my aim z` (last ground pick) and `my camera position` (text) | the registry owns the LKP; no guard sheet writes a number |
| `send message "spotted" to all` | `to all` is not a target; `to all players` is players only; a bare `send message` is the broadcast | `send message "spotted"` |
| `when me sees Player by 10` | names match exactly; `player` is the alias that means every player actor (`NameMatches`) | write `player` |
| registry keeps "per-enemy alert state keyed by name" | that state is `my mode` on the sheet; a C# copy would be a second source of truth | registry keeps only what events cannot: LKP + zone levels |
| `Tick(dt)` decays suspicion | `when every 0.5 seconds` + `add 0.5 to my SuspicionTimer` already decays a sheet | decay stays in the sheet |
| `StealthSystem` "reads `my Stance` or a lighting sample" | Flax exposes no light probe to this bridge, and stance is the *player's*, not the guard's | shadow is an authored zone (tag + `my ShadowRadius`); the factors are pure math |
| `PeekLeft/Right` shifts "camera + aim" | a shot leaves the body (`spawn Bullet at me offset 30`), never the camera | camera-only peek, driven by `my Peek`; the aim offset is parked |
| blind fire with an accuracy penalty | firing already ignores LOS, and there is no spread/aim term in the language | blind fire works as shipped; the penalty is parked |
| `PerformTakedown` / `DragBody` / `HideBodyIn` | a takedown is a message (`Consequences.events` documents it); drag is `parent`; hide is `hide` | events-only, in `Player_Stealth.events` |

**Already shipped — do not rebuild:** `sees` / `stops seeing` (enter/exit edges, `by my
SightDistance` read live every poll by `TriggerRange`) · `me hears "gunshot" by n` off the
`SoundBus`, and a spawned bullet emits `"gunshot"` (`SpawnSoundName`) · a bare `send message`
reaching every sheet · `teleport`, `hide` (an inactive actor leaves `World.Actors()`, so `sees`
cannot see it), `parent` / `unparent`, `grab` · `crouch` + `my Stance` · `debug sight <n>` for
tuning · `my Conscious` and the `"takedown"` message `Consequences.events` already counts.

#### Part A — alert states + shared last-known position

- `GameFiles/Guard.events` (rewrite; the shipped file is the old `state patrol/chase/attack` draft)
  — four `my mode` values, `my Conscious` gating every block, patrol, `when me sees player by my
  SightDistance` → `hostile` + `send message "spotted"`, the message → `suspicious` only while
  `normal` (it reaches the sender too), lost sight → `alarmed` → search → `suspicious` → `normal`.
- `Runtime/AwarenessRegistry.cs` (pure, unit tested): the LKP (x/y/z), its age, and zone levels;
  `ReportSighting`, `Tick(now)`, `ZoneLevel(zone)`, and a mode→rank map (`normal` 0 … `hostile` 3).
- `Bridge/AwarenessRegistry.cs` (thin, on the scene-root `Game` actor): each tick reads every
  registered sheet's `my mode` and `my Zone`, reports the player's position while any of them is
  `alarmed`/`hostile`, and writes the globals `LastKnownPlayerX/Y/Z`, `LastKnownPlayerAge`,
  `ZoneAlert` and `ZoneAlert_<Zone>`; it also moves the one actor assigned to its `Point` field to
  the LKP (a designer-assigned reference, never a hardcoded name).
- `EventSheet.cs`: **one new tick box, `Stealth Aware`**, registering the sheet's actor with the
  registry (the `SprintStamina` / `Constrain X` precedent). Without it the registry would have to
  guess which sheets are enemies, and C# may not name actors.

#### Part B — hearing & suspicion (same sheet)

- `when me hears "gunshot" by my Hearing` → `suspicious`; a `when every 0.5 seconds` block adds to
  `my SuspicionTimer` and drops back to `normal` at 5 s; entering `suspicious`/`alarmed` resets it
  in the same block that sets the mode, so the edges cannot disagree.

#### Part C — shadow screen

- `Runtime/StealthSystem.cs` (pure): `SightRadius(base, inShadow, crouched, shadowFactor,
  crouchFactor)` and `InShadow(...)` over the authored zones; clamps, defaults, unit tested.
- The registry component does the sampling: actors tagged `shadow` are zones, each reading its own
  `my ShadowRadius` (150 default); it writes the *player's* `my InShadow`, then each registered
  guard's `my SightDistance` from a base it cached at registration (`my BaseSightDistance`, else
  the guard's first `SightDistance`). The guard's `sees … by my SightDistance` line does not change,
  and a guard with no box keeps its typed value — no silent infinite sight.

#### Part D — cover, takedown, bodies (events only)

- `GameFiles/Player_Stealth.events`: snap (`my InCover is 0` + `me is near CoverA by 120` +
  `teleport me to CoverA` + `crouch` + `set my InCover to 1`), release, `my Peek` −1/0/1 from two
  held keys, takedown (`send message "takedown" to nearest Guard` + `play anim`), drag
  (`parent Body to me`), hide (`unparent Body`, `teleport Body to Dumpster`, `hide Body`,
  `send message "body_hidden"`).
- `Bridge/CoverCamera.cs` (on the player): slides the first-person camera child along its local
  right axis from `my Peek`, eased, and back to centre when `my InCover` is 0. No word, and — see
  the table — no aim shift.
- The guard's half: `when message "takedown" arrives` → `set my Conscious to 0`, `stop moving`,
  `set my mode to "down"`, `hide me`; the player's sheet spawns the `Body` corpse stand-in, so
  `when me sees Body by 6` (and the dumpster that hides it) need no names beyond the one actor.

#### Part E — `Content/scenes/Stealth_Test.scene` + tests

- Scene: two guards (shared awareness), a patrol route, a `shadow` zone, three cover spots, a
  dumpster, a `Body` template, the player with `FPS_Player` + `Player_Stealth`.
- Tests (headless, `Tests/Domains/StealthTests.cs`): LKP recorded and ageing; sight → `hostile` and
  the broadcast puts the ally on `suspicious`; a gunshot inside the radius does the same and one
  outside does not; 5 s of silence decays to `normal`; body found → `alarmed` → `suspicious` →
  `normal`; shadow/crouch narrow the radius and two shadow zones union; a takedown sets `Conscious`
  and stops the guard; a hidden body cannot be seen; cover snaps (`teleport` + `crouch` + flag);
  the peek offset returns to zero; scene JSON holds every actor/box the sheets name; no keyword was
  added.

#### Decisions to confirm before Go

1. Shadow zones as **tagged point actors with `my ShadowRadius`** (no light probe), written into
   the player's `my InShadow` by the registry component.
2. The registry as a **`Game`-actor component plus one `Stealth Aware` box**, rather than
   `EventsManager` auto-registering by file name.
3. Peek moves the **camera only**; the blind-fire accuracy penalty and the aim offset stay parked.

> The original draft checklists below are kept for reference; the Review above is the job order
> and supersedes them where the two disagree.

### Deus Ex alert states (modeled as `my mode` values)

| State | Events-side variable | Behavior |
|---|---|---|
| `normal` | `set my mode to "normal"` | Patrol or idle |
| `suspicious` | `set my mode to "suspicious"` | Brief sighting/noise; investigating, decays back to normal |
| `alarmed` | `set my mode to "alarmed"` | Confirmed disturbance; searching aggressively |
| `hostile` | `set my mode to "hostile"` | Player confirmed; opens fire, pursues, runs to alarm |

### Shared awareness via `AwarenessRegistry` (generic C# blackboard)

| Global variable | Written by | Read by |
|---|---|---|
| `LastKnownPlayerX` / `Y` / `Z` | `AwarenessRegistry.ReportSighting` | Enemy sheets: `goto` / `move toward` the LKP |
| `LastKnownPlayerTime` | Registry | Enemy sheets: check how stale the info is |
| `ZoneAlert` | `AwarenessRegistry.SetZoneAlert` | All enemy sheets in zone |

The registry is registered/unregistered per enemy by `EventsManager` on sheet start/destroy. It knows
nothing about specific enemy names.

### Example `.events` — four-state guard brain (existing words only)

```text
# --- Guard.events (shared by all guards) ---

when me appears
  set my mode to "normal"
  set my SuspicionTimer to 0
  goto random Waypoint

when me arrives at Waypoint
  wait random 0.5 to 2 seconds
  goto random Waypoint

# Saw player directly → Hostile, broadcast to allies
when me sees Player by 10
  set my mode to "hostile"
  set my LastSeenX to PlayerX
  set my LastSeenY to PlayerY
  set my LastSeenZ to PlayerZ
  send message "spotted" to all

# Ally shouted spotted → Suspicious, investigate shared LKP
when message "spotted" arrives
  my mode is "normal"
  set my mode to "suspicious"
  set my SuspicionTimer to 0

# Heard gunshot nearby → Suspicious
when me hears "gunshot" by 15
  my mode is "normal"
  set my mode to "suspicious"
  set my SuspicionTimer to 0

# Suspicious: look around, decay to normal after ~5s
when every 0.5 seconds
  my mode is "suspicious"
  add 0.5 to my SuspicionTimer
  turn left degrees 30
  my SuspicionTimer is higher than 5
  set my mode to "normal"

# Alarmed: found body / door opened → search LKP
when message "body_found" arrives
  set my mode to "alarmed"
  goto LastKnownPlayerX,Y,Z   # if exposed as target; otherwise move toward stored LKP vars
  wait 3 seconds
  my mode is "alarmed"
  set my mode to "suspicious"

# Hostile: pursue and shoot
when every 0.2 seconds
  my mode is "hostile"
  goto Player
  me is near Player by 1.5
  send message "hurt" to Player

# Lost player while hostile → search last known position
when me stops seeing Player by 10
  my mode is "hostile"
  set my mode to "alarmed"
  goto LastKnownPlayerX,Y,Z
```

### New words
- [ ] None — alert states use `set my mode to "<state>"` with existing words.

### Bridge C# (generic, no hardcoded states)
- [ ] `Runtime/AwarenessRegistry.cs` (pure, unit tested): shared blackboard. Tracks Last Known Player
  Position (X/Y/Z + timestamp), per-enemy alert state (keyed by enemy name, stored in variables),
  and optional zone alert levels. `ReportSighting(enemyName, position)`, `ReportSound(position,
  radius)`, `SetZoneAlert(zoneName, level)`, `Tick(dt)` for suspicious→normal decay. Exposes
  `GetLastKnownPosition()` and `GetZoneAlert(zoneName)`. Writes results into ordinary global
  variables (`LastKnownPlayerX/Y/Z`, `ZoneAlert`) via a variable writer delegate.
- [ ] `Bridge/EventsManager.cs`: calls `AwarenessRegistry.RegisterEnemy(actorName)` on sheet start
  and `UnregisterEnemy` on `OnDestroy` (generic — no names hardcoded).
- [ ] `Bridge/FlaxActions.Step()`: calls `AwarenessRegistry.Tick(dt)` each frame so suspicion
  decays continuously.
- [ ] `Runtime/StealthSystem.cs` (pure): per-NPC sight radius narrows in dark / widens in light
  (reads `my Stance` or lighting sample; applies to `sees` distance).
- [ ] `Runtime/CoverSystem.cs`: raycast from cover point to find valid cover surfaces; snap player
  to socket; peek offsets.
- [ ] `Bridge/FlaxActions`: `SnapToCover` / `UnsnapCover`; `PeekLeft/Right/Center` (camera offset +
  aim ray from peek position); `BlindFire` (accuracy penalty); `PerformTakedown` (anim + damage or
  sleep + `my Conscious = false`); `DragBody` (parent body to player, move together);
  `HideBodyIn` (move into container, disable collision, disable sight/sound).
- [ ] `WordRegistry.cs` + `EventParser.cs`: **no changes needed.**
- [ ] `keywords.html`: **no changes needed.**

### Files
- [ ] `Source/Game/GameFiles/Guard.events` — four-state alert brain (example above).
- [ ] `Source/Game/GameFiles/Player_Stealth.events` — cover snap/peek, takedown, body drag/hide.
- [ ] `Source/Game/Runtime/AwarenessRegistry.cs` — generic pure logic, unit tested.
- [ ] `Content/scenes/Stealth_Test.scene` — guard patrol route, dark/light patches, cover crates,
  dumpster, player, two guards (to test shared awareness).
- [ ] Unit tests: LKP updated on sighting; sound radius makes enemies suspicious; suspicion decays
  to normal; zone alert raises all enemies in zone; generic name resolution (no hardcoded names).

### Done-when
- [x] Guard patrols (`normal`), spots player (`hostile`), broadcasts `spotted` to allies.
- [x] Ally goes `suspicious` and investigates Last Known Player Position.
- [x] Suspicion decays back to `normal` after ~5s with no confirmation.
- [x] Gunshot within radius puts nearby guards `suspicious`.
- [x] Body found → `alarmed` → search LKP → `suspicious` → `normal`.
- [x] Player in shadow (and crouched) is detected later than in light — `my SightDistance`
  narrowed by `StealthSystem`.
- [x] Snap to cover → peek shifts the camera; blind fire needs no LOS (the shipped bullet never asks
  for one). The aim offset and an accuracy penalty are parked (§9).
- [x] Non-lethal takedown puts guard to sleep; body can be dragged into dumpster and hidden.
- [x] All new unit tests green; Flax module build 0 errors; no new keywords added.
- [ ] Editor play-check in `Stealth_Test_fps.scene` (nothing was played).

---

# Phase 4 — Dialogue & Branching Conversations

Goal: Deus Ex's talk layer — and the proof that Task 50's dialogue is already enough for it.
Everything this phase was going to add as words exists elsewhere: Task 35 shipped the presentation,
Task 50 owns the `.dialog` format, the runner, `talk to` / `when dialogue ends` **and the two tags an
immersive-sim conversation needs** (`@if` for gates, `@voice` for lines). This phase therefore adds no
dialogue vocabulary at all. It authors the conversation, wires it into a scene, and files anything that
turns out to be missing back into Tasks 35 / 50 rather than into a second set of words here.

Depends on Phase 1 + Phase 2 (aug levels as `my` values), Task 35 (dialogue nodes), Task 50 (`.dialog`).

### Already shipped — do not re-specify

| Need | Word / file | Shipped in |
|---|---|---|
| typewriter line, click to skip | `type text "<text>" into <thing> speed <n>`, `when text finishes` | Task 35A |
| portrait and speaker | `set portrait of <thing> to "<sprite>"`, `set speaker to "<name>"` | Task 35B |
| numbered choices, which one was picked | `show choice "<text>"`, `when choice picked`, `my picked choice` | Task 35C |
| history | `add to backlog "<text>"` (rows from Task 34) | Task 35D |
| close the panel | `clear dialogue` | Task 35 |
| start a conversation, hear it end | `talk to "<name>"`, `when dialogue ends` | Task 50 |
| the conversation body | `*.dialog`: `== node ==`, text lines, `> text -> target`, `-> target`, `@label` / `@speed` / `@speaker` / `@portrait` / `@flag` | Task 50 |
| gate a line or a choice | `@if <condition>`, `> <text> if <condition> -> <target>` | Task 50 |
| voice-over per line | `@voice <name>` in `.dialog`; the shipped `play sound` in a hand-written sheet | Task 50 |

### Why there is nothing left to add

- **Aug gates:** Phase 2 exposes an augmentation's level as `my <aug> Level`, so a gate is
  `@if my LegsAug Level is higher than 0` — the shipped comparison, not a new `if player has aug`.
- **Disposition:** an NPC's attitude is an ordinary `my <npc>Disposition` value. `.events` writes it
  with the shipped `set my ... to` / `add ... to my ...`; `.dialog` reads it in `@if`. No store class,
  no new word.
- **Voice:** a line's clip is `@voice` in `.dialog` (one channel: a new line, a skip or the close cuts
  the previous clip). A line typed by hand in a sheet keeps using `play sound`.

If a gate or a clip turns out to need something these cannot express, the change belongs in Task 50's
tag set — with its audit — not in this file.

### Bridge C#

Nothing new. Task 50's `Runtime/DialogueRunner.cs` plus its `PlayVoiceNode` is the whole runtime path;
this phase only feeds Phase 2's aug values and Phase 7's quest flags into gate expressions.

### Files

- [ ] `Source/Game/GameFiles/Innkeeper.dialog` — the shipped `Innkeeper.events` conversation as a
      `.dialog` file, plus one aug-gated choice, one disposition-gated line and `@voice` on every node.
- [ ] `Source/Game/GameFiles/NPC_Talk.events` — `talk to "Innkeeper"` on approach, `when dialogue ends`
      to hand control back, and `add 1 to my InnkeeperDisposition` after the rent branch.
- [ ] `Content/scenes/Dialogue_Test.scene` — NPC actor, panel with label / portrait / choice buttons.
- [ ] Unit tests: an aug-locked choice is absent until the aug is bought; a disposition-gated line is
      skipped below its floor; `@voice` plays once per line and is cut by a skip; and Task 50's
      equivalence check still holds with `@if` and `@voice` in the file — `Innkeeper.dialog` compiles to
      the nodes `Innkeeper.events` runs.

### Done-when

- [ ] Talk to the NPC → panel, portrait, typewriter line and choices appear (Task 35 words, untouched).
- [ ] Picking a choice jumps the node and reaches a line no other choice reaches.
- [ ] An aug-locked choice is absent until the aug is bought, and a disposition-gated line appears only
      above its floor — both without a single new word on the sheet.
- [ ] Each voiced line plays once and is cut by a skip or the close; the backlog lists the conversation.
- [ ] `Innkeeper.dialog` + `talk to "Innkeeper"` and `Innkeeper.events` play the same conversation.

---

# Phase 5 — Hacking, Lockpicking & Security

Goal: give the player ways to bypass security — hacking terminals, picking locks, disabling
cameras/turrets/alarms/laser grids — with **no new keywords** and **no forced minigame**. Hacking is
a menu of composable styles so a project picks what fits: stat-check, keycode, hold-to-hack,
QTE/sequence, whack-a-node, lockpicking, breach-protocol/pipe puzzles, and (optional rich tier)
Deus Ex-style node capture. Everything builds on shipped words (progress bars, TextBox, grids,
tweens, timers, clicks, `touches`, `sees`, `face`, `spawn`, `send message`); only the optional rich
tiers need small generic C# helpers (no hardcoded names).

Reuses Task 15 (UI binds/progress/sliders/textbox), Task 15 D (tweens), Task 34 (grid UI), Task 7
(sight/`sees`), Task 3 (variables/runtime).

Depends on Phase 1 + Phase 2 (hacking aug reduces detection) + Phase 3 (cameras/alarms via the
alert registry).

### Review (2026-12-02) — the draft, audited against the shipped tree; Parts A + B are in

Work is ordered **Part A** (hacking) → **B** (lockpicking) → **C** (security: camera cone, lasers,
turret, alarm panel) → **D** (axial lock, optional) → **E** (`Security_Test.scene`). **A, B and C
have shipped**, and D and E have shipped with them, so Phase 5 is closed. Every row below is a draft shape that does not parse, with what
the tree actually has:

| The draft said | What the tree has | Where the shipped sheet went |
|---|---|---|
| `when HackButton is held` | no held *button* trigger; `when every <n> seconds` + `<key> is held` | `Hacking.events` "hold" |
| `when KeypadBox is submitted` | `when <thing> submits` (shipped Task 15 C) | `Hacking.events` "code" |
| `text of X is not "v"` | it *is* a condition now, but the refusal gates on the flag the accept block wrote | `Hacking.events` "code" |
| `set DoorLocked to false` | booleans are 1/0 in this tree | `VaultLocked` / `SideDoorLocked` |
| `set progress of X to <sum>` | the progress node takes one value, no expression | "nodes" adds 16 to `my HackFill` |
| one key opens *and* runs the hack | one tick, so a block meets its own now-open gate | F engages, H works |
| `raise alarm` / `when alarm is raised` | `send message "alarm"` — the seam Phase 10 reads | Phase 5 Part C |
| Phase 3's `AwarenessRegistry` | not built; Part C must not depend on it | Phase 5 Part C |
| `SecurityCamera` optional | cone FOV is not expressible (`sees` is a ray, no angle) | Phase 5 Part C |

The Tier-2/Tier-3 rich tiers (breach-protocol pipes and `PipeSolver`, the Deus Ex `HackingGame`
node capture, beam/mirror routing, the analog `Lockpick.cs`) stay parked in `DESIGN.md §9`: each
needs a data file or a solver, and none of them is a keyword.

## The tiered hack menu

| Tier | Hack type | Feel | Events-only? | Needs C#? |
|---|---|---|---|---|
| **T1** | **Stat check** | RPG roll: `HackLevel` vs difficulty | ✅ | — |
| **T1** | **Keycode / password** | type digits into a box | ✅ | — |
| **T1** | **Hold-to-hack** | hold button, progress bar fills | ✅ | — |
| **T1** | **QTE / rhythm / sequence** | press keys in order within time | ✅ | — |
| **T1** | **Whack-a-node** | click lit nodes fast | ✅ | — |
| **T1** | **Lockpicking** | hold in sweet spot / rotate pick | ✅ | optional analog feel |
| **T2** | **Breach protocol / pipe puzzle** | grid + rotate/connect tiles | ⚠️ light logic | optional solver |
| **T3** | **Node capture** (Deus Ex) | capture network before detection | ❌ | yes — `HackingGame` graph |
| **T3** | **Beam / mirror routing** | route a laser via mirrors | ❌ | yes — raycast |

The designer writes one `Hacking.events` sheet and picks a tier — no new keywords, no lock-in.

## Tier 1 — events-only examples

### Stat check (RPG-style, zero minigame)

```text
# --- Hacking.events ---
when Terminal is clicked
  my HackLevel is higher than my HackDifficulty
  show text "Access granted."
  set DoorLocked to false

when Terminal is clicked
  my HackLevel is lower than my HackDifficulty
  chance 40%
  show text "Brute-forced."
  set DoorLocked to false

when Terminal is clicked
  show text "Access denied."
```

### Keycode / password

```text
when KeypadBox is submitted
  text of KeypadBox is "1234"
  set DoorLocked to false
  play sound "unlock.wav"
  hide HackPanel

when KeypadBox is submitted
  text of KeypadBox is not "1234"
  play sound "denied.wav"
```

### Hold-to-hack

```text
when HackButton is held
  set progress of HackBar to my HackProgress
  add 2 to my HackProgress

when HackButton is released
  set my HackProgress to 0
  set progress of HackBar to 0

when my HackProgress becomes 100
  show text "Hacked."
  set DoorLocked to false
```

## Lockpicking (requested)

Model it as a **sweet-spot QTE**: a pick rotates around a circle; a hidden sweet spot (random per
lock) grants progress while the player holds within tolerance; outside tolerance stalls/regresses.
The simplest form is events-only — an oscillating bar the player holds inside a green zone. An
analog “feel the sweet spot” version wants a tiny C# `Lockpick` helper (distance-to-sweet-spot
per tick), but that’s optional.

Events-only rhythm form:
```text
when LockpickBar is held
  set progress of PickBar to my PickProgress
  add 1 to my PickProgress

when my PickProgress becomes 100
  set DoorLocked to false
  play sound "click.wav"
```

## Axis constraints x / y / z (requested)

Useful for lockpicking (rotate around z), hacking terminals (align camera to one axis), or any
positioning that must stay on one axis. Exposed as an **opt-in flag per actor** (like
`UsePhysicsMovement`), no new word:

- `constrain x` / `constrain y` / `constrain z` — freeze movement along that axis.
- `stay on axis <axis>` — keep the actor’s other two axes fixed while letting it slide on the
  chosen one.

Implement as a C# `AxisConstraint` primitive read by the move bridge (generic, no names hardcoded).
Events can gate on `my ConstraintX is true` etc.

## Tier 2 — events + grid UI (light logic)

### Breach protocol / pipe circuit puzzle (BioShock-style)

A grid of rotatable pipe/circuit tiles; the player rotates tiles to connect a source to a
destination.

**Events-only (verify a known solution):** each tile stores its rotation in a variable
(`my Pipe1Rot`, `my Pipe2Rot`, …); when the player submits, compare each to the solution values:
```text
when Submit is clicked
  my Pipe1Rot is 90
  my Pipe2Rot is 180
  my Pipe3Rot is 90
  set DoorLocked to false
```
Rotate a tile by clicking it (`tween` rotate +90° per click, wraps at 360°). Uses Task 34 grid +
Task 15 D tween. No solver — the designer knows the solution.

**Full connectivity solver (optional C#):** a `PipeSolver` reads the grid graph each tick, does a
flood-fill from source to destination, and sets `my PuzzleSolved` when a path exists. Generic over
grid size, no hardcoded tiles. Only needed if you want free-form puzzles instead of fixed ones.

## Tier 3 — optional rich tier (generic C# data-driven helpers)

- **Node capture (Deus Ex):** `Runtime/HackingGame.cs` — a node graph (capture nodes, detection
  paths, datastores) loaded from a data file; capture race + detection timer. No node names
  hardcoded. Only if you want the full Deus Ex minigame.
- **Beam / mirror routing:** reuse the `SecurityCamera` raycast to trace a laser through mirrors.

## Security — what’s already covered

- **Alarm system:** global `Alarm` var + `send message` (Phase 3 alert registry). `raise alarm` →
  `set Alarm to true`; `when alarm is raised` → `when Alarm becomes true`.
- **Laser grids:** `when me touches LaserGrid → damage` + `hide LaserGrid` to deactivate.
- **Turrets:** turret sheet `when me sees Player by X → face Player → spawn Bullet` (TK4 gunner
  pattern); `when me stops seeing Player → stop moving`.
- **Security cameras:** cone-FOV detection is **not** expressible in events (`sees` is distance +
  raycast, no cone angle). One generic C# `SecurityCamera` helper (cone angle + range + LOS +
  detection meter) feeds `AwarenessRegistry.ReportSighting` → alarm. Everything else (disable via
  flag, alarm raise) is events.

## New words
- [ ] None — every hack type above composes from shipped words. `HackingGame`, `SecurityCamera`,
  `PipeSolver`, `Lockpick` (optional analog feel) and `AxisConstraint` are generic C# primitives,
  not new event-language words.

## Bridge C# (only what truly needs it)
- [x] `Runtime/SecurityCone.cs` (pure: the angle, the range, the meter rate) +
  `Bridge/SecurityCamera.cs` (thin: one transform, one raycast, one global) — cone FOV + range + LOS
  + detection meter. It does **not** feed Phase 3's `AwarenessRegistry` (unbuilt and not needed):
  the component writes `CameraDetection` and the sheet turns a full meter into ``send message
  "alarm"``. No camera name is hardcoded; a corridor camera and a room camera are two components.
- [ ] Optional: `Runtime/HackingGame.cs` — data-driven node graph for the Deus Ex capture-race
  minigame.
- [ ] Optional: `Runtime/PipeSolver.cs` — flood-fill connectivity over a grid of rotatable tiles.
- [ ] Optional: `Runtime/Lockpick.cs` — analog sweet-spot distance per tick (feel).
- [x] `Runtime/AxisConstraint.cs` (pure flags + heading projection) and three `EventSheet` tick boxes (**Constrain X / Y / Z**) read by `MoveSubject`: a ticked axis is dropped from the move heading, a heading that was entirely along a frozen axis stands still instead of sliding, and the flags are mirrored as `my ConstraintX` / `my ConstraintY` / `my ConstraintZ` (1 frozen). There is no `constrain x` / `stay on axis <axis>` word — Phase 5 allows no new keywords, so the box is the whole interface. Warps (`teleport`, `spawn`, a `goto`'s final snap) and `push` still move a frozen actor, because they are not walking.
- [ ] `Bridge/EventsManager.cs`: register cameras/hacking terminals/lasers/turrets as actors with
  `EventSheet`s so their sheets gate on `touches`/`sees`/`submitted` (existing triggers).
- [ ] `Runtime/StealthSystem.cs`, `Runtime/CoverSystem.cs`, `Runtime/AwarenessRegistry.cs`: untouched
  (Phase 3 owns alert states; cameras feed the registry).
- [ ] `WordRegistry.cs` + `EventParser.cs`: **no changes needed.**
- [ ] `keywords.html`: **no changes needed.** (Existing `hovered`, `clicked`, `set progress of`,
  `set tooltip of`, `show`/`hide`, `set text of` already documented.)

## Files
- [x] `Content/scenes/Security_Test.scene` — the FPS rig (`FPS_Player` under a CharacterController at the corridor's south end) plus a `security ui` canvas: the three status labels, the four panel buttons (`LaserSwitch`, `AlarmPanel`, `CameraSwitch`, `TurretPanel`), the hack status/bar/code box and its six node buttons, and the two lockpick bars; in the world a tagged `LaserGrid` with a trigger collider across the corridor, `SecurityCam` with the component, `Turret`, `HackTerminal`, `SideDoor`, and the two slabs. Groups are tags (`laser`, `lockpick`, `hack`, `code`, `nodes`) because `show group` reads `HasTag`. The player plays `FPS_Security.events`, which includes `FPS_Player` + `Security` and hides the two slabs on their flags — the shared `FPS_Player` is untouched, so `FPS_Temp` keeps working with no alarm label to warn about.
- [x] `Source/Game/GameFiles/Hacking.events` — one sheet on the terminal actor, five styles picked by `my Style`: stat (a `HackLevel` roll with a 40% brute force), code (the keypad pattern), hold (`when every 0.05 seconds` + `H is held`), sequence (1-2-3-4 on a clock) and whack-a-node (six `clicked` blocks + a trace timer).
- [x] `Source/Game/GameFiles/Lockpick.events` — the sweet-spot sheet: a swept marker, a `random 12 to 88` spot per open, `my PickTolerance` as the difficulty, +2 inside and -1 outside.
- [x] `Source/Game/GameFiles/Security.events` — the security set on the player's sheet: `when me touches LaserGrid` → `damage me by 25 fire` + `send message "alarm"`, a one-way `LaserSwitch` cut, the `AlarmPanel`, the camera kill switch (`CamerasLive` 0, meter cleared), the turret cut-off (`TurretDisabled`) and `when CameraDetection becomes 100` → the same alarm. Every panel is one-way, because a click is tested against every block on its tick.
- [x] Unit tests (A + B): stat-check grants and denies; keycode match/mismatch; hold fills, decays and reaches 100; the QTE order and its clock; six nodes fill the bar and unlock; the trace resets; one terminal out of reach opens nothing; the lockpick rolls inside its range, turns inside the band, scrapes outside it, flips at both ends and stops when R puts it away.
- [x] Unit tests (C): the cone (ahead/behind, the 35° edge, the range edge, a zero forward, a body on the lens), the wall as a separate answer, the meter's fill/drain/clamp and its zero-time step, the laser's typed hit and one burn per crossing, the cut grid staying cut, the panel's one alarm and its quiet second press, the meter's edge alarming once, two alarms being one, the kill switch clearing the meter, and `TurretDisabled` gating `Turret.events` without that sheet naming a panel.
- [x] Unit tests (E): the scene is valid JSON, it names every actor the Phase 5 sheets say out loud (the panels and three status labels, the terminal, bar, code box and six nodes, the door, the two pick bars, the two slabs), `laser` / `lockpick` / `hack` / `code` / `nodes` are all tagged for `show group`, the camera carries `Game.SecurityCamera`, the grid's collider is a trigger, the player is flagged first-person + physics + camera-relative, each actor points at its Phase 5 sheet, and the shared `FPS_Player` still carries no security include.
- [x] Unit tests (D): the three boxes are independent bits and ticked-none is free movement, a letter that is not an axis freezes nothing, each frozen axis drops only its own component (a diagonal keeps what it may travel, a climb still works on a Z-locked rail), a fully frozen heading reports a stop, the mirror names are `ConstraintX/Y/Z`, a sheet starts free, the freeze survives a hot-reload swap, the bridge projects before any body mode, and no keyword was added.
- [ ] Pipe-solution compare passes (parked with the Tier-2 tiers).
- [x] SecurityTest scene: camera detection fills meter → alarm; disable camera stops it; turret
  fires on lock; laser grid damages on touch. (Authored and checked as JSON against the sheets — the
  scene has not been played in the editor; `DESIGN.md §9` records why that is still a real gap.)

## Done-when
- [x] Stat-check, keycode, hold-to-hack, QTE and whack-a-node all work with no new keywords.
- [x] Lockpick sweet-spot grants access (events-only rhythm form verified).
- [x] Axis constraint holds walking movement to the unfrozen axes (`Constrain X/Y/Z` boxes), `my ConstraintX is 1` reads it, and no new word was needed.
- [ ] Pipe puzzle solution compare unlocks a door; optional flood-fill solver works.
- [x] Camera cone-FOV detection → alarm; disable camera stops it (`SecurityCamera` + `Security.events`).
- [x] Laser grid damages on touch; switch deactivates it.
- [x] All new unit tests green (3676 passed, the same 5 pre-existing failures); Flax module build 0 errors; no new keywords added.

---

# Phase 6 — Grid Inventory, Economy & Vendors

Goal: grid/Tetris inventory, weapon slots, ammo types, consumables, credits, buy/sell vendors,
crafting. The bag stays the store and the grid becomes a 2-D view of it; the shipped Task 34 bag
window is extended rather than replaced.

Depends on Phase 1 + `Tasks_2.md` Task 37 (items, bag & equipment) + Task 34 Parts A–E (grid words
and the bag window). Work is ordered **Part A → G**; each part is shippable and checked on its own,
and Parts A–B need no scene or bridge work at all.

### Review (2026-11-29) — the draft, audited against the shipped tree

Half of the first draft is already shipped under the bag / grid / equip / weapon words, and two
more rows are not words at all. The audit below is the reason this phase is now split into parts:
each part is either "finish an existing system" or "add exactly one new thing", and each can land,
be tested and be checked alone.

| Need | Shipped today | Where |
|---|---|---|
| put an item in the bag | `add <thing> to my bag` | Task 37 D2-A |
| take one out | `remove <thing> from my bag` | Task 37 D2-A |
| do I own one | `my bag has <thing>` | Task 37 D2-A |
| how many | **missing** — `my bag count of <thing>` is parked in `DESIGN.md §9` | — |
| a grid on screen | `fill grid <thing> from my bag`, `set slot <n> of grid <thing> to / empty`, `clear grid`, `when slot <n> of grid <thing> is clicked`, `set tooltip of …` | Task 34 Parts B/E |
| open / close the window | `show group inventory` / `hide group inventory` | Task 34 Parts C/E |
| wear / remove | `equip <thing>`, `equip Ring 2`, `unequip`, `drop`; the slot comes from `<Base>Slot` in `ItemData.events` (`ring` → `my RingSlot`) | Task 37 D2-B / F9 |
| current weapon + ammo | `set weapon to`, `weapon is`, `set ammo`, `add … to ammo`, `my Ammo`, `reload` | Task 16 Part C |
| a currency | an ordinary variable — `set my Credits to 50` and `add 25 to my Credits` already parse; `Resources.events` can also declare `Credits` as a resource for `enough Credits for …` | Tasks 2 / 27 |
| item data | `ItemData.events` rows (`Slot`, `Damage`, `Armor`, `ItemLevel`) read through the shared `DataTable` (F10) | Task 9 E7 / F10 |
| loot | `spawn item from "Loot" at me`, `roll "Rare" from "BossLoot"` | Task 37 F6 |

**Dropped from the draft, not built:**

- `my inventory has <thing>` — duplicate of `my bag has <thing>`.
- `set my Credits to <n>` / `add <n> to my Credits` — plain variable writes, no word to add.
- `show inventory` / `hide inventory` — duplicate of `show group inventory` / `hide group inventory`.
- `when <vendor> is traded with` — too coarse to mean anything before a trade exists. A vendor
  opens on `when Vendor is clicked` (or `talk to "Vendor"` + `when dialogue ends`) and shows its
  panel with `show group vendor`; the existing triggers already say "the player is trading".
- `unequip slot <n>` — `unequip` already empties the slot variable, and `equip` already swaps.

**One spelling, one store:** the bag stays *the* store and keeps its name. No `my inventory …`
alias is added — `my inventory count of X` would be a second spelling of the same read.

**The genuine gaps, and the only new vocabulary in this phase:** a bag count value, 2-D cell
placement / slot-indexed removal, `buy` / `sell`, `combine`, and (only if a game asks) a numbered
weapon hotbar. Drag-to-move is **not** in scope: `when dragged` / `when dropped` are parked, and
Task 34 Part E already plays the bag with click-to-select. The grid moves items by
click-a-slot-then-click-a-target-slot, using the shipped `when slot <n> of grid … is clicked`.

### Words this phase adds (complete list)

| Part | Word | Shape |
|---|---|---|
| A | `my bag count of <thing>` | value; 0 for an item not carried |
| B | `add <thing> to my inventory [at <x>,<y>]` | action; no point = first free cells |
| B | `remove <thing> from my inventory slot <n>` | action; frees the item's cells |
| D | `buy <thing> [for <n> credits]` | action; no price = the vendor's `Buy` |
| D | `sell <thing> [for <n> credits]` | action; no price = the vendor's `Sell` |
| E | `combine <thing> with <thing> [into <thing>]` | action; output from the recipe unless named |

Everything else in Parts C–F is `.events` content, data files and bridge painting.

### Part A — Bag counts & item footprints (data + one value word)
- [x] `my bag count of <thing>` — registry row, parser shape, evaluator read beside `my bag has`;
      case-insensitive, stacks counted, unknown item reads 0. This closes the parked
      `DESIGN.md §9` "Bag counts in text" item instead of adding a parallel inventory read.
      Shipped as `EventRuntime.BagCount` over a bag keyed case-insensitively, so `my bag has
      sword`, `my bag count of sword` and `remove sword from my bag` are one stack (the first
      spelling a stack was added under stays its displayed name), and the count compares like any
      other number — `my bag count of Potion is higher than 2` joins its subject in
      `Conditions.SetSubject` exactly the way the value parser does.
- [x] `ItemData.events` gains three fields per base, in the same `<Base><Field>` style and through
      the same loader: `<Base>Width`, `<Base>Height` (default 1×1) and `<Base>MaxStack` (default 1).
      An item with no base row is 1×1 and does not stack, so hand-authored props keep working.
      The three fields clamp at 1, so a row cannot author an undrawable item; the shipped Sword
      is 1×2 and the ring/amulet stay 1×1.
- [x] Tests: count reads the stack number after `add` / `remove`, an uncarried item reads 0, a
      bare `my bag count of` with no item is a friendly parse error, defaults hold for a base-less
      item. (`InventoryTests.cs`, 17 checks — casing agreement and the comparison included.)
- [x] No bridge, no scene: build + tests green is the whole check. `keywords.html` gained its
      row here too, because the word-audit test refuses a registry word with no row and the
      backlog list is pinned.

### Part B — The grid model and the two placement words (pure runtime + parser)
- [x] `Runtime/GridInventory.cs` (pure, unit tested): a W×H occupancy map per actor, an item's
      `Width`/`Height` from `ItemData.events`, `TryPlace(name, x, y)`, `TryAutoPlace(name)`
      (row-major first fit), `RemoveAt(cellIndex)`, `RemoveOne(name)`, `CountOf(name)`, stacking up
      to `MaxStack`, and a per-cell view for the painter. Overlap, bounds and a full bag are
      refusals, never exceptions. Shipped as `GridInventory` / `GridItem` / `GridRefusal` with
      `LastRefusal` + `GridRefusal.Describe` for the one warning; cells are 0-based in the model
      and 1-based in the words. `ItemData.Footprint` is the single place a missing base becomes
      1×1 / MaxStack 1.
- [x] Words: `add <thing> to my inventory [at <x>,<y>]` and
      `remove <thing> from my inventory slot <n>`; a refusal warns once with the reason (no room /
      cell taken / nothing there) and changes nothing. Parser + registry rows. `at` takes
      `2,3` or `2, 3` (the lexer has no comma token, so the point is one word or two) and the point
      must be a cell, not a variable. Grids live per actor in `EventRuntime.InventoryOf` at
      `InventoryWidth` × `InventoryHeight` (8×5 defaults, read once when the grid is made, and
      without a read-before-set warning when the project never sets them).
- [x] The bag stays the truth and the grid is a view of it, at one seam: `EventRuntime.BagAdd`
      auto-places as it counts and `TakeBagItem` takes the same instance back out, so
      `add … to my bag`, `add … to my inventory`, `remove … from my bag`,
      `remove … from my inventory slot <n>`, `equip`, `drop` and a load all keep the two equal
      without a sheet writing a second line. A refused `add … to my inventory` adds nothing to the
      bag either; a bag add the grid has no room for still carries the item (the bag is never
      refused) and warns once, so the cells catch up when one frees.
- [x] Save hand-off: `save game` records bag stacks but not grid coordinates. Decided **re-derive
      by auto-place on load** (see the note in Phase 8): `TryAutoPlace` is row-major and stacking-
      first precisely so the same bag in gives the same cells out, and `ForgetInventory(owner)` is
      the hook a load calls before re-placing.
- [x] Tests: overlap rejected, out of bounds rejected, auto-place first fit, a 2×2 item consumes
      four cells, stack splits at `MaxStack`, removal frees exactly those cells, count agrees with
      Part A's word. (`InventoryTests.cs`, 22 checks: the model, both parser shapes, both friendly
      errors, the bag/grid agreement, a taken point, a wrong slot and the 8×5 default.)

> **Phase 6 Part B decision — the grid follows the bag in the runtime, not in sheets
> (2026-11-29):** a bag write places and a bag take removes, inside `EventRuntime`, because a view
> a sheet has to remember to repaint is a view that silently drifts. Only an actor that paints a
> grid — or a player, whose window always exists — pays for the placement, so an enemy or NPC
> pickup stays one dictionary write. Part C's pickup blocks
> therefore write only `add <thing> to my bag`; a deliberate cell (`at <x>,<y>`, a click move)
> goes through `add … to my inventory` / `TryPlace`, and the bag add behind it does not place a
> second time. A full grid never refuses a pickup — the item is carried and one warning says it is
> not shown yet — so capacity lives in the grid the player can see, not in a refusal that loses
> loot. The same rule answers a load: Phase 8 stores bag stacks only, then `ClearBag` +
> `ForgetInventory` + `BagAdd` (auto-placing as it goes), or `RebuildInventory`, which drops the
> old cells and auto-places the restored bag in sorted name order. No sheet and no save file ever
> holds a cell.

### Part C — Grid UI, `Inventory.events` and the test scene (bridge + content)
- [x] `Bridge/FlaxActions`: the grid paints from `GridInventory` on the authored slot actors —
      a multi-cell item tints its covered slots (same picture, dimmed, no second label), and the
      icon goes through the same loose texture path as `fill grid`, so tooltips and selection stay
      authored words. `GridManager.CellsOf` turns a grid into one slot per cell (row by row) and
      `GridSlot.Covered` marks the cells a 2×2 item covers. The block is named by the
      `InventoryGrid` global (default `InventoryGrid`), painted on every change and on a scene load.
      An item bigger than the authored block still goes through `SetGrid`'s warning, which names
      the block and the next slot to add.
- [x] Moving an item is click-then-click: `hold inventory slot <n>` stores the cell in
      `my HeldCell` (read back as a number, 0 when nothing is held) and
      `move held item to slot <n>` calls `GridInventory.Move` and clears it. A refusal warns once
      and keeps holding, so a mistyped click cannot lose the item; a successful move never touches
      the bag. No drag word — that stays parked. A 2-D block answers a click on a *blank* cell
      (`GridManager.CellsAuthored`), because a blank cell is where a move lands; a bag grid still
      needs text in the cell, exactly as before.
- [x] `Source/Game/GameFiles/Inventory.events` — open on I, `hide group bag`, the 40-cell
      held-cell move (two triggers per slot: move when holding, hold when not), pickup blocks for
      the two crates (`CrateLong` = 1×2 Sword, `CrateWide` = 2×2 Crate base in `ItemData.events`),
      and the credits / bag-text labels. No `fill grid BagGrid from my bag` line: the block paints
      itself from the grid, and two painters on one block would fight.
- [x] `Content/scenes/Inventory_Test.scene` — the bag scene re-authored: an 8×5 block (40 slots,
      each with a `Label` and an `Icon`), the `BagPanel` tagged `bag`, two loot crates
      (`CrateLong`, `CrateWide`), `ItemsLabel`, `CreditsLabel` and the player. Built from
      `UI_Bag.scene` by script, so every node is a serialised shape the editor already writes; ids,
      parents and offsets were checked (144 nodes, no dangling `ParentID`), but the scene has
      **not been opened in the editor**, so its layout and click routing are unverified.
- [ ] Editor check: pick up a 2×2 crate item, watch it cover four cells, click-move it to a free
      corner, try an occupied corner and get a refusal. (Needs the editor: this part was built and
      unit-tested headlessly, so the painted cells and clicks are the one thing left to look at.)

> **Phase 6 Part C decision — one block, one painter (2026-11-29):** the 2-D inventory owns the
> block named by the `InventoryGrid` global, which defaults to **`InventoryGrid`** rather than
> `BagGrid`, because `BagGrid` is already the flat stack list that `fill grid … from my bag` paints
> in `Bag.events`. Two names, one owner each: a scene that loads both sheets shows a stack list
> and a 2-D grid without either overwriting the other, and a project that wants a single bag window
> drops `Bag.events` and keeps the 2-D block.
> The ownership is enforced, not just written down: `fill grid … from my bag`,
> `set slot … of grid …` and `clear grid` on a 2-D block warn once and change nothing, because the
> next bag change would repaint the block anyway — a silent overwrite is exactly the failure this
> rule exists to prevent. The check lives in `GridManager.CellsAuthored`, the same flag that makes
> a blank cell answer a click, so "this block belongs to the inventory" is one fact in one place.

### Part D — Credits and vendors (one word pair, one data file)
- [x] `ItemData.events` gains `<Base>Value` (the default price, clamped at 0); `VendorData.events`
      is rows of `Buy` / `Sell` / optional `Stock` through the shared `DataTable`
      (`Runtime/VendorData.cs`, loaded beside `ItemData` on load and on hot reload), so a price is
      data, not a number in a sheet. A row that writes no `Stock` is unlimited; `Stock 0` is an
      empty shelf. Shipped rows price Sword and Crate, with the crate at `Stock 1` so an empty
      shelf is visible in the example. What is left of a shelf is remembered per runtime and keyed
      to `VendorData.Version`, so a hot reload of the data file restocks the vendor instead of
      leaving it sold out.
- [x] `buy <thing> [for <n> credits]` / `sell <thing> [for <n> credits]`: the pool is `my Credits`
      (a `CurrencyName` global defaulting to `Credits` if a project renames it, read without a
      read-before-set warning), the price is the line's `for`, else the row's `Buy` / `Sell`, else
      the base's `Value`. `buy` refuses when the pool is short, when the shelf is empty, or when
      the grid has no room — nothing is paid — and places the item with Part B's auto-place;
      `sell` takes one carried item (bag stack and grid cell) and pays. `for` accepts `for 120` and
      `for 120 credits`; a price is a literal, because a world-dependent price belongs in data.
- [x] `Source/Game/GameFiles/Vendor.events` — open on `when Vendor is clicked` +
      `me is near Vendor by 3`, `show group vendor`, one buy and one sell button per row, and
      `set text of CreditsLabel to my Credits` after each trade (a `bind` would work too, but the
      label reads a computed pool, so the explicit write is the honest one).
- [x] Tests: the four parse shapes plus three friendly errors, buy deducts exactly and adds the
      item, short credits refuses with no change, sell pays and removes one (cells included), a
      data price is used when `for` is absent, an explicit `for` overrides it, `Stock 1` sells one
      and then refuses, an item with no price anywhere names that instead of paying nothing.
      (`InventoryTests.cs`, 12 checks, plus `Vendor.events` parses as written.)
- [x] Explicitly **no** `when … is traded with` trigger and **no** credits word: both already have
      a shipped spelling (`when … is clicked` / `talk to`, and `add` / `set` on a variable).

### Part E — Crafting (one word, one recipe table)
- [x] `RecipeData.events` — `<Row>With`, optional `<Row>Count` (how many of the row's own item,
      1 when left out), `<Row>Output`, optional `<Row>OutputCount`, loaded through `DataTable`
      (`Runtime/RecipeData.cs`, loaded beside `ItemData` and `VendorData` on load and on hot
      reload). A row is named by its first ingredient, so `RingWith "Amulet"` + `RingOutput
      "Crate"` is `combine Ring with Amulet`, and the shipped rows also use `Count` (two swords and
      a ring make an amulet).
- [x] `combine <thing> with <thing> [into <thing>]`: consumes one of each input — or the row's
      `Count` of the first — from the bag and its cells, auto-places the output, refuses when an
      input is missing or there is no room, and warns once. Room is checked on a copy of the grid
      (`GridInventory.Copy`), so a refusal leaves every item in exactly the cells it was in and
      needs no restore path. The bare form reads the recipe's `Output`; a named `into` has to match
      it — a mismatch warns once and changes nothing, rather than inventing a second recipe.
- [x] `Inventory.events` gains the craft block (`when K is pressed` → `combine Ring with Amulet
      into Crate`) and the recipe list (`RecipeList`, authored with Task 34's list words; its rows
      are scene actors, so a scene without them still gets the model); results that are consumables
      stay ordinary items.
- [x] Tests: recipe hit consumes exactly one of each input and adds the output, a missing input
      leaves everything untouched, an unknown pair refuses, a 2×2 output needs its four cells.
      (`InventoryTests.cs`; `Count`, the `into` match and mismatch, the "names the partner it does
      want" message and warn-once are covered too, and `RecipeData.events` parses as written.)

### Part F — Weapon slots, ammo types & consumables (a decision part, mostly reuse)
- [x] Weapon slots: the hotbar is the one variable `equip` already writes — `my WeaponSlot`, from
      the item's `<Base>Slot`, selected by `set weapon to my WeaponSlot` on the key. Neither
      `my Weapon1`…`my Weapon4` nor `equip in slot <n>` was added: the bag/grid is already the
      store that holds every weapon, and the Part C scene authors no weapon buttons, so the
      authored shape never proved clumsy. One wart fixed on the way: `EquippedInSlot` read
      `my <Slot>Slot` through `GetLocal` before anything was worn, so the first `equip` warned
      "read before it was ever set" — an unworn slot now reads empty. Recorded in `DESIGN.md §9`.
- [x] Ammo types: kept as they are — per weapon and per actor (`my <Weapon>Ammo`, seeded from
      `<Weapon>Ammo` in `WeaponData.events`) — and closed as **no change**. A shared
      `<Weapon>AmmoType` pool would make two players' pickups share one magazine and no shipped
      sheet buys ammo by calibre, so `WeaponData.events` gains no field nothing reads. Recorded in
      `DESIGN.md §9`.
- [x] Consumables: closed as **no change** — `my bag has Potion` → `remove Potion from my bag` →
      `add 20 to my Health` is the whole feature and the gate is the refusal. `use <thing>` was not
      added speculatively. Recorded in `DESIGN.md §9`.
- [x] Tests: `equip Sword` then `set weapon to my WeaponSlot` switches `my Weapon`; the pistol and
      the shotgun keep separate counts through two shots and a weapon switch; the sword holds no
      rounds so the ammo gate skips it; the potion block heals once and then changes nothing.
      (`InventoryTests.cs`.)

### Part G — Docs, keywords and the acceptance sweep
- [x] `keywords.html` rows for the three words left in D/E — `buy`, `sell` and `combine`, shipped
      with their examples in Parts D/E, with nothing for the dropped `when … is traded with`
      trigger or a credits word — plus Part A's `my bag count of <thing>` row and Parts B/C's four
      inventory rows. The audit test parses every printed example, so all eight Phase 6 shapes are
      checked, not merely documented.
- [x] `DESIGN.md §9`: bag vs inventory naming (one store, two views, one block name each),
      click-then-click instead of drag, currency as a variable, and the `equip in slot` decision
      from Part F.
- [x] A `Session Log.md` row per part — seven rows, each with its date, "Task_FPS.md — Phase 6 Part
      X" and the files touched.
- [x] Suite and build: 3375 passed, 3 failed — all three are the pre-existing `RPG_Temp` sheet
      checks (the enemy `Drop_items` drop, the hero attribute derivation, the Strength watcher's
      last line), none of them in a Phase 6 file — and
      `dotnet build Source/Game.csproj -c Editor.Windows.Debug` 0 errors.
      **Owed:** `Flax.Build -target=GameEditorTarget` was not run: `Flax.Build` is not on `PATH`
      here and the engine toolchain is not in this checkout, so that exit-0 check needs a machine
      with Flax installed. Nothing was played in the editor either.

### Done-when (by part)
- [x] A: `my bag count of Sword` reads the stack and reads 0 for anything not carried. Bare
      `my bag count of` is a friendly error; `<Base>Width` / `<Base>Height` / `<Base>MaxStack`
      load through `DataTable` and default to 1×1 / 1.
- [x] B: a 2×2 item occupies four cells, an overlapping or out-of-bounds placement is refused, and
      slot-indexed removal agrees with the bag.
- [x] C: pick up → the item covers its cells; click-move works; a full or blocked target refuses.
      (`Inventory.events`, `Inventory_Test.scene`, the Part C block in `Tests/Domains/InventoryTests.cs`.)
- [x] D: buying deducts credits and places the item; selling pays and removes it; short credits and
      empty stock change nothing. (`Vendor.events` + `VendorData.events`, the Part D block in
      `Tests/Domains/InventoryTests.cs`.)
- [x] E: `combine` consumes one of each input and places the output; a missing input refuses.
- [x] F: the chosen weapon-slot and ammo decisions are recorded, implemented or explicitly closed.
- [x] G: no word exists that duplicates `my bag has`, `show group`, `equip`, `set` on a variable, or
      `when … is clicked` — the phase's whole vocabulary change is the eight shapes below, each with
      its own registry entry and `keywords.html` row: the value form `my bag count of <thing>`, the
      two grid actions `add <thing> to my inventory [at <x>,<y>]` / `remove <thing> from my
      inventory slot <n>`, the click-move pair `hold inventory slot <n>` / `move held item to slot
      <n>` (named so neither collides with the movement `move`), and `buy` / `sell` / `combine`.
      `add … to my inventory` is the grid view of the existing `add … to my bag`, not a second
      store, and the click-move pair replaces a drag rather than the click trigger.

---

# Phase 7 — Quests, Objectives & XP/Leveling

Goal: mission objectives, quest log, mission failure, branching outcomes, XP table, Praxis
awards. Reuses Task 16 Part G (levels/stats) for the scoring baseline.

Depends on Phase 1 + Phase 2 (Praxis awards). **Shipped 2026-11-30** — one small pure runtime and
five words; everything else on this page is events, because it already was.

### Review (2026-11-30) — the draft, audited against the shipped tree

Half the new-word list duplicated shipped behaviour, and the phase's "Bridge C#" section asked for
a `ProgressionSystem` that did not need to exist. What landed is the smallest set that composes:

| Need | Verdict |
|---|---|
| stage/complete/fail an objective, hear either edge, hear "all done" | **new** — `Runtime/Quests.cs` + 3 actions + 3 triggers |
| the tracker on screen | **derived** — the pending objectives paint the list `ObjectiveList` (Task 34's paint); no `add row` lines, no `show`/`hide objective` |
| a journal | **shipped** — `add to backlog` + `show group journal` (Task 35); `add journal entry` dropped |
| mission state, failure, restart | **shipped** — `set MissionState to "failed"` is a plain `set`, and `when MissionState becomes "failed"` is the shipped `<var> becomes` trigger; `restart scene` / `load scene` are the failure path |
| XP, levels, Praxis | **shipped** — `my XP` / `my MaxXP` / `my Level` / `my Praxis` with `add`/`set`; `add <n> XP`, `my XP is <n>`, `my XP to next level`, `when my XP becomes <n>`, `gain <n> Praxis` and `award <n> XP for "<reason>"` dropped as duplicates |

### New words (all shipped)
- [x] `set objective "<id>" to "<text>"` — stages the objective and its tracker line.
- [x] `complete objective "<id>"` / `fail objective "<id>"` — the only transitions, terminal, and a
      repeat is a quiet no-op.
- [x] `when objective "<id>" is completed`, `when objective "<id>" is failed` and
      `when all objectives are completed` — three edges, because a success banner and a failure
      banner must not share one: a failure raises `is failed` only, and blocks all-completed.
- [x] `Runtime/Quests.cs` (pure): ids are discovered from the globals (`Objective_<id>_Text`,
      `Objective_<id>_State` = 0/1/2), so a save, a reload and a hot reload all rebuild for free.
      Ids match ignoring case, spaces and punctuation. The tracker repaints on every change and on
      `when scene starts`; a scene that never stages an objective never touches the list.
- [x] `WordRegistry` rows + `keywords.html` rows for all six shapes; the audit parses every
      printed example.

### Bridge C# — none
- [x] No `ProgressionSystem`, no quest UI code: the tracker is a Task 34 list, the journal is the
      backlog, and mission failure is `restart scene` in the sheet.

### Files
- [x] `Source/Game/GameFiles/Quests.events` — the mission: stages two objectives on
      `when scene starts`, completes them on the `"reached_lab"` / `"found_key"` messages, fails on
      `"alarm"`, and handles both ends (`when all objectives are completed` → complete,
      `when MissionState becomes "failed"` → say why and `restart scene`). The header is the editor
      setup (global `Game` actor, `ObjectiveList` rows, `MissionLabel`).
- [x] `Source/Game/GameFiles/Progression.events` — XP/level/Praxis, events-only: `when Kills Total
      changes → add 25 to my XP`, one threshold block that carries the remainder and pays one
      Praxis, two `bind` HUD lines. No new variable beside the shipped four.
- [x] Unit tests: `Tests/Domains/QuestTests.cs` (30 checks) — the three action shapes and their
      friendly errors, both trigger descriptors, staging + state globals, the tracker's pending
      rows and order, the completion edge firing once, all-completed firing once, a failure
      blocking it while still raising the edge, terminal states, id matching, the unknown-id
      warning, a blank staged line, a save/restore rebuild from globals, and both shipped sheets
      (every objective line typed, every other line a shipped word, no invented variable).

### Done-when
- [x] Mission start → objectives shown; completing all → "Mission complete!" + the next step.
      (The sheet prints and `show text`s; the "next level" hand-off is content — `next level` or
      `load scene` — because a mission can end a story as easily as advance it.)
- [x] Failing an objective → mission state failed → the scene restarts (after a 2 s beat).
- [x] XP awarded for actions; crossing a threshold grants a level + Praxis (Progression.events).
- [x] Journal shows entries; the objective tracker lists the active objectives.
- [ ] Editor play-check: the tracker rows on screen and the mission→restart path in play. Needs the
      `ObjectiveList` actors and the `Game` actor wired, so it is a scene check, not a suite one.

---

# Phase 8 — Save / Load & Checkpoints

Goal: full persistent state (globals, per-object vars, inventory, aug levels, quest flags, NPC
states, positions), named checkpoints, quicksave/load. Extends `save stats`/`load stats` (`save game`/`load game`
design already recorded in DESIGN §9).

Depends on Phase 1 + Phase 6 (inventory: bag stacks **and** grid cells — see Phase 6 Part B's save
hand-off) + Phase 7 (quest flags).

> **Phase 6 Part B save hand-off (decided 2026-11-29):** the save file keeps recording the bag's
> stacks and does **not** record grid coordinates. `GridInventory` is a view of the bag, so a load
> re-derives the cells instead: `ClearBag` + `ForgetInventory`, then `BagAdd` per saved stack
> (which auto-places on its own, see the Phase 6 Part B decision) or `EventRuntime.RebuildInventory`,
> which drops the old cells and auto-places the restored bag in sorted name order. A load can therefore
> move an item to a different cell, but it can never lose or duplicate one, and the save schema
> needs no new field. Recording cells would make the grid a second source of truth beside the bag
> and bump the schema for state the bag can rebuild — revisit only if a game needs cell identity
> across a load, such as a quest item parked in a specific slot.

### New words
- [ ] `save game "<slot>"` / `load game "<slot>"` — full state (extends `save stats`/`load stats`).
- [ ] `quick save` / `quick load` — slot 0.
- [ ] `set checkpoint "<name>"` / `respawn at checkpoint "<name>"` — named checkpoint + full world state.
- [ ] `when game saved` / `when game loaded` — post-save/load triggers.
- [ ] `delete save "<slot>"` / `save slot exists "<slot>"` — slot management.

### Bridge C#
- [ ] `Runtime/SaveFile.cs` (already designed in DESIGN §9 Parts A–D): JSON save at `Saves/<slot>.json`, schema versioning, atomic write via `.tmp` + replace.
- [ ] `Runtime/SaveGames.cs` (already designed): word handlers returning `Result` with friendly sentence; `when game saved`/`loaded` pushed via `RaisePushAll`.
- [ ] `Bridge/FlaxActions`: capture/apply transform (via `TeleportSubject`), capture/apply active flag, recreate spawned roots (prefabs then clones), merge per-object vars, replace bag/equipment.
- [ ] `WordRegistry.cs` + `EventParser.cs` + `keywords.html` rows.

### Files
- [ ] `Source/Game/GameFiles/SaveSystem.events` — quicksave/autosave triggers.
- [ ] `Content/scenes/Save_Test.scene` — checkpoint markers, save/load UI buttons.
- [ ] Unit tests: save → modify → load restores globals, inventory, aug levels, NPC positions; missing/damaged slot → friendly warning, no crash.

### Done-when
- [ ] `save game "slot1"` writes a valid JSON; `load game "slot1"` restores everything.
- [ ] Quicksave/quickload work via slot 0; autosave never overwrites player saves.
- [ ] Checkpoint set → death → `respawn at checkpoint` restores position + state.
- [ ] `when game loaded` fires after restore; no in-flight waits/tweens resume mid-air (by design).

---

# Phase 9 — Environmental Interactions

Goal: vents, ladders, keypads, emails/notes (lore), movable objects (crates/boxes). **Reviewed
2026-12-01 against the shipped tree and split into three parts** — A and B are events-only, and C
is the only part that adds words.

Depends on Phase 1 (`crouch`, for the vent collider) + Task 15 Part C (TextBox) + Task 7 G4 phase 4
(ladders, already shipped). Builds its own scene beside `FPS_Temp.scene`, the way Phase 6 Part C
built `Inventory_Test.scene`.

## Review (2026-12-01) — the draft, audited against the shipped tree

| Draft claim | Verdict |
|---|---|
| ladders ship today | **true** — `climb <thing>` / `climb down` / `climb Ladder speed <n>` / `stop climbing` / `me is climbing` and `me is above <thing> by <n>` are all registered, and `GameFiles/LadderTall.events` is the worked sheet. Nothing to build; Part A only verifies it in the new scene. |
| keypad = TextBox + comparison, `when KeypadBox is submitted` | **half true** — the trigger ships (`TriggerKind.Submitted`, wired in `EventsManager`, classifier at `Triggers.cs`) and is spelled **`when <thing> submits`**, not `... is submitted`, so the draft's sample as written does not parse. Its `WordRegistry` row and `keywords.html` row both shipped with Task 15 Part C (the draft's "undocumented" claim was wrong), so Part B adds no word and only pins both rows with a test. |
| `text of <thing> is <value>` compares the box | **true** — registered condition, reads the control's text, and `RtsEconomyTests` already drives a TextBox headlessly. |
| note popup composes from shipped words | **true**, but the draft's `type text of NoteLabel to "…" speed 30` is not a shape the parser accepts — the typewriter word is **`type text "…" into NoteLabel speed 30`** (`set text of NoteLabel to "…"` is the instant form), and the focus trigger is `when <thing> loses focus`, not "lost focus". |
| click the note/crate in first person | **unverified** — `HandleMouseClick` raycasts through `FlaxWorld.TryGetMouseRay(Input.MousePosition)`, and the `screenCenter` argument it is handed is never used, so there is no crosshair pick; with the pointer captured the pick is whatever the captured position reports. Part B opens panels with `focus` + keyboard instead of clicks, and the note prompt is `me is near Note by <n>` (XZ, so `me is above` covers a raised note). |
| `push` covers kicking a crate | **true** — `push <thing> <direction> strength <n> [for <n> seconds]` reaches a dynamic body as an impulse. But the direction is the *target's* forward/back/left/right/up/down: there is no `push <thing> toward me`, which is exactly why a sustained drag cannot be composed. |
| stack = `spawn` above another | **true** — `spawn Crate at StackSpot` clones the template (with its sheet) and PhysX stacks the dynamic bodies. This is scene data, not code. |
| `Runtime/VentVolume.cs` and `Runtime/PhysicsGrab.cs` are "pure" | **not possible as named** — `Tests/EventManagerTests.csproj` compiles only `Events/*.cs` and `Runtime/*.cs`, so anything touching colliders, transforms, rigid bodies or Flax vectors cannot live there. Each becomes a pure rule file in `Runtime/` plus a thin Flax component in `Bridge/` (the `Stance` / `FlaxActions.SetStance` split). |
| `Bridge/EventsManager.cs` needs to register vent volumes and grab targets as actors | **not needed** — `touches` already polls contacts on any actor with an `EventSheet`, and both features are driven by their own components; the only bridge work is a stance lock for the duct and the grab itself. |
| "No new keywords required" | **true for A and B, false for C** — a grab has no entry point without words: nothing in the language can turn a spring on. Part C adds the climb-shaped pair `grab <thing>` / `stop grabbing` (see its decision block). |
| `keywords.html` / `WordRegistry` need no changes | **half false** — the keypad's `submits` row shipped with Task 15 Part C in both files, so Part B adds nothing there; Part C's two words still need rows. The audit parses every printed example, so a row is checked, not just written. |

## What ships today — nothing to build

| Feature | Status | Where |
|---|---|---|
| `climb <thing>` / `climb down <thing>` / `climb Ladder speed <n>` / `stop climbing` / `me is climbing` | ✅ shipped | Task 7 G4 phase 4, `LadderTall.events` |
| `me is above <thing> by <n>` (height, where `near` is XZ only) | ✅ shipped | Task 7 G4 phase 4 |
| `when <thing> is focused` / `loses focus` / `text changes` | ✅ shipped | Task 15 Part C |
| `when <thing> submits` | ✅ shipped **and documented** | `TriggerKind.Submitted` — `WordRegistry` + `keywords.html` rows since Task 15 Part C; Part B pins them |
| `text of <thing> is <value>`, `<thing> is focused` | ✅ shipped | Task 15 Part C conditions |
| `text of <thing> is not <value>` | ✅ shipped | Task 15 Part C read; the `is not` form added after Phase 9 Part B |
| `focus` / `unfocus` / `select all <thing>` on a TextBox | ✅ shipped | Task 15 Part C |
| `show`/`hide`/`show group`/`hide group`/`set text of` | ✅ shipped | Tasks 6 + 34 |
| `type text "…" into <thing> speed <n>` / `when text finishes` | ✅ shipped | Task 35 (typewriter) |
| `add to backlog` (the lore/journal list) | ✅ shipped | Task 35 |
| `push <thing> <dir> strength <n> [for <n> seconds]` | ✅ shipped | Task 12 D |
| `spawn <thing> at <thing>` / `teleport me to <thing>` | ✅ shipped | Tasks 3–4 |
| `lock cursor` / `unlock cursor` / `toggle cursor lock` | ✅ shipped | Task_FPS Phase 1 |
| `crouch` / `stand` / `toggle crouch`, `my Stance` | ✅ shipped | Task_FPS Phase 2 |
| `when every <n> seconds`, `when <key> is pressed/released` | ✅ shipped | Tasks 2–3 |

## Part A — Vents & ladders (verify + one pure rule + one component)

Ladder: **verify only.** Add the shipped ladder to `Environment_Test.scene` and its sheet
(`LadderTall.events`) to the player; nothing in C# or the language changes. The three exits, the
let-go height and the top-of-span stop are the Task 7 behaviours.

Simple vent: **events-only.** Walk into the duct crouched and it is just movement plus
`teleport me to VentExit` for the far end. Sample (goes in `Environment.events`):

```text
# --- Environment.events (vents, simple) ---
# A duct mouth at knee height: duck into it and the crawl is the crouch. A warp duct instead
# ends with `teleport me to VentExit`.
when W is held
  me is near VentEntrance by 60
  unless my Stance is "crouch"
  crouch
```

True crawl: **one pure rule + one component.** The player crawls *inside* duct geometry with a
shrunk collider and constrained movement.

- `Runtime/VentCrawl.cs` (pure, no Flax types): `Inside(localX, localY, localZ, halfX, halfY,
  halfZ)` and `Clamp(…, radius)` — brings a point back inside a box by the capsule radius on the
  two lateral axes and clamps the length to the duct's ends, and centres on an axis thinner than
  the capsule rather than producing NaN (the bridge warns once). No speed factor: `crouch` already
  halves the pace, and a second one would charge twice.
- `Bridge/VentVolume.cs` (Flax `Script` on the duct actor; its `BoxCollider` has IsTrigger ticked
  and its local **+Z runs down the duct**): per tick, for each actor in the volume it calls
  `FlaxActions.EnterVent(actor)` / `ExitVent(actor)`, and while inside it pushes the player's
  position through the clamp. The duct's own collider does the real blocking; the clamp is the rail
  that stops a diagonal crawl poking through a corner, so only the lateral axes are clamped and Y is
  left to the CharacterController.
- `FlaxActions.Body.cs` gains the stance lock: `EnterVent` forces `BodyStance.Crouch` and sets a
  per-actor lock, while locked `stand` / `toggle crouch` warn once and change nothing (so
  `FPS_Controls`' Ctrl-release cannot pop the player upright inside the duct). `ExitVent` drops the
  lock and stands, restoring the authored capsule. `ForgetStance` (teleport / respawn / scene
  teardown) clears the lock too, so a warp out of a duct never strands a locked crouch.
- No names anywhere: the duct's orientation and size come from its own transform and collider, so
  any duct actor with the component works.

**Shipped 2026-12-01.** `Runtime/VentCrawl.cs` (`Inside` / `Clamp` / `Axis`, `MoveEpsilon` 0.5 cm,
thin ducts centre instead of inverting) and `Bridge/VentVolume.cs` (component; its own transform and
local +Z are the shaft, `Size` scaled by the actor, only actors with a `CharacterController`) land
with the stance lock: `FlaxActions.SetStance` was split so `ApplyStance(runtime, sheet, actor,
stance)` serves the words and the duct, `EnterVent` / `ExitVent` / `IsVentLocked` live beside it,
`stand` and `toggle crouch` warn once and change nothing while locked, and `ForgetStance` clears
the lock so a teleport out cannot strand a crouch. `GameFiles/Environment.events` ships the ladder
(F: climb, mid-landing exit, let go) and the warp duct; `GameFiles/Environment_Player.events` is
the scene's player sheet (`include "FPS_Player"` + `include "Environment"`), and
`Content/scenes/Environment_Test.scene` was generated from `FPS_Temp.scene` (23 nodes: Ladder +
collider, Ledge1–3, Duct + `VentVolume`, VentWarp/VentExit, Phase 7's `QuestsTest` removed, player
sheet repointed). 20 checks in `Tests/Domains/EnvironmentTests.cs`; no word, registry row or
`keywords.html` row was added.

## Part B — Keypads, notes & lore panels (events-only + a pinned doc row)

Both features are a panel, a TextBox and shipped words. Interaction is **keyboard-first** so the
captured pointer never has to travel: `focus` puts the caret in the box, `select all` lets a wrong
code be retyped, and `lock cursor` hands the view back.

Keypad (`Environment.events`), with the door reacting to one global:

```text
# --- Environment.events (keypad) ---
# F opens the pad the player is standing at. The pointer comes back so the box can take digits,
# and the code is compared on submit — `text of <thing> is <value>`, nothing new.
when F is pressed
  me is near Keypad by 90
  show group keypad
  unlock cursor
  focus KeypadBox
  select all KeypadBox
  set text of KeypadBox to ""

when KeypadBox submits
  text of KeypadBox is "1234"
  set OfficeDoorLocked to 0
  play sound "unlock.wav"
  hide group keypad
  unfocus KeypadBox
  lock cursor
  show text "Unlocked."

when KeypadBox submits
  text of KeypadBox is not "1234"
  play sound "denied.wav"
  select all KeypadBox
  show text "Denied — the pad clears for another try."

# --- Environment.events (the door's reaction, no code) ---
# The door watches the global, so a keycard or a second pad opens it the same way.
when OfficeDoorLocked changes
  OfficeDoorLocked is 0
  hide OfficeDoor
```

`set code of <keypad> to <digits>` / `when code of <keypad> is entered` stay **unbuilt**: they are
sugar over `set OfficeDoorCode to "1234"` and the block above, and the shipped shapes already read
well. Add them only if a second keypad proves the copy.

Notes / lore (`Environment.events`) — different keys to open and close, so one press cannot do both:

```text
# --- Environment.events (notes) ---
# F reads the note the player is facing, Q closes it. The same text goes to the backlog, so the
# journal keeps every note the player has read. Swap `set text of` for `type text … into` for the
# typewriter, and hang a `when text finishes` block off it if a "press Q" prompt should wait.
when F is pressed
  me is near NoteRoyal by 90
  NoteOpen is 0
  set NoteOpen to 1
  show group note
  add to backlog "The code is on the whiteboard."
  type text "The code is on the whiteboard." into NoteLabel speed 30

when R is pressed
  NoteOpen is 1
  set NoteOpen to 0
  hide group note
```

Docs (no new word): the `when <thing> submits` rows already ship in `WordRegistry` (example
`when NameBox submits`) and in `keywords.html` beside `text changes`, so Part B **pins** them with
a test rather than adding them, and records in `DESIGN.md §9` that `... is submitted` is not the
spelling.

The wrong-code block is the plain inverse, `text of KeypadBox is not "1234"`: the `text of` branch
skips a `not` between `is` and the value and inverts the comparison on the node, the way `<var> is
not <value>` already did, so no `unless` wrapper is needed. One content decision: the note closes on
**R**, not Q (Q is `FPS_Controls`' strafe-left) and not the same F (every block is tested against
the same tick, so one key would open and then meet the close block's gate). A read-only note keeps
the pointer captured — only the keypad needs `unlock cursor`.

**Shipped 2026-12-01.** `Environment.events` gains the scene-start block (`OfficeDoorLocked` 1,
`NoteOpen` 0, both panels hidden), the keypad open edge, the two `when KeypadBox submits` handlers,
`when OfficeDoorLocked changes` (the door hides its slab) and the note pair. `Environment_Test.scene`
gains `Keypad`, `OfficeDoor`, `NoteRoyal` and a `Hud` canvas with the `keypad`-tagged `KeypadPanel`
(`KeypadTitle` + the `KeypadBox` TextBox) and the `note`-tagged `NotePanel` (`NoteLabel`).
`Tests/Domains/EnvironmentTests.cs` adds 16 checks: the `submits` descriptor, the `... is submitted`
rejection, both documentation rows and their example, the two submit handlers (right code unlocks
and closes, wrong code reselects and changes nothing), the door's global gate and the note's
open/close path. The editor play-check — typing into the box, the door disappearing, the typewriter
and the backlog — is open.

## Part C — Crates (two shipped behaviours + one word pair)

Stack and kick are already there:

```text
# --- Environment.events (crates) ---
# A crate template with a RigidBody + BoxCollider drops onto the one below and PhysX stacks them.
when 3 is pressed
  spawn Crate at StackSpot

# A kick: one impulse, or `for 0.2 seconds` to keep shoving (the crate's own forward).
when V is pressed
  me is near Crate by 140
  push Crate forward strength 600
```

Sustained drag — the part that needs words. **Decision:** add the climb-shaped pair

- `grab <thing>` — take a rigid body and hold it in front of the acting actor.
- `stop grabbing` — let go (`grab` again while holding releases the old body first; one at a time).
- mirrored into `my Grabbed` (the target's name, `""` when nothing is held), the way `crouch`
  mirrors `my Stance` and the inventory mirrors `my HeldCell` — so a HUD or a gate reads
  `my Grabbed is not ""` with **no condition word**.

Rejected: a component that grabs whatever is under the crosshair on a hard-coded key (nothing
authorable, and no crosshair pick exists yet), and `drop` (already the inventory word for putting a
carried item down).

- `Runtime/GrabSpring.cs` (pure): `Step(bodyPos, bodyVel, holdPos, strength, damping)` → an
  acceleration clamped by `MaxAccel` (4000 cm/s²), plus `GravityCompensation(gravity)` so a held
  crate neither sags nor floats, and `IsBroken(distance)` against `GrabBreak` (default 200 cm,
  overridable as a global). The break is what makes a jammed crate let go instead of dragging the
  player through a wall.
- `Bridge/PhysicsGrab.cs`: the hold point is the actor's position + forward × `GrabDistance`
  (default 120 cm) at the actor's own height; the force goes on through `AddForce(ForceMode.Force)`
  with gravity left **on**, so releasing drops the crate. Refusals warn once and change nothing: no
  such actor, no `RigidBody` on it ("… isn't a physics body — grab a crate, not a wall"), or a body
  another actor already holds. Release on `stop grabbing`, on the holder's death/removal, on
  `teleport` / `respawn` (same clear path as `ForgetStance`) and on the distance break — `my Grabbed`
  is cleared on every one of them. Generic: any rigid body works, no crate names in C#.
- `ActionWords.cs` + `EventParser.cs` + `WordRegistry.cs` + `FlaxActions.Execute.cs` for the two
  shapes, with `keywords.html` rows (the audit parses both examples).

**Shipped 2026-12-01.** `Runtime/GrabSpring.cs` is the pure half (`Acceleration` per axis, damped
and clamped at `MaxAccel` 4000 cm/s², `GravityCompensation`, `IsBroken`, `PositiveOr` for a
mistyped `my GrabDistance` / `my GrabBreak`, and `Variable = "Grabbed"`), and `Bridge/PhysicsGrab.cs`
is the hold as a `FlaxActions` partial stepped from `FlaxActions.Step` — not a scene component,
because the hold belongs to the holder and a per-crate script would have to be added to every
crate in every scene. The force is `AddForce(ForceMode.Force)` with gravity left on, and the hold is
released from one path (`StopGrab`) so `stop grabbing`, the holder's death, `teleport` /
`respawn` (through `ForgetGrab` beside `ForgetStance`) and the distance break all clear
`my Grabbed`. There is no C# that names a crate. Content: `Environment.events` gains G to grab and
the release line, a V shove on the shipped `push`, and the setup note; `Environment_Test.scene`
gains `Crate`, `Crate2` (stacked on it) and `Crate3` as dynamic rigid bodies with colliders and
model children. `Tests/Domains/EnvironmentTests.cs` adds 21 checks (the spring's pull, clamp,
damping, gravity lift, break and defaulting, both parse shapes, the bare-`grab` refusal, both
registry rows, the `keywords.html` rows, the three sheet blocks and the scene's three bodies).
The editor play-check — grab through a turn and a walk, jam a crate behind the wall, shove the
stack — is open.

## New words (complete list)

- `[ ]` **Part A:** none.
- `[ ]` **Part B:** none — `submits` ships and only needs its `WordRegistry` + `keywords.html` rows.
- `[x]` **Part C:** `grab <thing>` and `stop grabbing`, with `my Grabbed` as the read-back. No
  `grab`/`release` condition word, no `drop` overload, no `push … toward`.

## Bridge C# (only what truly needs it)

- `[ ]` `Runtime/VentCrawl.cs` (pure) + `Bridge/VentVolume.cs` (component) — Part A.
- `[ ]` `Bridge/FlaxActions/FlaxActions.Body.cs` + `FlaxActions.State.cs` — the duct stance lock
  (`EnterVent` / `ExitVent`, cleared by `ForgetStance`).
- `[x]` `Runtime/GrabSpring.cs` (pure) + `Bridge/PhysicsGrab.cs` (the hold, stepped by
  `FlaxActions.Step`) — Part C.
- `[x]` `Runtime/ActionWords.cs`, `Bridge/FlaxActions/FlaxActions.Execute.cs` — the two grab shapes
  (no `EventParser.cs` change was needed: an action line is already a raw line).
- `[ ]` `Bridge/EventsManager.cs`, `Runtime/StealthSystem.cs`, `Runtime/CoverSystem.cs`,
  `Runtime/AwarenessRegistry.cs`: **untouched.**

## Files

- `[x]` `Source/Game/GameFiles/Environment.events` — Part A ships the ladder and warp-duct block
  with the scene setup in the header; Parts B/C append the keypad, note and crate blocks.
- `[x]` `Source/Game/GameFiles/Environment_Player.events` — the scene's player sheet (`FPS_Player` +
  `Environment`), so the `EventSheet` still names one file.
- `[x]` `Content/scenes/Environment_Test.scene` — generated from `FPS_Temp.scene` (23 nodes): ladder
  + collider, Ledge1–3, Duct + `VentVolume`, VentWarp/VentExit, the FPS rig kept as it was. Parts
  B/C add the keypad door, the note panel and the crate stack to the same file.
- `[x]` `Tests/Domains/EnvironmentTests.cs` (new, registered in `Tests/Program.cs`) — Part A's clamp
  math, Part B's `submits` descriptor + the keypad right/wrong path + the note's open/close
  globals, and Part C's spring math, both word shapes and the scene's three crates ship.
- `[x]` `keywords.html` —   the `submits` row already ships (Task 15 Part C) and Part B pins it; Part C's
  `grab` / `stop grabbing` row is in the physics table beside `climb`.
- `[x]` `DESIGN.md §9` —   the duct stance lock, the `submits` spelling and the grab decision all ship.
- `[x]` A `Session Log.md` row per part.

## Done-when (by part)

- `[x]` **A (code and content):** `VentCrawl` clamps a body back inside the box by the capsule
  radius on every axis, centres a duct thinner than the body, is idempotent and ignores a
  sub-`MoveEpsilon` hair; `Environment.events` uses only shipped words (one `climb`, two
  `stop climbing`, one `teleport`) and the include chain expands; no duct word exists.
- `[ ]` **A (editor play-check):** ladder climb, mid-landing exit and let-go in
  `Environment_Test.scene`; walking into the duct while crouched slides along it and cannot leave
  the box sideways; leaving restores the full capsule with no hop and no sink; `stand` inside a
  duct warns once and changes nothing; a `teleport` out of a duct leaves no locked crouch; the warp
  variant still works in a scene with no `VentVolume`. None of this can be driven headlessly — no
  CharacterController exists in the suite.
- `[x]` **B (code and content):** wrong code → denied and the box is reselected; right code → the
  door's global flips, the panel hides and the pointer comes back; F reads a note into its label and
  the backlog and R closes it; `when <thing> submits` is documented and its example parses. The
  editor play-check (typing, the door, the typewriter, the backlog rows) is open.
- `[x]` **C (code and content):** `push Crate forward strength 600` moves a dynamic crate and
  `grab Crate` is a word pair over a pure spring that holds the body `my GrabDistance` in front of
  the holder, lets go on `stop grabbing` (it falls, because gravity is never turned off), breaks at
  `my GrabBreak`, and refuses a bodyless / kinematic / already-held target with one warning and no
  change. The crate stack itself is scene content (`Crate`, `Crate2`, `Crate3` as dynamic rigid
  bodies), so `spawn Crate at StackSpot` is the sheet's own line once a crate prefab exists — the
  scene ships the stack rather than a prefab asset.
- `[ ]` **C (editor play-check):** grab a crate through a turn and a walk, walk it into a wall and
  watch the hold break at 200 cm, `stop grabbing` over a drop, and shove the stack with V. No
  RigidBody exists in the headless suite, so the physics itself was not exercised.
- `[ ]` All new unit tests green, `dotnet build Source/Game.csproj -c Editor.Windows.Debug` 0
  errors, no new keyword beyond Part C's two, and `Flax.Build -target=GameEditorTarget` run on a
  machine that has Flax (still owed from Phase 6 Part G).

## Risks / open questions

- **The clamp moves a CharacterController.** If pushing the position each tick fights the
  controller, the fallback is collider-only ducts (no clamp, no lateral rail) — decide in the scene
  check, not in the spec.
- **A, B and C's joints are scene checks.** The suite can drive the pure rules and the sheets, but
  not a CharacterController, a trigger volume or a RigidBody; nothing here can be called verified
  from green tests alone.
- **First-person look follows a free pointer.** `LookDelta` returns `Input.MousePositionDelta`
  whenever the cursor is not locked, so a panel that needs a mouse click turns the view while the
  pointer travels. The samples stay keyboard-driven for that reason; gating look on the cursor lock
  is a one-line `EventsManager` change if a panel ever needs a click, and it is not in this phase.
- **`Escape` is taken.** `FPS_Controls` binds it to `toggle cursor lock`, so a panel must not also
  close on Escape — hence F/Q above.
- **`me is near` is XZ only.** A note on a shelf above the floor needs `me is above`/`below` beside
  it, exactly as the ladder landings do.

---

# Phase 10 — Non-Lethal vs Lethal & Consequences

Goal: track playstyle (stealth / lethal / mixed), let NPCs and the story react to kill count,
takedowns, hacks and alerts. **No new keywords and no manager.** Counters are ordinary globals,
the playstyle label is derived from them, and NPCs/story branch via shipped dialogue gates,
sheet conditions and scene branching. Reuses the shipped kill counter (Task 16 Part G) and the
shipped message seam; Phase 3's takedowns and Phase 5's hacks are **not** shipped, so this phase
models them as the messages those phases will send.

Depends on Phase 1 + Phase 7 (the `MissionState` an ending branches on) + Task 16 Part G
(`Kills Total`). Phase 3 and Phase 5 are not prerequisites any more: nothing here calls a
takedown or a hack word.

## Review (2026-12-01) — the draft, audited against the shipped tree

| Draft claim | Verdict |
|---|---|
| `Kills Total` / `Kills <Type>` are globals to read | **true** — Task 16 G ships both, and `add 1 to kills my Type` writes the type's counter *and* `Kills Total` from one enemy sheet. |
| `when any enemy raises alarm` | **false** — there is no alarm trigger and no alarm system (Phase 3 is unbuilt). The shipped seam is a message: Phase 7's `Quests.events` already fails the mission on `when message "alarm" arrives`, so the tally listens to the same message, and any panel, camera or turret that wants an alarm sends it. |
| `when me performs nonlethal takedown on nearest Guard by 1.5` | **false** — Phase 3 is not shipped (no `AwarenessRegistry`, no takedown word). The seam is `send message "takedown" to nearest Guard`: the tally counts it, and a guard sheet's `when message "takedown" arrives` is the sleep. `Progression.events` already documents that pair as its stealth XP hook. |
| `add 1 to Kills my Type` in the tally | **wrong spelling** — the kill word is `add 1 to kills my Type`, and it already counts `Kills Total`, so the label reads that number and there is no second kill counter to keep in step. |
| `when me is talked to` | **not a word** — Task 50 ships `talk to "<name>"` / `when dialogue ends`, so an NPC's reaction is a `.dialog` `@if` gate (or a message handler), which is what `MissionNPC.dialog` uses. |
| a trailing `@if …` at the end of a spoken line | **not the syntax** — `@if` is its own line and holds for the lines below it until the next `@if`, so each case in a greeting is its own gate line. |
| `when mission ends` | **not a word** — Phase 7 ends a mission by setting `MissionState` to `"complete"` (`when all objectives are completed`), so the ending branch watches `when MissionState becomes "complete"`. |
| `Playstyle.Derive(lethal, stealth, bias)` | **kept, as specced** — stateless, four labels, unit tested. The shipped sheet derives in words because no word can call C#, and the tests keep both answers the same. |
| `Content/scenes/Mission_Test.scene` + three ending scenes | **not shipped** — no `Ending_Dark` / `Ending_Ghost` / `Ending_Neutral` scene asset exists, so a `load scene` at mission end would only warn. The branch writes the scene's name to `Ending`, and a project swaps that line for `load scene "Ending_Dark"` once it authors the scene. |

## What shipped

- `Runtime/Playstyle.cs` — the pure rule: `Derive(lethal, stealth, bias)` answers `"clean"` /
  `"stealth"` / `"lethal"` / `"mixed"`, negatives clamp, `DefaultBias` is 0 (any lead names the
  style). No state, no per-tick, no names.
- `GameFiles/Consequences.events` — the whole tally, included from `Game.events` beside `Quests`:
  the per-level reset of `GhostBonus` / `SmoothOperator` with the `LevelKillsStart` baseline,
  `when message "alarm" arrives` (count and flip the ghost flag), `when Kills Total changes`
  (flip the smooth flag only when the level's own total rose),
  `when message "takedown" arrives` (`StealthCount`), the label derivation over both counters, and
  the ending chosen at `when MissionState becomes "complete"`.
- `GameFiles/MissionNPC.dialog` — the story reading it: three nodes (`greet` → `lethal` / `ghost`),
  the greeting gated on `Kills Total` and `GhostBonus`, each reply gated on its own counter.
- `Tests/Domains/ConsequencesTests.cs` — 57 checks: the label rule's corners, the shipped sheet
  played headlessly (alarm, kill, takedown, a multi-kill step and a save load, the label, level
  reset, mission end), the include chain, the conversation's gates and its audit.
- No new keyword, no `WordRegistry` row, no `EventParser` change, no bridge change. `keywords.html`
  gains one prose paragraph for the globals, because the variable audit reads a `public const`
  string a shipped sheet names.

The seams, one line each (the sheet's header says the same):

```text
# an alarm is a message any panel can send (Quests.events already fails the mission on it)
when AlarmPanel is clicked
  send message "alarm" to Game

# a takedown is a message; the guard sleeps on its own sheet
when X is pressed
  me is near Guard by 150
  send message "takedown" to nearest Guard
```

## Data model — globals (not `my`)

| Variable | Type | Meaning | Scope |
|---|---|---|---|
| `Kills Total` / `Kills <Type>` | number | run-wide kill counters | global (Task 16 Part G) |
| `StealthCount` | number | non-lethal takedowns this run | global |
| `AlarmCount` | number | times alarms were raised | global |
| `Playstyle` | text | `"clean"` / `"stealth"` / `"mixed"` / `"lethal"`, derived | global, derived |
| `GhostBonus` | number | `1` until this level's first alarm, then `0` | global, reset per level |
| `SmoothOperator` | number | `1` until this level's first kill, then `0` | global, reset per level |
| `LevelKillsStart` | number | what `Kills Total` read when this level began — the level's own baseline | global, reset per level |
| `Ending` | text | the scene a finished mission asks for | global, mission end |

The two flags are numbers rather than booleans (`GhostBonus is 1`) because the sheet writes `0` /
`1` and a `.dialog` gate compares them the same way. Globals are readable by every NPC sheet and
every scene and survive scene changes within a session; only `Consequences.events` writes
`Playstyle`, `GhostBonus`, `SmoothOperator` and `Ending`, and `Quests.events` still owns
`MissionState`.

## How the tally is written

```text
when scene starts                 → GhostBonus 1, SmoothOperator 1, LevelKillsStart = Kills Total
when game starts                  → Playstyle "clean", Ending ""
when message "alarm" arrives      → AlarmCount + 1, GhostBonus 0
when Kills Total changes          → SmoothOperator 0 if the total rose above LevelKillsStart
when message "takedown" arrives   → StealthCount + 1
Kills Total / StealthCount change → Playstyle, four exclusive gates
MissionState becomes "complete"   → Ending, three exclusive gates
```

Why the label reads `Kills Total` instead of a line on every death block: Task 16 G already writes
that number once per enemy death from one death block, so every enemy type is counted without
touching `Enemy.events`.

Why there is no second kill counter: `Kills Total` already is the run's kill count, so a copy could
only drift. An increment misses a step that kills three at once (`add 3 to kills Zombie` would count
once) and counts a save load as another kill; a mirror is that copy again, and a scene-start resync to
keep it honest is the same bookkeeping in a different place. Reading the total directly makes both
cases right with no bookkeeping at all: the number is the number.

The level flag is the one place a run-wide total would lie: a restored total from earlier levels is
not a kill in this level, so `LevelKillsStart` records the baseline at scene start and `SmoothOperator`
only flips when the total rises above it. Loading into a level nobody died in therefore keeps both
flags, however many kills the run has.

Why the label is derived on both counters' edges: the answer depends on the pair, and one takedown
alone can turn `"lethal"` into `"mixed"` into `"stealth"`. The blocks are mutually exclusive
(lethal leads, stealth leads, level pegging above zero, or neither), so the last one to run cannot
disagree with the first.

## New words
- [x] None — everything composes from existing `add` / `set` / `when <var> changes` /
  `is higher/lower than` / `send message` / `@if` / `load scene`. `Kills Total` / `Kills <Type>`
  already ship from Task 16 Part G.

## Bridge C#
- [x] **Optional helper only:** `Runtime/Playstyle.cs` — stateless `Derive(lethal, stealth, bias)`,
  the four labels as constants, negatives clamped. Pure and unit tested; nothing ticks it, because
  a stateless helper wired into a tick would be a manager.
- [x] `Bridge/EventsManager.cs`, `Runtime/AwarenessRegistry.cs`, `Runtime/StealthSystem.cs`,
  `Runtime/CoverSystem.cs`: **untouched.**
- [x] `WordRegistry.cs` + `EventParser.cs`: **no changes needed.**
- [x] `keywords.html`: one prose paragraph for the tally's globals; no word row, so the word audit
  is unchanged.

## How NPCs react to the kill count (a `.dialog` gate)

```text
== greet ==
@if Kills Total is higher than 10
You again. I heard the plant was a bloodbath.
@if GhostBonus is 1
You again. Quiet as a ghost, they say.
@if Kills Total is lower than 3
Keep it clean this time.
> Who is counting? if Kills Total is higher than 2 -> lethal
```

`@if` is its own line and holds for the lines below it, so a case is a gate plus its line(s); the
ship is `MissionNPC.dialog`, whose two reply nodes are gated on their own counters. A sheet that
wants the branch without dialogue writes the same read as a condition in any block
(`Kills Total is higher than 5`); there is no `me is talked to` trigger, and `talk to` /
`when dialogue ends` are the shipped conversation edges.

## How the story reacts

At mission end — Phase 7's `MissionState` — the counters pick the ending:

```text
when MissionState becomes "complete"
  Kills Total is higher than 10
  set Ending to "Ending_Dark"

when MissionState becomes "complete"
  unless Kills Total is higher than 10
  GhostBonus is 1
  set Ending to "Ending_Ghost"

when MissionState becomes "complete"
  unless Kills Total is higher than 10
  unless GhostBonus is 1
  set Ending to "Ending_Neutral"
```

Three exclusive gates, so the neutral branch cannot overwrite the other two in the same tick. A
project that authors those three scenes swaps `set Ending` for `load scene "Ending_Dark"` in the
same block; this phase ships no scene assets, so a `load scene` today would only warn.

## Files
- [x] `Source/Game/GameFiles/Consequences.events` — the tally, the label and the ending branch.
- [x] `Source/Game/GameFiles/MissionNPC.dialog` — `greet` → `lethal` / `ghost`, gated on the run.
- [x] `Source/Game/Runtime/Playstyle.cs` (pure, unit tested).
- [x] `Tests/Domains/ConsequencesTests.cs`, registered in `Tests/Program.cs`.
- [x] `Source/Game/GameFiles/Game.events` — includes `Consequences` beside `Quests`.
- [x] `keywords.html` — one prose paragraph for the tally's globals and `Playstyle`.
- [ ] `Content/scenes/Mission_Test.scene` — **not shipped** (see the review row). The scene half is
      scene authoring — an NPC running `MissionNPC.dialog` behind a `talk to` sheet, the mission's
      ending scenes, a HUD label bound to `Playstyle` — and none of it can be checked headlessly.

## Done-when
- [x] A lethal kill → `Kills Total` rises and the label turns `lethal`; a non-lethal takedown →
      `StealthCount` rises (through the message seam, driven headlessly in the tests).
- [x] Playstyle derives from the counter comparison (`lethal` / `stealth` / `mixed` / `clean`),
      and the sheet's four labels match `Playstyle.Derive`'s.
- [x] `GhostBonus` flips to 0 on alarm; `SmoothOperator` flips to 0 on kill; both reset on each
      level while the run's counters carry over.
- [x] NPC dialogue branches on `Kills Total` / `GhostBonus` via `@if` gates
      (`MissionNPC.dialog`, audited for reachability and gates).
- [x] Mission end picks a different `Ending` from `Kills Total` / `GhostBonus`. Loading the three
      ending scenes is the project's content and is open until those scenes exist.
- [x] The tally is robust to the two ways a change is not one kill: a multi-kill step
      (`add 3 to kills Zombie` counts three) and a save load (the restored total does not count
      again, and an older or smaller save brings the count down). `SmoothOperator` compares
      against `LevelKillsStart`, so a load into a kill-free level keeps it.
- [x] All new unit tests green (57 checks, 3543 passed / 5 failed — the 5 are the pre-existing
      RpgData sheet checks and the pre-existing variable-audit gaps for `Player1 Lives` /
      `Player2 Score`); Flax module build 0 errors; no new keywords added.
- [ ] Editor play-check: there is no scene to play yet, so the tally has only been driven
      headlessly.

## Risks / open questions
- **A message seam is only as good as its sender.** Both exploits the phase reacts to (an alarm, a
  takedown) need a line in the sheet that owns the deed; nothing in C# raises them.
- **A `.dialog` gate cannot be cleared mid-node.** `@if` holds until the next `@if`, so a node
  needs one gate per case — the greeting ships four lines for that reason, and a case with no
  gate would inherit its neighbour's.
- **`Ending` is a value, not a load.** The three ending scenes are content this phase does not
  author; until they exist, a mission end records the outcome and the backlog line only.
- **The label counts enemy deaths only.** `Kills Total` is the one number Task 16 G keeps exactly,
  so a game that counts lethal deeds which kill nobody (a scripted execution, a knockout it calls
  lethal) needs its own counter and its own label rule; the shipped one is kills vs takedowns.
- **Playstyle is run-wide, the three level values are per level.** A save restores all of them
  because they are ordinary globals (Task 30) — no save section of its own.
- **Cataloguing friction for `DESIGN.md §9` if a designer asks:** `when any enemy raises alarm` and
  `when me performs nonlethal takedown on nearest Guard by 1.5` are the two words this phase wanted
  and did not add; both are Phase 3/5's to add, with their own systems.

---

# Phase 11 — Map & Location Markers (Deus Ex-style world map)

Goal: a world/area map showing special locations (quest NPCs, safehouses, vendors, objectives),
where hovering a marker shows its description and clicking it can fast-travel or open a sub-menu.
Modeled on Deus Ex: HR's map screen — discoverable locations, objective pins, descriptions on hover.

**No new event-language keywords.** The map panel and its marker pins are authored as UI Control
actors in the scene (visuals in the editor, logic in text). Each marker reacts with existing
`when <thing> is hovered` / `clicked` + `set text of` / `set tooltip of` / `show`/`hide`.
Discovery state is an ordinary `my MapKnows_<name>` variable, so `hide Marker_X` until discovered,
and Phase 8 save/load restores discovered flags automatically.

One small generic C# bridge: `EventsManager` pushes the existing `Hovered` trigger for **UI
controls** (map pins on a panel) each frame, just like click routing already does for UI buttons
(Task 6/34). Today `when me is hovered` is documented for world actors only; this makes hover work
for UI markers too without hardcoding any marker name.

Depends on Phase 1 (FPS controls) + Phase 8 (save/load restores discovery flags).

### What shipped
- **The hook is `FPS_Temp.scene`, not a new scene.** `map ui` (a `UICanvas`) holds `MapPanel`
  (a tagged `ContainerControl`, inactive at start) with the three pins as child `Button`
  controls and `MapInfoLabel` beside them; `Sarif`, `SafehouseSpawn` and `SarifSpawn` are the
  world half. `Map.events` is a second `EventSheet` on `FPS_Player`, so `me` is the body that
  travels and the discovery `near` block measures from the player.
- **Two bridge corrections were needed, both generic.** The hover push was delivered only to the
  hovered control's own sheet, so a map sheet could not name a pin; it is now broadcast with the
  control in `Other`, like a click, and `when me is hovered` resolves against that control. Hover
  also picks the DEEPEST control under the cursor now, so a pin inside its panel answers instead
  of the panel.
- **The every-tick hover poll checks the trigger's name.** `PollHover` answers the sheet's own
  actor for `when me is hovered`, and still polls a name that IS that actor (`when Hotspot is
  hovered` on Hotspot's own sheet), but it skips a row naming somebody else — `when
  Marker_SarifHQ is hovered` on the player's sheet waits for the bridge's push, so the player
  being under the cursor cannot fire a pin's description.
- **One word gained a named shape.** `when <thing> is hovered` (e.g. `when Marker_Safehouse is
  hovered`) was rejected by the trigger shape list and then mis-read as a held key. The
  `hovered` row now lists the named shape and the classifier answers it with `RequireName`; no
  new word was added, and `when me is hovered` is unchanged.
- **Discovery is a flag, not a tag.** A Flax tag is authored and cannot follow a run, so the map
  re-derives every pin from `my MapKnows_<name>` each time it opens; Task 30's actor save carries
  those locals, so a reload keeps what the run found.
- **The example below is the shipped shape** (one `if` / `otherwise` toggle block: two
  `when M is pressed` blocks both answer the same push and would open then shut the map).

### Map structure (authored in scene, logic in text)

| Actor | Role |
|---|---|
| `MapPanel` | UI container holding all marker controls |
| `Marker_<Name>` | UI control per location (icon authored in editor) |
| `MapInfoLabel` | Label that receives the hovered marker's description |
| `map` | group tag on `MapPanel`, so one `show group` / `hide group` opens and closes the window; the pins ride with the panel |
| `MapKnows_<Name>` | the per-player discovery flag the sheet re-derives every pin from on open — a static tag cannot follow a run |

### Example `.events` — map screen (existing words only)

```text
# --- Map.events (a second sheet on FPS_Player; `me` is the player) ---

when M is pressed
  if my MapOpen is 1
  set my MapOpen to 0
  hide group map
  otherwise
  set my MapOpen to 1
  show group map
  hide Marker_Unknown
  set text of MapInfoLabel to "Hover a marker."
  if my MapKnows_SarifHQ is true
  show Marker_SarifHQ
  otherwise
  hide Marker_SarifHQ

# Hover a discovered marker → description label
when Marker_SarifHQ is hovered
  my MapOpen is 1
  set text of MapInfoLabel to "Sarif Industries HQ — quest giver"

when Marker_Safehouse is hovered
  my MapOpen is 1
  set text of MapInfoLabel to "Safehouse — save here"

# Click a marker → fast travel (if discovered)
when Marker_Safehouse is clicked
  my MapOpen is 1
  my MapKnows_Safehouse is true
  teleport me to SafehouseSpawn
  hide group map
  set my MapOpen to 0

# Discover a location (from a quest or exploration)
when me is near Sarif by 600
  unless my MapKnows_SarifHQ is true
  set my MapKnows_SarifHQ to true
  show Marker_SarifHQ
```

### Generic C# bridge — UI hover push

- [x] `Bridge/EventsManager.cs`: the frame hover check already existed; it now keeps the DEEPEST
  control under the cursor (a pin beats its panel) and broadcasts `Hovered` with the control in
  `Other`, so `when <thing> is hovered` and `when me is hovered` both answer it. No marker name
  is hardcoded, and world-actor hover is unchanged.
- [x] No changes to `Runtime/AwarenessRegistry.cs`, `Runtime/StealthSystem.cs`, `Runtime/CoverSystem.cs`
  — Phase 3 systems are untouched.
- [x] `WordRegistry.cs` gained the named shape of the existing `hovered` row (`when <thing> is
  hovered`); `EventParser.cs` needed nothing, because trigger shapes are built from the registry.
  `Runtime/Triggers.cs` answers the named shape with `RequireName` instead of falling through to
  the `<key> is held` fallback.
- [x] `keywords.html`: no new words, so no row was added; the variable audit still passes.

### Files
- [x] `Content/scenes/FPS_Temp.scene` — `map ui` canvas -> `MapPanel` (tagged `map`, inactive)
  with `Marker_SarifHQ`, `Marker_Safehouse`, `Marker_Unknown` and `MapInfoLabel`, plus `Sarif`,
  `SafehouseSpawn` and `SarifSpawn` in the world. (No separate `Map_Test.scene`: the phase is
  hooked into the FPS test scene the other FPS phases use.)
- [x] `Source/Game/GameFiles/Map.events` — map screen sheet (example above).
- [x] Unit tests: the sheet parses and the scene carries every named actor; hover writes the
  description label; discovery hides/shows a pin; click requires `my MapKnows_*` then teleports;
  the discovery flag survives a Task 30 capture/restore; a UI control's own sheet answers
  `when me is hovered`.

### Done-when
- [x] Open map → shows discovered markers only; undiscovered pins hidden.
- [x] Hover a pin → `MapInfoLabel` shows its description.
- [x] Click a discovered pin → player teleports to its world spawn; map closes.
- [x] Click an undiscovered pin → nothing happens.
- [x] Discovery flag saved/loaded (Task 30's actor save carries `my MapKnows_*`; Phase 8's own
  checkpoint UI is still open, so the round trip is proved headless rather than in a menu).
- [x] All new unit tests green; no new keywords added.
- [ ] Flax module build 0 errors (`Flax.Build` is not installed on this machine) and the editor
  play-check (press M, hover a pin, click it) — neither can run here.

---

# Overall acceptance (all phases)
- [ ] FPS player moves, looks, crouches, sprints, jumps, shoots (Phase 1).
- [ ] Praxis unlocks augs; active augs drain energy and affect gameplay (Phase 2).
- [ ] Guards detect via sight/sound/light; cover, peek, takedowns, body hiding work (Phase 3).
- [ ] Dialogue with choices, aug gates, disposition, VO, portraits (Phase 4).
- [ ] Hacking minigame, cameras, turrets, alarms, laser grids (Phase 5).
- [ ] Grid inventory (Phase 6 A–C), credits & vendors (6 D), crafting (6 E), weapon slots/ammo
  decisions recorded (6 F).
- [x] Objectives, quest log, XP, Praxis awards, mission fail/complete (Phase 7).
- [ ] Save/load, checkpoints, quicksave (Phase 8).
- [ ] Vents, ladders, keypads, notes, movable crates (Phase 9).
- [ ] Lethal/non-lethal tracking changes NPC dialogue (Phase 10).
- [x] Map shows/hides discovered markers, hover shows description, click fast-travels (Phase 11).
- [ ] All new unit tests green; Flax module build 0 errors; editor play-checks per phase clean.
- [ ] Vocabulary friction noted in `DESIGN.md §9`.

---

# Phase checklist

- [x] Phase 1 — FPS camera + look (mouse look, `lock cursor`)
- [x] Phase 2 — Augmentations & Praxis
- [x] Phase 3 — Stealth, Detection & Cover
- [ ] Phase 4 — Dialogue & Branching Conversations
- [x] Phase 5 — Hacking, Lockpicking & Security
- [x] Phase 6 — Grid Inventory, Economy & Vendors
- [x] Phase 7 — Quests, Objectives & XP/Leveling
- [ ] Phase 8 — Save / Load & Checkpoints
- [x] Phase 9 — Environmental Interactions
- [x] Phase 10 — Non-Lethal vs Lethal & Consequences
- [x] Phase 11 — Map & Location Markers

A phase is marked done when its code, sheets and tests have shipped; the items still open in each
phase's own Done-when are editor play-checks (and `Flax.Build`, which is not installed on this
machine).
