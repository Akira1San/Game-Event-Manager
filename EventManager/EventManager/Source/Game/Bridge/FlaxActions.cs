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

        public static void Execute(EventContext context, ActionSpec spec)
        {
            // `selected units ...` / `selected buildings ...` / `selected ...` (Task 29 Part D):
            // the order runs once per selected actor, with `me` bound to that actor, so a single
            // command-card button commands the whole selection. A card button on one unit's sheet
            // and a card button on the shared Game sheet therefore behave the same.
            if (spec.HasSelectionScope)
            {
                ExecuteOnSelection(context, spec);
                return;
            }
            switch (spec.Verb)
            {
                case ActionVerb.Jump:
                    Jump(context, spec);
                    break;

                case ActionVerb.WallJump:
                    WallJump(context, spec);
                    break;

                case ActionVerb.Climb:
                    StartClimb(context, spec);
                    break;

                case ActionVerb.StopClimbing:
                    StopClimb(context.Me as Actor);
                    break;

                case ActionVerb.Crouch:
                    SetStance(context, BodyStance.Crouch);
                    break;

                case ActionVerb.Stand:
                    SetStance(context, BodyStance.Stand);
                    break;

                case ActionVerb.ToggleCrouch:
                    SetStance(context, Stance.Toggle(StanceOf(context)));
                    break;

                case ActionVerb.Sprint:
                    SetPace(context, BodyPace.Sprint);
                    break;

                case ActionVerb.Walk:
                    SetPace(context, BodyPace.Walk);
                    break;

                case ActionVerb.ToggleSprint:
                    SetPace(context, Sprint.Toggle(PaceOf(context)));
                    break;

                case ActionVerb.Move:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                    {
                        WarnOnce("\u201Cmove me\u201D needs to run on an actor's sheet — the global Game sheet has no body to move.");
                        return;
                    }
                    MovedThisTick.Add(me);
                    context.Runtime.Wander.Clear(me);
                    bool physics = context.Sheet != null && context.Sheet.UsePhysicsMovement;
                    PhysicsMoveMode mode = ResolveMoveMode(me, physics);
                    if (!string.IsNullOrEmpty(spec.Thing))
                    {
                        var target = ResolveThing(context, spec.Thing) as Actor;
                        if (target != null)
                        {
                            double speed = ResolveNumber(context, spec) * PaceSpeedFactor(context);
                            Vector3 heading;
                            if (spec.AroundWalls)
                            {
                                // `move toward <thing> ... around walls` (Task 7 G2): steer around
                                // what blocks the chase. One probe while clear; a short fan or a
                                // wall tangent only when it is blocked.
                                heading = SteerAroundWalls(context, me, target, speed);
                            }
                            else
                            {
                                // A plain chase ends any wall negotiation from an earlier line.
                                context.Runtime.Steering.Clear(me);
                                // Ground chase: use the XZ delta only. A player standing higher than
                                // the enemy (a raised platform, another actor's pivot at chest
                                // height) would otherwise tilt the walk upward and lift the body off
                                // the floor instead of closing the horizontal gap.
                                var delta = new Vector3(
                                    target.Position.X - me.Position.X, 0f,
                                    target.Position.Z - me.Position.Z);
                                float length = delta.Length;
                                heading = length > 0.001f ? delta / length : Vector3.Zero;
                            }
                            if (heading != Vector3.Zero)
                            {
                                // Other bodies are not walls for a chase (two enemies used to
                                // wedge); space them with a small sidestep instead.
                                heading = NudgeAroundNeighbours(context, me, target, heading);
                                MoveSubject(me, heading, speed, mode, ignoreCharacters: true);
                                if (spec.FaceForward)
                                    FaceHeading(me, heading);
                            }
                        }
                        else
                        {
                            context.Runtime.Steering.Clear(me);
                        }
                        break;
                    }
                    context.Runtime.Steering.Clear(me);
                    Vector3 moveHeading = DirectionOf(me, spec.Dir);
                    // `Move Relative To Camera` (Task_FPS Phase 2): forward is where the view
                    // looks, so A/D strafe without ever turning the body.
                    if (context.Sheet != null && context.Sheet.MoveRelativeToCamera)
                        moveHeading = CameraRelativeDirection(me, spec.Dir, moveHeading);
                    // A crouched actor keeps its pace words and walks at half speed; a sprinting
                    // one keeps them too and multiplies what it asked for.
                    MoveSubject(me, moveHeading, ResolveNumber(context, spec) * PaceSpeedFactor(context), mode);
                    break;
                }
                case ActionVerb.StopMoving:
                {
                    var mover = context.Me as Actor;
                    for (int i = Moves.Count - 1; i >= 0; i--)
                        if (Moves[i].Subject == mover && !Moves[i].FaceTarget)
                            Moves.RemoveAt(i);
                    // A dynamic body keeps its velocity until something brakes it.
                    if (mover != null && context.Sheet != null && context.Sheet.UsePhysicsMovement)
                        BrakeBody(mover);
                    context.Runtime.Wander.Clear(mover);
                    // A cancelled chase forgets its committed side, so the next one starts fresh.
                    context.Runtime.Steering.Clear(mover);
                    break;
                }
                case ActionVerb.Wander:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                    {
                        WarnOnce("\u201Cwander\u201D needs to run on an actor's sheet \u2014 the global Game sheet has no body to walk.");
                        break;
                    }
                    // `wander speed 5 duration 2`: a fresh random heading every 20-60 ticks (or
                    // the authored duration); the walk itself happens in Step.
                    context.Runtime.Wander.Start(me, ResolveNumber(context, spec), spec.Duration);
                    break;
                }
                case ActionVerb.DebugSight:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                    {
                        WarnOnce("\u201Cdebug\u201D needs to run on an actor's sheet \u2014 the global Game sheet has no body to draw around.");
                        break;
                    }
                    // The post is resolved now, not at draw time, so the ring follows the actor the
                    // sheet named even if a second one with that name appears later.
                    Actor post = spec.HasPostRadius ? ResolveThing(context, spec.Thing) as Actor : null;
                    if (spec.HasPostRadius && post == null)
                        WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D for the debug post ring.");
                    context.Runtime.Sight.Set(me, spec.HasSightRadius ? spec.Number : 0, post,
                        spec.HasPostRadius ? spec.PostRadius : 0);
                    // Flax keeps DebugDraw shapes out of the Game view until that view's own
                    // "Show Debug Draw" is ticked, and a silent overlay reads as "the word did
                    // nothing". One line here is the only place the game can say so.
                    WarnOnce("Sight overlay on \u2014 if nothing appears in the Game view, right-click it and tick \u201CShow Debug Draw\u201D (Flax hides DebugDraw shapes there by default).");
                    break;
                }
                case ActionVerb.DebugOff:
                    context.Runtime.Sight.Clear(context.Me);
                    break;
                case ActionVerb.Still:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                        break;
                    StopMovingSubject(me);
                    context.Runtime.Wander.SetStill(me);
                    // A still actor keeps facing its target; nearest Player is the useful default
                    // and an explicit `face Player` later just replaces this tracker.
                    var target = ResolveThing(context, "nearest Player") as Actor;
                    if (target != null)
                        Remember(new OngoingMove { Subject = me, Target = target, FaceTarget = true });
                    break;
                }
                case ActionVerb.Select:
                    ExecuteSelect(context, spec);
                    break;
                case ActionVerb.Deselect:
                    ExecuteDeselect(context, spec);
                    break;
                case ActionVerb.Focus:
                    SetControlFocus(spec.Thing, true);
                    break;
                case ActionVerb.Unfocus:
                    SetControlFocus(spec.Thing, false);
                    break;
                case ActionVerb.Navigate:
                    if (EventsManager.Instance == null || !EventsManager.Instance.NavigateFocus(spec.Dir))
                        WarnOnce($"\u201Cnavigate {spec.Dir}\u201D needs a focusable UI control in the scene — add a Button, TextBox or Slider, or tick Auto Focus on a custom control.");
                    break;
                case ActionVerb.Tween:
                    StartTween(context, spec);
                    break;
                case ActionVerb.MovePlatform:
                    StartPlatform(context, spec);
                    break;
                case ActionVerb.Turn:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                        return;
                    if (!PhysicsMovement.IsTurnDirection(spec.Dir))
                    {
                        WarnOnce($"\u201Cturn\u201D needs \u201Cleft\u201D or \u201Cright\u201D, like \u201Cturn left degrees 90\u201D.");
                        break;
                    }
                    // Rotation only: yaw around the actor's own up axis, never a position change.
                    double degrees = PhysicsMovement.SignedTurnDegrees(spec.Dir, ResolveNumber(context, spec));
                    me.Orientation = Quaternion.Multiply(me.Orientation, Quaternion.Euler(0, (float)degrees, 0));
                    break;
                }
                case ActionVerb.LookAt:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                        break;
                    if (spec.Thing == "there")
                    {
                        Vector3? clicked = LastClickPosition;
                        if (!clicked.HasValue)
                        {
                            WarnOnce("\u201Clook at there\u201D needs a clicked position first \u2014 click somewhere in the scene to set it.");
                            break;
                        }
                        // Flattened onto the body's own height, so looking at a point on the floor
                        // yaws the model instead of tipping it face-down. Same rule as the
                        // `facing forward` qualifier.
                        var heading = new Vector3(clicked.Value.X - me.Position.X, 0f,
                            clicked.Value.Z - me.Position.Z);
                        if (heading.LengthSquared < 1e-6f)
                            break; // clicked straight under the body: there is no heading to turn onto
                        // Rotation only; a one-shot snap that never touches Position.
                        me.LookAt(me.Position + heading);
                        break;
                    }
                    var target = ResolveThing(context, spec.Thing) as Actor;
                    if (target == null)
                    {
                        WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to look at.");
                        break;
                    }
                    // Rotation only; a one-shot snap that never touches Position. Flattened for
                    // the same reason as the `face` tracker: a target on the same spot would
                    // otherwise pitch the body over instead of leaving its yaw alone.
                    FaceHeading(me, target.Position - me.Position);
                    break;
                }
                case ActionVerb.Face:
                {
                    var target = ResolveThing(context, spec.Thing) as Actor;
                    var me = context.Me as Actor;
                    if (me == null)
                        break;
                    if (target == null)
                    {
                        WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to face.");
                        break;
                    }
                    // Continuous rotation-only tracker; a new face target replaces the old one.
                    Remember(new OngoingMove { Subject = me, Target = target, FaceTarget = true });
                    break;
                }
                case ActionVerb.Teleport:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                        break;
                    var to = ResolveThing(context, spec.To) as Actor;
                    if (to == null)
                    {
                        WarnOnce($"I couldn't find \u201C{spec.To}\u201D to teleport to.");
                        break;
                    }
                    TeleportSubject(me, to.Position);
                    break;
                }
                case ActionVerb.SaveCheckpoint:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                    {
                        WarnOnce("\u201Csave checkpoint\u201D needs to run on an actor's sheet — the global Game sheet has no body to remember.");
                        break;
                    }
                    // The runtime cannot read a transform, so the pose is taken here and written
                    // as four per-actor variables that a save file already carries (Task 36 F).
                    Quaternion orientation = me.Orientation;
                    var pose = new CheckpointPose
                    {
                        X = me.Position.X,
                        Y = me.Position.Y,
                        Z = me.Position.Z,
                        Yaw = Checkpoints.YawOf(orientation.X, orientation.Y, orientation.Z, orientation.W),
                    };
                    Checkpoints.Save(context.Variables, me, pose);
                    break;
                }
                case ActionVerb.Respawn:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                    {
                        WarnOnce("\u201Crespawn\u201D needs to run on an actor's sheet — the global Game sheet has no body to move.");
                        break;
                    }
                    var at = ResolveThing(context, spec.To) as Actor;
                    if (at == null)
                    {
                        WarnOnce($"I couldn't find \u201C{spec.To}\u201D to respawn at.");
                        break;
                    }
                    // Same warp as `teleport me to`: moves, pushes, fall speed, the jump flags and
                    // any climb are cleared and a dynamic body is stopped. Health, state and
                    // animation stay the sheet's business.
                    TeleportSubject(me, at.Position);
                    break;
                }
                case ActionVerb.Push:
                {
                    var target = ResolveThing(context, spec.Thing) as Actor;
                    if (target == null)
                    {
                        WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to push.");
                        break;
                    }
                    double strength = ResolveNumber(context, spec);
                    ApplyPush(target, spec.Dir, strength);
                    // `for <n> seconds` keeps shoving on later ticks (TK4 knockback). Without it
                    // this stays the historical single-tick nudge.
                    if (spec.Duration > 0)
                    {
                        for (int i = Pushes.Count - 1; i >= 0; i--)
                            if (Pushes[i].Target == target)
                                Pushes.RemoveAt(i);
                        Pushes.Add(new OngoingPush
                        {
                            Target = target,
                            Dir = spec.Dir,
                            Strength = strength,
                            Remaining = spec.Duration,
                        });
                    }
                    break;
                }
                case ActionVerb.Parent:
                {
                    var child = ResolveThing(context, spec.Thing) as Actor;
                    var newParent = ResolveThing(context, spec.To) as Actor;
                    if (child != null && newParent != null)
                        child.Parent = newParent;
                    else if (child == null)
                        WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to parent.");
                    else
                        WarnOnce($"I couldn't find \u201C{spec.To}\u201D to parent \u201C{spec.Thing}\u201D to.");
                    break;
                }
                case ActionVerb.Unparent:
                {
                    var child = ResolveThing(context, spec.Thing) as Actor;
                    if (child != null)
                        child.Parent = null;
                    else
                        WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to unparent.");
                    break;
                }
                case ActionVerb.Scale:
                {
                    var target = ResolveThing(context, spec.Thing) as Actor;
                    if (target != null)
                    {
                        float s = (float)ResolveNumber(context, spec);
                        target.Scale = new Vector3(s, s, s);
                    }
                    else
                        WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to scale.");
                    break;
                }
                case ActionVerb.Goto:
                {
                    var me = context.Me as Actor;
                    if (me == null)
                    {
                        WarnOnce("\u201Cgoto\u201D needs to run on an actor's sheet — the global Game sheet has no body to move.");
                        break;
                    }
                    // A `goto` with no `speed` walks at the unit's own `my Speed` (100 for a sheet
                    // that never set one), so a Marine that wrote `set my Speed to 90` moves at 90
                    // rather than the bare fallback 5; an explicit `speed <n>` still wins.
                    double gotoSpeed = spec.AmountNode == null
                        ? OrderManager.MoveSpeedOf(context.Variables, me)
                        : spec.Number;
                    context.Runtime.Wander.Clear(me);
                    if (spec.Thing == "there")
                    {
                        var clickPos = LastClickPosition;
                        // `by` measures against a body, and the click point is the destination
                        // itself, so there is nothing to stand off from.
                        if (spec.HasStopBy)
                            WarnOnce("\u201Cgoto there by \u2026\u201D has no body to stand off from — the clicked point is the destination, so the `by` is ignored.");
                        if (!clickPos.HasValue)
                        {
                            WarnOnce("\u201Cgoto there\u201D needs a clicked position first — click somewhere in the scene to set it.");
                            break;
                        }
                        // Selected units take their own formation slot around the click
                        // (Task 23 Part C) instead of all walking to one point.
                        Vector3 clickTarget = FormationSlot(context.Runtime, me, clickPos.Value);
                        // A click is an XZ point, not a height. The ray lands on whatever is under
                        // the cursor — a guard's chest, a rock's side, or the y = 0 fallback plane
                        // when the floor's own collider is paper-thin — so taking its Y lifted or
                        // sank the body (a click on an enemy's torso floated the hero). A ground
                        // unit keeps its own height and lets the NavMesh waypoints carry the
                        // floor; a flyer already holds its altitude above. Otherwise `goto there`
                        // reads the click as a destination in three dimensions, which is not
                        // what pointing at the ground means.
                        // A flyer takes the straight line and never asks the NavMesh (Task 28 Part B).
                        if (IsFlyingActor(me))
                        {
                            RememberDirectMove(me, clickTarget, gotoSpeed, spec.FaceForward);
                            break;
                        }
                        clickTarget.Y = me.Position.Y;
                        NavRouteAnswer clickAnswer = QueryNavRoute(me.Position, clickTarget,
                            out Vector3[] clickPath);
                        if (NavRoute.Stops(clickAnswer))
                        {
                            // The mesh answered and the way is closed: stop here, and let the
                            // sheet hear `when path blocked` for the walk that did not happen.
                            context.Runtime.Orders.ReportPathBlocked(context.Runtime, me);
                            WarnPathBlocked(me, "the clicked spot");
                            break;
                        }
                        if (NavRoute.WalksStraight(clickAnswer))
                        {
                            // A click just off the baked mesh, a mesh Flax is still baking, or a
                            // level with no mesh at all: nothing is in the way, so walk one
                            // straight waypoint in the same body mode a route would have used.
                            WarnNoNavRoute(me, "the clicked spot");
                            clickPath = DirectRoute(clickTarget);
                        }
                        Remember(new OngoingMove
                        {
                            Subject = me,
                            Goto = true,
                            // `goto there facing forward` turns the body onto the heading it
                            // walks, exactly like `goto <thing> facing forward` already did.
                            FaceForward = spec.FaceForward,
                            HasPositionTarget = true,
                            PositionTarget = clickTarget,
                            Path = clickPath,
                            PathIndex = 0,
                            Speed = gotoSpeed,
                            Mode = ResolveMoveMode(me, context.Sheet != null && context.Sheet.UsePhysicsMovement),
                        });
                        break;
                    }
                    var target = ResolveThing(context, spec.Thing) as Actor;
                    if (target == null)
                    {
                        WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to goto it.");
                        break;
                    }
                    // `goto <thing> by <n>` plants the feet n cm short of the target. The clamp is
                    // arithmetic on the destination, not a condition the sheet polls: a 0.1 s poll
                    // at 100 cm/s can sit 10 cm past its gate before it looks, and two bodies
                    // closing on each other overshoot twice over, which is how the hero ended up
                    // inside a guard this clause walks to. The target keeps moving, so the sheet's
                    // own retick still re-issues the walk as it goes.
                    bool stopsShort = spec.HasStopBy && spec.StopBy > 0;
                    Vector3 walkPoint = target.Position;
                    if (stopsShort)
                    {
                        OrderManager.ApproachPoint(me.Position.X, me.Position.Z,
                            target.Position.X, target.Position.Z, spec.StopBy,
                            out double stopX, out double stopZ);
                        walkPoint = new Vector3((float)stopX, target.Position.Y, (float)stopZ);
                    }
                    // An air-versus-air chase meets at the target's height (Task 28 Part B), and
                    // the route is the straight line rather than a NavMesh path.
                    if (IsFlyingActor(me))
                    {
                        if (!stopsShort)
                            ChaseAltitude(context.Runtime, me, target);
                        RememberDirectMove(me, walkPoint, gotoSpeed, spec.FaceForward);
                        break;
                    }
                    NavRouteAnswer chaseAnswer = QueryNavRoute(me.Position, walkPoint,
                        out Vector3[] path);
                    if (NavRoute.Stops(chaseAnswer))
                    {
                        // Both ends are on the mesh and there is no way between them: the chase
                        // really stops, and the sheet hears `when path blocked`.
                        context.Runtime.Orders.ReportPathBlocked(context.Runtime, me);
                        WarnPathBlocked(me, $"\u201C{target.Name}\u201D");
                        break;
                    }
                    if (NavRoute.WalksStraight(chaseAnswer))
                    {
                        // Off the navmesh (pushed, or spawned there): walk a tick toward the
                        // closest navigable point so a later `goto` can path again, instead of
                        // freezing the chase forever. With nothing on the mesh to walk to, the
                        // chase carries on along the straight line rather than stopping dead.
                        if (StepOntoNavMesh(context, me, gotoSpeed))
                            break;
                        WarnNoNavRoute(me, $"\u201C{target.Name}\u201D");
                        path = DirectRoute(walkPoint);
                    }
                    Remember(new OngoingMove
                    {
                        Subject = me,
                        // A stop-short walk ends on a point, not on the body: with `Target` set the
                        // move would keep re-aiming at the pivot and walk the clamp away.
                        Target = stopsShort ? null : target,
                        HasPositionTarget = stopsShort,
                        PositionTarget = walkPoint,
                        Goto = true,
                        FaceForward = spec.FaceForward,
                        Path = path,
                        PathIndex = 0,
                        Speed = gotoSpeed,
                        Mode = ResolveMoveMode(me, context.Sheet != null && context.Sheet.UsePhysicsMovement),
                    });
                    break;
                }
                case ActionVerb.Destroy:
                {
                    object target = ResolveThing(context, spec.Thing);
                    if (target is Actor actor)
                    {
                        // Raise BuildingDestroyed only for actors placed as buildings, so
                        // `destroy Explosion` / `destroy other` stay ordinary destructions.
                        bool wasBuilding = context.Runtime.Construction.IsBuilding(actor);
                        string building = context.Runtime.Construction.BuildingOf(actor);
                        context.Runtime.Construction.Destroyed(context.Variables, actor);
                        context.Runtime.Production.Destroyed(actor);
                        context.Runtime.Orders.Destroyed(actor);
                        if (wasBuilding && !string.IsNullOrEmpty(building))
                        {
                            context.Runtime.RaisePushAll(new PushSignal
                            {
                                Kind = TriggerKind.BuildingDestroyed,
                                Name = building,
                                Other = actor,
                            });
                        }
                        ForgetSubject(context, actor);
                        FlaxEngine.Object.Destroy(actor, 0f);
                    }
                    break;
                }
                case ActionVerb.Bounce:
                    BounceProjectile(context);
                    break;
                case ActionVerb.Explode:
                    ExplodeProjectile(context, spec);
                    break;
                case ActionVerb.Fly:
                    FlyTo(context, spec);
                    break;
                case ActionVerb.LiftOff:
                    LiftOffBuilding(context, spec);
                    break;
                case ActionVerb.Land:
                    LandBuilding(context);
                    break;
                case ActionVerb.Aim:
                    StartAim(context, spec);
                    break;
                case ActionVerb.CancelAim:
                    CancelAim(context);
                    break;
                case ActionVerb.Damage:
                    DamageTarget(context, spec);
                    break;
                case ActionVerb.DamageArea:
                    DamageArea(context, spec);
                    break;
                case ActionVerb.AddBuff:
                    BuffCommands.ExecuteAdd(context, spec);
                    break;
                case ActionVerb.RemoveBuff:
                    BuffCommands.ExecuteRemove(context, spec);
                    break;
                case ActionVerb.Spawn:
                    Spawn(context, spec);
                    break;
                case ActionVerb.SpawnItem:
                    SpawnLootItem(context, spec, spec.To, spec.Rarity);
                    break;
                case ActionVerb.RollLoot:
                    SpawnLootItem(context, spec, "me", spec.Rarity);
                    break;
                case ActionVerb.Cast:
                    CastSpell(context, spec);
                    break;
                case ActionVerb.SpendSkillPoint:
                    SpendSkillPoint(context, spec);
                    break;
                case ActionVerb.ResetSkills:
                    ResetSkills(context);
                    break;
                case ActionVerb.PlaceBuilding:
                    Place(context, spec);
                    break;
                case ActionVerb.CancelBuild:
                    CancelBuild(context, spec);
                    break;
                case ActionVerb.Train:
                    Train(context, spec);
                    break;
                case ActionVerb.CancelTraining:
                    CancelTraining(context, spec);
                    break;
                case ActionVerb.Research:
                    ResearchUpgrade(context, spec);
                    break;
                case ActionVerb.CancelResearch:
                    CancelResearchUpgrade(context, spec);
                    break;
                case ActionVerb.PutOnCooldown:
                    PutOnCooldown(context, spec);
                    break;
                case ActionVerb.AttackMove:
                    StartAttackMove(context, spec);
                    break;
                case ActionVerb.AttackOrder:
                    StartAttack(context, spec);
                    break;
                case ActionVerb.Gather:
                    StartGather(context, spec);
                    break;
                case ActionVerb.Repair:
                    StartRepair(context, spec);
                    break;
                case ActionVerb.StopOrder:
                    StopOrder(context);
                    break;
                case ActionVerb.HoldPosition:
                    HoldPosition(context);
                    break;
                case ActionVerb.AddOrderToQueue:
                    AddOrderToQueue(context);
                    break;
                case ActionVerb.ClearOrders:
                    ClearOrders(context);
                    break;
                case ActionVerb.SetRallyPoint:
                    SetRallyPoint(context, spec);
                    break;
                case ActionVerb.SpawnPrefab:
                    SpawnPrefab(context, spec);
                    break;
                case ActionVerb.SpawnScene:
                    SpawnScene(context, spec);
                    break;
                case ActionVerb.AddScene:
                    AddScene(context, spec);
                    break;
                case ActionVerb.UnloadScene:
                    UnloadScene(context, spec);
                    break;
                case ActionVerb.PlaySound:
                    PlaySound(context, spec);
                    break;
                case ActionVerb.PlayMusic:
                    StartMusic(context, spec, false);
                    break;
                case ActionVerb.LoopMusic:
                    StartMusic(context, spec, true);
                    break;
                case ActionVerb.StopMusic:
                    StopMusicSource();
                    context.Runtime.Audio.StopMusic();
                    break;
                case ActionVerb.FadeMusic:
                    // The bridge advances the ramp each tick, so the music source's volume is
                    // already the mix's level: no coroutine, no engine tween (Task 31 Part C).
                    context.Runtime.Audio.FadeMusicTo(spec.Number, spec.Duration);
                    break;
                case ActionVerb.DuckMusic:
                    context.Runtime.Audio.DuckMusic(spec.Number, spec.Duration);
                    break;
                case ActionVerb.SetMusicVolume:
                {
                    var mix = context.Runtime.Audio;
                    mix.SetMusicVolume(ResolveNumber(context, spec));
                    context.Runtime.Variables.SetGlobal(AudioMix.MusicVariable, ValueBox.OfNumber(mix.Music));
                    MusicGlobalSeen = mix.Music;
                    break;
                }
                case ActionVerb.SetSoundVolume:
                {
                    var mix = context.Runtime.Audio;
                    mix.SetSoundVolume(ResolveNumber(context, spec));
                    context.Runtime.Variables.SetGlobal(AudioMix.SoundVariable, ValueBox.OfNumber(mix.Sound));
                    break;
                }
                case ActionVerb.SetMasterVolume:
                {
                    var mix = context.Runtime.Audio;
                    mix.SetMasterVolume(ResolveNumber(context, spec));
                    context.Runtime.Variables.SetGlobal(AudioMix.MasterVariable, ValueBox.OfNumber(mix.Master));
                    break;
                }
                case ActionVerb.StopSound:
                {
                    var me = context.Me as Actor;

                    // The actor's own AudioSource (the one you drop on it in the editor).
                    if (me != null)
                        me.FindActor<AudioSource>()?.Stop();

                    // And everything `play sound` spawned for this actor (all, from the global sheet).
                    for (int i = ActiveSounds.Count - 1; i >= 0; i--)
                    {
                        var (owner, source) = ActiveSounds[i];
                        if (source == null)
                        {
                            ActiveSounds.RemoveAt(i);
                            continue;
                        }
                        if (me != null && owner != me)
                            continue;
                        source.Stop();
                        FlaxEngine.Object.Destroy(source);
                        ActiveSounds.RemoveAt(i);
                    }
                    break;
                }
                case ActionVerb.PlayParticle:
                    PlayParticle(context, spec);
                    break;
                case ActionVerb.StopParticle:
                    StopParticle(context, spec);
                    break;
                case ActionVerb.SetLightIntensity:
                    SetLightIntensity(context, spec);
                    break;
                case ActionVerb.SetLightColor:
                    SetLightColor(context, spec);
                    break;
                case ActionVerb.SetLightRange:
                    SetLightRange(context, spec);
                    break;
                case ActionVerb.EnableLight:
                    SetLightEnabled(context, spec, true);
                    break;
                case ActionVerb.DisableLight:
                    SetLightEnabled(context, spec, false);
                    break;
                case ActionVerb.ToggleLight:
                    ToggleLight(context, spec);
                    break;
                case ActionVerb.PlayAnim:
                    PlayAnim(context, spec);
                    break;
                case ActionVerb.LoopAnim:
                    LoopAnim(context, spec);
                    break;
                case ActionVerb.StopAnim:
                    StopAnim(context, spec);
                    break;
                case ActionVerb.SetAnimSpeed:
                    SetAnimSpeed(context, spec);
                    break;
                case ActionVerb.SetRootMotion:
                    SetRootMotion(context, spec);
                    break;
                case ActionVerb.CameraFollow:
                    StartCameraFollow(context, spec);
                    break;

                case ActionVerb.ShakeCamera:
                    StartCameraShake(context, spec);
                    break;
                case ActionVerb.CameraLooksAt:
                    StartCameraLookAt(context, spec);
                    break;
                case ActionVerb.CameraAt:
                    StartCameraAt(context, spec);
                    break;
                case ActionVerb.CameraSwitch:
                    StartCameraSwitch(context, spec);
                    break;
                case ActionVerb.CameraFree:
                    FreeCamera(context);
                    break;
                case ActionVerb.ZoomCamera:
                    ZoomCamera(context, spec);
                    break;
                case ActionVerb.PanCamera:
                    PanCamera(context, spec);
                    break;
                case ActionVerb.Hide:
                    SetActive(context, spec.Thing, false);
                    break;
                case ActionVerb.Show:
                    SetActive(context, spec.Thing, true);
                    break;
                case ActionVerb.ShowGroup:
                    SetGroupVisible(context, spec.Thing, true);
                    break;
                case ActionVerb.HideGroup:
                    SetGroupVisible(context, spec.Thing, false);
                    break;
                case ActionVerb.ShowText:
                    ShowHudText(spec.Thing);
                    break;
                case ActionVerb.HideText:
                    HideHudText();
                    break;
                case ActionVerb.RestartScene:
                {
                    Scene[] scenes = Level.Scenes;
                    if (scenes.Length > 0)
                        ReplaceScene(scenes[0].ID);
                    break;
                }
                case ActionVerb.LoadScene:
                    LoadSceneByName(spec.Thing);
                    break;
                case ActionVerb.SaveGame:
                case ActionVerb.Autosave:
                {
                    // Task 30 Part E: the runtime half captures globals, sheets and spawns; the
                    // bridge supplies the scene and the engine transform reads.
                    if (spec.Verb == ActionVerb.Autosave)
                        SaveGames.Autosave(context.Runtime, CaptureSaveScene(),
                            CaptureSaveTransform, CaptureSaveActive, CaptureSaveParent, Warn);
                    else
                        SaveGames.Save(context.Runtime, spec.Thing, CaptureSaveScene(),
                            CaptureSaveTransform, CaptureSaveActive, CaptureSaveParent, Warn);
                    break;
                }
                case ActionVerb.LoadGame:
                {
                    SaveGames.Load(context.Runtime, spec.Thing, LoadLevel, name => AddSavedScene(name), Warn,
                        FindSaveActor,
                        source => EventsManager.Instance?.ProgramForSource(source),
                        ApplySaveTransform, ApplySaveActive,
                        CreateSavedSpawned, FinishSavedSpawned, SetSaveParent);
                    break;
                }
                case ActionVerb.DeleteSave:
                    SaveGames.Delete(context.Runtime, spec.Thing, Warn);
                    break;
                case ActionVerb.QuitGame:
                    Debug.LogWarning("QuitGame action triggered — calling Engine.Exit");
                    Engine.Exit(0, FatalErrorType.None);
                    break;
                case ActionVerb.Print:
                    Debug.LogWarning($"Event print: {spec.Thing}");
                    break;
                case ActionVerb.SetTimeScale:
                {
                    float s = (float)ResolveNumber(context, spec);
                    Time.TimeScale = s;
                    Debug.LogWarning($"Event print: time scale set to {s}");
                    break;
                }
                case ActionVerb.RevealArea:
                    context.Runtime.Fog.RevealAround(context.Me, ResolveNumber(context, spec));
                    break;
                case ActionVerb.HideArea:
                    context.Runtime.Fog.HideAround(context.Me, ResolveNumber(context, spec));
                    break;
                case ActionVerb.SetVisibility:
                    context.Runtime.Fog.SetVisionRadius(context.Me, ResolveNumber(context, spec));
                    break;
                case ActionVerb.MarkTerrain:
                    MarkTerrain(context, spec);
                    break;
            }
        }

    }
}
