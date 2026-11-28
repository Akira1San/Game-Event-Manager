using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>
        /// Walks one tick toward the closest point on the navmesh when the actor is stranded off
        /// it (the usual result of being pushed into geometry). Returns false when there is
        /// nothing to fix, so the caller can report the real path failure.
        /// </summary>
        private static bool StepOntoNavMesh(EventContext context, Actor actor, double speed)
        {
            if (actor == null || !Navigation.FindClosestPoint(actor.Position, out Vector3 onMesh))
                return false;
            Vector3 off = onMesh - actor.Position;
            off.Y = 0f;
            if (off.Length <= WanderNavMeshLeash)
                return false;
            var sheet = context.Sheet;
            PhysicsMoveMode mode = ResolveMoveMode(actor, sheet != null && sheet.UsePhysicsMovement);
            MoveSubject(actor, Vector3.Normalize(off), speed > 0 ? speed : 5, mode);
            MovedThisTick.Add(actor);
            return true;
        }

#if FLAX_EDITOR
        /// <summary>
        /// The editor-play sight overlay behind the <c>debug</c> words, drawn from what the sheets
        /// asked for (<see cref="SightDebug"/>):
        ///   · a cyan ground ring at the actor's sight radius;
        ///   · a ray to the nearest player while that player is inside the ring, green while the
        ///     line of sight is clear (the moment <c>me sees player</c> can fire) and red while
        ///     something blocks it — that pair is the whole question "does the enemy see me?" in
        ///     one picture, and nothing is drawn when the player is out of range;
        ///   · an amber ring around the guard post at its leash radius.
        /// Only the editor compiles this (<c>FLAX_EDITOR</c>) and Flax's <c>DebugDraw</c> only renders
        /// while playing, so nothing here reaches a shipped game. It draws after the tick, on this
        /// frame's positions, and forgets actors that left the scene. Everything is drawn without
        /// depth testing: the ground rings are coplanar with the floor slab and lost that fight, so
        /// Play showed an empty screen even though the shapes were submitted. The Game view also
        /// needs its own <c>Show Debug Draw</c> ticked (Flax hides DebugDraw there by default), which
        /// the <c>debug sight</c> action says once in the log.
        /// </summary>
        private static void DrawSightDebug(EventRuntime runtime)
        {
            List<object> actors = runtime.Sight.ActiveActors();
            if (actors.Count == 0)
                return;
            foreach (object key in actors)
            {
                var actor = key as Actor;
                if (actor == null || actor.Scene == null)
                {
                    runtime.Sight.Clear(key);
                    continue;
                }
                if (!runtime.Sight.TryGet(actor, out SightDebug.Overlay overlay))
                    continue;
                if (overlay.ShowsSight)
                {
                    DrawGroundRing(actor.Position, (float)overlay.SightRadius, new Color(0.25f, 0.85f, 1f));
                    var player = runtime.NearestPlayer(actor) as Actor;
                    // Distance is measured the way the sight trigger measures it (`World.Distance`),
                    // and the ray only exists while the hero is inside the ring: a player across the
                    // level would draw a line over the whole map, which is noise rather than a
                    // sighting. The ring still shows where the range ends.
                    if (player != null && player.Scene != null && runtime.World != null &&
                        overlay.ShowsRayTo(runtime.World.Distance(actor, player)))
                    {
                        Vector3 eye = actor.Position + new Vector3(0f, SightRayEyeHeight, 0f);
                        Vector3 target = player.Position + new Vector3(0f, SightRayEyeHeight, 0f);
                        bool clear = runtime.World.HasLineOfSight(actor, player);
                        // depthTest: false — a debug shape that the wall it is measuring can hide
                        // is not much use; the ray's colour already carries the physics answer.
                        DebugDraw.DrawLine(eye, target,
                            clear ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.25f, 0.2f), 0f, false);
                    }
                }
                if (overlay.ShowsPost && overlay.Post is Actor post && post.Scene != null)
                    DrawGroundRing(post.Position, (float)overlay.PostRadius, new Color(1f, 0.8f, 0.2f));
            }
        }

        /// <summary>A ring on the ground plane, so a sight or leash radius reads as a circle in the
        /// top-down view instead of a sphere hanging in the air.</summary>
        private static void DrawGroundRing(Vector3 centre, float radius, Color color)
        {
            if (radius <= 0f)
                return;
            centre += new Vector3(0f, SightRingLift, 0f);
            Vector3 previous = centre + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= SightRingSegments; i++)
            {
                double angle = i / (double)SightRingSegments * Math.PI * 2.0;
                Vector3 point = centre + new Vector3((float)(Math.Cos(angle) * radius), 0f,
                    (float)(Math.Sin(angle) * radius));
                DebugDraw.DrawLine(previous, point, color, 0f, false);
                previous = point;
            }
        }
