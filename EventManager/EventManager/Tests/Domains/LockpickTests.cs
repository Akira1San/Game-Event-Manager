using Game;

// Task_FPS Phase 5 Part B: the shipped lockpick — a sweeping marker, one random sweet spot per
// lock, and a hold that has to stay inside the band.
partial class Program
{
    static void RunLockpickTests()
    {
bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;

string lockPath = "Source/Game/GameFiles/Lockpick.events";
Check(File.Exists(lockPath), "Lockpick.events ships in GameFiles");
string lockText = File.ReadAllText(lockPath);
var lockSheet = parser.Parse(lockText);

// No new words, and no analog `Lockpick.cs`: the whole pick is polls and shipped conditions.
bool lockWord = false;
foreach (var entry in WordRegistry.All)
    if (entry.Word.Contains("lockpick", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("sweet spot", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("tumbler", StringComparison.OrdinalIgnoreCase))
        lockWord = true;
Check(!lockWord, "no `lockpick` / `sweet spot` / `pick` keyword exists — the pick is a sheet");
Check(lockText.Contains("random 12 to 88", StringComparison.Ordinal) &&
      lockText.Contains("my PickSweet - my PickTolerance", StringComparison.Ordinal),
    "the sweet spot is rolled once per open and its two edges are cached, not recomputed per gate");
Check(lockText.Contains("L is held", StringComparison.Ordinal),
    "holding the pick is the shipped `<key> is held` condition inside a `when every` poll");

// ------------------------------------------------------------------
// Playing it: one door, one player in reach
// ------------------------------------------------------------------
void Press(EventRuntime engine, string key)
{
    engine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = key });
}

EventRuntime PickEngine(out FakeWorld world, out FakeActor door, out Dictionary<string, double> bars)
{
    world = new FakeWorld();
    door = new FakeActor("SideDoor");
    var player = new FakeActor("Player");
    world.AddActor(door);
    world.AddActor(player);
    world.SetDistance(door, player, 90);
    var engine = FreshEngine(world);
    engine.AddSheet(door, parser.Parse(lockText), "SideDoor");
    var fills = new Dictionary<string, double>();
    engine.OnSetProgress = (context, thing, value, reveal) => fills[thing] = value.AsNumber();
    bars = fills;
    engine.SessionStarted();
    engine.SceneStarted("Security_Test");
    engine.Tick(0);
    return engine;
}

double Local(EventRuntime engine, object actor, string name) =>
    engine.Variables.GetLocal(actor, name).AsNumber();
double Global(EventRuntime engine, string name) => engine.Variables.GetGlobal(name).AsNumber();

var pick = PickEngine(out var pickWorld, out var door, out var pickBars);
Check(Global(pick, "SideDoorLocked") == 1 && Local(pick, door, "PickOpen") == 0,
    "a scene starts with the side door locked and no pick in the lock");

Press(pick, "F");
pick.Tick(0.1);
double sweet = Local(pick, door, "PickSweet");
double low = Local(pick, door, "PickLow");
double high = Local(pick, door, "PickHigh");
Check(Local(pick, door, "PickOpen") == 1 && sweet >= 12 && sweet <= 88,
    "F within reach puts the pick in, on a sweet spot rolled inside the sheet's range");
Check(Near(low, sweet - 8) && Near(high, sweet + 8),
    "the band is the spot plus and minus `my PickTolerance`, so the tolerance is the difficulty");
Check(Local(pick, door, "PickProgress") == 0 && Local(pick, door, "PickPos") < 10,
    "the tumblers start at zero and the marker starts at the bottom of the bar");

// ---- the sweep: one poll, two end stops ------------------------------------------------------
pick.Variables.SetLocal(door, "PickPos", ValueBox.OfNumber(98));
pick.Variables.SetLocal(door, "PickDir", ValueBox.OfNumber(1));
pick.Tick(0.2);
Check(Near(Local(pick, door, "PickPos"), 100) && Near(Local(pick, door, "PickDir"), -1),
    "the marker reaches the top, stops at 100 and turns around instead of running off the bar");
pick.Variables.SetLocal(door, "PickPos", ValueBox.OfNumber(2));
pick.Variables.SetLocal(door, "PickDir", ValueBox.OfNumber(-1));
pick.Tick(0.3);
Check(Near(Local(pick, door, "PickPos"), 0) && Near(Local(pick, door, "PickDir"), 1),
    "and the same at the bottom, so the sweep is a ping-pong and not a one-way wipe");

pick.Variables.SetLocal(door, "PickPos", ValueBox.OfNumber(50));
pick.Variables.SetLocal(door, "PickDir", ValueBox.OfNumber(0));
pick.Tick(0.4);
Check(pickBars.TryGetValue("PickMarker", out double marker) && Near(marker, 50),
    "the marker bar paints `my PickPos`, so what the player sees is the number the hold reads");

// ---- inside the band: the tumblers turn ------------------------------------------------------
pick.Variables.SetLocal(door, "PickPos", ValueBox.OfNumber(sweet));
pick.Variables.SetLocal(door, "PickProgress", ValueBox.OfNumber(0));
pickWorld.SetHeld("L", true);
for (int i = 1; i <= 20; i++)
    pick.Tick(0.5 + i * 0.05);
double inside = Local(pick, door, "PickProgress");
Check(inside > 0 && Global(pick, "SideDoorLocked") == 1,
    "a hold inside the band turns the tumblers without opening the door yet");
Check(pickBars.TryGetValue("PickBar", out double tumblerBar) && Near(tumblerBar, inside),
    "the tumbler bar shows `my PickProgress`, so the two never disagree");
for (int i = 1; i <= 60 && Global(pick, "SideDoorLocked") == 1; i++)
    pick.Tick(1.5 + i * 0.05);
Check(Global(pick, "SideDoorLocked") == 0 && Local(pick, door, "PickOpen") == 0 &&
      Local(pick, door, "PickProgress") == 100,
    "holding to 100 gives the lock, closes the pick and stops the tumblers at 100");

// ---- outside the band: the pick scrapes and the tumblers slip back ----------------------------
var scrape = PickEngine(out var scrapeWorld, out var scrapeDoor, out _);
Press(scrape, "F");
scrape.Tick(0.1);
scrape.Variables.SetLocal(scrapeDoor, "PickPos", ValueBox.OfNumber(0));
scrape.Variables.SetLocal(scrapeDoor, "PickDir", ValueBox.OfNumber(0));
scrape.Variables.SetLocal(scrapeDoor, "PickProgress", ValueBox.OfNumber(20));
scrapeWorld.SetHeld("L", true);
for (int i = 1; i <= 5; i++)
    scrape.Tick(0.2 + i * 0.05);
Check(Local(scrape, scrapeDoor, "PickProgress") < 20 &&
      Local(scrape, scrapeDoor, "PickProgress") > 0,
    "holding outside the band takes progress away, so the pick is not a rubber stamp");
for (int i = 1; i <= 40; i++)
    scrape.Tick(0.5 + i * 0.05);
Check(Local(scrape, scrapeDoor, "PickProgress") == 0 &&
      Global(scrape, "SideDoorLocked") == 1,
    "the scrape never drives progress below zero, and a lock is never opened by it");

// ---- putting the pick away ------------------------------------------------------------------
scrapeWorld.SetHeld("L", false);
Press(scrape, "R");
scrape.Tick(3);
Check(Local(scrape, scrapeDoor, "PickOpen") == 0,
    "R puts the pick away, so the marker stops sweeping");
double parked = Local(scrape, scrapeDoor, "PickPos");
scrape.Tick(4);
Check(Near(Local(scrape, scrapeDoor, "PickPos"), parked),
    "with the pick away the marker holds still instead of drifting in the background");

// ---- a locked door is the only door the pick opens -------------------------------------------
var opened = PickEngine(out var openedWorld, out var openedDoor, out _);
opened.Variables.SetGlobal("SideDoorLocked", ValueBox.OfNumber(0));
Press(opened, "F");
opened.Tick(0.1);
Check(Local(opened, openedDoor, "PickOpen") == 0,
    "an open door takes no pick, so a finished door cannot be re-picked");

bool hidesSlab = false;
foreach (var ev in lockSheet.Events)
    foreach (var line in ev.Body)
        if (line.Statement is RawActionNode slab)
        {
            ActionSpec spec = ActionWords.Parse(slab.Words, _ => { });
            if (spec.Verb == ActionVerb.Hide && spec.Thing == "SideDoorSlab")
                hidesSlab = true;
        }
Check(!hidesSlab && lockText.Contains("set SideDoorLocked to 0", StringComparison.Ordinal),
    "the sheet writes `SideDoorLocked` and never hides the slab, so the door opens through the flag");
    }
}
