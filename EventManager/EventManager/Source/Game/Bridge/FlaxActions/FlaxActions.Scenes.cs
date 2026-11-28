using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>Replaces every loaded scene with one scene. Kept synchronous on purpose:
        /// <c>Level.ChangeSceneAsync</c> is background work, which would move `when scene
        /// starts` (and the actor sheets it triggers) to a later frame.</summary>
        private static void ReplaceScene(Guid sceneId)
        {
            // Unload all currently loaded scenes so the new one replaces them
            foreach (var scene in Level.Scenes)
            {
                if (scene == null)
                    continue;
                if (!Level.UnloadScene(scene.ID))
                    Debug.LogWarning($"I couldn't unload the scene \u201C{scene.Name}\u201D while switching scenes.");
            }
            Level.LoadScene(sceneId);
        }

        /// <summary>Resolves a scene name to its asset id, ignoring folder, extension and case:
        /// loaded scenes first, then the imported content database, then raw <c>.scene</c> files.
        /// Every scene word shares it, so they all resolve and report names the same way.</summary>
        private static bool TryFindSceneId(string name, out Guid id)
        {
            id = Guid.Empty;
            if (string.IsNullOrEmpty(name))
                return false;

            // 1. Already loaded (in memory).
            foreach (var scene in Level.Scenes)
                if (scene != null && scene.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    id = scene.ID;
                    return true;
                }

            // 2. Imported content database.
            foreach (var assetId in Content.GetAllAssetsByType(typeof(Scene)))
            {
                if (!Content.GetAssetInfo(assetId, out AssetInfo info))
                    continue;
                if (System.IO.Path.GetFileNameWithoutExtension(info.Path).Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    id = assetId;
                    return true;
                }
            }

            // 3. Raw .scene files the content database hasn't indexed.
            string contentDir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Content");
            if (System.IO.Directory.Exists(contentDir))
            {
                foreach (var file in System.IO.Directory.GetFiles(contentDir, "*.scene", System.IO.SearchOption.AllDirectories))
                {
                    if (!System.IO.Path.GetFileNameWithoutExtension(file).Equals(name, StringComparison.OrdinalIgnoreCase))
                        continue;
                    string contentPath = "Content/" + file.Substring(contentDir.Length + 1).Replace('\\', '/');
                    var sceneAsset = Content.Load<SceneAsset>(contentPath, 0);
                    if (sceneAsset != null)
                    {
                        id = sceneAsset.ID;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// <c>next level</c> (Task 16 Part G): loads the scene the level order named. The
        /// scene replacement path is the same one `load scene` uses.
        /// </summary>
        public static bool LoadLevel(string name)
        {
            return LoadSceneByName(name);
        }

        /// <summary>
        /// The scene section of a save (Task 30 Part B): the level that is playing and the scenes
        /// added on top of it, in load order. Flax knows the loaded set; the runtime fills in the
        /// level name and number from the globals.
        /// </summary>
        public static SaveScene CaptureSaveScene()
        {
            var scene = new SaveScene();
            foreach (Scene loaded in Level.Scenes)
            {
                if (loaded == null)
                    continue;
                string name = SceneNameForSave(loaded);
                if (string.IsNullOrEmpty(name))
                    continue;
                if (scene.Name.Length == 0)
                    scene.Name = name;
                else
                    scene.Additive.Add(name);
            }
            return scene;
        }

        /// <summary>The name a later `load scene` can resolve: the asset's file name when the
        /// content database knows the scene, else the scene's own root name (a copied scene keeps
        /// the old root name).</summary>
        private static string SceneNameForSave(Scene scene)
        {
            if (scene == null)
                return "";
            if (Content.GetAssetInfo(scene.ID, out AssetInfo info) && !string.IsNullOrEmpty(info.Path))
                return System.IO.Path.GetFileNameWithoutExtension(info.Path);
            return scene.Name ?? "";
        }

        /// <summary>
        /// <c>load game</c> (Task 30 Part B): loads one saved overlay on top of the level with its
        /// sheets attached and `when scene starts` pushed, exactly like `add scene`. Returns false
        /// only when the scene isn't in the project; an overlay that is already loaded counts as
        /// restored.
        /// </summary>
        public static bool AddSavedScene(string name)
        {
            EventRuntime runtime = EventsManager.Instance?.Runtime;
            if (runtime == null)
                return false;
            if (!TryFindSceneId(name, out Guid id))
            {
                WarnOnce($"The save expects the scene \u201C{name}\u201D on top of its level, but I couldn't find it. Scenes: {SceneNames()}.");
                return false;
            }
            if (SceneLoadedAs(name, id) != null)
                return true;
            Scene loaded = LoadSceneAdditive(id);
            if (loaded == null)
                return false;
            var context = new EventContext { Runtime = runtime };
            FinishLoadedScene(context, loaded, name, sceneStarts: true);
            return true;
        }

        /// <summary>
        /// The engine half of one actor record (Task 30 Part C): world position, orientation and
        /// scale exactly as the transform serializes them. The runtime cannot read these, so the
        /// bridge passes this method to <see cref="SaveSnapshot.Capture"/>.
        /// </summary>
        public static SaveTransform CaptureSaveTransform(object actor)
        {
            var saved = new SaveTransform();
            if (actor is not Actor subject)
                return saved;
            Vector3 position = subject.Position;
            Quaternion orientation = subject.Orientation;
            Vector3 scale = subject.Scale;
            saved.Position = new SaveVector { X = position.X, Y = position.Y, Z = position.Z };
            saved.Orientation = new SaveQuaternion
            {
                X = orientation.X,
                Y = orientation.Y,
                Z = orientation.Z,
                W = orientation.W,
            };
            saved.Scale = new SaveVector { X = scale.X, Y = scale.Y, Z = scale.Z };
            return saved;
        }

        /// <summary>Whether the actor is active in the scene, for the save's `active` flag.</summary>
        public static bool CaptureSaveActive(object actor)
        {
            return actor is Actor subject ? subject.IsActive : true;
        }

        /// <summary>The live actor a saved name refers to, or null. Flax's lookup is case-sensitive,
        /// and a save writes the exact runtime name, so no normalizing is wanted here.</summary>
        public static object FindSaveActor(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            return Level.FindActor(name);
        }

        /// <summary>
        /// Puts a saved actor back (Task 30 Part C) through the same warp `teleport` uses: any
        /// move or push that could drag it away is cancelled and a dynamic body is stopped before
        /// the world transform is written, so a restored actor stays where the save put it.
        /// </summary>
        public static void ApplySaveTransform(object actor, SaveTransform saved)
        {
            if (actor is not Actor subject || saved == null)
                return;
            SaveVector position = saved.Position ?? new SaveVector();
            TeleportSubject(subject, new Vector3((float)position.X, (float)position.Y, (float)position.Z));
            SaveQuaternion orientation = saved.Orientation ?? new SaveQuaternion();
            subject.Orientation = new Quaternion(
                (float)orientation.X, (float)orientation.Y,
                (float)orientation.Z, (float)orientation.W);
            SaveVector scale = saved.Scale ?? SaveVector.One;
            subject.Scale = new Vector3((float)scale.X, (float)scale.Y, (float)scale.Z);
        }

        /// <summary>Restores a saved actor's active flag; a hidden actor stays hidden after a load.</summary>
        public static void ApplySaveActive(object actor, bool active)
        {
            if (actor is Actor subject)
                subject.IsActive = active;
        }

        /// <summary>
        /// The parent actor's name for a spawned root, or "" when it sits at the scene root
        /// (Task 30 Part D). Flax makes every scene an actor at the top of its tree, so a parent
        /// that is a scene means "no parent"; only a real actor parent is worth saving.
        /// </summary>
        public static string CaptureSaveParent(object actor)
        {
            if (actor is not Actor subject)
                return "";
            Actor parent = subject.Parent;
            if (parent == null || parent is Scene)
                return "";
            return parent.Name ?? "";
        }

        /// <summary>
        /// The engine half of one spawned record (Task 30 Part D): loads the prefab asset or
        /// clones the template actor and returns the new root, or null when the source is gone.
        /// The saved transform is not written here — <see cref="SaveSpawns.Restore"/> does that
        /// after every root exists and has its parent, so parenting cannot move it afterwards.
        /// </summary>
        public static object CreateSavedSpawned(SaveSpawned saved)
        {
            if (saved == null)
                return null;
            string kind = (saved.Kind ?? "").Trim().ToLowerInvariant();
            if (kind == SaveSpawned.KindPrefab)
            {
                Prefab prefab = LoadPrefabAsset(saved.Source);
                if (prefab == null)
                    return null;
                return PrefabManager.SpawnPrefab(prefab, Vector3.Zero, Quaternion.Identity);
            }
            if (kind == SaveSpawned.KindClone)
            {
                Actor template = Level.FindActor(saved.Source);
                if (template == null)
                    return null;
                var clone = template.Clone();
                clone.IsActive = true;
                Level.SpawnActor(clone);
                return clone;
            }
            return null;
        }

        /// <summary>
        /// Finishes a recreated spawned root (Task 30 Part D): keeps the saved name verbatim,
        /// because that is the key the actor records use, then gives it its sheet tree. The
        /// spawn naming already made the name unique in the run, so it is not re-run here.
        /// </summary>
        public static void FinishSavedSpawned(object actor, SaveSpawned saved)
        {
            if (actor is not Actor subject || saved == null)
                return;
            if (!string.IsNullOrEmpty(saved.Name))
                subject.Name = saved.Name;
            string kind = (saved.Kind ?? "").Trim();
            if (string.Equals(kind, SaveSpawned.KindPrefab, StringComparison.OrdinalIgnoreCase))
                EventsManager.Instance?.AttachSpawnedTree(subject);
            else
                EventsManager.Instance?.AttachSpawnedActor(subject);
        }

        /// <summary>Puts a restored spawned root under its saved parent (Task 30 Part D).</summary>
        public static void SetSaveParent(object actor, object parent)
        {
            if (actor is Actor child && parent is Actor parentActor)
                child.Parent = parentActor;
        }

        /// <summary>
        /// The scene names that make up the level order `next level` walks. Flax 1.13 has no
        /// runtime access to the editor's build list, so this is every scene the content
        /// database knows (plus raw <c>.scene</c> files), de-duplicated and sorted — a stable
        /// order, and the loaded scene is always in it.
        /// </summary>
        public static List<string> KnownSceneNames()
        {
            var names = new List<string>();
            foreach (var scene in Level.Scenes)
                if (scene != null && !names.Contains(scene.Name))
                    names.Add(scene.Name);
            foreach (var id in Content.GetAllAssetsByType(typeof(Scene)))
            {
                if (!Content.GetAssetInfo(id, out AssetInfo info))
                    continue;
                string name = System.IO.Path.GetFileNameWithoutExtension(info.Path);
                if (!names.Contains(name))
                    names.Add(name);
            }
            string contentDir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Content");
            if (System.IO.Directory.Exists(contentDir))
            {
                foreach (var file in System.IO.Directory.GetFiles(contentDir, "*.scene", System.IO.SearchOption.AllDirectories))
                {
                    string name = System.IO.Path.GetFileNameWithoutExtension(file);
                    if (!names.Contains(name))
                        names.Add(name);
                }
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        private static bool LoadSceneByName(string name)
        {
            if (!TryFindSceneId(name, out Guid id))
            {
                WarnOnce($"I couldn't find a scene named \u201C{name}\u201D. Scenes: {SceneNames()}.");
                return false;
            }
            ReplaceScene(id);
            return true;
        }

        /// <summary><c>add scene "HUD"</c> — loads a scene <b>on top of</b> the current one and
        /// leaves everything already in the level where it is. The overlay word (`load scene`
        /// is the replace one).</summary>
        private static void AddScene(EventContext context, ActionSpec spec)
        {
            if (!TryFindSceneId(spec.Thing, out Guid id))
            {
                WarnOnce($"I couldn't find a scene named \u201C{spec.Thing}\u201D. Scenes: {SceneNames()}.");
                return;
            }
            if (SceneLoadedAs(spec.Thing, id) != null)
            {
                WarnOnce($"The scene \u201C{spec.Thing}\u201D is already loaded \u2014 unload scene \u201C{spec.Thing}\u201D first to add a fresh copy.");
                return;
            }
            Scene loaded = LoadSceneAdditive(id);
            if (loaded == null)
            {
                WarnOnce($"I loaded \u201C{spec.Thing}\u201D but couldn't find the new scene, so its events won't run.");
                return;
            }
            FinishLoadedScene(context, loaded, spec.Thing, sceneStarts: true);
        }

        /// <summary><c>unload scene "HUD"</c> — removes one loaded scene (close an overlay).
        /// Never unloads the last scene: that would leave an empty world.</summary>
        private static void UnloadScene(EventContext context, ActionSpec spec)
        {
            Debug.LogWarning($"Event sheet: unloading “{spec.Thing}” — currently loaded: {LoadedSceneNames()}.");
            // A scene's internal root name can differ from its file name (a copied scene keeps
            // the old root name), so resolve the asset id too and match either.
            TryFindSceneId(spec.Thing, out Guid targetId);
            Scene target = SceneLoadedAs(spec.Thing, targetId);
            if (target == null)
            {
                WarnOnce($"I couldn't find a loaded scene named \u201C{spec.Thing}\u201D to unload. Loaded scenes: {LoadedSceneNames()}.");
                return;
            }
            if (Level.Scenes.Length <= 1)
            {
                WarnOnce($"\u201C{spec.Thing}\u201D is the only loaded scene \u2014 unloading it would leave nothing to play. Use load scene to switch instead.");
                return;
            }
            if (!Level.UnloadScene(target))
            {
                WarnOnce($"I couldn't unload the scene \u201C{spec.Thing}\u201D.");
                return;
            }
            Debug.LogWarning($"Event sheet: unloaded scene \u201C{target.Name}\u201D. Still loaded: {LoadedSceneNames()}.");
        }

        /// <summary>The loaded scene matching a name (or an asset id when one is given), or null.</summary>
        private static Scene SceneLoadedAs(string name, Guid id)
        {
            string wanted = System.IO.Path.GetFileNameWithoutExtension(name ?? "");
            foreach (var scene in Level.Scenes)
            {
                if (scene == null)
                    continue;
                if (id != Guid.Empty && scene.ID == id)
                    return scene;
                if (scene.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                    scene.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase))
                    return scene;
            }
            return null;
        }

        /// <summary>Loads a scene on top of the loaded ones and returns the new scene, matched by
        /// diffing the loaded set (falling back to the asset id).</summary>
        private static Scene LoadSceneAdditive(Guid id)
        {
            var before = new HashSet<Guid>();
            foreach (var scene in Level.Scenes)
                if (scene != null)
                    before.Add(scene.ID);
            Level.LoadScene(id);   // additive: keeps every loaded scene
            foreach (var scene in Level.Scenes)
                if (scene != null && !before.Contains(scene.ID))
                    return scene;
            return Level.FindScene(id);
        }

        /// <summary>Gives a freshly loaded scene's actors their event sheets and their
        /// `my spawnedFrom` marker, and (when asked) pushes `when scene starts` to just those
        /// sheets — the manager's own scene-start pass already ran for the old scenes.</summary>
        private static void FinishLoadedScene(EventContext context, Scene scene, string source, bool sceneStarts)
        {
            var actors = new List<object>();
            foreach (Actor child in scene.Children)
            {
                MarkSpawnedTree(context.Runtime, child, source);
                EventsManager.Instance?.AttachSpawnedTree(child);
                CollectTree(child, actors);
            }
            if (sceneStarts)
                context.Runtime.SceneStartedFor(actors);
        }

        private static void CollectTree(Actor actor, List<object> actors)
        {
            if (actor == null)
                return;
            actors.Add(actor);
            foreach (Actor child in actor.Children)
                CollectTree(child, actors);
        }

        private static string LoadedSceneNames()
        {
            var names = new List<string>();
            foreach (var scene in Level.Scenes)
                if (scene != null)
                    names.Add(scene.Name);
            return names.Count == 0 ? "(none)" : string.Join(", ", names);
        }

        private static string SceneNames()
        {
            var names = new List<string>();
            foreach (var scene in Level.Scenes)
                if (scene != null)
                    names.Add(scene.Name);
            foreach (var id in Content.GetAllAssetsByType(typeof(Scene)))
                if (Content.GetAssetInfo(id, out AssetInfo info))
                    names.Add(System.IO.Path.GetFileNameWithoutExtension(info.Path));
            return names.Count == 0 ? "(none)" : string.Join(", ", names);
        }

    }
}
