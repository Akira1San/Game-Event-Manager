using System;
using FlaxEngine;

namespace Game
{
    /// <summary>
    /// A wall camera with a cone (Task_FPS Phase 5 Part C). Put this script on the camera actor and
    /// point its local <b>+Z</b> where the lens looks; nothing else is needed. While a player is
    /// inside the cone, in range and not behind a wall, the global
    /// <c>CameraDetection</c> climbs 0→100 in <see cref="FillSeconds"/>; out of it the meter falls.
    /// A sheet owns what the number means — <c>when CameraDetection becomes 100</c> is where the
    /// alarm is raised, so a camera that keeps looking all day raises it once per fill and not once
    /// per tick.
    ///
    /// The numbers live in <see cref="SecurityCone"/>, which is pure and unit tested. This class
    /// only shares out a transform and the raycast: it never reads the player's sheet, never picks a
    /// key and never names a scene actor. That is why a camera is a component and not a word — a
    /// cone is geometry, and `sees` (distance + raycast) cannot express an angle.
    ///
    /// <see cref="SecurityCone.LiveVariable"/> is the kill switch: a sheet sets `CamerasLive` to 0
    /// and every camera stops seeing, then drains what it had. An unset flag counts as live, so a
    /// scene with no switch at all still has working cameras.
    /// </summary>
    public class SecurityCamera : Script
    {
        [Tooltip("The cone's full width in degrees across the camera's face — 70 sees about a room's corner, 30 sees down a corridor.")]
        public float FieldOfView = (float)SecurityCone.DefaultFieldOfView;

        [Tooltip("How far the lens reaches, in world units (the project authors scenes in centimetres).")]
        public float Range = (float)SecurityCone.DefaultRange;

        [Tooltip("Seconds a body must stay in the cone to fill the meter from empty to full.")]
        public float FillSeconds = (float)SecurityCone.DefaultFillSeconds;

        [Tooltip("Seconds out of the cone for a full meter to empty, so ducking behind a crate buys time.")]
        public float DrainSeconds = (float)SecurityCone.DefaultDrainSeconds;

        [Tooltip("Height above the body's feet that the camera watches — roughly the chest of a standing player.")]
        public float TargetHeight = 90f;

        [Tooltip("Ticked: a wall blocks the sighting and the meter stops filling. Untick for a camera that sees through geometry (a debug chase cam, a trigger floor).")]
        public bool RequireLineOfSight = true;

        [Tooltip("Leave empty to write the shared `CameraDetection` global; name one to give this camera its own meter.")]
        public string DetectionVariable = "";

        /// <summary>
        /// One tick: ask the cone and the walls about the nearest player, hand both answers to the
        /// meter, and write the result back. The write is skipped while the number has not moved, so
        /// a camera that watches nothing does not churn the variable table (and does not wake every
        /// `when CameraDetection changes` block) sixty times a second.
        /// </summary>
        public override void OnUpdate()
        {
            Actor lens = Actor;
            EventRuntime runtime = EventsManager.Instance?.Runtime;
            if (lens == null || lens.Scene == null || !lens.IsActive || runtime == null)
                return;

            string meterName = string.IsNullOrEmpty(DetectionVariable)
                ? SecurityCone.DetectionVariable
                : DetectionVariable;
            double current = runtime.Variables.GetGlobal(meterName).AsNumber();
            bool seen = false;

            // An unset kill switch means live: a scene that never authors one keeps its cameras, and
            // a scene that does sets the flag to 0 to cut them.
            ValueBox liveFlag = runtime.Variables.GetGlobal(SecurityCone.LiveVariable);
            bool live = liveFlag.IsNone() || liveFlag.AsNumber() != 0;

            if (live && runtime.NearestPlayer(lens) is Actor body && body.Scene != null && body.IsActive)
            {
                Vector3 forward = Vector3.Transform(Vector3.Forward, lens.Orientation);
                Vector3 offset = body.Position + new Vector3(0f, TargetHeight, 0f) - lens.Position;
                bool inCone = SecurityCone.InCone(offset.X, offset.Y, offset.Z,
                    forward.X, forward.Y, forward.Z, FieldOfView, Range);
                bool clear = !RequireLineOfSight || runtime.World == null ||
                             runtime.World.HasLineOfSight(lens, body);
                seen = SecurityCone.Seen(inCone, clear);
            }

            double next = SecurityCone.Meter(current, seen, Time.DeltaTime, FillSeconds, DrainSeconds);
            if (Math.Abs(next - current) > 1e-6)
                runtime.Variables.SetGlobal(meterName, ValueBox.OfNumber(next));
        }
    }
}
