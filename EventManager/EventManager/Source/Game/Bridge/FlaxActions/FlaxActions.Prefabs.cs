using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>After a spawn, send the new unit to its building's rally point if one is set.</summary>
        private static void ApplyRally(EventContext context, Actor spawnAt, Actor clone)
        {
            EventRuntime runtime = context.Runtime;
            if (spawnAt == null || clone == null || runtime == null || !runtime.Orders.HasRallyPoint(spawnAt))
                return;
            var order = new UnitOrder
            {
                Kind = UnitOrderKind.Move,
                Name = "move",
                Target = runtime.Orders.RallyPointOf(spawnAt),
                TargetName = runtime.Orders.RallyTargetNameOf(spawnAt),
                HasPositionTarget = runtime.Orders.RallyPointOf(spawnAt) == null &&
                                    runtime.Orders.RallyTargetNameOf(spawnAt) == "there",
            };
            if (runtime.Orders.RallyHasPointOf(spawnAt))
            {
                runtime.Orders.RallyPointPositionOf(spawnAt,
                    out double rallyX, out double rallyY, out double rallyZ);
                order.SetPoint(rallyX, rallyY, rallyZ);
            }
            runtime.Orders.StartOrder(context.Variables, runtime, clone, order);
            BeginOrderMove(runtime, clone, order, OrderManager.MoveSpeedOf(context.Variables, clone));
        }

        private static void SpawnPrefab(EventContext context, ActionSpec spec)
        {
            Prefab prefab = LoadPrefabAsset(spec.Thing);
            if (prefab == null)
            {
                WarnOnce($"Couldn't load prefab \u201C{spec.Thing}\u201D. Place it in Content or use a full asset path.");
                return;
            }
            Actor spawnAt = ResolveThing(context, spec.To) as Actor;
            if (spawnAt == null)
                WarnOnce($"I couldn't find the spot \u201C{spec.To}\u201D, so \u201C{spec.Thing}\u201D spawned at the origin.");
            Vector3 position = spawnAt != null ? spawnAt.Position : Vector3.Zero;
            Quaternion rotation = spawnAt != null ? spawnAt.Orientation : Quaternion.Identity;
            var instance = PrefabManager.SpawnPrefab(prefab, position, rotation);
            if (instance == null)
            {
                WarnOnce($"Failed to spawn prefab \u201C{spec.Thing}\u201D.");
                return;
            }
            string spot = spawnAt == null
                ? $"no spot found for \u201C{spec.To}\u201D"
                : $"spot \u201C{spawnAt.Name}\u201D at {spawnAt.Position}";
            Debug.LogWarning($"Event sheet: spawned prefab \u201C{spec.Thing}\u201D as \u201C{instance.Name}\u201D at {instance.Position} ({spot}) in scene \u201C{(instance.Scene == null ? "?" : instance.Scene.Name)}\u201D — {DescribeSpawn(instance)}.");
            SpawnedInstance(context, instance, spec.Thing);
        }

        /// <summary>Counts the actors and visible models in a spawned tree, so a spawn that
        /// works but stays invisible says so instead of leaving you hunting the viewport.</summary>
        private static string DescribeSpawn(Actor root)
        {
            int actors = 0;
            int models = 0;
            var empty = new List<string>();
            void Walk(Actor node)
            {
                if (node == null)
                    return;
                actors++;
                if (node is StaticModel staticModel)
                {
                    models++;
                    if (staticModel.Model == null)
                        empty.Add(staticModel.Name + " (no Model)");
                }
                else if (node is AnimatedModel animated)
                {
                    models++;
                    if (animated.SkinnedModel == null)
                        empty.Add(animated.Name + " (no Skinned Model)");
                }
                foreach (Actor child in node.Children)
                    Walk(child);
            }
            Walk(root);
            if (models == 0)
                return $"{actors} actor(s) but NO StaticModel/AnimatedModel inside — the prefab has nothing visible to show";
            if (empty.Count > 0)
                return $"{actors} actor(s), {models} model(s) but these have no mesh assigned: {string.Join(", ", empty)}";
            return $"{actors} actor(s), {models} model(s)";
        }

        /// <summary>Finishes a prefab spawn: remember the asset name (`my spawnedFrom`), give
        /// every actor in the prefab its event sheet (so attachments run `when me appears`),
        /// then give the root a name that does not collide with another spawn.</summary>
        private static void SpawnedInstance(EventContext context, Actor instance, string source)
        {
            context.Runtime.MarkSpawnedRoot(instance, source, SaveSpawned.KindPrefab);
            EventsManager.Instance?.AttachSpawnedTree(instance);
            UniqueInstanceName(context, instance);
        }

        /// <summary>Renames a spawned root to the first free name ("Hero", "Hero 2", …) so
        /// several copies of one prefab stay individually targetable. The sheet has already
        /// been attached under the source name, so messages/name lookups keep working.</summary>
        private static void UniqueInstanceName(EventContext context, Actor instance)
        {
            if (instance == null)
                return;
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (object obj in context.Runtime.World.Actors())
            {
                if (!(obj is Actor actor) || actor == null || ReferenceEquals(actor, instance))
                    continue;
                if (!string.IsNullOrEmpty(actor.Name))
                    taken.Add(actor.Name);
            }
            string unique = SpawnNames.Unique(instance.Name, name => taken.Contains(name));
            if (!string.Equals(unique, instance.Name, StringComparison.Ordinal))
                instance.Name = unique;
        }

        /// <summary>Finds an imported <see cref="Prefab"/> by name, ignoring folder, extension
        /// and case (the same rules as `play sound`).</summary>
        private static Prefab LoadPrefabAsset(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            Prefab prefab = null;
            if (name.Contains("/") || name.Contains("\\") || name.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                prefab = Content.Load<Prefab>(name);
            if (prefab != null)
                return prefab;
            foreach (var id in Content.GetAllAssetsByType(typeof(Prefab)))
            {
                if (!Content.GetAssetInfo(id, out AssetInfo info))
                    continue;
                if (System.IO.Path.GetFileNameWithoutExtension(info.Path).Equals(name, StringComparison.OrdinalIgnoreCase))
                    return Content.Load<Prefab>(info.Path);
            }
            return null;
        }

        private static void SpawnScene(EventContext context, ActionSpec spec)
        {
            if (!TryFindSceneId(spec.Thing, out Guid id))
            {
                WarnOnce($"I couldn't find a scene named \u201C{spec.Thing}\u201D. Scenes: {SceneNames()}.");
                return;
            }

            // One instance per scene name: loading the same scene twice would leave two
            // scenes with the same name, so say so instead of moving the one already there.
            if (SceneLoadedAs(spec.Thing, id) != null)
            {
                WarnOnce($"The scene \u201C{spec.Thing}\u201D is already loaded, so there is no new copy to place.");
                return;
            }

            // Level.LoadScene is ADDITIVE: it keeps every loaded scene and adds this one.
            // (Only `load scene` / `restart scene` unload the others first.)
            Scene loaded = LoadSceneAdditive(id);
            if (loaded == null)
            {
                WarnOnce($"I couldn't find the scene \u201C{spec.Thing}\u201D after loading it, so its actors stay at their authored positions.");
                return;
            }

            // Move ONLY this scene's root actors to the spot, relative to where the scene
            // was authored — never the actors that were already in the level.
            Actor spawnAt = ResolveThing(context, spec.To) as Actor;
            if (spawnAt != null)
            {
                Vector3 delta = spawnAt.Position - loaded.Position;
                foreach (Actor child in loaded.Children)
                    if (child != null)
                        child.Position += delta;
            }

            // Fresh actors were not swept at scene start: mark and attach their sheets now, so
            // the hero (and a weapon child) runs its own `when me appears`.
            FinishLoadedScene(context, loaded, spec.Thing, sceneStarts: true);
        }

        /// <summary>Tags an instanced scene's whole actor tree with `my spawnedFrom`.</summary>
        private static void MarkSpawnedTree(EventRuntime runtime, Actor actor, string source)
        {
            if (actor == null)
                return;
            runtime.MarkSpawned(actor, source);
            foreach (Actor child in actor.Children)
                MarkSpawnedTree(runtime, child, source);
        }

    }
}
