using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>Play an animation once by name on the actor's <see cref="FlaxEngine.AnimatedModel"/>.</summary>
        private static void PlayAnim(EventContext context, ActionSpec spec) => StartAnim(context, spec, false);

        /// <summary>Loop an animation by name on the actor's <see cref="FlaxEngine.AnimatedModel"/>.</summary>
        private static void LoopAnim(EventContext context, ActionSpec spec) => StartAnim(context, spec, true);

        /// <summary>
        /// Starts a clip on the actor's model. Flax 1.13 has no PlayState, so a virtual Anim
        /// Graph holding exactly this clip is created and assigned (the BGE "Action" idea).
        /// </summary>
        private static void StartAnim(EventContext context, ActionSpec spec, bool loop)
        {
            if (spec.UpperBody)
            {
                StartUpperBody(context, spec, loop);
                return;
            }

            string word = loop ? "loop anim" : "play anim";
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce($"\u201C{word} \u201C{spec.Thing}\u201D\u201D needs to run on an actor's sheet — the global Game sheet has no model to animate.");
                return;
            }
            var model = ModelOf(me);
            if (model == null)
            {
                WarnOnce($"\u201C{word} \u201C{spec.Thing}\u201D\u201D needs an AnimatedModel on \u201C{me.Name}\u201D.");
                return;
            }
            if (model.SkinnedModel == null)
            {
                WarnOnce($"\u201C{word} \u201C{spec.Thing}\u201D\u201D needs a SkinnedModel assigned on \u201C{me.Name}\u201D.");
                return;
            }

            Animation anim = LoadAnimation(spec.Thing);
            if (anim == null)
            {
                WarnOnce($"I don't know the anim \u201C{spec.Thing}\u201D. This project has: {AvailableAnimNames()}.");
                return;
            }

            string clip = AssetNames.Key(spec.Thing);
            AnimStates.TryGetValue(me, out AnimState state);

            bool sameClip = state != null && state.Clip == clip;
            bool stillPlaying = state != null && (!state.OneShot || Time.GameTime < state.EndTime);
            if (sameClip && stillPlaying)
                return; // held triggers call this every tick — never restart mid-clip

            var graph = Content.CreateVirtualAsset<AnimationGraph>();
            if (graph == null)
            {
                WarnOnce($"Could not create an animation graph for \u201C{spec.Thing}\u201D on \u201C{me.Name}\u201D.");
                return;
            }
            if (graph.InitAsAnimation(model.SkinnedModel, anim, loop, false))
            {
                // Docs: true means "failed".
                FlaxEngine.Object.Destroy(graph);
                WarnOnce($"Could not play \u201C{spec.Thing}\u201D on \u201C{me.Name}\u201D — the clip and the skinned model may use different skeletons.");
                return;
            }

            // Task 33 Part A: the speed is the actor's, not the clip's, and Flax applies
            // UpdateSpeed to the running graph live — no rebuild, no restart, no pop.
            float speed = AnimSpeedOf(me);
            model.UpdateSpeed = speed;
            model.AnimationGraph = graph;
            if (state?.PreviousGraph != null)
                FlaxEngine.Object.Destroy(state.PreviousGraph); // keep only two graphs alive

            AnimStates[me] = new AnimState
            {
                Clip = clip,
                Name = spec.Thing.Trim(),
                Loop = loop,
                OneShot = !loop,
                EndTime = loop ? double.MaxValue : AnimPlayback.EndTime(Time.GameTime, anim.Length, speed),
                StartTime = Time.GameTime,
                Length = anim.Length,
                Play = ++AnimPlayCounter,
                Graph = graph,
                PreviousGraph = state?.Graph,
                PreviousClip = state?.Clip,
                PreviousName = state?.Name,
                PreviousLoop = state?.Loop ?? true,
            };

            // `when anim "<name>" starts` (Task 33 Part E): this is a real play, not the early
            // return above, so the enter edge fires exactly once per play.
            EventsManager.Instance?.HandleAnimStart(me, spec.Thing.Trim());
        }

        /// <summary>
        /// <c>play anim "&lt;name&gt;" upper body</c> / <c>loop anim "&lt;name&gt;" upper body</c>
        /// (Task 33 Part C): the clip is played into the base Anim Graph's <c>UpperBody</c> Animation
        /// Slot, which the author wired into the Pose B side of a Blend With Mask node. The mask
        /// keeps the hips and legs on the locomotion pose, so a shooting clip never stops the walk.
        /// This must never go through <see cref="AnimationGraph.InitAsAnimation"/>, which replaces the
        /// whole pose — the exact bug the layer exists to fix — so a model without an authored base
        /// graph gets a warning and nothing else.
        /// </summary>
        private static void StartUpperBody(EventContext context, ActionSpec spec, bool loop)
        {
            string word = loop ? "loop anim" : "play anim";
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce($"\u201C{word} \u201C{spec.Thing}\u201D upper body\u201D needs to run on an actor's sheet — the global Game sheet has no model to animate.");
                return;
            }
            var model = ModelOf(me);
            if (model == null)
            {
                WarnOnce($"\u201C{word} \u201C{spec.Thing}\u201D upper body\u201D needs an AnimatedModel on \u201C{me.Name}\u201D.");
                return;
            }
            if (model.AnimationGraph == null ||
                (AnimStates.TryGetValue(me, out AnimState body) && body.Graph != null && body.Graph == model.AnimationGraph))
            {
                WarnOnce($"\u201C{word} \u201C{spec.Thing}\u201D upper body\u201D needs \u201C{me.Name}\u201D to have a base Anim Graph with an " +
                    "Animation Slot named \u201CUpperBody\u201D behind a Blend With Mask node (plus a SkeletonMask) — " +
                    "the bridge cannot build one, and a single-clip graph would replace the legs too.");
                return;
            }

            Animation anim = LoadAnimation(spec.Thing);
            if (anim == null)
            {
                WarnOnce($"I don't know the anim \u201C{spec.Thing}\u201D. This project has: {AvailableAnimNames()}.");
                return;
            }

            string clip = AssetNames.Key(spec.Thing);
            if (UpperStates.TryGetValue(me, out UpperState playing) && playing.Clip == clip &&
                (!playing.OneShot || Time.GameTime < playing.EndTime))
                return; // held triggers call this every tick — never restart mid-clip

            // The speed lives on the model (Task 33 Part A), and Flax scales the whole graph with
            // it — slots included — so the slot is asked for 1x instead of applying the actor's
            // speed a second time.
            model.UpdateSpeed = AnimSpeedOf(me);
            model.PlaySlotAnimation(UpperBodySlot, anim, 1f, UpperBodyBlend, UpperBodyBlend, loop ? -1 : 0);

            UpperStates[me] = new UpperState
            {
                Clip = clip,
                Name = spec.Thing.Trim(),
                OneShot = !loop,
                EndTime = loop ? double.MaxValue : AnimPlayback.EndTime(Time.GameTime, anim.Length, AnimSpeedOf(me)),
                StartTime = Time.GameTime,
                Length = anim.Length,
                Play = ++AnimPlayCounter,
            };

            // A layered play is a play too: `when anim "Shoot" starts` answers it (and `ends` already does).
            EventsManager.Instance?.HandleAnimStart(me, spec.Thing.Trim());
        }

        /// <summary>
        /// <c>stop anim upper body</c> (Task 33 Part C): clears the slot, so the mask blends the
        /// upper body back onto the locomotion pose. The full-body clip and its graph are untouched.
        /// </summary>
        private static void StopUpperBody(EventContext context)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cstop anim upper body\u201D needs to run on an actor's sheet — the global Game sheet has no model to animate.");
                return;
            }
            var model = ModelOf(me);
            if (model == null)
                return;
            if (model.AnimationGraph != null)
                model.StopSlotAnimation(UpperBodySlot);
            UpperStates.Remove(me);
        }

        /// <summary>
        /// <c>set anim speed to &lt;n&gt;</c> (Task 33 Part A): the acting actor's playback speed. It lives for
        /// the actor, not the clip, so a new clip inherits it, and it is written to Flax's
        /// <see cref="AnimatedModel.UpdateSpeed"/> — a live delta-time scale, so the running clip
        /// changes speed instead of restarting.
        /// </summary>
        private static void SetAnimSpeed(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cset anim speed\u201D needs to run on an actor's sheet — the global Game sheet has no model to animate.");
                return;
            }

            double asked = ResolveNumber(context, spec);
            float speed = AnimPlayback.ClampSpeed(asked);
            if (Math.Abs(asked - speed) > 1e-6)
                WarnOnce($"\u201Cset anim speed to {asked}\u201D is outside {AnimPlayback.MinSpeed}\u2013{AnimPlayback.MaxSpeed} — using {speed}.");

            float previous = AnimSpeedOf(me);
            AnimSpeeds[me] = speed;

            var model = ModelOf(me);
            if (model != null)
                model.UpdateSpeed = speed;

            // A running one-shot counted its end at the old speed, so `when anim ... ends` would
            // fire early or late: re-time what is left of the clip.
            if (AnimStates.TryGetValue(me, out AnimState state) && state.Length > 0)
            {
                if (state.OneShot)
                    state.EndTime = AnimPlayback.RetimedEnd(Time.GameTime, state.StartTime, state.Length, previous, speed);
                // `when anim ... reaches <n>%` reads progress from the same anchor, so move the
                // anchor too: the time already played at the old speed still counts and the percent
                // continues instead of jumping (or rewinding) at the speed change.
                state.StartTime = AnimPlayback.ReanchoredStart(Time.GameTime, state.StartTime, state.Length,
                    previous, speed);
            }

            // A layered play counts its end and its percent the same way, so `when anim ... ends`
            // and `when anim ... reaches <n>%` keep matching the picture instead of the old speed.
            if (UpperStates.TryGetValue(me, out UpperState upper) && upper.Length > 0)
            {
                if (upper.OneShot)
                    upper.EndTime = AnimPlayback.RetimedEnd(Time.GameTime, upper.StartTime, upper.Length, previous, speed);
                upper.StartTime = AnimPlayback.ReanchoredStart(Time.GameTime, upper.StartTime, upper.Length,
                    previous, speed);
            }
        }

        /// <summary>
        /// <c>set root motion on</c> / <c>off</c> (Task 33 Part D). Root motion belongs to the
        /// locomotion clip only: the layered slot never feeds it, and the bridge's own single-clip
        /// graphs are built with it ignored, because there the clip is the whole pose and the sheet's
        /// <c>move</c> / <c>goto</c> already owns the transform. On an authored base graph the one thing
        /// this word can do at runtime is point <see cref="FlaxEngine.AnimatedModel.RootMotionTarget"/> at
        /// the sheet's actor, once — without a target Flax applies the motion to the model itself, which
        /// is usually a child of that actor. Whether the graph extracts motion at all is authored
        /// content: Flax exposes the mode only as a build flag.
        /// </summary>
        private static void SetRootMotion(EventContext context, ActionSpec spec)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cset root motion\u201D needs to run on an actor's sheet — the global Game sheet has no model to animate.");
                return;
            }
            var model = ModelOf(me);
            if (model == null)
            {
                WarnOnce($"\u201Cset root motion\u201D needs an AnimatedModel on \u201C{me.Name}\u201D.");
                return;
            }

            // A graph the bridge created is one of its single-clip ones; anything else is authored.
            bool bridgeGraph = AnimStates.TryGetValue(me, out AnimState state) &&
                (state.Graph == model.AnimationGraph || state.PreviousGraph == model.AnimationGraph);
            switch (RootMotion.OutcomeFor(model.AnimationGraph != null, bridgeGraph))
            {
                case RootMotion.Outcome.NoGraph:
                    WarnOnce($"\u201Cset root motion\u201D needs an animation on \u201C{me.Name}\u201D first — there is no Anim Graph to extract motion from.");
                    return;
                case RootMotion.Outcome.FallbackIgnores:
                    WarnOnce("\u201Cset root motion\u201D needs an authored base Anim Graph with root motion enabled: the bridge's " +
                        "single-clip graphs always ignore it (their clip is the whole pose and `move` / `goto` owns the transform), " +
                        "so this clip will not move the actor.");
                    return;
            }

            if (!spec.RootMotionOn)
            {
                WarnOnce("\u201Cset root motion off\u201D cannot disable an authored graph's own root motion — Flax exposes the mode " +
                    "only when a graph is built, so turn extraction off in the graph (or gate it with a graph parameter) instead.");
                return;
            }

            // Authored graph: aim the extracted motion at the sheet's actor, once.
            if (model.RootMotionTarget == null)
                model.RootMotionTarget = me;
        }

        /// <summary>
        /// The clip an actor is playing right now, how far through it playback has got (0–1, or past
        /// 1 after a loop's first pass) and this play's token (Task 33 Part B). False when the actor
        /// is not playing that clip, so `when anim "Walk" reaches 50%` never fires from a stale clip.
        /// </summary>
        public static bool TryGetAnimProgress(object key, string clip, out double progress, out int play)
        {
            progress = 0;
            play = 0;
            if (!(key is Actor actor))
                return false;
            AnimStates.TryGetValue(actor, out AnimState state);
            UpperStates.TryGetValue(actor, out UpperState upper);
            // A layered clip has no whole-body state, so the poll falls back to the slot's clock —
            // `play anim "Swing" upper body` can time its hit off the clip like any other attack.
            if (!AnimPlayback.PickForPercent(AssetNames.Key(clip), state?.Clip, state?.Length ?? 0,
                    upper?.Clip, upper?.Length ?? 0, out bool useUpper))
                return false;

            double start = useUpper ? upper.StartTime : state.StartTime;
            double length = useUpper ? upper.Length : state.Length;
            bool loop = useUpper ? !upper.OneShot : state.Loop;
            progress = AnimPlayback.Progress(Time.GameTime, start, length, AnimSpeedOf(actor), loop);
            // The per-play token comes from whichever play answered, so a restart re-arms the edge.
            play = useUpper ? upper.Play : state.Play;
            return true;
        }

        /// <summary>The clip name an actor is playing, as it was written in the event (empty when none).</summary>
        public static string AnimNameOf(object key)
        {
            return key is Actor actor && AnimStates.TryGetValue(actor, out AnimState state)
                ? state.Name
                : "";
        }

        /// <summary>
        /// The sheet actor a model belongs to: an animation event hands us the
        /// <see cref="FlaxEngine.AnimatedModel"/>, which is often a child of the actor the sheet runs
        /// on. The tracked play's actor wins; otherwise the model itself.
        /// </summary>
        public static Actor OwnerActorOf(FlaxEngine.AnimatedModel model)
        {
            if (model == null)
                return null;
            for (Actor node = model; node != null && !(node is Scene); node = node.Parent)
                if (AnimStates.ContainsKey(node))
                    return node;
            return model;
        }

        /// <summary>The actor's animation speed, or <see cref="AnimPlayback.DefaultSpeed"/>.</summary>
        private static float AnimSpeedOf(Actor actor)
            => actor != null && AnimSpeeds.TryGetValue(actor, out float speed)
                ? speed
                : AnimPlayback.DefaultSpeed;

        /// <summary>Stop the current animation and restore the previous one.</summary>
        private static void StopAnim(EventContext context, ActionSpec spec)
        {
            if (spec.UpperBody)
            {
                StopUpperBody(context);
                return;
            }

            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Cstop anim\u201D needs to run on an actor's sheet — the global Game sheet has no model to animate.");
                return;
            }
            var model = ModelOf(me);
            if (model == null)
                return;

            // The slot lives on the graph this is about to replace, so nothing is layered any more.
            UpperStates.Remove(me);
            AnimStates.TryGetValue(me, out AnimState state);
            if (state == null)
            {
                model.AnimationGraph = null; // nothing tracked: go to bind pose
                return;
            }

            if (state.PreviousGraph != null)
            {
                model.AnimationGraph = state.PreviousGraph;
                if (state.Graph != null)
                    FlaxEngine.Object.Destroy(state.Graph);
                AnimStates[me] = new AnimState
                {
                    Clip = state.PreviousClip ?? "",
                    Name = state.PreviousName ?? "",
                    Loop = state.PreviousLoop,
                    OneShot = false,
                    EndTime = double.MaxValue,
                    StartTime = Time.GameTime,
                    Length = 0,
                    Play = ++AnimPlayCounter,
                    Graph = state.PreviousGraph,
                };
                return;
            }

            model.AnimationGraph = null;
            if (state.Graph != null)
                FlaxEngine.Object.Destroy(state.Graph);
            AnimStates.Remove(me);
        }

        /// <summary>
        /// The model to animate: the sheet may sit on the AnimatedModel itself (FindActor only
        /// looks at children), or on a parent actor with the model somewhere underneath.
        /// </summary>
        private static FlaxEngine.AnimatedModel ModelOf(Actor actor)
        {
            if (actor == null)
                return null;
            return actor as FlaxEngine.AnimatedModel ?? actor.FindActor<FlaxEngine.AnimatedModel>();
        }

        public static void ClearActor(object actor)
        {
            if (actor == null) return;
            if (actor is Actor body)
            {
                CharacterMotions.Remove(body);
                JumpingCharacters.Remove(body);
                ScriptedJumps.Remove(body);
                Climbs.Remove(body);
                AnimSpeeds.Remove(body);
            }
            if (AnimStates.TryGetValue(actor, out AnimState state))
            {
                if (state.Graph != null)
                    FlaxEngine.Object.Destroy(state.Graph);
                if (state.PreviousGraph != null)
                    FlaxEngine.Object.Destroy(state.PreviousGraph);
                AnimStates.Remove(actor);
            }
            ParticleStates.Remove(actor);
            // A destroyed actor's committed chase side must not outlive it in the steering table.
            EventsManager.Instance?.Runtime?.Steering.Clear(actor);
        }

        /// <summary>Animation asset key/alias to asset id, built from the registry once per play session.</summary>
        private static Dictionary<string, Guid> AnimIndex()
        {
            if (AnimIndexCache != null)
                return AnimIndexCache;

            var index = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            var full = new List<string>();
            foreach (Guid id in Content.GetAllAssetsByType(typeof(Animation)))
            {
                if (!Content.GetAssetInfo(id, out AssetInfo info))
                    continue;
                string key = AssetNames.Key(info.Path);
                if (key.Length == 0)
                    continue;
                if (!full.Contains(key))
                    full.Add(key);
                foreach (string alias in AssetNames.Suffixes(key))
                {
                    if (alias.Length == 0 || index.ContainsKey(alias))
                        continue; // first asset wins
                    index[alias] = id;
                }
            }

            AnimIndexCache = index;
            AnimFullNames = full;
            return index;
        }

        /// <summary>Resolves a clip by name, ignoring folder, extension and the character prefix.</summary>
        private static Animation LoadAnimation(string name)
        {
            return AnimIndex().TryGetValue(AssetNames.Key(name), out Guid id)
                ? Content.Load<Animation>(id)
                : null;
        }

        private static string AvailableAnimNames()
        {
            AnimIndex();
            var names = new List<string>(AnimFullNames);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names.Count == 0 ? "(none)" : string.Join(", ", names);
        }

    }
}
