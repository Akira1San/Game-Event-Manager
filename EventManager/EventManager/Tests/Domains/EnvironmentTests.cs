using Game;

// Ducts: the crawl box, the clamp, and the shipped environment sheets (Task_FPS Phase 9 Part A).
partial class Program
{
    static void RunEnvironmentTests()
    {
// ------------------------------------------------------------------
// The duct box and the crawl clamp (pure rules)
// ------------------------------------------------------------------
bool Near(double a, double b) => Math.Abs(a - b) < 1e-6;

// A duct 110 wide, 90 tall and 500 long, so a half size of 55 x 45 x 250 (the scene's `Duct`).
Check(VentCrawl.Inside(0, 0, 0, 55, 45, 250),
    "a body at a duct's centre is inside it");
Check(VentCrawl.Inside(-55, 45, 250, 55, 45, 250),
    "a body resting on the duct's walls counts as inside, not outside");
Check(!VentCrawl.Inside(56, 0, 0, 55, 45, 250),
    "a body past the side wall is outside");
Check(!VentCrawl.Inside(0, 46, 0, 55, 45, 250),
    "a body above the duct's roof is outside");
Check(!VentCrawl.Inside(0, 0, 251, 55, 45, 250),
    "a body past the duct's mouth is outside");

Check(!VentCrawl.Clamp(10, 5, -100, 55, 45, 250, 25,
        out double insideX, out double insideY, out double insideZ) &&
      Near(insideX, 10) && Near(insideY, 5) && Near(insideZ, -100),
    "a body already inside the rail is left exactly where it is, and nothing is written");
Check(VentCrawl.Clamp(100, 0, 0, 55, 45, 250, 25, out double wallX, out _, out _) && Near(wallX, 30),
    "a body 45 past the wall is pulled back to the wall less the capsule radius");
Check(VentCrawl.Clamp(0, 200, 0, 55, 45, 250, 25, out _, out double roofY, out _) && Near(roofY, 20),
    "a body above the roof is brought back under it");
Check(VentCrawl.Clamp(0, 0, -400, 55, 45, 250, 25, out _, out _, out double endZ) && Near(endZ, -225),
    "a body past the mouth stops a radius short of the duct's end");
Check(VentCrawl.Clamp(12, 0, 0, 20, 45, 250, 25, out double thinX, out _, out _) && Near(thinX, 0),
    "a duct thinner than the capsule centres that axis instead of inverting the rail");
Check(VentCrawl.Clamp(0, 30, 0, 55, 20, 250, 25, out _, out double thinY, out _) && Near(thinY, 0),
    "a duct shorter than the capsule centres the body's height too");
Check(VentCrawl.Clamp(80, 0, 0, 55, 45, 250, 0, out double bareX, out _, out _) && Near(bareX, 55),
    "a body with no capsule radius clamps to the bare box");

VentCrawl.Clamp(100, 0, 0, 55, 45, 250, 25, out double onceX, out _, out _);
Check(!VentCrawl.Clamp(onceX, 0, 0, 55, 45, 250, 25, out double twiceX, out _, out _) &&
      Near(twiceX, onceX),
    "clamping twice changes nothing, so the volume can run on every tick");
Check(!VentCrawl.Clamp(30.2, 0, 0, 55, 45, 250, 25, out double hairX, out _, out _) && Near(hairX, 30),
    "a correction under MoveEpsilon is not reported, so a resting body is not nudged every tick");
Check(VentCrawl.Clamp(31, 0, 0, 55, 45, 250, 25, out double nudgedX, out _, out _) && Near(nudgedX, 30),
    "a correction over MoveEpsilon is reported, so a real poke through the wall is fixed");

// ------------------------------------------------------------------
// The shipped sheets
// ------------------------------------------------------------------
string environmentSheetPath = "Source/Game/GameFiles/Environment.events";
Check(File.Exists(environmentSheetPath), "Environment.events ships in GameFiles");
string environmentText = File.ReadAllText(environmentSheetPath);
var environmentSheet = parser.Parse(environmentText);
int environmentKeyEdges = 0;
int environmentFEdges = 0;
int environmentREdges = 0;
int environmentClimbs = 0;
int environmentStops = 0;
int environmentWarps = 0;
foreach (var ev in environmentSheet.Events)
{
    var trigger = TriggerClassifier.Classify(ev);
    if (trigger.Kind == TriggerKind.KeyPressed)
    {
        environmentKeyEdges++;
        if (string.Equals(trigger.Key, "F", StringComparison.OrdinalIgnoreCase))
            environmentFEdges++;
        else if (string.Equals(trigger.Key, "R", StringComparison.OrdinalIgnoreCase))
            environmentREdges++;
    }
    foreach (var line in ev.Body)
    {
        if (!(line.Statement is RawActionNode raw))
            continue;
        ActionVerb verb = ActionWords.Parse(raw.Words, _ => { }).Verb;
        if (verb == ActionVerb.Climb)
            environmentClimbs++;
        else if (verb == ActionVerb.StopClimbing)
            environmentStops++;
        else if (verb == ActionVerb.Teleport)
            environmentWarps++;
    }
}
Check(environmentKeyEdges == 7 && environmentFEdges == 6 && environmentREdges == 1,
    "Environment.events binds six F edges (climb, landing exit, let go, warp, keypad, note) and R for closing the note");
Check(environmentClimbs == 1 && environmentStops == 2 && environmentWarps == 1,
    "the ladder uses the shipped climb/stop words and the warp duct is a plain teleport");
Check(environmentText.Contains("me is above Ledge2 by 2", StringComparison.Ordinal) &&
      environmentText.Contains("unless me is climbing", StringComparison.Ordinal),
    "the mid-landing exit gates on height and the climb gate on `me is climbing`, both shipped");

// The player sheet keeps one `Event File` name per scene and pulls the controller in.
string environmentPlayerPath = "Source/Game/GameFiles/Environment_Player.events";
Check(File.Exists(environmentPlayerPath), "Environment_Player.events ships the scene's player sheet");
var environmentFiles = EventFiles.LoadAll("Source/Game/GameFiles");
EventFileResult environmentPlayer = null;
foreach (var result in environmentFiles)
    if (string.Equals(result.Name, "Environment_Player", StringComparison.OrdinalIgnoreCase))
        environmentPlayer = result;
Check(environmentPlayer != null && string.IsNullOrEmpty(environmentPlayer.Error),
    "Environment_Player.events resolves its includes (FPS_Player + Environment) with no cycle");
bool environmentPlayerStarts = false;
bool environmentPlayerKeys = false;
if (environmentPlayer?.File != null)
{
    foreach (var ev in environmentPlayer.File.Events)
    {
        TriggerKind kind = TriggerClassifier.Classify(ev).Kind;
        if (kind == TriggerKind.GameStart)
            environmentPlayerStarts = true;
        if (kind == TriggerKind.KeyPressed)
            environmentPlayerKeys = true;
    }
}
Check(environmentPlayerStarts,
    "the include chain expands to FPS_Player's `when game starts` block (pace and stamina)");
Check(environmentPlayerKeys,
    "and to Environment's F edges, so one sheet drives the whole scene");

// Nothing in the scene's language is a duct: the sheets name a ladder and a warp, not a vent word.
var environmentWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
foreach (var entry in WordRegistry.All)
    environmentWords.Add(entry.Word);
Check(!environmentWords.Contains("enter vent") && !environmentWords.Contains("crawl"),
    "no duct keyword exists — a duct is a component and a scene actor, not a word");

// ------------------------------------------------------------------
// Part B: the keypad, the note, and the `submits` row
// ------------------------------------------------------------------
// `when <thing> submits` is the shipped edge (`TriggerKind.Submitted`); the draft's
// `... is submitted` must never become one, because `submits` is the spelling Part B documents.
var submitProgram = parser.Parse("when KeypadBox submits\n  print \"ok\"\n");
var submitDescriptor = TriggerClassifier.Classify(submitProgram.Events[0]);
Check(submitDescriptor.Kind == TriggerKind.Submitted && submitDescriptor.RequireName == "KeypadBox",
    "`when <thing> submits` classifies as the submitted edge on the named box");

bool wrongSpellingSubmits = false;
try
{
    var wrongProgram = parser.Parse("when KeypadBox is submitted\n  print \"ok\"\n");
    wrongSpellingSubmits = wrongProgram.Events.Count > 0 &&
        TriggerClassifier.Classify(wrongProgram.Events[0]).Kind == TriggerKind.Submitted;
}
catch (ParseException) { }
Check(!wrongSpellingSubmits,
    "`when <thing> is submitted` is not the spelling — it never classifies as a submit");

// Both rows ship (Task 15 Part C), and the example the registry prints parses back to the edge.
int submitRows = 0;
bool submitExampleSubmits = false;
foreach (var entry in WordRegistry.All)
{
    if (!string.Equals(entry.Word, "when <thing> submits", StringComparison.Ordinal))
        continue;
    submitRows++;
    var exampleProgram = parser.Parse(entry.Example + "\n  print \"ok\"\n");
    submitExampleSubmits = exampleProgram.Events.Count > 0 &&
        TriggerClassifier.Classify(exampleProgram.Events[0]).Kind == TriggerKind.Submitted;
}
Check(submitRows == 1 && submitExampleSubmits,
    "WordRegistry carries one `when <thing> submits` row and its example parses to that edge");

string keywordReferencePath = Path.Combine("..", "..", "keywords.html");
Check(File.Exists(keywordReferencePath) &&
      File.ReadAllText(keywordReferencePath).Contains("when NameBox submits", StringComparison.Ordinal),
    "keywords.html prints the `submits` row's example, so the reference and the registry agree");

// The two submit blocks are one edge with two handlers, and only the right code changes anything.
bool HasVerb(EventNode ev, ActionVerb verb, string thing)
{
    foreach (var line in ev.Body)
        if (line.Statement is RawActionNode raw)
        {
            ActionSpec spec = ActionWords.Parse(raw.Words, _ => { });
            if (spec.Verb == verb && (thing == null || string.Equals(spec.Thing, thing, StringComparison.Ordinal)))
                return true;
        }
    return false;
}
bool HasTextGate(EventNode ev, out bool negated)
{
    negated = false;
    foreach (var line in ev.Body)
    {
        if (!line.IsCondition)
            continue;
        ConditionNode condition = Conditions.Parse(line.Words);
        if (condition.Kind != ConditionKind.TextIs || condition.Thing != "KeypadBox")
            continue;
        // `is not "…"` inverts on the node; `unless` is inverted where the line runs instead, so
        // either spelling is evidence of a negated gate.
        negated = condition.Negated ||
            (line.Words[0].Type == TokenType.Word && line.Words[0].Text == "unless");
        return true;
    }
    return false;
}
bool HasCursor(EventNode ev, CursorOp op)
{
    foreach (var line in ev.Body)
        if (line.Statement is CursorNode cursor && cursor.Op == op)
            return true;
    return false;
}
bool SetsVariable(EventNode ev, string name, double value)
{
    foreach (var line in ev.Body)
        if (line.Statement is SetNode set && set.Target != null && set.Target.Name == name &&
            set.Value is NumberValue number && Math.Abs(number.Value - value) < 1e-9)
            return true;
    return false;
}
bool ClearsBox(EventNode ev)
{
    foreach (var line in ev.Body)
        if (line.Statement is SetTextNode text && text.Target == "KeypadBox")
            return true;
    return false;
}
bool SelectsBox(EventNode ev)
{
    foreach (var line in ev.Body)
        if (line.Statement is RawActionNode raw)
        {
            ActionSpec spec = ActionWords.Parse(raw.Words, _ => { });
            if (spec.Verb == ActionVerb.Select && spec.All && spec.Thing == "KeypadBox")
                return true;
        }
    return false;
}
bool AddsHistory(EventNode ev)
{
    foreach (var line in ev.Body)
        if (line.Statement is AddBacklogNode)
            return true;
    return false;
}
bool TypesInto(EventNode ev, string target)
{
    foreach (var line in ev.Body)
        if (line.Statement is TypeTextNode typeText && typeText.Target == target)
            return true;
    return false;
}

EventNode padOpen = null;
EventNode padAccept = null;
EventNode padDeny = null;
EventNode doorBlock = null;
EventNode noteOpen = null;
EventNode noteClose = null;
EventNode environmentStart = null;
int submitEdges = 0;
foreach (var ev in environmentSheet.Events)
{
    var trigger = TriggerClassifier.Classify(ev);
    if (trigger.Kind == TriggerKind.SceneStart)
        environmentStart = ev;
    if (trigger.Kind == TriggerKind.Submitted)
        submitEdges++;
    if (trigger.Kind == TriggerKind.Submitted && trigger.RequireName == "KeypadBox" &&
        HasTextGate(ev, out bool unless))
    {
        if (unless)
            padDeny = ev;
        else
            padAccept = ev;
    }
    if (HasVerb(ev, ActionVerb.Focus, "KeypadBox"))
        padOpen = ev;
    if (HasVerb(ev, ActionVerb.Hide, "OfficeDoor"))
        doorBlock = ev;
    if (AddsHistory(ev))
        noteOpen = ev;
    if (HasVerb(ev, ActionVerb.HideGroup, "note") && SetsVariable(ev, "NoteOpen", 0))
        noteClose = ev;
}
Check(submitEdges == 2,
    "the keypad hangs two handlers off one `submits` edge: the right code and the wrong one");
Check(environmentStart != null && HasVerb(environmentStart, ActionVerb.HideGroup, "keypad") &&
      HasVerb(environmentStart, ActionVerb.HideGroup, "note") &&
      SetsVariable(environmentStart, "OfficeDoorLocked", 1) && SetsVariable(environmentStart, "NoteOpen", 0),
    "the scene starts with both panels hidden, the door locked and the note closed");
Check(padOpen != null && HasVerb(padOpen, ActionVerb.ShowGroup, "keypad") &&
      HasCursor(padOpen, CursorOp.Unlock) && HasVerb(padOpen, ActionVerb.Focus, "KeypadBox") &&
      ClearsBox(padOpen) && SelectsBox(padOpen),
    "F at the pad shows it, hands the pointer back, empties the box and focuses it");
Check(padAccept != null && SetsVariable(padAccept, "OfficeDoorLocked", 0) &&
      HasVerb(padAccept, ActionVerb.HideGroup, "keypad") &&
      HasVerb(padAccept, ActionVerb.Unfocus, "KeypadBox") && HasCursor(padAccept, CursorOp.Lock),
    "the right code unlocks the door's global, hides the pad, drops the caret and takes the pointer back");
Check(padDeny != null && SelectsBox(padDeny) && HasVerb(padDeny, ActionVerb.PlaySound, null) &&
      !SetsVariable(padDeny, "OfficeDoorLocked", 0) && !HasVerb(padDeny, ActionVerb.HideGroup, "keypad"),
    "a wrong code is the `is not` form, reselects the box for a retry and changes no state");
Check(doorBlock != null && environmentText.Contains("when OfficeDoorLocked changes", StringComparison.Ordinal) &&
      HasVerb(doorBlock, ActionVerb.Hide, "OfficeDoor"),
    "the door watches the global, not the pad, so anything that unlocks it opens the same slab");
Check(noteOpen != null && HasVerb(noteOpen, ActionVerb.ShowGroup, "note") && AddsHistory(noteOpen) &&
      TypesInto(noteOpen, "NoteLabel") && !HasCursor(noteOpen, CursorOp.Unlock),
    "F reads the note: shows the panel, adds the line to the backlog and types it into the label, pointer still captured");
Check(noteClose != null && HasVerb(noteClose, ActionVerb.HideGroup, "note") &&
      SetsVariable(noteClose, "NoteOpen", 0),
    "R closes the note and clears NoteOpen, so the next F opens it again");
    }
}
