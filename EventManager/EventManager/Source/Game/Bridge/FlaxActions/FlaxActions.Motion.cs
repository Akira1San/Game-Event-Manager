using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary><c>tween &lt;thing&gt; position/scale/alpha/color to ... in ...</c>: starts a
        /// coroutine-style tween updated in <see cref="Step"/>.</summary>
        private static void StartTween(EventContext context, ActionSpec spec)
        {
            var subject = ResolveThing(context, spec.Thing) as Actor;
            if (subject == null)
            {
                WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to tween.");
                return;
            }
            UIControl ui = subject as UIControl ?? subject.FindActor<UIControl>();
            var track = new TweenTrack
            {
                Subject = subject,
                Name = subject.Name,
                Kind = spec.TweenProperty,
                Duration = spec.Duration,
                Easing = spec.Easing,
            };

            switch (spec.TweenProperty)
            {
                case TweenKind.Position:
                {
                    Vector3 from;
                    Vector3 to;
                    if (spec.TweenTarget == "there")
                    {
                        Vector3? clicked = LastClickPosition;
                        if (!clicked.HasValue)
                        {
                            WarnOnce("\u201Ctween \u2026 position to there\u201D needs a clicked position first \u2014 click somewhere in the scene to set it.");
                            return;
                        }
                        // An aimed tween is one line through world space: its start is where the
                        // prop sits now and its end is the clicked ground point, both captured here
                        // once. `Actor.Position` is already a world position (Flax keeps the
                        // parent-local one in `LocalPosition`), so the tick writes the interpolated
                        // point straight back: a parent that walks or turns during the flight can
                        // neither bend the path nor move where it lands. Converting the point into
                        // the parent's space first — as this used to — put the prop at `click -
                        // hero`, which is what made a right-click cast fly off ahead of the hero
                        // instead of at the cursor.
                        from = subject.Position;
                        to = clicked.Value;
                    }
                    else
                    {
                        var target = ResolveThing(context, spec.TweenTarget) as Actor;
                        if (target == null)
                        {
                            WarnOnce($"I couldn't find \u201C{spec.TweenTarget}\u201D for \u201Ctween {spec.Thing} position\u201D.");
                            return;
                        }
                        from = subject.Position;
                        to = target.Position;
                    }
                    track.FromX = from.X; track.FromY = from.Y; track.FromZ = from.Z;
                    track.ToX = to.X; track.ToY = to.Y; track.ToZ = to.Z;
                    break;
                }
                case TweenKind.Scale:
                {
                    double scale = spec.TweenValue == null ? spec.Number : context.Evaluate(spec.TweenValue).AsNumber();
                    Vector3 from = subject.Scale;
                    track.FromX = from.X; track.FromY = from.Y; track.FromZ = from.Z;
                    track.ToX = scale; track.ToY = scale; track.ToZ = scale;
                    break;
                }
                case TweenKind.Alpha:
                {
                    if (ui == null || ui.Control == null)
                    {
                        WarnOnce($"\u201Ctween {spec.Thing} alpha\u201D needs an actor with a UI control on a UIControl.");
                        return;
                    }
                    if (!TryGetControlColor(ui.Control, out Color alphaFrom))
                    {
                        WarnOnce($"\u201Ctween {spec.Thing} alpha\u201D needs a Label or Image control (that is where UI alpha lives).");
                        return;
                    }
                    double alpha = spec.TweenValue == null ? spec.Number : context.Evaluate(spec.TweenValue).AsNumber();
                    if (alpha < 0) alpha = 0;
                    if (alpha > 1) alpha = 1;
                    track.FromValue = alphaFrom.A;
                    track.ToValue = alpha;
                    break;
                }
                case TweenKind.Color:
                {
                    if (ui == null || ui.Control == null)
                    {
                        WarnOnce($"\u201Ctween {spec.Thing} color\u201D needs an actor with a UI control on a UIControl.");
                        return;
                    }
                    if (!TryParseColor(spec.TweenColor, out Color wanted))
                    {
                        WarnOnce($"I couldn't parse \u201C{spec.TweenColor}\u201D as a tween color — use \u201C\"r g b\"\u201D or \u201C\"r g b a\"\u201D with 0-1 floats.");
                        return;
                    }
                    if (!TryGetControlColor(ui.Control, out Color from))
                    {
                        WarnOnce($"\u201Ctween {spec.Thing} color\u201D needs a Label or Image control (that is where UI color lives).");
                        return;
                    }
                    track.FromR = from.R; track.FromG = from.G; track.FromB = from.B; track.FromA = from.A;
                    track.ToR = wanted.R; track.ToG = wanted.G; track.ToB = wanted.B; track.ToA = wanted.A;
                    break;
                }
            }

            // A new tween of the same property replaces the old one, so events can retarget
            // a move without two tweens fighting over the same transform channel.
            for (int i = LiveTweens.Count - 1; i >= 0; i--)
                if (LiveTweens[i].Subject == subject && LiveTweens[i].Track.Kind == track.Kind)
                    LiveTweens.RemoveAt(i);

            var live = new LiveTween { Subject = subject, Ui = ui, Track = track };
            if (track.Duration <= 0)
            {
                track.Advance(0);
                ApplyTween(live);
                EventsManager.Instance?.HandleTweenEnd(subject, track.Name);
                return;
            }
            LiveTweens.Add(live);
        }

        /// <summary>Writes one tick's interpolated tween values onto the actor/control.</summary>
        private static void ApplyTween(LiveTween live)
        {
            TweenTrack track = live.Track;
            switch (track.Kind)
            {
                case TweenKind.Position:
                {
                    // `Actor.Position` is a world point (the parent-local one is `LocalPosition`),
                    // so both ends of a tween are already in the same space and an aimed tween is
                    // a straight world line even while the parent walks or turns.
                    live.Subject.Position = new Vector3((float)track.X, (float)track.Y, (float)track.Z);
                    break;
                }
                case TweenKind.Scale:
                    live.Subject.Scale = new Vector3((float)track.X, (float)track.Y, (float)track.Z);
                    break;
                case TweenKind.Alpha:
                    if (live.Ui != null && live.Ui.Control != null &&
                        TryGetControlColor(live.Ui.Control, out Color alphaColor))
                    {
                        alphaColor.A = (float)track.Value;
                        SetControlColor(live.Ui.Control, alphaColor);
                    }
                    break;
                case TweenKind.Color:
                    if (live.Ui != null && live.Ui.Control != null)
                        SetControlColor(live.Ui.Control, new Color((float)track.R, (float)track.G, (float)track.B, (float)track.A));
                    break;
            }
        }

        /// <summary><c>moveplatform &lt;thing&gt; &lt;axis&gt; &lt;distance&gt; in &lt;time&gt;</c>: starts a
        /// ping-pong sweep along a world axis, tracked in <see cref="Platforms"/> and advanced
        /// each tick in <see cref="Step"/>.</summary>
        private static void StartPlatform(EventContext context, ActionSpec spec)
        {
            var subject = ResolveThing(context, spec.Thing) as Actor;
            if (subject == null)
            {
                WarnOnce($"I couldn't find \u201C{spec.Thing}\u201D to moveplatform.");
                return;
            }
            if (!spec.HasNumber || spec.Duration <= 0)
            {
                WarnOnce($"\u201Cmoveplatform {spec.Thing}\u201D needs a positive time in seconds.");
                return;
            }
            // A new platform for the same subject replaces the old one, so retargeting doesn't
            // stack two sweeps on the same actor.
            for (int i = Platforms.Count - 1; i >= 0; i--)
                if (ReferenceEquals(Platforms[i].Subject, subject))
                    Platforms.RemoveAt(i);

            Platforms.Add(new PhysicsMovement.OngoingPlatform
            {
                Subject = subject,
                Axis = spec.Dir,
                Distance = spec.Number,
                Duration = spec.Duration,
                Easing = spec.Easing,
                StartX = subject.Position.X,
                StartY = subject.Position.Y,
                StartZ = subject.Position.Z,
                Mode = ResolveMoveMode(subject, context.Sheet != null && context.Sheet.UsePhysicsMovement),
            });
        }

        private static double AxisValue(double x, double y, double z, string axis)
        {
            switch (axis)
            {
                case "x": return x;
                case "y": return y;
                case "z": return z;
                default: return 0;
            }
        }

        private static void SetAxisValue(ref Vector3 v, string axis, double value)
        {
            switch (axis)
            {
                case "x": v.X = (float)value; break;
                case "y": v.Y = (float)value; break;
                case "z": v.Z = (float)value; break;
            }
        }

        /// <summary>Applies one tick's platform delta through the subject's movement mode,
        /// mirroring <see cref="MoveSubject"/>'s mode selection.</summary>
        private static void ApplyPlatformDelta(Actor subject, Vector3 delta, PhysicsMoveMode mode, float deltaTime)
        {
            float step = deltaTime;
            switch (mode)
            {
                case PhysicsMoveMode.Transform:
                    subject.Position = subject.Position + delta;
                    break;
                case PhysicsMoveMode.Dynamic:
                {
                    RigidBody body = FindBody(subject);
                    if (body != null)
                        body.LinearVelocity = new Vector3(delta.X / step, delta.Y / step, delta.Z / step);
                    else
                        subject.Position = subject.Position + delta;
                    break;
                }
                case PhysicsMoveMode.Kinematic:
                {
                    RigidBody body = FindBody(subject);
                    if (body != null && IsAncestorOrSelf(body, subject))
                        body.AddMovement(delta);
                    else
                        subject.AddMovement(delta);
                    break;
                }
                case PhysicsMoveMode.Character:
                {
                    CharacterController character = EventSheet.FindCharacterController(subject);
                    if (character != null)
                        character.Move(delta);
                    else
                        subject.Position = subject.Position + delta;
                    break;
                }
            }
        }

    }
}
