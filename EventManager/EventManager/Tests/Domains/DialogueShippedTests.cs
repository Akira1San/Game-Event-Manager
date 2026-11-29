using Game;

// Task 50 Part E: the shipped example, played both ways. `Innkeeper.events` runs the conversation
// by hand and `Innkeeper.dialog` says the same thing in a file, so one set of checks drives both:
// the greeting, both branches, the story flags, the backlog, the close and click-to-skip.
partial class Program
{
    // What one run of the Innkeeper conversation showed, whichever way it was played.
    class InnkeeperRun
    {
        public EventRuntime Engine;
        public FakeActor Npc;
        public FakeActor Choice1;
        public FakeActor Choice2;
        public readonly Dictionary<string, string> Labels = new Dictionary<string, string>();
        public readonly Dictionary<string, bool> Visible = new Dictionary<string, bool>();
        /// <summary>Every text written to any label, in order — a file's `-> end` clears the line
        /// in the same tick it finishes, so the branch is checked from what was typed.</summary>
        public readonly List<string> History = new List<string>();
        public string Speaker = "(none)";
        public string PortraitThing = "(none)";
        public string PortraitSprite = "(none)";

        public string Text(string label) => Labels.TryGetValue(label, out string text) ? text : "";

        public double Ended => Engine.Variables.GetGlobal("Ended").AsNumber();
    }

    // The shipped GameFiles folder, found from the repo root the way the other shipped-file
    // audits find it.
    static string ShippedGameFilesFolder() => Path.Combine(Path.GetDirectoryName(FindUpward("DESIGN.md"))!,
        "EventManager", "EventManager", "Source", "Game", "GameFiles");

