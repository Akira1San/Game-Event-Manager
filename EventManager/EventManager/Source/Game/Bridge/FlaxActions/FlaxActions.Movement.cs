using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        private static void Remember(OngoingMove move)
        {
            // A new goto for the same subject replaces any previous goto (target may differ).
            if (move.Goto)
            {
                for (int i = Moves.Count - 1; i >= 0; i--)
                    if (Moves[i].Subject == move.Subject && Moves[i].Goto)
                        Moves.RemoveAt(i);

                // If subject is already at the target (within ArrivalSlack), clear the arrival contact
                // so PollArrival can re-arm when the same waypoint is chosen again.
                if (move.Subject != null && move.Target != null)
                {
                    // Horizontal (XZ) distance keeps arrival re-arming consistent with the
                    // 2D PollArrival check, so a height gap can't hold the contact open.
                    double sx = move.Subject.Position.X - move.Target.Position.X;
                    double sz = move.Subject.Position.Z - move.Target.Position.Z;
                    double distance = System.Math.Sqrt(sx * sx + sz * sz);
                    if (distance <= EventRuntime.ArrivalSlack)
                        EventRuntime.ClearArrivalContact(move.Subject, move.Target);
                }
            }
            else
            {
                // A new face target replaces the previous tracker: two trackers would fight
                // over the same orientation every tick.
                if (move.FaceTarget)
                {
                    for (int i = Moves.Count - 1; i >= 0; i--)
                        if (Moves[i].Subject == move.Subject && Moves[i].FaceTarget)
                            Moves.RemoveAt(i);
                }
                foreach (OngoingMove existing in Moves)
                {
                    if (existing.Subject == move.Subject && existing.Target == move.Target &&
                        existing.FaceTarget == move.FaceTarget && existing.FaceForward == move.FaceForward && existing.Goto == move.Goto)
                        return;
                }
            }
            Moves.Add(move);
        }

        /// <summary>
        /// Picks how this subject moves this tick: transform (default), character controller,
        /// dynamic body or kinematic body. Resolved once per move so every tick follows the same
        /// rule and a destroyed/removed body simply falls back to transform.
        /// </summary>
        private static PhysicsMoveMode ResolveMoveMode(Actor subject, bool physics)
        {
            CharacterController character = physics ? EventSheet.FindCharacterController(subject) : null;
            RigidBody body = physics ? FindBody(subject) : null;
            PhysicsMoveMode mode = PhysicsMovement.ModeFor(
                physics, character != null, body != null, body != null && body.IsKinematic);

            // The controller must carry (or be above) the sheet actor. A controller tucked under
            // a plain parent would move the visual while `me` stays put — pathfinding and
            // `arrives at` read `me.Position`, so fall back to the transform path and say why.
            if (mode == PhysicsMoveMode.Character && !IsAncestorOrSelf(character, subject))
            {
                WarnOnce($"\"{subject.Name}\" uses physics movement, but its CharacterController is a child — the events can't follow it. Put the EventSheet on the CharacterController actor with the mesh under it.");
                return PhysicsMoveMode.Transform;
            }

            // The event runtime feeds gravity itself (Task 12 C) so a grounded character is
            // deterministic and `goto` can land exactly. Turn the controller's own gravity off
            // rather than applying it twice.
            if (mode == PhysicsMoveMode.Character && character.AutoGravity)
            {
                character.AutoGravity = false;
                WarnOnce($"\"{subject.Name}\": physics movement feeds CharacterController gravity, so its AutoGravity was turned off (otherwise it would fall twice as fast).");
            }

            // A fast dynamic body must not tunnel through a wall between ticks. The body stays
            // under the event runtime's control, so enabling CCD is always the right default.
            if (mode == PhysicsMoveMode.Dynamic && body != null && !body.UseCCD)
                body.UseCCD = true;

            return mode;
        }

        /// <summary>
        /// Moves an actor for one tick in the chosen mode. Transform assigns Position;
        /// a CharacterController walks with collide-and-slide <c>Move</c>; a dynamic RigidBody
        /// uses velocity; a kinematic RigidBody gets a swept move, so collisions and CCD apply.
        /// </summary>
        /// <summary>Stops the actor's walking moves (an ongoing `face` tracker stays) and brakes a
        /// physics body, used by `still`.</summary>
        private static void StopMovingSubject(Actor mover)
        {
            if (mover == null)
                return;
            for (int i = Moves.Count - 1; i >= 0; i--)
                if (Moves[i].Subject == mover && !Moves[i].FaceTarget)
                    Moves.RemoveAt(i);
            var sheet = EventsManager.Instance?.Runtime?.FindSheetFor(mover);
            if (sheet != null && sheet.UsePhysicsMovement)
                BrakeBody(mover);
        }

        /// <summary>
        /// `wander`: walk each wandering actor one tick along its current random heading. The
        /// heading and its 20-60 tick life live in <see cref="Wanderer"/> so the timing is
        /// testable; this only turns degrees into a world direction.
        /// </summary>
        private static void StepWanderers(EventRuntime runtime)
        {
            foreach (object key in runtime.Wander.ActiveActors())
            {
                var actor = key as Actor;
                if (actor == null || actor.Scene == null)
                {
                    runtime.Wander.Clear(key);
                    continue;
                }
                runtime.Wander.Advance(actor, DeltaTime);
                if (!runtime.Wander.TryGetLeg(actor, out WanderLeg leg))
                    continue;
                Vector3 direction = WanderHeading(actor, leg);

                // A wall in front ends the leg instead of walking through it: transform moves
                // ignore colliders, and a body shoved inside geometry also loses line of sight
                // (the ray starts in the wall), which reads as "the zombie can't see me".
                double step = leg.Speed * DeltaTime + WanderProbe;
                if (WanderBlocked(actor, direction, (float)step))
                {
                    // New heading next tick. Turn to face it only when it is walkable: turning on
                    // every blocked tick is what made a body pinned to a wall spin in place.
                    leg.AngleDegrees = Wanderer.RandomAngle();
                    Vector3 next = WanderHeading(actor, leg);
                    if (!WanderBlocked(actor, next, (float)step))
                        actor.LookAt(actor.Position + next);
                    continue;
                }

                var sheet = runtime.FindSheetFor(actor);
                PhysicsMoveMode mode = ResolveMoveMode(actor, sheet != null && sheet.UsePhysicsMovement);
                MovedThisTick.Add(actor);
                MoveSubject(actor, direction, leg.Speed, mode);
                // Wander walks the way `goto ... facing forward` does: the body turns to face
                // the heading it is walking, so a shambling zombie never slides sideways.
                actor.LookAt(actor.Position + direction);
            }
        }

        /// <summary>
        /// Half the widest horizontal extent of an actor's collider, and the height of the
        /// collider's middle above the actor's origin. 0 means "no collider" — a plain mesh
        /// actor keeps moving exactly as before.
        ///
        /// Transform movement writes <c>Position</c>, so PhysX never resolves anything for it: an
        /// actor carrying a box walks that box straight into a wall. The old guard probed a fixed
        /// 8 cm ahead, which is smaller than half a zombie's box, so the body still sank in — and
        /// a RigidBody under it then got ejected and spun while it freed itself. Probing by the
        /// actor's own size is what stops the box at the surface instead.
        /// </summary>
        private static bool TryColliderFootprint(Actor actor, out float radius, out float centreY)
        {
            radius = 0f;
            if (!TryColliderExtents(actor, out float halfX, out float halfZ, out centreY))
                return false;
            radius = Math.Max(halfX, halfZ);
            return radius > 0f;
        }

        /// <summary>
        /// The two horizontal half-extents of an actor's widest collider. A heading only needs the
        /// extent it travels along (the support distance of the box), so the body stops at the wall
        /// it is actually facing instead of hovering a half-width away on its narrow side.
        /// </summary>
        private static bool TryColliderExtents(Actor actor, out float halfX, out float halfZ, out float centreY)
        {
            halfX = 0f;
            halfZ = 0f;
            centreY = 0f;
            if (actor == null)
                return false;
            GatherCollider(actor, ref halfX, ref halfZ, ref centreY);
            return halfX > 0f || halfZ > 0f;
        }

        private static void GatherCollider(Actor node, ref float halfX, ref float halfZ, ref float centreY)
        {
            if (node == null || !node.IsActive)
                return;
            if (node is BoxCollider box)
            {
                float boxX = Math.Abs(box.Size.X * node.Scale.X) * 0.5f;
                float boxZ = Math.Abs(box.Size.Z * node.Scale.Z) * 0.5f;
                if (Math.Max(boxX, boxZ) > Math.Max(halfX, halfZ))
                {
                    float localY = node.Parent == null ? 0f : node.Position.Y - node.Parent.Position.Y;
                    centreY = localY + box.Center.Y * node.Scale.Y;
                }
                if (boxX > halfX)
                    halfX = boxX;
                if (boxZ > halfZ)
                    halfZ = boxZ;
            }
            else if (node is SphereCollider sphere)
            {
                float sphereRadius = Math.Abs(sphere.Radius * node.Scale.X);
                if (sphereRadius > Math.Max(halfX, halfZ))
                    centreY = node.Parent == null ? 0f : node.Position.Y - node.Parent.Position.Y;
                if (sphereRadius > halfX)
                    halfX = sphereRadius;
                if (sphereRadius > halfZ)
                    halfZ = sphereRadius;
            }
            foreach (Actor child in node.Children)
                GatherCollider(child, ref halfX, ref halfZ, ref centreY);
        }

        /// <summary>Distance from the collider's middle to its surface along a ground heading
        /// (the support function of the box).</summary>
        private static float ExtentAlong(float halfX, float halfZ, Vector3 heading)
        {
            return Math.Abs(heading.X) * halfX + Math.Abs(heading.Z) * halfZ;
        }

        /// <summary>The point a wall probe should start from: the middle of the actor's collider.</summary>
        private static Vector3 ColliderCastPoint(Actor actor)
        {
            return TryColliderFootprint(actor, out _, out float centreY)
                ? actor.Position + Vector3.Up * centreY
                : actor.Position;
        }

        /// <summary>
        /// True when a transform step of <paramref name="step"/> along <paramref name="direction"/>
        /// would push the actor's own collider into something solid. Actors without a collider are
        /// never blocked (nothing of theirs can intersect). The probe starts at the collider's
        /// middle and adds the extent the box presents **along that heading**, so a long-sided box
        /// stops at the wall instead of hovering a half-width away. Character colliders are ignored
        /// when <paramref name="ignoreCharacters"/> is set (the wall-aware chase), which is what
        /// lets two chasers pass each other instead of wedging; <see cref="Separation"/> then keeps
        /// them spaced.
        /// </summary>
        private static bool StepBlocked(Actor actor, Vector3 direction, float step, bool ignoreCharacters = false)
        {
            if (!TryColliderExtents(actor, out float halfX, out float halfZ, out _))
                return false;
            var heading = new Vector3(direction.X, 0f, direction.Z);
            if (heading.LengthSquared < 1e-6f)
                return false;
            heading = Vector3.Normalize(heading);
            float extent = ExtentAlong(halfX, halfZ, heading);
            Vector3 start = ColliderCastPoint(actor);
            if (!Physics.LineCastAll(start, start + heading * (step + extent), out var hits, ~0u, true))
                return false;
            foreach (var hit in hits)
            {
                var hitActor = hit.Collider as Actor;
                if (hitActor == null)
                    return true; // geometry without an actor (terrain, a static collider, ...)
                if (IsAncestorOrSelf(actor, hitActor))
                    continue; // the mover's own collider (or a child's)
                if (ignoreCharacters && IsCharacterActor(hitActor))
                    continue; // another character: spacing is Separation's job, not a wall
                return true;
            }
            return false;
        }

        /// <summary>
        /// True when a collider belongs to an event-driven actor (anything with an EventSheet on it
        /// or an ancestor) rather than to world geometry like the floor or a wall. Used to keep a
        /// chase from treating other bodies as walls.
        /// </summary>
        private static bool IsCharacterActor(Actor colliderActor)
        {
            EventRuntime runtime = EventsManager.Instance?.Runtime;
            if (runtime == null)
                return false;
            for (Actor node = colliderActor; node != null && !(node is Scene); node = node.Parent)
                if (runtime.FindSheetFor(node) != null)
                    return true;
            return false;
        }

        /// <summary>The world heading for one wander leg.</summary>
        private static Vector3 WanderDirection(WanderLeg leg)
        {
            double radians = leg.AngleDegrees * Math.PI / 180.0;
            return new Vector3((float)Math.Sin(radians), 0f, (float)Math.Cos(radians));
        }

        /// <summary>
        /// The leg's heading, unless the actor has drifted off the navmesh — then the closest
        /// navigable point becomes the heading, so a wanderer walks itself back onto the mesh
        /// (and can chase again) instead of wandering further away.
        /// </summary>
        private static Vector3 WanderHeading(Actor actor, WanderLeg leg)
        {
            Vector3 forward = WanderDirection(leg);
            if (!Navigation.FindClosestPoint(actor.Position, out Vector3 onMesh))
                return forward; // no navmesh in this level: plain straight-line wandering
            Vector3 off = onMesh - actor.Position;
            off.Y = 0f;
            if (off.Length <= WanderNavMeshLeash)
                return forward;
            return Vector3.Normalize(off);
        }

        /// <summary>True when something that is not this actor (a wall, a prop) sits within
        /// <paramref name="distance"/> along <paramref name="heading"/>. An actor with a collider
        /// is probed from the middle of that collider and by its own half-width
        /// (<see cref="StepBlocked"/>), so the box stops at the wall instead of half inside it.</summary>
        private static bool WanderBlocked(Actor actor, Vector3 heading, float distance)
        {
            if (TryColliderFootprint(actor, out _, out _))
                return StepBlocked(actor, heading, distance);
            if (!Physics.LineCastAll(actor.Position, actor.Position + heading * distance, out var hits, ~0u, true))
                return false;
            foreach (var hit in hits)
            {
                var hitActor = hit.Collider as Actor;
                if (hitActor == null)
                    return true; // geometry without an actor (a collider child, terrain, ...)
                if (!ReferenceEquals(hitActor, actor) && !IsAncestorOrSelf(actor, hitActor))
                    return true;
            }
            return false;
        }

        private static void MoveSubject(Actor subject, Vector3 direction, double speed, PhysicsMoveMode mode,
            bool ignoreCharacters = false)
        {
            // A flying unit travels level (Task 28 Part A): navmesh waypoints and a target's own Y
            // never pull it down, and StepAltitude re-applies its height every tick.
            bool flying = IsFlyingActor(subject);
            if (flying)
                direction.Y = 0f;
            // Axis freeze (Task_FPS Phase 5 Part D): a ticked axis is one this actor cannot walk
            // along, so the heading loses that component before any body mode sees it. A heading
            // that was entirely along a frozen axis leaves nothing to do — stand still rather than
            // slide somewhere the actor never asked to go.
            AxisFreeze frozen = FrozenAxes(subject);
            if (frozen != AxisFreeze.None)
            {
                AxisConstraint.Heading(frozen, direction.X, direction.Y, direction.Z,
                    out double freeX, out double freeY, out double freeZ);
                if (AxisConstraint.StopsMove(freeX, freeY, freeZ))
                    return;
                direction = new Vector3((float)freeX, (float)freeY, (float)freeZ);
            }
            float step = (float)PhysicsMovement.MoveStep(speed, DeltaTime);
            // A hitched (or paused) frame used to multiply the step by the hitch length, which
            // reads as a body lurching or jumping through a wall; `MoveStep` clamps it instead.
            // A flyer clears terrain, props and buildings alike (Task 28 Part B): it travels the
            // XZ plane at its own height, so nothing under it is a wall and no body mode applies.
            if (flying)
            {
                subject.Position = subject.Position + direction * step;
                return;
            }
            // Terrain (Task 22 Part B): a unit never steps onto ground its own type cannot cross.
            // Checked for every mode, before the body is told to move.
            if (TerrainBlocksStep(subject, subject.Position + direction * step))
                return;
            switch (mode)
            {
                case PhysicsMoveMode.Character:
                {
                    CharacterController character = EventSheet.FindCharacterController(subject);
                    if (character == null)
                        break; // body vanished mid-move: leave the actor where it is

                    // Grounded characters walk; airborne ones keep only a wall jump's drift (no
                    // air steering). A short ray below the capsule respects the character's slope
                    // limit, and `IsGrounded` covers contact cases the ray is too short to see.
                    bool grounded = IsCharacterGrounded(character, subject);
                    // A jump overrides ground contact for as long as the take-off speed lasts:
                    // the character is airborne even though the floor is still in reach.
                    bool jumping = JumpingCharacters.Contains(subject);
                    // One motion record per character, mutated in place: this runs every tick for
                    // every walking character, so a fresh object per frame would just be garbage.
                    if (!CharacterMotions.TryGetValue(subject, out PhysicsMovement.CharacterMotion motion))
                    {
                        motion = new PhysicsMovement.CharacterMotion();
                        CharacterMotions[subject] = motion;
                    }
                    PhysicsMovement.CharacterStep(
                        direction.X, direction.Y, direction.Z, speed,
                        motion.FallSpeed, motion.AirX, motion.AirZ,
                        grounded && !jumping,
                        Math.Abs(Physics.Gravity.Y), PhysicsMovement.GroundStickSpeed, DeltaTime,
                        out double cx, out double cy, out double cz, out double newFallSpeed,
                        out double newAirX, out double newAirZ);
                    motion.FallSpeed = newFallSpeed;
                    motion.AirX = newAirX;
                    motion.AirZ = newAirZ;
                    if (jumping && grounded && newFallSpeed <= 0f)
                    {
                        JumpingCharacters.Remove(subject); // landed: the next tick walks again
                        JumpsSpent.Remove(subject);
                    }
                    character.Move(new Vector3((float)cx, (float)cy, (float)cz));
                    break;
                }
                case PhysicsMoveMode.Dynamic:
                {
                    RigidBody body = FindBody(subject);
                    if (body == null)
                    {
                        subject.Position = subject.Position + direction * step;
                        break;
                    }
                    if (!IsAncestorOrSelf(body, subject))
                        WarnOnce($"\"{subject.Name}\" uses physics movement, but its RigidBody is a child — the mesh won't follow. Put the EventSheet on the RigidBody actor with the mesh under it.");
                    PhysicsMovement.DynamicVelocity(
                        direction.X, direction.Y, direction.Z, speed, body.LinearVelocity.Y,
                        out double vx, out double vy, out double vz);
                    body.LinearVelocity = new Vector3((float)vx, (float)vy, (float)vz);
                    break;
                }
                case PhysicsMoveMode.Kinematic:
                {
                    // A swept move: PhysX carries the body along and reports trigger/collision
                    // contacts on the way instead of teleporting through them.
                    RigidBody body = FindBody(subject);
                    if (body != null && IsAncestorOrSelf(body, subject))
                        body.AddMovement(direction * step);
                    else
                        subject.AddMovement(direction * step);
                    break;
                }
                default:
                    // `Position +=` is a teleport: PhysX never stops it, so a collider-bearing
                    // actor would end up inside the wall (and a RigidBody under it would be
                    // ejected with a spin). Stop at the surface instead; the owner (`wander`,
                    // `goto`) re-aims on its next tick, so it walks away rather than through.
                    MoveTransformStep(subject, direction, step, ignoreCharacters);
                    break;
            }
        }

        /// <summary>
        /// One transform move, split into slices no longer than the collider's smallest half-extent
        /// and probed slice by slice. A single long step could otherwise cross a thin wall between
        /// two frames — the ray only proves the *end* of the step, not the gap it skipped over.
        /// </summary>
        private static void MoveTransformStep(Actor subject, Vector3 direction, float step, bool ignoreCharacters)
        {
            if (Math.Abs(step) < 1e-6f)
                return;
            TryColliderExtents(subject, out float halfX, out float halfZ, out _);
            float smallest = halfX > 0f && halfZ > 0f ? Math.Min(halfX, halfZ) : Math.Max(halfX, halfZ);
            float slice = Math.Max(1f, smallest * 0.5f);
            int slices = Math.Max(1, (int)Math.Ceiling(Math.Abs(step) / slice));
            float piece = step / slices;
            for (int i = 0; i < slices; i++)
            {
                if (StepBlocked(subject, direction, piece, ignoreCharacters))
                    return;
                subject.Position = subject.Position + direction * piece;
            }
        }

        /// <summary>Turn a body onto the heading it is walking (the `facing forward` qualifier
        /// added to `move toward`). Flattened, so a chase never tips the model into the floor.</summary>
        private static void FaceHeading(Actor actor, Vector3 heading)
        {
            var flat = new Vector3(heading.X, 0f, heading.Z);
            if (flat.LengthSquared < 1e-6f)
                return;
            actor.LookAt(actor.Position + flat);
        }

        /// <summary>
        /// Bends a chase heading away from nearby bodies (Task 7 G2 follow-up). Movement no longer
        /// treats characters as walls, so without this two chasers would stack on one spot — or,
        /// before that change, wedge against each other. The rule itself is pure
        /// (<see cref="Separation"/>); this only gathers the neighbours, skipping the chaser, its
        /// children and the thing it is chasing (an attacker still has to reach melee range).
        ///
        /// Only characters count. <see cref="IEventWorld.Actors"/> returns every actor in the scene,
        /// so the floor and walls are in it too; they carry colliders whose extents are far larger
        /// than a body (a wall's half-width can be 150 cm), which put every chaser "inside" their
        /// spacing range and bent the chase away from the level instead of the player.
        /// </summary>
        private static Vector3 NudgeAroundNeighbours(EventContext context, Actor me, Actor target, Vector3 heading)
        {
            IReadOnlyList<object> actors = context.Runtime.World.Actors();
            if (actors == null || actors.Count == 0)
                return heading;
            TryColliderFootprint(me, out float myRadius, out _);
            var neighbours = new List<SeparationNeighbour>();
            foreach (object item in actors)
            {
                if (!(item is Actor other) || other == null || other.Scene == null || !other.IsActive)
                    continue;
                if (ReferenceEquals(other, me) || IsAncestorOrSelf(me, other))
                    continue;
                if (target != null && (ReferenceEquals(other, target) || IsAncestorOrSelf(target, other)))
                    continue;
                if (!IsCharacterActor(other))
                    continue; // a wall or the floor: geometry is not a body to keep distance from
                if (!TryColliderFootprint(other, out float radius, out _))
                    continue;
                neighbours.Add(new SeparationNeighbour { X = other.Position.X, Z = other.Position.Z, Radius = radius });
            }
            if (!Separation.Push(me.Position.X, me.Position.Z, myRadius, neighbours,
                    heading.X, heading.Z, out double pushX, out double pushZ, out double weight))
                return heading;
            Separation.BlendHeading(heading.X, heading.Z, pushX, pushZ, weight, out double x, out double z);
            return new Vector3((float)x, 0f, (float)z);
        }

        /// <summary>Rotates a ground heading by a signed number of degrees (+ = toward +X, the
        /// actor's right when it faces +Z), matching <see cref="WallSteering"/>'s deviation sign.</summary>
        private static Vector3 RotateHeading(Vector3 heading, double degrees)
        {
            double radians = degrees * Math.PI / 180.0;
            float cos = (float)Math.Cos(radians);
            float sin = (float)Math.Sin(radians);
            return new Vector3(
                heading.X * cos + heading.Z * sin,
                0f,
                heading.Z * cos - heading.X * sin);
        }

        /// <summary>
        /// Ground probe for a walking character. A short downward ray from just below the
        /// capsule (within the sheet's Ground Check Distance) rejects slopes steeper than the
        /// controller's own limit; when the ray sees nothing, the controller's last-move
        /// <c>IsGrounded</c> is the fallback (contact offset / collider edge).
        /// </summary>
        private static bool IsCharacterGrounded(CharacterController character, Actor subject)
        {
            float groundCheck = GroundCheckDistanceFor(subject);
            if (groundCheck > 0f)
            {
                float feet = (float)PhysicsMovement.FeetY(
                    character.Position.Y,
                    character.OriginMode == CharacterController.OriginModes.Base,
                    character.Height,
                    character.Radius);
                // Start a hair below the feet so the ray cannot hit the character's own capsule;
                // triggers are ignored so a pickup volume isn't mistaken for ground.
                Vector3 origin = new Vector3(character.Position.X, feet - 0.5f, character.Position.Z);
                if (Physics.RayCast(origin, Vector3.Down, out RayCastHit hit, groundCheck, ~0u, false))
                    return PhysicsMovement.IsWalkableSlope(hit.Normal.Y, character.SlopeLimit);
            }
            return character.IsGrounded;
        }

        /// <summary>The axis freeze authored on the moving actor's own EventSheet, or none when it
        /// has no sheet — a sheet-less bridge-driven body keeps every axis it had.</summary>
        private static AxisFreeze FrozenAxes(Actor actor)
            => EventsManager.Instance?.Runtime?.FindSheetFor(actor)?.Frozen ?? AxisFreeze.None;

        /// <summary>The actor sheet's authored ground-check distance, or the character default.</summary>
        private static float GroundCheckDistanceFor(Actor subject)
        {
            SheetInstance sheet = EventsManager.Instance?.Runtime?.FindSheetFor(subject);
            return sheet != null
                ? sheet.GroundCheckDistance
                : (float)PhysicsMovement.DefaultGroundCheckDistance;
        }

        /// <summary>
        /// Ground probe behind `jump` and the `me is on ground` / `me is airborne` conditions.
        /// A CharacterController uses its own ray plus the controller's slope limit; every other
        /// actor gets a short downward ray from its pivot. Both ignore trigger volumes, and a
        /// `jump` that is still in the air reads as airborne even though the floor is inside the
        /// probe (that is what makes "no double jumps" work).
        /// </summary>
        public static bool IsGrounded(Actor actor)
        {
            if (actor == null || actor.Scene == null)
                return false;
            if (JumpingCharacters.Contains(actor) || ScriptedJumps.ContainsKey(actor))
                return false;
            CharacterController character = EventSheet.FindCharacterController(actor);
            if (character != null && IsAncestorOrSelf(character, actor))
                return IsCharacterGrounded(character, actor);
            float probe = GroundCheckDistanceFor(actor);
            if (probe <= 0f)
                return false;
            if (!Physics.RayCast(actor.Position, Vector3.Down, out RayCastHit hit, probe, ~0u, false))
                return false;
            var hitActor = hit.Collider as Actor;
            if (hitActor == null)
                return true; // terrain, or a collider with no actor above it
            return !ReferenceEquals(hitActor, actor) && !IsAncestorOrSelf(actor, hitActor);
        }

        /// <summary>
        /// The four side probes behind `wall jump` and `me is touching wall`, at chest height and
        /// starting outside the capsule so a ray cannot hit its owner. A side that finds a wall
        /// records its distance from the actor's axis and the way it points; the decision lives in
        /// <see cref="PhysicsMovement.WallProbe"/> so it is unit-testable without Flax.
        /// </summary>
        public static bool IsTouchingWall(Actor actor)
            => IsTouchingWall(actor, out _, out _);

        public static bool IsTouchingWall(Actor actor, out double headingX, out double headingZ)
        {
            headingX = 0.0;
            headingZ = 0.0;
            if (actor == null || actor.Scene == null)
                return false;

            CharacterController character = EventSheet.FindCharacterController(actor);
            bool walker = character != null && IsAncestorOrSelf(character, actor);
            float radius = walker ? character.Radius : 50f;
            bool baseOrigin = walker && character.OriginMode == CharacterController.OriginModes.Base;
            Vector3 origin = actor.Position;
            origin.Y += baseOrigin ? radius : (walker ? character.Height * 0.5f : radius);
            double reach = PhysicsMovement.WallProbeDistance + radius;

            var sides = new PhysicsMovement.WallProbeSide[4];
            sides[0] = SideProbe(actor, origin, Vector3.Transform(Vector3.Forward, actor.Orientation), radius, reach);
            sides[1] = SideProbe(actor, origin, -Vector3.Transform(Vector3.Forward, actor.Orientation), radius, reach);
            sides[2] = SideProbe(actor, origin, Vector3.Transform(Vector3.Right, actor.Orientation), radius, reach);
            sides[3] = SideProbe(actor, origin, -Vector3.Transform(Vector3.Right, actor.Orientation), radius, reach);
            return PhysicsMovement.WallProbe(sides, out headingX, out headingZ);
        }

        private static PhysicsMovement.WallProbeSide SideProbe(
            Actor actor, Vector3 origin, Vector3 direction, float radius, double reach)
        {
            var side = new PhysicsMovement.WallProbeSide { DirX = direction.X, DirZ = direction.Z };
            Vector3 start = origin + direction * radius;
            if (!Physics.RayCast(start, direction, out RayCastHit hit, (float)reach, ~0u, false))
                return side;
            var hitActor = hit.Collider as Actor;
            if (hitActor != null && (ReferenceEquals(hitActor, actor) || IsAncestorOrSelf(actor, hitActor)))
                return side;
            side.Distance = hit.Distance + radius;
            return side;
        }

        /// <summary>Stop a physics-driven actor: brake a dynamic body's horizontal velocity
        /// (vertical speed is kept, so a fall keeps falling). A CharacterController has no
        /// settable velocity — its per-tick <c>Move</c> simply stops, so there is nothing to do.</summary>
        private static void BrakeBody(Actor subject)
        {
            if (EventSheet.FindCharacterController(subject) != null)
                return;
            RigidBody body = FindBody(subject);
            if (body == null || body.IsKinematic)
                return;
            PhysicsMovement.BrakeVelocity(body.LinearVelocity.Y, out double vx, out double vy, out double vz);
            body.LinearVelocity = new Vector3((float)vx, (float)vy, (float)vz);
        }

        /// <summary>
        /// Warp an actor to a spawn/checkpoint. Teleport deliberately bypasses physics: every
        /// ongoing move for the subject is cancelled (so a path or face tracker cannot drag it
        /// back), the character's stored fall speed is cleared, and a dynamic body is put at rest
        /// so it does not carry its old velocity through the warp.
        /// </summary>
        private static void TeleportSubject(Actor subject, Vector3 position)
        {
            for (int i = Moves.Count - 1; i >= 0; i--)
                if (Moves[i].Subject == subject)
                    Moves.RemoveAt(i);
            for (int i = Pushes.Count - 1; i >= 0; i--)
                if (Pushes[i].Target == subject)
                    Pushes.RemoveAt(i);
            CharacterMotions.Remove(subject);
            JumpingCharacters.Remove(subject);
            ScriptedJumps.Remove(subject);
            JumpsSpent.Remove(subject); // a respawn hands the actor its whole `my Jumps` back
            Climbs.Remove(subject);
            // A held crate is a force on the body this call is about to stop and move, and a crate
            // being warped out from under its holder must be dropped, not dragged along.
            ForgetGrab(subject);
            // A crouch sink is a Position offset, and this call is about to write the position:
            // keeping the offset would leave the body half a capsule into the floor, and a later
            // `stand` would add it back somewhere else.
            ForgetStance(subject);

            RigidBody body = FindBody(subject);
            if (body != null && !body.IsKinematic)
            {
                body.LinearVelocity = Vector3.Zero;
                body.AngularVelocity = Vector3.Zero;
            }
            subject.Position = position;
        }

        /// <summary>One tick of <c>push</c> on a target, through whatever body it has: dynamic =
        /// impulse, kinematic = swept move, CharacterController = collide-and-slide, else a
        /// transform nudge.</summary>
        private static void ApplyPush(Actor target, string direction, double strength)
        {
            Vector3 dir = DirectionOf(target, direction);
            float step = (float)strength * DeltaTime;
            switch (ResolvePushMode(target))
            {
                case PhysicsPushMode.Impulse:
                {
                    RigidBody body = FindBody(target);
                    if (body != null)
                    {
                        body.WakeUp();
                        body.AddForce(dir * (float)strength, ForceMode.Impulse);
                    }
                    else
                        target.Position = target.Position + dir * step;
                    break;
                }
                case PhysicsPushMode.Sweep:
                {
                    RigidBody body = FindBody(target);
                    if (body != null && IsAncestorOrSelf(body, target))
                        body.AddMovement(dir * step);
                    else
                        target.AddMovement(dir * step);
                    break;
                }
                case PhysicsPushMode.Character:
                {
                    CharacterController character = EventSheet.FindCharacterController(target);
                    if (character != null)
                        character.Move(dir * step);
                    else
                        target.Position = target.Position + dir * step;
                    break;
                }
                default:
                    target.Position = target.Position + dir * step;
                    break;
            }
        }

        /// <summary>
        /// How <c>push</c> reaches its target: the target's own EventSheet opt-in and body pick
        /// the mode (dynamic = impulse, kinematic = swept move, character = collide-and-slide,
        /// otherwise a transform nudge).
        /// </summary>
        private static PhysicsPushMode ResolvePushMode(Actor target)
        {
            bool physics = EventsManager.Instance?.Runtime?.FindSheetFor(target)?.UsePhysicsMovement ?? false;
            CharacterController character = physics ? EventSheet.FindCharacterController(target) : null;
            RigidBody body = physics ? FindBody(target) : null;
            if (character != null && !IsAncestorOrSelf(character, target))
            {
                WarnOnce($"\"{target.Name}\" uses physics movement, but its CharacterController is a child — push can't move it. Put the EventSheet on the CharacterController actor with the mesh under it.");
                return PhysicsPushMode.Transform;
            }
            return PhysicsMovement.PushModeFor(
                physics, character != null, body != null, body != null && body.IsKinematic);
        }

        /// <summary>Finish a path: raise <c>when me arrives at there</c> for click-walks, then
        /// snap/brake the subject. Used by both the empty-path and last-waypoint exits.</summary>
        private static void FinishGoto(OngoingMove move)
        {
            if (move.CompletesOrder)
            {
                var runtime = EventsManager.Instance?.Runtime;
                if (runtime != null)
                {
                    runtime.Orders.Complete(runtime.Variables, runtime, move.Subject);
                    if (runtime.Orders.HasOrders(move.Subject) && !PendingOrderMoves.Contains(move.Subject))
                        PendingOrderMoves.Add(move.Subject);
                }
            }
            if (move.HasPositionTarget && move.ArrivesAtThere)
                RaiseArriveAt(move.Subject, "there");
            ArriveAt(move);
        }

        private static void ArriveAt(OngoingMove move)
        {
            if (move.UsesPhysics)
            {
                BrakeBody(move.Subject);
                return;
            }
            // Snap to the point the path actually ended on, never to the target actor's origin:
            // a waypoint sitting at Y=0 is not the ground the leg walked to, and `goto <thing>`
            // must not copy the target's exact position just because its last leg finished.
            Vector3 destination;
            if (move.Path != null && move.Path.Length > 0)
                destination = move.Path[move.Path.Length - 1];
            else if (move.HasPositionTarget)
                destination = move.PositionTarget;
            else if (move.Target != null)
                destination = move.Target.Position;
            else
                return;
            move.Subject.Position = destination;
            // A flying unit keeps its height over the ground it just arrived above, so `goto`
            // walks it along the plane without dropping it to the waypoint's Y (Task 28 Part A).
            double altitude = AltitudeOf(move.Subject);
            if (altitude > 0)
            {
                AltitudeGrounds[move.Subject] = destination.Y;
                Vector3 held = move.Subject.Position;
                held.Y = destination.Y + (float)altitude;
                move.Subject.Position = held;
            }
            else
            {
                AltitudeGrounds.Remove(move.Subject);
            }
        }

        /// <summary>Push an arrives-at-something signal to the subject's sheet(s), used by
        /// goto there to raise `when me arrives at there`.</summary>
        private static void RaiseArriveAt(Actor subject, string name)
        {
            EventsManager.Instance?.Runtime.RaisePush(subject, new PushSignal { Kind = TriggerKind.Arrives, Name = name });
        }

        /// <summary>
        /// The RigidBody that drives this actor: the actor itself (the recommended setup — the
        /// EventSheet on the body, mesh and colliders under it), a parent body, or a child body.
        /// </summary>
        private static RigidBody FindBody(Actor actor)
        {
            if (actor == null)
                return null;
            for (Actor node = actor; node != null && !(node is Scene); node = node.Parent)
                if (node is RigidBody body)
                    return body;
            return actor.FindActor<RigidBody>();
        }

        /// <summary>
        /// `move` when the acting sheet ticked Move Relative To Camera: the four planar words
        /// resolve against the player's camera heading instead of the body's facing, so A/D
        /// strafe and the actor keeps its rotation. Anything else (up/down, a target move) and a
        /// player with no camera child keep the actor-relative heading; the missing camera is
        /// reported once per actor rather than silently ignored.
        /// </summary>
        private static Vector3 CameraRelativeDirection(Actor me, string dir, Vector3 fallback)
        {
            if (!FlaxWorld.TryFindCameraUnder(me, out FlaxEngine.Camera camera))
            {
                WarnOnce($"Event sheet: \u201C{me.Name}\u201D moves relative to the camera but has no active Camera actor under it, so movement follows its own facing. Add a Camera child at eye height, or untick Move Relative To Camera.");
                return fallback;
            }
            Vector3 forward = Vector3.Transform(Vector3.Forward, camera.Orientation);
            if (!CameraRelative.TryHeading(forward.X, forward.Y, forward.Z, out double forwardX, out double forwardZ) ||
                !CameraRelative.TryResolve(dir, forwardX, forwardZ, out double x, out double z))
                return fallback;
            return new Vector3((float)x, 0f, (float)z);
        }

        private static Vector3 DirectionOf(Actor actor, string dir)
        {
            switch (dir)
            {
                case "forward":
                    return Vector3.Transform(Vector3.Forward, actor.Orientation);
                case "back":
                case "backward":
                    return -Vector3.Transform(Vector3.Forward, actor.Orientation);
                case "left":
                    return Vector3.Transform(Vector3.Left, actor.Orientation);
                case "right":
                    return Vector3.Transform(Vector3.Right, actor.Orientation);
                case "up":
                    return Vector3.Up;
                case "down":
                    return Vector3.Down;
                default:
                    return Vector3.Zero;
            }
        }

    }
}
