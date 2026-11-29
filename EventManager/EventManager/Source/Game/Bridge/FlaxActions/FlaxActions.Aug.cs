using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>
        /// The augmentation half of the bridge (Task_FPS Phase 2). Every actor that carries flat
        /// aug variables (`my Aug_&lt;Name&gt;`, `my AugEnergy`, `my Praxis`) gets one
        /// <see cref="AugManager"/>; it is ticked here so the energy pool and the cooldowns keep
        /// running whether or not a sheet wrote a timer loop for them, and the two optional effects
        /// are read off the same variable names:
        /// <list type="bullet">
        /// <item>`my Aug_&lt;Name&gt;_Speed` multiplies every `move` while that aug is on.</item>
        /// <item>`my Aug_&lt;Name&gt;_Hide` hides the actor's models while that aug is on (cloak),
        /// by draw mode — the actor stays active, so its body, sheet and camera keep working.</item>
        /// </list>
        /// Nothing here knows the name of an aug: `Aug_Cloak` and `Aug_WallPunch` take the same path.
        /// </summary>
        private static void StepAugs(float deltaTime)
        {
            var runtime = EventsManager.Instance?.Runtime;
            if (runtime == null)
                return;
            EventVariables variables = runtime.Variables;
            var seen = new HashSet<Actor>();
            foreach (SheetInstance sheet in runtime.Sheets)
            {
                var actor = sheet.Actor as Actor;
                if (actor == null || actor.Scene == null || !seen.Add(actor))
                    continue;
                if (!HasAugVariables(variables, actor))
                    continue;
                AugManager manager = AugManagerFor(actor, variables);
                manager.Tick(deltaTime);
                ApplyAugLook(actor, manager);
            }

            if (AugManagers.Count == 0)
                return;
            // A new scene's actors are new objects, and a destroyed actor must not keep its models
            // (or its manager) alive in a static dictionary.
            var gone = new List<Actor>();
            foreach (var pair in AugManagers)
                if (pair.Key == null || pair.Key.Scene == null)
                    gone.Add(pair.Key);
            foreach (Actor actor in gone)
            {
                AugManagers.Remove(actor);
                AugHiddenModels.Remove(actor);
            }
        }

        /// <summary>True when this actor declared anything the aug manager owns — a level or the
        /// pool. An actor with none is left completely alone (no invented variables).</summary>
        private static bool HasAugVariables(EventVariables variables, Actor actor)
        {
            if (variables.HasLocal(actor, AugManager.EnergyVariable))
                return true;
            foreach (string name in variables.LocalNames(actor))
                if (AugManager.IsLevelVariable(name))
                    return true;
            return false;
        }

        /// <summary>The one manager an actor keeps for the session, so a flag that appeared while
        /// the pool was empty is still recognised as a fresh attempt.</summary>
        private static AugManager AugManagerFor(Actor actor, EventVariables variables)
        {
            if (AugManagers.TryGetValue(actor, out AugManager manager) && manager != null)
                return manager;
            manager = AugManager.For(variables, actor);
            AugManagers[actor] = manager;
            return manager;
        }

        /// <summary>
        /// The data-driven half of the aug effects: an active aug whose
        /// `my Aug_&lt;Name&gt;_Speed` is set multiplies the speed every `move` asks for. A sheet
        /// that computes `my Pace` itself never sets that variable, so the two routes cannot
        /// double-count.
        /// </summary>
        private static double AugSpeedFactor(EventContext context)
        {
            var me = context.Me as Actor;
            if (me == null)
                return 1.0;
            if (AugManagers.TryGetValue(me, out AugManager manager) && manager != null)
                return manager.SpeedFactor();
            return 1.0;
        }

        /// <summary>Hide or restore an actor's models for an active `_Hide` aug.</summary>
        private static void ApplyAugLook(Actor actor, AugManager manager)
        {
            if (manager.HidesBody())
            {
                if (!AugHiddenModels.ContainsKey(actor))
                    AugHiddenModels[actor] = HideAugModels(actor, null);
                return;
            }
            if (!AugHiddenModels.TryGetValue(actor, out var hidden))
                return;
            AugHiddenModels.Remove(actor);
            foreach (var pair in hidden)
                if (pair.Key != null)
                    SetModelDrawModes(pair.Key, pair.Value);
        }

        /// <summary>Draws nothing for this actor and its children, remembering each model's own
        /// draw modes so the restore puts back exactly what the scene authored.</summary>
        private static List<KeyValuePair<Actor, DrawPass>> HideAugModels(Actor node,
            List<KeyValuePair<Actor, DrawPass>> hidden)
        {
            if (node == null)
                return hidden;
            hidden ??= new List<KeyValuePair<Actor, DrawPass>>();
            if (node is StaticModel staticModel)
            {
                hidden.Add(new KeyValuePair<Actor, DrawPass>(staticModel, staticModel.DrawModes));
                staticModel.DrawModes = DrawPass.None;
            }
            else if (node is AnimatedModel animatedModel)
            {
                hidden.Add(new KeyValuePair<Actor, DrawPass>(animatedModel, animatedModel.DrawModes));
                animatedModel.DrawModes = DrawPass.None;
            }
            foreach (Actor child in node.Children)
                HideAugModels(child, hidden);
            return hidden;
        }

        private static void SetModelDrawModes(Actor model, DrawPass modes)
        {
            if (model is StaticModel staticModel)
                staticModel.DrawModes = modes;
            else if (model is AnimatedModel animatedModel)
                animatedModel.DrawModes = modes;
        }
    }
}
