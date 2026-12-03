using Game;

// Task_FPS Phase 5 Part C: the security set — the pure camera cone, the sheet that turns a laser
// touch and a full meter into an alarm, and the turret cut-off. The cone is arithmetic the suite
// owns; the sheet is played headlessly against the shipped file, so what is tested is the file.
partial class Program
{
    static void RunSecurityTests()
    {
bool Near2(double a, double b) => Math.Abs(a - b) < 1e-9;

// ------------------------------------------------------------------
// The pure rule: a cone is an angle and a range, and the meter is a rate
// ------------------------------------------------------------------
// Straight ahead of a +Z lens is inside; the same distance behind it is not — which is the whole
// reason `sees` could not be used for a camera.
Check(SecurityCone.InCone(0, 0, 500, 0, 0, 1, 70, 900),
    "a body straight ahead of the lens, in range, is inside the cone");
Check(!SecurityCone.InCone(0, 0, -500, 0, 0, 1, 70, 900),
    "a body behind the lens is outside it, which `sees` cannot say");

// The edge of the cone: 35 degrees is exactly half of 70 and counts as inside, 40 does not.
double coneEdge = 35.0 * Math.PI / 180.0;
Check(SecurityCone.InCone(400 * Math.Sin(coneEdge), 0, 400 * Math.Cos(coneEdge), 0, 0, 1, 70, 900),
    "a body on the cone's own edge counts as seen, so the boundary is inclusive");
double coneOut = 40.0 * Math.PI / 180.0;
Check(!SecurityCone.InCone(400 * Math.Sin(coneOut), 0, 400 * Math.Cos(coneOut), 0, 0, 1, 70, 900),
    "a body a few degrees past the edge is out");
Check(!SecurityCone.InCone(0, 500, 0, 0, 0, 1, 70, 900),
    "a body directly overhead is out of a camera looking level — the cone is three-dimensional");

// Range: the edge counts, one unit past it does not, and a range of nothing sees nothing.
Check(SecurityCone.InCone(0, 0, 900, 0, 0, 1, 70, 900),
    "a body exactly at the lens's range is still seen");
Check(!SecurityCone.InCone(0, 0, 901, 0, 0, 1, 70, 900),
    "a body one unit past the range is not");
Check(!SecurityCone.InCone(0, 0, 10, 0, 0, 1, 70, 0),
    "a range of zero sees nothing rather than everything at the lens");

// A forward that is not a unit vector measures the same angle; a lens with no direction sees
// nothing, because a camera nobody aimed is not a camera that watches the whole room.
Check(SecurityCone.InCone(0, 0, 500, 0, 0, 2, 70, 900) &&
      !SecurityCone.InCone(0, 0, -500, 0, 0, 2, 70, 900),
    "a scaled forward still measures the angle between the two vectors");
Check(!SecurityCone.InCone(0, 0, 500, 0, 0, 0, 70, 900),
    "a zero forward sees nothing");
Check(SecurityCone.InCone(0, 0, 0, 0, 0, 1, 70, 900),
    "a body standing on the lens is inside every cone, so the angle never divides by zero");

// The wall is a separate answer: the cone is arithmetic, the raycast is the world's.
Check(!SecurityCone.Seen(true, false) && !SecurityCone.Seen(false, true) && SecurityCone.Seen(true, true),
    "a sighting needs both the cone and a clear line, so a wall alone stops it");

// The meter: 2.5 seconds to full, 4 seconds to empty, and never past either end.
Check(Near2(SecurityCone.Meter(0, true, 1.25, 2.5, 4), 50),
    "half the fill time reads half the meter");
Check(Near2(SecurityCone.Meter(90, true, 1.0, 2.5, 4), 100),
    "a long stare fills to 100 and never above it, so the threshold cannot be skipped over");
Check(Near2(SecurityCone.Meter(100, false, 2.0, 2.5, 4), 50),
    "half the drain time takes a full meter halfway back down");
Check(SecurityCone.Meter(10, false, 10, 2.5, 4) == 0,
    "a meter that drains out stops at 0");
Check(Near2(SecurityCone.Meter(40, true, 0, 2.5, 4), 40),
    "a zero-length tick changes nothing");
Check(Near2(SecurityCone.Meter(0, true, 0.05, 0, 4), 100) &&
      Near2(SecurityCone.Meter(100, false, 0.05, 2.5, 0), 0),
    "a zero fill or drain time is a step, not a division");
Check(Near2(SecurityCone.Meter(-5, false, 0.1, 2.5, 4), 0) &&
      Near2(SecurityCone.Meter(140, true, 0.1, 2.5, 4), 100),
    "a meter that starts outside 0..100 is pulled back into it");
Check(SecurityCone.DefaultFillSeconds > 0 && SecurityCone.DefaultDrainSeconds > 0 &&
      SecurityCone.DefaultRange > 0 && SecurityCone.DefaultFieldOfView > 0 &&
      SecurityCone.DefaultFieldOfView < 360 && SecurityCone.Full == 100,
    "the defaults are a usable camera: a cone, a range and a meter that tops out at 100");

// The cone is pure: no Flax type reaches into the rule, so the unit tests own every number in it.
string conePath = "Source/Game/Runtime/SecurityCone.cs";
string coneSource = File.Exists(conePath) ? File.ReadAllText(conePath) : "";
Check(coneSource.Length > 0 && !coneSource.Contains("FlaxEngine", StringComparison.Ordinal),
    "SecurityCone.cs is pure C# with no engine types, so the cone is testable arithmetic");

// ------------------------------------------------------------------
// The sheet: no new words, no Phase 3 registry
// ------------------------------------------------------------------
string securityPath = "Source/Game/GameFiles/Security.events";
Check(File.Exists(securityPath), "Security.events ships in GameFiles");
string securityText = File.ReadAllText(securityPath);
var securitySheet = parser.Parse(securityText);

bool securityWord = false;
foreach (var entry in WordRegistry.All)
    if (entry.Word.Contains("laser", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("turret", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("alarm", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("cone", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("security", StringComparison.OrdinalIgnoreCase))
        securityWord = true;
Check(!securityWord,
    "no keyword was added: an alarm is a message, a cut-off is a global and a cone is a component");

string bridgePath = "Source/Game/Bridge/SecurityCamera.cs";
string bridgeSource = File.Exists(bridgePath) ? File.ReadAllText(bridgePath) : "";
Check(bridgeSource.Contains("SecurityCone.Meter", StringComparison.Ordinal) &&
      bridgeSource.Contains("SecurityCone.InCone", StringComparison.Ordinal) &&
      bridgeSource.Contains("SetGlobal(meterName", StringComparison.Ordinal),
    "the camera component only measures: it asks the pure cone and writes the meter global");
Check(!bridgeSource.Contains("AwarenessRegistry", StringComparison.Ordinal) &&
      !bridgeSource.Contains("StealthSystem", StringComparison.Ordinal) &&
      !coneSource.Contains("AwarenessRegistry", StringComparison.Ordinal) &&
      !coneSource.Contains("StealthSystem", StringComparison.Ordinal),
    "a camera does not reach into Phase 3: it has its own cone and meter, no alert registry and no stealth system");

// The meter belongs to the component and the meaning belongs to the sheet: the sheet clears it and
// reads its edge, but never nudges it, so the two cannot disagree about how full it is.
Check(!securityText.Contains("add to CameraDetection", StringComparison.Ordinal) &&
      securityText.Contains("when CameraDetection becomes 100", StringComparison.Ordinal),
    "the sheet reacts to the meter's edge and never fills it itself");

// The laser's hit is the shipped typed `damage`, so its element is one word and the victim's own
// resistance is spent by the engine.
ActionSpec laserHit = null;
foreach (var ev in securitySheet.Events)
    foreach (var line in ev.Body)
        if (line.Statement is RawActionNode raw)
        {
            ActionSpec spec = ActionWords.Parse(raw.Words, _ => { });
            if (spec.Verb == ActionVerb.Damage)
                laserHit = spec;
        }
Check(laserHit != null && laserHit.Thing == "me" && Near2(laserHit.Number, 25) &&
      laserHit.HasType && laserHit.Type == "fire",
    "the grid's hit parses as `damage me by 25 fire` — a typed hit on the player, not a message");
Check(securityText.Contains("when me touches LaserGrid", StringComparison.Ordinal) &&
      securityText.Contains("LaserArmed is 1", StringComparison.Ordinal),
    "the grid burns on the contact's enter edge, gated on the switch's flag");

// ------------------------------------------------------------------
// Playing it: the laser, the panel, the camera meter, the cut-offs
// ------------------------------------------------------------------
void Click(EventRuntime engine, string thing)
{
    engine.RaisePushAll(new PushSignal { Kind = TriggerKind.Clicked, Name = thing });
}

// The player's sheet plus a Game sheet that counts alarms, because `send message "alarm"` is the
// seam the rest of the project reads (Consequences.events counts it the same way).
EventRuntime SecurityEngine(FakeWorld world, out FakeActor player)
{
    player = new FakeActor("Player");
    var game = new FakeActor("Game");
    world.AddActor(player);
    world.AddActor(game);
    world.AddActor(new FakeActor("LaserGrid"));
    world.AddActor(new FakeActor("LaserSwitch"));
    world.AddActor(new FakeActor("AlarmPanel"));
    world.AddActor(new FakeActor("CameraSwitch"));
    world.AddActor(new FakeActor("TurretPanel"));
    var engine = FreshEngine(world);
    engine.AddSheet(player, parser.Parse(securityText), "Player");
    engine.AddSheet(game, parser.Parse("when message \"alarm\" arrives\n  add 1 to AlarmHits"), "Game");
    engine.PollTouches = true;
    engine.SessionStarted();
    engine.SceneStarted("Security_Test");
    engine.Tick(0);
    return engine;
}

double Global(EventRuntime engine, string name) => engine.Variables.GetGlobal(name).AsNumber();

// ---- the defaults ---------------------------------------------------------------------------
var secWorld = new FakeWorld();
var sec = SecurityEngine(secWorld, out var secPlayer);
Check(Global(sec, "AlarmRaised") == 0 && Global(sec, "CamerasLive") == 1 &&
      Global(sec, "LaserArmed") == 1 && Global(sec, "TurretDisabled") == 0 &&
      Global(sec, "CameraDetection") == 0,
    "a scene starts quiet, with the cameras and the grid live and the turret up");

// ---- the laser grid: damage, an alarm, and one burn per crossing ----------------------------
var rawActions = new List<string>();
sec.OnRawAction = (context, words) => rawActions.Add(J(words));
var laser = secWorld.FindActor("LaserGrid");
secWorld.SetTouching(secPlayer, laser, true);
sec.Tick(0.5);
Check(rawActions.Exists(w => w == "damage me by 25 fire"),
    "walking into the grid runs the typed 25-point fire hit on the player");
Check(Global(sec, "AlarmRaised") == 1,
    "and it raises the alarm flag in the same block");
// A message sent during a tick is delivered on the next one, so the counter is read a tick later.
sec.Tick(0.75);
Check(Global(sec, "AlarmHits") == 1,
    "the block's `send message \"alarm\"` reaches the Game sheet once");

sec.Tick(1.0);
sec.Tick(1.5);
Check(rawActions.FindAll(w => w.StartsWith("damage", StringComparison.Ordinal)).Count == 1,
    "standing in the beam burns once, not once a tick — the contact's enter edge is the hit");

// The switch takes it down; a second crossing is then only a crossing.
Click(sec, "LaserSwitch");
sec.Tick(2.0);
Check(Global(sec, "LaserArmed") == 0, "the wall switch cuts the grid");
secWorld.SetTouching(secPlayer, laser, false);
sec.Tick(2.5);
secWorld.SetTouching(secPlayer, laser, true);
sec.Tick(3.0);
sec.Tick(3.25);
Check(rawActions.FindAll(w => w.StartsWith("damage", StringComparison.Ordinal)).Count == 1 &&
      Global(sec, "AlarmHits") == 1,
    "a cut grid neither burns nor reports, so the switch is a real cut-off and not a label");

// One press, one flip: the cut-off's second press is a no-op, not a re-arm. (Two blocks gated on
// opposite values would both match the same click and land back where they started.)
Click(sec, "LaserSwitch");
sec.Tick(3.5);
Check(Global(sec, "LaserArmed") == 0,
    "pressing the cut-off again leaves the grid down, so one click never flips a state twice");

// ---- the alarm panel: one alarm per press, and the flag is the state ------------------------
var panelWorld = new FakeWorld();
var panel = SecurityEngine(panelWorld, out _);
Click(panel, "AlarmPanel");
panel.Tick(0.5);
panel.Tick(0.75);
Check(Global(panel, "AlarmRaised") == 1 && Global(panel, "AlarmHits") == 1,
    "the alarm panel raises the alarm and reports it once");
Click(panel, "AlarmPanel");
panel.Tick(1.0);
panel.Tick(1.25);
Check(Global(panel, "AlarmRaised") == 1 && Global(panel, "AlarmHits") == 1,
    "pressing an already-raised panel changes nothing and reports no second alarm");

// ---- the camera meter: a full meter is one sighting, and only when it fills ------------------
var camWorld = new FakeWorld();
var cam = SecurityEngine(camWorld, out _);
cam.Variables.SetGlobal("CameraDetection", ValueBox.OfNumber(99));
cam.Tick(0.5);
Check(Global(cam, "AlarmHits") == 0 && Global(cam, "AlarmRaised") == 0,
    "a nearly full meter is not a sighting");
cam.Variables.SetGlobal("CameraDetection", ValueBox.OfNumber(100));
cam.Tick(1.0);
cam.Tick(1.25);
Check(Global(cam, "AlarmRaised") == 1 && Global(cam, "AlarmHits") == 1,
    "the meter reaching 100 raises the alarm through the same `send message \"alarm\"` seam");
cam.Tick(1.5);
cam.Tick(2.0);
Check(Global(cam, "AlarmHits") == 1,
    "a camera that keeps looking does not re-raise it — the edge, not the level");

// An alarm the panel already raised is not raised again by the camera.
var bothWorld = new FakeWorld();
var both = SecurityEngine(bothWorld, out _);
Click(both, "AlarmPanel");
both.Tick(0.5);
both.Variables.SetGlobal("CameraDetection", ValueBox.OfNumber(100));
both.Tick(1.0);
both.Tick(1.25);
Check(Global(both, "AlarmHits") == 1 && Global(both, "AlarmRaised") == 1,
    "two alarms in the same room are one alarm: the flag keeps the panel and the camera in step");

// ---- the camera kill switch -----------------------------------------------------------------
var cutWorld = new FakeWorld();
var cut = SecurityEngine(cutWorld, out _);
cut.Variables.SetGlobal("CameraDetection", ValueBox.OfNumber(80));
Click(cut, "CameraSwitch");
cut.Tick(0.5);
cut.Tick(0.75);
Check(Global(cut, "CamerasLive") == 0 && Global(cut, "CameraDetection") == 0 &&
      Global(cut, "AlarmRaised") == 0 && Global(cut, "AlarmHits") == 0,
    "the kill switch cuts the feed and clears a half-filled meter without reporting a sighting");

// The silence is the sighting block's own `CamerasLive is 1` gate, not the meter being cleared: the
// component can still measure a cut camera, so the meter is driven to 100 and the alarm stays quiet.
cut.Variables.SetGlobal("CameraDetection", ValueBox.OfNumber(100));
cut.Tick(1.0);
cut.Tick(1.25);
Check(Global(cut, "CameraDetection") == 100 && Global(cut, "AlarmRaised") == 0 &&
      Global(cut, "AlarmHits") == 0,
    "a cut camera whose meter reaches 100 trips nothing, so the kill switch silences it and not just the meter");

// The gate is a switch, not a permanent mute: with the feed restored a full meter reports again.
cut.Variables.SetGlobal("CamerasLive", ValueBox.OfNumber(1));
cut.Variables.SetGlobal("CameraDetection", ValueBox.OfNumber(99));
cut.Tick(1.5);
cut.Variables.SetGlobal("CameraDetection", ValueBox.OfNumber(100));
cut.Tick(1.75);
cut.Tick(2.0);
Check(Global(cut, "AlarmRaised") == 1 && Global(cut, "AlarmHits") == 1,
    "with the feed back, the meter's edge reports again — the gate reads `CamerasLive` and not a latch");

// ---- the turret cut-off: the flag is the whole contract with the turret's own sheet ----------
string turretText = File.ReadAllText("Source/Game/GameFiles/Turret.events");
Check(turretText.Contains("unless TurretDisabled is 1", StringComparison.Ordinal) &&
      turretText.Contains("spawn Bullet at me offset 30", StringComparison.Ordinal),
    "Turret.events gates its firing block on `unless TurretDisabled is 1` and names no panel");

// The gate's semantics, played headlessly: an unset flag reads 0, so an old scene keeps its turret.
var gateWorld = new FakeWorld();
var gunner = new FakeActor("Turret");
gateWorld.AddActor(gunner);
var gateEngine = FreshEngine(gateWorld);
gateEngine.AddSheet(gunner, parser.Parse("when every 1 seconds\n  unless TurretDisabled is 1\n  add 1 to Shots"));
gateEngine.SessionStarted();
gateEngine.SceneStarted("Security_Test");
gateEngine.Tick(0);
gateEngine.Tick(1.1);
Check(Global(gateEngine, "Shots") == 1,
    "an unset `TurretDisabled` reads as 0, so the gate passes and a scene without Security.events still fires");
gateEngine.Variables.SetGlobal("TurretDisabled", ValueBox.OfNumber(1));
gateEngine.Tick(2.2);
Check(Global(gateEngine, "Shots") == 1,
    "`TurretDisabled` 1 stops the gated block");
gateEngine.Variables.SetGlobal("TurretDisabled", ValueBox.OfNumber(0));
gateEngine.Tick(3.3);
Check(Global(gateEngine, "Shots") == 2,
    "and 0 again lets it fire, so the flag is the whole contract between the two sheets");

var secPanelWorld = new FakeWorld();
var secPanel = SecurityEngine(secPanelWorld, out _);
Click(secPanel, "TurretPanel");
secPanel.Tick(0.5);
Check(Global(secPanel, "TurretDisabled") == 1,
    "the security panel writes the flag the turret gates on");
Click(secPanel, "TurretPanel");
secPanel.Tick(1.0);
Check(Global(secPanel, "TurretDisabled") == 1,
    "and a second press does not put the turret back online, so the cut-off stays cut");
    }
}
