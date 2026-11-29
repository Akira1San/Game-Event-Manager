using System;
using System.Collections.Generic;

namespace Game
{
    /// <summary>
    /// The dialogue-file half of the runtime (Task 50 Part B): the conversation index beside the
    /// <c>.events</c> sheets, the two entry points <see cref="TalkTo"/> and
    /// <see cref="EnsureDialogue"/>, and the one helper a compiled line list needs to run through
    /// the ordinary statement path. Everything the conversation <em>says</em> stays in
    /// <c>.dialog</c>; the sheet here only decides when it is said.
    /// </summary>
    public partial class EventRuntime
    {
        /// <summary>The project's conversations, by file name (Task 50 Part B). The scene's loader
        /// fills it; a test fills it with <see cref="DialogueLibrary.Set"/>.</summary>
        public DialogueLibrary Dialogues = new DialogueLibrary();

        /// <summary>The conversations playing right now, one per sheet.</summary>
        public DialogueRunner Runner = new DialogueRunner();

        /// <summary>The one voice-over channel (Task 50 Part C): a line's <c>@voice</c> clip plays
        /// here, and a new clip, a skip or the close cuts it.</summary>
        public VoiceChannel Voice = new VoiceChannel();

        /// <summary>Plays one voice-over clip (the bridge resolves the name the way <c>play
        /// sound</c> does). One channel, so the bridge stops what it had.</summary>
        public Action<EventContext, string> OnPlayVoice = (context, clip) => { };

        /// <summary>Stops the voice-over source (a skip, a clear, the close).</summary>
        public Action OnStopVoice = () => { };

        /// <summary>One warning per name, so a `talk to` in an `every` block stays quiet after the
        /// first miss.</summary>
        private readonly HashSet<string> warnedConversations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Runs a compiled statement list on a sheet (Task 50 Part B). A dialogue line is already
        /// the Task 35 nodes a hand-written sheet would write, so this hands them to the ordinary
        /// statement path — which is what keeps a speed change, click-to-skip, the backlog and the
        /// choice numbering behaving exactly as they do in a sheet that wrote them by hand.
        /// </summary>
        public void RunStatements(EventContext context, IReadOnlyList<StatementNode> statements)
        {
            if (context == null || statements == null || statements.Count == 0)
                return;
            SheetInstance sheet = context.Sheet ?? FindSheetFor(context.Me);
            if (sheet == null)
                return;
            var ev = new EventNode { Line = statements[0].Line };
            for (int i = 0; i < statements.Count; i++)
                ev.Body.Add(new BodyLineNode { Line = statements[i].Line, Statement = statements[i] });
            RunBody(sheet, ev, context, 0, true);
        }

        /// <summary>
        /// <c>talk to "&lt;name&gt;"</c> (Task 50 Part B): finds the conversation by name — folder,
        /// extension and case ignored, the way every other name in the language resolves — and runs
        /// it on this sheet. A missing file warns once, naming the near-miss and where the file
        /// belongs, and does nothing else, so a typo never stops the sheet.
        /// </summary>
        public DialogueConversation TalkTo(EventContext context, string name)
        {
            if (context == null)
                return null;
            string wanted = (name ?? "").Trim();
            DialogueProgram program = Dialogues.Find(wanted);
            if (program == null)
            {
                if (warnedConversations.Add(wanted))
                    OnRuntimeWarning(Dialogues.MissingMessage(wanted));
                return null;
            }
            warnedConversations.Remove(wanted);
            return EnsureDialogue(context, program);
        }

        /// <summary>
        /// Starts the given tree on this sheet, replacing whatever conversation it was already
        /// running: the old tree is dropped without `when dialogue ends` (nothing closed — it was
        /// replaced), its choice buttons are hidden so a click cannot answer the wrong
        /// conversation, and the new entry node plays at once.
        /// </summary>
        public DialogueConversation EnsureDialogue(EventContext context, DialogueProgram program)
        {
            if (context == null || program == null)
                return null;
            Runner.Stop(context.Me);
            HideChoicesFor(context.Me);
            return Runner.Start(this, context, program);
        }

        /// <summary>
        /// Starts a dialogue line's voice-over, or cuts the channel for an empty name. One channel:
        /// a new clip replaces whatever was playing, and the clip is not restarted for a line whose
        /// <c>@voice</c> did not change (the compile table emits the node only on a change), so one
        /// clip carries across a node's lines and across nodes, like <c>@speaker</c>.
        /// </summary>
        public void PlayVoice(EventContext context, string clip)
        {
            if (context == null)
                return;
            string name = (clip ?? "").Trim();
            if (name.Length == 0)
            {
                CutVoice(context.Me);
                return;
            }
            Voice.Start(context.Me, name);
            OnPlayVoice(context, name);
        }

        /// <summary>
        /// Cuts the voice channel (Task 50 Part C): a click-to-skip, <c>clear dialogue</c>, the close
        /// of the conversation or a removed actor. A clip another sheet is still speaking is left
        /// alone, so one NPC's skip never silences the other's line. True when it stopped.
        /// </summary>
        public bool CutVoice(object owner = null)
        {
            if (!Voice.Cut(owner))
                return false;
            OnStopVoice();
            return true;
        }

        /// <summary>Takes this sheet's numbered choices off the screen (they belong to the
        /// conversation that was replaced, not to the one that just started).</summary>
        private void HideChoicesFor(object owner)
        {
            var set = Choices.Take(owner);
            if (set == null)
                return;
            foreach (var option in set.Options)
                OnSetChoiceVisible(set.Context, option.Button, false);
        }
    }
}