#endif

        /// <summary>The actor's own <c>my Altitude</c> (0 when it never wrote one).</summary>
        private static double AltitudeOf(Actor actor)
        {
            var runtime = EventsManager.Instance?.Runtime;
            return runtime == null || actor == null ? 0 : Altitude.Of(runtime.Variables, actor);
        }

        /// <summary>True when this actor flies — <c>me is air</c> or an altitude above 0
        /// (Task 28 Part B).</summary>
        private static bool IsFlyingActor(Actor actor)
        {
            var runtime = EventsManager.Instance?.Runtime;
            return runtime != null && actor != null && AirPath.IsFlying(runtime.Variables, actor);
        }

        /// <summary>A flyer's route: one waypoint at the straight-line destination.</summary>
        private static Vector3[] DirectRoute(Vector3 spot)
        {
            return new[] { spot };
        }

        /// <summary>
        /// Asks the NavMesh about a walk and says which of the three things happened (Task 29
        /// play-check follow-up): a route, a genuine block, or a mesh that cannot answer.
        ///
        /// The plain query runs first, then the same query with both ends snapped onto the mesh —
        /// a body whose pivot sits just under the baked mesh, or a point a hair off it, answers
        /// "no path" on the plain query for a walk that is perfectly fine. The distinction between
        /// the last two answers is the point: snapping tells us whether the mesh actually covers
        /// the spots, and only a mesh that covers both and still finds no way through is a block
        /// the unit should stop for. A missing mesh, one Flax is still baking, and a point off the
        /// mesh are all "cannot answer" — the walk takes the straight line and no trigger fires.
        /// </summary>
        private static NavRouteAnswer QueryNavRoute(Vector3 start, Vector3 end, out Vector3[] path)
        {
            path = null;
            if (Navigation.FindPath(start, end, out Vector3[] direct) && direct != null && direct.Length > 0)
            {
                path = direct;
                return NavRouteAnswer.Found;
            }
            bool startOnMesh = Navigation.FindClosestPoint(start, out Vector3 onMeshStart);
            bool endOnMesh = Navigation.FindClosestPoint(end, out Vector3 onMeshEnd);
            double startOff = startOnMesh
                ? NavRoute.OffMesh(start.X, start.Z, onMeshStart.X, onMeshStart.Z)
                : double.PositiveInfinity;
            double endOff = endOnMesh
                ? NavRoute.OffMesh(end.X, end.Z, onMeshEnd.X, onMeshEnd.Z)
                : double.PositiveInfinity;
            bool snappedPathFound = false;
            if (startOnMesh && endOnMesh &&
                startOff <= NavRoute.OnMeshTolerance && endOff <= NavRoute.OnMeshTolerance &&
                Navigation.FindPath(onMeshStart, onMeshEnd, out Vector3[] snapped) &&
                snapped != null && snapped.Length > 0)
            {
                path = snapped;
                snappedPathFound = true;
            }
            NavRouteAnswer answer = NavRoute.Classify(Navigation.IsBuildingNavMesh, false,
                startOnMesh, startOff, endOnMesh, endOff, snappedPathFound);
            if (answer != NavRouteAnswer.Found)
                path = null;
            return answer;
        }

        /// <summary>
        /// Says once why the NavMesh could not answer, and that the walk is carrying on anyway:
        /// the usual causes are a missing or too small <c>NavMeshBoundsVolume</c> and a mesh Flax
        /// is still baking in the background, so the message names both. This is not a blocked
        /// path — nothing is in the way; the mesh just has no opinion — so it never raises
        /// <c>when path blocked</c>.
        /// </summary>
        private static void WarnNoNavRoute(Actor me, string where)
        {
            string building = Navigation.IsBuildingNavMesh ? " (the mesh is still building)" : "";
            string who = me == null ? "a unit" : $"\u201C{me.Name}\u201D";
            WarnOnce($"No NavMesh route from {who} to {where}{building} \u2014 check that a NavMeshBoundsVolume covers both points and that the floor under them is walkable. Walking the straight line instead.");
        }

        /// <summary>
        /// Says once that the mesh did answer and the way really is closed, so the unit stopped:
        /// the other half of <see cref="WarnNoNavRoute"/>, and the case that raised the trigger.
        /// </summary>
        private static void WarnPathBlocked(Actor me, string where)
        {
            string who = me == null ? "a unit" : $"\u201C{me.Name}\u201D";
            WarnOnce($"\u201C{who}\u201D has no way through to {where} \u2014 a wall, a prop or terrain marks are in the way. Stopped and raised `when path blocked`.");
        }

        /// <summary>
        /// Sends a flyer straight to a spot (Task 28 Part B): no NavMesh route, no terrain gate,
        /// and the height it holds is kept — the destination's Y is the ground under the unit,
        /// which <see cref="StepAltitude"/> turns back into ground + altitude.
        /// </summary>
        private static void RememberDirectMove(Actor me, Vector3 spot, double speed, bool faceForward = false)
        {
            double altitude = AltitudeOf(me);
            float ground = AltitudeGrounds.TryGetValue(me, out float known)
                ? known
                : (float)Altitude.GroundY(me.Position.Y, altitude);
            Vector3 destination = new Vector3(spot.X, ground, spot.Z);
            Remember(new OngoingMove
            {
                Subject = me,
                Goto = true,
                HasPositionTarget = true,
                PositionTarget = destination,
                Path = DirectRoute(destination),
                PathIndex = 0,
                Speed = speed,
                FaceForward = faceForward,
                Mode = PhysicsMoveMode.Transform,
            });
        }

        /// <summary>
        /// A flyer chasing a flyer climbs to its target's height (Task 28 Part B), so an
        /// air-versus-air chase ends at one altitude; a target on the ground leaves the height
        /// alone. The ground the height is measured from is captured before the change, so the
        /// unit rises or sinks in place instead of jumping.
        /// </summary>
        private static void ChaseAltitude(EventRuntime runtime, Actor me, Actor target)
        {
            if (runtime == null || me == null || target == null)
                return;
            double mine = AltitudeOf(me);
            double chase = AirPath.ChaseAltitudeFor(runtime.Variables, me, target);
            if (chase <= 0 || Math.Abs(chase - mine) <= 0.0001)
                return;
            AltitudeGrounds[me] = (float)Altitude.GroundY(me.Position.Y, mine);
            runtime.Variables.SetLocal(me, Altitude.Variable, ValueBox.OfNumber(chase));
        }

        /// <summary>
        /// <c>fly to &lt;spot&gt; at &lt;height&gt;</c> (Task 28 Part B): set <c>my Altitude</c> to the
        /// height and fly there in one line. <c>at 0</c> puts the unit down where it stands (and
        /// covers the rest on the ground), so one word both lands and moves.
        /// </summary>
        private static void FlyTo(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cfly\u201D needs to run on an actor's sheet — the global Game sheet has no body to fly.");
                return;
            }
            double height = Math.Max(0, ResolveNumber(context, spec));
            float ground = (float)Altitude.GroundY(me.Position.Y, AltitudeOf(me));
            context.Variables.SetLocal(me, Altitude.Variable, ValueBox.OfNumber(height));
            if (height <= 0)
            {
                AltitudeGrounds.Remove(me);
                Vector3 landed = me.Position;
                landed.Y = ground;
                me.Position = landed;
            }
            else
                AltitudeGrounds[me] = ground;

            Vector3 spot;
            if (spec.Thing == "there")
            {
                if (!LastClickPosition.HasValue)
                {
                    WarnOnce("\u201Cfly there\u201D needs a clicked position first — click somewhere in the scene to set it.");
                    return;
                }
                spot = LastClickPosition.Value;
            }
            else if (ResolveThing(context, spec.Thing) is Actor target)
                spot = target.Position;
            else
            {
                WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to fly to.");
                return;
            }
            RememberDirectMove(me, spot, 5);
        }

        /// <summary>
        /// Keeps <c>my Altitude</c> honest once a tick (Task 28 Part A). A flying actor is pinned to
        /// its ground height plus its altitude; one whose sheet wrote the altitude back to 0 lands
        /// on that ground and leaves the table. Actors that never wrote an altitude are not touched
        /// at all, so `jump`, `platform` and physics still own their Y.
        /// </summary>
        private static void StepAltitude()
        {
            var runtime = EventsManager.Instance?.Runtime;
            if (runtime == null)
                return;
            if (AltitudeGrounds.Count > 0)
            {
                var gone = new List<Actor>();
                foreach (var pair in AltitudeGrounds)
                    if (pair.Key == null || pair.Key.Scene == null)
                        gone.Add(pair.Key);
                foreach (Actor dead in gone)
                    AltitudeGrounds.Remove(dead);
            }

            var seen = new HashSet<Actor>();
            foreach (SheetInstance sheet in runtime.Sheets)
            {
                Actor actor = sheet.Actor as Actor;
                if (actor == null || actor.Scene == null || !seen.Add(actor))
                    continue;
                double altitude = AltitudeOf(actor);
                bool flying = AltitudeGrounds.TryGetValue(actor, out float ground);
                if (altitude <= 0)
                {
                    if (!flying)
                        continue;
                    // The sheet wrote 0: put the unit down on the ground it was flying over.
                    AltitudeGrounds.Remove(actor);
                    Vector3 landed = actor.Position;
                    landed.Y = ground;
                    actor.Position = landed;
                    continue;
                }
                if (!flying)
                {
                    ground = (float)Altitude.GroundY(actor.Position.Y, altitude);
                    AltitudeGrounds[actor] = ground;
                }
                Vector3 pinned = actor.Position;
                pinned.Y = (float)Altitude.PinY(ground, altitude);
                actor.Position = pinned;
            }
        }

        /// <summary>
        /// `move toward &lt;thing&gt; ... around walls` (Task 7 Part G2): one steering tick for a
        /// direct chase. The straight probe is the only ray while the way is clear; when it is
        /// blocked (or the actor is stuck) the pure <see cref="WallSteering"/> rule picks a clear
        /// fan deviation or the wall tangent, and the result goes through the normal
        /// <see cref="MoveSubject"/>, so transform, dynamic, kinematic and character movement all
        /// behave the same. Returns the heading to move along (the straight bearing when nothing
        /// needs avoiding).
        /// </summary>
        private static Vector3 SteerAroundWalls(EventContext context, Actor me, Actor target, double speed)
        {
            WallSteering steering = context.Runtime.Steering;
            Vector3 delta = target.Position - me.Position;
            Vector3 bearing = new Vector3(delta.X, 0f, delta.Z);
            float distance = bearing.Length;
            if (distance < 0.001f)
            {
                steering.Clear(me);
                return Vector3.Zero;
            }
            bearing = Vector3.Normalize(bearing);

            // Probe by the actor's own half-width past the collider centre, so a box stops at the
            // wall instead of sinking half into it (the same rule `wander` uses).
            float radius = TryColliderFootprint(me, out float halfWidth, out _) ? halfWidth : 0f;
            float probe = Math.Min(distance, (float)WallSteering.Probe + radius);
            float lookahead = (float)WallSteering.Lookahead + radius;

            bool directClear = !WallAhead(me, target, bearing, probe, out Vector3 normal);

            Vector3 forward = Vector3.Transform(Vector3.Forward, me.Orientation);
            Vector3 flatForward = new Vector3(forward.X, 0f, forward.Z);
            if (flatForward.LengthSquared < 1e-8f)
                flatForward = bearing;

            var query = new SteerQuery
            {
                Actor = me,
                DeltaTime = DeltaTime,
                X = me.Position.X,
                Z = me.Position.Z,
                ForwardX = flatForward.X,
                ForwardZ = flatForward.Z,
                BearingX = bearing.X,
                BearingZ = bearing.Z,
                DirectClear = directClear,
                HasHitNormal = !directClear,
                HitNormalX = normal.X,
                HitNormalZ = normal.Z,
                // A fan ray is a wall probe at the same lookahead as the direct one: blocked only
                // by something solid that is neither the chaser nor the thing it is chasing.
                IsClear = deviation =>
                    !WallAhead(me, target, RotateHeading(bearing, deviation), lookahead, out _),
                // "Stuck" means moving less than a quarter of what this speed should cover, so a
                // slow chaser is not called stuck just because its steps are short.
                MinStep = Math.Max(0.001, Math.Abs(speed) * DeltaTime * 0.25),
            };

            SteerChoice choice = steering.Step(query);
            if (!choice.Steer)
                return bearing;
            return new Vector3((float)choice.HeadingX, 0f, (float)choice.HeadingZ);
        }

        /// <summary>
        /// One horizontal probe from the actor's collider centre. True when world geometry (not
        /// the actor, its children, the chase target or another character body) is in the way;
        /// <paramref name="normal"/> is the surface that blocked it, for the tangent fallback.
        /// </summary>
        private static bool WallAhead(
            Actor me, Actor ignore, Vector3 heading, float distance, out Vector3 normal)
        {
            normal = Vector3.Up;
            Vector3 flat = new Vector3(heading.X, 0f, heading.Z);
            if (distance <= 0f || flat.LengthSquared < 1e-8f)
                return false;
            flat = Vector3.Normalize(flat);
            Vector3 start = ColliderCastPoint(me);
            if (!Physics.LineCastAll(start, start + flat * distance, out var hits, ~0u, true))
                return false;
            foreach (var hit in hits)
            {
                var hitActor = hit.Collider as Actor;
                if (hitActor == null)
                {
                    normal = hit.Normal;
                    return true; // geometry without an actor (terrain, a bare collider, ...)
                }
                if (IsAncestorOrSelf(me, hitActor))
                    continue; // the chaser's own collider (or a child's)
                if (ignore != null && IsAncestorOrSelf(ignore, hitActor))
                    continue; // the target is not a wall
                if (IsCharacterActor(hitActor))
                    continue; // another body: separation handles it, steering only rounds geometry
                normal = hit.Normal;
                return true;
            }
            return false;
        }

        /// <summary>
        /// <c>mark water around Mouse by 300</c> / <c>mark land at Mouse</c> — paints the terrain
        /// grid used by movement and building placement (Task 22 Part B).
        /// </summary>
        private static void MarkTerrain(EventContext context, ActionSpec spec)
        {
            UnitTypes.Ground? ground = UnitTypes.GroundFrom(spec.Thing);
            if (ground == null)
            {
                WarnOnce($"I don't know the terrain \u201C{spec.Thing}\u201D \u2014 it is land, water or air, like `mark water around Mouse by 300`.");
                return;
            }
            Vector3 point = ResolvePlacePosition(context, spec.To, out _);
            double radius = spec.HasNumber ? System.Math.Max(0, spec.Number) : 0;
            TerrainMap terrain = context.Runtime.Terrain;
            terrain.ResolveCellSize(context.Variables);
            int cells = terrain.MarkArea(point.X, point.Z, radius, ground.Value);
            if (cells <= 0)
                WarnOnce("That terrain mark covered no cells \u2014 give `around` a size, like `by 300`.");
        }

        /// <summary>
        /// Whether the unit's own type may not step onto that point (Task 22 Part B). An
        /// unmarked map answers "yes, walk", so a scene without terrain is untouched.
        /// </summary>
        private static bool TerrainBlocksStep(Actor subject, Vector3 next)
        {
            EventRuntime runtime = EventsManager.Instance?.Runtime;
            TerrainMap terrain = runtime?.Terrain;
            if (subject == null || runtime == null || terrain == null || !terrain.Enabled)
                return false;
            terrain.ResolveCellSize(runtime.Variables);
            Vector3 now = subject.Position;
            return !terrain.CanStep(UnitTypes.TypeOf(runtime.Variables, subject),
                now.X, now.Z, next.X, next.Z);
        }

    }
}
