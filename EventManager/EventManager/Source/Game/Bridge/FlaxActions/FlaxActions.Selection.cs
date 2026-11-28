using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>
        /// <c>select me</c>, <c>select all Marine</c>, <c>select units near me by 5</c>.
        /// The "all"/"near" forms replace the current selection (RTS group select); the
        /// single-target form adds to it.
        /// </summary>
        private static void ExecuteSelect(EventContext context, ActionSpec spec)
        {
            Selection selection = context.Runtime.Selection;
            if (spec.All)
            {
                // `select all NameBox` selects the text inside a TextBox. It falls through
                // to the RTS unit-type meaning below when the name isn't a text box.
                if (SelectAllText(spec.Thing))
                    return;
                var matches = new List<object>();
                foreach (object other in context.Runtime.World.Actors())
                {
                    if (other == null)
                        continue;
                    if (context.Runtime.World.NameOf(other) == spec.Thing)
                        matches.Add(other);
                }
                if (matches.Count == 0)
                    WarnOnce($"I couldn't find any \u201C{spec.Thing}\u201D to select.");
                selection.ReplaceSelection(matches);
                return;
            }
            if (spec.Near)
            {
                object anchor = ResolveThing(context, spec.Thing);
                if (anchor == null)
                {
                    WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to select units near.");
                    return;
                }
                var matches = new List<object>();
                foreach (object other in context.Runtime.World.Actors())
                {
                    if (other == null)
                        continue;
                    if (context.Runtime.World.Distance2D(anchor, other) <= spec.Distance)
                        matches.Add(other);
                }
                selection.ReplaceSelection(matches);
                return;
            }
            object target = ResolveThing(context, spec.Thing);
            if (target == null)
            {
                WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to select.");
                return;
            }
            context.Runtime.SelectActor(target);
        }

        /// <summary><c>deselect me</c> / <c>deselect all</c>.</summary>
        private static void ExecuteDeselect(EventContext context, ActionSpec spec)
        {
            if (spec.All)
            {
                context.Runtime.Selection.Clear();
                return;
            }
            object target = ResolveThing(context, spec.Thing);
            if (target == null)
            {
                WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to deselect.");
                return;
            }
            context.Runtime.DeselectActor(target);
        }

        /// <summary>
        /// Runs one <c>selected ...</c> order for every selected actor of the asked-for kind.
        /// The spec is parsed once and the scope flag is cleared while it runs, so the per-actor
        /// dispatch is the ordinary action path and every verb (including its warnings, range and
        /// formation handling) behaves exactly as it does on a unit's own sheet. Warnings stay
        /// one-per-press because they are raised through <see cref="WarnOnce"/>.
        /// </summary>
        private static void ExecuteOnSelection(EventContext context, ActionSpec spec)
        {
            EventRuntime runtime = context.Runtime;
            if (runtime == null)
            {
                WarnOnce("\u201Cselected\u201D needs the running game \u2014 it reads the live selection.");
                return;
            }
            var targets = SelectionInfo.ForScope(runtime.Selection.Selected, spec.SelectionScope,
                runtime.IsBuildingActor);
            if (targets.Count == 0)
            {
                WarnOnce(spec.SelectionScope == SelectionOrderScope.Buildings
                    ? "\u201Cselected buildings\u201D needs a building selected \u2014 nothing was ordered."
                    : spec.SelectionScope == SelectionOrderScope.Units
                        ? "\u201Cselected units\u201D needs a unit selected \u2014 nothing was ordered."
                        : "\u201Cselected\u201D needs something selected \u2014 nothing was ordered.");
                return;
            }

            spec.HasSelectionScope = false;
            try
            {
                foreach (object item in targets)
                {
                    Actor actor = item as Actor;
                    if (actor == null || actor.Scene == null)
                        continue;
                    var perActor = new EventContext
                    {
                        Variables = context.Variables,
                        World = context.World,
                        Runtime = runtime,
                        Me = actor,
                        Other = context.Other,
                        Sheet = runtime.FindSheetFor(actor),
                    };
                    Execute(perActor, spec);
                }
            }
            finally
            {
                spec.HasSelectionScope = true;
            }
        }

        private static bool IsAncestorOrSelf(Actor candidate, Actor node)
        {
            for (Actor parent = node; parent != null && !(parent is Scene); parent = parent.Parent)
                if (ReferenceEquals(parent, candidate))
                    return true;
            return false;
        }

        private static void SetActive(EventContext context, string thing, bool on)
        {
            if (ResolveThing(context, thing) is Actor actor)
            {
                actor.IsActive = on;
                if (on)
                    EventsManager.Instance?.AttachSpawnedActor(actor);
            }
            else
                WarnOnce($"I couldn't find the thing \u201C{thing}\u201D to {(on ? "show" : "hide")}.");
        }

        /// <summary>`show group &lt;tag&gt;` / `hide group &lt;tag&gt;` — every actor carrying the
        /// tag, hidden ones included so a group can come back (Task 34 Part D). Tagging the panel
        /// actor is enough: its children follow their parent's active state.</summary>
        private static void SetGroupVisible(EventContext context, string tag, bool on)
        {
            if (string.IsNullOrEmpty(tag))
            {
                WarnOnce("\u201Cshow group\u201D / \u201Chide group\u201D needs a tag, like \u201Chide group bag\u201D.");
                return;
            }
            int found = 0;
            foreach (object member in context.World.ActorsWithTag(tag))
            {
                if (!(member is Actor actor))
                    continue;
                actor.IsActive = on;
                if (on)
                    EventsManager.Instance?.AttachSpawnedActor(actor);
                found++;
            }
            if (found == 0)
                WarnOnce($"I couldn't find anything tagged \u201C{tag}\u201D to {(on ? "show" : "hide")} \u2014 tag the panel actor in the scene.");
        }

    }
}
