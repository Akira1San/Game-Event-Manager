using Game;

// Task_FPS Phase 10: the playstyle label, the shipped consequence sheet and the NPC conversation
// that reads it.
partial class Program
{
    static void RunConsequencesTests()
    {
string consequencesPath = "Source/Game/GameFiles/Consequences.events";
Check(File.Exists(consequencesPath), "Consequences.events ships in GameFiles");
string consequencesText = File.Exists(consequencesPath) ? File.ReadAllText(consequencesPath) : "";
var consequencesSheet = parser.Parse(consequencesText);

// ------------------------------------------------------------------
// The label rule (pure, stateless)
// ------------------------------------------------------------------
CheckStrings(Playstyle.Clean, Playstyle.Derive(0, 0, 0),
    "no kills and no takedowns is a clean run");
CheckStrings(Playstyle.Lethal, Playstyle.Derive(1, 0, 0),
    "one kill and no takedowns is lethal");
CheckStrings(Playstyle.Stealth, Playstyle.Derive(0, 1, 0),
    "one takedown and no kills is stealth");
CheckStrings(Playstyle.Mixed, Playstyle.Derive(3, 3, 0),
    "a run that kills as often as it spares is mixed");
CheckStrings(Playstyle.Mixed, Playstyle.Derive(5, 4, 2),
    "a bias wider than the gap keeps a close run mixed");
CheckStrings(Playstyle.Lethal, Playstyle.Derive(5, 2, 2),
    "a lead wider than the bias names the style lethal");
CheckStrings(Playstyle.Stealth, Playstyle.Derive(2, 5, 2),
    "and the same rule names the other style stealth");
CheckStrings(Playstyle.Clean, Playstyle.Derive(-4, -1, 0),
    "two negative counters are a typo and read as no deed at all");
CheckStrings(Playstyle.Lethal, Playstyle.Derive(2, 1, -5),
    "a negative bias is a typo and reads as no bias, not as always-mixed");
CheckStrings(Playstyle.Lethal, Playstyle.Derive(2, 1),
    "the two-number form uses the default bias");
CheckStrings("Playstyle", Playstyle.Variable,
    "the label lives in the `Playstyle` global the sheet writes");

// Every label the C# rule can answer is a label the sheet writes, and the other way round, so a
// HUD written in C# cannot disagree with the sheet about what a run is.
string[] labels = { Playstyle.Clean, Playstyle.Stealth, Playstyle.Lethal, Playstyle.Mixed };
bool sheetNamesEveryLabel = true;
foreach (string label in labels)
    if (!consequencesText.Contains("set Playstyle to \"" + label + "\"", StringComparison.Ordinal))
        sheetNamesEveryLabel = false;
Check(sheetNamesEveryLabel,
    "the sheet writes all four labels the pure rule can answer");

// ------------------------------------------------------------------
// The shipped sheet, played headlessly
// ------------------------------------------------------------------
EventRuntime ConsequencesEngine(out FakeActor game)
{
    var world = new FakeWorld();
    var engine = FreshEngine(world);
    game = new FakeActor("Game");
    world.AddActor(game);
    engine.AddSheet(game, parser.Parse(consequencesText), "Game");
    engine.SessionStarted();
    engine.SceneStarted("Mission_Test");
    engine.Tick(0);
    engine.Tick(0.1);
    return engine;
}

double Global(EventRuntime engine, string name) => engine.Variables.GetGlobal(name).AsNumber();
string GlobalText(EventRuntime engine, string name) => engine.Variables.GetGlobal(name).AsText();
void Push(EventRuntime engine, string message)
{
    engine.RaisePushAll(new PushSignal { Kind = TriggerKind.Message, Name = message });
}

var tally = ConsequencesEngine(out _);
Check(Global(tally, "GhostBonus") == 1 && Global(tally, "SmoothOperator") == 1,
    "a level starts with both per-level flags set — nothing seen, nothing killed yet");
CheckStrings(Playstyle.Clean, GlobalText(tally, "Playstyle"),
    "a run that has done nothing yet reads \"clean\"");

// An alarm: one count, and the level's ghost bonus is gone.
Push(tally, "alarm");
tally.Tick(0.2);
Check(Global(tally, "AlarmCount") == 1 && Global(tally, "GhostBonus") == 0 &&
      Global(tally, "SmoothOperator") == 1,
    "an alarm raises AlarmCount and flips GhostBonus to 0, and costs no more than that");
Push(tally, "alarm");
tally.Tick(0.3);
Check(Global(tally, "AlarmCount") == 2 && Global(tally, "GhostBonus") == 0,
    "a second alarm counts again; the bonus cannot go below 0");

// A kill: Task 16 G's Kills Total is the only number the tally needs — there is no second
// counter to keep in step.
tally.Variables.SetGlobal("Kills Total", ValueBox.OfNumber(1));
tally.Tick(0.4);
Check(Global(tally, "Kills Total") == 1 && Global(tally, "SmoothOperator") == 0,
    "one enemy death raises Kills Total and flips SmoothOperator to 0");
bool hasLethalCount = false;
foreach (string name in tally.Variables.GlobalNames)
    if (name == "LethalCount")
        hasLethalCount = true;
Check(!hasLethalCount,
    "the tally keeps no copy of Kills Total: the label reads the total itself");
tally.Tick(0.5);
CheckStrings(Playstyle.Lethal, GlobalText(tally, "Playstyle"),
    "the label follows the counters on the next tick: one kill and no takedowns is lethal");

// A non-lethal takedown is the player's message; the tally only counts it.
Push(tally, "takedown");
tally.Tick(0.6);
Check(Global(tally, "StealthCount") == 1 && Global(tally, "SmoothOperator") == 0,
    "a takedown raises StealthCount and leaves the kill counters alone");
tally.Tick(0.7);
CheckStrings(Playstyle.Mixed, GlobalText(tally, "Playstyle"),
    "one kill and one takedown is a mixed run");

Push(tally, "takedown");
tally.Tick(0.8);
tally.Tick(0.9);
CheckStrings(Playstyle.Stealth, GlobalText(tally, "Playstyle"),
    "a takedown lead turns the same run stealth");

// A new level resets the level's flags, not the run's counters.
tally.SceneStarted("Mission_Next");
tally.Tick(1.0);
Check(Global(tally, "GhostBonus") == 1 && Global(tally, "SmoothOperator") == 1,
    "the next level starts with both flags set again");
Check(Global(tally, "Kills Total") == 1 && Global(tally, "StealthCount") == 2 &&
      Global(tally, "AlarmCount") == 2,
    "and the run's counters carry across the scene change");
tally.Variables.SetGlobal("Kills Total", ValueBox.OfNumber(2));
tally.Tick(1.1);
Check(Global(tally, "Kills Total") == 2 && Global(tally, "SmoothOperator") == 0,
    "another death counts on top of the run's tally, not from zero");

// ------------------------------------------------------------------
// A change is not always one kill: a multi-kill step and a save load
// ------------------------------------------------------------------
// `add 3 to kills Zombie` moves Kills Total by three in one statement, so the tally has to
// follow the number rather than the change: three deaths in one tick are three kills.
var burst = ConsequencesEngine(out _);
burst.AddSheet(new FakeActor("BurstKiller"), parser.Parse(
    "when message \"burst\" arrives\n  add 3 to kills Zombie\n"), "BurstKiller");
burst.Tick(0.2);
Push(burst, "burst");
burst.Tick(0.3);
Check(Global(burst, "Kills Total") == 3,
    "a step that kills three at once leaves the run total at three, with no copy to fall behind");
burst.Tick(0.4);
CheckStrings(Playstyle.Lethal, GlobalText(burst, "Playstyle"),
    "and the label sees the whole step, not the first kill");

// A load restores both counters at once. `SaveSnapshot.RestoreGlobals` is the shipped load path
// the save words use, so this is the real shape of the problem.
var runA = ConsequencesEngine(out _);
runA.Variables.SetGlobal("Kills Total", ValueBox.OfNumber(3));
runA.Tick(0.2);
Push(runA, "takedown");
Push(runA, "alarm");
runA.Tick(0.3);
runA.Tick(0.4);
Check(Global(runA, "Kills Total") == 3 && Global(runA, "StealthCount") == 1,
    "the run being saved has three kills and one takedown");
var savedRun = new SaveData();
savedRun.Globals.AddRange(SaveSnapshot.CaptureGlobals(runA.Variables));

var loadedRun = ConsequencesEngine(out _);
SaveSnapshot.RestoreGlobals(loadedRun, savedRun);
loadedRun.Tick(0.2);
loadedRun.Tick(0.3);
Check(Global(loadedRun, "Kills Total") == 3,
    "loading a save restores the kill total instead of counting it as another kill");
Check(Global(loadedRun, "StealthCount") == 1 &&
      GlobalText(loadedRun, "Playstyle") == Playstyle.Lethal,
    "and the label derives from the restored pair: three kills and one takedown is lethal");
Check(Global(loadedRun, "SmoothOperator") == 0 && Global(loadedRun, "GhostBonus") == 0 &&
      Global(loadedRun, "AlarmCount") == 1,
    "the two level flags and the alarm count come back exactly as the save left them");

// Loading an older run brings the counters down with it, and a derived label cannot climb.
// A message event runs once per tick, so three takedowns are three ticks — which is exactly how
// three separate takedowns reach the tally in play.
var sneaky = ConsequencesEngine(out _);
sneaky.Variables.SetGlobal("Kills Total", ValueBox.OfNumber(1));
sneaky.Tick(0.2);
Push(sneaky, "takedown");
sneaky.Tick(0.3);
Push(sneaky, "takedown");
sneaky.Tick(0.4);
Push(sneaky, "takedown");
sneaky.Tick(0.5);
sneaky.Tick(0.6);
Check(Global(sneaky, "Kills Total") == 1 && Global(sneaky, "StealthCount") == 3 &&
      GlobalText(sneaky, "Playstyle") == Playstyle.Stealth,
    "the older save is a stealth run: one kill and three takedowns");
var savedStealth = new SaveData();
savedStealth.Globals.AddRange(SaveSnapshot.CaptureGlobals(sneaky.Variables));

var backward = ConsequencesEngine(out _);
backward.Variables.SetGlobal("Kills Total", ValueBox.OfNumber(5));
backward.Tick(0.2);
backward.Tick(0.3);
Check(Global(backward, "Kills Total") == 5 &&
      GlobalText(backward, "Playstyle") == Playstyle.Lethal,
    "the newer run has five kills and no takedowns before the old save loads");
SaveSnapshot.RestoreGlobals(backward, savedStealth);
backward.Tick(0.4);
backward.Tick(0.5);
Check(Global(backward, "Kills Total") == 1 && Global(backward, "StealthCount") == 3,
    "loading an older save brings the counters back down instead of adding to them");
CheckStrings(Playstyle.Stealth, GlobalText(backward, "Playstyle"),
    "and the label follows the restored pair, not the newer run");

// A load into a level nobody died in: the run's total is above zero, but this level has no kill.
var levelRun = ConsequencesEngine(out _);
levelRun.Variables.SetGlobal("Kills Total", ValueBox.OfNumber(4));
levelRun.Tick(0.2);
levelRun.SceneStarted("Level2");
levelRun.Tick(0.3);
Check(Global(levelRun, "Kills Total") == 4 && Global(levelRun, "SmoothOperator") == 1,
    "a new level after four earlier kills starts with the smooth flag set — the kills were another level's");
var savedCleanLevel = new SaveData();
savedCleanLevel.Globals.AddRange(SaveSnapshot.CaptureGlobals(levelRun.Variables));

var loadedCleanLevel = ConsequencesEngine(out _);
SaveSnapshot.RestoreGlobals(loadedCleanLevel, savedCleanLevel);
loadedCleanLevel.Tick(0.2);
loadedCleanLevel.Tick(0.3);
Check(Global(loadedCleanLevel, "SmoothOperator") == 1 &&
      Global(loadedCleanLevel, "GhostBonus") == 1,
    "a load into a level with no kills keeps both flags, though the restored run total is above zero");
Check(Global(loadedCleanLevel, "Kills Total") == 4 &&
      Global(loadedCleanLevel, "LevelKillsStart") == 4,
    "and the restored run total is still the kill count, not one more");

// A save written before this phase (no Playstyle, no LevelKillsStart) still gets a label, because
// the derivation runs off the restored total alone.
var legacySave = new SaveData();
legacySave.Globals.Add(SaveVariable.FromBox("Kills Total", ValueBox.OfNumber(3)));
var legacyEngine = ConsequencesEngine(out _);
SaveSnapshot.RestoreGlobals(legacyEngine, legacySave);
legacyEngine.Tick(0.2);
legacyEngine.Tick(0.3);
Check(Global(legacyEngine, "Kills Total") == 3 &&
      GlobalText(legacyEngine, "Playstyle") == Playstyle.Lethal,
    "a save that predates the label still derives it from the restored kill total");

// The tally's own game-start block must not count itself as a deed.
var untouched = ConsequencesEngine(out _);
untouched.Tick(0.2);
Check(Global(untouched, "Kills Total") == 0 &&
      GlobalText(untouched, "Playstyle") == Playstyle.Clean,
    "a run nobody has touched stays at zero kills and the clean label");

// ------------------------------------------------------------------
// The ending the counters pick (mission end is Phase 7's MissionState)
// ------------------------------------------------------------------
EventRuntime EndMission(double lethal, double ghostBonus)
{
    var engine = ConsequencesEngine(out _);
    engine.Variables.SetGlobal("GhostBonus", ValueBox.OfNumber(ghostBonus));
    engine.Variables.SetGlobal("Kills Total", ValueBox.OfNumber(lethal));
    engine.Tick(0.2);
    engine.Variables.SetGlobal("MissionState", ValueBox.OfText("complete"));
    engine.Tick(0.3);
    engine.Tick(0.4);
    return engine;
}

var darkEnding = EndMission(12, 0);
CheckStrings("Ending_Dark", GlobalText(darkEnding, "Ending"),
    "a mission finished over ten kills asks for the dark ending");
var ghostEnding = EndMission(2, 1);
CheckStrings("Ending_Ghost", GlobalText(ghostEnding, "Ending"),
    "a quiet, unalerted mission asks for the ghost ending");
var neutralEnding = EndMission(2, 0);
CheckStrings("Ending_Neutral", GlobalText(neutralEnding, "Ending"),
    "a loud but not bloody mission asks for the neutral ending");
Check(Global(neutralEnding, "GhostBonus") == 0,
    "a neutral ending is the one where the alarm did go off");
var noEndingYet = ConsequencesEngine(out _);
CheckStrings("", GlobalText(noEndingYet, "Ending"),
    "a mission that has not ended yet has chosen no ending");

// ------------------------------------------------------------------
// It is wired into the global sheet, with no new words
// ------------------------------------------------------------------
string gameSheetPath = "Source/Game/GameFiles/Game.events";
Check(File.Exists(gameSheetPath) &&
      File.ReadAllText(gameSheetPath).Contains("include \"Consequences\"", StringComparison.Ordinal),
    "Game.events pulls the tally into the global sheet, the way it pulls in Quests");

var gameFiles = EventFiles.LoadAll("Source/Game/GameFiles");
EventFileResult expandedGame = null;
foreach (var result in gameFiles)
    if (string.Equals(result.Name, "Game", StringComparison.OrdinalIgnoreCase))
        expandedGame = result;
bool gameHasTally = false;
if (expandedGame?.File != null)
    foreach (var ev in expandedGame.File.Events)
        foreach (var line in ev.Body)
            if (line.Statement is SetNode setTally && setTally.Target is VariableValue target &&
                target.Name == "LevelKillsStart")
                gameHasTally = true;
Check(expandedGame != null && string.IsNullOrEmpty(expandedGame.Error) && gameHasTally,
    "the Game sheet's include chain expands to the tally's kill block in one run");

bool playstyleWord = false;
foreach (var entry in WordRegistry.All)
    if (entry.Word.Contains("playstyle", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("consequence", StringComparison.OrdinalIgnoreCase))
        playstyleWord = true;
Check(!playstyleWord,
    "no keyword was added: the playstyle is globals, a message seam and story content");

// ------------------------------------------------------------------
// The NPC conversation reacts to the run (Task 50's `@if` over the globals)
// ------------------------------------------------------------------
string dialoguePath = "Source/Game/GameFiles/MissionNPC.dialog";
Check(File.Exists(dialoguePath), "MissionNPC.dialog ships in GameFiles");
var missionNpc = File.Exists(dialoguePath)
    ? DialogueFiles.LoadOne(dialoguePath)
    : new DialogueFileResult { Name = "MissionNPC" };
Check(string.IsNullOrEmpty(missionNpc.Error) && missionNpc.Program != null,
    $"the shipped conversation parses -> {(string.IsNullOrEmpty(missionNpc.Error) ? "clean" : missionNpc.Error)}");
var gateTexts = new List<string>();
bool lethalChoice = false;
bool ghostChoice = false;
if (missionNpc.Program != null)
{
    foreach (var node in missionNpc.Program.Nodes)
    {
        foreach (var line in node.Lines)
            if (line.GateText.Length > 0)
                gateTexts.Add(line.GateText);
        foreach (var choice in node.Choices)
        {
            if (choice.GateText.Contains("Kills Total", StringComparison.Ordinal))
                lethalChoice = true;
            if (choice.GateText.Contains("GhostBonus", StringComparison.Ordinal))
                ghostChoice = true;
        }
    }
}
Check(gateTexts.Exists(gate => gate.Contains("Kills Total", StringComparison.Ordinal)) &&
      gateTexts.Exists(gate => gate.Contains("GhostBonus", StringComparison.Ordinal)),
    "the greeting is gated on the run's kill count and its ghost bonus");
Check(lethalChoice && ghostChoice,
    "the replies are gated too: a killer and a ghost are offered different lines");
Check(missionNpc.Program != null && missionNpc.Program.Nodes.Count == 3 &&
      missionNpc.Program.Find("lethal") != null && missionNpc.Program.Find("ghost") != null,
    "the conversation is three nodes: greet branches to `lethal` and `ghost`");
Check(missionNpc.Program != null && DialogueAudit.Warnings(missionNpc.Program).Count == 0,
    "no node is unreachable and no jump circles, so every branch can be heard");
Check(missionNpc.Program != null && DialogueAudit.GateVariables(missionNpc.Program).Count == 0,
    "the gates read globals and its own `@flag`s, so a scene need author nothing on the NPC");

string keywordReference = Path.Combine("..", "..", "keywords.html");
Check(File.Exists(keywordReference) &&
      File.ReadAllText(keywordReference).Contains("LevelKillsStart", StringComparison.Ordinal) &&
      File.ReadAllText(keywordReference).Contains("SmoothOperator", StringComparison.Ordinal),
    "keywords.html documents the tally's globals beside the level statistics");
    }
}
