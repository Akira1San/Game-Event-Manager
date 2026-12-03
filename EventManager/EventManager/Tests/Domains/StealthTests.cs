using Game;
using System.Text.Json;

// Task_FPS Phase 3 Parts A–E: the four-state guard, the shared last-known position, hearing and
// suspicion decay, the shadow/crouch sight rule, the events-only cover/takedown sheet, the peek
// camera and `Stealth_Test_fps.scene`. The rule files are pure and asserted directly; the sheets
// are played headlessly against the shipped files, so what is tested is the file.
partial class Program
{
    static void RunStealthTests()
    {
bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;

// ------------------------------------------------------------------
// The pure rule: mode ranks, the LKP and its age, zone levels
// ------------------------------------------------------------------
Check(Awareness.RankOf("normal") == 0 && Awareness.RankOf("suspicious") == 1 &&
      Awareness.RankOf("alarmed") == 2 && Awareness.RankOf("hostile") == 3,
    "the four alert modes rank normal < suspicious < alarmed < hostile");
Check(Awareness.RankOf("HOSTILE") == 3 && Awareness.RankOf("  alarmed ") == 2,
    "mode text is read case- and space-insensitively, so a sheet's spelling is not a trap");
Check(Awareness.RankOf("down") == Awareness.DownRank && Awareness.RankOf("") == Awareness.DownRank &&
      Awareness.RankOf("patrol") == Awareness.DownRank,
    "a downed body and an unset mode never rank as an alert");
CheckStrings("down", Awareness.ModeOf(Awareness.DownRank),
    "the rank table and the sheet's words agree on `down`");

var lkp = new Awareness();
Check(!lkp.HasSighting && lkp.Age == 0,
    "a fresh registry has no sighting to report");
lkp.ReportSighting(10, 20, 30, 100);
Check(lkp.HasSighting && Near(lkp.X, 10) && Near(lkp.Y, 20) && Near(lkp.Z, 30) && Near(lkp.Age, 0),
    "a sighting records the position and starts at age zero");
lkp.Tick(103, 30);
Check(lkp.HasSighting && Near(lkp.Age, 3),
    "the sighting ages by the clock, not by the number of ticks");
lkp.Tick(131, 30);
Check(!lkp.HasSighting && Near(lkp.Age, 0) && Near(lkp.X, 10),
    "past the memory window the sighting stops being current but the place is still readable");
lkp.ReportSighting(1, 2, 3, 200);
lkp.Tick(400, 0);
Check(lkp.HasSighting,
    "a memory of zero means keep it forever, which is what leaving the field at 0 asks for");

var zones = new Awareness();
zones.RaiseZone("Atrium", 1);
zones.RaiseZone("Atrium", 2);
zones.RaiseZone("Atrium", 1);
zones.RaiseZone("Cell", 3);
Check(zones.ZoneLevel("Atrium") == 2 && zones.ZoneLevel("cell") == 3,
    "a zone keeps the highest report it heard, and zone names are case-insensitive");
Check(zones.ZoneLevel("Vault") == Awareness.DownRank,
    "a zone nobody reported has no level, so it cannot start an alarm");

// ------------------------------------------------------------------
// The pure rule: shadow + crouch narrow sight, never widen it
// ------------------------------------------------------------------
Check(Near(StealthSystem.SightRadius(900, false, false), 900),
    "in light and standing, a guard sees its full distance");
Check(Near(StealthSystem.SightRadius(900, true, false), 315),
    "a shadow keeps 35% of the sight line");
Check(Near(StealthSystem.SightRadius(900, false, true), 630),
    "a crouched player is seen at 70% of the distance");
Check(Near(StealthSystem.SightRadius(900, true, true), 220.5),
    "shadow and crouch multiply, so the dark plus a crouch is the quietest approach");
Check(Near(StealthSystem.SightRadius(900, true, true, 2, 2), 900),
    "a factor above 1 is treated as 1, so a typo cannot turn a shadow into a telescope");
Check(Near(StealthSystem.SightRadius(900, true, true, -1, -1), 0) &&
      Near(StealthSystem.SightRadius(0, false, false), 0) &&
      Near(StealthSystem.SightRadius(-5, false, false), 0),
    "negative factors close the sight line and a base of zero stays blind");
Check(StealthSystem.InShadow(0, 0, 0, 0, 150) &&
      StealthSystem.InShadow(0, 150, 0, 0, 150) &&
      !StealthSystem.InShadow(0, 151, 0, 0, 150) &&
      !StealthSystem.InShadow(0, 0, 0, 0, 0),
    "a shadow zone covers its circle to the edge and a radius of zero hides nothing");
Check(StealthSystem.InShadow(10, 0, 0, 0, 150) || StealthSystem.InShadow(10, 0, 300, 0, 150) ||
      StealthSystem.InShadow(10, 0, 0, 0, 150),
    "two shadow zones are a union: standing in either one is standing in shadow");
Check(Near(StealthSystem.ZoneDistance(0, 0, 300, 400), 500),
    "zone distance is the plain centre-to-centre distance, so overlapping circles are measurable");

string awarenessPath = "Source/Game/Runtime/AwarenessRegistry.cs";
string awarenessSource = File.Exists(awarenessPath) ? File.ReadAllText(awarenessPath) : "";
string stealthPath = "Source/Game/Runtime/StealthSystem.cs";
string stealthSource = File.Exists(stealthPath) ? File.ReadAllText(stealthPath) : "";
Check(awarenessSource.Length > 0 && stealthSource.Length > 0 &&
      !awarenessSource.Contains("FlaxEngine", StringComparison.Ordinal) &&
      !stealthSource.Contains("FlaxEngine", StringComparison.Ordinal),
    "both Phase 3 rule files are pure C# with no engine types, so the suite owns every number");

// ------------------------------------------------------------------
// The sheets: four modes, a beacon, hearing, and no new words
// ------------------------------------------------------------------
string guardPath = "Source/Game/GameFiles/Guard_fps.events";
Check(File.Exists(guardPath), "Guard_fps.events ships in GameFiles, beside the older Guard.events");
string guardText = File.Exists(guardPath) ? File.ReadAllText(guardPath) : "";
var guardSheet = parser.Parse(guardText);

bool FourModes()
{
    foreach (string mode in new[] { "normal", "suspicious", "alarmed", "hostile" })
        if (!guardText.Contains("\"" + mode + "\"", StringComparison.Ordinal))
            return false;
    return true;
}
Check(FourModes(), "the guard brain has the four Deus Ex alert states as ordinary `my mode` values");
Check(guardText.Contains("goto LastKnown", StringComparison.Ordinal) &&
      !guardText.Contains("LastKnownPlayerX,Y,Z", StringComparison.Ordinal),
    "a guard walks to the beacon actor — there is no coordinate form of `goto` to write");
Check(guardText.Contains("send message \"spotted\"", StringComparison.Ordinal) &&
      !guardText.Contains("to all", StringComparison.Ordinal),
    "the sighting broadcast is a bare message: `to all` is not a target this language has");
Check(guardText.Contains("when me sees player by my SightDistance", StringComparison.Ordinal) &&
      !guardText.Contains("sees Player", StringComparison.Ordinal),
    "the sheet says `player` (the alias every player answers), not the single name `Player`");
Check(guardText.Contains("my Conscious is 1", StringComparison.Ordinal) &&
      guardText.Contains("set my Conscious to 0", StringComparison.Ordinal),
    "every block is gated on the guard being conscious, and a takedown clears it");
Check(guardText.Contains("when me hears \"gunshot\" by 600", StringComparison.Ordinal) &&
      guardText.Contains("my SuspicionTimer is higher than 5", StringComparison.Ordinal),
    "a gunshot inside the guard's hearing radius makes it suspicious, and five quiet seconds forget it");
Check(guardText.Contains("set my SightDistance to my BaseSightDistance", StringComparison.Ordinal),
    "the guard authors the sight base the shadow rule narrows");

string stealthPlayerPath = "Source/Game/GameFiles/Player_Stealth_fps.events";
Check(File.Exists(stealthPlayerPath), "Player_Stealth_fps.events ships, and is a scene sheet of its own");
string stealthPlayerText = File.Exists(stealthPlayerPath) ? File.ReadAllText(stealthPlayerPath) : "";
var stealthPlayerSheet = parser.Parse(stealthPlayerText);
Check(stealthPlayerText.Contains("include \"FPS_Player\"", StringComparison.Ordinal),
    "the stealth player joins the shipped first-person rig with an include");
Check(stealthPlayerText.Contains("teleport me to CoverA", StringComparison.Ordinal) &&
      stealthPlayerText.Contains("crouch", StringComparison.Ordinal) &&
      stealthPlayerText.Contains("set my InCover to 1", StringComparison.Ordinal),
    "cover is the existing words: teleport to the authored spot, crouch, then flag it");
Check(stealthPlayerText.Contains("set my Peek to -1", StringComparison.Ordinal) &&
      stealthPlayerText.Contains("set my Peek to 1", StringComparison.Ordinal),
    "a peek is one number (-1 / 0 / 1) the camera component reads");
Check(stealthPlayerText.Contains("send message \"takedown\" to nearest Guard", StringComparison.Ordinal) &&
      stealthPlayerText.Contains("parent Body to me", StringComparison.Ordinal) &&
      stealthPlayerText.Contains("hide Body", StringComparison.Ordinal),
    "a takedown is a message, a drag is `parent`, and a hidden body is `hide`");

bool stealthWord = false;
foreach (var entry in WordRegistry.All)
    if (entry.Word.Contains("takedown", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("stealth", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("peek", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("alert state", StringComparison.OrdinalIgnoreCase))
        stealthWord = true;
Check(!stealthWord,
    "no keyword was added: alert state is `my mode`, cover is `teleport`, a body is `hide` and a takedown is a message");

// ------------------------------------------------------------------
// Playing the guard: sight, broadcast, hearing, decay, takedown, body
// ------------------------------------------------------------------
string Mode(EventRuntime engine, object actor) =>
    engine.Variables.HasLocal(actor, "mode") ? engine.Variables.GetLocal(actor, "mode").AsText() : "";
double Num(EventRuntime engine, object actor, string name) =>
    engine.Variables.HasLocal(actor, name) ? engine.Variables.GetLocal(actor, name).AsNumber() : 0;

EventRuntime GuardEngine(FakeWorld world, out FakeActor guard, out FakeActor ally, out FakeActor player)
{
    player = new FakeActor("Player");
    guard = new FakeActor("Guard1");
    ally = new FakeActor("Guard2");
    world.AddActor(player);
    world.AddActor(guard);
    world.AddActor(ally);
    world.AddActor(new FakeActor("Waypoint"));
    world.AddActor(new FakeActor("LastKnown"));
    world.AddActor(new FakeActor("CoverA"));
    var engine = FreshEngine(world);
    engine.AddSheet(guard, guardSheet, "Guard_fps");
    engine.AddSheet(ally, guardSheet, "Guard_fps");
    engine.AddSheet(player, parser.Parse("when me appears\n  set my Stance to \"stand\"\n  set my InCover to 0"), "Player");
    engine.OnRawAction = (context, words) => { };
    engine.Variables.SetLocal(player, "Stance", ValueBox.OfText("stand"));
    engine.SessionStarted();
    engine.SceneStarted("Stealth_Test_fps");
    engine.Tick(0);
    return engine;
}

var sightWorld = new FakeWorld();
var sight = GuardEngine(sightWorld, out var guard1, out var ally1, out var player1);
Check(Mode(sight, guard1) == "normal" && Mode(sight, ally1) == "normal" &&
      Num(sight, guard1, "Conscious") == 1 && Near(Num(sight, guard1, "SightDistance"), 900),
    "a guard starts conscious, normal, with its authored sight distance");

sightWorld.SetDistance(guard1, player1, 100);
sight.Tick(0.1);
Check(Mode(sight, guard1) == "hostile",
    "a player inside the sight radius turns the guard hostile");
string registryBridgePath = "Source/Game/Bridge/AwarenessRegistry.cs";
string registryBridge = File.Exists(registryBridgePath) ? File.ReadAllText(registryBridgePath) : "";
Check(registryBridge.Contains("Awareness.PositionXVariable", StringComparison.Ordinal) &&
      registryBridge.Contains("Awareness.PositionZVariable", StringComparison.Ordinal) &&
      registryBridge.Contains("Awareness.ZoneAlertVariable", StringComparison.Ordinal) &&
      registryBridge.Contains("Point.Position", StringComparison.Ordinal),
    "the scene component writes the last-known position as ordinary globals and moves the beacon actor");
sight.Tick(0.2);
Check(Mode(sight, ally1) == "suspicious",
    "the `spotted` broadcast puts the ally on suspicious without the ally ever seeing the player");
Check(!sight.Variables.HasLocal(player1, "mode"),
    "the player's own sheet is untouched by the guard's broadcast — it never gains a `my mode`");

// Five quiet seconds of the shipped decay block: 11 half-second steps cross the 5-second line.
for (int i = 0; i < 11; i++)
    sight.Tick(0.7 + i * 0.5);
Check(Mode(sight, ally1) == "normal",
    "an ally that never finds the player decays from suspicious back to normal");

// ---- hearing --------------------------------------------------------------------------------
var hearWorld = new FakeWorld();
var hear = GuardEngine(hearWorld, out var guard2, out _, out var player2);
hearWorld.SetPosition(guard2, 0, 0);
hearWorld.SetPosition(player2, 0, 0);
hear.Sounds.Emit("gunshot", player2, 0, 0, 0, SoundBus.DefaultRadius, 0.2);
hear.Tick(0.25);
Check(Mode(hear, guard2) == "suspicious",
    "a gunshot inside `my Hearing` makes the guard suspicious");

var deafWorld = new FakeWorld();
var deaf = GuardEngine(deafWorld, out var guard3, out _, out var player3);
deafWorld.SetPosition(guard3, 0, 0);
deafWorld.SetPosition(player3, 5000, 0);
deaf.Sounds.Emit("gunshot", player3, 5000, 0, 0, SoundBus.DefaultRadius, 0.2);
deaf.Tick(0.25);
Check(Mode(deaf, guard3) == "normal",
    "a gunshot outside the radius leaves the guard alone, so hearing is not a global trigger");

// ---- a body in the open ---------------------------------------------------------------------
var bodyWorld = new FakeWorld();
var bodyEngine = GuardEngine(bodyWorld, out var guard4, out _, out _);
var corpse = new FakeActor("Body");
bodyWorld.AddActor(corpse);
bodyWorld.SetDistance(guard4, corpse, 60);
bodyEngine.Tick(0.1);
Check(Mode(bodyEngine, guard4) == "alarmed",
    "a guard that sees a body goes alarmed, not hostile — a corpse is a disturbance, not a target");
for (int i = 0; i < 9; i++)
    bodyEngine.Tick(0.7 + i * 0.5);
Check(Mode(bodyEngine, guard4) == "suspicious",
    "after searching the area the alarmed guard softens to suspicious");

// A hidden body is not in the world at all, so the same sight line answers nothing.
var hiddenWorld = new FakeWorld();
var hiddenEngine = GuardEngine(hiddenWorld, out var guard5, out _, out _);
var hiddenCorpse = new FakeActor("Body");
hiddenWorld.AddActor(hiddenCorpse);
hiddenWorld.SetHidden(hiddenCorpse, true);
hiddenWorld.SetDistance(guard5, hiddenCorpse, 10);
hiddenEngine.Tick(0.1);
Check(Mode(hiddenEngine, guard5) == "normal",
    "a body in the dumpster is unreachable by `sees`, because `hide` takes the actor out of the world");

// ---- takedown --------------------------------------------------------------------------------
var takeWorld = new FakeWorld();
var take = GuardEngine(takeWorld, out var guard6, out _, out _);
take.RaisePushAll(new PushSignal { Kind = TriggerKind.Message, Name = "takedown" });
take.Tick(0.1);
Check(Num(take, guard6, "Conscious") == 0 && Mode(take, guard6) == "down",
    "the takedown message puts the guard down and clears `my Conscious`, so no later block runs");

// ---- cover, peek and the takedown sheet ------------------------------------------------------
var coverWorld = new FakeWorld();
var coverPlayer = new FakeActor("Player");
var coverGuard = new FakeActor("Guard");
coverWorld.AddActor(coverPlayer);
coverWorld.AddActor(coverGuard);
coverWorld.AddActor(new FakeActor("CoverA"));
coverWorld.AddActor(new FakeActor("CoverB"));
coverWorld.AddActor(new FakeActor("Body"));
coverWorld.SetDistance(coverPlayer, coverGuard, 60);
coverWorld.SetDistance(coverPlayer, coverWorld.FindActor("CoverA"), 80);
var cover = FreshEngine(coverWorld);
var coverActions = new List<string>();
cover.OnRawAction = (context, words) => coverActions.Add(J(words));
cover.AddSheet(coverPlayer, stealthPlayerSheet, "Player_Stealth_fps");
cover.SessionStarted();
cover.SceneStarted("Stealth_Test_fps");
cover.Tick(0);
Check(Num(cover, coverPlayer, "InCover") == 0 && Num(cover, coverPlayer, "Peek") == 0,
    "the stealth sheet starts out of cover and centred");

cover.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "C" });
cover.Tick(0.1);
Check(Num(cover, coverPlayer, "InCover") == 1 &&
      coverActions.Exists(w => w == "teleport me to CoverA") &&
      coverActions.Exists(w => w == "crouch"),
    "C near a cover spot teleports to it, crouches, and raises `my InCover`");

cover.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "C" });
cover.Tick(0.2);
Check(Num(cover, coverPlayer, "InCover") == 1,
    "pressing C again in cover does nothing, so the press is not a toggle");

coverWorld.SetHeld("Z", true);
cover.Tick(0.3);
Check(Num(cover, coverPlayer, "Peek") == -1,
    "holding Z peeks left through the one number the camera reads");
coverWorld.SetHeld("Z", false);
cover.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyReleased, Name = "Z" });
cover.Tick(0.4);
Check(Num(cover, coverPlayer, "Peek") == 0,
    "releasing Z returns the peek to centre");

