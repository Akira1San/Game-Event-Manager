using Game;

// Task 50 Part B: `talk to` / `when dialogue ends`, the conversation index with its near-miss,
// a running conversation's cursor (lines, jumps, `-> end`) and the hot-reload swap.
partial class Program
{
    // Parses a conversation the way the loader does: the name comes from the file name.
    static DialogueProgram Conversation(string source, string name = "Test.dialog")
        => new DialogueFileParser().Parse(source, name);

    static void RunDialogueRunnerTests()
    {
static void TickSeconds(EventRuntime engine, int seconds)
{
    for (int i = 0; i < seconds; i++)
        engine.Tick(engine.Time + 1);
}

// ------------------------------------------------------------------
// Task 50 Part B: the two words
// ------------------------------------------------------------------

var talkSpec = parser.Parse("when NPC is clicked\n  talk to \"Innkeeper\"\n");
var talkNode = talkSpec.Events[0].Body[0].Statement as TalkNode;
Check(talkNode != null && talkNode.Value is TextValue talkName && talkName.Text == "Innkeeper",
    "`talk to \"Innkeeper\"` parses to a TalkNode carrying the conversation's name");

var talkVariableSpec = parser.Parse("when NPC is clicked\n  talk to my Conversation\n");
Check(talkVariableSpec.Events[0].Body[0].Statement is TalkNode talkVariable &&
      talkVariable.Value is VariableValue talkVariableName && talkVariableName.Name == "Conversation",
    "`talk to my Conversation` takes the name from a variable");
ExpectParseError("when NPC is clicked\n  talk to\n", "needs the conversation's name",
    "`talk to` without a name is a friendly error");

var dialogueEnds = TriggerClassifier.Classify(parser.Parse("when dialogue ends\n  set Done to 1\n").Events[0]);
Check(dialogueEnds.Kind == TriggerKind.DialogueEnds,
    "`when dialogue ends` classifies to DialogueEnds");

// ------------------------------------------------------------------
// Task 50 Part B: the conversation index
// ------------------------------------------------------------------

const string innkeeperDialog =
    "== greet ==\n" +
    "@speaker Innkeeper\n" +
    "@portrait InnkeeperPortrait innkeeper\n" +
    "A warm room, three coins a night. Interested?\n" +
    "> I'll take it. -> rent\n" +
    "> Just looking. -> browse\n" +
    "\n" +
    "== rent ==\n" +
    "@flag RentedRoom\n" +
    "Third door on the left. Sleep well.\n" +
    "-> end\n" +
    "\n" +
    "== browse ==\n" +
    "Suit yourself. The door is always open.\n" +
    "-> end\n";

var library = new DialogueLibrary();
library.Set("Innkeeper", Conversation(innkeeperDialog, "Innkeeper.dialog"));
Check(library.Count == 1 && library.Find("innkeeper") != null,
    "the index finds a conversation by name, ignoring case");
Check(library.Find("Nobody") == null && library.Suggest("Inkeeper") == "Innkeeper",
    "an unknown name finds nothing, and the near-miss suggests the real one");
string missingMessage = library.MissingMessage("Inkeeper");
Check(missingMessage.Contains("Innkeeper") && missingMessage.Contains(".dialog"),
    $"the missing-conversation warning names the near-miss and where the file belongs -> {missingMessage}");

library.SetError("Broken", "Broken.dialog line 3: I don't know the tag `@emote`");
Check(library.Find("Broken") == null && library.MissingMessage("Broken").Contains("@emote"),
    "a file that never parsed reports its own error instead of \"not found\"");

// ------------------------------------------------------------------
// Task 50 Part B: a conversation plays — lines, choices, a pick, `-> end`
// ------------------------------------------------------------------

var convWorld = new FakeWorld();
var convEngine = FreshEngine(convWorld);
var convNpc = new FakeActor("Innkeeper");
var convPortrait = new FakeActor("InnkeeperPortrait");
var convChoice1 = new FakeActor("Choice1");
var convChoice2 = new FakeActor("Choice2");
foreach (var actor in new[] { convNpc, convPortrait, convChoice1, convChoice2 })
    convWorld.AddActor(actor);
convEngine.Dialogues.Set("Innkeeper", Conversation(innkeeperDialog, "Innkeeper.dialog"));
var convLabels = new Dictionary<string, string>();
var convVisible = new Dictionary<string, bool>();
var convWarnings = new List<string>();
convEngine.OnSetText = (context, thing, value, reveal) => convLabels[thing] = value.AsText();
convEngine.OnSetChoiceVisible = (context, thing, visible) => convVisible[thing] = visible;
convEngine.OnRuntimeWarning = message => convWarnings.Add(message);
convEngine.AddSheet(convNpc, parser.Parse(@"
when game starts
  talk to ""Innkeeper""

when dialogue ends
  set Ended to Ended + 1
"));
convEngine.SessionStarted();
convEngine.Tick(0);

var greetConversation = convEngine.Runner.For(convNpc);
Check(greetConversation != null && greetConversation.Node != null && greetConversation.Node.Name == "greet",
    "`talk to` starts the conversation at the entry node in the same tick");
Check(convEngine.Variables.GetGlobal("Speaker").AsText() == "Innkeeper",
    "the first line's `@speaker` ran through the ordinary `set speaker` node");
Check(!convEngine.Choices.Sets.Any(set => ReferenceEquals(set.Owner, convNpc)),
    "the choices wait until the greeting has finished typing");

const string greeting = "A warm room, three coins a night. Interested?";
convEngine.Tick(0.2);
Check(convLabels.ContainsKey("DialogLabel") && convLabels["DialogLabel"].Length > 0 &&
      convLabels["DialogLabel"].Length < greeting.Length &&
      greeting.StartsWith(convLabels["DialogLabel"]),
    $"the conversation types out at the file's speed (got \"{(convLabels.ContainsKey("DialogLabel") ? convLabels["DialogLabel"] : "")}\")");

TickSeconds(convEngine, 3);
Check(convLabels["DialogLabel"] == greeting,
    "the greeting finishes in full");
Check(convChoice1 != null && convVisible.ContainsKey("Choice1") && convVisible["Choice1"] &&
      convLabels["Choice1"] == "1. I'll take it." && convLabels["Choice2"] == "2. Just looking.",
    "the choices are numbered and shown once the last line finishes");
Check(convEngine.Backlog.Count == 1 && convEngine.Backlog.Lines[0].Text == "Innkeeper: " + greeting,
    "the line joined the backlog as `speaker: text`");

convEngine.RaiseClick(convChoice1, TriggerKind.Clicked);
convEngine.Tick(0.1);
Check(convEngine.Variables.GetLocal(convNpc, "picked choice").AsNumber() == 1,
    "picking the first button still writes `my picked choice`");
Check(convEngine.Runner.For(convNpc) is DialogueConversation afterPick && afterPick.Node.Name == "rent",
    "the pick jumps the tree to that choice's node");
Check(convEngine.Variables.GetLocal(convNpc, "RentedRoom").Kind == ValueKind.Boolean,
    "entering the node sets its `@flag`");

TickSeconds(convEngine, 2);
Check(convEngine.Variables.GetGlobal("Ended").AsNumber() == 1 && convEngine.Runner.For(convNpc) == null,
    "`-> end` closes the conversation and answers `when dialogue ends` exactly once");
Check(convLabels["DialogLabel"] == "",
    "`-> end` runs its `clear dialogue`, so the line does not linger");
TickSeconds(convEngine, 1);
Check(convEngine.Variables.GetGlobal("Ended").AsNumber() == 1,
    "`when dialogue ends` does not fire again on later ticks");

// `when dialogue ends` belongs to the sheet that talked, not to every sheet in the scene.
var otherNpc = new FakeActor("Quiet");
convWorld.AddActor(otherNpc);
convEngine.AddSheet(otherNpc, parser.Parse("when dialogue ends\n  set OtherEnded to OtherEnded + 1\n"));
convEngine.RaiseClick(convNpc, TriggerKind.Clicked);
TickSeconds(convEngine, 4);
Check(convEngine.Variables.GetGlobal("OtherEnded").Kind == ValueKind.None,
    "another sheet's `when dialogue ends` stays silent — the ending is raised on the sheet that talked");

// ------------------------------------------------------------------
// Task 50 Part B: jumps, running out, and the replaced conversation
// ------------------------------------------------------------------

var jumpWorld = new FakeWorld();
var jumpEngine = FreshEngine(jumpWorld);
var jumpNpc = new FakeActor("Guide");
jumpWorld.AddActor(jumpNpc);
string jumpText = "";
jumpEngine.OnSetText = (context, thing, value, reveal) => jumpText = value.AsText();
jumpEngine.Dialogues.Set("Guide", Conversation(
    "== a ==\n" +
    "First.\n" +
    "-> b\n" +
    "\n" +
    "== b ==\n" +
    "Second.\n" +
    "-> end\n", "Guide.dialog"));
jumpEngine.AddSheet(jumpNpc, parser.Parse(@"
when me is clicked
  talk to ""Guide""

when dialogue ends
  set Finished to Finished + 1
"));
jumpEngine.Tick(0);
jumpEngine.RaiseClick(jumpNpc, TriggerKind.Clicked);
// The click drains on the first tick (the line is cleared and starts typing) and the next one
// reveals the first characters, so both ticks need to move the clock.
jumpEngine.Tick(0.05);
jumpEngine.Tick(0.15);
Check(jumpText.Length > 0 && "First.".StartsWith(jumpText),
    $"the first node types its line (got \"{jumpText}\")");
Check(jumpEngine.Runner.For(jumpNpc) is DialogueConversation onFirst && onFirst.Node.Name == "a",
    "the line still typing holds the cursor on its node");
TickSeconds(jumpEngine, 1);
Check(jumpEngine.Runner.For(jumpNpc) is DialogueConversation onSecond && onSecond.Node.Name == "b",
    "a finished line jumps to the next node in the same tick");
jumpEngine.Tick(jumpEngine.Time + 0.1);
Check(jumpText.Length > 0 && "Second.".StartsWith(jumpText),
    $"the node it jumped to starts typing its own line (got \"{jumpText}\")");
TickSeconds(jumpEngine, 2);
Check(jumpEngine.Variables.GetGlobal("Finished").AsNumber() == 1,
    "the second node's `-> end` ends the conversation");

// A node with nowhere to go runs out, which also closes the conversation.
var runOutWorld = new FakeWorld();
var runOutEngine = FreshEngine(runOutWorld);
var runOutNpc = new FakeActor("Guard");
runOutWorld.AddActor(runOutNpc);
runOutEngine.Dialogues.Set("Guard", Conversation("== only ==\nNothing more to say.\n", "Guard.dialog"));
runOutEngine.AddSheet(runOutNpc, parser.Parse(@"
when game starts
  talk to ""Guard""

when dialogue ends
  set Finished to Finished + 1
"));
runOutEngine.SessionStarted();
TickSeconds(runOutEngine, 2);
Check(runOutEngine.Variables.GetGlobal("Finished").AsNumber() == 1 && runOutEngine.Runner.Count == 0,
    "a node with no choices and no jump runs out, which closes the conversation");

// A second `talk to` replaces the running conversation, quietly.
var replaceWorld = new FakeWorld();
var replaceEngine = FreshEngine(replaceWorld);
var replaceNpc = new FakeActor("Innkeeper");
replaceWorld.AddActor(replaceNpc);
replaceEngine.OnSetText = (context, thing, value, reveal) => { };
replaceEngine.Dialogues.Set("Innkeeper", Conversation(innkeeperDialog, "Innkeeper.dialog"));
replaceEngine.AddSheet(replaceNpc, parser.Parse(@"
when me is clicked
  talk to ""Innkeeper""

when dialogue ends
  set Ended to Ended + 1
"));
replaceEngine.Tick(0);
replaceEngine.RaiseClick(replaceNpc, TriggerKind.Clicked);
replaceEngine.Tick(0.1);
replaceEngine.RaiseClick(replaceNpc, TriggerKind.Clicked);
replaceEngine.Tick(0.1);
Check(replaceEngine.Runner.Count == 1,
    "a second `talk to` from the same sheet leaves exactly one conversation playing");
Check(replaceEngine.Variables.GetGlobal("Ended").Kind == ValueKind.None,
    "a replaced conversation does not answer `when dialogue ends` — nothing closed, it was cut off");
Check(replaceEngine.Runner.For(replaceNpc) is DialogueConversation restarted &&
      restarted.Node.Name == "greet" && restarted.LineIndex == 1,
    "the replacing conversation starts again at its entry node");

// ------------------------------------------------------------------
// Task 50 Part B: the missing file, the gate and hot reload
// ------------------------------------------------------------------

var missWorld = new FakeWorld();
var missEngine = FreshEngine(missWorld);
var missNpc = new FakeActor("Innkeeper");
missWorld.AddActor(missNpc);
var missWarnings = new List<string>();
missEngine.OnRuntimeWarning = message => missWarnings.Add(message);
missEngine.Dialogues.Set("Innkeeper", Conversation(innkeeperDialog, "Innkeeper.dialog"));
missEngine.AddSheet(missNpc, parser.Parse("when me is clicked\n  talk to \"Inkeeper\"\n"));
missEngine.Tick(0);
missEngine.RaiseClick(missNpc, TriggerKind.Clicked);
missEngine.Tick(0.1);
missEngine.RaiseClick(missNpc, TriggerKind.Clicked);
missEngine.Tick(0.1);
Check(missWarnings.Count == 1 && missWarnings[0].Contains("Innkeeper") &&
      missWarnings[0].Contains(".dialog"),
    $"a typo'd `talk to` warns once, naming the near-miss and the folder -> {(missWarnings.Count > 0 ? missWarnings[0] : "(no warning)")}");
Check(missEngine.Runner.Count == 0,
    "the missing conversation starts nothing, so the sheet carries on");

var gateWorld = new FakeWorld();
var gateEngine = FreshEngine(gateWorld);
var gateNpc = new FakeActor("Guard");
gateWorld.AddActor(gateNpc);
string gateText = "(untouched)";
gateEngine.OnSetText = (context, thing, value, reveal) => gateText = value.AsText();
gateEngine.Dialogues.Set("Guard", Conversation(
    "== a ==\n" +
    "@if my Gold is higher than 5\n" +
    "You can afford it.\n" +
    "-> end\n", "Guard.dialog"));
gateEngine.AddSheet(gateNpc, parser.Parse(@"
when game starts
  talk to ""Guard""

when dialogue ends
  set Finished to Finished + 1
"));
gateEngine.SessionStarted();
gateEngine.Tick(0);
Check(gateEngine.Backlog.Count == 0 && gateText != "You can afford it.",
    "a line under a false `@if` is skipped, so it never types or reaches the backlog");
TickSeconds(gateEngine, 1);
Check(gateEngine.Variables.GetGlobal("Finished").AsNumber() == 1,
    "a node whose every line is gated out runs out, which closes the conversation");

// Saving a conversation mid-play swaps it on the next tick, keeping the writer's place.
var reloadWorld = new FakeWorld();
var reloadEngine = FreshEngine(reloadWorld);
var reloadNpc = new FakeActor("Guide");
reloadWorld.AddActor(reloadNpc);
string reloadText = "";
reloadEngine.OnSetText = (context, thing, value, reveal) => reloadText = value.AsText();
reloadEngine.Dialogues.Set("Guide", Conversation(
    "== a ==\n" +
    "First version.\n" +
    "Second version.\n" +
    "-> end\n", "Guide.dialog"));
reloadEngine.AddSheet(reloadNpc, parser.Parse("when game starts\n  talk to \"Guide\"\n"));
reloadEngine.SessionStarted();
reloadEngine.Tick(0);
Check(reloadEngine.Runner.For(reloadNpc) is DialogueConversation reloading && reloading.Node.Name == "a",
    "the first version is playing");
reloadEngine.Dialogues.Set("Guide", Conversation(
    "== a ==\n" +
    "First version.\n" +
    "Second version, edited.\n" +
    "-> end\n", "Guide.dialog"));
// One second finishes the first line and starts the edited second one, and a tenth of a
// second reveals its first characters.
TickSeconds(reloadEngine, 1);
reloadEngine.Tick(reloadEngine.Time + 0.1);
Check(reloadText.Length > 0 && "Second version, edited.".StartsWith(reloadText),
    $"a saved conversation swaps in mid-play, so the next line is the edited one (got \"{reloadText}\")");
TickSeconds(reloadEngine, 2);
Check(reloadEngine.Runner.Count == 0,
    "the edited tree's `-> end` still closes the conversation");

// ------------------------------------------------------------------
// Task 50 Part C: the one voice-over channel
// ------------------------------------------------------------------

var voiceWorld = new FakeWorld();
var voiceEngine = FreshEngine(voiceWorld);
var voiceNpc = new FakeActor("Narrator");
voiceWorld.AddActor(voiceNpc);
var voiceClips = new List<string>();
int voiceStops = 0;
voiceEngine.OnSetText = (context, thing, value, reveal) => { };
voiceEngine.OnPlayVoice = (context, clip) => voiceClips.Add(clip);
voiceEngine.OnStopVoice = () => voiceStops++;
voiceEngine.Dialogues.Set("Narrator", Conversation(
    "== a ==\n" +
    "@voice narrator_line\n" +
    "One line.\n" +
    "Two line.\n" +
    "-> end\n", "Narrator.dialog"));
voiceEngine.AddSheet(voiceNpc, parser.Parse("when game starts\n  talk to \"Narrator\"\n"));
voiceEngine.SessionStarted();
voiceEngine.Tick(0);
Check(voiceEngine.Voice.Clip == "narrator_line" && voiceClips.Count == 1 &&
      ReferenceEquals(voiceEngine.Voice.Owner, voiceNpc),
    "a line's `@voice` starts its clip on the one channel, owned by the sheet that talked");
TickSeconds(voiceEngine, 1);
Check(voiceClips.Count == 1 && voiceEngine.Voice.Clip == "narrator_line",
    "a line whose `@voice` did not change never restarts the clip, so it carries over the node");
voiceEngine.Tick(voiceEngine.Time + 0.1);
Check(voiceEngine.SkipTyping(), "the second line is still revealing, so a click skips it");
Check(voiceEngine.Voice.Clip == "" && voiceStops == 1,
    "click-to-skip cuts the voice-over channel");
TickSeconds(voiceEngine, 1);
Check(voiceEngine.Runner.Count == 0,
    "the skipped line was the node's last, so the conversation ends after it");

var clipWorld = new FakeWorld();
var clipEngine = FreshEngine(clipWorld);
var clipNpc = new FakeActor("Bard");
clipWorld.AddActor(clipNpc);
var clipPlays = new List<string>();
int clipStops = 0;
clipEngine.OnSetText = (context, thing, value, reveal) => { };
clipEngine.OnPlayVoice = (context, clip) => clipPlays.Add(clip);
clipEngine.OnStopVoice = () => clipStops++;
clipEngine.Dialogues.Set("Bard", Conversation(
    "== a ==\n" +
    "@voice first_clip\n" +
    "One.\n" +
    "@voice second_clip\n" +
    "Two.\n" +
    "-> end\n", "Bard.dialog"));
clipEngine.AddSheet(clipNpc, parser.Parse("when game starts\n  talk to \"Bard\"\n"));
clipEngine.SessionStarted();
clipEngine.Tick(0);
Check(clipPlays.Count == 1 && clipEngine.Voice.Clip == "first_clip",
    "the node's first voice-over starts");
TickSeconds(clipEngine, 1);
Check(clipPlays.Count == 2 && clipPlays[1] == "second_clip" && clipEngine.Voice.Clip == "second_clip",
    "a changed `@voice` replaces the clip on the channel, one voice at a time");
TickSeconds(clipEngine, 2);
Check(clipEngine.Voice.Clip == "" && clipStops == 1,
    "the close cuts the voice-over, so no clip outlives the conversation");

// `clear dialogue` is the sheet's own way to put a conversation away, so it cuts the voice too.
var clearVoiceWorld = new FakeWorld();
var clearVoiceEngine = FreshEngine(clearVoiceWorld);
var clearVoiceNpc = new FakeActor("Crier");
clearVoiceWorld.AddActor(clearVoiceNpc);
int clearVoiceStops = 0;
clearVoiceEngine.OnSetText = (context, thing, value, reveal) => { };
clearVoiceEngine.OnPlayVoice = (context, clip) => { };
clearVoiceEngine.OnStopVoice = () => clearVoiceStops++;
clearVoiceEngine.Dialogues.Set("Crier", Conversation(
    "== a ==\n" +
    "@voice town_cry\n" +
    "Hear ye, hear ye, the whole long announcement.\n" +
    "-> end\n", "Crier.dialog"));
clearVoiceEngine.AddSheet(clearVoiceNpc, parser.Parse(@"
when game starts
  talk to ""Crier""

when message ""close dialogue"" arrives
  clear dialogue
"));
clearVoiceEngine.SessionStarted();
clearVoiceEngine.Tick(0);
clearVoiceEngine.Tick(clearVoiceEngine.Time + 0.1);
clearVoiceEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.Message, Name = "close dialogue" });
clearVoiceEngine.Tick(clearVoiceEngine.Time + 0.2);
Check(clearVoiceEngine.Voice.Clip == "" && clearVoiceStops == 1,
    "`clear dialogue` cuts the voice-over as well as the line");

// ------------------------------------------------------------------
// Task 50 Part C: the jump-hop guard and a sheet that listens to the pick
// ------------------------------------------------------------------

var loopWorld = new FakeWorld();
var loopEngine = FreshEngine(loopWorld);
var loopNpc = new FakeActor("Loop");
loopWorld.AddActor(loopNpc);
var loopWarnings = new List<string>();
loopEngine.OnRuntimeWarning = message => loopWarnings.Add(message);
loopEngine.Dialogues.Set("Loop", Conversation("== a ==\n-> b\n\n== b ==\n-> a\n", "Loop.dialog"));
loopEngine.AddSheet(loopNpc, parser.Parse(@"
when me is clicked
  talk to ""Loop""

when dialogue ends
  set Ended to Ended + 1
"));
loopEngine.Tick(0);
loopEngine.RaiseClick(loopNpc, TriggerKind.Clicked);
loopEngine.Tick(0.1);
loopEngine.Tick(0.2);
Check(loopWarnings.Count(warning => warning.Contains("16")) == 1,
    $"a jump-only cycle is capped at 16 hops with one warning instead of hanging the frame -> {loopWarnings.Count} warning(s): {string.Join(" || ", loopWarnings)}");
Check(loopEngine.Runner.Count == 0 && loopEngine.Variables.GetGlobal("Ended").AsNumber() == 1,
    "the cycle closes the conversation once, so `when dialogue ends` still fires");

// The pick both jumps the tree and answers a hand-written reaction beside the file.
var listenWorld = new FakeWorld();
var listenEngine = FreshEngine(listenWorld);
var listenNpc = new FakeActor("Innkeeper");
var listenChoice = new FakeActor("Choice1");
listenWorld.AddActor(listenNpc);
listenWorld.AddActor(listenChoice);
listenEngine.OnSetText = (context, thing, value, reveal) => { };
listenEngine.Dialogues.Set("Innkeeper", Conversation(
    "== greet ==\n" +
    "Which way?\n" +
    "@speed 0\n" +
    "> The road. -> end\n", "Innkeeper.dialog"));
listenEngine.AddSheet(listenNpc, parser.Parse(@"
when game starts
  talk to ""Innkeeper""

when choice picked
  set Picks to Picks + 1

when dialogue ends
  set Ended to Ended + 1
"));
listenEngine.SessionStarted();
listenEngine.Tick(0);
TickSeconds(listenEngine, 2);
listenEngine.RaiseClick(listenChoice, TriggerKind.Clicked);
listenEngine.Tick(0.1);
Check(listenEngine.Variables.GetGlobal("Picks").AsNumber() == 1,
    "a sheet's own `when choice picked` still hears the pick beside the conversation file");
Check(listenEngine.Variables.GetGlobal("Ended").AsNumber() == 1 && listenEngine.Runner.Count == 0,
    "a choice that targets `end` closes the conversation and answers `when dialogue ends`");
    }
}
