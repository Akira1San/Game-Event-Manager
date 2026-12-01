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
int environmentClimbs = 0;
int environmentStops = 0;
int environmentWarps = 0;
foreach (var ev in environmentSheet.Events)
{
    if (TriggerClassifier.Classify(ev).Kind == TriggerKind.KeyPressed)
        environmentKeyEdges++;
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
Check(environmentKeyEdges == 4,
    "Environment.events binds four F edges: climb, mid-landing exit, let go, warp");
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
    }
}
