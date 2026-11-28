using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>
        /// One tick of a running shake: decay the amplitude, add the tick's offset to the framing
        /// the rig just wrote (or to the framing captured when the shake began, when no rig owns
        /// the camera), and put the camera exactly back where it was once the time runs out.
        /// </summary>
        private static void StepCameraShake(CameraState cam)
        {
            if (cam == null || !cam.IsShaking)
                return;
            // A first-person rig owns both position and rotation (a camera parented to the
            // player), so there is no framing to wobble safely yet — parked there for now.
            if (cam.IsFirstPerson)
            {
                cam.ClearShake();
                return;
            }
            Actor camera = FlaxWorld.FindCamera();
            if (camera == null)
            {
                cam.ClearShake();
                return;
            }
            CameraState.ShakeState shake = cam.Shake;
            // A rig rewrites the position absolutely every tick, so the framing underneath the
            // wobble is the rig's, not the start's. Free-pan mode is a rig too: its framing is the
            // pan focus plus the zoomed offsets, which `UpdateCameraPan` places later this frame.
            var variables = EventsManager.Instance?.Runtime?.Variables;
            bool freePan = FreeCameraOwns(cam, variables);
            bool rigOwnsCamera = freePan || cam.FollowTarget != null || cam.AtTarget != null;
            Vector3 basePosition = freePan ? FreeCameraPosition(variables)
                : rigOwnsCamera ? camera.Position : ToVector3(shake.BasePosition);
            shake.Elapsed += DeltaTime;
            shake.Tick++;
            double amplitude = CameraShake.Amplitude(shake.Strength, shake.Duration, shake.Elapsed);
            if (amplitude <= 0.0)
            {
                camera.Position = basePosition; // exact framing back, not an offset of zero
                cam.ClearShake();
                return;
            }
            CameraShake.Offset(amplitude, shake.Seed, shake.Tick, out double ox, out double oy, out double oz);
            // The offset is added to the framing for this tick only: the camera's saved position is
            // always the rig's, so the shake can never accumulate into a drift.
            shake.Offset = new CameraPoint(ox, oy, oz);
            camera.Position = basePosition + ToVector3(shake.Offset);
        }

        /// <summary>
        /// <c>shake camera strength &lt;n&gt; for &lt;s&gt;</c>: start a shake, or refresh the running
        /// one. The stronger strength wins and the timer keeps the longer of the two, so a burst of
        /// slams lengthens the wobble instead of stacking amplitudes forever. The camera is put
        /// back at <see cref="CameraState.ShakeState.BasePosition"/> when the time runs out.
        /// </summary>
        private static void StartCameraShake(EventContext context, ActionSpec spec)
        {
            Actor camera = FlaxWorld.FindCamera();
            if (camera == null)
            {
                WarnOnce("\u201Cshake camera\u201D needs a Camera actor in the scene.");
                return;
            }
            double strength = spec.AmountNode != null || spec.HasNumber ? Math.Abs(ResolveNumber(context, spec)) : 0.0;
            if (strength < 0.01)
                strength = CameraShake.DefaultStrength;
            double duration = spec.Duration > 0.0 ? spec.Duration : CameraShake.DefaultDuration;
            // A running shake has already displaced the camera: the framing underneath it is the
            // captured one, unless a rig owns the camera (then the rig rewrites it every tick).
            // Free-pan mode's framing is never the displaced position, so it is rebuilt from the
            // pan focus instead of being read off the camera.
            CameraState cam = context.Runtime != null ? context.Runtime.Camera : Cam;
            if (cam == null)
                return;
            var variables = context.Runtime != null ? context.Runtime.Variables : null;
            Vector3 basePosition = FreeCameraOwns(cam, variables)
                ? FreeCameraPosition(variables)
                : cam.FollowTarget != null || cam.AtTarget != null
                    ? camera.Position
                    : cam.IsShaking ? ToVector3(cam.Shake.BasePosition) : camera.Position;
            if (cam.IsShaking)
            {
                CameraState.ShakeState running = cam.Shake;
                CameraShake.Merge(running.Strength, running.Elapsed, running.Duration, strength, duration,
                    out double mergedStrength, out double mergedDuration);
                running.Strength = mergedStrength;
                running.Duration = running.Elapsed + mergedDuration;
                running.BasePosition = ToPoint(basePosition);
                return;
            }
            cam.Shake = new CameraState.ShakeState
            {
                Strength = strength,
                Duration = duration,
                Elapsed = 0.0,
                Seed = cam.NextShakeSeed(),
                Tick = 0,
                BasePosition = ToPoint(basePosition),
            };
        }

        /// <summary>
        /// <c>camera follows &lt;thing&gt;</c> (Task 52): carry the camera along with the subject
        /// from the shot the scene authored. The offset is the camera's own position minus the
        /// subject's, captured when the follow starts, and the authored rotation is kept too: a
        /// follow never re-frames or re-aims the shot. The easing lives in
        /// <c>EventsManager.UpdateCameraFollow</c>, which is the only place that writes the
        /// followed position each tick.
        /// </summary>
        private static void StartCameraFollow(EventContext context, ActionSpec spec)
        {
            var target = ResolveThing(context, spec.Thing) as Actor;
            if (target == null)
            {
                WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D for the camera to follow.");
                return;
            }
            Actor camera = FlaxWorld.FindCamera();
            if (camera == null)
            {
                WarnOnce("\u201Ccamera follows\u201D needs a Camera actor in the scene.");
                return;
            }

            // The offset is the shot the scene authored: the camera's own position minus the
            // subject's, captured now (Task 52). A camera placed above and behind the player keeps
            // exactly that framing and the follow carries it along; the damping in
            // UpdateCameraFollow is what smooths the lag-and-return.
            CameraPoint offset = CameraFollow.Offset(
                new CameraPoint(camera.Position.X, camera.Position.Y, camera.Position.Z),
                new CameraPoint(target.Position.X, target.Position.Y, target.Position.Z));
            // Following releases both the snap and the aim (CameraState.Follow).
            context.Runtime.Camera.Follow(target, offset);
            context.Runtime.Variables.SetGlobal(CameraRig.FreeVariable, ValueBox.OfNumber(0));
            context.Runtime.Variables.SetGlobal("CameraFollow", ValueBox.OfNumber(0));
        }

        /// <summary>
        /// <c>camera looks at &lt;thing&gt;</c>: aim the scene camera at the target each tick,
        /// and release any explicit follow so the aim isn't overwritten.
        /// </summary>
        private static void StartCameraLookAt(EventContext context, ActionSpec spec)
        {
            var target = ResolveThing(context, spec.Thing) as Actor;
            if (target == null)
            {
                WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D for the camera to look at.");
                return;
            }
            // Aiming elsewhere releases the follow — the two must not fight each tick.
            context.Runtime.Camera.LookAt(target);
            context.Runtime.Variables.SetGlobal(CameraRig.FreeVariable, ValueBox.OfNumber(0));
            Actor lookCamera = FlaxWorld.FindCamera();
            if (lookCamera != null)
                LookAtNoRoll(lookCamera, target.Position);
        }

        /// <summary>
        /// <c>camera at &lt;thing&gt;</c>: snap the camera to the target's position each tick
        /// (offset 0), giving authored framings from dedicated camera actors like CameraDoor.
        /// Combines with <c>camera looks at</c> — position and aim are separate.
        /// </summary>
        private static void StartCameraAt(EventContext context, ActionSpec spec)
        {
            var target = ResolveThing(context, spec.Thing) as Actor;
            if (target == null)
            {
                WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D for the camera to snap to.");
                return;
            }
            Actor camera = FlaxWorld.FindCamera();
            if (camera == null)
            {
                WarnOnce("\u201Ccamera at\u201D needs a Camera actor in the scene.");
                return;
            }
            context.Runtime.Variables.SetGlobal(CameraRig.FreeVariable, ValueBox.OfNumber(0));
            // Capture the default top-down framing so "camera at" keeps consistent zoom
            // with "camera follows Player" instead of snapping to exact target position.
            // Snapping releases the follow but keeps a live aim (CameraState.SnapTo).
            float camHeight = (float)context.Runtime.Variables.GetGlobal("CameraHeight").AsNumber();
            float camDepth = (float)context.Runtime.Variables.GetGlobal("CameraDepth").AsNumber();
            context.Runtime.Camera.SnapTo(target, new CameraPoint(0.0, camHeight, camDepth));
            // Respect CameraPitch here too, so a snapped shot matches the follow framing.
            float camPitch = (float)CameraFraming.ClampPitch(
                context.Runtime.Variables.GetGlobal("CameraPitch").AsNumber());
            camera.Orientation = Quaternion.Euler(camPitch, 0.0f, 0.0f);
        }

        /// <summary>
        /// <c>camera switch &lt;thing&gt;</c>: replace the active camera — enable the named
        /// camera actor and disable every other camera in all scenes. Use authored Camera
        /// actors (e.g. CameraDoor, CameraChest, PlayerCamera) for per-shot framing.
        /// Releases any explicit follow/at/look so the switched camera is fully in control.
        /// </summary>
        private static void StartCameraSwitch(EventContext context, ActionSpec spec)
        {
            // Find the camera actor by name. Try sheet-bound resolution first, then fall
            // back to a plain Level.FindActor so cameras without EventSheets still work.
            var target = ResolveThing(context, spec.Thing) as FlaxEngine.Camera;
            if (target == null)
            {
                target = Level.FindActor(spec.Thing) as FlaxEngine.Camera;
            }
            if (target == null)
            {
                WarnOnce($"I couldn't find a Camera actor named \u201C{spec.Thing}\u201D.");
                return;
            }
            // Walk every actor in every scene, enabling only the chosen camera.
            foreach (var scene in Level.Scenes)
            {
                if (scene == null)
                    continue;
                DisableCamerasIn(scene, target);
            }
            // The switched camera is now in control — release all explicit camera targets.
            ExitFreeCamera(context);
            // The new camera starts from its own framing: no targets, no residual wobble.
            context.Runtime.Camera.Release();
        }

        /// <summary>Leaves free-pan mode: a follow/snap/aim/switch owns the camera again.</summary>
        private static void ExitFreeCamera(EventContext context)
        {
            context.Runtime.Variables.SetGlobal(CameraRig.FreeVariable, ValueBox.OfNumber(0));
        }

        /// <summary>
        /// <c>camera free</c> (Task 26 Part D): release every camera target and enter free-pan
        /// mode, starting the pan focus where the camera is centred right now so the view never
        /// jumps. This is what turns the RTS controls on — a scene that never frees its camera
        /// keeps the old follow/snap behaviour exactly.
        /// </summary>
        private static void FreeCamera(EventContext context)
        {
            EnterFreeCamera(context.Runtime);
        }

        /// <summary>
        /// Enters free-pan mode without a sheet: the minimap's click-to-pan uses the same path
        /// (Task 24), so both agree on targets, defaults and placement.
        /// </summary>
        internal static void EnterFreeCamera(EventRuntime runtime)
        {
            if (runtime == null)
                return;
            // Releasing every target also stops a running shake: the free camera is placed from
            // the pan focus, so it must not be seeded from a wobbling position.
            runtime.Camera.Release();
            EventVariables variables = runtime.Variables;
            double height = variables.GetGlobal("CameraHeight").AsNumber();
            double depth = variables.GetGlobal("CameraDepth").AsNumber();

            double focusX = variables.GetGlobal(CameraRig.PanXVariable).AsNumber();
            double focusZ = variables.GetGlobal(CameraRig.PanZVariable).AsNumber();
            Actor camera = FlaxWorld.FindCamera();
            if (camera != null)
            {
                focusX = camera.Position.X;
                focusZ = camera.Position.Z - depth;
                camera.Orientation = Quaternion.Euler(
                    (float)CameraFraming.ClampPitch(variables.GetGlobal("CameraPitch").AsNumber()), 0.0f, 0.0f);
            }

            variables.SetGlobal(CameraRig.PanXVariable, ValueBox.OfNumber(focusX));
            variables.SetGlobal(CameraRig.PanZVariable, ValueBox.OfNumber(focusZ));
            variables.SetGlobal(CameraRig.FreeVariable, ValueBox.OfNumber(1));
            // Defaults only fill what the sheet left alone, so authored feel always wins.
            if (!variables.HasGlobal(CameraRig.ZoomVariable))
                variables.SetGlobal(CameraRig.ZoomVariable, ValueBox.OfNumber(CameraRig.DefaultZoom));
            if (!variables.HasGlobal(CameraRig.EdgePanVariable))
                variables.SetGlobal(CameraRig.EdgePanVariable, ValueBox.OfNumber(1));
            if (!variables.HasGlobal(CameraRig.EdgeThicknessVariable))
                variables.SetGlobal(CameraRig.EdgeThicknessVariable, ValueBox.OfNumber(CameraRig.DefaultEdgeThickness));
            if (!variables.HasGlobal(CameraRig.PanSpeedVariable))
                variables.SetGlobal(CameraRig.PanSpeedVariable, ValueBox.OfNumber(CameraRig.DefaultPanSpeed));
            ApplyFreeCamera(runtime);
        }

        /// <summary>
        /// <c>zoom camera by &lt;n&gt;</c> / <c>camera zoom in</c> / <c>camera zoom out</c>
        /// (Task 26 Part A): positive moves closer, negative further out, clamped so the camera
        /// cannot sink into the floor or drift off to infinity.
        /// </summary>
        private static void ZoomCamera(EventContext context, ActionSpec spec)
        {
            EventVariables variables = context.Runtime.Variables;
            double zoom = CameraRig.ZoomFrom(variables);
            if (spec.HasNumber)
                zoom = CameraRig.ZoomBy(zoom, spec.Number);
            else if (spec.AmountNode != null)
                zoom = CameraRig.ZoomBy(zoom, context.Evaluate(spec.AmountNode).AsNumber());
            else if (string.Equals(spec.Dir, "out", StringComparison.OrdinalIgnoreCase))
                zoom = CameraRig.ZoomedOut(zoom);
            else
                zoom = CameraRig.ZoomedIn(zoom);
            variables.SetGlobal(CameraRig.ZoomVariable, ValueBox.OfNumber(zoom));
            ApplyFreeCamera(context.Runtime);
        }

        /// <summary>
        /// <c>pan camera left by 100</c> (Task 26 Parts B/C): nudge the free camera's focus, arming
        /// free-pan mode first if the sheet never called <c>camera free</c>. A bare
        /// <c>pan camera left</c> moves for a tenth of a second's worth, which is what a held-key
        /// event wants.
        /// </summary>
        private static void PanCamera(EventContext context, ActionSpec spec)
        {
            if (!CameraRig.TryDirection(spec.Dir, out double directionX, out double directionZ))
                return;
            EventVariables variables = context.Runtime.Variables;
            if (variables.GetGlobal(CameraRig.FreeVariable).AsNumber() <= 0)
                FreeCamera(context);

            double distance;
            if (spec.HasNumber)
                distance = spec.Number;
            else if (spec.AmountNode != null)
                distance = context.Evaluate(spec.AmountNode).AsNumber();
            else
                distance = CameraRig.DefaultPanSpeed / 10.0;

            double focusX = variables.GetGlobal(CameraRig.PanXVariable).AsNumber();
            double focusZ = variables.GetGlobal(CameraRig.PanZVariable).AsNumber();
            CameraRig.Step(focusX, focusZ, directionX, directionZ, distance, out double x, out double z);
            variables.SetGlobal(CameraRig.PanXVariable, ValueBox.OfNumber(x));
            variables.SetGlobal(CameraRig.PanZVariable, ValueBox.OfNumber(z));
            ApplyFreeCamera(context.Runtime);
        }

        /// <summary>
        /// Places the free camera at its pan focus with the zoomed height/depth offsets. Shared
        /// with the per-tick edge/key panning in <c>EventsManager</c>, which owns the mouse and
        /// keyboard. Does nothing unless <c>camera free</c> armed free-pan mode and no follow /
        /// snap / aim target owns the camera.
        /// </summary>
        internal static void ApplyFreeCamera(EventRuntime runtime)
        {
            if (runtime == null)
                return;
            CameraState cam = runtime.Camera;
            EventVariables variables = runtime.Variables;
            if (cam == null ||
                !cam.FreeOwns(variables.GetGlobal(CameraRig.FreeVariable).AsNumber() > 0))
                return;
            Actor camera = FlaxWorld.FindCamera();
            if (camera == null)
                return;
            // Free-pan mode is a camera rig like `camera follows` / `camera at`: it owns the
            // framing absolutely, so a running shake is layered on top here rather than being
            // wiped by this write (the pan step runs after the shake step each frame).
            camera.Position = FreeCameraPosition(variables) + ToVector3(cam.ShakeOffset);
        }

        /// <summary>True when free-pan mode is what places the camera this tick: `camera free` was
        /// armed and no follow / aim / snap target has taken the camera back.</summary>
        private static bool FreeCameraOwns(CameraState cam, EventVariables variables)
        {
            if (cam == null || variables == null)
                return false;
            return cam.FreeOwns(variables.GetGlobal(CameraRig.FreeVariable).AsNumber() > 0);
        }

        /// <summary>The engine-free camera point as a world position.</summary>
        private static Vector3 ToVector3(CameraPoint point)
            => new Vector3((float)point.X, (float)point.Y, (float)point.Z);

        /// <summary>A world position as the camera state's own point type.</summary>
        private static CameraPoint ToPoint(Vector3 value)
            => new CameraPoint(value.X, value.Y, value.Z);

        /// <summary>The framing free-pan mode wants: the pan focus with the zoomed height/depth
        /// offsets, with no shake offset mixed in.</summary>
        private static Vector3 FreeCameraPosition(EventVariables variables)
        {
            double zoom = CameraRig.ZoomFrom(variables);
            double height = CameraRig.HeightFor(variables.GetGlobal("CameraHeight").AsNumber(), zoom);
            double depth = CameraRig.DepthFor(variables.GetGlobal("CameraDepth").AsNumber(), zoom);
            double x = variables.GetGlobal(CameraRig.PanXVariable).AsNumber();
            double z = variables.GetGlobal(CameraRig.PanZVariable).AsNumber();
            return new Vector3((float)x, (float)height, (float)(z + depth));
        }

        /// <summary>
        /// Recursively walks the scene tree, enabling only <paramref name="keepEnabled"/>
        /// among all <see cref="FlaxEngine.Camera"/> actors and disabling the rest.</summary>
        private static void DisableCamerasIn(Actor node, FlaxEngine.Camera keepEnabled)
        {
            foreach (Actor child in node.Children)
            {
                if (child == null)
                    continue;
                var camera = child as FlaxEngine.Camera;
                if (camera != null)
                    camera.IsActive = ReferenceEquals(camera, keepEnabled);
                DisableCamerasIn(child, keepEnabled);
            }
        }

        /// <summary>
        /// Aim the camera at a world position without introducing roll (top-down friendly).
        /// Builds an orthonormal basis from the view direction and world up, then converts
        /// to a quaternion — this keeps the camera level (zero roll) while yawing towards
        /// the target, unlike <c>camera.LookAt</c> which can tilt the camera sideways.
        /// </summary>
        private static void LookAtNoRoll(Actor camera, Vector3 targetPosition)
        {
            Vector3 forward = targetPosition - camera.Position;
            forward.Y = 0;
            if (forward.LengthSquared <= 0.0001f)
                return;
            forward.Normalize();

            Vector3 worldUp = Vector3.Up;
            Vector3 right = Vector3.Cross(forward, worldUp);
            if (right.LengthSquared <= 0.0001f)
                return;
            right.Normalize();
            Vector3 up = Vector3.Cross(right, forward);

            // Rotation matrix columns: right, up, forward
            float m00 = right.X, m01 = up.X, m02 = forward.X;
            float m10 = right.Y, m11 = up.Y, m12 = forward.Y;
            float m20 = right.Z, m21 = up.Z, m22 = forward.Z;

            float trace = m00 + m11 + m22;
            float x, y, z, w;

            if (trace > 0.0f)
            {
                float s = (float)System.Math.Sqrt(trace + 1.0f) * 2.0f;
                w = 0.25f * s;
                x = (m21 - m12) / s;
                y = (m02 - m20) / s;
                z = (m10 - m01) / s;
            }
            else if ((m00 > m11) && (m00 > m22))
            {
                float s = (float)System.Math.Sqrt(1.0f + m00 - m11 - m22) * 2.0f;
                w = (m21 - m12) / s;
                x = 0.25f * s;
                y = (m01 + m10) / s;
                z = (m02 + m20) / s;
            }
            else if (m11 > m22)
            {
                float s = (float)System.Math.Sqrt(1.0f + m11 - m00 - m22) * 2.0f;
                w = (m02 - m20) / s;
                x = (m01 + m10) / s;
                y = 0.25f * s;
                z = (m12 + m21) / s;
            }
            else
            {
                float s = (float)System.Math.Sqrt(1.0f + m22 - m00 - m11) * 2.0f;
                w = (m10 - m01) / s;
                x = (m02 + m20) / s;
                y = (m12 + m21) / s;
                z = 0.25f * s;
            }

            camera.Orientation = new Quaternion(x, y, z, w);
        }

    }
}