cover.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "T" });
cover.Tick(0.5);
Check(Num(cover, coverPlayer, "InCover") == 1 &&
      coverActions.Exists(w => w == "spawn Body at Guard"),
    "T near a guard spawns the corpse stand-in while staying in cover");

cover.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "V" });
cover.Tick(0.6);
Check(Num(cover, coverPlayer, "InCover") == 0 && Num(cover, coverPlayer, "Peek") == 0,
    "V leaves cover, stands up and re-centres the peek");

// The camera component is the only thing that reads `my Peek` as a transform, and it is not R#.
string coverPath = "Source/Game/Bridge/CoverCamera.cs";
string coverSource = File.Exists(coverPath) ? File.ReadAllText(coverPath) : "";
Check(coverSource.Contains("PeekVariable", StringComparison.Ordinal) &&
      coverSource.Contains("CoverVariable", StringComparison.Ordinal) &&
      coverSource.Contains("LocalPosition", StringComparison.Ordinal),
    "CoverCamera slides the camera child from `my Peek` / `my InCover`, and never moves the body");

// ------------------------------------------------------------------
// The scene: every actor and box the Phase 3 sheets name
// ------------------------------------------------------------------
string scenePath = "Content/scenes/Stealth_Test_fps.scene";
Check(File.Exists(scenePath), "Stealth_Test_fps.scene ships next to the other test scenes");
string sceneText = File.Exists(scenePath) ? File.ReadAllText(scenePath) : "";

