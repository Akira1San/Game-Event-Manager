using System;

namespace Game
{
    /// <summary>What one <c>cast</c> decided to do (Task 37 F8).</summary>
    public enum CastOutcome
    {
        /// <summary>The spell exists, its timer is ready and the mana was spent.</summary>
        Cast,

        /// <summary>No <c>SpellData.events</c> entry and no <c>&lt;Spell&gt;&lt;Field&gt;</c> global names it.</summary>
        UnknownSpell,

        /// <summary>A skill node names this spell and the caster has not learned it yet (Task 54 Part C).</summary>
        Locked,

        /// <summary>The caster's own timer for this spell is still running.</summary>
        CoolingDown,

        /// <summary>The caster has no <c>my Mana</c>, or holds less than the spell costs.</summary>
        NoMana,
    }

    /// <summary>
    /// The verdict of one <c>cast</c>: what was decided, and the spell's data when one was found.
    /// </summary>
    public struct CastDecision
    {
        public CastOutcome Outcome;

        /// <summary>The spell's data, or null when nothing defines the spell.</summary>
        public SpellStats Spell;

        /// <summary>True when the spell may go off — mana spent and timer started.</summary>
        public bool Cast => Outcome == CastOutcome.Cast;
    }

    /// <summary>
    /// The rule behind <c>cast</c> (Task 37 F8): unknown spell, locked by a skill, cooling down,
    /// short mana, or a cast.
    ///
    /// The bridge used to decide all four inside <c>FlaxActions.CastSpell</c>, so the silent
    /// refusals (a locked spell, a live timer, a short purse) could only be observed by playing.
    /// The decision lives here instead, over <see cref="EventVariables"/>, <see cref="Cooldowns"/>,
    /// <see cref="SkillTree"/> and <see cref="HealthManager"/> only — no Flax types — the way
    /// <c>Steering</c> and <see cref="Separation"/> keep their rules out of the bridge. The bridge
    /// executes the verdict: it warns on <see cref="CastOutcome.UnknownSpell"/>, flashes the caster
    /// on the refusals (<see cref="CastFeedback.RaiseFailed"/>), and only on
    /// <see cref="CastOutcome.Cast"/> plays the sound and sends the message or the projectile.
    ///
    /// A cast is decided once, here: the mana is spent through the pool's own bounds
    /// (<see cref="HealthManager.TrySpendMana"/>) and the spell's timer started in the shared table
    /// (<see cref="Cooldowns"/>) before this returns, so asking twice in one tick spends once and
    /// the second answer is <see cref="CastOutcome.CoolingDown"/>. The order matters: a cooling
    /// spell is refused before the purse is touched, and a short purse starts no timer.
    /// </summary>
    public static class SpellCasting
    {
        /// <summary>
        /// Decides one cast for <paramref name="caster"/>. On <see cref="CastOutcome.Cast"/> the
        /// mana has already been spent and the cooldown started; every other outcome changes only
        /// the cooldown table's read side (nothing at all).
        /// </summary>
        public static CastDecision Decide(EventVariables variables, Cooldowns cooldowns, object caster, string spellName)
        {
            var decision = new CastDecision { Outcome = CastOutcome.UnknownSpell };
            if (caster == null)
                return decision;

            if (!SpellData.TryGet(variables, spellName ?? "", out SpellStats spell))
                return decision;
            decision.Spell = spell;

            // A spell that a skill tree node names is locked until that node is learned
            // (Task 54 Part C). A spell no skill names is unlocked, so existing projects keep
            // casting exactly as before.
            if (!SkillTree.IsSpellUnlocked(variables, caster, spell.Name))
            {
                decision.Outcome = CastOutcome.Locked;
                return decision;
            }

            // A refusal is normal play: the spell is cooling on this caster (Task 37 F5's table).
            if (cooldowns != null && !cooldowns.Ready(caster, spell.Name))
            {
                decision.Outcome = CastOutcome.CoolingDown;
                return decision;
            }

            // `my Mana` is the purse (Task 37 F4): no purse, or too little in it, refuses the cast
            // without touching the timer.
            if (!HealthManager.TrySpendMana(variables, caster, spell.Mana))
            {
                decision.Outcome = CastOutcome.NoMana;
                return decision;
            }

            cooldowns?.Start(caster, spell.Name, spell.Cooldown);
            decision.Outcome = CastOutcome.Cast;
            return decision;
        }
    }
}
