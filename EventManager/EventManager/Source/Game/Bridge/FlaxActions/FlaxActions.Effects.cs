using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary><c>play particle "&lt;name&gt;"</c>: plays the actor's <see cref="ParticleEffect"/>
        /// (or one on a child), resolved like sounds by asset key so "explosion" finds effects/explosion.flax.</summary>
        private static void PlayParticle(EventContext context, ActionSpec spec)
        {
            if (string.IsNullOrEmpty(spec.Thing))
            {
                WarnOnce("\u201Cplay particle\u201D needs a name in quotes, like \u201Cplay particle \"smoke\"\u201D.");
                return;
            }
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cplay particle\u201D needs to run on an actor's sheet — the global Game sheet has no body to attach particles to.");
                return;
            }
            var effect = FindParticleEffect(me);
            if (effect == null)
            {
                WarnOnce($"I couldn't find a ParticleEffect on \u201C{me.Name}\u201D to play \u201C{spec.Thing}\u201D.");
                return;
            }
            // A template actor staged before its asset is dragged in would otherwise be played
            // with no particle system at all: warn once with the fix instead of failing silently
            // every shot (Task 16 Part E adds three such templates to the TK4 scene).
            ParticleSystem system = effect.ParticleSystem;
            if (system == null)
            {
                WarnOnce($"\u201C{me.Name}\u201D has a ParticleEffect with no particle system asset, so \u201C{spec.Thing}\u201D has nothing to play — drag a .flax particle asset onto that ParticleEffect in the scene.");
                return;
            }
            effect.IsActive = true;
            effect.Play();
            string key = AssetNames.Key(spec.Thing);
            bool oneShot = !effect.IsLooping;
            ParticleStates[me] = new ParticleState
            {
                Effect = effect,
                Key = key,
                Name = spec.Thing.Trim(),
                OneShot = oneShot,
                WasPlaying = effect.ParticlesCount > 0,
            };
        }

        /// <summary><c>stop particle "&lt;name&gt;"</c>: stops the actor's matching particle effect.</summary>
        private static void StopParticle(EventContext context, ActionSpec spec)
        {
            if (string.IsNullOrEmpty(spec.Thing))
            {
                WarnOnce("\u201Cstop particle\u201D needs a name in quotes, like \u201Cstop particle \"smoke\"\u201D.");
                return;
            }
            var me = context.Me as Actor;
            if (me == null || !ParticleStates.TryGetValue(me, out var state) || state.Effect == null)
                return;
            if (!string.Equals(state.Key, AssetNames.Key(spec.Thing), StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(state.Name, spec.Thing, StringComparison.OrdinalIgnoreCase))
                return;
            state.Effect.Stop();
            ParticleStates.Remove(me);
        }

        /// <summary>The Light on this actor, or on one of its children (the recommended setup: the
        /// light sits under the actor the EventSheet is on).</summary>
        private static Light FindLight(Actor actor)
        {
            if (actor == null)
                return null;
            return actor as Light ?? actor.FindActor<Light>();
        }

        /// <summary><c>set light intensity to &lt;n&gt;</c>: sets <see cref="Light.Brightness"/>.</summary>
        private static void SetLightIntensity(EventContext context, ActionSpec spec)
        {
            if (!spec.HasNumber)
            {
                WarnOnce("\u201Cset light intensity to\u201D needs a number, like \u201Cset light intensity to 2\u201D.");
                return;
            }
            var me = context.Me as Actor;
            var light = FindLight(me);
            if (light == null)
            {
                WarnOnce($"I couldn't find a Light on \u201C{me?.Name}\u201D to set intensity on.");
                return;
            }
            light.Brightness = (float)spec.Number;
        }

        /// <summary><c>set light color to "r g b [a]"</c>: sets <see cref="Light.Color"/> (0-1 floats).</summary>
        private static void SetLightColor(EventContext context, ActionSpec spec)
        {
            if (string.IsNullOrEmpty(spec.Thing))
            {
                WarnOnce("\u201Cset light color to\u201D needs a color in quotes, like \u201Cset light color to \"1 0 0\"\u201D.");
                return;
            }
            var me = context.Me as Actor;
            var light = FindLight(me);
            if (light == null)
            {
                WarnOnce($"I couldn't find a Light on \u201C{me?.Name}\u201D to set color on.");
                return;
            }
            if (!TryParseColor(spec.Thing, out var color))
            {
                WarnOnce($"I couldn't parse \u201C{spec.Thing}\u201D as a light color — use \u201C\"r g b\"\u201D or \u201C\"r g b a\"\u201D with 0-1 floats.");
                return;
            }
            light.Color = color;
        }

        /// <summary><c>set light range to &lt;n&gt;</c>: sets <see cref="Light.ViewDistance"/>.</summary>
        private static void SetLightRange(EventContext context, ActionSpec spec)
        {
            if (!spec.HasNumber)
            {
                WarnOnce("\u201Cset light range to\u201D needs a number, like \u201Cset light range to 10\u201D.");
                return;
            }
            var me = context.Me as Actor;
            var light = FindLight(me);
            if (light == null)
            {
                WarnOnce($"I couldn't find a Light on \u201C{me?.Name}\u201D to set range on.");
                return;
            }
            light.ViewDistance = (float)spec.Number;
        }

        /// <summary><c>enable light</c> / <c>disable light</c>: sets <see cref="Actor.IsActive"/> on the light.</summary>
        private static void SetLightEnabled(EventContext context, ActionSpec spec, bool enabled)
        {
            var me = context.Me as Actor;
            var light = FindLight(me);
            if (light == null)
            {
                WarnOnce($"I couldn't find a Light on \u201C{me?.Name}\u201D to {(enabled ? "enable" : "disable")}.");
                return;
            }
            light.IsActive = enabled;
        }

        /// <summary><c>toggle light</c>: flips <see cref="Actor.IsActive"/> on the light.</summary>
        private static void ToggleLight(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            var light = FindLight(me);
            if (light == null)
            {
                WarnOnce($"I couldn't find a Light on \u201C{me?.Name}\u201D to toggle.");
                return;
            }
            light.IsActive = !light.IsActive;
        }

        private static bool TryParseColor(string text, out Color color)
        {
            color = Color.White;
            var parts = text.Split(' ');
            if (parts.Length != 3 && parts.Length != 4)
                return false;
            float[] vals = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!float.TryParse(parts[i], System.Globalization.NumberStyles.Any,
                                    System.Globalization.CultureInfo.InvariantCulture, out vals[i]) ||
                    vals[i] < 0 || vals[i] > 1)
                    return false;
            if (parts.Length == 3)
                color = new Color(vals[0], vals[1], vals[2]);
            else
                color = new Color(vals[0], vals[1], vals[2], vals[3]);
            return true;
        }

        /// <summary>The ParticleEffect on this actor, or on one of its children (the recommended
        /// setup: the effect sits under the actor the EventSheet is on).</summary>
        private static ParticleEffect FindParticleEffect(Actor actor)
        {
            if (actor == null)
                return null;
            return actor as ParticleEffect ?? actor.FindActor<ParticleEffect>();
        }

    }
}
