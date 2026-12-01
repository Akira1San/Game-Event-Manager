using Game;

// Mission objectives, the tracker and the two objective edges (Task_FPS Phase 7).
partial class Program
{
    static void RunQuestTests()
    {
// ------------------------------------------------------------------
// Task_FPS Phase 7 — the objective words
// ------------------------------------------------------------------

// The three actions are their own statements, not a variable called "objective".
var questShape = parser.Parse(@"
when me appears
  set objective ""reach_lab"" to ""Reach the lab""
  complete objective ""reach_lab""
  fail objective ""save_hostage""
");
Check(questShape.Events[0].Body[0].Statement is SetObjectiveNode questSet &&
      questSet.Id == "reach_lab" && questSet.Value is TextValue questText &&
      questText.Text == "Reach the lab",
    "`set objective \"<id>\" to \"<text>\"` parses to a SetObjectiveNode with its id and text");
Check(questShape.Events[0].Body[1].Statement is ObjectiveNode questComplete &&
      !questComplete.Failed && questComplete.Id == "reach_lab",
    "`complete objective \"<id>\"` parses to a completing ObjectiveNode");
Check(questShape.Events[0].Body[2].Statement is ObjectiveNode questFail &&
      questFail.Failed && questFail.Id == "save_hostage",
    "`fail objective \"<id>\"` parses to a failing ObjectiveNode");

// Wrong shapes explain the shape instead of becoming a variable read.
ExpectParseError("when me appears\n  set objective reach_lab to \"x\"\n",
    "set objective \"<id>\" to \"<text>\"",
    "a `set objective` id must be in quotes");
ExpectParseError("when me appears\n  complete objective reach_lab\n",
    "complete objective \"reach_lab\"",
    "`complete objective` names the objective in quotes");
ExpectParseError("when me appears\n  fail objective \"a\" now\n",
    "fail objective",
    "`fail objective` refuses a trailing word");

// The two triggers classify with their id (or without one).
var questTrigger = TriggerClassifier.Classify(parser.Parse(
    "when objective \"reach lab\" is completed\n  print \"x\"\n").Events[0]);
Check(questTrigger.Kind == TriggerKind.ObjectiveCompleted &&
      questTrigger.RequireName == "reach lab",
    "`when objective \"<id>\" is completed` classifies as ObjectiveCompleted with its id");
var questFailedTrigger = TriggerClassifier.Classify(parser.Parse(
    "when objective \"save_hostage\" is failed\n  print \"x\"\n").Events[0]);
Check(questFailedTrigger.Kind == TriggerKind.ObjectiveFailed &&
      questFailedTrigger.RequireName == "save_hostage",
    "`when objective \"<id>\" is failed` classifies as its own ObjectiveFailed edge");
var questAllTrigger = TriggerClassifier.Classify(parser.Parse(
    "when all objectives are completed\n  print \"x\"\n").Events[0]);
Check(questAllTrigger.Kind == TriggerKind.AllObjectivesCompleted &&
      questAllTrigger.RequireName.Length == 0,
    "`when all objectives are completed` classifies without an id");

// ------------------------------------------------------------------
// Staging, the tracker and the completion edge
// ------------------------------------------------------------------
var questEngine = FreshEngine(new FakeWorld());
var questActor = new object();
questEngine.AddSheet(questActor, parser.Parse(@"
when me appears
  set objective ""reach_lab"" to ""Reach the lab""
  set objective ""find_key"" to ""Find the key""
  complete objective ""reach_lab""

when objective ""reach lab"" is completed
  add 1 to LabDone

when every 0.1 seconds
  complete objective ""reach_lab""
"));
questEngine.Tick(0);
questEngine.Tick(0.1);
questEngine.Tick(0.2);
CheckStrings("Reach the lab", questEngine.Variables.GetGlobal("Objective_reachlab_Text").AsText(),
    "`set objective` writes the tracker line as the objective's own global");
Check(questEngine.Variables.GetGlobal("Objective_reachlab_State").AsNumber() == Quests.StateComplete,
    "`complete objective` writes state 1 on the objective's global");
CheckStrings("Find the key", string.Join(" | ", questEngine.Lists.RowsFor(Quests.TrackerList)),
    "the tracker lists only the pending objectives, in id order");
Check(questEngine.Variables.GetGlobal("LabDone").AsNumber() == 1,
    "`when objective` fires once from every sheet and not again on a repeat");

// ------------------------------------------------------------------
// All completed, and why a failure blocks it
// ------------------------------------------------------------------
var questDoneEngine = FreshEngine(new FakeWorld());
questDoneEngine.AddSheet(new object(), parser.Parse(@"
when me appears
  set objective ""a"" to ""A""
  set objective ""b"" to ""B""
  complete objective ""a""
  complete objective ""b""

when all objectives are completed
  add 1 to AllDone
"));
questDoneEngine.Tick(0);
questDoneEngine.Tick(0.1);
Check(questDoneEngine.Variables.GetGlobal("AllDone").AsNumber() == 1,
    "`when all objectives are completed` fires once when the last pending one completes");
Check(questDoneEngine.Lists.RowsFor(Quests.TrackerList).Count == 0,
    "a finished mission leaves the tracker empty");

var questFailEngine = FreshEngine(new FakeWorld());
questFailEngine.AddSheet(new object(), parser.Parse(@"
when me appears
  set objective ""a"" to ""A""
  set objective ""b"" to ""B""
  complete objective ""a""
  fail objective ""b""

when all objectives are completed
  add 1 to AllDone

when objective ""b"" is completed
  add 1 to CompletedEdge

when objective ""b"" is failed
  add 1 to FailedEdge
"));
questFailEngine.Tick(0);
questFailEngine.Tick(0.1);
Check(questFailEngine.Variables.GetGlobal("AllDone").AsNumber() == 0,
    "a failed objective keeps `when all objectives are completed` from firing");
Check(questFailEngine.Variables.GetGlobal("FailedEdge").AsNumber() == 1,
    "`when objective ... is failed` fires for the failure, so a HUD can repaint");
Check(questFailEngine.Variables.GetGlobal("CompletedEdge").AsNumber() == 0,
    "a failure never raises `when objective ... is completed`, so a success banner stays quiet");

// A complete/failed objective is terminal, and re-staging it keeps the state (a scene's
// `when scene starts` after a load must not reset a run).
var questRepeatEngine = FreshEngine(new FakeWorld());
questRepeatEngine.AddSheet(new object(), parser.Parse(@"
when me appears
  set objective ""a"" to ""A""
  complete objective ""a""

when every 0.1 seconds
  set objective ""a"" to ""Again""
  complete objective ""a""
"));
questRepeatEngine.Tick(0);
questRepeatEngine.Tick(0.1);
CheckStrings("Again", questRepeatEngine.Variables.GetGlobal("Objective_a_Text").AsText(),
    "re-staging an objective updates its text");
Check(questRepeatEngine.Variables.GetGlobal("Objective_a_State").AsNumber() == Quests.StateComplete,
    "re-staging an objective keeps its completed state");

// Ids match ignoring case, spaces and punctuation, like asset names.
var questIdEngine = FreshEngine(new FakeWorld());
questIdEngine.AddSheet(new object(), parser.Parse(@"
when me appears
  set objective ""reach lab"" to ""Reach the lab""
  complete objective ""ReachLab""

when objective ""REACH-LAB"" is completed
  add 1 to Matched
"));
questIdEngine.Tick(0);
questIdEngine.Tick(0.1);
Check(questIdEngine.Variables.GetGlobal("Objective_reachlab_State").AsNumber() == Quests.StateComplete &&
      questIdEngine.Variables.GetGlobal("Matched").AsNumber() == 1,
    "an objective id matches ignoring case, spaces and punctuation");

// An id nobody staged warns once and names the staged ones.
var questMissEngine = FreshEngine(new FakeWorld());
int questMissWarnings = 0;
string questMissMessage = "";
questMissEngine.OnRuntimeWarning = message =>
{
    questMissWarnings++;
    questMissMessage = message;
};
questMissEngine.AddSheet(new object(), parser.Parse(@"
when me appears
  set objective ""a"" to ""A""

when every 0.1 seconds
  complete objective ""ghost""
  complete objective ""ghost""
"));
questMissEngine.Tick(0);
questMissEngine.Tick(0.1);
Check(questMissWarnings == 1 && questMissMessage.Contains("ghost") &&
      questMissMessage.Contains("a"),
    "completing an unknown objective warns once and lists what was staged");

// A blank line is a staged objective with no tracker row, so an objective can be prepared in
// one block and given its text later.
var questBlankVars = new EventVariables();
Quests.Set(questBlankVars, "later", "");
Check(Quests.Exists(questBlankVars, "later") && Quests.PendingTexts(questBlankVars).Count == 0,
    "an objective staged with a blank text takes no tracker row");

// ------------------------------------------------------------------
// A save restores the globals, and the tracker re-derives from them
// ------------------------------------------------------------------
var questSaved = new EventVariables();
Quests.Set(questSaved, "reach_lab", "Reach the lab");
Quests.Set(questSaved, "find_key", "Find the key");
Quests.Complete(questSaved, "reach_lab");

// Task 30 restores every global; the tracker is derived, so this is the whole rebuild.
var questRestored = new EventVariables();
foreach (string name in questSaved.GlobalNames)
    questRestored.SetGlobal(name, questSaved.GetGlobal(name));
CheckStrings("Find the key", string.Join(" | ", Quests.PendingTexts(questRestored)),
    "restored globals give the tracker its pending rows back without any rebuild step");
Check(Quests.StateOf(questRestored, "reach_lab") == Quests.StateComplete,
    "a restored objective keeps its completed state");
Check(Quests.Complete(questRestored, "find_key") && Quests.AllCompleted(questRestored),
    "a restored mission can be finished with the same two globals");

// ------------------------------------------------------------------
// The shipped example sheets
// ------------------------------------------------------------------
var questSheetPath = "Source/Game/GameFiles/Quests.events";
Check(File.Exists(questSheetPath), "Quests.events ships in GameFiles");
var questSheet = parser.Parse(File.ReadAllText(questSheetPath));
int questObjectiveLines = 0;
foreach (var ev in questSheet.Events)
    foreach (var line in ev.Body)
        if (line.Statement is SetObjectiveNode || line.Statement is ObjectiveNode)
            questObjectiveLines++;
Check(questObjectiveLines == 5,
    "Quests.events stages two objectives, completes two and fails one");
Check(!File.ReadAllText(questSheetPath).Contains(" is pressed", StringComparison.Ordinal),
    "Quests.events owns no keys, so a stray keypress in any scene cannot move the mission");
var questTestSheetPath = "Source/Game/GameFiles/QuestsTest.events";
Check(File.Exists(questTestSheetPath), "QuestsTest.events ships the FPS_Temp try-it keys");
int questTestKeys = 0;
foreach (var ev in parser.Parse(File.ReadAllText(questTestSheetPath)).Events)
    if (TriggerClassifier.Classify(ev).Kind == TriggerKind.KeyPressed)
        questTestKeys++;
Check(questTestKeys == 3,
    "QuestsTest.events has the three key edges and lives outside the mission sheet");
var questSheetActions = new List<string>();
foreach (var ev in questSheet.Events)
    foreach (var line in ev.Body)
        if (line.Statement is RawActionNode questRaw)
            questSheetActions.Add(ActionWords.Parse(questRaw.Words, _ => { }).Verb.ToString());
Check(questSheetActions.Contains("RestartScene") && questSheetActions.Contains("ShowText"),
    "Quests.events' other lines are shipped action words");

var progressionSheetPath = "Source/Game/GameFiles/Progression.events";
Check(File.Exists(progressionSheetPath), "Progression.events ships in GameFiles");
var progressionSheet = parser.Parse(File.ReadAllText(progressionSheetPath));
bool progressionLevels = false;
foreach (var ev in progressionSheet.Events)
    foreach (var line in ev.Body)
        if (line.Statement is AddNode addPraxis && addPraxis.Target is VariableValue praxis &&
            praxis.Owner == "my" && praxis.Name == "Praxis")
            progressionLevels = true;
Check(progressionLevels,
    "Progression.events awards a Praxis point on level-up, with a plain `add` (no new word)");
Check(!File.ReadAllText(progressionSheetPath).Contains("XPToNext", StringComparison.Ordinal),
    "Progression.events invents no variable beside the shipped XP/MaxXP/Level/Praxis four");
    }
}
