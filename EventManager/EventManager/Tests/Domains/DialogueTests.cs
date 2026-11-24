using Game;
using System.Text;
using System.Text.Json;

// Typewriter, portraits, choices, backlog and the shipped conversation.
partial class Program
{
    static void RunDialogueTests()
    {
// ------------------------------------------------------------------
// Task 35 Part A: the typewriter
// ------------------------------------------------------------------

var typeTextSpec = parser.Parse("when NPC is clicked\n  type text \"Hello, traveler.\" into DialogLabel speed 30\n");
var typeTextParsed = typeTextSpec.Events[0].Body[0].Statement as TypeTextNode;
Check(typeTextParsed != null && typeTextParsed.Target == "DialogLabel" &&
      typeTextParsed.Value is TextValue typedWords && typedWords.Text == "Hello, traveler." &&
      typeTextParsed.Speed is NumberValue typedSpeed && Math.Abs(typedSpeed.Value - 30) < 0.0001,
    "`type text \"…\" into DialogLabel speed 30` parses to a TypeTextNode");

var typedValueSpec = parser.Parse("when NPC is clicked\n  type text my Line into DialogLabel speed my TypeSpeed\n");
var typedValueParsed = typedValueSpec.Events[0].Body[0].Statement as TypeTextNode;
Check(typedValueParsed != null && typedValueParsed.Value is VariableValue typedLine &&
      typedLine.Name == "Line" && typedValueParsed.Speed is VariableValue typedLineSpeed &&
      typedLineSpeed.Name == "TypeSpeed",
    "`type text my Line into DialogLabel speed my TypeSpeed` takes the words and the speed from variables");

ExpectParseError("when NPC is clicked\n  type text \"hi\" DialogLabel speed 30\n",
    "`into`", "`type text` without `into` is a friendly error");
ExpectParseError("when NPC is clicked\n  type text \"hi\" into\n",
    "after `into`", "`type text` without a label is a friendly error");
ExpectParseError("when NPC is clicked\n  type text \"hi\" into DialogLabel\n",
    "speed", "`type text` without a speed is a friendly error");

var textFinishDesc = TriggerClassifier.Classify(parser.Parse("when text finishes\n  set Done to 1\n").Events[0]);
Check(textFinishDesc.Kind == TriggerKind.TextFinishes, "`when text finishes` classifies to TextFinishes");
var textOfFinishDesc = TriggerClassifier.Classify(parser.Parse("when text of DialogLabel finishes\n  set Done to 1\n").Events[0]);
Check(textOfFinishDesc.Kind == TriggerKind.TextFinishes && textOfFinishDesc.RequireName == "DialogLabel",
    "`when text of DialogLabel finishes` names one label");

var typingWorld = new FakeWorld();
var typingEngine = FreshEngine(typingWorld);
var typingNpc = new FakeActor("NPC");
var typedLabels = new Dictionary<string, string>();
typingEngine.OnSetText = (context, thing, value, reveal) => typedLabels[thing] = value.AsText();
typingEngine.AddSheet(typingNpc, parser.Parse(@"
when game starts
  type text ""Hello!"" into DialogLabel speed 10

when text finishes
  set Finishes to Finishes + 1
"));
typingEngine.SessionStarted();
typingEngine.Tick(0);
Check(typedLabels.ContainsKey("DialogLabel") && typedLabels["DialogLabel"] == "",
    "`type text` clears the label while the first character is still to come");
typingEngine.Tick(0.2);
Check(typedLabels["DialogLabel"] == "He",
    $"the line reveals at its speed (after 0.2 s at 10/s: \"He\", got \"{typedLabels["DialogLabel"]}\")");
typingEngine.Tick(0.4);
Check(typedLabels["DialogLabel"] == "Hell",
    $"the reveal keeps pace with the clock (after 0.4 s: \"Hell\", got \"{typedLabels["DialogLabel"]}\")");
Check(typingEngine.Variables.GetGlobal("Finishes").Kind == ValueKind.None,
    "a line that is still typed has not finished yet");
typingEngine.Tick(0.6);
Check(typedLabels["DialogLabel"] == "Hello!" && typingEngine.Variables.GetGlobal("Finishes").AsNumber() == 1,
    "the finished line shows in full and `when text finishes` fires once");
typingEngine.Tick(1);
Check(typingEngine.Variables.GetGlobal("Finishes").AsNumber() == 1,
    "`when text finishes` does not fire again on later ticks");

var skipWorld = new FakeWorld();
var skipEngine = FreshEngine(skipWorld);
var skipNpc = new FakeActor("NPC2");
string skipText = "";
skipEngine.OnSetText = (context, thing, value, reveal) => skipText = value.AsText();
skipEngine.AddSheet(skipNpc, parser.Parse(@"
when game starts
  type text ""Safe travels."" into DialogLabel speed 5

when text finishes
  set Finishes to Finishes + 1
"));
skipEngine.SessionStarted();
skipEngine.Tick(0);
skipEngine.Tick(0.2);
Check(skipText == "S", $"the line is mid-reveal before the skip (got \"{skipText}\")");
Check(skipEngine.SkipTyping(), "`click to skip` reports that it had something to skip");
Check(skipText == "Safe travels.", "`click to skip` shows the rest of the line at once");
skipEngine.Tick(0.1);
Check(skipEngine.Variables.GetGlobal("Finishes").AsNumber() == 1,
    "a skipped line answers `when text finishes` exactly once");
Check(!skipEngine.SkipTyping(), "a second click is not consumed by the typewriter");
skipEngine.Tick(2);
Check(skipEngine.Variables.GetGlobal("Finishes").AsNumber() == 1 && skipText == "Safe travels.",
    "a skipped line never finishes twice and keeps its full text");

var instantWorld = new FakeWorld();
var instantEngine = FreshEngine(instantWorld);
var instantNpc = new FakeActor("NPC3");
string instantText = "";
instantEngine.OnSetText = (context, thing, value, reveal) => instantText = value.AsText();
instantEngine.AddSheet(instantNpc, parser.Parse("when game starts\n  type text \"Hi\" into DialogLabel speed 0\n\nwhen text finishes\n  set Finishes to Finishes + 1\n"));
instantEngine.SessionStarted();
instantEngine.Tick(0);
Check(instantText == "Hi" && instantEngine.Variables.GetGlobal("Finishes").AsNumber() == 1,
    "speed 0 shows the whole line and finishes in the same tick");

var namedWorld = new FakeWorld();
var namedEngine = FreshEngine(namedWorld);
var namedNpc = new FakeActor("NPC4");
namedEngine.OnSetText = (context, thing, value, reveal) => { };
namedEngine.AddSheet(namedNpc, parser.Parse(@"
when game starts
  type text ""AB"" into DialogLabel speed 10
  type text ""CD"" into NameLabel speed 10

when text of NameLabel finishes
  set Named to Named + 1
"));
namedEngine.SessionStarted();
namedEngine.Tick(0);
namedEngine.Tick(0.5);
Check(namedEngine.Variables.GetGlobal("Named").AsNumber() == 1,
    "`when text of NameLabel finishes` answers that label's line once and ignores another label's");

var replaceWorld = new FakeWorld();
var replaceEngine = FreshEngine(replaceWorld);
var replaceNpc = new FakeActor("NPC5");
string replaceText = "";
replaceEngine.OnSetText = (context, thing, value, reveal) => replaceText = value.AsText();
replaceEngine.AddSheet(replaceNpc, parser.Parse(@"
when game starts
  type text ""First line"" into DialogLabel speed 10
  type text ""Second"" into DialogLabel speed 10

when text finishes
  set Finishes to Finishes + 1
"));
replaceEngine.SessionStarted();
replaceEngine.Tick(0);
replaceEngine.Tick(0.2);
Check(replaceText == "Se", $"a second `type text` into the same label replaces the line (got \"{replaceText}\")");
replaceEngine.Tick(0.6);
Check(replaceText == "Second" && replaceEngine.Variables.GetGlobal("Finishes").AsNumber() == 1,
    "only the replacing line finishes, and only once");

// ------------------------------------------------------------------
// Task 35 Part B: portraits and the speaker label
// ------------------------------------------------------------------

var portraitSpec = parser.Parse("when NPC is clicked\n  set portrait of PortraitBox to \"innkeeper\"\n");
var portraitNode = portraitSpec.Events[0].Body[0].Statement as SetPortraitNode;
Check(portraitNode != null && portraitNode.Thing == "PortraitBox" && portraitNode.Sprite == "innkeeper",
    "`set portrait of PortraitBox to \"innkeeper\"` parses to a SetPortraitNode");

var speakerSpec = parser.Parse("when NPC is clicked\n  set speaker to \"Innkeeper\"\n");
var speakerNode = speakerSpec.Events[0].Body[0].Statement as SetSpeakerNode;
Check(speakerNode != null && speakerNode.Value is TextValue speakerWords && speakerWords.Text == "Innkeeper",
    "`set speaker to \"Innkeeper\"` parses to a SetSpeakerNode");

var speakerVarSpec = parser.Parse("when NPC is clicked\n  set speaker to my SpeakerName\n");
Check(speakerVarSpec.Events[0].Body[0].Statement is SetSpeakerNode speakerVarNode &&
      speakerVarNode.Value is VariableValue speakerName && speakerName.Name == "SpeakerName" &&
      speakerName.Owner == "my",
    "`set speaker to my SpeakerName` takes the name from a variable");

ExpectParseError("when NPC is clicked\n  set portrait of PortraitBox\n",
    "sprite", "`set portrait of` without a sprite is a friendly error");
ExpectParseError("when NPC is clicked\n  set speaker \"Innkeeper\"\n",
    "`to`", "`set speaker` without `to` is a friendly error");

var dialogueWorld = new FakeWorld();
var dialogueEngine = FreshEngine(dialogueWorld);
var dialogueNpc = new FakeActor("NPC");
string speakerShown = "(none)";
string portraitThing = "(none)";
string portraitShown = "(none)";
int dialogueTextWrites = 0;
dialogueEngine.OnSetText = (context, thing, value, reveal) => dialogueTextWrites++;
dialogueEngine.OnSetSpeaker = (context, name) => speakerShown = name;
dialogueEngine.OnSetPortrait = (context, thing, sprite) =>
{
    portraitThing = thing;
    portraitShown = sprite;
};
dialogueEngine.AddSheet(dialogueNpc, parser.Parse(@"
when game starts
  set speaker to ""Innkeeper""
  set portrait of PortraitBox to ""innkeeper""
"));
dialogueEngine.SessionStarted();
dialogueEngine.Tick(0);
Check(dialogueEngine.Variables.GetGlobal("Speaker").AsText() == "Innkeeper" && speakerShown == "Innkeeper",
    "`set speaker` records the name in the `Speaker` global and hands it to the speaker label");
Check(portraitThing == "PortraitBox" && portraitShown == "innkeeper",
    "`set portrait` swaps the named actor's sprite through the bridge");
Check(dialogueTextWrites == 0,
    "neither portrait nor speaker writes the dialogue text, so a typed line keeps its place");

var clearSpeakerWorld = new FakeWorld();
var clearSpeakerEngine = FreshEngine(clearSpeakerWorld);
var clearSpeakerNpc = new FakeActor("NPC2");
string clearedSpeaker = "(untouched)";
clearSpeakerEngine.OnSetSpeaker = (context, name) => clearedSpeaker = name;
clearSpeakerEngine.AddSheet(clearSpeakerNpc, parser.Parse("when game starts\n  set speaker to \"\"\n"));
clearSpeakerEngine.SessionStarted();
clearSpeakerEngine.Tick(0);
Check(clearedSpeaker == "" && clearSpeakerEngine.Variables.GetGlobal("Speaker").AsText() == "",
    "`set speaker to \"\"` clears the label and the global");

// ------------------------------------------------------------------
// Task 35 Part C: numbered choices
// ------------------------------------------------------------------

var showChoiceSpec = parser.Parse("when NPC is clicked\n  show choice \"I'll take a room.\"\n");
var showChoiceNode = showChoiceSpec.Events[0].Body[0].Statement as ShowChoiceNode;
Check(showChoiceNode != null && showChoiceNode.Value is TextValue choiceWords &&
      choiceWords.Text == "I'll take a room.",
    "`show choice \"…\"` parses to a ShowChoiceNode");
ExpectParseError("when NPC is clicked\n  show choice\n",
    "quotes", "`show choice` without text is a friendly error");
ExpectParseError("when NPC is clicked\n  show choice I need a room\n",
    "quotes", "`show choice` without quotes is a friendly error");

var choicePickedDesc = TriggerClassifier.Classify(parser.Parse("when choice picked\n  set X to 1\n").Events[0]);
Check(choicePickedDesc.Kind == TriggerKind.Message && choicePickedDesc.RequireName == "choice picked",
    "`when choice picked` classifies as the \"choice picked\" message");

var pickedSetSpec = parser.Parse("when game starts\n  set my picked choice to 1\n");
var pickedSetNode = pickedSetSpec.Events[0].Body[0].Statement as SetNode;
Check(pickedSetNode != null && pickedSetNode.Target.Owner == "my" &&
      pickedSetNode.Target.Name == "picked choice",
    "`set my picked choice to 1` writes the two-word dialogue index");

var letterWorld = new FakeWorld();
letterWorld.AddActor(new FakeActor("ChoiceA"));
Check(ChoiceManager.FindButton(letterWorld, 1) == "ChoiceA" && ChoiceManager.FindButton(letterWorld, 2) == "",
    "the choice slot prefers `Choice1` and falls back to `ChoiceA`");

var choiceWorld = new FakeWorld();
var choiceEngine = FreshEngine(choiceWorld);
var choiceNpc = new FakeActor("Innkeeper");
var choiceButton1 = new FakeActor("Choice1");
var choiceButton2 = new FakeActor("Choice2");
choiceWorld.AddActor(choiceNpc);
choiceWorld.AddActor(choiceButton1);
choiceWorld.AddActor(choiceButton2);
var choiceLabels = new Dictionary<string, string>();
var choiceVisible = new Dictionary<string, bool>();
choiceEngine.OnSetText = (context, thing, value, reveal) => choiceLabels[thing] = value.AsText();
choiceEngine.OnSetChoiceVisible = (context, thing, visible) => choiceVisible[thing] = visible;
choiceEngine.AddSheet(choiceNpc, parser.Parse(@"
when me is clicked
  show choice ""I'll take a room.""
  show choice ""Just passing through.""

when choice picked
  set Picks to Picks + 1
  if my picked choice is 2
  set Branch to 2
  otherwise
  set Branch to 1
"));
choiceEngine.Tick(0);
choiceEngine.RaiseClick(choiceNpc, TriggerKind.Clicked);
choiceEngine.Tick(0.1);
Check(choiceLabels.ContainsKey("Choice1") && choiceLabels["Choice1"] == "1. I'll take a room.",
    $"`show choice` numbers and writes the first button (got \"{(choiceLabels.ContainsKey("Choice1") ? choiceLabels["Choice1"] : "nothing")}\")");
Check(choiceLabels.ContainsKey("Choice2") && choiceLabels["Choice2"] == "2. Just passing through.",
    "a second `show choice` numbers the next button 2");
Check(choiceVisible.ContainsKey("Choice1") && choiceVisible["Choice1"] &&
      choiceVisible.ContainsKey("Choice2") && choiceVisible["Choice2"],
    "both choice buttons are shown");
Check(choiceEngine.Variables.GetLocal(choiceNpc, "picked choice").Kind == ValueKind.None,
    "showing choices has not picked one yet");

choiceEngine.RaiseClick(choiceButton2, TriggerKind.Clicked);
choiceEngine.Tick(0.2);
Check(choiceEngine.Variables.GetLocal(choiceNpc, "picked choice").AsNumber() == 2,
    "clicking the second choice records index 2 in `my picked choice`");
Check(choiceEngine.Variables.GetGlobal("Branch").AsNumber() == 2,
    "`when choice picked` branches on `my picked choice`");
Check(choiceEngine.Variables.GetGlobal("Picks").AsNumber() == 1,
    "a pick fires `when choice picked` exactly once");
Check(choiceVisible["Choice1"] == false && choiceVisible["Choice2"] == false,
    "picking a choice hides every choice button");
choiceEngine.RaiseClick(choiceButton2, TriggerKind.Clicked);
choiceEngine.Tick(0.3);
Check(choiceEngine.Variables.GetGlobal("Picks").AsNumber() == 1 &&
      choiceEngine.Variables.GetLocal(choiceNpc, "picked choice").AsNumber() == 2,
    "a picked choice cannot be picked again");

var manualWorld = new FakeWorld();
var manualEngine = FreshEngine(manualWorld);
var manualNpc = new FakeActor("Innkeeper2");
var manualButton = new FakeActor("ChoiceA");
manualWorld.AddActor(manualNpc);
manualWorld.AddActor(manualButton);
manualEngine.AddSheet(manualNpc, parser.Parse(@"
when ChoiceA is clicked
  set my picked choice to 1
  send message ""choice picked""

when choice picked
  if my picked choice is 1
  set ManualBranch to 1
"));
manualEngine.Tick(0);
manualEngine.RaiseClick(manualButton, TriggerKind.Clicked);
manualEngine.Tick(0.1);
Check(manualEngine.Variables.GetGlobal("ManualBranch").AsNumber() == 1,
    "a hand-wired ChoiceA sets its own index and reaches `when choice picked` through the message");

var missingChoiceWorld = new FakeWorld();
var missingChoiceEngine = FreshEngine(missingChoiceWorld);
var missingChoiceNpc = new FakeActor("Innkeeper3");
missingChoiceWorld.AddActor(missingChoiceNpc);
var choiceWarnings = new List<string>();
missingChoiceEngine.OnRuntimeWarning = message => choiceWarnings.Add(message);
missingChoiceEngine.AddSheet(missingChoiceNpc, parser.Parse("when game starts\n  show choice \"Hello?\"\n"));
missingChoiceEngine.SessionStarted();
missingChoiceEngine.Tick(0);
Check(choiceWarnings.Count == 1 && choiceWarnings[0].Contains("Choice1"),
    "`show choice` with no button actor warns once and names the button to create");

// ------------------------------------------------------------------
// Task 35 Part D: the backlog and `clear dialogue`
// ------------------------------------------------------------------

var backlogSpec = parser.Parse("when NPC is clicked\n  add to backlog \"Innkeeper: Hello.\"\n");
var backlogNode = backlogSpec.Events[0].Body[0].Statement as AddBacklogNode;
Check(backlogNode != null && backlogNode.Value is TextValue backlogWords &&
      backlogWords.Text == "Innkeeper: Hello.",
    "`add to backlog \"…\"` parses to an AddBacklogNode");
ExpectParseError("when NPC is clicked\n  add to backlog\n",
    "quotes", "`add to backlog` without a line is a friendly error");
ExpectParseError("when NPC is clicked\n  add to backlog Hello\n",
    "quotes", "`add to backlog` without quotes is a friendly error");
ExpectParseError("when NPC is clicked\n  add to backlog \"hi\" now\n",
    "add to backlog", "`add to backlog` with trailing words is a friendly error");

var clearDialogueSpec = parser.Parse("when NPC is clicked\n  clear dialogue\n");
Check(clearDialogueSpec.Events[0].Body[0].Statement is ClearDialogueNode,
    "`clear dialogue` parses to a ClearDialogueNode");
ExpectParseError("when NPC is clicked\n  clear dialogue now\n",
    "clear dialogue", "`clear dialogue` takes nothing after it");

// The history itself: order, blank lines and the cap.
var backlogWorld = new FakeWorld();
var backlogEngine = FreshEngine(backlogWorld);
var backlogNpc = new FakeActor("Chronicler");
backlogWorld.AddActor(backlogNpc);
int backlogRepaints = 0;
backlogEngine.OnBacklogChanged = lines => backlogRepaints++;
backlogEngine.AddSheet(backlogNpc, parser.Parse(@"
when game starts
  add to backlog ""Innkeeper: Welcome.""
  add to backlog ""Hero: A room, please.""
"));
backlogEngine.SessionStarted();
backlogEngine.Tick(0);
Check(backlogEngine.Backlog.Count == 2 &&
      backlogEngine.Backlog.Lines[0].Text == "Innkeeper: Welcome." &&
      backlogEngine.Backlog.Lines[1].Text == "Hero: A room, please.",
    "`add to backlog` keeps the lines in the order they were written");
Check(backlogRepaints == 2, $"each backlog line repaints the list (got {backlogRepaints} repaints)");

var backlogCapWorld = new FakeWorld();
var backlogCapEngine = FreshEngine(backlogCapWorld);
var backlogCapNpc = new FakeActor("Chronicler2");
backlogCapWorld.AddActor(backlogCapNpc);
backlogCapEngine.AddSheet(backlogCapNpc, parser.Parse(@"
when game starts
  set BacklogLimit to 2
  add to backlog ""one""
  add to backlog ""two""
  add to backlog ""three""
  add to backlog """"
"));
backlogCapEngine.SessionStarted();
backlogCapEngine.Tick(0);
Check(backlogCapEngine.Backlog.Count == 2 &&
      backlogCapEngine.Backlog.Lines[0].Text == "two" &&
      backlogCapEngine.Backlog.Lines[1].Text == "three",
    "`BacklogLimit` keeps the newest lines, and a blank line is not added");

// `clear dialogue`: the reveal stops without a finish, the labels empty, choices hide.
var dismissWorld = new FakeWorld();
var dismissEngine = FreshEngine(dismissWorld);
var dismissNpc = new FakeActor("Innkeeper3");
var dismissChoice = new FakeActor("Choice1");
dismissWorld.AddActor(dismissNpc);
dismissWorld.AddActor(dismissChoice);
var dismissLabels = new Dictionary<string, string>();
var dismissChoiceVisible = new Dictionary<string, bool>();
string dismissSpeaker = "(untouched)";
dismissEngine.OnSetText = (context, thing, value, reveal) => dismissLabels[thing] = value.AsText();
dismissEngine.OnSetChoiceVisible = (context, thing, visible) => dismissChoiceVisible[thing] = visible;
dismissEngine.OnSetSpeaker = (context, name) => dismissSpeaker = name;
dismissEngine.AddSheet(dismissNpc, parser.Parse(@"
when game starts
  set speaker to ""Innkeeper""
  show choice ""I'll take a room.""
  type text ""Welcome, traveler."" into DialogLabel speed 5
  add to backlog ""Innkeeper: Welcome, traveler.""

when me is clicked
  clear dialogue

when text finishes
  set Finished to Finished + 1
"));
dismissEngine.SessionStarted();
dismissEngine.Tick(0);
dismissEngine.Tick(0.2);
Check(dismissLabels["DialogLabel"] == "W", "the line is mid-reveal before `clear dialogue`");
dismissEngine.RaiseClick(dismissNpc, TriggerKind.Clicked);
dismissEngine.Tick(0.3);
Check(dismissLabels["DialogLabel"] == "", "`clear dialogue` empties the line it was typing");
Check(dismissEngine.Variables.GetGlobal("Finished").Kind == ValueKind.None,
    "a dismissed line does not answer `when text finishes`");
Check(dismissChoiceVisible["Choice1"] == false, "`clear dialogue` hides the numbered choices");
Check(dismissSpeaker == "" && dismissEngine.Variables.GetGlobal("Speaker").AsText() == "",
    "`clear dialogue` clears the speaker it wrote");
Check(dismissEngine.Backlog.Count == 1,
    "`clear dialogue` leaves the backlog alone, because it is history");
dismissEngine.Tick(1);
Check(dismissLabels["DialogLabel"] == "" &&
      dismissEngine.Variables.GetGlobal("Finished").Kind == ValueKind.None,
    "the dismissed line never comes back or finishes later");

// A sheet that never spoke does not wipe another sheet's speaker.
var otherWorld = new FakeWorld();
var otherEngine = FreshEngine(otherWorld);
var speakerNpc = new FakeActor("Speaker");
var quietNpc = new FakeActor("Quiet");
otherWorld.AddActor(speakerNpc);
otherWorld.AddActor(quietNpc);
string sharedSpeaker = "(untouched)";
otherEngine.OnSetSpeaker = (context, name) => sharedSpeaker = name;
otherEngine.AddSheet(speakerNpc, parser.Parse("when game starts\n  set speaker to \"Innkeeper\"\n"));
otherEngine.AddSheet(quietNpc, parser.Parse("when game starts\n  clear dialogue\n"));
otherEngine.SessionStarted();
otherEngine.Tick(0);
Check(otherEngine.Variables.GetGlobal("Speaker").AsText() == "Innkeeper" && sharedSpeaker == "Innkeeper",
    "`clear dialogue` on a silent sheet leaves the speaker alone");

// ------------------------------------------------------------------
// Task 35 Part E: the shipped three-node conversation
// ------------------------------------------------------------------

// `Innkeeper.events` is the example the task asks for: a greeting node, a choice node and a
// close node, wired only from these words. The suite already parses every shipped file; here the
// conversation is actually played.
static void TickSeconds(EventRuntime engine, int seconds)
{
    for (int i = 0; i < seconds; i++)
        engine.Tick(engine.Time + 1);
}

var innkeeperProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Innkeeper.events"));
Check(innkeeperProgram.Events.Count == 3,
    $"the Innkeeper example is three nodes (got {innkeeperProgram.Events.Count})");

var innWorld = new FakeWorld();
var innEngine = FreshEngine(innWorld);
var innkeeper = new FakeActor("Innkeeper");
var innPortrait = new FakeActor("InnkeeperPortrait");
var innPanel = new FakeActor("DialogPanel");
var innChoice1 = new FakeActor("Choice1");
var innChoice2 = new FakeActor("Choice2");
foreach (var actor in new[] { innkeeper, innPortrait, innPanel, innChoice1, innChoice2 })
    innWorld.AddActor(actor);
var innLabels = new Dictionary<string, string>();
var innChoiceVisible = new Dictionary<string, bool>();
var innTextWrites = 0;
string innSpeaker = "(none)";
string innPortraitThing = "(none)";
string innPortraitSprite = "(none)";
innEngine.OnSetText = (context, thing, value, reveal) =>
{
    innLabels[thing] = value.AsText();
    innTextWrites++;
};
innEngine.OnSetChoiceVisible = (context, thing, visible) => innChoiceVisible[thing] = visible;
innEngine.OnSetSpeaker = (context, name) => innSpeaker = name;
innEngine.OnSetPortrait = (context, thing, sprite) =>
{
    innPortraitThing = thing;
    innPortraitSprite = sprite;
};
innEngine.AddSheet(innkeeper, innkeeperProgram);
innEngine.Tick(0);

const string greeting = "A warm room, three coins a night. Interested?";
innEngine.RaiseClick(innkeeper, TriggerKind.Clicked);
innEngine.Tick(0.1);
TickSeconds(innEngine, 1);
Check(innSpeaker == "Innkeeper" && innEngine.Variables.GetGlobal("Speaker").AsText() == "Innkeeper",
    "the conversation's first node names the speaker, and the `Speaker` global agrees");
Check(innPortraitThing == "InnkeeperPortrait" && innPortraitSprite == "innkeeper",
    "the first node gives the innkeeper a portrait through the same sprite resolver as `set image`");
Check(innLabels.ContainsKey("DialogLabel") && innLabels["DialogLabel"].Length > 0 &&
      greeting.StartsWith(innLabels["DialogLabel"]) && innLabels["DialogLabel"].Length < greeting.Length,
    $"the greeting types out instead of appearing at once (\"{(innLabels.ContainsKey("DialogLabel") ? innLabels["DialogLabel"] : "")}\")");
Check(innLabels["Choice1"] == "1. I'll take it." && innLabels["Choice2"] == "2. Just looking.",
    "the greeting node numbers its two choices");
Check(innChoiceVisible["Choice1"] && innChoiceVisible["Choice2"],
    "both choices are shown while the greeting is still typing");
Check(innEngine.Backlog.Count == 1 && innEngine.Backlog.Lines[0].Text == "Innkeeper: " + greeting,
    "the greeting also joins the backlog, so it can be read again later");

TickSeconds(innEngine, 3);
Check(innLabels["DialogLabel"] == greeting,
    $"the greeting finishes in full at its written speed (got \"{innLabels["DialogLabel"]}\")");
var writesAfterGreeting = innTextWrites;
TickSeconds(innEngine, 1);
Check(innLabels["DialogLabel"] == greeting && innTextWrites == writesAfterGreeting,
    "a finished line is not written again on later ticks");

innEngine.RaiseClick(innChoice1, TriggerKind.Clicked);
innEngine.Tick(0.1);
Check(innEngine.Variables.GetLocal(innkeeper, "picked choice").AsNumber() == 1,
    "clicking the first choice records index 1");
Check(innEngine.Variables.GetLocal(innkeeper, "MetInnkeeper").Kind == ValueKind.Boolean &&
      innEngine.Variables.GetLocal(innkeeper, "RentedRoom").Kind == ValueKind.Boolean,
    "the first branch sets both story flags — MetInnkeeper and RentedRoom");
TickSeconds(innEngine, 1);
Check(innLabels["DialogLabel"].Length > 0 &&
      "Third door on the left. Sleep well.".StartsWith(innLabels["DialogLabel"]),
    $"choice 1 branches to the rented line (got \"{innLabels["DialogLabel"]}\")");
Check(innEngine.Backlog.Count == 2 && innEngine.Backlog.Lines[1].Text == "Hero: I'll take it.",
    "the picked branch adds its own backlog line after the greeting");
TickSeconds(innEngine, 2);
Check(innLabels["DialogLabel"] == "Third door on the left. Sleep well.",
    "the branch line types out in full too");

innEngine.RaiseClick(innkeeper, TriggerKind.Clicked);
innEngine.Tick(0.1);
TickSeconds(innEngine, 1);
Check(innLabels["DialogLabel"].Length > 0 &&
      "Back again? The room is still three coins.".StartsWith(innLabels["DialogLabel"]),
    $"the second visit takes the story-flag branch instead of the first greeting (got \"{innLabels["DialogLabel"]}\")");
Check(!innChoiceVisible.ContainsKey("Choice1") || !innChoiceVisible["Choice1"],
    "a returning guest is not offered the choices again");

// The close node: one word puts away the line, the choices and the speaker.
innEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.Message, Name = "close dialogue" });
innEngine.Tick(0.2);
Check(innLabels["DialogLabel"] == "", "the close node empties the dialogue line with `clear dialogue`");
Check(innEngine.Variables.GetGlobal("Speaker").AsText() == "",
    "the close node clears the speaker as well");
Check(innEngine.Backlog.Count == 3 && innEngine.Backlog.Lines[2].Text.StartsWith("Innkeeper: Back again?"),
    "the second visit adds its own backlog line, and the close node leaves all three, because the backlog is history");

// The other branch: "Just looking" types a different line and rents nothing.
var browseWorld = new FakeWorld();
var browseEngine = FreshEngine(browseWorld);
var browseNpc = new FakeActor("Innkeeper");
var browseChoice2 = new FakeActor("Choice2");
var browseChoice1 = new FakeActor("Choice1");
browseWorld.AddActor(browseNpc);
browseWorld.AddActor(browseChoice1);
browseWorld.AddActor(browseChoice2);
browseEngine.OnSetText = (context, thing, value, reveal) => { };
browseEngine.AddSheet(browseNpc, parser.Parse(File.ReadAllText("Source/Game/GameFiles/Innkeeper.events")));
browseEngine.Tick(0);
browseEngine.RaiseClick(browseNpc, TriggerKind.Clicked);
browseEngine.Tick(0.1);
browseEngine.RaiseClick(browseChoice2, TriggerKind.Clicked);
browseEngine.Tick(0.1);
TickSeconds(browseEngine, 4);
Check(browseEngine.Variables.GetLocal(browseNpc, "MetInnkeeper").Kind == ValueKind.Boolean &&
      browseEngine.Variables.GetLocal(browseNpc, "picked choice").AsNumber() == 2,
    "choosing the second option records index 2 and still sets MetInnkeeper");
Check(browseEngine.Variables.GetLocal(browseNpc, "RentedRoom").Kind == ValueKind.None,
    "the second branch does not set the rented-room flag");
Check(browseEngine.Backlog.Lines[browseEngine.Backlog.Count - 1].Text == "Hero: Just looking.",
    "the second branch's backlog line differs from the first branch's");

// A click while the greeting is still typing skips it instead of picking a choice.
var skipConvWorld = new FakeWorld();
var skipConvEngine = FreshEngine(skipConvWorld);
var skipConvNpc = new FakeActor("Innkeeper");
skipConvWorld.AddActor(skipConvNpc);
string skipConvText = "";
skipConvEngine.OnSetText = (context, thing, value, reveal) => skipConvText = value.AsText();
skipConvEngine.AddSheet(skipConvNpc, parser.Parse(File.ReadAllText("Source/Game/GameFiles/Innkeeper.events")));
skipConvEngine.Tick(0);
skipConvEngine.RaiseClick(skipConvNpc, TriggerKind.Clicked);
skipConvEngine.Tick(0.1);
Check(skipConvEngine.SkipTyping() && skipConvText == greeting,
    "a click during the greeting shows the whole line at once");
Check(!skipConvEngine.SkipTyping(), "the next click is not eaten by the typewriter");
    }
}
