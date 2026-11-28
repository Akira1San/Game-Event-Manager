using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary><c>place &lt;building&gt; at &lt;target&gt;</c> — spawn a building clone,
        /// optionally snapped to a grid cell. Free-form placement keeps the target's exact
        /// position; <c>on grid</c> snaps X/Z to cell centres and reserves the footprint.</summary>
        private static void Place(EventContext context, ActionSpec spec)
        {
            Actor template = Level.FindActor(spec.Thing);
            if (template == null)
            {
                WarnOnce($"To place \"{spec.Thing}\" first place an actor with that name in the scene (hidden if you like — it stages the clones).");
                return;
            }

            Vector3 position = ResolvePlacePosition(context, spec.To, out Quaternion orientation);
            var clone = template.Clone();
            clone.IsActive = true;
            clone.Position = position;
            clone.Orientation = orientation;

            if (spec.OnGrid)
            {
                double size = ConstructionManager.ResolveGridSize(context.Variables, spec.HasGridSize, spec.GridSize);
                var snapped = new Vector3(
                    (float)ConstructionManager.SnapToGrid(position.X, size),
                    position.Y,
                    (float)ConstructionManager.SnapToGrid(position.Z, size));
                if (!context.Runtime.Construction.TryReserveCells(clone, spec.Thing, context.Variables,
                        snapped.X, snapped.Z, size))
                {
                    FlaxEngine.Object.Destroy(clone);
                    WarnOnce($"That grid cell is already occupied, so \u201C{spec.Thing}\u201D was not placed.");
                    return;
                }
                clone.Position = snapped;
            }

            Level.SpawnActor(clone);
            context.Runtime.MarkSpawnedRoot(clone, spec.Thing, SaveSpawned.KindClone);
            EventsManager.Instance?.AttachSpawnedActor(clone);
            // Terrain (Task 22 Part B): buildings only stand on ground their own type crosses —
            // checked after the clone's sheet ran, so `set my unit type to "sea"` on that sheet
            // counts (a shipyard on water, a barracks on land).
            TerrainMap terrain = context.Runtime.Terrain;
            terrain.ResolveCellSize(context.Variables);
            string buildingType = UnitTypes.TypeOf(context.Runtime.Variables, clone);
            if (!terrain.IsPassable(buildingType, clone.Position.X, clone.Position.Z))
            {
                WarnOnce($"\u201C{spec.Thing}\u201D is a {buildingType} building and that spot is {UnitTypes.GroundName(terrain.KindAt(clone.Position.X, clone.Position.Z))}, so it was not placed.");
                context.Runtime.Construction.ReleaseCells(clone);
                FlaxEngine.Object.Destroy(clone);
                return;
            }
            context.Runtime.Construction.RegisterPlaced(clone, spec.Thing, context.Variables);
            PlayConstructionAnimation(clone);
            context.Runtime.RaisePushAll(new PushSignal
            {
                Kind = TriggerKind.BuildingPlaced,
                Name = spec.Thing,
                Other = clone,
            });
        }

        /// <summary>
        /// <c>lift off</c> on a building's sheet (Task 28 Part C): rise to its <c>my Altitude</c>
        /// (or <c>LiftOffHeight</c>), pause its work and free its build-grid footprint. The ground
        /// it is measured from is captured first, because Part A pins from there every tick.
        /// </summary>
        private static void LiftOffBuilding(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Clift off\u201D needs to run on a building's sheet — the global Game sheet has no building to raise.");
                return;
            }
            EventRuntime runtime = context.Runtime;
            if (runtime.LiftOff.IsFlying(me))
            {
                WarnOnce($"\u201C{me.Name}\u201D is already airborne.");
                return;
            }
            // The height is measured from where it stands now, before `my Altitude` changes.
            if (!AltitudeGrounds.ContainsKey(me))
                AltitudeGrounds[me] = me.Position.Y;
            string building = runtime.Construction.BuildingOf(me);
            double requested = ResolveNumber(context, spec);
            if (requested <= 0)
                requested = AltitudeOf(me); // an authored `my Altitude` is the rise height
            if (!runtime.LiftOff.TryLift(context.Variables, runtime, me, building, requested,
                    runtime.Construction.OwnsCells(me)))
            {
                WarnOnce($"\u201C{me.Name}\u201D could not lift off.");
            }
        }

        /// <summary>
        /// <c>land</c> (Task 28 Part C): put the building down on ground its own unit type may
        /// stand on, re-reserving the footprint it freed if nobody took it. A refused landing
        /// keeps it flying and reports <c>when path blocked</c> with the name <c>land</c>.
        /// </summary>
        private static void LandBuilding(EventContext context)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cland\u201D needs to run on a building's sheet — the global Game sheet has no building to put down.");
                return;
            }
            EventRuntime runtime = context.Runtime;
            LiftOffManager lift = runtime.LiftOff;
            TerrainMap terrain = runtime.Terrain;
            terrain.ResolveCellSize(context.Variables);
            string unitType = UnitTypes.TypeOf(context.Variables, me);
            // `IsPassable`, not `CanStep`: the escape rule would otherwise wave a land building
            // standing over water through, which is exactly the landing this word must refuse.
            bool groundOk = terrain.IsPassable(unitType, me.Position.X, me.Position.Z);
            string ground = UnitTypes.GroundName(terrain.KindAt(me.Position.X, me.Position.Z));
            // A building that kept its cells — raised by `fly to … at …` instead of `lift off` —
            // still needs the dry run; its own cells count as free inside it.
            bool reserved = lift.ReservedOf(me) || runtime.Construction.OwnsCells(me);
            // No lift-off state means no template name on it; fall back to the placement table so
            // a building raised by `fly to … at …` re-takes its real footprint, not a bare 1x1.
            string building = lift.BuildingOf(me);
            if (building.Length == 0)
                building = runtime.Construction.BuildingOf(me);
            double size = ConstructionManager.ResolveGridSize(context.Variables, false, 0);
            bool gridFree = !reserved || runtime.Construction.CanReserveCells(me, building,
                context.Variables, me.Position.X, me.Position.Z, size);

            LandResult result = lift.TryLand(context.Variables, runtime, me, groundOk, gridFree);
            switch (result)
            {
                case LandResult.Landed:
                    if (reserved)
                    {
                        // Drop any cells it still holds at its old spot, then take the ones under
                        // where it touched down.
                        runtime.Construction.ReleaseCells(me);
                        runtime.Construction.TryReserveCells(me, building, context.Variables,
                            me.Position.X, me.Position.Z, size);
                    }
                    break; // Part A settles it on the ground it was flying over
                case LandResult.GroundRefused:
                    WarnOnce($"\u201C{me.Name}\u201D is a {unitType} building and that spot is {ground}, so it can't land there.");
                    break;
                case LandResult.GridRefused:
                    WarnOnce($"\u201C{me.Name}\u201D can't land there — the build grid is already taken.");
                    break;
                default:
                    WarnOnce($"\u201C{me.Name}\u201D is not airborne, so there is nothing to land.");
                    break;
            }
        }

        /// <summary>Where a <c>place</c> target points: <c>Mouse</c> uses the cursor ray (nearest
        /// collider, else the y = 0 ground plane); actors use their position and orientation.</summary>
        private static Vector3 ResolvePlacePosition(EventContext context, string target, out Quaternion orientation)
        {
            orientation = Quaternion.Identity;
            if (string.Equals(target, "Mouse", StringComparison.OrdinalIgnoreCase))
            {
                if (FlaxWorld.TryGetMouseRay(Input.MousePosition, out Ray ray))
                {
                    if (Physics.LineCastAll(ray.Position, ray.Position + ray.Direction * 10000f, out var hits, ~0u, true))
                    {
                        float nearestDistance = float.MaxValue;
                        PhysicsColliderActor nearest = null;
                        foreach (var hit in hits)
                        {
                            if (hit.Collider != null && hit.Distance < nearestDistance)
                            {
                                nearestDistance = hit.Distance;
                                nearest = hit.Collider;
                            }
                        }
                        if (nearest != null)
                            return ray.Position + ray.Direction * nearestDistance;
                    }
                    // No collider: intersect the cursor ray with the y = 0 ground plane.
                    if (ray.Direction.Y < -0.0001f)
                    {
                        float along = -ray.Position.Y / ray.Direction.Y;
                        if (along > 0)
                            return ray.Position + ray.Direction * along;
                    }
                }
                WarnOnce("I couldn't work out where the mouse is pointing, so the building was placed at the origin.");
                return Vector3.Zero;
            }

            if (ResolveThing(context, target) is Actor actor)
            {
                orientation = actor.Orientation;
                return actor.Position;
            }

            WarnOnce($"I couldn't find \u201C{target}\u201D to place the building at.");
            if (context.Me is Actor me)
            {
                orientation = me.Orientation;
                return me.Position;
            }
            return Vector3.Zero;
        }

        /// <summary>Best-effort construction animation: plays the clone's scene animation when it
        /// has a <see cref="SceneAnimationPlayer"/>. Missing players/clips are cosmetic and silent.</summary>
        private static void PlayConstructionAnimation(Actor clone)
        {
            try
            {
                SceneAnimationPlayer player = clone as SceneAnimationPlayer ?? clone.FindActor<SceneAnimationPlayer>();
                if (player != null && player.Animation != null)
                    player.Play();
            }
            catch
            {
                // Cosmetic only: never let an animation problem break placement.
            }
        }

        /// <summary><c>cancel build</c> — stops construction on <c>me</c> or a named building,
        /// frees its grid cells and destroys the actor silently (no BuildingDestroyed signal).</summary>
        private static void CancelBuild(EventContext context, ActionSpec spec)
        {
            Actor target = spec.Thing.Length > 0
                ? ResolveThing(context, spec.Thing) as Actor
                : context.Me as Actor;
            if (target == null)
            {
                WarnOnce("I couldn't find the building to cancel.");
                return;
            }
            if (!context.Runtime.Construction.Cancel(context.Variables, target))
            {
                WarnOnce($"\u201C{target.Name}\u201D isn't under construction, so there is nothing to cancel.");
                return;
            }
            for (int i = Moves.Count - 1; i >= 0; i--)
                if (Moves[i].Subject == target || Moves[i].Target == target)
                    Moves.RemoveAt(i);
            ClearActor(target);
            context.Runtime.Selection.Forget(target);
            context.Runtime.Production.Destroyed(target);
            context.Runtime.Orders.Destroyed(target);
            FlaxEngine.Object.Destroy(target, 0f);
        }

        /// <summary><c>train &lt;unit&gt; at &lt;building&gt;</c> — adds a unit to that
        /// building's production queue. A missing <c>at</c> target means the acting building.</summary>
        private static void Train(EventContext context, ActionSpec spec)
        {
            Actor building = ResolveProductionBuilding(context, spec.To);
            if (building == null)
            {
                WarnOnce(string.IsNullOrEmpty(spec.To)
                    ? "\u201Ctrain\u201D needs a production building \u2014 run it on the building's sheet or write \u201Ctrain Marine at Barracks\u201D."
                    : $"I couldn't find the building \u201C{spec.To}\u201D to train \u201C{spec.Thing}\u201D at.");
                return;
            }

            string buildingName = context.Runtime.Construction.BuildingOf(building);
            if (string.IsNullOrEmpty(buildingName))
                buildingName = building.Name;
            string unit = spec.Thing;
            if (context.Runtime.Production.Enqueue(context.Variables, context.Runtime, building,
                    buildingName, unit))
                return;
            // The queue is full (Task 29 Part E): say so once rather than dropping the order
            // silently. A card's Train button greys out at the same cap.
            double cap = context.Runtime.Production.QueueCapOf(context.Variables, building);
            WarnOnce($"\u201C{buildingName}\u201D already has {cap} unit{(cap == 1 ? "" : "s")} queued \u2014 its production queue is full, so \u201C{unit}\u201D was not queued.");
        }

        /// <summary><c>cancel training &lt;unit&gt;</c> — removes that unit from the acting
        /// building's queue (or a named building's queue with <c>at &lt;building&gt;</c>).</summary>
        private static void CancelTraining(EventContext context, ActionSpec spec)
        {
            Actor building = ResolveProductionBuilding(context, spec.To);
            if (building == null)
            {
                WarnOnce(string.IsNullOrEmpty(spec.To)
                    ? "\u201Ccancel training\u201D needs a production building \u2014 run it on the building's sheet or write \u201Ccancel training Marine at Barracks\u201D."
                    : $"I couldn't find the building \u201C{spec.To}\u201D to cancel training at.");
                return;
            }
            if (!context.Runtime.Production.Cancel(context.Runtime, building, spec.Thing))
                WarnOnce($"\u201C{building.Name}\u201D has no \u201C{spec.Thing}\u201D in its production queue.");
        }

        /// <summary>The building a production action names, falling back to the acting actor.</summary>
        private static Actor ResolveProductionBuilding(EventContext context, string thing)
        {
            if (!string.IsNullOrEmpty(thing))
                return ResolveThing(context, thing) as Actor;
            return context.Me as Actor;
        }

        /// <summary>
        /// <c>research "&lt;upgrade&gt;" at &lt;building&gt;</c> — queue an upgrade for that building's
        /// owner, charging the cost up front so a cancel can refund (Task 27 Part D).
        /// </summary>
        private static void ResearchUpgrade(EventContext context, ActionSpec spec)
        {
            Actor building = ResolveProductionBuilding(context, spec.To);
            if (building == null)
            {
                WarnOnce(string.IsNullOrEmpty(spec.To)
                    ? "\u201Cresearch\u201D needs a building \u2014 run it on the building's sheet or write \u201Cresearch \"Stim Pack\" at Barracks\u201D."
                    : $"I couldn't find the building \u201C{spec.To}\u201D to research \u201C{spec.Thing}\u201D at.");
                return;
            }

            string buildingName = context.Runtime.Construction.BuildingOf(building);
            if (string.IsNullOrEmpty(buildingName))
                buildingName = building.Name;

            int player = PlayerForBuilding(context, building);
            ResearchStartResult result = context.Runtime.Research.Enqueue(context.Variables,
                context.Runtime, building, buildingName, spec.Thing, player);
            switch (result)
            {
                case ResearchStartResult.WrongBuilding:
                    WarnOnce($"\u201C{spec.Thing}\u201D has to be researched at \u201C{Upgrades.RequiresOf(spec.Thing)}\u201D, not \u201C{buildingName}\u201D.");
                    break;
                case ResearchStartResult.AlreadyQueued:
                    WarnOnce($"\u201C{buildingName}\u201D is already researching \u201C{spec.Thing}\u201D.");
                    break;
                case ResearchStartResult.AtMaxLevel:
                    WarnOnce($"\u201C{spec.Thing}\u201D is already at its highest level for {Players.ActorName(player + 1)}.");
                    break;
                case ResearchStartResult.CannotAfford:
                    WarnOnce($"{Players.ActorName(player + 1)} can't afford \u201C{spec.Thing}\u201D right now \u2014 check its cost globals or Upgrades.events.");
                    break;
                case ResearchStartResult.Invalid:
                    WarnOnce("\u201Cresearch\u201D needs an upgrade name \u2014 write \u201Cresearch \"Stim Pack\" at Barracks\u201D.");
                    break;
            }
        }

        /// <summary><c>cancel research &lt;upgrade&gt; [at &lt;building&gt;]</c> — remove it from the
        /// queue and refund what was paid.</summary>
        private static void CancelResearchUpgrade(EventContext context, ActionSpec spec)
        {
            Actor building = ResolveProductionBuilding(context, spec.To);
            if (building == null)
            {
                WarnOnce(string.IsNullOrEmpty(spec.To)
                    ? "\u201Ccancel research\u201D needs a building \u2014 run it on the building's sheet or write \u201Ccancel research \"Stim Pack\" at Barracks\u201D."
                    : $"I couldn't find the building \u201C{spec.To}\u201D to cancel research at.");
                return;
            }
            if (!context.Runtime.Research.Cancel(context.Variables, context.Runtime, building, spec.Thing))
                WarnOnce($"\u201C{building.Name}\u201D has no \u201C{spec.Thing}\u201D in its research queue.");
        }

        /// <summary><c>put "&lt;timer&gt;" on cooldown for &lt;n&gt; seconds</c> — start a named
        /// per-actor timer (Task 27 Part E). Only the acting actor can be cooled down.</summary>
        private static void PutOnCooldown(EventContext context, ActionSpec spec)
        {
            if (context.Me == null)
            {
                WarnOnce("\u201Cput \u2026 on cooldown\u201D needs an actor \u2014 run it on a unit's sheet, not the global Game sheet.");
                return;
            }
            context.Runtime.Cooldowns.Start(context.Me, spec.Thing, spec.Duration);
        }

        /// <summary>The player a building belongs to: its fog entry first, then the acting sheet.</summary>
        private static int PlayerForBuilding(EventContext context, Actor building)
        {
            if (context.Runtime.Fog.TryGetActor(building, out FogActor info))
                return info.Player < 0 ? 0 : info.Player;
            return Tech.PlayerIndexOf(context);
        }

    }
}