    // Starts the conversation: the sheet by clicking the innkeeper, the file through `talk to`.
    static InnkeeperRun PlayInnkeeper(bool fromFile)
    {
        string gameFiles = ShippedGameFilesFolder();
        var world = new FakeWorld();
        var engine = FreshEngine(world);
        var npc = new FakeActor("Innkeeper");
        var portrait = new FakeActor("InnkeeperPortrait");
        var panel = new FakeActor("DialogPanel");
        var choice1 = new FakeActor("Choice1");
        var choice2 = new FakeActor("Choice2");
        foreach (FakeActor actor in new[] { npc, portrait, panel, choice1, choice2 })
            world.AddActor(actor);

        var run = new InnkeeperRun { Engine = engine, Npc = npc, Choice1 = choice1, Choice2 = choice2 };
        engine.OnSetText = (context, thing, value, reveal) =>
        {
            run.Labels[thing] = value.AsText();
            run.History.Add(value.AsText());
        };
        engine.OnSetChoiceVisible = (context, thing, visible) => run.Visible[thing] = visible;
        engine.OnSetSpeaker = (context, name) => run.Speaker = name;
        engine.OnSetPortrait = (context, thing, sprite) =>
        {
            run.PortraitThing = thing;
            run.PortraitSprite = sprite;
        };

        if (fromFile)
        {
            engine.Dialogues.Set("Innkeeper", new DialogueFileParser().Parse(
                File.ReadAllText(Path.Combine(gameFiles, "Innkeeper.dialog")), "Innkeeper.dialog"));
            // The .events half a dialogue file needs: the two words and nothing else.
            engine.AddSheet(npc, parser.Parse(@"
when me is clicked
  talk to ""Innkeeper""

when dialogue ends
  set Ended to Ended + 1
  hide DialogPanel
"));
        }
        else
        {
            engine.AddSheet(npc, parser.Parse(File.ReadAllText(Path.Combine(gameFiles, "Innkeeper.events"))));
        }

        engine.Tick(0);
        engine.RaiseClick(npc, TriggerKind.Clicked);
        engine.Tick(0.1);
        return run;
    }

    static void RunDialogueShippedTests()
    {
static void TickSeconds(EventRuntime engine, int seconds)
{
    for (int i = 0; i < seconds; i++)
        engine.Tick(engine.Time + 1);
}

const string greeting = "A warm room, three coins a night. Interested?";
const string rentedLine = "Third door on the left. Sleep well.";
const string backAgain = "Back again? The room is still three coins.";
const string browseLine = "Suit yourself. The door is always open.";

// ------------------------------------------------------------------
// Task 50 Part E: the shipped file is the shipped sheet's conversation
// ------------------------------------------------------------------

string gameFilesFolder = ShippedGameFilesFolder();
var shippedInnkeeper = DialogueFiles.LoadOne(Path.Combine(gameFilesFolder, "Innkeeper.dialog"));
Check(shippedInnkeeper.Error.Length == 0 && shippedInnkeeper.Program != null,
    $"the shipped Innkeeper.dialog parses -> {(shippedInnkeeper.Error.Length > 0 ? shippedInnkeeper.Error : "clean")}");
DialogueProgram innkeeperFile = shippedInnkeeper.Program;
Check(innkeeperFile != null && innkeeperFile.Name == "Innkeeper" && innkeeperFile.Nodes.Count == 3 &&
      innkeeperFile.Entry.Name == "greet" && innkeeperFile.Find("rent") != null && innkeeperFile.Find("browse") != null,
    "the shipped conversation is the same three nodes the hand-written sheet runs: greet, rent, browse");
Check(innkeeperFile != null && innkeeperFile.Entry.Choices.Count == 2 &&
      innkeeperFile.Entry.Choices[0].Target == "rent" && innkeeperFile.Entry.Choices[1].Target == "browse" &&
      innkeeperFile.Find("rent").EndsConversation && innkeeperFile.Find("browse").EndsConversation,
    "both of the file's choices are the sheet's two choices, and both branches close the conversation");
Check(innkeeperFile != null && innkeeperFile.Find("rent").Flags.Contains("RentedRoom") &&
      innkeeperFile.Find("rent").Flags.Contains("MetInnkeeper") &&
      innkeeperFile.Find("browse").Flags.Contains("MetInnkeeper"),
    "the file leaves the same story flags the sheet's `when choice picked` block leaves");
Check(DialogueAudit.Warnings(innkeeperFile).Count == 0 &&
      DialogueAudit.UnknownGateVariables(innkeeperFile,
          new[] { "MetInnkeeper", "RentedRoom" }).Count == 0,
    "the shipped file has no unreachable node, no jump circle and no gate over a value nothing sets");

// A tag names the lines below it, so a gate that skips its line must not swallow the change: the
// shipped greeting writes `@speaker` above the returning guest's gated line.
var gatedTags = new DialogueFileParser().Parse(
    "== greet ==\n@speaker Innkeeper\n@if my Flag is true\nBack again?\nHello.\n", "Gated.dialog");
Check(gatedTags.Entry.Lines[0].Presentation.Any(statement => statement is SetSpeakerNode) &&
      gatedTags.Entry.Lines[1].Presentation.Count == 0,
    "a tag written above a gate is kept beside that line, so the runner can apply it even when the line is skipped");
Check(DialogueAudit.GateVariables(gatedTags).SequenceEqual(new[] { "Flag" }),
    "a presentation tag above a gate adds no gate variable of its own");

// ------------------------------------------------------------------
// Task 50 Part E: one set of conversation checks, run against both
// ------------------------------------------------------------------

static void CheckInnkeeperConversation(bool fromFile)
{
    string mode = fromFile ? "Innkeeper.dialog" : "Innkeeper.events";
    var run = PlayInnkeeper(fromFile);
    EventRuntime engine = run.Engine;

    // The greeting: speaker, portrait, typing, backlog.
    Check(run.Speaker == "Innkeeper" && engine.Variables.GetGlobal("Speaker").AsText() == "Innkeeper",
        $"[{mode}] the greeting names the innkeeper as the speaker");
    Check(run.PortraitThing == "InnkeeperPortrait" && run.PortraitSprite == "innkeeper",
        $"[{mode}] the greeting gives the innkeeper a portrait");
    // One more tick so the line has revealed something: a click's body (or `talk to`) runs in the
    // drain, after that tick's typing step.
    engine.Tick(engine.Time + 0.1);
    string typed = run.Text("DialogLabel");
    Check(typed.Length > 0 && greeting.StartsWith(typed) && typed.Length < greeting.Length,
        $"[{mode}] the greeting types out instead of appearing at once -> \"{typed}\"");
    Check(engine.Backlog.Lines.Count == 1 && engine.Backlog.Lines[0].Text == "Innkeeper: " + greeting,
        $"[{mode}] the greeting joins the backlog as `speaker: text`");
    if (fromFile)
        Check(!run.Visible.ContainsKey("Choice1") || !run.Visible["Choice1"],
            $"[{mode}] no choice is drawn while the greeting is still typing — a choice is only readable once the line is");

    // Click-to-skip.
    Check(engine.SkipTyping() && run.Text("DialogLabel") == greeting,
        $"[{mode}] a click during the greeting shows the whole line at once");
    Check(!engine.SkipTyping(), $"[{mode}] the next click is not eaten by the typewriter");

    engine.Tick(engine.Time + 0.2);
    Check(run.Text("Choice1") == "1. I'll take it." && run.Text("Choice2") == "2. Just looking.",
        $"[{mode}] the two choices are numbered through ChoiceManager");
    Check(run.Visible["Choice1"] && run.Visible["Choice2"],
        $"[{mode}] both choices are drawn once the greeting has finished");

    // Branch one: I'll take it.
    engine.RaiseClick(run.Choice1, TriggerKind.Clicked);
    engine.Tick(engine.Time + 0.2);
    Check(engine.Variables.GetLocal(run.Npc, "picked choice").AsNumber() == 1,
        $"[{mode}] picking the first choice records index 1");
    Check(engine.Variables.GetLocal(run.Npc, "MetInnkeeper").AsBoolean() &&
          engine.Variables.GetLocal(run.Npc, "RentedRoom").AsBoolean(),
        $"[{mode}] the rented branch leaves both story flags");
    Check(engine.Backlog.Lines.Count == 2 &&
          engine.Backlog.Lines[1].Text == (fromFile ? "Innkeeper: " + rentedLine : "Hero: I'll take it."),
        $"[{mode}] the rented branch adds its own backlog line -> \"{(engine.Backlog.Lines.Count > 1 ? engine.Backlog.Lines[1].Text : "")}\"");
    TickSeconds(engine, 2);
    Check(run.History.Contains(rentedLine),
        $"[{mode}] the rented branch types its line in full -> \"{(run.History.Contains(rentedLine) ? rentedLine : run.Text("DialogLabel"))}\"");

    if (fromFile)
    {
        // The close: `-> end` runs `clear dialogue` and raises `when dialogue ends` exactly once.
        Check(run.Text("DialogLabel") == "" && run.Speaker == "" && run.Ended == 1,
            $"[{mode}] `-> end` puts the line and the speaker away and answers `when dialogue ends` once");
        // A return visit takes the flagged greeting and is offered no choices again.
        engine.RaiseClick(run.Npc, TriggerKind.Clicked);
        engine.Tick(engine.Time + 0.1);
        TickSeconds(engine, 2);
        Check(run.Text("DialogLabel") == backAgain && run.Ended == 2,
            $"[{mode}] a returning guest hears the story-flag line and the conversation closes again -> \"{run.Text("DialogLabel")}\"");
        Check(engine.Runner.Count == 0, $"[{mode}] nothing is left running after the close");
    }
    else
    {
        // The sheet's own close node: its panel button sends the message.
        engine.RaisePushAll(new PushSignal { Kind = TriggerKind.Message, Name = "close dialogue" });
        engine.Tick(engine.Time + 0.2);
        Check(run.Text("DialogLabel") == "" && run.Speaker == "",
            $"[{mode}] the close node empties the line and the speaker");
    }

    // Branch two: Just looking.
    var browse = PlayInnkeeper(fromFile);
    TickSeconds(browse.Engine, 2);
    browse.Engine.RaiseClick(browse.Choice2, TriggerKind.Clicked);
    browse.Engine.Tick(browse.Engine.Time + 0.2);
    Check(browse.Engine.Variables.GetLocal(browse.Npc, "picked choice").AsNumber() == 2,
        $"[{mode}] picking the second choice records index 2");
    Check(browse.Engine.Variables.GetLocal(browse.Npc, "MetInnkeeper").AsBoolean() &&
          browse.Engine.Variables.GetLocal(browse.Npc, "RentedRoom").Kind == ValueKind.None,
        $"[{mode}] the browsing branch leaves MetInnkeeper set and RentedRoom unset");
    TickSeconds(browse.Engine, 2);
    Check(browse.History.Contains(browseLine),
        $"[{mode}] the browsing branch types its own line -> \"{(browse.History.Contains(browseLine) ? browseLine : browse.Text("DialogLabel"))}\"");
    Check(browse.Engine.Backlog.Lines.Count == 2 &&
          browse.Engine.Backlog.Lines[1].Text == (fromFile ? "Innkeeper: " + browseLine : "Hero: Just looking."),
        $"[{mode}] the browsing branch's backlog line differs from the rented one");
    if (fromFile)
        Check(browse.Text("DialogLabel") == "" && browse.Ended == 1,
            $"[{mode}] the browsing branch closes the conversation too");
}

CheckInnkeeperConversation(false);
CheckInnkeeperConversation(true);
    }
}
