using Game;

// Task_FPS Phase 5 Part A: the hacking sheet, its five styles, and the rule that none of them is a
// new word. The styles are played headlessly against the shipped file, so the sheet is what is
// tested and not a copy of it.
partial class Program
{
    static void RunHackingTests()
    {
bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;

string hackingPath = "Source/Game/GameFiles/Hacking.events";
Check(File.Exists(hackingPath), "Hacking.events ships in GameFiles");
string hackingText = File.ReadAllText(hackingPath);
var hackingSheet = parser.Parse(hackingText);

// ------------------------------------------------------------------
// No new words: the whole menu is variables, shipped triggers and shipped actions
// ------------------------------------------------------------------
bool hackingWord = false;
foreach (var entry in WordRegistry.All)
    if (entry.Word.Contains("hacking", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("lockpick", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("sweet spot", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("qte", StringComparison.OrdinalIgnoreCase))
        hackingWord = true;
Check(!hackingWord,
    "no keyword was added: a hack is a style variable, a poll, a submit edge and clicks");

// The two shapes the draft got wrong: there is no `when <thing> is held`, and the button edge is
// `when <thing> is pressed` — the sheet uses the shipped `H is held` *condition* instead.
bool heldButtonTrigger = false;
foreach (var ev in hackingSheet.Events)
{
    var trigger = TriggerClassifier.Classify(ev);
    if (trigger.Kind == TriggerKind.ButtonPressed || trigger.Kind == TriggerKind.ButtonReleased)
        heldButtonTrigger = true;
}
Check(!heldButtonTrigger,
    "the sheet never asks for a held *button* trigger: hold-to-hack is `when every` + `H is held`");
Check(hackingText.Contains("H is held", StringComparison.Ordinal) &&
      hackingText.Contains("unless H is held", StringComparison.Ordinal),
    "the hold style polls the shipped `<key> is held` condition, and its decay reads `unless H is held`");

// F engages and H works: one block per key, because every block is tested against the same tick.
bool engagesOnF = false;
int hEdges = 0;
foreach (var ev in hackingSheet.Events)
{
    var trigger = TriggerClassifier.Classify(ev);
    if (trigger.Kind != TriggerKind.KeyPressed)
        continue;
    if (string.Equals(trigger.Key, "F", StringComparison.OrdinalIgnoreCase))
        engagesOnF = true;
    if (string.Equals(trigger.Key, "H", StringComparison.OrdinalIgnoreCase))
        hEdges++;
}
Check(engagesOnF && hEdges == 3,
    "F engages the terminal and three H handlers carry the stat check (grant, brute force, refusal)");

// ------------------------------------------------------------------
// Playing it: one terminal, one player in reach, one Style
// ------------------------------------------------------------------
void Press(EventRuntime engine, string key)
{
    engine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = key });
}

void Click(EventRuntime engine, string thing)
{
    engine.RaisePushAll(new PushSignal { Kind = TriggerKind.Clicked, Name = thing });
}

// The defaults block runs at the scene start, so the Style, the difficulty and the player's skill
// are written after it: that is the same order an editor's variables panel and a player's aug give.
EventRuntime HackEngine(string style, double level, double difficulty, out FakeWorld world,
    out FakeActor terminal, out Dictionary<string, double> bars, Dictionary<string, string> readouts = null)
{
    world = new FakeWorld();
    terminal = new FakeActor("HackTerminal");
    var player = new FakeActor("Player");
    var box = new FakeActor("HackCodeBox");
    world.AddActor(terminal);
    world.AddActor(player);
    world.AddActor(box);
    world.SetDistance(terminal, player, 90);
    var engine = FreshEngine(world);
    engine.AddSheet(terminal, parser.Parse(hackingText), "HackTerminal");
    var fills = new Dictionary<string, double>();
    engine.OnSetProgress = (context, thing, value, reveal) => fills[thing] = value.AsNumber();
    engine.OnSetText = (context, thing, value, reveal) =>
    {
        if (readouts != null)
            readouts[thing] = value.AsText();
    };
    bars = fills;
    engine.SessionStarted();
    engine.SceneStarted("Security_Test");
    engine.Tick(0);
    engine.Variables.SetLocal(terminal, "Style", ValueBox.OfText(style));
    engine.Variables.SetLocal(terminal, "HackDifficulty", ValueBox.OfNumber(difficulty));
    engine.Variables.SetGlobal("HackLevel", ValueBox.OfNumber(level));
    return engine;
}

double Local(EventRuntime engine, object actor, string name) =>
    engine.Variables.GetLocal(actor, name).AsNumber();
double Global(EventRuntime engine, string name) => engine.Variables.GetGlobal(name).AsNumber();
string LocalText(EventRuntime engine, object actor, string name) =>
    engine.Variables.GetLocal(actor, name).AsText();

// ---- 1. the stat check: a higher level grants, no minigame ----------------------------------
var statTexts = new Dictionary<string, string>();
var stat = HackEngine("stat", 5, 3, out _, out var statTerminal, out var statBars, statTexts);
Check(Global(stat, "VaultLocked") == 1 && Local(stat, statTerminal, "HackOpen") == 0,
    "a scene starts with the vault locked and the terminal's panel shut");
Press(stat, "F");
stat.Tick(0.1);
Check(Local(stat, statTerminal, "HackOpen") == 1,
    "F within reach opens the terminal's panel");
Press(stat, "H");
stat.Tick(0.2);
Check(Global(stat, "VaultLocked") == 0 && Local(stat, statTerminal, "HackOpen") == 0,
    "H with a higher HackLevel than the terminal's difficulty unlocks the vault and closes the panel");
Check(statBars.TryGetValue("HackBar", out double grantedBar) && Near(grantedBar, 100),
    "the grant fills the panel's bar to 100");
Check(statTexts.TryGetValue("HackStatus", out string grantedReadout) &&
      grantedReadout == "Access granted",
    "and the panel's readout says so");

// The refusal and the brute force are one press each: the roll is 40%, so the test presses until
// the roll misses. Twenty misses in a row would be 0.4^20 — a resolution no suite will meet.
// Each attempt is a fresh terminal, because a brute-force success opens the vault and an open
// vault refuses the next press (that is the point of the `VaultLocked is 1` gate).
bool sawRefusal = false;
bool refusalKeptLock = true;
for (int attempt = 0; attempt < 12 && !sawRefusal; attempt++)
{
    var deny = HackEngine("stat", 0, 9, out _, out var denyTerminal, out _);
    Press(deny, "F");
    deny.Tick(0.1);
    Press(deny, "H");
    deny.Tick(0.2);
    if (Global(deny, "VaultLocked") == 1)
    {
        sawRefusal = true;
        refusalKeptLock = Local(deny, denyTerminal, "HackOpen") == 0 &&
                          Local(deny, denyTerminal, "HackProgress") == 0 &&
                          Local(deny, denyTerminal, "HackTries") == 1;
    }
}
Check(sawRefusal && refusalKeptLock,
    "a press the 40% brute force misses closes the panel and leaves the vault locked, so a retry is a new roll");

// ---- 2. the keycode: the shipped submit edge, right and wrong --------------------------------
var code = HackEngine("code", 0, 0, out var codeWorld, out var codeTerminal, out _);
Press(code, "F");
code.Tick(0.1);
var codeBox = codeWorld.FindActor("HackCodeBox");
Check(Local(code, codeTerminal, "HackOpen") == 1 &&
      hackingText.Contains("focus HackCodeBox", StringComparison.Ordinal),
    "F opens the panel and focuses the box, like the office keypad");
codeWorld.SetText(codeBox, "0000");
code.RaisePushAll(new PushSignal { Kind = TriggerKind.Submitted, Name = "HackCodeBox", Other = codeBox });
code.Tick(0.2);
Check(Global(code, "VaultLocked") == 1 && Local(code, codeTerminal, "HackOpen") == 1,
    "a wrong code is the `is` read that misses: the vault stays locked and the box stays up");
codeWorld.SetText(codeBox, "0451");
code.RaisePushAll(new PushSignal { Kind = TriggerKind.Submitted, Name = "HackCodeBox", Other = codeBox });
code.Tick(0.3);
Check(Global(code, "VaultLocked") == 0 && Local(code, codeTerminal, "HackOpen") == 0,
    "the right code unlocks the vault and closes the panel");

// ---- 3. hold-to-hack: a poll fills it, letting go is a pause, not a reset ---------------------
var hold = HackEngine("hold", 0, 0, out var holdWorld, out var holdTerminal, out var holdBars);
Press(hold, "F");
hold.Tick(0.1);
holdWorld.SetHeld("H", true);
for (int i = 1; i <= 20; i++)
    hold.Tick(0.1 + i * 0.05);
double heldHalf = Local(hold, holdTerminal, "HackProgress");
Check(heldHalf > 0 && heldHalf < 100,
    "one second of holding H fills the cipher bar partway");
holdWorld.SetHeld("H", false);
for (int i = 1; i <= 10; i++)
    hold.Tick(1.2 + i * 0.05);
double afterRelease = Local(hold, holdTerminal, "HackProgress");
Check(afterRelease < heldHalf && afterRelease > 0,
    "letting go decays the progress instead of wiping it, so a pause is recoverable");
holdWorld.SetHeld("H", true);
for (int i = 1; i <= 80 && Global(hold, "VaultLocked") == 1; i++)
    hold.Tick(2 + i * 0.05);
Check(Global(hold, "VaultLocked") == 0 && Local(hold, holdTerminal, "HackProgress") == 100,
    "holding to 100 clicks the lock open and the bar stops at 100, never above");
Check(holdBars.TryGetValue("HackBar", out double holdBar) && Near(holdBar, 100),
    "and the panel's bar shows the same 100");

// ---- 4. the sequence QTE: 1, 2, 3, 4 in order, on a clock ------------------------------------
var sequence = HackEngine("sequence", 0, 0, out _, out var sequenceTerminal, out _);
Press(sequence, "F");
sequence.Tick(0.1);
double stagedClock = Local(sequence, sequenceTerminal, "SequenceClock");
Check(Local(sequence, sequenceTerminal, "SequenceStep") == 1 &&
      stagedClock > 3 && stagedClock <= 4,
    "F stages the QTE at step 1 with its four-second clock already ticking");
Press(sequence, "2");
sequence.Tick(0.2);
Check(Local(sequence, sequenceTerminal, "SequenceStep") == 1,
    "a digit out of order is ignored, so a slip costs clock and not the whole hack");
Press(sequence, "1");
sequence.Tick(0.3);
Check(Local(sequence, sequenceTerminal, "SequenceStep") == 2,
    "the right digit advances the step and restarts the clock");
Press(sequence, "2");
sequence.Tick(0.4);
Press(sequence, "3");
sequence.Tick(0.5);
Press(sequence, "4");
sequence.Tick(0.6);
Check(Global(sequence, "VaultLocked") == 0 && Local(sequence, sequenceTerminal, "HackOpen") == 0,
    "1-2-3-4 in order unlocks the vault and closes the panel");

var timeout = HackEngine("sequence", 0, 0, out _, out var timeoutTerminal, out _);
Press(timeout, "F");
timeout.Tick(0.1);
Press(timeout, "1");
timeout.Tick(0.2);
for (int i = 1; i <= 60; i++)
    timeout.Tick(0.2 + i * 0.1);
Check(Global(timeout, "VaultLocked") == 1 && Local(timeout, timeoutTerminal, "HackOpen") == 0 &&
      Local(timeout, timeoutTerminal, "SequenceStep") == 0,
    "the clock running out resets the QTE without unlocking anything");

// ---- 5. whack-a-node: six clicks fill the bar and open the vault -----------------------------
var nodes = HackEngine("nodes", 0, 0, out _, out var nodesTerminal, out var nodeBars);
Press(nodes, "F");
nodes.Tick(0.1);
string[] nodeNames = { "HackNode1", "HackNode2", "HackNode3", "HackNode4", "HackNode5", "HackNode6" };
for (int i = 0; i < 4; i++)
{
    Click(nodes, nodeNames[i]);
    nodes.Tick(0.2 + i * 0.1);
}
Check(Local(nodes, nodesTerminal, "NodesHit") == 4 && Global(nodes, "VaultLocked") == 1,
    "four nodes of six leave the vault locked");
Check(nodeBars.TryGetValue("HackBar", out double fourNodes) && Near(fourNodes, 64),
    "each node adds a sixth of the bar, so four read 64");
for (int i = 4; i < 6; i++)
{
    Click(nodes, nodeNames[i]);
    nodes.Tick(0.7 + i * 0.1);
}
Check(Global(nodes, "VaultLocked") == 0 && Local(nodes, nodesTerminal, "NodesHit") == 6,
    "the sixth node unlocks the vault on the become edge");
Check(nodeBars.TryGetValue("HackBar", out double sixNodes) && Near(sixNodes, 100),
    "and the unlock paints the last of the bar, so 96 never shows as a finished hack");

var trace = HackEngine("nodes", 0, 0, out _, out var traceTerminal, out _);
Press(trace, "F");
trace.Tick(0.1);
Click(trace, "HackNode1");
trace.Tick(0.2);
// A tenth-of-a-second poll fires when the tick's own gap is at least that, and floating error makes
// some 0.1 gaps a hair short, so the loop deliberately overshoots the eight-second trace.
for (int i = 1; i <= 140; i++)
    trace.Tick(0.2 + i * 0.11);
Check(Local(trace, traceTerminal, "NodesHit") == 0 && Global(trace, "VaultLocked") == 1 &&
      Local(trace, traceTerminal, "HackOpen") == 1,
    "a trace that completes puts the six nodes back and keeps the panel up for another try");

// ---- one terminal cannot be worked from across the room --------------------------------------
var far = HackEngine("stat", 9, 1, out var farWorld, out var farTerminal, out _);
farWorld.SetDistance(farTerminal, farWorld.FindActor("Player"), 400);
Press(far, "F");
far.Tick(0.1);
Check(Local(far, farTerminal, "HackOpen") == 0 && Global(far, "VaultLocked") == 1,
    "F out of reach opens nothing, so a terminal is engaged at the terminal");

// ---- the door watches the flag, not the sheet -------------------------------------------------
bool hidesSlab = false;
foreach (var ev in hackingSheet.Events)
    foreach (var line in ev.Body)
        if (line.Statement is RawActionNode slab)
        {
            ActionSpec spec = ActionWords.Parse(slab.Words, _ => { });
            if (spec.Verb == ActionVerb.Hide && spec.Thing == "VaultDoor")
                hidesSlab = true;
        }
Check(!hidesSlab && hackingText.Contains("set VaultLocked to 0", StringComparison.Ordinal),
    "the sheet writes `VaultLocked` and never hides the slab, so a keycard opens the same door through the same flag");
    }
}
