using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        public static void Step(float deltaTime)
        {
            DeltaTime = deltaTime;
            MovedThisTick.Clear();
            StepAltitude();
            StepSprint(deltaTime);
            // Held bodies: one spring per grab, applied as a force so the physics engine still
            // resolves the collisions. Gated on the dictionary, so a scene that never grabs pays
            // nothing (Task_FPS Phase 9 Part C).
            StepGrabs();
            StepAugs(deltaTime);
            StepAudio(deltaTime);
            for (int i = ActiveSounds.Count - 1; i >= 0; i--)
                if (ActiveSounds[i].Source == null)
                    ActiveSounds.RemoveAt(i);
            for (int i = Moves.Count - 1; i >= 0; i--)
            {
                OngoingMove move = Moves[i];
                if (move.Subject == null || move.Subject.Scene == null)
                {
                    Moves.RemoveAt(i);
                    continue;
                }
                // `goto there` deliberately has no actor Target — only a clicked PositionTarget.
                // Keep it alive; named-target and face moves still need their actor.
                if (!move.HasPositionTarget && (move.Target == null || move.Target.Scene == null))
                {
                    Moves.RemoveAt(i);
                    continue;
                }
                if (move.FaceTarget)
                    // Flattened like `facing forward`: an unflattened LookAt pitches the model hard
                    // when the target stands at nearly the same spot (a hero inside the body), and
                    // a near-zero heading flips it onto its face. FaceHeading keeps the yaw and
                    // leaves the current rotation alone when there is no heading to turn onto.
                    FaceHeading(move.Subject, move.Target.Position - move.Subject.Position);
                else if (move.Goto)
                {
                    if (move.Path == null || move.PathIndex >= move.Path.Length)
                    {
                        FinishGoto(move);
                        Moves.RemoveAt(i);
                        continue;
                    }
                    Vector3 waypoint = move.Path[move.PathIndex];
                    // A waypoint on ground this unit cannot cross ends the walk with
                    // `when path blocked` instead of running into the water (Task 22 Part B).
                    if (!IsFlyingActor(move.Subject) && TerrainBlocksStep(move.Subject, waypoint))
                    {
                        var blockedRuntime = EventsManager.Instance?.Runtime;
                        if (blockedRuntime != null)
                            blockedRuntime.Orders.ReportPathBlocked(blockedRuntime, move.Subject);
                        Moves.RemoveAt(i);
                        continue;
                    }
                    Vector3 delta = waypoint - move.Subject.Position;
                    float length = delta.Length;
                    bool reached = length < 0.001f ||
                                   PhysicsMovement.ReachesWaypoint(length, move.Speed, DeltaTime);
                    if (length >= 0.001f)
                    {
                        // Full speed on the approach; a landing speed on the tick that reaches
                        // the waypoint, so a body neither overshoots nor stalls for a frame.
                        double speed = PhysicsMovement.PathSpeed(length, move.Speed, DeltaTime);
                        MoveSubject(move.Subject, delta / length, speed, move.Mode);
                        if (move.FaceForward)
                            FaceHeading(move.Subject, delta);
                    }
                    if (reached)
                    {
                        // Only the transform path teleports; bodies are swept/moved into place.
                        if (move.Mode == PhysicsMoveMode.Transform)
                            move.Subject.Position = waypoint;
                        move.PathIndex++;
                        if (move.PathIndex >= move.Path.Length)
                        {
                            FinishGoto(move);
                            Moves.RemoveAt(i);
                        }
                    }
                }
            }

            // Orders promoted while the move loop was running start here, after the loop,
            // so they cannot mutate the list mid-iteration.
            if (PendingOrderMoves.Count > 0)
            {
                var pending = new List<Actor>(PendingOrderMoves);
                PendingOrderMoves.Clear();
                var orderRuntime = EventsManager.Instance?.Runtime;
                if (orderRuntime != null)
                {
                    foreach (Actor actor in pending)
                    {
                        UnitOrder next = orderRuntime.Orders.CurrentOrderOf(actor);
                        if (next != null && actor != null && actor.Scene != null)
                            BeginOrderMove(orderRuntime, actor, next,
                                OrderManager.MoveSpeedOf(orderRuntime.Variables, actor));
                    }
                }
            }

            // Ladders: hold the climber on the ladder's axis and drive its height, clamped to the
            // ladder's span. Reaching either end ends the climb so the sheet can step off.
            if (Climbs.Count > 0)
            {
                var climbs = new List<KeyValuePair<Actor, OngoingClimb>>(Climbs);
                foreach (var pair in climbs)
                {
                    Actor climber = pair.Key;
                    OngoingClimb climb = pair.Value;
                    if (climber == null || climber.Scene == null || climb.Ladder == null || climb.Ladder.Scene == null)
                    {
                        StopClimb(climber);
                        continue;
                    }
                    double height = PhysicsMovement.ClimbStep(
                        climber.Position.Y, climb.Bottom, climb.Top, climb.Speed, climb.Direction, DeltaTime);
                    Vector3 ladderSpot = climb.Ladder.Position;
                    Vector3 target = new Vector3(ladderSpot.X, (float)height, ladderSpot.Z);
                    CharacterController character = EventSheet.FindCharacterController(climber);
                    if (character != null && IsAncestorOrSelf(character, climber))
                        character.Move(target - climber.Position);
                    else
                        climber.Position = target;
                    MovedThisTick.Add(climber);
                    if (PhysicsMovement.ClimbFinished(height, climb.Bottom, climb.Top, climb.Direction))
                        StopClimb(climber);
                }
            }

            // Scripted jumps: an actor with no physics body (or a kinematic one) rises and falls
            // along its own little arc, so `jump` works in the plain transform mode too.
            if (ScriptedJumps.Count > 0)
            {
                var jumps = new List<KeyValuePair<Actor, ScriptedJump>>(ScriptedJumps);
                foreach (var pair in jumps)
                {
                    Actor jumper = pair.Key;
                    ScriptedJump jump = pair.Value;
                    if (jumper == null || jumper.Scene == null)
                    {
                        ScriptedJumps.Remove(jumper);
                        if (jumper != null)
                            JumpsSpent.Remove(jumper);
                        continue;
                    }
                    PhysicsMovement.JumpStep(jump.Height, jump.VelocityY, Math.Abs(Physics.Gravity.Y), DeltaTime,
                        out double height, out double velocity);
                    jump.Height = height;
                    jump.VelocityY = velocity;
                    jumper.Position = new Vector3(jumper.Position.X, (float)(jump.BaseY + height), jumper.Position.Z);
                    MovedThisTick.Add(jumper);
                    if (PhysicsMovement.JumpLanded(jump.Height, jump.VelocityY))
                    {
                        ScriptedJumps.Remove(jumper);
                        JumpsSpent.Remove(jumper); // landed: `jump again` is available once more
                    }
                }
            }

            // Sustained pushes: keep shoving for the authored time, so a bullet's knockback
            // lasts long enough to see instead of a single 1/60 s nudge.
            for (int i = Pushes.Count - 1; i >= 0; i--)
            {
                OngoingPush push = Pushes[i];
                double remaining = PhysicsMovement.PushRemaining(push.Remaining, DeltaTime);
                if (push.Target == null || push.Target.Scene == null || remaining <= 0)
                {
                    Pushes.RemoveAt(i);
                    continue;
                }
                push.Remaining = remaining;
                ApplyPush(push.Target, push.Dir, push.Strength);
            }

            // Moving platforms: advance each ping-pong sweep and apply the per-tick delta
            // through the subject's PhysicsMoveMode. Snap to the exact endpoint at each leg
            // so there is no drift across legs.
            for (int i = Platforms.Count - 1; i >= 0; i--)
            {
                PhysicsMovement.OngoingPlatform platform = Platforms[i];
                Actor actor = platform.Subject as Actor;
                if (actor == null || actor.Scene == null)
                {
                    Platforms.RemoveAt(i);
                    continue;
                }
                int legDirection = platform.Direction;
                bool legDone = platform.Advance(DeltaTime);
                double start = AxisValue(platform.StartX, platform.StartY, platform.StartZ, platform.Axis);
                Vector3 target = actor.Position;
                SetAxisValue(ref target, platform.Axis, start + platform.AxisOffset);
                Vector3 delta = target - actor.Position;
                ApplyPlatformDelta(actor, delta, platform.Mode, DeltaTime);
                if (legDone)
                {
                    // Snap to the exact endpoint so there is no drift across legs.
                    double endpointOffset = legDirection > 0 ? platform.Distance : 0.0;
                    Vector3 exact = actor.Position;
                    SetAxisValue(ref exact, platform.Axis, start + endpointOffset);
                    actor.Position = exact;
                    if (platform.Mode == PhysicsMoveMode.Dynamic)
                    {
                        RigidBody body = FindBody(actor);
                        if (body != null)
                            body.LinearVelocity = Vector3.Zero;
                    }
                }
            }

            // Tweens: advance every in-flight tween, write the interpolated value, and fire
            // `when tween <thing> ends` on the tick it completes (final value is applied first).
            for (int i = LiveTweens.Count - 1; i >= 0; i--)
            {
                LiveTween live = LiveTweens[i];
                if (live.Subject == null || live.Subject.Scene == null)
                {
                    LiveTweens.RemoveAt(i);
                    continue;
                }
                bool done = live.Track.Advance(deltaTime);
                ApplyTween(live);
                if (!done)
                    continue;
                LiveTweens.RemoveAt(i);
                EventsManager.Instance?.HandleTweenEnd(live.Subject, live.Track.Name);
            }

            // One-shots: fire `when anim "<clip>" ends` once, after the clip's length.
            // Collect first: the trigger may immediately play another clip (mutating AnimStates).
            List<(Actor Actor, string Clip)> ended = null;
            foreach (var pair in AnimStates)
            {
                AnimState state = pair.Value;
                if (!state.OneShot || Time.GameTime < state.EndTime)
                    continue;
                state.OneShot = false;
                if (pair.Key is Actor actor)
                    (ended ??= new List<(Actor, string)>()).Add((actor, state.Name));
            }
            if (ended != null)
            {
                foreach (var (actor, clip) in ended)
                    EventsManager.Instance?.HandleAnimEnd(actor, clip);
            }

            // A layered one-shot ends the same way: `when anim "Shoot" ends` has to fire for
            // `play anim "Shoot" upper body`, or the documented stop-the-layer event never runs.
            if (UpperStates.Count > 0)
            {
                List<(Actor Actor, string Clip)> upperEnded = null;
                foreach (var pair in UpperStates)
                {
                    UpperState upper = pair.Value;
                    if (!upper.OneShot || Time.GameTime < upper.EndTime)
                        continue;
                    upper.OneShot = false;
                    (upperEnded ??= new List<(Actor, string)>()).Add((pair.Key, upper.Name));
                }
                if (upperEnded != null)
                {
                    foreach (var (actor, clip) in upperEnded)
                        EventsManager.Instance?.HandleAnimEnd(actor, clip);
                }
            }

            // One-shot particles: when a tracked non-looping effect stops emitting on its own,
            // fire `when particle "<name>" ends` on its actor's sheet(s).
            var particleEnded = new List<(Actor Actor, string Name)>();
            foreach (var pair in ParticleStates)
            {
                var actor = pair.Key as Actor;
                var state = pair.Value;
                if (actor == null || actor.Scene == null || state.Effect == null || state.Effect.Scene == null)
                {
                    particleEnded.Add((actor, state.Name));
                    continue;
                }
                bool nowPlaying = state.Effect.ParticlesCount > 0;
                if (state.OneShot && state.WasPlaying && !nowPlaying)
                    particleEnded.Add((actor, state.Name));
                state.WasPlaying = nowPlaying;
            }
            foreach (var (actor, name) in particleEnded)
            {
                EventsManager.Instance?.HandleParticleEnd(actor, name);
                ParticleStates.Remove(actor);
            }

            // `wander`: walk each wandering actor along its current random heading, and pick a
            // new heading when the leg's ticks run out.
            var wanderRuntime = EventsManager.Instance?.Runtime;
            if (wanderRuntime != null)
            {
                StepWanderers(wanderRuntime);
#if FLAX_EDITOR
                // `debug sight ...`: the editor-play overlay, drawn after the tick so it sits on
                // this frame's positions. Nothing is compiled into a game build.
                DrawSightDebug(wanderRuntime);
#endif
            }

            // Every camera rig target is read from this runtime's own camera state. A subject
            // that left the scene drops out of its own slot, so losing the followed actor does not
            // also cancel an aim that still has a live target.
            CameraState cam = Cam;
            if (cam != null)
            {
                cam.ForgetDead(target => target is Actor body && body.Scene == null);

                // `camera follows <thing>` is placed by EventsManager.UpdateCameraFollow after
                // the tick, which eases the move with this tick's delta: writing the position
                // here as well would snap it and throw the damping away.

                // `camera looks at <thing>`: keep the scene camera aimed at the target each tick,
                // so the aim tracks a moving target and switching targets is smooth.
                Actor lookAt = cam.LookAtTarget as Actor;
                if (lookAt != null)
                {
                    Actor camera = FlaxWorld.FindCamera();
                    if (camera != null)
                        LookAtNoRoll(camera, lookAt.Position);
                }

                // `camera at <thing>`: snap the camera to the target's position each tick
                // (with the default top-down offset so zoom stays consistent).
                Actor snap = cam.AtTarget as Actor;
                if (snap != null)
                {
                    Actor camera = FlaxWorld.FindCamera();
                    if (camera != null)
                        camera.Position = snap.Position + ToVector3(cam.AtOffset);
                }

                // `shake camera ...` (Task 21 Part E): applied last, on top of whatever the rig
                // wrote this tick, so following, snapping and aiming all keep working while the
                // view wobbles.
                StepCameraShake(cam);
            }

            // Damage numbers are painted after the camera has finished moving, so a projected
            // number lands where the frame will actually draw the victim (Task 37 F15).
            StepDamageNumbers();
        }

        /// <summary>
        /// Steps every jumping <c>CharacterController</c> actor that nothing else moved this tick,
        /// so a plain `jump` (Space with no `move` held) actually leaves the ground instead of only
        /// moving when the player also walks. Actors already moved this tick
        /// (<see cref="MovedThisTick"/>) already got CharacterStep from their move/path and are
        /// skipped to avoid applying gravity twice. Call once per frame after all move actions
        /// have run.
        /// </summary>
        public static void StepJumpingCharacters()
        {
            if (JumpingCharacters.Count == 0)
                return;
            var jumpers = new List<Actor>(JumpingCharacters);
            foreach (Actor jumper in jumpers)
            {
                if (jumper == null || jumper.Scene == null)
                {
                    JumpingCharacters.Remove(jumper);
                    JumpsSpent.Remove(jumper);
                    continue;
                }
                if (MovedThisTick.Contains(jumper))
                    continue; // the move/path action already applied CharacterStep this tick
                CharacterController character = EventSheet.FindCharacterController(jumper);
                if (character == null || !IsAncestorOrSelf(character, jumper))
                    continue;
                PhysicsMovement.CharacterMotion motion;
                if (!CharacterMotions.TryGetValue(jumper, out motion))
                    continue;
                bool controllerGrounded = IsCharacterGrounded(character, jumper);
                PhysicsMovement.CharacterStep(
                    0.0, 0.0, 0.0, 0.0,
                    motion.FallSpeed, motion.AirX, motion.AirZ,
                    false, Math.Abs(Physics.Gravity.Y), PhysicsMovement.GroundStickSpeed, DeltaTime,
                    out double cx, out double cy, out double cz,
                    out double newFallSpeed, out double newAirX, out double newAirZ);
                motion.FallSpeed = newFallSpeed;
                motion.AirX = newAirX;
                motion.AirZ = newAirZ;
                if (controllerGrounded && newFallSpeed <= 0f)
                {
                    JumpingCharacters.Remove(jumper);
                    JumpsSpent.Remove(jumper); // landed: `jump again` is available once more
                }
                else
                {
                    character.Move(new Vector3((float)cx, (float)cy, (float)cz));
                }
            }
        }
    }
}
