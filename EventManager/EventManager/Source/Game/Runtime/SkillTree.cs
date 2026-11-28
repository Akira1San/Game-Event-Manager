using System;

namespace Game
{
    /// <summary>The result of trying to buy one level of a skill tree node (Task 54 Part B).</summary>
    public enum SkillSpendResult
    {
        Success,
        /// <summary>Nothing in <see cref="SkillData"/> defines that skill.</summary>
        UnknownSkill,
        /// <summary><c>my skill points</c> is below the skill's <c>Cost</c>.</summary>
        NoPoints,
        /// <summary>The actor already has the skill at its <c>MaxLevel</c>.</summary>
        AtMaxLevel,
        /// <summary>The <c>Prereq</c> skill is below its required <c>PrereqLevel</c>.</summary>
        MissingPrerequisite,
    }

    /// <summary>
    /// Spending skill points on the skill tree (Task 54 Parts B and C). Pure engine-free logic, so
    /// the tests drive it directly and the bridge only calls <c>Learn</c> before raising
    /// <c>when skill learned "&lt;skill&gt;"</c>.
    ///
    /// A skill's level lives on the acting actor as <c>&lt;Skill&gt;Level</c> (e.g.
    /// <c>FireMasteryLevel</c>), defaulting to 0, and the point pool lives as
    /// <c>my skill points</c> (<c>SkillPoints</c>). Nothing is persisted here — a scene restart
    /// or `reset skills` (Task 54 Part D) clears the per-actor variables the same way it clears
    /// any other sheet variable.
    /// </summary>
    public static class SkillTree
    {
        const string PointsVariable = "SkillPoints";

        static string LevelVariable(string skill) => skill + "Level";

        /// <summary>
        /// Tries to buy one level of <paramref name="skillName"/> and applies that level's effect
        /// through <paramref name="effects"/> (Task 54 Part C). On
        /// <see cref="SkillSpendResult.Success"/> the point is already spent, the level already
        /// raised and the node's stat/buff/spell already recorded. A refusal changes nothing.
        /// </summary>
        public static SkillSpendResult Learn(EventVariables variables, Buffs buffs,
            SkillEffects effects, object actor, string skillName)
        {
            return Learn(variables, buffs, effects, actor, skillName, out _);
        }

        /// <summary>
        /// As <see cref="Learn(EventVariables, Buffs, SkillEffects, object, string)"/>, also
        /// handing back the applied record so the bridge can raise `when buff ... starts` for a
        /// fresh buff copy.
        /// </summary>
        public static SkillSpendResult Learn(EventVariables variables, Buffs buffs,
            SkillEffects effects, object actor, string skillName, out SkillEffect effect)
        {
            effect = null;
            SkillSpendResult outcome = Spend(variables, actor, skillName);
            if (outcome != SkillSpendResult.Success || effects == null)
                return outcome;

            string canonical = SkillData.CanonicalFor(variables, skillName);
            if (canonical == null || !SkillData.TryGet(variables, canonical, out SkillStats stats))
                return outcome;
            effect = effects.Apply(variables, buffs, actor, stats, ReadLevel(variables, actor, canonical));
            return outcome;
        }

        /// <summary>
        /// True when <paramref name="spellName"/> may be cast by this actor. A spell that no skill
        /// names stays unlocked (a project without skill trees is unchanged); a spell named by a
        /// node's <c>Spell</c> field is locked until that node reaches level 1.
        /// </summary>
        public static bool IsSpellUnlocked(EventVariables variables, object actor, string spellName)
        {
            if (string.IsNullOrEmpty(spellName))
                return true;

            bool gated = false;
            foreach (string skill in SkillData.KnownSkills(variables))
            {
                if (!SkillData.TryGet(variables, skill, out SkillStats stats) ||
                    !SameName(stats.Spell, spellName))
                    continue;
                gated = true;
                if (ReadLevel(variables, actor, stats.Name) > 0)
                    return true;
            }
            return !gated;
        }

