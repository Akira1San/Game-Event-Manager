using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        private static void ShowHudText(string text)
        {
            if (!SetLabel("GameText", text))
                WarnOnce($"I couldn't find the HUD text. Create a UIControl actor named \u201CGameText\u201D with a Label. Labels in this scene: {ControlActorNames<FlaxEngine.GUI.Label>()}.");
        }

        private static void HideHudText()
        {
            var label = FindLabel("GameText", out _);
            if (label != null)
                label.Visible = false;
            else
                WarnOnce($"I couldn't find the HUD text. Create a UIControl actor named \u201CGameText\u201D with a Label. Labels in this scene: {ControlActorNames<FlaxEngine.GUI.Label>()}.");
        }

        /// <summary>
        /// Finds the GUI control named by an event, cast to <typeparamref name="T"/>. The name
        /// is a UIControl actor, or a parent actor that owns exactly one matching control
        /// (a panel/canvas). <c>UIControl</c> is an Actor, so this uses <c>as</c>, never
        /// <c>GetScript&lt;UIControl&gt;</c>.
        /// </summary>
        private static T FindControl<T>(string thing, out UIControl ui) where T : FlaxEngine.GUI.Control
        {
            ui = null;
            if (string.IsNullOrEmpty(thing))
                return default;

            // Search every loaded scene (additive overlays included), because Level.FindActor only
            // covers the main level scene. A label living in an overlay scene would otherwise never
            // be found by `set text of` / `bind`.
            Actor actor = FindActorInLoadedScenes(thing);
            if (actor == null)
                return default;

            ui = actor as UIControl;
            if (ui == null)
            {
                var found = new List<UIControl>();
                CollectControls<T>(actor, found);
                if (found.Count != 1)
                    return default;
                ui = found[0];
            }

            return ui.Control as T;
        }

        /// <summary>Recursively finds an actor named <paramref name="name"/> across all loaded scenes,
        /// inactive actors included (a panel closed by `hide group` is still findable).</summary>
        private static Actor FindActorInLoadedScenes(string name)
        {
            var scenes = Level.Scenes;
            for (int s = 0; s < scenes.Length; s++)
            {
                var scene = scenes[s];
                if (scene == null)
                    continue;
                var found = FindActorInScene(scene, name);
                if (found != null)
                    return found;
            }
            return null;
        }

        private static Actor FindActorInScene(Actor root, string name)
        {
            if (root != null && string.Equals(root.Name, name, StringComparison.Ordinal))
                return root;
            if (root == null)
                return null;
            foreach (Actor child in root.Children)
            {
                if (child == null)
                    continue;
                var found = FindActorInScene(child, name);
                if (found != null)
                    return found;
            }
            return null;
        }

        private static void CollectControls<T>(Actor node, List<UIControl> found) where T : FlaxEngine.GUI.Control
        {
            foreach (Actor child in node.Children)
            {
                if (child == null)
                    continue;
                if (child is UIControl ui && ui.Control is T)
                    found.Add(ui);
                CollectControls<T>(child, found);
            }
        }

        /// <summary>Names of the control actors in the scene, for "I couldn't find it" warnings.</summary>
        private static string ControlActorNames<T>() where T : FlaxEngine.GUI.Control
        {
            var names = new List<string>();
            Scene[] scenes = Level.Scenes;
            for (int s = 0; s < scenes.Length; s++)
                if (scenes[s] != null)
                    CollectControlNames<T>(scenes[s], names);
            return names.Count == 0 ? "(none)" : string.Join(", ", names);
        }

        private static void CollectControlNames<T>(Actor node, List<string> names) where T : FlaxEngine.GUI.Control
        {
            foreach (Actor child in node.Children)
            {
                if (child == null)
                    continue;
                if (child is UIControl ui && ui.Control is T)
                    names.Add(child.Name);
                CollectControlNames<T>(child, names);
            }
        }

        private static bool SetControl<T>(string thing, Action<T> apply, bool reveal = true)
            where T : FlaxEngine.GUI.Control
        {
            var control = FindControl<T>(thing, out UIControl ui);
            if (control == null)
                return false;
            // A `hide GameText` earlier in the session must not brick `show text`. A bind and the
            // card's `set button … enabled` rules pass reveal: false — they write state, so a
            // button the sheet hid must stay hidden until the sheet shows it again.
            if (reveal && !ui.IsActive)
                ui.IsActive = true;
            apply(control);
            return true;
        }

        /// <summary>Finds the GUI label named by an event.</summary>
        private static FlaxEngine.GUI.Label FindLabel(string thing, out UIControl ui)
            => FindControl<FlaxEngine.GUI.Label>(thing, out ui);

        private static bool SetLabel(string thing, string text, bool reveal = true)
            => SetControl<FlaxEngine.GUI.Label>(thing, label =>
            {
                label.Text = text; // Label.Text is a LocalizedString; string converts implicitly
                label.Visible = true;
            }, reveal);

        /// <summary>
        /// Pops a number for one typed hit (Task 37 F15): the health the victim actually lost, over
        /// the victim's head. Nothing pops for a hit that took no health (an absorbed hit) and
        /// nothing pops while the sheet has not turned the feature on.
        /// </summary>
        private static void RecordDamageNumber(EventRuntime runtime, object victim, CombatHit hit)
        {
            if (runtime == null || !(victim is Actor actor) || hit.Result.HealthLost <= 0)
                return;
            runtime.DamageNumbers.Add(runtime.Variables, hit.Result.HealthLost,
                actor.Position.X, actor.Position.Y + DamageNumberHeightOffset, actor.Position.Z, hit.Critical);
        }

        /// <summary>
        /// Ages the damage numbers and paints them into the authored label pool (Task 37 F15). The
        /// pool, the lifetime and the rise are all globals a sheet sets — `DamageNumbers`,
        /// `DamageNumberLabels`, `DamageNumberLifetime`, `DamageNumberRise` — so a project opts in
        /// and skins this from data. Labels are written only when their text changes, and the
        /// unused tail of the pool is hidden, so a quiet tick costs nothing.
        /// </summary>
        private static void StepDamageNumbers()
        {
            EventRuntime runtime = EventsManager.Instance?.Runtime;
            if (runtime == null)
                return;
            DamageNumbers numbers = runtime.DamageNumbers;
            numbers.Sync(runtime.Variables);
            numbers.Step(DeltaTime);

            string[] names = DamageNumbers.Labels(runtime.Variables);
            if (!numbers.Enabled || names.Length == 0)
            {
                if (numbers.Enabled)
                    WarnDamageLabelPoolOnce();
                HideDamageNumbers(names);
                return;
            }

            FlaxEngine.Camera camera = FlaxWorld.FindCamera();
            int live = numbers.Live.Count;
            for (int i = 0; i < names.Length; i++)
            {
                UIControl ui = DamageLabelActor(names[i]);
                var label = ui != null ? ui.Control as FlaxEngine.GUI.Label : null;
                if (label == null)
                    continue;
                if (i >= live)
                {
                    if (label.Visible)
                        label.Visible = false;
                    continue;
                }

                DamageNumber number = numbers.Live[i];
                if (camera != null)
                {
                    var spot = new Vector3((float)number.X, (float)(number.Y + number.RiseOffset), (float)number.Z);
                    if (!camera.IsPointOnView(spot))
                    {
                        label.Visible = false;
                        continue;
                    }
                    camera.ProjectPoint(spot, out Float2 screen);
                    // Location is in the parent's space, and a canvas can be scaled or offset, so
                    // convert through the parent instead of assuming screen pixels are its own
                    // (the same rule MarqueeView and CursorView follow). The offset is applied
                    // after the conversion, in the units the label is actually placed in.
                    FlaxEngine.GUI.ContainerControl parent = label.Parent;
                    Float2 anchor = parent != null ? parent.PointFromScreen(screen) : screen;
                    label.Location = new Float2(anchor.X - label.Width * 0.5f, anchor.Y - label.Height);
                }

                string text = number.Text;
                if (label.Text.ToString() != text)
                    label.Text = text;
                label.TextColor = number.Critical
                    ? new Color(1f, 0.82f, 0.25f, (float)number.Alpha)
                    : new Color(1f, 1f, 1f, (float)number.Alpha);
                label.Visible = true;
                if (!ui.IsActive)
                    ui.IsActive = true;
            }
        }

        /// <summary>Puts the pool away — the feature is off, or no labels are authored.</summary>
        private static void HideDamageNumbers(string[] names)
        {
            foreach (string name in names)
            {
                UIControl ui = DamageLabelActor(name);
                if (ui != null && ui.Control is FlaxEngine.GUI.Label label && label.Visible)
                    label.Visible = false;
            }
        }

        private static UIControl DamageLabelActor(string name)
        {
            if (DamageLabelControls.TryGetValue(name, out UIControl cached) && cached != null && cached.Scene != null)
                return cached;
            cached = Level.FindActor(name) as UIControl;
            DamageLabelControls[name] = cached;
            return cached;
        }

        /// <summary>
        /// Says once that the sheet turned damage numbers on without naming a pool — otherwise a
        /// play-check sees a silent nothing and has to guess why.
        /// </summary>
        private static void WarnDamageLabelPoolOnce()
        {
            if (warnedDamageLabels)
                return;
            warnedDamageLabels = true;
            Debug.LogWarning("Damage numbers: set DamageNumberLabels to the names of UIControl labels, " +
                "like \"Damage1, Damage2, Damage3\". Labels in this scene: " + ControlActorNames<FlaxEngine.GUI.Label>() + ".");
        }

        /// <summary>UI tint lives on Image.Color or Label.TextColor (Button is a Label).</summary>
        private static bool TryGetControlColor(FlaxEngine.GUI.Control control, out Color color)
        {
            if (control is FlaxEngine.GUI.Image image)
            {
                color = image.Color;
                return true;
            }
            if (control is FlaxEngine.GUI.Label label)
            {
                color = label.TextColor;
                return true;
            }
            color = Color.White;
            return false;
        }

        private static void SetControlColor(FlaxEngine.GUI.Control control, Color color)
        {
            if (control is FlaxEngine.GUI.Image image)
                image.Color = color;
            else if (control is FlaxEngine.GUI.Label label)
                label.TextColor = color;
        }

    }
}
