using System.Collections.Generic;
using FlaxEngine;
using FlaxEngine.GUI;

namespace Game
{
    /// <summary>
    /// The hover read: a thin amber box around the actor under the pointer, so a target looks
    /// like a target before anything is clicked.
    ///
    /// It reuses the selection box's own projection and box rules — <see cref="MarqueeView.TryProject"/>
    /// and <c>SelectionBoxes.Boxes</c> — so a hover box and a selection box land on exactly
    /// the same rectangle, and the scene needs no second panel class: a UIControl named
    /// <see cref="ActorName"/> with the control type <see cref="SelectionBoxPanel"/> is enough.
    /// The colour is set here, so the two boxes never read as the same thing (amber for "under the
    /// pointer", cyan for "selected").
    ///
    /// Nothing in here touches the pointer, the colliders or the click routing: the outline is a
    /// cosmetic control that answers "not over me", and the ray that decides what is hovered is
    /// the same one the cursor rules already cast. A click therefore behaves exactly as it would
    /// without the box — the box is a readout, not an input.
    ///
    /// Only an actor with an event sheet is boxed. A sheet is what makes an actor something the
    /// game reacts to (a click, a condition, a damage word); the floor, a wall or a decorative
    /// prop has none, so sweeping the pointer across the ground draws nothing.
    ///
    /// Authoring: a UIControl actor named <see cref="ActorName"/> under a UI Canvas, inactive,
    /// whose control type is <see cref="SelectionBoxPanel"/>. Without it the game still plays — it
    /// only draws no hover box, and the console says once what is missing.
    /// </summary>
    public static class HoverBoxView
    {
        /// <summary>The UIControl actor the box is drawn through.</summary>
        public const string ActorName = "HoverBox";

        /// <summary>The outline: amber, so a hover never reads as a selection.</summary>
        public static readonly Color Border = new Color(1f, 0.72f, 0.25f, 0.95f);

        /// <summary>Pixels. Thicker than a selection box, so the two are told apart by weight as
        /// well as by colour.</summary>
        public const float BorderThickness = 2f;

        private static UIControl _panelActor;
        private static bool _warnedAboutActor;
        private static bool _warnedAboutControl;
        private static readonly List<BoxSelectCandidate> Candidates = new List<BoxSelectCandidate>();
        private static readonly List<BoxScreenRect> Boxes = new List<BoxScreenRect>();

        /// <summary>
        /// Refreshes the hover box. Called once per frame after the pointer has been settled, so
        /// the box follows this frame's cursor and camera. <paramref name="pointerOverUi"/> is true
        /// when the pointer is over a UI control, which owns its own hover look and is not a world
        /// target.
        /// </summary>
        public static void Update(EventRuntime runtime, FlaxWorld world, bool pointerOverUi)
        {
            if (runtime == null || world == null)
            {
                Hide();
                return;
            }

            var target = (pointerOverUi ? null : world.HoveredActor()) as Actor;
            if (!Wants(target, runtime))
            {
                Hide();
                return;
            }

            UIControl actor = FindBox();
            if (actor == null)
            {
                WarnMissingActor();
                return;
            }
            var panel = actor.Control as SelectionBoxPanel;
            if (panel == null)
            {
                WarnMissingControl();
                return;
            }

            FlaxEngine.Camera camera = FlaxWorld.FindCamera();
            if (camera == null)
            {
                Hide();
                return;
            }

            Candidates.Clear();
            if (MarqueeView.TryProject(runtime, camera, target, runtime.Fog.Enabled,
                    runtime.Fog.LocalPlayer, out BoxSelectCandidate candidate))
                Candidates.Add(candidate);

            Float2 viewport = Screen.Size;
            Boxes.Clear();
            Boxes.AddRange(SelectionBoxes.Boxes(Candidates, viewport.X, viewport.Y));
            if (Boxes.Count == 0)
            {
                Hide();
                return;
            }

            if (!actor.IsActive)
                actor.IsActive = true;
            panel.Border = Border;
            panel.BorderThickness = BorderThickness;
            panel.SetBoxes(Boxes);
        }

        /// <summary>
        /// Whether an actor deserves the hover box: it must be alive, not a UI control, and have an
        /// event sheet. Split out so the rule reads in one place.
        /// </summary>
        public static bool Wants(Actor target, EventRuntime runtime)
        {
            if (target == null || runtime == null || !target || !target.IsActive)
                return false;
            if (target is UIControl)
                return false;
            return runtime.FindSheetFor(target) != null;
        }

        /// <summary>Puts the box away without warning: nothing hovered, nothing in view, or a
        /// scene with no camera.</summary>
        public static void Hide()
        {
            UIControl actor = FindBox();
            if (actor == null)
                return;
            SelectionBoxPanel panel = actor.Control as SelectionBoxPanel;
            if (panel != null)
                panel.Clear();
            actor.IsActive = false;
        }

        private static UIControl FindBox()
        {
            if (_panelActor != null && _panelActor.Scene != null)
                return _panelActor;
            _panelActor = Level.FindActor(ActorName) as UIControl;
            return _panelActor;
        }

        /// <summary>Forgets the panel, for stopping play or starting a new session.</summary>
        public static void Reset()
        {
            _panelActor = null;
            Candidates.Clear();
            Boxes.Clear();
        }

        /// <summary>Says once that the scene has no <see cref="ActorName"/> actor, the same
        /// treatment the selection box gets, so a play-check that sees no outline is told why.</summary>
        private static void WarnMissingActor()
        {
            if (_warnedAboutActor)
                return;
            _warnedAboutActor = true;
            Debug.LogWarning("HoverBox: add a UIControl actor named \"" + ActorName +
                "\" under a UI Canvas (control type SelectionBoxPanel) to see the box around the " +
                "actor under the pointer.");
        }

        private static void WarnMissingControl()
        {
            if (_warnedAboutControl)
                return;
            _warnedAboutControl = true;
            Debug.LogWarning("HoverBox: set the UI Control \"" + ActorName +
                "\" control type to SelectionBoxPanel to see the box around the actor under the pointer.");
        }
    }
}
