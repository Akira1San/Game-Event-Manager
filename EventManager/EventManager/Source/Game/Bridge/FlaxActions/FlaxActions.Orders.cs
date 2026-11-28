using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary><c>attack-move to &lt;target&gt;</c> — walk toward a target, ready to
        /// engage anything met on the way. The order completes on arrival (Task 18 Part E).</summary>
        private static void StartAttackMove(EventContext context, ActionSpec spec)
        {
            Actor me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cattack-move\u201D needs to run on a unit's sheet \u2014 the global Game sheet has no body to move.");
                return;
            }
            if (!TryResolveOrderTarget(context, spec.Thing, out object target, out string targetName, out bool isPosition))
                return;
            context.Runtime.Wander.Clear(me);
            var order = new UnitOrder
            {
                Kind = UnitOrderKind.AttackMove,
                Name = "attack-move",
                Target = target,
                TargetName = targetName,
                HasPositionTarget = isPosition,
            };
            CaptureOrderPoint(order, isPosition);
            context.Runtime.Orders.StartOrder(context.Variables, context.Runtime, me, order);
            BeginOrderMove(context.Runtime, me, order, OrderManager.MoveSpeedOf(context.Variables, me));
        }

        /// <summary><c>attack &lt;target&gt;</c> — close to the edge of this unit's own attack
        /// range and stop there; a target already in range is not walked into. The order stays
        /// active so the sheet's <c>me is in range of …</c> line decides when to strike.</summary>
        private static void StartAttack(EventContext context, ActionSpec spec)
        {
            Actor me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cattack\u201D needs to run on a unit's sheet \u2014 the global Game sheet has no body to move.");
                return;
            }
            if (!TryResolveOrderTarget(context, spec.Thing, out object target, out string targetName, out bool isPosition))
                return;
            // A pair the matchup table forbids is refused here (Task 28 Part D) instead of
            // walking the unit across the map to swing at something it cannot reach. One
            // warning names the global that would allow it. Only `attack` is gated this way;
            // `attack-move` still travels and lets the sheet decide what it meets.
            string refusal = AirTargeting.Refusal(context, target);
            if (refusal != null)
            {
                WarnOnce(refusal);
                return;
            }
            context.Runtime.Wander.Clear(me);
            var order = new UnitOrder
            {
                Kind = UnitOrderKind.Attack,
                Name = "attack",
                Target = target,
                TargetName = targetName,
                HasPositionTarget = isPosition,
            };
            CaptureOrderPoint(order, isPosition);
            context.Runtime.Orders.StartOrder(context.Variables, context.Runtime, me, order);
            // A `ranged` unit (Task 23 Part A) stops at its attack range — declared, or the
            // ranged default. A melee unit without a declared range keeps the old behaviour and
            // walks into contact.
            double range = OrderManager.StopDistanceFor(context);
            Actor targetActor = target as Actor;
            if (range > 0 && targetActor != null && targetActor.Scene != null)
            {
                double dx = me.Position.X - targetActor.Position.X;
                double dz = me.Position.Z - targetActor.Position.Z;
                if (System.Math.Sqrt(dx * dx + dz * dz) <= range)
                    return;
                BeginOrderMove(context.Runtime, me, order, OrderManager.MoveSpeedOf(context.Variables, me), range);
                return;
            }
            BeginOrderMove(context.Runtime, me, order, OrderManager.MoveSpeedOf(context.Variables, me));
        }

        /// <summary><c>stop</c> — cancel the current and queued orders and leave the unit idle.</summary>
        private static void StopOrder(EventContext context)
        {
            Actor me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cstop\u201D needs to run on a unit's sheet \u2014 the global Game sheet has no body to stop.");
                return;
            }
            StopMovingSubject(me);
            context.Runtime.Wander.Clear(me);
            context.Runtime.Orders.Stop(context.Variables, me);
        }

        /// <summary><c>gather &lt;node&gt;</c> — walk a worker to a resource node and stop beside
        /// it. The economy stays authored (Task 30 Part B), so the word is the order and not the
        /// mining: on arrival `when gather order completes` fires and the node's own sheet ticks
        /// the income. The node is the order's target, so a queued or selection-wide gather walks
        /// to the node it was given for.</summary>
        private static void StartGather(EventContext context, ActionSpec spec)
        {
            Actor me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cgather\u201D needs to run on a unit's sheet \u2014 the global Game sheet has no body to move.");
                return;
            }
            if (!TryResolveOrderTarget(context, spec.Thing, out object target, out string targetName, out bool isPosition))
                return;
            if (target is Actor node && !RightClickOrders.IsResourceNode(context.Variables, node))
                WarnOnce($"\u201C{node.Name}\u201D isn't tagged as a resource node \u2014 give it \u201Cset my NodeAmount to 1500\u201D before gathering from it.");
            context.Runtime.Wander.Clear(me);
            var order = new UnitOrder
            {
                Kind = UnitOrderKind.Gather,
                Name = "gather",
                Target = target,
                TargetName = targetName,
                HasPositionTarget = isPosition,
            };
            CaptureOrderPoint(order, isPosition);
            context.Runtime.Orders.StartOrder(context.Variables, context.Runtime, me, order);
            BeginOrderMove(context.Runtime, me, order, OrderManager.MoveSpeedOf(context.Variables, me),
                OrderManager.DefaultInteractionRange);
        }

        /// <summary><c>repair &lt;target&gt;</c> — walk to a damaged friendly unit or building and
        /// stop beside it, where the sheet's own `me is near …` block heals it. The repair itself
        /// stays authored, so a unit without a repair line simply walks over.</summary>
        private static void StartRepair(EventContext context, ActionSpec spec)
        {
            Actor me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Crepair\u201D needs to run on a unit's sheet \u2014 the global Game sheet has no body to move.");
                return;
            }
            if (!TryResolveOrderTarget(context, spec.Thing, out object target, out string targetName, out bool isPosition))
                return;
            if (target is Actor ally && !RightClickOrders.IsDamaged(context.Variables, ally))
                WarnOnce($"\u201C{ally.Name}\u201D isn't damaged \u2014 nothing to repair yet.");
            context.Runtime.Wander.Clear(me);
            var order = new UnitOrder
            {
                Kind = UnitOrderKind.Repair,
                Name = "repair",
                Target = target,
                TargetName = targetName,
                HasPositionTarget = isPosition,
            };
            CaptureOrderPoint(order, isPosition);
            context.Runtime.Orders.StartOrder(context.Variables, context.Runtime, me, order);
            BeginOrderMove(context.Runtime, me, order, OrderManager.MoveSpeedOf(context.Variables, me),
                OrderManager.DefaultInteractionRange);
        }

        /// <summary><c>hold position</c> — drop queued orders and freeze in place.</summary>
        private static void HoldPosition(EventContext context)
        {
            Actor me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Chold position\u201D needs to run on a unit's sheet \u2014 the global Game sheet has no body to hold.");
                return;
            }
            StopMovingSubject(me);
            context.Runtime.Wander.SetStill(me);
            context.Runtime.Orders.Hold(context.Variables, me);
        }

        /// <summary><c>add order to queue</c> — append a copy of the current order behind it.</summary>
        private static void AddOrderToQueue(EventContext context)
        {
            Actor me = context.Me as Actor;
            UnitOrder current = me == null ? null : context.Runtime.Orders.CurrentOrderOf(me);
            if (current == null)
            {
                WarnOnce("\u201Cadd order to queue\u201D needs an active order to copy \u2014 issue a move or attack first.");
                return;
            }
            context.Runtime.Orders.AddOrder(context.Variables, context.Runtime, me, new UnitOrder
            {
                Kind = current.Kind,
                Name = current.Name,
                Target = current.Target,
                TargetName = current.TargetName,
                HasPositionTarget = current.HasPositionTarget,
            });
        }

        /// <summary><c>clear orders</c> — silently drop the current and queued orders.</summary>
        private static void ClearOrders(EventContext context)
        {
            Actor me = context.Me as Actor;
            if (me == null)
                return;
            StopMovingSubject(me);
            context.Runtime.Wander.Clear(me);
            context.Runtime.Orders.Clear(context.Variables, me);
        }

        /// <summary>
        /// Remembers where <c>there</c> pointed when the order was written (Task 29 Part C), so
        /// the order owns its destination instead of reading the latest click when it starts.
        /// </summary>
        private static void CaptureOrderPoint(UnitOrder order, bool isPosition)
        {
            if (order == null || !isPosition || !LastClickPosition.HasValue)
                return;
            Vector3 point = LastClickPosition.Value;
            order.SetPoint(point.X, point.Y, point.Z);
        }

        /// <summary>
        /// The right click's default order (Task 29 Part C): one decision from
        /// <see cref="RightClickOrders"/> applied to every selected actor, so a drag-selected
        /// group all moves, attacks or sets a rally point. Shift appends to each unit's queue
        /// instead of replacing it, and a selection the table answers with "no order" is left
        /// alone. Returns how many actors took an order.
        /// The target's team comes from the fog grid's `my Player` and, when that separates
        /// nobody, from `my Hostile` (`enemy type` writes it); a fog-hidden target is ground.
        /// </summary>
        public static int IssueDefaultOrder(EventRuntime runtime, Actor target, bool hasPoint,
            Vector3 point, bool append)
        {
            if (runtime == null || runtime.Selection.Count == 0)
                return 0;
            var selected = new List<object>(runtime.Selection.Selected);
            int issued = 0;
            bool warnedRefusal = false;
            foreach (object item in selected)
            {
                Actor me = item as Actor;
                if (me == null || me.Scene == null)
                    continue;
                bool isBuilding = runtime.Construction.IsBuilding(me);
                bool lifted = runtime.LiftOff.IsFlying(me);
                bool samePlayer = SamePlayerAs(runtime, me, target);
                RightClickTarget kind = RightClickOrders.Classify(
                    target != null, hasPoint,
                    isBuilding: runtime.IsBuildingActor(target),
                    samePlayer: samePlayer,
                    isResourceNode: RightClickOrders.IsResourceNode(runtime.Variables, target),
                    hostile: RightClickOrders.IsDeclaredEnemy(runtime.Variables, me, target),
                    hidden: HiddenFromPlayer(runtime, samePlayer, target));
                DefaultOrderKind order = RightClickOrders.Resolve(
                    hasSelection: true, buildingSelection: isBuilding, liftedBuilding: lifted, target: kind,
                    targetDamaged: RightClickOrders.IsDamaged(runtime.Variables, target));
                if (order == DefaultOrderKind.None)
                    continue;

                var context = new EventContext
                {
                    Variables = runtime.Variables,
                    World = runtime.World,
                    Runtime = runtime,
                    Me = me,
                    Other = target,
                    Sheet = runtime.FindSheetFor(me),
                };

                if (order == DefaultOrderKind.Rally)
                {
                    runtime.Orders.SetRallyPoint(me, target, target == null ? "there" : target.Name,
                        hasPoint, point.X, point.Y, point.Z);
                    issued++;
                    continue;
                }

                if (order == DefaultOrderKind.Attack)
                {
                    // The same matchup gate an authored `attack` order uses (Task 28 Part D), so
                    // a ground unit is not walked over to swing at the sky. One warning for the
                    // whole click, not one per selected actor.
                    string refusal = AirTargeting.Refusal(context, target);
                    if (refusal != null)
                    {
                        if (!warnedRefusal)
                        {
                            WarnOnce(refusal);
                            warnedRefusal = true;
                        }
                        continue;
                    }
                }

                bool hadOrders = runtime.Orders.HasOrders(me);
                UnitOrderKind kindOfOrder = UnitOrderKindOf(order);
                var unitOrder = new UnitOrder
                {
                    Kind = kindOfOrder,
                    Name = RightClickOrders.OrderName(order),
                    Target = target,
                    TargetName = target == null ? "there" : target.Name,
                    HasPositionTarget = target == null && hasPoint,
                };
                if (target == null && hasPoint)
                    unitOrder.SetPoint(point.X, point.Y, point.Z);
                runtime.Wander.Clear(me);
                if (append)
                    runtime.Orders.AddOrder(runtime.Variables, runtime, me, unitOrder);
                else
                    runtime.Orders.StartOrder(runtime.Variables, runtime, me, unitOrder);
                issued++;
                // Appended behind a running order, it waits for the bridge's pending-order loop;
                // a replacing order always walks, so a second click retargets a moving unit.
                if (!RightClickOrders.StartsWalkNow(append, hadOrders))
                    continue;
                double range = kindOfOrder == UnitOrderKind.Attack ? OrderManager.StopDistanceFor(context)
                    : kindOfOrder == UnitOrderKind.Move ? 0
                    : OrderManager.DefaultInteractionRange;
                BeginOrderMove(runtime, me, unitOrder, OrderManager.MoveSpeedOf(context.Variables, me), range);
            }
            return issued;
        }

        /// <summary>
        /// The order kind a table decision writes. The queue, the order triggers and
        /// `my current order` all name it, so `gather` and `repair` read back as themselves
        /// instead of as a move.
        /// </summary>
        private static UnitOrderKind UnitOrderKindOf(DefaultOrderKind order)
        {
            switch (order)
            {
                case DefaultOrderKind.Attack:
                    return UnitOrderKind.Attack;
                case DefaultOrderKind.Gather:
                    return UnitOrderKind.Gather;
                case DefaultOrderKind.Repair:
                    return UnitOrderKind.Repair;
                default:
                    return UnitOrderKind.Move;
            }
        }

        /// <summary>
        /// Whether two actors belong to the same player as the fog grid records it (`my Player`,
        /// default 0). A scene that never wrote a player therefore reads as one team here, which
        /// is why <see cref="RightClickOrders.IsDeclaredEnemy"/> is the second half of the enemy
        /// test: `my Hostile` still marks the enemies in an unauthored scene.
        /// </summary>
        private static bool SamePlayerAs(EventRuntime runtime, Actor me, Actor other)
        {
            if (runtime == null || me == null || other == null)
                return true;
            return runtime.Fog.PlayerOf(me) == runtime.Fog.PlayerOf(other);
        }

        /// <summary>
        /// Whether fog is hiding <paramref name="other"/> from the local player. Fog only swaps
        /// draw passes, so a hidden unit's collider still catches the right click's ray; the
        /// click then reads as bare ground instead of ordering an attack on a unit nobody can
        /// see. Only an actor the grid knows and places on another team can be hidden, so a
        /// scene with no players authored (everyone on player 0) is never affected.
        /// </summary>
        private static bool HiddenFromPlayer(EventRuntime runtime, bool samePlayer, Actor other)
        {
            if (runtime == null || other == null || samePlayer)
                return false;
            FogOfWarManager fog = runtime.Fog;
            return fog != null && fog.Enabled && !fog.IsVisibleTo(fog.LocalPlayer, other);
        }

        /// <summary><c>set rally point to &lt;target&gt;</c> — where this building's newly
        /// spawned units should walk.</summary>
        private static void SetRallyPoint(EventContext context, ActionSpec spec)
        {
            Actor me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cset rally point\u201D needs to run on a building's sheet.");
                return;
            }
            if (!TryResolveOrderTarget(context, spec.Thing, out object target, out string targetName, out bool isPosition))
                return;
            // A clicked rally keeps its own point (Task 29 Part C), so a unit trained later
            // walks to the spot the player picked rather than the last click anywhere.
            Vector3? rallyPoint = isPosition ? LastClickPosition : null;
            context.Runtime.Orders.SetRallyPoint(me, target, isPosition ? "there" : targetName,
                rallyPoint.HasValue, rallyPoint?.X ?? 0, rallyPoint?.Y ?? 0, rallyPoint?.Z ?? 0);
        }

        /// <summary>Resolves an order's target actor or the last clicked ground position.</summary>
        private static bool TryResolveOrderTarget(EventContext context, string thing,
            out object target, out string targetName, out bool isPosition)
        {
            target = null;
            targetName = thing ?? "";
            isPosition = false;
            if (string.IsNullOrEmpty(thing))
            {
                WarnOnce("an order needs a target, like \u201Cattack-move to Enemy\u201D.");
                return false;
            }
            if (thing == "there")
            {
                if (!LastClickPosition.HasValue)
                {
                    WarnOnce("\u201Cthere\u201D needs a clicked position first \u2014 click somewhere in the scene to set it.");
                    return false;
                }
                isPosition = true;
                return true;
            }
            target = ResolveThing(context, thing) as Actor;
            if (target == null)
            {
                WarnOnce($"I couldn't find \u201C{thing}\u201D to order.");
                return false;
            }
            return true;
        }

        /// <summary>
        /// A selected unit's own slot around a group destination (Task 23 Part C). A unit that is
        /// not selected, or is the whole selection, keeps the point unchanged.
        /// </summary>
        private static Vector3 FormationSlot(EventRuntime runtime, Actor me, Vector3 destination)
        {
            Selection selection = runtime?.Selection;
            if (selection == null || selection.Count <= 1)
                return destination;
            IReadOnlyList<object> selected = selection.Selected;
            int index = -1;
            for (int i = 0; i < selected.Count; i++)
            {
                if (ReferenceEquals(selected[i], me))
                {
                    index = i;
                    break;
                }
            }
            if (index < 0)
                return destination;
            Formations.Slot(Formations.KindFrom(runtime.Variables), index, selected.Count,
                Formations.SpacingFrom(runtime.Variables),
                destination.X - me.Position.X, destination.Z - me.Position.Z,
                out double offsetX, out double offsetZ);
            if (offsetX == 0 && offsetZ == 0)
                return destination;
            return new Vector3(destination.X + (float)offsetX, destination.Y,
                destination.Z + (float)offsetZ);
        }

        /// <summary>Starts NavMesh movement for an order; a path the mesh refutes raises
        /// <c>when path blocked</c> and stops the unit instead of walking through walls, while a
        /// mesh that cannot answer at all (nothing baked, still building, a point off it) walks
        /// the straight line and raises nothing. <paramref name="stopDistance"/> shortens the walk
        /// to that distance from the target (attack range).</summary>
        private static void BeginOrderMove(EventRuntime runtime, Actor me, UnitOrder order, double speed,
            double stopDistance = 0)
        {
            if (runtime == null || me == null || me.Scene == null || order == null)
                return;
            Actor targetActor = order.Target as Actor;
            Vector3 destination;
            bool positionTarget = order.HasPositionTarget || order.TargetName == "there";
            bool groupOrder = positionTarget;
            bool snapToTarget = false;
            bool arrivesAtThere = true;
            if (targetActor != null && targetActor.Scene != null)
            {
                destination = targetActor.Position;
                if (stopDistance > 0)
                {
                    OrderManager.ApproachPoint(me.Position.X, me.Position.Z,
                        targetActor.Position.X, targetActor.Position.Z, stopDistance,
                        out double stopX, out double stopZ);
                    destination = new Vector3((float)stopX, targetActor.Position.Y, (float)stopZ);
                    positionTarget = true;
                    arrivesAtThere = false;
                }
                else
                    snapToTarget = true;
            }
            else if (positionTarget)
            {
                // An order keeps the point it was given (Task 29 Part C), so a queued or
                // selection-wide order does not follow a later click. Only orders written
                // before this existed still read the last click.
                if (order.HasPoint)
                    destination = new Vector3((float)order.PointX, (float)order.PointY, (float)order.PointZ);
                else if (LastClickPosition.HasValue)
                    destination = LastClickPosition.Value;
                else
                    return;
            }
            else
                return;

            // A group's ground order spreads over a formation so the units don't stack on one
            // point (Task 23 Part C). Actor targets keep converging on the actor.
            if (groupOrder)
                destination = FormationSlot(runtime, me, destination);

            // A flyer ignores the NavMesh and the terrain map (Task 28 Part B): one waypoint, at
            // the height it holds — or the target's, when the target flies too.
            if (AirPath.IsFlying(runtime.Variables, me))
            {
                if (targetActor != null && targetActor.Scene != null)
                    ChaseAltitude(runtime, me, targetActor);
                double flyingAt = AltitudeOf(me);
                destination = new Vector3(destination.X,
                    (float)Altitude.GroundY(me.Position.Y, flyingAt), destination.Z);
                Remember(new OngoingMove
                {
                    Subject = me,
                    Target = snapToTarget ? targetActor : null,
                    Goto = true,
                    HasPositionTarget = positionTarget,
                    PositionTarget = destination,
                    Path = DirectRoute(destination),
                    PathIndex = 0,
                    Speed = speed,
                    Mode = PhysicsMoveMode.Transform,
                    CompletesOrder = true,
                    ArrivesAtThere = arrivesAtThere,
                });
                return;
            }

            // A destination this unit's type can never stand on is a blocked path, not a walk
            // that stalls at the shoreline (Task 22 Part B).
            if (TerrainBlocksStep(me, destination))
            {
                runtime.Orders.ReportPathBlocked(runtime, me);
                return;
            }

            NavRouteAnswer answer = QueryNavRoute(me.Position, destination, out Vector3[] route);
            if (NavRoute.Stops(answer))
            {
                // Both ends sit on a baked mesh that has no way between them: this is a real
                // block, so the unit stops and `when path blocked` fires. Walking the straight
                // line here is what used to put units through walls.
                runtime.Orders.ReportPathBlocked(runtime, me);
                WarnPathBlocked(me, positionTarget ? "the clicked spot" : "its target");
                return;
            }
            if (NavRoute.WalksStraight(answer))
            {
                // The mesh could not answer — nothing baked, still building, or a point off it —
                // so nothing is actually in the way: walk the straight line and raise no
                // trigger, because the unit never stopped.
                WarnNoNavRoute(me, positionTarget ? "the clicked spot" : "its target");
                route = DirectRoute(destination);
            }

            Remember(new OngoingMove
            {
                Subject = me,
                Target = snapToTarget ? targetActor : null,
                Goto = true,
                HasPositionTarget = positionTarget,
                PositionTarget = destination,
                Path = route,
                PathIndex = 0,
                Speed = speed,
                Mode = ResolveMoveMode(me, runtime.FindSheetFor(me)?.UsePhysicsMovement ?? false),
                CompletesOrder = true,
                ArrivesAtThere = arrivesAtThere,
            });
        }

    }
}
