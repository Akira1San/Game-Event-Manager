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
- [ ] Guard patrols (`normal`), spots player (`hostile`), broadcasts `spotted` to allies.
- [ ] Ally goes `suspicious` and investigates Last Known Player Position.
- [ ] Suspicion decays back to `normal` after ~5s with no confirmation.
- [ ] Gunshot within radius puts nearby guards `suspicious`.
- [ ] Body found → `alarmed` → search LKP → `suspicious` → `normal`.
- [ ] Player in shadow is detected later than in light (sight radius narrowed).
- [ ] Snap to cover → peek shifts camera + aim; blind fire works without LOS.
- [ ] Non-lethal takedown puts guard to sleep; body can be dragged into dumpster and hidden.
- [ ] All new unit tests green; Flax module build 0 errors; no new keywords added.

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

# Phase 5 — Hacking Minigame & Security

Goal: terminal hacking (capture nodes, avoid detection, difficulty, aug modifiers), security cameras,
turrets, alarm panels, laser grids. Reuses Task 15 (UI binds/progress/sliders) for the hacking UI.

Depends on Phase 1 + Phase 2 (hacking aug reduces detection).

### New words
- [ ] `when <terminal> is hacked` — hack start trigger.
- [ ] `open hacking UI` / `close hacking UI` — show/hide minigame.
- [ ] `capture node <name>` — claim a node.
- [ ] `when hack detected` / `when hack complete` / `when hack failed` — outcome triggers.
- [ ] `set hack difficulty to <n>` / `my hack level is <n>` — difficulty + player hack aug.
- [ ] `add <n> to my hack progress` — progress bar.
- [ ] `spend <n> my AugEnergy on hack` — aug-assisted hack.
- [ ] `when <camera> sees me` — camera detection (cone FOV, distinct from NPC sight).
- [ ] `disable <camera>` / `enable <camera>` — hack or EMP bypass.
- [ ] `when <turret> targets me` / `turret <thing> fire at me` — turret lock-on/shooting.
- [ ] `when alarm is raised` / `when alarm is silenced` — global alarm state.
- [ ] `raise alarm` / `silence alarm`.
- [ ] `laser grid <thing> is active` / `deactivate <laser grid>` — hazard toggle.

### Bridge C#
- [ ] `Runtime/HackingGame.cs` (pure): node graph (capture nodes, detection paths, datastores), capture race, detection timer, difficulty scaling.
- [ ] `Runtime/SecuritySystem.cs`: `SecurityCamera` (cone FOV + range raycast, detection meter), `Turret` (tracks player, fires projectiles on lock, disable/hackable), `AlarmSystem` (global raised/silenced), `LaserGrid` (damage-over-time volume).
- [ ] `Bridge/FlaxActions`: hacking UI nodes as buttons/sliders; `CaptureNode`; camera detection meter; turret aim+fire; alarm toggles security behavior; laser grid damage tick.
- [ ] Hacking aug: reduces detection time, reveals paths, or auto-captures nodes.
- [ ] `WordRegistry.cs` + `EventParser.cs` + `keywords.html` rows.

### Files
- [ ] `Source/Game/GameFiles/Hacking.events` — terminal hack sheet.
- [ ] `Source/Game/GameFiles/Security.events` — camera/turret/alarm/laser sheets.
- [ ] `Content/scenes/Security_Test.scene` — camera, turret, alarm panel, laser grid, hackable terminal, player.
- [ ] Unit tests: capture race wins before detection; difficulty scales node count; disabled camera stops detecting; alarm raised → turrets aggressive.

### Done-when
- [ ] Hack a terminal → node graph appears; capture nodes before detection → success reward.
- [ ] Camera sees player → detection meter fills → alarm raised.
- [ ] Disable camera → it stops detecting.
- [ ] Turret targets and fires on lock; disabled turret stops firing.
- [ ] Alarm raised → all cameras/turrets switch to combat mode; silenced → back to idle.

---

# Phase 6 — Grid Inventory, Economy & Vendors

Goal: grid/Tetris inventory, weapon slots, ammo types, consumables, credits, buy/sell vendors,
crafting. The existing `my bag` (name+count) is reused as the text fallback; grid UI is new.

Depends on Phase 1 + `Tasks_2.md` Task 37 (items, bag & equipment).

### New words
- [ ] `add <thing> to my inventory at <x>,<y>` — grid slot placement.
- [ ] `remove <thing> from my inventory slot <n>`.
- [ ] `my inventory has <thing>` / `my inventory count of <thing>`.
- [ ] `set my Credits to <n>` / `add <n> to my Credits`.
- [ ] `buy <thing> for <n> credits` / `sell <thing> for <n> credits` — vendor transaction.
- [ ] `when <vendor> is traded with` — vendor open trigger.
- [ ] `show inventory` / `hide inventory` — grid UI toggle.
- [ ] `equip in slot <n>` / `unequip slot <n>` — weapon slot management.
- [ ] `combine <thing> with <thing> into <thing>` — crafting.

