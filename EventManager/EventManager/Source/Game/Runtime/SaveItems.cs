using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Game
{
    /// <summary>
    /// One rolled item as a save keeps it (Task 37 F14): the instance's actor name, the roll's
    /// own numbers and name, and — when it was worn — which actor wore it under which bag name,
    /// so the load can record the application without adding the stats a second time.
    /// </summary>
    public class SaveItemRoll
    {
        /// <summary>The item actor's name, the same identity the spawned/actor records use.</summary>
        [JsonPropertyName("actor")]
        public string Actor { get; set; } = "";

        [JsonPropertyName("base")]
        public string Base { get; set; } = "";

        [JsonPropertyName("rarity")]
        public string Rarity { get; set; } = "Common";

        [JsonPropertyName("itemLevel")]
        public int ItemLevel { get; set; } = 1;

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = "";

        [JsonPropertyName("stats")]
        public List<SaveItemStat> Stats { get; set; } = new List<SaveItemStat>();

        /// <summary>The affixes that rolled, by their data names.</summary>
        [JsonPropertyName("affixes")]
        public List<string> Affixes { get; set; } = new List<string>();

        /// <summary>The wearer's actor name, or empty when the item was not worn.</summary>
        [JsonPropertyName("wornBy")]
        public string WornBy { get; set; } = "";

        /// <summary>The bag name it was worn under — what `unequip` matches.</summary>
        [JsonPropertyName("wornName")]
        public string WornName { get; set; } = "";

        public void EnsureSections()
        {
            Actor ??= "";
            Base ??= "";
            Rarity ??= "Common";
            DisplayName ??= "";
            Stats ??= new List<SaveItemStat>();
            Affixes ??= new List<string>();
            WornBy ??= "";
            WornName ??= "";
            foreach (SaveItemStat stat in Stats)
                stat?.EnsureSections();
        }

        /// <summary>The in-memory roll this record stands for.</summary>
        public ItemRoll ToRoll()
        {
            var roll = new ItemRoll
            {
                Base = Base ?? "",
                Rarity = string.IsNullOrEmpty(Rarity) ? "Common" : Rarity,
                ItemLevel = ItemLevel,
                DisplayName = DisplayName ?? "",
            };
            foreach (SaveItemStat stat in Stats)
            {
                if (stat == null || string.IsNullOrEmpty(stat.Stat))
                    continue;
                roll.Stats.Add(new ItemStat(stat.Stat, stat.Value));
            }
            foreach (string affix in Affixes)
            {
                if (!string.IsNullOrEmpty(affix))
                    roll.AffixNames.Add(affix);
            }
            return roll;
        }

        public static SaveItemRoll FromRoll(string actorName, ItemRoll roll)
        {
            var saved = new SaveItemRoll
            {
                Actor = actorName ?? "",
                Base = roll?.Base ?? "",
                Rarity = roll?.Rarity ?? "Common",
                ItemLevel = roll?.ItemLevel ?? 1,
                DisplayName = roll?.DisplayName ?? "",
            };
            if (roll != null)
            {
                foreach (ItemStat stat in roll.Stats)
                {
                    if (stat == null || string.IsNullOrEmpty(stat.Stat))
                        continue;
                    saved.Stats.Add(new SaveItemStat { Stat = stat.Stat, Value = stat.Value });
                }
                foreach (string affix in roll.AffixNames)
                {
                    if (!string.IsNullOrEmpty(affix))
                        saved.Affixes.Add(affix);
                }
            }
            return saved;
        }
    }

    /// <summary>One stat a saved roll grants.</summary>
    public class SaveItemStat
    {
        [JsonPropertyName("stat")]
        public string Stat { get; set; } = "";

        [JsonPropertyName("value")]
        public double Value { get; set; }

        public void EnsureSections()
        {
            Stat ??= "";
        }
    }

    /// <summary>
    /// The rolled-item half of a save (Task 37 F14). <see cref="ItemAffixes"/> keys its rolls by
    /// the item actor, which a save cannot write, so this section names each instance instead and
    /// rebuilds the roll on load. The order is the point: it runs after the scene reloads, after
    /// the spawned roots are recreated and after the actor records put the wearer's variables,
    /// bag and equipment back, so the item actors exist before a roll is attached and the affix
    /// stats already saved in the wearer's variables are never added twice.
    /// </summary>
    public static class SaveItems
    {
        /// <summary>What a restore did: how many rolls were attached to live item actors, how
        /// many worn applications were recorded, and the saved item names this scene lacks.</summary>
        public class Result
        {
            public int Restored;
            public int Worn;
            public List<string> Missing = new List<string>();
        }

        /// <summary>
        /// Every roll currently stamped on an item actor, sorted by actor name so two runs with the
        /// same items write the same file. A worn item also records its wearer and the bag name it
        /// went on under.
        /// </summary>
        public static List<SaveItemRoll> Capture(EventRuntime runtime)
        {
            var saved = new List<SaveItemRoll>();
            if (runtime == null)
                return saved;

            foreach (KeyValuePair<object, ItemRoll> pair in runtime.Affixes.AllRolls())
            {
                object item = pair.Key;
                ItemRoll roll = pair.Value;
                if (item == null || roll == null)
                    continue;
                string actor = runtime.NameOfActor(item) ?? "";
                if (actor.Length == 0)
                    continue;

                SaveItemRoll entry = SaveItemRoll.FromRoll(actor, roll);
                object wearer = runtime.Affixes.WearerOf(item);
                if (wearer != null)
                {
                    entry.WornBy = runtime.NameOfActor(wearer) ?? "";
                    entry.WornName = runtime.Affixes.WornNameOf(item);
                }
                saved.Add(entry);
            }

            saved.Sort((a, b) => string.CompareOrdinal(a.Actor ?? "", b.Actor ?? ""));
            return saved;
        }

        /// <summary>
        /// Attaches each saved roll to its live item actor and, for a worn one, records the
        /// application without writing its stats again — the wearer's variables came back with
        /// them. An item actor this scene cannot provide is warned about and skipped.
        /// </summary>
        public static Result Restore(EventRuntime runtime, SaveData data,
            Func<string, object> findActor = null, Action<string> warn = null)
        {
            if (runtime == null)
                throw new ArgumentNullException(nameof(runtime));
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            data.EnsureSections();
            warn ??= _ => { };
            var result = new Result();

            foreach (SaveItemRoll saved in data.Items)
            {
                if (saved == null || string.IsNullOrEmpty(saved.Actor))
                    continue;
                object item = Resolve(runtime, findActor, saved.Actor);
                if (item == null)
                {
                    warn($"The save has a rolled item called \u201C{saved.Actor}\u201D, but this scene has no actor by that name, so its stats were not restored.");
                    result.Missing.Add(saved.Actor);
                    continue;
                }

                runtime.Affixes.Stamp(item, saved.ToRoll());
                result.Restored++;

                if (string.IsNullOrEmpty(saved.WornBy))
                    continue;
                object wearer = Resolve(runtime, findActor, saved.WornBy);
                if (wearer == null)
                {
                    warn($"The save says \u201C{saved.Actor}\u201D was worn by \u201C{saved.WornBy}\u201D, who is not in this scene, so only its roll was restored.");
                    continue;
                }
                if (runtime.Affixes.RestoreApplication(wearer, saved.WornName, item))
                    result.Worn++;
            }

            return result;
        }

        private static object Resolve(EventRuntime runtime, Func<string, object> findActor, string name)
        {
            return findActor != null ? findActor(name) : runtime.FindNamedActor(name);
        }
    }
}
