using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary><c>set tooltip of &lt;thing&gt; to &lt;value&gt;</c> — the hover text a UI
        /// control shows; an empty text clears it (Task 34 Part D).</summary>
        public static void SetTooltip(string thing, string text)
        {
            if (string.IsNullOrEmpty(thing))
            {
                WarnOnce("\u201Cset tooltip of\u201D needs the name of the thing, like \u201Cset tooltip of SwordSlot to \"12 damage\"\u201D.");
                return;
            }
            var control = FindControl<FlaxEngine.GUI.Control>(thing, out UIControl ui);
            if (control == null)
            {
                WarnOnce($"\u201Cset tooltip of {thing}\u201D needs an actor with a UI control on a UIControl (I couldn't find one called \u201C{thing}\u201D).");
                return;
            }
            // Flax shows only the hovered control's own tooltip (Control.OnMouseMove checks that
            // control's ShowTooltip), so a slot whose art is a child Button or Label would show
            // nothing with the text on the UIControl's root alone. Stamp the whole subtree and let
            // the control under the cursor answer (UiTooltipTargets is engine-free and checked).
            foreach (var target in UiTooltipTargets.Collect(control,
                         child => child is FlaxEngine.GUI.ContainerControl container
                             ? container.Children
                             : null))
                target.TooltipText = text ?? "";
        }

        public static void SetText(string thing, string text, bool reveal = true)
        {
            if (string.IsNullOrEmpty(thing))
            {
                WarnOnce("\u201Cset text of\u201D needs the name of the thing whose text changes — like \u201Cset text of ScoreLabel to Score\u201D.");
                return;
            }
            if (SetLabel(thing, text, reveal))
                return;
            // A TextBox (input field) is not a Label; write its Text instead.
            var box = FindControl<FlaxEngine.GUI.TextBox>(thing, out UIControl boxUi);
            if (box != null)
            {
                if (reveal && boxUi != null && !boxUi.IsActive)
                    boxUi.IsActive = true;
                box.Text = text;
                return;
            }
            WarnOnce($"\u201Cset text of\u201D needs an actor with a Label or TextBox on a UIControl (I couldn't find one called \u201C{thing}\u201D). Labels in this scene: {ControlActorNames<FlaxEngine.GUI.Label>()}. Text boxes in this scene: {ControlActorNames<FlaxEngine.GUI.TextBox>()}.");
        }

        /// <summary><c>focus &lt;thing&gt;</c> / <c>unfocus &lt;thing&gt;</c>: moves keyboard focus
        /// to the GUI control on a UIControl actor (a TextBox, Button, Slider, ...).</summary>
        public static void SetControlFocus(string thing, bool focused)
        {
            if (string.IsNullOrEmpty(thing))
            {
                WarnOnce($"\u201C{(focused ? "focus" : "unfocus")}\u201D needs the name of the control — like \u201C{(focused ? "focus NameBox" : "unfocus NameBox")}\u201D.");
                return;
            }
            var control = FindControl<FlaxEngine.GUI.Control>(thing, out UIControl ui);
            if (control == null)
            {
                WarnOnce($"\u201C{(focused ? "focus" : "unfocus")} {thing}\u201D needs an actor with a UI control on a UIControl (I couldn't find one called \u201C{thing}\u201D).");
                return;
            }
            if (ui != null && !ui.IsActive)
                ui.IsActive = true;
            if (focused)
                control.Focus();
            else
                control.Defocus();
        }

        /// <summary><c>select all &lt;thing&gt;</c> on a TextBox highlights its whole text.
        /// Returns false when <paramref name="thing"/> isn't a text box, so the RTS
        /// "select all units" meaning can take over.</summary>
        public static bool SelectAllText(string thing)
        {
            var box = FindControl<FlaxEngine.GUI.TextBox>(thing, out _);
            if (box == null)
                return false;
            box.SelectAll();
            return true;
        }

        /// <summary><c>set button &lt;thing&gt; enabled/disabled</c>: flips <see cref="FlaxEngine.GUI.Control.Enabled"/>.</summary>
        public static void SetButtonEnabled(string thing, bool enabled)
        {
            if (string.IsNullOrEmpty(thing))
            {
                WarnOnce("\u201Cset button\u201D needs the name of the button — like \u201Cset button RestartButton enabled\u201D.");
                return;
            }
            if (!SetControl<FlaxEngine.GUI.Button>(thing, button => button.Enabled = enabled, reveal: false))
                WarnOnce($"\u201Cset button {thing} { (enabled ? "enabled" : "disabled") }\u201D needs an actor with a Button on a UIControl (I couldn't find one called \u201C{thing}\u201D). Buttons in this scene: {ControlActorNames<FlaxEngine.GUI.Button>()}.");
        }

        /// <summary><c>set button &lt;thing&gt; text to &lt;value&gt;</c>: a Button is a Label, so this reuses SetText.</summary>
        public static void SetButtonText(string thing, string text) => SetText(thing, text);

        /// <summary><c>set image of &lt;thing&gt; to &lt;sprite&gt;</c>: swaps the Image control's brush to the named sprite.</summary>
        public static void SetImageBrush(string thing, string sprite)
            => SwapImageBrush(thing, sprite, "set image of");

        /// <summary><c>set portrait of &lt;thing&gt; to &lt;sprite&gt;</c> (Task 35 Part B): the same
        /// Image swap and the same sprite resolver as <c>set image</c>, so one imported portrait
        /// works for either word. Only the art changes — the speaker label is its own control.</summary>
        public static void SetPortrait(string thing, string sprite)
            => SwapImageBrush(thing, sprite, "set portrait of");

        /// <summary>The one Image swap behind both words: the sprite is a loose name resolved by
        /// <see cref="LoadTexture"/> (the index shared with <see cref="CursorView"/>), and a miss
        /// warns once with the pictures the project actually has.</summary>
        private static void SwapImageBrush(string thing, string sprite, string word)
        {
            if (string.IsNullOrEmpty(thing) || string.IsNullOrEmpty(sprite))
            {
                WarnOnce($"\u201C{word}\u201D needs a thing and a sprite name — like \u201C{word} HeartIcon to \"heart_full\"\u201D.");
                return;
            }
            var image = FindControl<FlaxEngine.GUI.Image>(thing, out UIControl ui);
            if (image == null)
            {
                WarnOnce($"\u201C{word} {thing} to \"{sprite}\"\u201D needs an actor with an Image on a UIControl (I couldn't find one called \u201C{thing}\u201D). Images in this scene: {ControlActorNames<FlaxEngine.GUI.Image>()}.");
                return;
            }
            var texture = LoadTexture(sprite);
            if (texture == null)
            {
                WarnOnce($"I couldn't find a sprite texture named \u201C{sprite}\u201D for \u201C{word} {thing}\u201D. Imported textures: {AvailableTextureNames()}.");
                return;
            }
            image.Brush = new FlaxEngine.GUI.TextureBrush { Texture = texture };
        }

        /// <summary>
        /// <c>add to backlog</c> (Task 35 Part D): shows the newest lines in the scene's authored
        /// row labels — `BacklogRow1`, `BacklogRow2`, … up to the first gap — with the newest line
        /// in the last row, and hides the rows the history does not fill. The rows are ordinary
        /// UIControl actors, so their font, width and scroll container are editor content; Task
        /// 34's list words can replace this renderer once they exist.
        /// </summary>
        public static void SetBacklog(IReadOnlyList<BacklogLine> lines)
        {
            var rows = new List<FlaxEngine.GUI.Label>();
            var rowActors = new List<Actor>();
            for (int index = 1; ; index++)
            {
                string name = BacklogRowPrefix + index;
                var label = FindLabel(name, out _);
                if (label == null)
                    break;
                rows.Add(label);
                rowActors.Add(Level.FindActor(name));
            }
            if (rows.Count == 0)
            {
                WarnOnce($"I couldn't find the backlog. Create one UIControl actor per visible line, named \u201C{BacklogRowPrefix}1\u201D, \u201C{BacklogRowPrefix}2\u201D, … (under a \u201C{BacklogListActor}\u201D panel or a scroll panel if the list is long).");
                return;
            }
            for (int i = 0; i < rows.Count; i++)
            {
                int lineIndex = lines.Count - rows.Count + i;
                bool has = lineIndex >= 0;
                rows[i].Text = has ? lines[lineIndex].Text : "";
                rows[i].Visible = has;
                if (rowActors[i] != null)
                    rowActors[i].IsActive = has;
            }
        }

        /// <summary>
        /// The actors a list or grid fills, in order: `&lt;Thing&gt;Row1`, `&lt;Thing&gt;Row2`, … (or
        /// `Slot1`, … for a grid), or `Row1`, `Row2`, … children of an actor named after the thing
        /// (Task 34 Parts A and B). A slot with only an icon has no Label, so this collects actors
        /// rather than labels.
        /// </summary>
        private static void FindRowActors(string thing, string prefix, List<Actor> actors)
        {
            Actor container = Level.FindActor(thing);
            if (container != null)
            {
                for (int index = 1; ; index++)
                {
                    Actor row = FindChildNamed(container, prefix + index);
                    if (row == null)
                        break;
                    actors.Add(row);
                }
            }
            if (actors.Count > 0)
                return;
            for (int index = 1; ; index++)
            {
                Actor row = Level.FindActor(thing + prefix + index);
                if (row == null)
                    break;
                actors.Add(row);
            }
        }

        /// <summary>The Image a slot uses as its icon: a child actor named <c>Icon</c>, or the one
        /// Image child control (Task 34 Part B). The owning actor is returned so an empty slot can
        /// hide the picture while the slot frame itself stays on screen.</summary>
        private static FlaxEngine.GUI.Image FindSlotIcon(Actor slot, out Actor iconActor)
        {
            iconActor = null;
            Actor child = FindChildNamed(slot, "Icon");
            if (child is UIControl childUi && childUi.Control is FlaxEngine.GUI.Image named)
            {
                iconActor = child;
                return named;
            }
            var found = new List<UIControl>();
            CollectControls<FlaxEngine.GUI.Image>(slot, found);
            if (found.Count == 1 && found[0].Control is FlaxEngine.GUI.Image image)
            {
                iconActor = found[0];
                return image;
            }
            return null;
        }

        /// <summary>The label a row/slot actor shows: its own Label/Button control, or the one
        /// Label a child control actor owns.</summary>
        private static FlaxEngine.GUI.Label LabelOn(Actor actor)
        {
            if (actor == null)
                return null;
            if (actor is UIControl ui && ui.Control is FlaxEngine.GUI.Label label)
                return label;
            var found = new List<UIControl>();
            CollectControls<FlaxEngine.GUI.Label>(actor, found);
            return found.Count == 1 ? found[0].Control as FlaxEngine.GUI.Label : null;
        }

        /// <summary>A child by name, searched depth-first so a row inside a layout actor is found.
        /// Names are compared case-insensitively, like every other actor lookup.</summary>
        private static Actor FindChildNamed(Actor parent, string name)
        {
            foreach (Actor child in parent.Children)
            {
                if (child == null)
                    continue;
                if (string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase))
                    return child;
                Actor nested = FindChildNamed(child, name);
                if (nested != null)
                    return nested;
            }
            return null;
        }

        /// <summary>
        /// <c>clear list</c> / <c>add row</c> / <c>set row</c> / <c>fill list</c> (Task 34 Part A):
        /// paints a runtime list into its authored rows — `QuestListRow1`, `QuestListRow2`, … or
        /// `Row1`, `Row2`, … children of an actor called `QuestList`. A row with text shows; a blank
        /// row hides, so a gap in the data is a gap on screen rather than an empty box. The rows
        /// are ordinary UIControl actors, so their font, width and scroll container are editor
        /// content.
        /// </summary>
        public static void SetList(string thing, IReadOnlyList<string> rows)
        {
            var actors = new List<Actor>();
            FindRowActors(thing, "Row", actors);
            if (actors.Count == 0)
            {
                WarnOnce($"I couldn't find the rows for list \u201C{thing}\u201D. Create UIControl actors named \u201C{thing}Row1\u201D, \u201C{thing}Row2\u201D, … with a Label (or \u201CRow1\u201D, \u201CRow2\u201D, … children of an actor named \u201C{thing}\u201D; put them in a scroll panel if the list is long).");
                return;
            }
            for (int i = 0; i < actors.Count; i++)
            {
                string text = i < rows.Count ? rows[i] ?? "" : "";
                bool has = text.Length > 0;
                var label = LabelOn(actors[i]);
                if (label != null)
                {
                    label.Text = text;
                    label.Visible = has;
                }
                actors[i].IsActive = has;
            }
            if (rows.Count > actors.Count)
            {
                WarnOnce($"The list \u201C{thing}\u201D has only {actors.Count} row{(actors.Count == 1 ? "" : "s")}, so the rest of its data is not shown. Add \u201C{thing}Row{actors.Count + 1}\u201D and so on (inside a scroll panel if the list is long).");
            }
        }

        /// <summary>
        /// <c>clear grid</c> / <c>set slot</c> / <c>fill grid</c> (Task 34 Part B): paints a runtime
        /// grid into its authored slots — `BagGridSlot1`, `BagGridSlot2`, … or `Slot1`, `Slot2`, …
        /// children of an actor called `BagGrid`. The slot frame stays on screen even when the slot
        /// is empty; its Label blanks and its icon hides, so an empty bag slot still looks like a
        /// slot and (Part C) never fires a click. Selection highlight is authored with `tween` or
        /// `set color`, so no word is needed for it.
        /// </summary>
        public static void SetGrid(string thing, IReadOnlyList<GridSlot> slots)
        {
            var actors = new List<Actor>();
            FindRowActors(thing, "Slot", actors);
            if (actors.Count == 0)
            {
                WarnOnce($"I couldn't find the slots for grid \u201C{thing}\u201D. Create UIControl actors named \u201C{thing}Slot1\u201D, \u201C{thing}Slot2\u201D, … (or \u201CSlot1\u201D, \u201CSlot2\u201D, … children of an actor named \u201C{thing}\u201D), each with a Label and, optionally, a child Image actor named \u201CIcon\u201D.");
                return;
            }
            for (int i = 0; i < actors.Count; i++)
            {
                GridSlot slot = i < slots.Count ? slots[i] : null;
                string text = slot == null ? "" : slot.Text ?? "";
                bool has = text.Length > 0;
                var label = LabelOn(actors[i]);
                if (label != null)
                {
                    label.Text = text;
                    label.Visible = has;
                }
                var icon = FindSlotIcon(actors[i], out Actor iconActor);
                if (icon != null)
                {
                    // A cell of a multi-cell item keeps its picture but no label, dimmed, so one
                    // 2x2 crate reads as one item across four slots (Task_FPS Phase 6 Part C).
                    string sprite = slot == null ? "" : slot.Icon;
                    var texture = !string.IsNullOrEmpty(sprite) ? LoadTexture(sprite) : null;
                    if (texture != null)
                    {
                        icon.Brush = new FlaxEngine.GUI.TextureBrush { Texture = texture };
                        icon.Color = slot.Covered
                            ? new FlaxEngine.Color(1f, 1f, 1f, 0.45f)
                            : new FlaxEngine.Color(1f, 1f, 1f, 1f);
                    }
                    if (iconActor != null)
                        iconActor.IsActive = texture != null;
                }
            }
            if (slots.Count > actors.Count)
            {
                WarnOnce($"The grid \u201C{thing}\u201D has only {actors.Count} slot{(actors.Count == 1 ? "" : "s")}, so the rest of its data is not shown. Add \u201C{thing}Slot{actors.Count + 1}\u201D and so on (inside a scroll panel if the grid is long).");
            }
        }

        /// <summary>Show or hide a numbered choice button (Task 35 Part C). The button is an
        /// ordinary scene actor, so this is the same show/hide every sheet can write itself.</summary>
        public static void SetChoiceVisible(EventContext context, string thing, bool visible)
            => SetActive(context, thing, visible);

        /// <summary><c>set speaker to &lt;name&gt;</c> (Task 35 Part B): writes the scene's own
        /// <c>SpeakerLabel</c> and leaves the portrait art alone. The runtime already recorded the
        /// name in the <c>Speaker</c> global; an empty name clears the label.</summary>
        public static void SetSpeaker(string name)
        {
            if (SetLabel(SpeakerLabelActor, name))
                return;
            WarnOnce($"I couldn't find the speaker's label. Create a UIControl actor named \u201C{SpeakerLabelActor}\u201D with a Label (the portrait actor is separate). Labels in this scene: {ControlActorNames<FlaxEngine.GUI.Label>()}.");
        }

        /// <summary><c>set color of &lt;thing&gt; to &lt;color&gt;</c>: tints a control ("r g b" or "r g b a", 0-1).</summary>
        public static void SetControlColor(string thing, string color)
        {
            if (string.IsNullOrEmpty(thing) || string.IsNullOrEmpty(color))
            {
                WarnOnce("\u201Cset color of\u201D needs a thing and a color — like \u201Cset color of HeartIcon to \"1 0 0\"\u201D.");
                return;
            }
            if (!TryParseColor(color, out var c))
            {
                WarnOnce($"I couldn't parse \u201C{color}\u201D as a control color — use \u201C\"r g b\"\u201D or \u201C\"r g b a\"\u201D with 0-1 floats.");
                return;
            }
            if (!SetControl<FlaxEngine.GUI.Image>(thing, control => control.Color = c))
                WarnOnce($"\u201Cset color of {thing}\u201D needs an actor with an Image on a UIControl (I couldn't find one called \u201C{thing}\u201D). Images in this scene: {ControlActorNames<FlaxEngine.GUI.Image>()}.");
        }

        /// <summary><c>set progress of &lt;thing&gt; to &lt;value&gt;</c>: fills a ProgressBar.
        /// Accepts 0-1 (e.g. 0.5) or 0-100 (e.g. 50) and normalizes to the bar's 0-1 range.</summary>
        public static void SetProgress(string thing, double value, bool reveal = true)
        {
            if (string.IsNullOrEmpty(thing))
            {
                WarnOnce("\u201Cset progress of\u201D needs the name of the progress bar — like \u201Cset progress of HealthBar to 0.5\u201D.");
                return;
            }
            double progress = value > 1 ? value / 100.0 : value;
            if (progress < 0) progress = 0;
            if (progress > 1) progress = 1;
            if (!SetControl<FlaxEngine.GUI.ProgressBar>(thing, bar =>
            {
                bar.Minimum = 0;
                bar.Maximum = 1;
                bar.Value = (float)progress;
            }, reveal))
                WarnOnce($"\u201Cset progress of {thing}\u201D needs an actor with a ProgressBar on a UIControl (I couldn't find one called \u201C{thing}\u201D). Progress bars in this scene: {ControlActorNames<FlaxEngine.GUI.ProgressBar>()}.");
        }

        /// <summary><c>set slider &lt;thing&gt; to &lt;value&gt;</c>: moves a Slider.
        /// Accepts 0-1 (e.g. 0.5) or 0-100 (e.g. 50) and normalizes to the slider's 0-100 range.</summary>
        public static void SetSlider(string thing, double value)
        {
            if (string.IsNullOrEmpty(thing))
            {
                WarnOnce("\u201Cset slider\u201D needs the name of the slider — like \u201Cset slider HealthBar to 50\u201D.");
                return;
            }
            double sliderValue = value <= 1 ? value * 100.0 : value;
            if (sliderValue < 0) sliderValue = 0;
            if (sliderValue > 100) sliderValue = 100;
            if (!SetControl<FlaxEngine.GUI.Slider>(thing, slider =>
            {
                slider.Minimum = 0;
                slider.Maximum = 100;
                slider.Value = (float)sliderValue;
            }))
                WarnOnce($"\u201Cset slider {thing}\u201D needs an actor with a Slider on a UIControl (I couldn't find one called \u201C{thing}\u201D). Sliders in this scene: {ControlActorNames<FlaxEngine.GUI.Slider>()}.");
        }

        /// <summary>Loads a texture by name, ignoring folder and extension (mirrors <see cref="LoadAudioClip"/>).
        /// Shared with <see cref="CursorView"/>, which swaps its frames through the same index.</summary>
        internal static FlaxEngine.Texture LoadTexture(string name)
        {
            var index = TextureIndex();
            return index.TryGetValue(AssetNames.Key(name), out Guid id) ? Content.Load<FlaxEngine.Texture>(id) : null;
        }

        private static Dictionary<string, Guid> TextureIndex()
        {
            var index = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            foreach (Guid id in Content.GetAllAssetsByType(typeof(FlaxEngine.Texture)))
            {
                if (!Content.GetAssetInfo(id, out AssetInfo info))
                    continue;
                string key = AssetNames.Key(info.Path);
                if (key.Length == 0 || index.ContainsKey(key))
                    continue;
                index[key] = id;
            }
            return index;
        }

        private static string AvailableTextureNames()
        {
            var names = new List<string>(TextureIndex().Keys);
            if (names.Count == 0)
                return "(none)";
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return string.Join(", ", names);
        }

    }
}
