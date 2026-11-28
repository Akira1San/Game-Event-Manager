using System;
using System.Collections.Generic;

namespace Game
{
    /// <summary>
    /// One learned level's effect, recorded so <c>reset skills</c> (Task 54 Part D) can take back
    /// exactly what it added. The record is keyed by actor, skill and level, so applying the same
    /// level twice is a no-op instead of a double stack.
    /// </summary>
    public class SkillEffect
    {
        public object Actor;
        public string Skill = "";
        public int Level;
        /// <summary>The permanent stat this level raised, or empty.</summary>
        public string Stat = "";
        /// <summary>How much <see cref="Stat"/> was raised.</summary>
        public double Amount;
        /// <summary>The buff this level applied, or empty.</summary>
        public string Buff = "";
        /// <summary>True when this level started a fresh copy of the buff (so `when buff ... starts` fires).</summary>
        public bool BuffStarted;
        /// <summary>The spell this level unlocked, or empty.</summary>
        public string Spell = "";
    }

    /// <summary>
    /// Applies a skill tree node's effect when a level is learned (Task 54 Part C) and records it
    /// per <c>(actor, skill, level)</c>.
    ///
    /// A node can do up to three things, all from its <see cref="SkillStats"/> row:
    /// <list type="bullet">
    /// <item><c>Stat</c> — a permanent stat, raised by <see cref="StatPerLevel"/> each level. It is
    /// an ordinary per-actor variable, applied and taken back the same way <see cref="ItemAffixes"/>
    /// handles an item's rolled stats, so the numbers never drift.</item>
    /// <item><c>Buff</c> — a named, permanent buff (see <see cref="BuffInstance.Permanent"/>), so a
    /// sheet can react with <c>when buff "&lt;name&gt;" starts</c> without the buff ever timing out.</item>
    /// <item><c>Spell</c> — the spell is unlocked by the level itself; <see cref="SkillTree.IsSpellUnlocked"/>
    /// reads the level, so no variable is written and <c>reset skills</c> locks it again for free.</item>
    /// </list>
    ///
    /// No Flax types, so the runtime and the headless tests drive it directly.
    /// </summary>
    public class SkillEffects
    {
        /// <summary>How much a node's <c>Stat</c> rises per level (the done-when's one `add` per point).</summary>
        public const double StatPerLevel = 1;

        private readonly List<SkillEffect> applied = new List<SkillEffect>();

        /// <summary>Every applied record, oldest first, for a reset or a test to inspect.</summary>
        public List<SkillEffect> Applied => new List<SkillEffect>(applied);

        /// <summary>
        /// How many levels of this skill this actor actually bought, so `reset skills` refunds
        /// exactly those. A level a worn runeword added, or a level a sheet wrote by hand, has no
        /// record and refunds nothing (Task 56 follow-up).
        /// </summary>
        public int LevelsBought(object actor, string skill)
        {
            int count = 0;
            foreach (SkillEffect record in applied)
                if (ReferenceEquals(record.Actor, actor) &&
                    string.Equals(record.Skill, skill ?? "", StringComparison.OrdinalIgnoreCase))
                    count++;
            return count;
        }

        /// <summary>The record for this exact actor/skill/level, or null.</summary>
        public SkillEffect Find(object actor, string skill, int level)
        {
            foreach (SkillEffect record in applied)
                if (ReferenceEquals(record.Actor, actor) &&
                    string.Equals(record.Skill, skill ?? "", StringComparison.OrdinalIgnoreCase) &&
                    record.Level == level)
                    return record;
            return null;
        }

        /// <summary>
        /// Applies the node's effect for the level that was just learned and returns the record,
        /// or null when there is nothing to apply or this exact level was already recorded — a
        /// second call for the same level never stacks.
        /// </summary>
        public SkillEffect Apply(EventVariables variables, Buffs buffs, object actor, SkillStats stats, int level)
        {
            if (variables == null || actor == null || stats == null || level <= 0)
                return null;
            if (Find(actor, stats.Name, level) != null)
                return null;

            var record = new SkillEffect
            {
                Actor = actor,
                Skill = stats.Name,
                Level = level,
                Spell = stats.Spell ?? "",
            };

            if (!string.IsNullOrEmpty(stats.Buff) && buffs != null)
            {
                var buff = new BuffInstance
                {
                    Name = stats.Buff,
                    Permanent = true,
                    Source = actor,
                };
                if (buffs.Add(variables, actor, buff, out bool started))
                {
                    record.Buff = stats.Buff;
                    record.BuffStarted = started;
                }
            }

            if (!string.IsNullOrEmpty(stats.Stat))
            {
                record.Stat = stats.Stat;
                record.Amount = StatPerLevel;
                AddStat(variables, actor, record.Stat, record.Amount);
            }

            applied.Add(record);
            return record;
        }

        /// <summary>
        /// Takes back every effect this actor learned: each recorded buff ends and each recorded
        /// stat add is subtracted. Returns false when the actor had no records, so a skill that was
        /// never learned contributes nothing. The caller clears the level variables (Part D).
        /// </summary>
        public bool RemoveAll(EventVariables variables, Buffs buffs, object actor)
        {
            if (actor == null)
                return false;
            bool removed = false;
            for (int i = applied.Count - 1; i >= 0; i--)
            {
                SkillEffect record = applied[i];
                if (!ReferenceEquals(record.Actor, actor))
                    continue;
                Revert(variables, buffs, record);
                applied.RemoveAt(i);
                removed = true;
            }
            return removed;
        }

        /// <summary>Forget one actor's records without touching its variables (a destroyed actor).</summary>
        public void Forget(object actor)
        {
            if (actor == null)
                return;
            for (int i = applied.Count - 1; i >= 0; i--)
                if (ReferenceEquals(applied[i].Actor, actor))
                    applied.RemoveAt(i);
        }

        /// <summary>A scene restart replaces the actors; drop every record without reverting.</summary>
        public void Clear()
        {
            applied.Clear();
        }

        private static void Revert(EventVariables variables, Buffs buffs, SkillEffect record)
        {
            if (variables == null)
                return;
            // End the buff first: it puts back the base it captured, and the stat add comes off
            // that base afterwards.
            if (!string.IsNullOrEmpty(record.Buff) && buffs != null)
                buffs.Remove(variables, record.Actor, record.Buff);
            if (!string.IsNullOrEmpty(record.Stat) && record.Amount != 0)
                AddStat(variables, record.Actor, record.Stat, -record.Amount);
        }

        /// <summary>
        /// A plain per-actor stat add/subtract, exactly like an item affix — no clamping, so a
        /// reset subtracts precisely what the learn added.
        /// </summary>
        private static void AddStat(EventVariables variables, object actor, string stat, double delta)
        {
            double current = variables.GetLocal(actor, stat).AsNumber();
            variables.SetLocal(actor, stat, ValueBox.OfNumber(current + delta));
        }
    }
}