        private static bool SameName(string a, string b)
        {
            return string.Equals((a ?? "").Replace(" ", ""), (b ?? "").Replace(" ", ""),
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Tries to buy one level of <paramref name="skillName"/> for <paramref name="actor"/>.
        /// Returns the outcome; on <see cref="SkillSpendResult.Success"/> it has already deducted
        /// one point and incremented the skill's level. Case does not matter for the skill name.
        /// </summary>
        public static SkillSpendResult Spend(EventVariables variables, object actor, string skillName)
        {
            if (!SkillData.TryGet(variables, skillName, out SkillStats stats))
                return SkillSpendResult.UnknownSkill;

            int points = (int)variables.GetLocal(actor, PointsVariable).AsNumber();
            int level = (int)variables.GetLocal(actor, LevelVariable(stats.Name)).AsNumber();

            if (points < (int)stats.Cost)
                return SkillSpendResult.NoPoints;
            if (level >= (int)stats.MaxLevel)
                return SkillSpendResult.AtMaxLevel;

            if (!string.IsNullOrEmpty(stats.Prereq))
            {
                string prereq = SkillData.CanonicalFor(variables, stats.Prereq);
                int prereqLevel = prereq == null
                    ? 0
                    : (int)variables.GetLocal(actor, LevelVariable(prereq)).AsNumber();
                if (prereqLevel < (int)stats.PrereqLevel)
                    return SkillSpendResult.MissingPrerequisite;
            }

            variables.SetLocal(actor, PointsVariable, ValueBox.OfNumber(points - 1));
            variables.SetLocal(actor, LevelVariable(stats.Name), ValueBox.OfNumber(level + 1));
            return SkillSpendResult.Success;
        }

        /// <summary>
        /// <c>reset skills</c> (Task 54 Part D): gives back one point per level this actor bought,
        /// clears every learned level and takes back exactly what those levels recorded — the
        /// <c>Stat</c> adds and the permanent <c>Buff</c>. A skill never learned contributes
        /// nothing, so a hero that has spent no points keeps the pool it was given. The refund
        /// counts learn records, so a level a worn runeword added (Task 56) or a sheet wrote by
        /// hand is cleared with the tree but refunds no point. Returns the number of points
        /// refunded.
        /// </summary>
        public static int Reset(EventVariables variables, Buffs buffs, SkillEffects effects, object actor)
        {
            if (variables == null || actor == null)
                return 0;

            int refunded = 0;
            foreach (string skill in SkillData.KnownSkills(variables))
            {
                if (!SkillData.TryGet(variables, skill, out SkillStats stats))
                    continue;
                int level = (int)variables.GetLocal(actor, LevelVariable(stats.Name)).AsNumber();
                if (level <= 0)
                    continue;
                // One point bought each level, so one point comes back for each level this actor
                // actually learned (Spend deducts the same one per level, whatever the node's
                // Cost asked for up front). The learn records are the only proof of a purchase:
                // a runeword's affix (Task 56) and a hand-set level raise the variable without
                // one, so they are cleared but refunded nothing.
                refunded += effects == null ? 0 : effects.LevelsBought(actor, stats.Name);
                variables.RemoveLocal(actor, LevelVariable(stats.Name));
            }

            // The buff/stat records are the receipt for the adds, so a level with no record gives
            // no point back and never invents a stat to subtract.
            effects?.RemoveAll(variables, buffs, actor);

            if (refunded > 0)
                AwardPoints(variables, actor, refunded);
            return refunded;
        }

        /// <summary>
        /// True when this actor has the skill at its <c>MaxLevel</c> — the state `spend` refuses
        /// (Task 54 Part E). False for a skill no row defines, so `my "Banana" is maxed` never reads
        /// true.
        /// </summary>
        public static bool IsMaxed(EventVariables variables, object actor, string skillName)
        {
            if (!SkillData.TryGet(variables, skillName, out SkillStats stats) || stats.MaxLevel <= 0)
                return false;
            return ReadLevel(variables, actor, stats.Name) >= (int)stats.MaxLevel;
        }

        /// <summary>This actor's current level in the named skill (0 when unknown or unlearned).</summary>
        public static int ReadLevel(EventVariables variables, object actor, string skillName)
        {
            if (!SkillData.TryGet(variables, skillName, out SkillStats stats))
                return 0;
            return (int)variables.GetLocal(actor, LevelVariable(stats.Name)).AsNumber();
        }

        /// <summary>This actor's unspent skill points.</summary>
        public static int ReadPoints(EventVariables variables, object actor)
            => (int)variables.GetLocal(actor, PointsVariable).AsNumber();

        /// <summary>Awards <paramref name="count"/> unspent skill points to an actor.</summary>
        public static void AwardPoints(EventVariables variables, object actor, int count)
        {
            if (count <= 0)
                return;
            variables.SetLocal(actor, PointsVariable, ValueBox.OfNumber(ReadPoints(variables, actor) + count));
        }
    }
}
