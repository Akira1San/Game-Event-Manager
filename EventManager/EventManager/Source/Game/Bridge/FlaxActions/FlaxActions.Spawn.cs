using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        private static void Spawn(EventContext context, ActionSpec spec)
        {
            // `spawn ... offset <n>` slides the clone along the spot's forward axis; a plain
            // spawn resolves to 0 and keeps the exact old placement.
            double offset = spec.AmountNode != null ? context.Evaluate(spec.AmountNode).AsNumber() : 0;
            // `spawn Bullet` fires whatever the sheet currently holds (Task 16 Part C): the
            // weapon data's bullet type replaces the generic template name, so a Shotgun's
            // clone is its pellet actor while an empty-handed sheet still clones "Bullet".
            string template = spec.Thing;
            WeaponStats weapon = null;
            bool isBullet = AssetNames.Key(template) == "bullet";
            if (isBullet)
            {
                weapon = WeaponData.ForActor(context);
                if (weapon != null && !string.IsNullOrEmpty(weapon.Bullet))
                    template = weapon.Bullet;
            }
            // Part C.5: `Multiplier` pellets per shot, fanned across `Spread` degrees.
            int pellets = weapon == null ? 1 : Math.Max(1, (int)Math.Round(weapon.Multiplier));
            double[] yaws = BulletMath.SpreadAngles(weapon == null ? 0 : weapon.Spread, pellets);
            string spawnedSound = null;
            for (int i = 0; i < pellets; i++)
            {
                Actor clone = SpawnClone(context, template, spec.To, offset);
                if (clone == null)
                    return; // one warning from SpawnClone is enough, even for a whole spread
                // Task 16 Part F: a shot remembers who fired it, so a player's death can be
                // credited back to the other player (`when player 1 kills player 2`).
                if (isBullet && context.Runtime != null)
                    context.Runtime.Variables.SetLocal(clone, "shooter",
                        ValueBox.OfText(context.Runtime.NameOfActor(context.Me)));
                if (isBullet && weapon != null)
                {
                    ApplyWeaponToBullet(context, clone, weapon, pellets > 1);
                    if (Math.Abs(yaws[i]) > 0.0001)
                        clone.Orientation = Quaternion.Multiply(clone.Orientation,
                            Quaternion.Euler(0, (float)yaws[i], 0));
                }
                // `spawn Ring at me rarity "Rare" level 12` (Task 9 E7): roll the affixes onto
                // the clone before its sheet attaches, so `when me appears` already sees them.
                if (spec.HasRarity)
                    ApplyItemRoll(context, spec, clone);
                EventsManager.Instance?.AttachSpawnedActor(clone);
                // A shot or a blast is heard the moment it appears (Task 16 Part B): enemies react
                // to gunfire without the shooter's sheet having to remember a `play sound` line.
                // The weapon's own sound wins when it has one, so a shotgun doesn't sound like a
                // pistol; one sound per shot, not one per pellet.
                spawnedSound ??= weapon != null && !string.IsNullOrEmpty(weapon.Sound)
                    ? weapon.Sound
                    : SpawnSoundName(template);
                if (spawnedSound != null)
                    EmitSound(spawnedSound, clone.Position, context.Me as Actor ?? clone);
            }
        }

        /// <summary>
        /// <c>spawn item from "&lt;table&gt;" at &lt;spot&gt;</c> / <c>roll "&lt;rarity&gt;" from
        /// "&lt;table&gt;"</c> (Task 9 F6): a weighted row decides the base and the rarity, the
        /// dropper's own <c>my Level</c> decides the item level, and <see cref="ItemGenerator.Roll"/>
        /// does the roll — the same generator `spawn Ring … rarity "Rare" level 12` uses.
        /// </summary>
        private static void SpawnLootItem(EventContext context, ActionSpec spec, string spot, string rarity)
        {
            EventVariables variables = context.Runtime != null ? context.Runtime.Variables : null;
            double level = Loot.LevelFor(variables, context.Me);
            LootOutcome outcome = Loot.TryRoll(variables, spec.Thing, rarity, level,
                out LootEntry entry, out ItemRoll roll);
            if (outcome != LootOutcome.Rolled)
            {
                WarnOnce(Loot.Message(outcome, variables, spec.Thing, rarity, entry?.Base ?? ""));
                return;
            }
            Actor clone = SpawnClone(context, roll.Base, string.IsNullOrEmpty(spot) ? "me" : spot, 0);
            if (clone == null)
                return;
            ApplyRollToClone(context, clone, roll);
            EventsManager.Instance?.AttachSpawnedActor(clone);
        }

        /// <summary>Drops the per-actor bookkeeping a destroyed actor leaves behind.</summary>
        private static void ForgetSubject(EventContext context, Actor actor)
        {
            for (int i = Moves.Count - 1; i >= 0; i--)
                if (Moves[i].Subject == actor || Moves[i].Target == actor)
                    Moves.RemoveAt(i);
            for (int i = Pushes.Count - 1; i >= 0; i--)
                if (Pushes[i].Target == actor)
                    Pushes.RemoveAt(i);
            ClearActor(actor);
            // A destroyed actor takes its spell cooldowns and item roll with it, so a clone born
            // under the same name never inherits a stale timer or someone else's affixes.

            // Passing the variables lets a destroyed *worn* item hand back the stats it added;
            // otherwise a destroyed ring would leave a permanent bonus on its wearer.
            context.Runtime.Affixes.Forget(context.Runtime.Variables, actor);
            context.Runtime.Affixes.ForgetWearer(actor);
            context.Runtime.Selection.Forget(actor);
            context.Runtime.Targeting.Forget(actor);
            context.Runtime.LiftOff.Forget(actor);
            // A destroyed actor also ends its buffs, so nothing keeps ticking a dead object or
            // rewriting stats on it — and a clone born under the same name starts clean.
            context.Runtime.Buffs.Clear(context.Runtime.Variables, actor);
            // Shared ability timers die with the actor too (Task 27 Part E), so a respawn or a
            // clone never inherits an ability that is still supposed to be cooling down.
            context.Runtime.Cooldowns.Clear(actor);
            ClearFogVisibility(actor);
        }

        /// <summary>The noise a spawned thing makes as it appears, or null for a quiet one.</summary>
        private static string SpawnSoundName(string templateName)
        {
            switch (AssetNames.Key(templateName))
            {
                case "bullet":
                    return "gunshot";
                case "explosion":
                    return "explosion";
                default:
                    return null;
            }
        }

        /// <summary>Clones the template actor named <paramref name="templateName"/> and places
        /// it at <paramref name="at"/>. Returns null (after warning once) when the template is
        /// missing. Callers attach the clone's event sheet when they want it.</summary>
        private static Actor SpawnClone(EventContext context, string templateName, string at, double offset = 0)
        {
            Actor template = Level.FindActor(templateName);
            if (template == null)
            {
                WarnOnce($"To spawn \"{templateName}\" first place an actor with that name in the scene (hidden if you like — it stages the clones).");
                return null;
            }
            Actor spawnAt = ResolveThing(context, at) as Actor;
            var clone = template.Clone();
            clone.IsActive = true;
            if (spawnAt != null)
            {
                clone.Position = spawnAt.Position;
                clone.Orientation = spawnAt.Orientation;
                if (offset != 0)
                {
                    // Flatten to the ground plane so a bullet never spawns above or below the
                    // shooter, however the spot is pitched.
                    Vector3 forward = Vector3.Transform(Vector3.Forward, spawnAt.Orientation);
                    PhysicsMovement.SpawnOffset(forward.X, forward.Z, offset, out double offsetX, out double offsetZ);
                    clone.Position += new Vector3((float)offsetX, 0f, (float)offsetZ);
                }
            }
            Level.SpawnActor(clone);
            // `my spawnedFrom` names the template, and the sheet fallback can use it when a
            // cloned actor's own name has no matching .events file. The kind lets a save clone
            // this actor again instead of treating it as authored into the scene (Task 30 D).
            context.Runtime.MarkSpawnedRoot(clone, templateName, SaveSpawned.KindClone);
            ApplyRally(context, spawnAt, clone);
            return clone;
        }

    }
}
