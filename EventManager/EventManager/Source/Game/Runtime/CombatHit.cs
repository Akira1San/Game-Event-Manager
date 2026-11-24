using System;

namespace Game
{
    /// <summary>One hit's full outcome (Task 37 F13): what the attacker asked for, what the
    /// crit turned it into, whether it crit, how much the attacker leeched back, and the
    /// <see cref="DamageResult"/> the victim's body reported.</summary>
    public struct CombatHit
    {
        /// <summary>The number the sheet wrote, before the attacker's crit multiplied it.</summary>
        public double Requested;

        /// <summary>The number that met the victim's resistance — the request, doubled by a
        /// crit. The victim's resist, armour, shield and health spend this.</summary>
        public double Amount;

        /// <summary>True when the attacker's <c>CritChance</c> roll landed.</summary>
        public bool Critical;

        /// <summary>Health the attacker actually gained back from <c>LifeLeech</c> — 0 when the
        /// hit took no health, when the attacker was already at its maximum, or when the attacker
        /// hit itself.</summary>
        public double Leached;

        /// <summary>What the victim's body did with the hit.</summary>
        public DamageResult Result;
    }

    /// <summary>
    /// The attacker's half of a typed hit (Task 37 F13): crit, penetration and life leech, on
    /// top of <see cref="DamageTypes"/>' victim-side resistance. One place, so the
    /// <c>damage</c> and <c>damage area</c> words spend the same stats the same way.
    ///
    /// <list type="bullet">
    /// <item><c>my CritChance</c> is a percentage: a roll under it doubles the hit (the
    /// multiplier is the global <c>CritMultiplier</c>, the attacker's own <c>my CritMultiplier</c>
    /// if it sets one, or 2).</item>
    /// <item><c>my &lt;Type&gt;Pierce</c> (<c>FirePierce</c>) is flat points taken off the
    /// victim's own <c>&lt;Type&gt;Resist</c> — never off <c>my AllResist</c>, which stays a
    /// general defence against every element.</item>
    /// <item><c>my LifeLeech</c> is a percentage of the health the victim actually lost after
    /// armour and shield, healed back onto the attacker (clamped by its own <c>MaxHealth</c>).
    /// A fully absorbed hit leeches nothing.</item>
    /// <item>A hit on itself — a burn ticking on <c>me</c>, a storm catching its own caster — is
    /// spent with neither crit nor leech, so a leeching hero never heals from its own damage.
    /// Pierce still applies: the hit is still typed.</item>
    /// </list>
    ///
    /// Pure logic over <see cref="EventVariables"/> and <see cref="HealthManager"/>, so the suite
    /// drives it; the crit roll comes from the seeded <see cref="Rng"/> and an overload takes the
    /// roll directly for deterministic tests. An attacker with none of these stats — or no
    /// attacker at all, which is what <see cref="DamageTypes.Apply(EventVariables, object, double, string)"/>
    /// passes — gets exactly the pre-F13 behaviour.
    ///
    /// The <c>"damage"</c> message path (a bullet sheet writing
    /// <c>add -my damage to Health</c>) never comes through here: only the two damage words do.
    /// </summary>
    public static class Combat
    {
        /// <summary>The attacker's crit chance, as a percentage (0..100).</summary>
        public const string CritChance = "CritChance";

        /// <summary>The crit damage multiplier, read as a global first and the attacker's own
        /// variable second; 2 when neither is set.</summary>
        public const string CritMultiplier = "CritMultiplier";

        /// <summary>The attacker's life leech, as a percentage of health actually taken.</summary>
        public const string LifeLeech = "LifeLeech";

        /// <summary>What a crit multiplies by when nothing sets <c>CritMultiplier</c>.</summary>
        public const double DefaultCritMultiplier = 2;

        /// <summary>One hit, with the crit roll drawn from the seeded <see cref="Rng"/>.</summary>
        public static CombatHit Apply(EventVariables variables, object attacker, object victim,
            double amount, string type)
        {
            return Apply(variables, attacker, victim, amount, type, Rng.NextDouble());
        }

        /// <summary>One hit with an explicit crit roll (0..1), so a test can decide whether the
        /// crit lands instead of relying on the sequence.</summary>
        public static CombatHit Apply(EventVariables variables, object attacker, object victim,
            double amount, string type, double roll)
        {
            var hit = new CombatHit { Requested = amount, Amount = amount };
            if (variables == null || victim == null || amount <= 0)
                return hit;

            // The same actor on both sides is not a hit between two creatures: crit and leech are
            // the attacker's reward for hurting someone else, so they are skipped entirely. Pierce
            // stays, because the damage is still typed and the self-burn still meets the caster's
            // own resistance.
            bool self = ReferenceEquals(attacker, victim);

            // Crit first: a doubled hit is what the victim's resistance then meets, so a crit
            // never bypasses a resistance, it is double the number that hits it.
            double chance = self ? 0 : Math.Max(0, Math.Min(100, Stat(variables, attacker, CritChance)));
            if (chance > 0 && roll < chance / 100)
            {
                hit.Critical = true;
                hit.Amount = amount * CritMultiplierOf(variables, attacker);
            }

            hit.Result = DamageTypes.Apply(variables, victim, hit.Amount, type, PierceOf(variables, attacker, type));

            double leech = self ? 0 : Math.Max(0, Stat(variables, attacker, LifeLeech));
            if (leech > 0 && hit.Result.HealthLost > 0 && variables.HasLocal(attacker, HealthManager.Health))
            {
                double before = HealthManager.Read(variables, attacker, HealthManager.Health);
                HealthManager.Add(variables, attacker, HealthManager.Health, hit.Result.HealthLost * leech / 100);
                double after = HealthManager.Read(variables, attacker, HealthManager.Health);
                hit.Leached = Math.Max(0, after - before);
            }
            return hit;
        }

        /// <summary>The attacker's pierce for this damage type: <c>fire</c> reads
        /// <c>FirePierce</c>. An empty type or an attacker without the stat pierces nothing.</summary>
        public static double PierceOf(EventVariables variables, object attacker, string type)
        {
            return Math.Max(0, Stat(variables, attacker, DamageTypes.PierceStat(type)));
        }

        /// <summary>The multiplier a crit uses: the attacker's own <c>my CritMultiplier</c> when
        /// it sets one, else the global <c>CritMultiplier</c>, else 2. A number at or below 0 is
        /// ignored in favour of the next source, so a stray 0 cannot turn a crit into a miss.</summary>
        public static double CritMultiplierOf(EventVariables variables, object attacker)
        {
            if (variables == null)
                return DefaultCritMultiplier;
            if (attacker != null && variables.HasLocal(attacker, CritMultiplier))
            {
                double own = variables.GetLocal(attacker, CritMultiplier).AsNumber();
                if (own > 0)
                    return own;
            }
            if (variables.HasGlobal(CritMultiplier))
            {
                double shared = variables.GetGlobal(CritMultiplier).AsNumber();
                if (shared > 0)
                    return shared;
            }
            return DefaultCritMultiplier;
        }

        /// <summary>A per-actor stat, 0 when the actor (or the name) is missing.</summary>
        private static double Stat(EventVariables variables, object actor, string name)
        {
            if (variables == null || actor == null || string.IsNullOrEmpty(name))
                return 0;
            return variables.HasLocal(actor, name) ? variables.GetLocal(actor, name).AsNumber() : 0;
        }
    }
}
