using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>
        /// <c>grab &lt;thing&gt;</c> (Task_FPS Phase 9 Part C): take a dynamic body and hold it
        /// <c>my GrabDistance</c> (default 120 cm) in front of the acting actor, at the actor's own
        /// height. The holding itself is <see cref="StepGrabs"/>, one tick at a time.
        ///
        /// Why a word and not a component that grabs whatever is under the crosshair: there is no
        /// crosshair pick in the bridge, a hard-coded key is nothing a sheet can author, and the
        /// pair already has the shape sheets know — <c>climb</c> takes a thing, <c>stop climbing</c>
        /// lets go, and <c>my Stance</c> reports it back. So <c>grab</c> takes a thing and
        /// <c>my Grabbed</c> reports it back, and which body is grabbable stays a scene decision.
        ///
        /// Every refusal warns once and changes nothing: no such actor, an actor that is not a
        /// physics body, a kinematic one (nothing pushes it around, so a spring cannot hold it), or
        /// a body another actor already holds.
        /// </summary>
        private static void Grab(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cgrab\u201D needs to run on an actor's sheet \u2014 the global Game sheet has no body to hold with.");
                return;
            }
            if (!(ResolveThing(context, spec.Thing) is Actor target))
            {
                WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to grab.");
                return;
            }
            if (ReferenceEquals(target, me))
            {
                WarnOnce($"\u201C{me.Name}\u201D can't grab itself.");
                return;
            }
            RigidBody body = FindBody(target);
            if (body == null)
            {
                WarnOnce($"\u201C{target.Name}\u201D isn't a physics body \u2014 grab a crate, not a wall (it needs a Rigid Body).");
                return;
            }
            if (body.IsKinematic)
            {
                WarnOnce($"\u201C{target.Name}\u201D is kinematic, so no force moves it \u2014 clear Is Kinematic on its Rigid Body to grab it.");
                return;
            }
            if (FindHolder(body, out Actor holder) && !ReferenceEquals(holder, me))
            {
                WarnOnce($"\u201C{target.Name}\u201D is already held by \u201C{holder.Name}\u201D.");
                return;
            }

            // One body at a time, the way `climb` replaces a climb: the old hold is released first.
            StopGrab(me);
            Grabs[me] = new OngoingGrab
            {
                Holder = me,
                Target = target,
                Body = body,
                Distance = GrabSpring.PositiveOr(context.ReadMy("GrabDistance").AsNumber(), GrabSpring.DefaultDistance),
                Break = GrabSpring.PositiveOr(context.ReadMy("GrabBreak").AsNumber(), GrabSpring.DefaultBreak),
            };
            MirrorGrabbed(me, target.Name);
        }

        /// <summary>
        /// <c>stop grabbing</c>: let go. The body keeps its gravity (which was never turned off), so
        /// it falls, and <c>my Grabbed</c> goes back to empty. A holder that never held anything is
        /// a quiet no-op, so a sheet can say it on a key release every time.
        /// </summary>
        private static void StopGrab(Actor holder)
        {
            if (holder == null || !Grabs.TryGetValue(holder, out _))
                return;
            Grabs.Remove(holder);
            MirrorGrabbed(holder, "");
        }

        /// <summary>The actor already holding this body, if any \u2014 one crate, one pair of hands.</summary>
        private static bool FindHolder(RigidBody body, out Actor holder)
        {
            holder = null;
            if (body == null)
                return false;
            foreach (var pair in Grabs)
                if (ReferenceEquals(pair.Value.Body, body))
                {
                    holder = pair.Key;
                    return true;
                }
            return false;
        }

        /// <summary>
        /// One tick of every hold, run from <see cref="Step"/> while the session runs. The hold
        /// point is the holder's position plus its forward times the grab distance, at the holder's
        /// own height; the force is the spring's answer on each axis (plus the lift that cancels
        /// gravity on Y) times the body's mass, through <c>AddForce(ForceMode.Force)</c>.
        ///
        /// The hold ends here when the body is torn past <c>my GrabBreak</c> or either end of it
        /// goes away, and the warning says which, because a crate that silently stopped following
        /// is the one failure a sheet cannot see.
        /// </summary>
        private static void StepGrabs()
        {
            if (Grabs.Count == 0)
                return;
            var holds = new List<KeyValuePair<Actor, OngoingGrab>>(Grabs);
            foreach (var pair in holds)
            {
                Actor holder = pair.Key;
                OngoingGrab grab = pair.Value;
                RigidBody body = grab.Body;
                if (holder == null || holder.Scene == null || !holder.IsActive ||
                    body == null || body.Scene == null || !body.IsActive)
                {
                    StopGrab(holder);
                    continue;
                }

                Vector3 holdPoint = holder.Position +
                    Vector3.Transform(Vector3.Forward, holder.Orientation) * (float)grab.Distance;
                Vector3 offset = body.Position - holdPoint;
                if (GrabSpring.IsBroken(offset.X, offset.Y, offset.Z, grab.Break))
                {
                    string name = grab.Target != null ? grab.Target.Name : body.Name;
                    WarnOnce($"\u201C{holder.Name}\u201D let go of \u201C{name}\u201D \u2014 it was torn more than {(int)grab.Break} cm away.");
                    StopGrab(holder);
                    continue;
                }

                Vector3 velocity = body.LinearVelocity;
                double ax = GrabSpring.Acceleration(body.Position.X, velocity.X, holdPoint.X, grab.Strength, grab.Damping);
                double az = GrabSpring.Acceleration(body.Position.Z, velocity.Z, holdPoint.Z, grab.Strength, grab.Damping);
                double ay = GrabSpring.Acceleration(body.Position.Y, velocity.Y, holdPoint.Y, grab.Strength, grab.Damping)
                          + GrabSpring.GravityCompensation(Physics.Gravity.Y);

                body.WakeUp();
                body.AddForce(new Vector3((float)ax, (float)ay, (float)az) * body.Mass, ForceMode.Force);
            }
        }

        /// <summary>
        /// Drops every hold on this actor: it is the holder (a <c>teleport</c>, a <c>respawn</c>, a
        /// scene teardown), or it is the body itself, which no spring can follow through a warp.
        /// The same reset path <see cref="ForgetStance"/> uses, so a held crate cannot follow the
        /// player into the next room.
        /// </summary>
        private static void ForgetGrab(Actor subject)
        {
            if (subject == null || Grabs.Count == 0)
                return;
            StopGrab(subject);
            var dropped = new List<Actor>();
            foreach (var pair in Grabs)
                if (ReferenceEquals(pair.Value.Target, subject) ||
                    IsAncestorOrSelf(pair.Value.Body, subject))
                    dropped.Add(pair.Key);
            for (int i = 0; i < dropped.Count; i++)
                StopGrab(dropped[i]);
        }

        /// <summary>Writes <c>my Grabbed</c> on the holder: the body's name, or nothing.</summary>
        private static void MirrorGrabbed(Actor holder, string name)
        {
            EventsManager.Instance?.Runtime?.Variables.SetLocal(
                holder, GrabSpring.Variable, ValueBox.OfText(name ?? ""));
        }
    }
}
