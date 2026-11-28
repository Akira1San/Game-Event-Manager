using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        private static double ResolveNumber(EventContext context, ActionSpec spec)
        {
            if (spec.AmountNode != null)
                return context.Evaluate(spec.AmountNode).AsNumber();
            return spec.Number;
        }

        /// <summary>
        /// <c>cast "&lt;spell&gt;"</c> / <c>cast "&lt;spell&gt;" at &lt;thing&gt;</c> (Task 9 E3): the one
        /// action word of the spell system. The rule lives in <see cref="SpellCasting.Decide"/>
        /// (Task 37 F8) — this only executes its verdict: warn on an unknown spell, tell the
        /// caster's own sheet about a refusal with `when cast fails "&lt;spell&gt;"` (Task 37 F7),
        /// and on a cast play the spell's sound and then either clone the spell's bullet with its
        /// stats stamped on it, or — for a spell with no bullet — send the message
        /// <c>"cast &lt;Spell&gt;"</c> so events decide what happens (a heal, a buff, a teleport).
        /// </summary>
        private static void CastSpell(EventContext context, ActionSpec spec)
        {
            string named = string.IsNullOrEmpty(spec.Spell) ? spec.Thing : spec.Spell;
            var me = context.Me as Actor;
            if (me == null)
                return;
            EventVariables variables = context.Runtime != null ? context.Runtime.Variables : null;
            CastDecision decision = SpellCasting.Decide(
                variables, context.Runtime?.Cooldowns, me, named);
            if (decision.Outcome == CastOutcome.UnknownSpell)
            {
                string known = SpellData.KnownNames(variables);
                WarnOnce(string.IsNullOrEmpty(known)
                    ? $"I don't know the spell \u201C{named}\u201D — no SpellData.events defines any spells yet."
                    : $"I don't know the spell \u201C{named}\u201D. This project has: {known}.");
                return;
            }
            if (!decision.Cast)
            {
                // A refusal is normal play, so nothing is printed — the caster's own sheet can still
                // flash the slot through `when cast fails "<spell>"` (Task 37 F7).
                CastFeedback.RaiseFailed(context.Runtime, me, decision.Spell.Name);
                return;
            }

            SpellStats spell = decision.Spell;
            if (!string.IsNullOrEmpty(spell.Sound))
                EmitSound(spell.Sound, me.Position, me);

            object target = string.IsNullOrEmpty(spec.To) ? null : ResolveThing(context, spec.To);
            if (string.IsNullOrEmpty(spell.Bullet))
            {
                // No projectile: the spell IS the message. `when message "cast Heal" arrives`
                // runs on the target (or on the caster for a self spell).
                context.Runtime?.RaisePush(target ?? me, new PushSignal
                {
                    Kind = TriggerKind.Message,
                    Name = "cast " + spell.Name,
                    Other = me,
                });
                return;
            }

            string spot = string.IsNullOrEmpty(spec.To) ? "me" : spec.To;
            Actor clone = SpawnClone(context, spell.Bullet, spot, 0);
            if (clone == null)
                return;
            if (target is Actor targetActor)
                clone.LookAt(targetActor.Position);
            if (variables != null)
            {
                variables.SetLocal(clone, "BulletSpeed", ValueBox.OfNumber(spell.Speed));
                variables.SetLocal(clone, "Life", ValueBox.OfNumber(spell.Life));
                variables.SetLocal(clone, "TimeLeft", ValueBox.OfNumber(spell.Life));
                // lowercase `damage` is what `other's damage` reads on the victim's sheet.
                variables.SetLocal(clone, "damage", ValueBox.OfNumber(spell.Damage));
                variables.SetLocal(clone, "blast", ValueBox.OfNumber(spell.Blast));
                variables.SetLocal(clone, "Element", ValueBox.OfText(spell.Element));
                variables.SetLocal(clone, "Spell", ValueBox.OfText(spell.Name));
                variables.SetLocal(clone, "shooter",
                    ValueBox.OfText(context.Runtime != null ? context.Runtime.NameOfActor(me) : ""));
            }
            EventsManager.Instance?.AttachSpawnedActor(clone);
        }

        /// <summary>
        /// <c>spend skill point on "Fire Mastery"</c> (Task 54 Parts B and C): buy one level of a
        /// skill tree node, gated on the actor's unspent points, the node's cost, level cap and
        /// prerequisite. A successful spend deducts one point, increments the level, applies and
        /// records the node's stat/buff/spell effect, then raises `when skill learned "&lt;skill&gt;"`
        /// once on the actor's sheet.
        /// </summary>
        private static void SpendSkillPoint(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cspend skill point\u201D needs to run on an actor's sheet — the global Game sheet has no point pool.");
                return;
            }
            EventVariables variables = context.Runtime != null ? context.Runtime.Variables : null;
            SkillSpendResult outcome = SkillTree.Learn(
                variables, context.Runtime?.Buffs, context.Runtime?.Skills, me, spec.Thing,
                out SkillEffect effect);
            if (outcome == SkillSpendResult.UnknownSkill)
            {
                string known = SkillData.KnownNames(variables);
                WarnOnce(string.IsNullOrEmpty(known)
                    ? $"I don't know the skill \u201C{spec.Thing}\u201D — no SkillTree.events defines any skills yet."
                    : $"I don't know the skill \u201C{spec.Thing}\u201D. This project has: {known}.");
                return;
            }
            // A refusal (no points, at cap, missing prerequisite) is normal play — say nothing,
            // the sheet can gate with `my skill points` / `my "<skill>" level` before spending.
            if (outcome != SkillSpendResult.Success)
                return;
            // The node's passive buff is a normal buff, so its start edge reaches the sheet
            // exactly like `add buff "<name>"` would (Task 54 Part C).
            if (effect != null && effect.BuffStarted && !string.IsNullOrEmpty(effect.Buff))
            {
                context.Runtime?.RaisePush(me, new PushSignal
                {
                    Kind = TriggerKind.BuffStarts,
                    Name = effect.Buff,
                    Other = me,
                });
            }
            string skill = SkillData.CanonicalFor(variables, spec.Thing);
            context.Runtime?.RaisePush(me, new PushSignal
            {
                Kind = TriggerKind.SkillLearned,
                Name = string.IsNullOrEmpty(skill) ? spec.Thing : skill,
            });
        }

        /// <summary>
        /// <c>reset skills</c> (Task 54 Part D): refund every point the actor spent on the tree,
        /// clear its levels and take back exactly the stat adds and buffs those levels recorded,
        /// then raise `when skills reset` once on the actor's sheet.
        /// </summary>
        private static void ResetSkills(EventContext context)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Creset skills\u201D needs to run on an actor's sheet — the global Game sheet has no skill tree.");
                return;
            }
            EventVariables variables = context.Runtime != null ? context.Runtime.Variables : null;
            SkillTree.Reset(variables, context.Runtime?.Buffs, context.Runtime?.Skills, me);
            // One edge per reset, even when there was nothing to give back: a HUD repaints on
            // the action the player took, not only when the tree happened to be non-empty.
            context.Runtime?.RaisePush(me, new PushSignal { Kind = TriggerKind.SkillsReset });
        }

        /// <summary>
        /// Rolls a spawned actor's item stats (Task 9 E7): base stats plus the rarity's affixes,
        /// written as the item's own `my` variables (so `my FireResist` reads on the item) and
        /// recorded in <see cref="ItemAffixes"/> so `equip` applies exactly these numbers and
        /// `drop`/unequip takes them back.
        /// </summary>
        private static void ApplyItemRoll(EventContext context, ActionSpec spec, Actor clone)
        {
            EventVariables variables = context.Runtime != null ? context.Runtime.Variables : null;
            if (variables == null)
                return;
            double level = 1;
            if (spec.HasItemLevel)
                level = spec.ItemLevel;
            else if (variables.HasGlobal("ItemLevel"))
                level = variables.GetGlobal("ItemLevel").AsNumber();
            ItemRoll roll = ItemGenerator.Roll(variables, spec.Thing, spec.Rarity, level);
            if (roll == null)
            {
                bool knownBase = ItemData.TryGet(variables, spec.Thing, out _);
                WarnOnce(knownBase
                    ? $"I don't know the rarity \u201C{spec.Rarity}\u201D. Try one of: {string.Join(", ", AffixData.RarityNames(variables))}."
                    : $"I don't know the item \u201C{spec.Thing}\u201D. Add its base to ItemData.events — it has: {ItemData.KnownNames()}.");
                return;
            }
            ApplyRollToClone(context, clone, roll);
        }

        /// <summary>
        /// Writes a resolved item roll onto its item actor (Task 9 E7/F6): each stat as the
        /// item's own <c>my</c> variable, plus <c>my Rarity</c>, <c>my ItemName</c> and
        /// <c>my ItemLevel</c>, and records it so <c>equip</c> applies exactly these numbers and
        /// <c>unequip</c>/<c>drop</c> takes them back.
        /// </summary>
        private static void ApplyRollToClone(EventContext context, Actor clone, ItemRoll roll)
        {
            EventVariables variables = context.Runtime != null ? context.Runtime.Variables : null;
            if (variables == null || roll == null)
                return;
            foreach (ItemStat stat in roll.Stats)
                variables.SetLocal(clone, stat.Stat, ValueBox.OfNumber(stat.Value));
            variables.SetLocal(clone, "Rarity", ValueBox.OfText(roll.Rarity));
            variables.SetLocal(clone, "ItemName", ValueBox.OfText(roll.DisplayName));
            variables.SetLocal(clone, "ItemLevel", ValueBox.OfNumber(roll.ItemLevel));
            context.Runtime.Affixes.Stamp(clone, roll);
        }

        /// <summary>
        /// Copies the held weapon's projectile data onto a freshly spawned bullet, so the bullet's
        /// own sheet can act on it without looking the weapon up again: `my BulletSpeed`, `my Life`,
        /// `my damage`, `my knockback`, `my blast` and the `my Bounce` / `my Explosive` /
        /// `my Pierce` flags (Task 16 Part C.5).
        /// </summary>
        private static void ApplyWeaponToBullet(EventContext context, Actor clone, WeaponStats weapon, bool fromSpread)
        {
            EventVariables variables = context.Runtime != null ? context.Runtime.Variables : null;
            if (variables == null)
                return;
            variables.SetLocal(clone, "BulletSpeed", ValueBox.OfNumber(weapon.Speed));
            variables.SetLocal(clone, "Life", ValueBox.OfNumber(weapon.Life));
            variables.SetLocal(clone, "TimeLeft", ValueBox.OfNumber(weapon.Life));
            // lowercase `damage` is what `other's damage` reads on the victim's sheet.
            variables.SetLocal(clone, "damage", ValueBox.OfNumber(weapon.Damage));
            variables.SetLocal(clone, "knockback", ValueBox.OfNumber(weapon.Knockback));
            variables.SetLocal(clone, "blast", ValueBox.OfNumber(weapon.Blast));
            variables.SetLocal(clone, "Bounce", ValueBox.OfBoolean(weapon.Bounce));
            variables.SetLocal(clone, "Explosive", ValueBox.OfBoolean(weapon.Explosive));
            variables.SetLocal(clone, "Pierce", ValueBox.OfBoolean(weapon.Pierce));
            // Marked so an explosion can skip its own siblings in the spread.
            variables.SetLocal(clone, "fromSpread", ValueBox.OfBoolean(fromSpread));
        }

        /// <summary>
        /// <c>bounce</c> — a projectile reflects off what it just hit and keeps flying (Task 16
        /// Part C.5). The wall's normal comes from a short ray along the travel direction; the
        /// mirrored heading replaces the actor's yaw, and the clone steps just clear of the
        /// surface so the next tick is not still touching it.
        /// </summary>
        private static void BounceProjectile(EventContext context)
        {
            var me = context.Me as Actor;
            if (me == null)
                return;
            Vector3 forward = Vector3.Transform(Vector3.Forward, me.Orientation);
            double normalX = -forward.X;
            double normalZ = -forward.Z;
            if (Physics.RayCast(me.Position, forward, out RayCastHit hit, 120f, ~0u, false))
            {
                normalX = hit.Normal.X;
                normalZ = hit.Normal.Z;
            }
            BulletMath.Reflect(forward.X, forward.Z, normalX, normalZ, out double outX, out double outZ);
            double yaw = Math.Atan2(outX, outZ) * 180.0 / Math.PI;
            me.Orientation = Quaternion.Euler(0, (float)yaw, 0);
            me.Position += new Vector3((float)(outX * 8), 0f, (float)(outZ * 8));
        }

        /// <summary>
        /// <c>explode</c> / <c>explode radius &lt;n&gt;</c> — a blast where the projectile stopped
        /// (Task 16 Part C.5): the scene's Explosion actor plays the particle, every other actor
        /// inside the radius takes a <c>"damage"</c> message whose sender carries the weapon's
        /// <c>damage</c> (so `other's damage` on the victim reads the real number), and the
        /// projectile removes itself. The radius is the qualifier, else the bullet's `my blast`,
        /// else 150 cm.
        /// </summary>
        private static void ExplodeProjectile(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
                return;
            double blast = spec.AmountNode != null ? ResolveNumber(context, spec) : context.ReadMy("blast").AsNumber();
            if (blast <= 0)
                blast = 150;
            // The blast is a world event: the Explosion template shows it and the sound bus
            // carries it, so enemies with `when me hears "explosion"` react too.
            Actor burst = SpawnClone(context, "Explosion", "me", 0);
            if (burst != null)
                EventsManager.Instance?.AttachSpawnedActor(burst);
            EmitSound("explosion", me.Position, me, Math.Max(blast, SoundBus.DefaultRadius));
            if (context.Runtime != null && context.World != null)
            {
                foreach (object other in context.World.Actors())
                {
                    if (other == null || ReferenceEquals(other, me))
                        continue;
                    if (other is Actor actor && (!actor.IsActive || ReferenceEquals(actor, me)))
                        continue;
                    // Don't chain-react through the rest of a shotgun spread or other bullets.
                    if (context.Runtime.Variables.HasLocal(other, "BulletSpeed"))
                        continue;
                    if (context.World.Distance(me, other) > blast)
                        continue;
                    context.Runtime.RaisePush(other, new PushSignal
                    {
                        Kind = TriggerKind.Message,
                        Name = "damage",
                        Other = me,
                    });
                }
            }
            ForgetSubject(context, me);
            FlaxEngine.Object.Destroy(me, 0f);
        }

        /// <summary>
        /// <c>aim "&lt;ability&gt;"</c> (Task 27 Part A): arms target-pick mode for the acting
        /// unit. A left click then resolves it (<see cref="EventsManager"/> raycasts the ground
        /// and the actor under the cursor), a right click / Escape / <c>cancel aim</c> drops it,
        /// and it lapses after its timeout. Reach is <c>my attack range</c>, so a caster tuned
        /// with <c>set my attack range to 600</c> can click further; unit picks additionally
        /// obey the matchup table and the local player's fog, the same rules <c>me can attack</c>
        /// uses. Nothing here runs unless a sheet calls <c>aim</c>.
        /// </summary>
        private static void StartAim(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Caim\u201D needs to run on the caster's own sheet \u2014 the global Game sheet has no unit to aim with.");
                return;
            }
            double range = OrderManager.AttackRangeOf(context);
            context.Runtime?.Targeting.Begin(me, spec.Ability, spec.Accepts, range, spec.Duration,
                me.Position.X, me.Position.Z, actor => AimAcceptsUnit(context, me, actor));
        }

        /// <summary>The extra rule a unit pick must pass: visible in the fog and hittable per
        /// the matchup table. The caster itself is always a legal pick (a self-buff).</summary>
        private static bool AimAcceptsUnit(EventContext context, Actor caster, object actor)
        {
            if (actor == null)
                return false;
            if (ReferenceEquals(actor, caster))
                return true;
            if (actor is Actor other && (other.Scene == null || !other.IsActive))
                return false;
            EventRuntime runtime = context.Runtime;
            if (runtime != null && runtime.Fog.Enabled &&
                !runtime.Fog.IsVisibleTo(runtime.Fog.LocalPlayer, actor))
                return false;
            return Matchups.CanAttackBetween(context.Variables, caster, actor);
        }

        /// <summary><c>cancel aim</c> \u2014 leaves target-pick mode without a pick.</summary>
        private static void CancelAim(EventContext context)
        {
            EventRuntime runtime = context.Runtime;
            if (runtime == null)
                return;
            if (context.Me == null || !runtime.Targeting.Cancel(context.Me))
                runtime.CancelAim();
        }

        /// <summary>
        /// <c>damage area around &lt;spot&gt; by &lt;n&gt; [&lt;type&gt;] [for radius &lt;r&gt;]</c>
        /// (Task 27 Part A; typed by Task 9 F2): the AoE primitive point abilities need, since
        /// <c>explode</c> belongs to a projectile and destroys the caster. Every actor inside the
        /// radius takes the hit from the caster \u2014 its own &lt;Type&gt;Resist first when the line
        /// named a type, then armour \u2192 shield \u2192 health \u2014 plus a <c>"damage"</c>
        /// message so the victim's own effects and "damage" handlers still run. The caster is not
        /// destroyed and is not spared (a storm hits its own side too). No visual or sound of its
        /// own \u2014 the sheet plays those, so one primitive serves every kind of blast.
        /// </summary>
        private static void DamageArea(EventContext context, ActionSpec spec)
        {
            EventRuntime runtime = context.Runtime;
            if (runtime == null || context.World == null)
                return;
            double amount = ResolveNumber(context, spec);
            double radius = spec.RadiusNode != null
                ? context.Evaluate(spec.RadiusNode).AsNumber()
                : spec.Radius;
            if (radius <= 0)
                radius = DefaultDamageAreaRadius;
            if (!TryResolveAreaSpot(context, spec.Thing, out double x, out double z))
                return;

            object sender = context.Me;
            EventVariables variables = runtime.Variables;
            foreach (object other in context.World.Actors())
            {
                if (other == null)
                    continue;
                if (other is Actor actor && (actor.Scene == null || !actor.IsActive))
                    continue;
                // Splash never chains through the rest of a shotgun spread or another bullet.
                if (runtime.Variables.HasLocal(other, "BulletSpeed"))
                    continue;
                if (context.World.DistanceToPoint(other, x, z) > radius)
                    continue;
                // Splash takes the same type as the direct hit (Task 9 F2), so each victim's own
                // resistance is spent before its armor and a fire storm is weaker on a fire-
                // resistant unit.
                if (variables != null)
                {
                    // The caster is the attacker, so its crit, pierce and leech are spent per victim
                    // (Task 37 F13) — the same stats the direct hit spends — and each victim pops
                    // its own damage number (Task 37 F15).
                    CombatHit areaHit = Combat.Apply(variables, sender, other, amount, spec.Type);
                    RecordDamageNumber(runtime, other, areaHit);
                }
                runtime.RaisePush(other, new PushSignal
                {
                    Kind = TriggerKind.Message,
                    Name = "damage",
                    Other = sender,
                });
            }
        }

        /// <summary>
        /// <c>damage &lt;target&gt; by &lt;n&gt; [&lt;type&gt;]</c> (Task 9 F2): one actor takes one
        /// typed hit. The victim's <c>&lt;Type&gt;Resist</c> takes its percentage off first, then the
        /// number runs the usual armour \u2192 shield \u2192 health pipeline
        /// (<see cref="DamageTypes.Apply(EventVariables, object, double, string, double)"/>), so a fireball,
        /// a sword and a poison tick need no sheet-side arithmetic. The hitter's own crit, pierce and
        /// leech are spent by <see cref="Combat.Apply(EventVariables, object, object, double, string)"/>
        /// before the victim's resistance sees the number. A <c>"damage"</c> message still reaches the
        /// victim afterwards,
        /// so its effects, i-frames and <c>other's damage</c> reads behave exactly as they do for a
        /// projectile hit. There is no matchup-table gate here, the same as the splash
        /// <c>damage area</c> has always had \u2014 a sheet that wants one writes `me can attack`.
        /// </summary>
        private static void DamageTarget(EventContext context, ActionSpec spec)
        {
            EventRuntime runtime = context.Runtime;
            if (runtime == null)
                return;
            object victim = ResolveDamageVictim(context, spec.Thing);
            if (victim == null)
                return;
            ApplyTypedDamage(context, victim, ResolveNumber(context, spec), spec.Type);
        }

        /// <summary>Resolves a <c>damage</c> target: an actor name, <c>other</c>, <c>me</c>,
        /// <c>nearest player</c>, or the unit an <c>aim</c> picked (<c>my aim target</c>).</summary>
        private static object ResolveDamageVictim(EventContext context, string target)
        {
            if (target == "my aim target" || target == "my aim" || target == "aim")
            {
                TargetingSession session = context.Runtime?.Targeting.SessionOf(context.Me)
                    ?? context.Runtime?.Targeting.Current;
                if (session == null || !session.HasPick || session.PickActor == null)
                {
                    WarnOnce("\u201Cdamage my aim target\u201D needs an `aim` pick on a unit first \u2014 click a target while aiming.");
                    return null;
                }
                return session.PickActor;
            }
            object found = ResolveThing(context, target);
            if (found == null || found is GlobalHost)
            {
                WarnOnce($"I couldn't find \u201C{target}\u201D to damage.");
                return null;
            }
            return found;
        }

        /// <summary>One victim's typed hit: resistance, then armour/shield/health, then the
        /// <c>"damage"</c> message both primitives send.</summary>
        private static void ApplyTypedDamage(EventContext context, object victim, double amount, string type)
        {
            EventRuntime runtime = context.Runtime;
            if (runtime == null || amount <= 0)
                return;
            // The hitter is the attacker: its `CritChance` / `<Type>Pierce` / `LifeLeech` are
            // spent here (Task 37 F13), and the answer carries what happened for a sheet or HUD —
            // including the number the victim's head pops (Task 37 F15).
            CombatHit hit = Combat.Apply(runtime.Variables, context.Me, victim, amount, type);
            RecordDamageNumber(runtime, victim, hit);
            runtime.RaisePush(victim, new PushSignal
            {
                Kind = TriggerKind.Message,
                Name = "damage",
                Other = context.Me,
            });
        }

        /// <summary>The spot a <c>damage area</c> is centred on: an actor, <c>there</c>, or the
        /// pick <c>aim</c> just made (<c>my aim target</c> / <c>my aim</c>).</summary>
        private static bool TryResolveAreaSpot(EventContext context, string spot, out double x, out double z)
        {
            x = 0;
            z = 0;
            if (spot == "my aim target" || spot == "my aim" || spot == "aim")
            {
                TargetingSession session = context.Runtime?.Targeting.SessionOf(context.Me)
                    ?? context.Runtime?.Targeting.Current;
                if (session == null || !session.HasPick)
                {
                    WarnOnce("\u201Cdamage area around my aim target\u201D needs an `aim` pick first \u2014 click a target while aiming.");
                    return false;
                }
                x = session.PickX;
                z = session.PickZ;
                return true;
            }
            if (spot == "there")
            {
                if (!LastClickPosition.HasValue)
                {
                    WarnOnce("\u201Cdamage area around there\u201D needs a clicked position first \u2014 click somewhere in the scene.");
                    return false;
                }
                x = LastClickPosition.Value.X;
                z = LastClickPosition.Value.Z;
                return true;
            }
            var target = ResolveThing(context, spot) as Actor;
            if (target == null)
            {
                WarnOnce($"I couldn't find \u201C{spot}\u201D to centre that damage area on.");
                return false;
            }
            x = target.Position.X;
            z = target.Position.Z;
            return true;
        }

    }
}