### Bridge C#
- [ ] `Runtime/GridInventory.cs`: 2D slot array, item width/height, overlap validation, drag-to-move.
- [ ] `Runtime/Economy.cs`: credits, vendor buy/sell price lists.
- [ ] `Runtime/CraftingRecipe.cs`: input items → output item, consumables consumed on craft.
- [ ] `Bridge/FlaxActions`: inventory grid UI (slot buttons, tooltips), vendor buy/sell dialogs, craft output.
- [ ] `WordRegistry.cs` + `EventParser.cs` + `keywords.html` rows.

### Files
- [ ] `Source/Game/GameFiles/Inventory.events` — player inventory sheet.
- [ ] `Source/Game/GameFiles/Vendor.events` — buy/sell sheet.
- [ ] `Content/scenes/Inventory_Test.scene` — inventory panel, vendor NPC, loot crates.
- [ ] Unit tests: grid placement validates overlap; buy deducts credits + adds item; craft consumes inputs.

### Done-when
- [ ] Pick up items → they occupy grid slots; `my inventory count of <thing>` reads correctly.
- [ ] Talk to vendor → buy/sell UI; buying deducts credits and adds item to inventory.
- [ ] Combine components → crafted item appears, inputs consumed.
- [ ] Equip in weapon slot → weapon active; switching slots changes the held weapon.

---

# Phase 7 — Quests, Objectives & XP/Leveling

Goal: mission objectives, quest log, mission failure, branching outcomes, XP table, Praxis
awards. Reuses Task 16 Part G (levels/stats) for the scoring baseline.

Depends on Phase 1 + Phase 2 (Praxis awards).

### New words
- [ ] `set objective "<id>" to "<text>"` / `show objective "<id>"` / `hide objective "<id>"`.
- [ ] `complete objective "<id>"` / `fail objective "<id>"`.
- [ ] `when objective "<id>" is completed` / `when all objectives are completed`.
- [ ] `set mission state to "<state>"` — "active"/"failed"/"complete".
- [ ] `when mission state becomes "failed"` — game over / restart.
- [ ] `add journal entry "<text>"` / `show journal`.
- [ ] `add <n> XP` / `my XP is <n>` / `my XP to next level is <n>`.
- [ ] `when my XP becomes <n>` — level-up trigger.
- [ ] `gain <n> Praxis` / `my Praxis is <n>`.
- [ ] `award <n> XP for "<reason>"` — e.g. stealth takedown, hack success.

### Bridge C#
- [ ] `Runtime/QuestManager.cs` (pure): objective registry, completion conditions, quest log UI, failure states.
- [ ] `Runtime/ProgressionSystem.cs`: XP table, level-ups grant Praxis points.
- [ ] `Bridge/FlaxActions`: objective tracker UI, journal panel, mission-failure → `load scene` checkpoint or `restart scene`.
- [ ] XP reasons: stealth takedown, hack success, exploration, objective completion; non-lethal vs lethal multipliers.
- [ ] `WordRegistry.cs` + `EventParser.cs` + `keywords.html` rows.

### Files
- [ ] `Source/Game/GameFiles/Quests.events` — mission objectives sheet.
- [ ] `Source/Game/GameFiles/Progression.events` — XP/Praxis sheet.
- [ ] `Content/scenes/Mission_Test.scene` — objective markers, journal UI, failure trigger.
- [ ] Unit tests: objective complete → tracker updates; all objectives complete → mission state complete; XP threshold → level-up + Praxis.

### Done-when
- [ ] Mission start → objectives shown; completing all → "Mission complete!" + next level.
- [ ] Failing an objective → mission state failed → game over/restart.
- [ ] XP awarded for actions; crossing a threshold grants a level + Praxis.
- [ ] Journal shows entries; objective tracker lists active objectives.

---

# Phase 8 — Save / Load & Checkpoints

Goal: full persistent state (globals, per-object vars, inventory, aug levels, quest flags, NPC
states, positions), named checkpoints, quicksave/load. Extends `save stats`/`load stats` (`save game`/`load game`
design already recorded in DESIGN §9).

Depends on Phase 1 + Phase 6 (inventory) + Phase 7 (quest flags).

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

Goal: vents, ladders, keypads, emails/notes (lore), movable objects (crates/boxes). Reuses Task 7
G4 phases 3–4 (jump, ladders) and Task 15 (UI).

Depends on Phase 1.

