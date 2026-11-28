using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>
        /// `jump` / `jump strength &lt;n&gt;` / `jump again` (Task 7 G4 phase 3; the counted second
        /// take-off is Task 21 Part A): a vertical take-off, refused while the actor is already in
        /// the air so holding the key cannot chain jumps — `jump again` is the one exception and
        /// passes only while the actor's `my Jumps` still has a take-off left. A
        /// CharacterController gets the take-off as its stored vertical speed (the same number
        /// gravity then decays), a dynamic body gets <c>LinearVelocity.Y</c>, and a kinematic body
        /// or an actor with no body at all runs the scripted arc from <see cref="Step"/>. That arc
        /// writes <c>Position.Y</c> directly, so it is unswept and can clip a ceiling; a Dynamic
        /// sheet with no RigidBody on itself or an ancestor silently falls back to it, without the
        /// warning the move path gives a child body.
        /// Plays a `Jump` clip when the actor has an AnimatedModel and the project has one.
        /// </summary>
        private static void Jump(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cjump\u201D needs to run on an actor's sheet — the global Game sheet has no body to jump.");
                return;
            }
            bool grounded = IsGrounded(me);
            if (grounded)
                JumpsSpent.Remove(me); // standing on something starts the count over (a dynamic body has no jump flag to clear)
            JumpsSpent.TryGetValue(me, out int jumpsSpent);
            int jumpsLeft = PhysicsMovement.JumpsLeft(ConfiguredJumps(context, me), jumpsSpent);
            if (!PhysicsMovement.CanJump(grounded, spec.Again, jumpsLeft))
                return;
            JumpsSpent[me] = jumpsSpent + 1;
            TakeOff(context, me, PhysicsMovement.JumpVelocity(ResolveNumber(context, spec)), false, 0.0, 0.0);
        }

        /// <summary>
        /// `wall jump` / `wall jump strength &lt;n&gt;` (Task 21 Part B): a take-off off a wall the
        /// actor is not standing on. Refused on the ground (that is a plain `jump`) and refused
        /// with no wall in reach. Sets the upward strength plus an airborne push along the heading
        /// pointing away from the wall, so the character springs back into the lane it came from.
        /// A dynamic body gets the push as velocity; a kinematic or bodyless actor runs the
        /// scripted arc, which has no sideways motion (its transform belongs to the sheet).
        /// </summary>
        private static void WallJump(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cwall jump\u201D needs to run on an actor's sheet — the global Game sheet has no body to jump with.");
                return;
            }
            bool inReach = IsTouchingWall(me, out double headingX, out double headingZ);
            if (!PhysicsMovement.CanWallJump(IsGrounded(me), inReach))
                return;
            double strength = PhysicsMovement.JumpVelocity(ResolveNumber(context, spec));
            TakeOff(context, me, strength, true,
                headingX * PhysicsMovement.WallJumpSpeed, headingZ * PhysicsMovement.WallJumpSpeed);
        }

        /// <summary>Shared take-off for `jump`, `jump again` and `wall jump`: routes the strength
        /// by body, and when <paramref name="push"/> is set leaves an airborne horizontal push
        /// behind (the wall jump's spring away from the wall).</summary>
        private static void TakeOff(EventContext context, Actor me, double strength, bool push,
            double airX, double airZ)
        {
            PhysicsMoveMode mode = ResolveMoveMode(me, context.Sheet != null && context.Sheet.UsePhysicsMovement);

            // A jump anim is optional: a simple mesh has no model to animate, and a project
            // without a `Jump` clip should not warn on every hop.
            FlaxEngine.AnimatedModel model = ModelOf(me);
            if (model != null && model.SkinnedModel != null && LoadAnimation("Jump") != null)
                StartAnim(context, new ActionSpec { Thing = "Jump" }, false);

            switch (mode)
            {
                case PhysicsMoveMode.Character:
                    JumpingCharacters.Add(me);
                    CharacterMotions.TryGetValue(me, out PhysicsMovement.CharacterMotion motion);
                    CharacterMotions[me] = new PhysicsMovement.CharacterMotion
                    {
                        FallSpeed = strength,
                        AirX = push ? airX : (motion?.AirX ?? 0.0),
                        AirZ = push ? airZ : (motion?.AirZ ?? 0.0),
                    };
                    break;
                case PhysicsMoveMode.Dynamic:
                {
                    RigidBody body = FindBody(me);
                    if (body == null || !IsAncestorOrSelf(body, me))
                    {
                        StartScriptedJump(me, strength);
                        break;
                    }
                    Vector3 velocity = body.LinearVelocity;
                    body.LinearVelocity = new Vector3(
                        push ? (float)airX : velocity.X, (float)strength,
                        push ? (float)airZ : velocity.Z);
                    break;
                }
                default:
                    StartScriptedJump(me, strength);
                    break;
            }
        }

        /// <summary>The actor's `my Jumps` — how many take-offs it gets between landings — or
        /// <see cref="PhysicsMovement.DefaultJumps"/> when the sheet never set it. Asks
        /// <see cref="EventVariables.HasLocal"/> first, so a sheet without the variable never warns.</summary>
        private static double ConfiguredJumps(EventContext context, Actor me)
        {
            return context.Variables != null && context.Variables.HasLocal(me, "Jumps")
                ? context.Variables.GetLocal(me, "Jumps").AsNumber()
                : PhysicsMovement.DefaultJumps;
        }

        /// <summary>
        /// `climb &lt;thing&gt;` (Task 7 G4 phase 4): take hold of a ladder actor. X/Z lock to the
        /// ladder's axis, Y is driven at the climb speed and clamped to the ladder's span, and
        /// reaching either end ends the climb — a sheet steps off the top with `move forward`.
        /// `climb down` reverses the drive; a sheet that keeps the word on a held key can also
        /// climb back down because the span clamp keeps it on the ladder.
        /// </summary>
        private static void StartClimb(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cclimb\u201D needs to run on an actor's sheet — the global Game sheet has nothing to climb with.");
                return;
            }
            var ladder = ResolveThing(context, spec.Thing) as Actor;
            if (ladder == null)
            {
                WarnOnce($"I couldn't find the ladder \u201C{spec.Thing}\u201D to climb.");
                return;
            }
            double speed = Math.Abs(ResolveNumber(context, spec));
            if (speed < 1.0)
                speed = PhysicsMovement.DefaultClimbSpeed;
            // The climb owns the body: a walk or chase still pending must not fight it.
            StopMovingSubject(me);
            double bottom = ladder.Position.Y;
            Climbs[me] = new OngoingClimb
            {
                Ladder = ladder,
                Speed = speed,
                Direction = spec.Dir == "down" ? -1 : 1,
                Bottom = bottom,
                Top = bottom + LadderHeight(context, ladder),
            };
            MovedThisTick.Add(me);
        }

        /// <summary>True while the actor holds a ladder — the answer behind `me is climbing`.</summary>
        public static bool IsClimbing(Actor actor)
        {
            return actor != null && Climbs.ContainsKey(actor);
        }

        /// <summary>Lets go of the ladder. A dynamic body is put at rest so the climb speed does
        /// not carry over, and the character's stored fall speed starts fresh from let-go height.</summary>
        private static void StopClimb(Actor climber)
        {
            if (climber == null || !Climbs.Remove(climber))
                return;
            CharacterMotions.Remove(climber);
            RigidBody body = FindBody(climber);
            if (body != null && !body.IsKinematic)
                body.LinearVelocity = Vector3.Zero;
        }

        /// <summary>
        /// How tall a ladder is: `my LadderHeight` when the sheet authored one (centimetres), else
        /// the tallest collider under the ladder actor, else
        /// <see cref="PhysicsMovement.DefaultLadderHeight"/>. The span runs from the ladder actor's
        /// own Y upward, which matches how ladder props are placed (pivot at the base).
        /// </summary>
        private static double LadderHeight(EventContext context, Actor ladder)
        {
            double authored = context.ReadMy("LadderHeight").AsNumber();
            if (authored > 0.0)
                return authored;
            float tallest = 0f;
            GatherColliderHeight(ladder, ref tallest);
            return tallest > 0f ? tallest : PhysicsMovement.DefaultLadderHeight;
        }

        private static void GatherColliderHeight(Actor node, ref float tallest)
        {
            if (node == null || !node.IsActive)
                return;
            if (node is BoxCollider box)
                tallest = Math.Max(tallest, Math.Abs(box.Size.Y * node.Scale.Y));
            else if (node is SphereCollider sphere)
                tallest = Math.Max(tallest, Math.Abs(sphere.Radius * node.Scale.Y) * 2f);
            foreach (Actor child in node.Children)
                GatherColliderHeight(child, ref tallest);
        }

        /// <summary>Starts a scripted (no-body) jump arc from the actor's current height.</summary>
        private static void StartScriptedJump(Actor subject, double strength)
        {
            ScriptedJumps[subject] = new ScriptedJump
            {
                BaseY = subject.Position.Y,
                Height = 0.0,
                VelocityY = strength,
            };
        }

    }
}
