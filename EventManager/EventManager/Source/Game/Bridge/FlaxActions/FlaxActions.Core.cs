using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        public static void WarnOnce(string message)
        {
            if (WarnedOnce.Add(message))
                Debug.LogWarning(message);
        }

        /// <summary>
        /// Shows or hides an actor's models for fog of war (Task 18 Part F). Only rendering
        /// changes: the actor stays active, so its event sheet and triggers keep running.
        /// </summary>
        public static void SetFogVisibility(Actor actor, bool visible)
        {
            if (actor == null)
                return;
            if (visible)
            {
                if (FogHiddenActors.Remove(actor))
                    RestoreFogDrawModes(actor);
                return;
            }
            if (FogHiddenActors.Add(actor))
                HideFogDrawModes(actor);
        }

        /// <summary>Drops a destroyed actor's fog bookkeeping without touching its models.</summary>
        public static void ClearFogVisibility(Actor actor)
        {
            if (actor == null)
                return;
            FogHiddenActors.Remove(actor);
            ForgetFogDrawModes(actor);
        }

        private static void HideFogDrawModes(Actor node)
        {
            if (node == null)
                return;
            if (node is StaticModel staticModel)
            {
                if (!FogSavedDrawModes.ContainsKey(staticModel))
                    FogSavedDrawModes[staticModel] = staticModel.DrawModes;
                staticModel.DrawModes = DrawPass.None;
            }
            else if (node is AnimatedModel animatedModel)
            {
                if (!FogSavedDrawModes.ContainsKey(animatedModel))
                    FogSavedDrawModes[animatedModel] = animatedModel.DrawModes;
                animatedModel.DrawModes = DrawPass.None;
            }
            foreach (Actor child in node.Children)
                HideFogDrawModes(child);
        }

        private static void RestoreFogDrawModes(Actor node)
        {
            if (node == null)
                return;
            if (node is StaticModel staticModel && FogSavedDrawModes.TryGetValue(staticModel, out DrawPass staticMode))
            {
                staticModel.DrawModes = staticMode;
                FogSavedDrawModes.Remove(staticModel);
            }
            else if (node is AnimatedModel animatedModel && FogSavedDrawModes.TryGetValue(animatedModel, out DrawPass animMode))
            {
                animatedModel.DrawModes = animMode;
                FogSavedDrawModes.Remove(animatedModel);
            }
            foreach (Actor child in node.Children)
                RestoreFogDrawModes(child);
        }

        private static void ForgetFogDrawModes(Actor node)
        {
            if (node == null)
                return;
            FogSavedDrawModes.Remove(node);
            foreach (Actor child in node.Children)
                ForgetFogDrawModes(child);
        }

        public static void ClearSession()
        {
            Moves.Clear();
            FogHiddenActors.Clear();
            FogSavedDrawModes.Clear();
            Pushes.Clear();
            Platforms.Clear();
            ActiveSounds.Clear();
            StopMusicSource();
            MusicWasPlaying = false;
            MusicGlobalSeen = -1;
            LiveTweens.Clear();
            CharacterMotions.Clear();
            JumpingCharacters.Clear();
            ScriptedJumps.Clear();
            JumpsSpent.Clear();
            Climbs.Clear();
            Grabs.Clear();
            // Stance bookkeeping is keyed by actor, and a new scene's actors are new objects.
            // A duct's lock goes with the scene's actors too (Task_FPS Phase 9 Part A).
            StandBodies.Clear();
            StanceSink.Clear();
            VentLocked.Clear();
            VentWarned.Clear();
            SprintMarks.Clear();
            AugManagers.Clear();
            AugHiddenModels.Clear();
            SoundIndexCache = null;
            AnimIndexCache = null;
            AnimFullNames = null;
            ParticleStates.Clear();
            foreach (AnimState state in AnimStates.Values)
            {
                if (state.Graph != null)
                    FlaxEngine.Object.Destroy(state.Graph);
                if (state.PreviousGraph != null)
                    FlaxEngine.Object.Destroy(state.PreviousGraph);
            }
            AnimStates.Clear();
            AnimSpeeds.Clear();
        }

        /// <summary>True when <paramref name="actor"/> is actively moving this tick: an ongoing
        /// <c>goto</c>/<c>face</c> move in <see cref="Moves"/>, or a <c>move</c> word that ran this
        /// tick (<see cref="MovedThisTick"/>).</summary>
        public static bool IsMoving(Actor actor)
        {
            if (actor == null)
                return false;
            if (MovedThisTick.Contains(actor))
                return true;
            foreach (var move in Moves)
                if (move.Subject == actor)
                    return true;
            return false;
        }

        public static object ResolveThing(EventContext context, string thing)
        {
            if (thing == "me")
                return context.Me;
            if (thing == "other")
                return context.Other;
            if (context.Runtime != null)
            {
                // Task 16 Part F: `player 2` / `Player2` is that actor, while a bare `player`
                // and `nearest player` mean whichever player is closest to me.
                if (Players.TryReadNumber(thing, out int playerNumber))
                    return context.Runtime.FindPlayer(playerNumber);
                if (Players.IsNearestReference(thing))
                    return context.Runtime.NearestPlayer(context.Me);
            }
            if (thing.StartsWith("nearest ", StringComparison.OrdinalIgnoreCase))
                return NearestTo(context, thing.Substring("nearest ".Length));
            if (thing.StartsWith("random ", StringComparison.OrdinalIgnoreCase))
                return RandomOf(thing.Substring("random ".Length));
            object fromSheets = context.Runtime.FindNamedActor(thing);
            if (fromSheets != null)
                return fromSheets;
            return Level.FindActor(thing);
        }

        private static object NearestTo(EventContext context, string thing)
        {
            var me = context.Me as Actor;
            var candidates = ActorsNamed(thing);
            Actor best = null;
            double bestDistance = double.MaxValue;
            foreach (Actor candidate in candidates)
            {
                double distance = me != null
                    ? Vector3.Distance(me.Position, candidate.Position)
                    : candidate.Position.Length;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
            if (best != null)
                return best;
            WarnOnce($"I couldn't find any \u201C{thing}\u201D to pick the nearest of.");
            return null;
        }

        private static object RandomOf(string thing)
        {
            var candidates = ActorsNamed(thing);
            if (candidates.Count == 0)
            {
                WarnOnce($"I couldn't find any \u201C{thing}\u201D to pick a random one of.");
                return null;
            }
            int index = (int)(Rng.NextDouble() * candidates.Count);
            if (index >= candidates.Count)
                index = candidates.Count - 1;
            return candidates[index];
        }

        private static List<Actor> ActorsNamed(string name)
        {
            var found = new List<Actor>();
            var scenes = Level.Scenes;
            for (int s = 0; s < scenes.Length; s++)
            {
                var scene = scenes[s];
                if (scene == null)
                    continue;
                CollectNamed(scene, name, found);
            }
            return found;
        }

        private static void CollectNamed(Actor node, string name, List<Actor> found)
        {
            foreach (Actor child in node.Children)
            {
                if (child == null)
                    continue;
                if (child.Name == name && child.IsActive)
                    found.Add(child);
                CollectNamed(child, name, found);
            }
        }

    }
}