### New words
- [ ] `crawl into vent <thing>` / `crawl out of vent` — vent mode (smaller collider, slower speed).
- [ ] `climb ladder <thing>` — vertical movement along ladder (already in G4 phase 4).
- [ ] `enter keypad <thing>` — opens code-entry UI.
- [ ] `set code of <keypad> to <digits>` / `when code of <keypad> is entered` — code check.
- [ ] `read <note>` / `show note "<text>"` — lore popup.
- [ ] `push <thing>` / `pull <thing>` — sustained drag of physics crates (distinct from `push` impulse).
- [ ] `stack <thing> on <thing>` — physics stacking.

### Bridge C#
- [ ] `Runtime/VentVolume.cs`: trigger volume swaps player to crouch/small-collider mode, reroutes movement.
- [ ] `Runtime/Ladder.cs` (G4 phase 4 reuse): X/Z lock to ladder axis, Y climb, span clamp, `me is climbing` condition.
- [ ] `Bridge/FlaxActions`: `EnterKeypad` (numeric-entry UI, compares to stored code, unlocks door on match); `ReadNote` (lore popup UI); `DragObject` (sustained drag of a physics body); `StackObject` (snap-onto placement).
- [ ] `WordRegistry.cs` + `EventParser.cs` + `keywords.html` rows.

### Files
- [ ] `Source/Game/GameFiles/Environment.events` — vent/ladder/keypad/note sheets.
- [ ] `Content/scenes/Environment_Test.scene` — vent shaft, ladder, keypad door, note, movable crates.
- [ ] Unit tests: keypad wrong code → denied; right code → door unlocks; vent crawl shrinks collider.

### Done-when
- [ ] Crawl into vent → smaller collider + slower speed; crawl out restores normal.
- [ ] Keypad: enter wrong code → denied; right code → door unlocks/open.
- [ ] Read note → lore text popup; close → back to game.
- [ ] Push a crate → sustained drag; stack crate on another → physics stack holds.

---

# Phase 10 — Non-Lethal vs Lethal & Consequences

Goal: track playstyle (stealth/combat/lethal/non-lethal); NPCs and story react to kill count,
takedowns, hacks, alerts. Reuses Phase 3 (takedowns) + Phase 5 (hacking).

Depends on Phase 1 + Phase 3 + Phase 5.

### New words
- [ ] `my Playstyle is "stealth" / "combat" / "lethal" / "nonlethal"` — tracked state.
- [ ] `when nonlethal takedown performed` / `when lethal takedown performed` — playstyle triggers.
- [ ] `set my LethalCount to <n>` / `my LethalCount is higher than <n>` — consequence gate.
- [ ] `set my StealthCount to <n>` / `my StealthCount is higher than <n>`.
- [ ] NPC dialogue changes based on `my LethalCount` / `my StealthCount` (reuse Phase 4 dialogue gates).

### Bridge C#
- [ ] `Runtime/ConsequenceTracker.cs` (pure): tallies kills/takedowns/hacks/alerts; exposed as readable vars for dialogue conditions.
- [ ] `Bridge/FlaxActions`: on lethal takedown/kill → increment `LethalCount`; on non-lethal → `StealthCount`; on hack success / alarm raised → respective counters.
- [ ] `WordRegistry.cs` + `EventParser.cs` + `keywords.html` rows.

### Files
- [ ] `Source/Game/GameFiles/Consequences.events` — tally sheet.
- [ ] Unit tests: lethal kill increments LethalCount; dialogue gate `my LethalCount is higher than 5` changes NPC line.

### Done-when
- [ ] Lethal takedown → `LethalCount` rises; non-lethal → `StealthCount` rises.
- [ ] NPC dialogue branches on `my LethalCount` / `my StealthCount`.
- [ ] Playstyle string reflects dominant approach.

---

# Overall acceptance (all phases)
- [ ] FPS player moves, looks, crouches, sprints, jumps, shoots (Phase 1).
- [ ] Praxis unlocks augs; active augs drain energy and affect gameplay (Phase 2).
- [ ] Guards detect via sight/sound/light; cover, peek, takedowns, body hiding work (Phase 3).
- [ ] Dialogue with choices, aug gates, disposition, VO, portraits (Phase 4).
- [ ] Hacking minigame, cameras, turrets, alarms, laser grids (Phase 5).
- [ ] Grid inventory, credits, vendors, crafting (Phase 6).
- [ ] Objectives, quest log, XP, Praxis awards, mission fail/complete (Phase 7).
- [ ] Save/load, checkpoints, quicksave (Phase 8).
- [ ] Vents, ladders, keypads, notes, movable crates (Phase 9).
- [ ] Lethal/non-lethal tracking changes NPC dialogue (Phase 10).
- [ ] All new unit tests green; Flax module build 0 errors; editor play-checks per phase clean.
- [ ] Vocabulary friction noted in `DESIGN.md §9`.
