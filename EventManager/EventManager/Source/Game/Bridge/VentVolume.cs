using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    /// <summary>
    /// A duct a first-person body crawls through (Task_FPS Phase 9 Part A). Put this script on an
    /// empty actor in the scene, size it to the shaft, and nothing else is needed: walk in crouched
    /// and the duct keeps the body on its axis; crawl out and the body stands up again.
    ///
    /// The box is the actor's own: its origin is the duct's centre, its local <b>+Z</b> runs down
    /// the duct, and <see cref="Size"/> is the full extent along those axes (scaled by the actor, so
    /// the component can be sized either way in the editor). The numbers live in
    /// <see cref="VentCrawl"/>, which is pure and unit tested; this class only shares out the
    /// transform and writes the answer back.
    ///
    /// Why a component and not a word: a duct is scene geometry, not a thing the language should
    /// name. Entering is walking in, not a verb, so every duct in every scene behaves the same way
    /// and a sheet only reacts to it (`when me touches VentMouth`, `me is climbing`, `my Stance`).
    ///
    /// The stance is locked for as long as the body is inside, so releasing Ctrl at the far end of a
    /// duct cannot pop the player through the roof — `stand` warns once and changes nothing until the
    /// crawl is over. Only bodies that can crawl are touched: an actor with no CharacterController (a
    /// crate, a prop, a guard's marker) is ignored.
    /// </summary>
    public class VentVolume : Script
    {
        [Tooltip("Full size of the duct along this actor's own axes, in world units. Local +Z runs down the duct; a body taller than Size.Y cannot stand up inside it.")]
        public Vector3 Size = new Vector3(110f, 90f, 500f);

        [Tooltip("Ticked: entering the duct forces the crawl posture and refuses `stand` until the body leaves. Untick for a duct that only rails movement.")]
        public bool ForceCrouch = true;

        /// <summary>The bodies this volume is rail-ling right now, so an enter and an exit are one edge each.</summary>
        private readonly HashSet<Actor> _inside = new HashSet<Actor>();

        public override void OnUpdate()
        {
            Actor volume = Actor;
            EventsManager manager = EventsManager.Instance;
            EventRuntime runtime = manager?.Runtime;
            if (volume == null || !volume.IsActive || runtime == null)
                return;

            Vector3 scale = volume.Scale;
            // A duct scaled to nothing would divide by zero; treat a flattened axis as 1 so the
            // clamp centres on it instead.
            float scaleX = Math.Abs(scale.X) > 1e-4f ? scale.X : 1f;
            float scaleY = Math.Abs(scale.Y) > 1e-4f ? scale.Y : 1f;
            float scaleZ = Math.Abs(scale.Z) > 1e-4f ? scale.Z : 1f;
            Vector3 half = new Vector3(
                Size.X * 0.5f * (float)Math.Abs(scaleX),
                Size.Y * 0.5f * (float)Math.Abs(scaleY),
                Size.Z * 0.5f * (float)Math.Abs(scaleZ));

            IReadOnlyList<SheetInstance> sheets = runtime.Sheets;
            for (int i = 0; i < sheets.Count; i++)
            {
                SheetInstance sheet = sheets[i];
                if (!(sheet?.Actor is Actor actor) || actor is GlobalHost || !actor.IsActive)
                    continue;
                // Only a body that can crouch and be railed belongs in a duct.
                CharacterController controller = EventSheet.FindCharacterController(actor);
                if (controller == null)
                    continue;

                // The duct's own axes: undo the volume's rotation and scale, do the arithmetic
                // there, then put the answer back. Every axis is the duct's, never the world's.
                Vector3 offset = actor.Position - volume.Position;
                // The orientation is a unit quaternion, so its conjugate is the inverse turn. (Flax
                // 1.13 exposes no inverse helper on Quaternion.)
                Quaternion orientation = volume.Orientation;
                Quaternion inverse = new Quaternion(
                    -orientation.X, -orientation.Y, -orientation.Z, orientation.W);
                Vector3 turned = Vector3.Transform(offset, inverse);
                Vector3 local = new Vector3(turned.X / scaleX, turned.Y / scaleY, turned.Z / scaleZ);
                bool inside = VentCrawl.Inside(local.X, local.Y, local.Z, half.X, half.Y, half.Z);
                bool tracked = _inside.Contains(actor);

                if (inside && !tracked)
                {
                    _inside.Add(actor);
                    if (ForceCrouch)
                        FlaxActions.EnterVent(actor);
                }
                else if (!inside && tracked)
                {
                    _inside.Remove(actor);
                    FlaxActions.ExitVent(actor);
                    continue;
                }

                if (!inside)
                    continue;
                if (VentCrawl.Clamp(local.X, local.Y, local.Z, half.X, half.Y, half.Z, controller.Radius,
                        out double clampedX, out double clampedY, out double clampedZ))
                {
                    Vector3 scaledPoint = new Vector3(
                        (float)clampedX * scaleX,
                        (float)clampedY * scaleY,
                        (float)clampedZ * scaleZ);
                    actor.Position = volume.Position + Vector3.Transform(scaledPoint, orientation);
                }
            }

            ForgetRemoved();
        }

        /// <summary>
        /// Drops bodies that went away — a destroyed or deactivated actor must not keep its lock, and
        /// a stale entry would make the next body with the same reference enter silently.
        /// </summary>
        private void ForgetRemoved()
        {
            if (_inside.Count == 0)
                return;
            var gone = new List<Actor>();
            foreach (Actor actor in _inside)
                if (actor == null || !actor.IsActive)
                    gone.Add(actor);
            for (int i = 0; i < gone.Count; i++)
            {
                _inside.Remove(gone[i]);
                FlaxActions.ExitVent(gone[i]);
            }
        }
    }
}