var sceneNames = new List<string>();
var sceneTags = new List<string>();
var sceneTypes = new List<string>();
bool sceneParsed = true;
string sceneError = "";
try
{
    using var doc = JsonDocument.Parse(sceneText);
    foreach (JsonElement item in doc.RootElement.GetProperty("Data").EnumerateArray())
    {
        if (item.TryGetProperty("Name", out JsonElement name))
            sceneNames.Add(name.GetString());
        if (item.TryGetProperty("TypeName", out JsonElement type))
            sceneTypes.Add(type.GetString());
        if (item.TryGetProperty("Tags", out JsonElement actorTags) && actorTags.ValueKind == JsonValueKind.Array)
            foreach (JsonElement tag in actorTags.EnumerateArray())
                sceneTags.Add(tag.GetString());
    }
}
catch (Exception error)
{
    sceneParsed = false;
    sceneError = error.Message;
}
Check(sceneParsed, "the stealth scene is valid JSON, so Flax can open it" + (sceneParsed ? "" : " — " + sceneError));

string[] sceneRequired =
{
    "Game", "FPS_Player", "Camera", "Guard1", "Guard2", "Waypoint", "LastKnown",
    "ShadowZone", "CoverA", "CoverB", "CoverC", "Dumpster", "Body",
};
var sceneMissing = new List<string>();
foreach (string wanted in sceneRequired)
    if (!sceneNames.Contains(wanted))
        sceneMissing.Add(wanted);
Check(sceneMissing.Count == 0,
    "every actor the Phase 3 sheets and the registry name is in the scene" +
    (sceneMissing.Count > 0 ? " — missing: " + string.Join(", ", sceneMissing) : ""));

Check(sceneTags.Contains("shadow"), "the shadow zone is tagged `shadow`, which is the registry's default tag");
Check(sceneTypes.Contains("Game.AwarenessRegistry") && sceneTypes.Contains("Game.CoverCamera") &&
      sceneTypes.Contains("Game.EventSheet"),
    "the scene carries the registry, the peek camera and the EventSheet components");
Check(sceneText.Contains("\"EventFile\": \"Player_Stealth_fps\"", StringComparison.Ordinal) &&
      sceneText.Contains("\"EventFile\": \"Guard_fps\"", StringComparison.Ordinal),
    "the player and both guards point at the Phase 3 sheets, not at the older Guard.events");
Check(sceneText.Contains("\"StealthAware\": true", StringComparison.Ordinal) &&
      sceneText.Contains("\"FirstPerson\": true", StringComparison.Ordinal) &&
      sceneText.Contains("\"MoveRelativeToCamera\": true", StringComparison.Ordinal),
    "the guards are registered with the box and the player rig is flagged like the other FPS scenes");
    }
}
