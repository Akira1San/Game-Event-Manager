using System;
using System.Collections.Generic;

namespace Game
{
    /// <summary>One straight leg of a wander: a heading, its speed and the seconds left on it.</summary>
    public class WanderLeg
    {
        public double AngleDegrees;
        public double Speed = Wanderer.DefaultSpeed;
        /// <summary>Seconds left on this leg; the leg ends when it reaches 0.</summary>
        public double SecondsRemaining;
    }

    /// <summary>
    /// Random-angle wander and still mode (Task 16 Part A).
    ///
    /// <c>wander speed &lt;n&gt;</c> picks a random heading (0-359°) and walks it straight for
    /// a third of a second to a second, then picks another — so a wandering actor never looks
    /// like it is following a path. <c>still</c> parks the actor: the bridge stops any move and
    /// turns it toward its target (nearest Player by default). Both modes are per actor and are
    /// cleared by a real move, so a sheet can switch between them freely.
    ///
    /// Legs are timed in **seconds**, not ticks: a tick is one frame here, so tick-counted legs
    /// lasted a few centimetres at an editor frame rate and read as an actor standing still
    /// (the guard complaint — a guard shuffled 20-45 cm and never crossed its post). A
    /// <c>duration &lt;seconds&gt;</c> qualifier therefore means the same distance at any frame
    /// rate.
    ///
    /// The leg bookkeeping lives here, free of engine types, so the timing is unit-testable;
    /// <see cref="FlaxActions"/> only turns the angle into world movement each tick.
    /// </summary>
    public class Wanderer
    {
        public const double DefaultSpeed = 5;
        /// <summary>Shortest random leg (the old 20-tick leg at 60 fps).</summary>
        public const double MinLegSeconds = 20.0 / 60.0;
        /// <summary>Longest random leg (the old 60-tick leg at 60 fps).</summary>
        public const double MaxLegSeconds = 60.0 / 60.0;

        private readonly Dictionary<object, WanderLeg> legs = new Dictionary<object, WanderLeg>();
        private readonly HashSet<object> still = new HashSet<object>();

        public bool IsWandering(object actor)
        {
            return actor != null && legs.ContainsKey(actor);
        }

        public bool IsStill(object actor)
        {
            return actor != null && still.Contains(actor);
        }

        public bool TryGetLeg(object actor, out WanderLeg leg)
        {
            leg = null;
            return actor != null && legs.TryGetValue(actor, out leg);
        }

        /// <summary>
        /// <c>wander</c>: start (or restart) a leg. A <paramref name="durationSeconds"/> of 0
        /// keeps the random third-of-a-second-to-a-second length; a speed of 0 keeps the
        /// default 5.
        /// </summary>
        public WanderLeg Start(object actor, double speed, double durationSeconds)
        {
            if (actor == null)
                return null;
            still.Remove(actor);
            var leg = new WanderLeg
            {
                AngleDegrees = RandomAngle(),
                Speed = speed > 0 ? speed : DefaultSpeed,
                SecondsRemaining = LegSeconds(durationSeconds),
            };
            legs[actor] = leg;
            return leg;
        }

        /// <summary><c>still</c>: stop wandering and stand fast — the caller stops the move and
        /// faces the target.</summary>
        public void SetStill(object actor)
        {
            if (actor == null)
                return;
            legs.Remove(actor);
            still.Add(actor);
        }

        /// <summary>Any real move clears both modes.</summary>
        public void Clear(object actor)
        {
            if (actor == null)
                return;
            legs.Remove(actor);
            still.Remove(actor);
        }

        /// <summary>
        /// Advances one tick. Returns true when this tick began a new leg, so the caller reads
        /// the fresh angle. An actor that is not wandering is left alone.
        /// </summary>
        public bool Advance(object actor, double deltaTime)
        {
            if (actor == null || !legs.TryGetValue(actor, out WanderLeg leg))
                return false;
            // Time actually passed, so a hitched or fast frame moves the leg along by the same
            // clock the walk itself uses instead of silently stretching or shrinking it.
            leg.SecondsRemaining -= deltaTime > 0 ? deltaTime : 0;
            if (leg.SecondsRemaining > 0)
                return false;
            leg.AngleDegrees = RandomAngle();
            leg.SecondsRemaining = LegSeconds(0);
            return true;
        }

        /// <summary>Every actor currently wandering (the bridge walks them each tick).</summary>
        public List<object> ActiveActors()
        {
            return new List<object>(legs.Keys);
        }

        /// <summary>A whole-degree heading, 0-359 (0 = forward).</summary>
        public static double RandomAngle()
        {
            int degrees = (int)(Rng.NextDouble() * 360);
            return degrees >= 360 ? 359 : degrees;
        }

        /// <summary>Seconds for one leg: the authored duration, or a random short stretch.</summary>
        public static double LegSeconds(double durationSeconds)
        {
            if (durationSeconds <= 0)
                return MinLegSeconds + Rng.NextDouble() * (MaxLegSeconds - MinLegSeconds);
            return durationSeconds;
        }
    }
}
