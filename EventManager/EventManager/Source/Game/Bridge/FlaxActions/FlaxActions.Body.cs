using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        /// <summary>The posture the acting sheet is in (a sheet-less run reads its actor's own
        /// sheet, and anything unknown stands).</summary>
        private static BodyStance StanceOf(EventContext context)
        {
            if (context.Sheet != null)
                return context.Sheet.Stance;
            SheetInstance sheet = EventsManager.Instance?.Runtime?.FindSheetFor(context.Me);
            return sheet != null ? sheet.Stance : BodyStance.Stand;
        }

        /// <summary>
        /// `crouch` / `stand` / `toggle crouch` (Task_FPS Phase 2): shorten the actor's
        /// CharacterController capsule and sink the actor by half the lost height, which puts the
        /// feet back on the floor and lowers a first-person camera child with the head. The stance
        /// is mirrored into `my Stance` and the move words halve their speed while crouched. An
        /// actor with no CharacterController still crouches — there is no capsule to resize, but
        /// the lower head reads correctly (transform-mode bodies).
        /// </summary>
        private static void SetStance(EventContext context, BodyStance stance)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Ccrouch\u201D / \u201Cstand\u201D need to run on an actor's sheet \u2014 the global Game sheet has no body to posture.");
                return;
            }
            // A duct owns the posture while a body is inside it, so Ctrl released at the far end of
            // a shaft cannot stand the player up through the roof (Task_FPS Phase 9 Part A).
            if (IsVentLocked(me) && stance != BodyStance.Crouch)
            {
                WarnVentLock(me);
                return;
            }
            SheetInstance sheet = context.Sheet ?? EventsManager.Instance?.Runtime?.FindSheetFor(me);
            if (sheet == null)
                return;
            ApplyStance(context.Runtime, sheet, me, stance);
        }

        /// <summary>
        /// The stance swap itself, shared by the sheet words and the duct volume: shorten or restore
        /// the capsule, sink the body so the feet stay on the floor (a first-person camera child
        /// comes down with the head), mirror `my Stance`. <paramref name="sheet"/> is null only when
        /// the body outlived its sheet — a duct exit after a teleport — which still restores the
        /// authored capsule.
        /// </summary>
        private static void ApplyStance(EventRuntime runtime, SheetInstance sheet, Actor me, BodyStance stance)
        {
            if (me == null)
                return;
            if (sheet != null && sheet.Stance == stance)
                return;

            CharacterController controller = EventSheet.FindCharacterController(me);
            if (!StandBodies.TryGetValue(me, out CharacterBodySettings standBody))
            {
                standBody = controller != null
                    ? new CharacterBodySettings
                    {
                        Radius = controller.Radius,
                        Height = controller.Height,
                        StepOffset = controller.StepOffset,
                        SlopeLimit = controller.SlopeLimit,
                        GroundCheckDistance = sheet != null ? sheet.GroundCheckDistance : 0f,
                    }.Sanitized()
                    : new CharacterBodySettings();
                StandBodies[me] = standBody;
            }

            CharacterBodySettings body = Stance.Capsule(standBody, stance);
            if (controller != null)
            {
                controller.Height = body.Height;
                controller.Radius = body.Radius;
                controller.StepOffset = body.StepOffset;
            }

            if (stance == BodyStance.Crouch)
            {
                double drop = Stance.Sink(standBody.Height, body.Height);
                if (drop > 0.0)
                {
                    me.Position = me.Position - new Vector3(0f, (float)drop, 0f);
                    StanceSink[me] = drop;
                }
            }
            else if (StanceSink.TryGetValue(me, out double sunk) && sunk > 0.0)
            {
                me.Position = me.Position + new Vector3(0f, (float)sunk, 0f);
                StanceSink.Remove(me);
            }

            if (sheet != null)
                sheet.Stance = stance;
            runtime?.Variables.SetLocal(me, Stance.Variable, ValueBox.OfText(Stance.NameOf(stance)));
        }

        /// <summary>True while a duct volume holds this actor's stance (Task_FPS Phase 9 Part A).</summary>
        internal static bool IsVentLocked(Actor actor)
            => actor != null && VentLocked.Contains(actor);

        /// <summary>
        /// A duct volume took the actor: force the crawl posture and lock it, so no sheet line can
        /// stand the body up inside the shaft. Called once per enter by <see cref="VentVolume"/>.
        /// </summary>
        internal static void EnterVent(Actor actor)
        {
            if (actor == null)
                return;
            VentLocked.Add(actor);
            EventRuntime runtime = EventsManager.Instance?.Runtime;
            ApplyStance(runtime, runtime?.FindSheetFor(actor), actor, BodyStance.Crouch);
        }

        /// <summary>
        /// The actor left the duct: drop the lock and stand, which restores the authored capsule and
        /// undoes the sink. A body whose sheet is already gone still stands, so a teleport out of a
        /// duct cannot strand a crouched capsule.
        /// </summary>
        internal static void ExitVent(Actor actor)
        {
            if (actor == null || !VentLocked.Remove(actor))
                return;
            VentWarned.Remove(actor);
            EventRuntime runtime = EventsManager.Instance?.Runtime;
            ApplyStance(runtime, runtime?.FindSheetFor(actor), actor, BodyStance.Stand);
        }

        /// <summary>One refusal per actor: a sheet that writes `stand` every tick says it once.</summary>
        private static void WarnVentLock(Actor actor)
        {
            if (actor == null || !VentWarned.Add(actor))
                return;
            WarnOnce($"\u201C{actor.Name}\u201D is inside a duct \u2014 it stays crouched until it crawls out (Task_FPS Phase 9 Part A).");
        }

        /// <summary>
        /// Drops a crouch without moving the actor: the authored capsule comes back and the sheet
        /// is standing again, because the caller has just placed the body itself (teleport /
        /// respawn) or is discarding the scene. Never adds the sink back — that offset belonged to
        /// the old position.
        /// </summary>
        private static void ForgetStance(Actor subject)
        {
            if (subject == null)
                return;
            StanceSink.Remove(subject);
            // A warp out of a duct must not leave the posture locked behind it.
            VentLocked.Remove(subject);
            VentWarned.Remove(subject);
            if (StandBodies.TryGetValue(subject, out CharacterBodySettings standBody))
            {
                StandBodies.Remove(subject);
                CharacterController controller = EventSheet.FindCharacterController(subject);
                if (controller != null)
                {
                    CharacterBodySettings body = Stance.Capsule(standBody, BodyStance.Stand);
                    controller.Height = body.Height;
                    controller.Radius = body.Radius;
                    controller.StepOffset = body.StepOffset;
                }
            }
            SheetInstance sheet = EventsManager.Instance?.Runtime?.FindSheetFor(subject);
            if (sheet == null)
                return;
            sheet.Stance = BodyStance.Stand;
            EventsManager.Instance?.Runtime?.Variables.SetLocal(
                subject, Stance.Variable, ValueBox.OfText(Stance.StandName));
        }

        /// <summary>The pace the acting sheet is in (a sheet-less run reads its actor's own
        /// sheet, and anything unknown walks).</summary>
        private static BodyPace PaceOf(EventContext context)
        {
            if (context.Sheet != null)
                return context.Sheet.Pace;
            SheetInstance sheet = EventsManager.Instance?.Runtime?.FindSheetFor(context.Me);
            return sheet != null ? sheet.Pace : BodyPace.Walk;
        }

        /// <summary>The actor's own <c>my SprintSpeed</c>, or the default multiplier when the
        /// sheet never set one.</summary>
        private static double SprintSpeedOf(EventContext context)
        {
            EventVariables variables = context.Variables;
            object me = context.Me;
            if (variables == null || me == null || !variables.HasLocal(me, Sprint.SpeedVariable))
                return Sprint.DefaultSpeedFactor;
            return variables.GetLocal(me, Sprint.SpeedVariable).AsNumber();
        }

        /// <summary>Everything that scales a <c>move</c> speed: the stance (a crouch halves it),
        /// the pace (a sprint multiplies it) and any active aug that asked for a multiplier of its
        /// own (Task_FPS Phase 2). A crouched sprint is 1x, so neither word can be used to cheat
        /// the other.</summary>
        private static double PaceSpeedFactor(EventContext context)
            => Stance.SpeedFactor(StanceOf(context)) *
               Sprint.SpeedFactor(PaceOf(context), SprintSpeedOf(context)) *
               AugSpeedFactor(context);

        /// <summary>
        /// <c>sprint</c> / <c>walk</c> / <c>toggle sprint</c> (Task_FPS Phase 3): a pace, not a
        /// move — every <c>move</c> the sheet already writes simply runs faster or slower.
        /// <c>sprint</c> is refused while the actor's <c>my Stamina</c> is empty, so holding the key
        /// through an exhaustion does not restart it the moment a trickle comes back.
        /// </summary>
        private static void SetPace(EventContext context, BodyPace pace)
        {
            var me = context.Me as Actor;
            if (me == null)
            {
                WarnOnce("\u201Csprint\u201D / \u201Cwalk\u201D need to run on an actor's sheet \u2014 the global Game sheet has no body to pace.");
                return;
            }
            SheetInstance sheet = context.Sheet ?? EventsManager.Instance?.Runtime?.FindSheetFor(me);
            if (sheet == null)
                return;
            // From here on the sheet is using the pace words, so the bridge may manage its pool.
            sheet.UsesPace = true;
            EventVariables variables = context.Variables ?? EventsManager.Instance?.Runtime?.Variables;
            if (pace == BodyPace.Sprint && variables != null && variables.HasLocal(me, Sprint.StaminaVariable) &&
                !Sprint.CanSprint(variables.GetLocal(me, Sprint.StaminaVariable).AsNumber()))
                return;
            SetPace(sheet, variables, me, pace);
        }

        private static void SetPace(SheetInstance sheet, EventVariables variables, Actor actor, BodyPace pace)
        {
            if (sheet.Pace == pace)
                return;
            sheet.Pace = pace;
            variables?.SetLocal(actor, Sprint.Variable, ValueBox.OfNumber(pace == BodyPace.Sprint ? 1.0 : 0.0));
        }

        /// <summary>
        /// One tick of the stamina pool for every sheet that uses the pace words (or ticked
        /// Sprint Stamina) and declared <c>my Stamina</c>: sprinting while the body actually moves
        /// drains it, everything else refills it, and reaching 0 drops the actor back to <c>walk</c>
        /// instead of leaving a sprint its sheet thinks is still on. A sheet is left alone when it
        /// never used a pace word and did not opt in — TK_Player keeps its own <c>my Stamina</c>
        /// counter with `add` lines, and topping that up to 100 every tick would silently rewrite
        /// its hand-written sprint — and also when it has no pool at all (its sprint is free), so
        /// this never invents variables on NPCs that happen to use the pace words.
        /// </summary>
        private static void StepSprint(float deltaTime)
        {
            var runtime = EventsManager.Instance?.Runtime;
            if (runtime == null)
                return;
            EventVariables variables = runtime.Variables;
            var seen = new HashSet<Actor>();
            foreach (SheetInstance sheet in runtime.Sheets)
            {
                Actor actor = sheet.Actor as Actor;
                if (actor == null || actor.Scene == null || !seen.Add(actor))
                    continue;
                if (!Sprint.ManagesStamina(sheet.UsesPace, sheet.SprintStamina))
                    continue;
                bool moved = SprintMarks.TryGetValue(actor, out Vector3 last) &&
                             (actor.Position - last).Length > (float)Sprint.MovedEpsilon;
                SprintMarks[actor] = actor.Position;
                if (!variables.HasLocal(actor, Sprint.StaminaVariable))
                    continue;
                double stamina = variables.GetLocal(actor, Sprint.StaminaVariable).AsNumber();
                double max = variables.HasLocal(actor, Sprint.MaxStaminaVariable)
                    ? variables.GetLocal(actor, Sprint.MaxStaminaVariable).AsNumber()
                    : Sprint.DefaultStamina;
                double next = Sprint.Tick(stamina, sheet.Pace, moved, max, deltaTime);
                if (Math.Abs(next - stamina) > 1e-9)
                    variables.SetLocal(actor, Sprint.StaminaVariable, ValueBox.OfNumber(next));
                if (sheet.Pace == BodyPace.Sprint && next <= 0.0)
                    SetPace(sheet, variables, actor, BodyPace.Walk);
            }
        }

    }
}
