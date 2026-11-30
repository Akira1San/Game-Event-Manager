using Game;
using System.Text;
using System.Text.Json;

// Moving platforms, cast feedback and the cooldown label.
partial class Program
{
    static void RunAbilityFeedbackTests()
    {
// ------------------------------------------------------------------
// Task 15 Part H: moveplatform (moving platforms)
// ------------------------------------------------------------------

var mp = parser.Parse("when me appears\n  moveplatform Plat1 x 200 in 2\n");
var mpSpec = ActionWords.Parse(mp.Events[0].Body[0].Words, _ => { });
Check(mpSpec.Verb == ActionVerb.MovePlatform && mpSpec.Thing == "Plat1" && mpSpec.Dir == "x",
      "`moveplatform Plat1 x 200 in 2` parses to MovePlatform with thing \"Plat1\" and axis x");
Check(mpSpec.HasNumber && mpSpec.Number == 200 && mpSpec.Duration == 2 &&
      mpSpec.Easing == TweenEasing.Linear,
      "`moveplatform Plat1 x 200 in 2` carries distance 200, duration 2, linear easing");

var mpEase = parser.Parse("when me appears\n  moveplatform Plat2 y -100 in 1.5 easing ease in out\n");
var mpEaseSpec = ActionWords.Parse(mpEase.Events[0].Body[0].Words, _ => { });
Check(mpEaseSpec.Verb == ActionVerb.MovePlatform && mpEaseSpec.Thing == "Plat2" && mpEaseSpec.Dir == "y",
      "`moveplatform Plat2 y -100 in 1.5 easing ease in out` parses to MovePlatform with axis y");
Check(mpEaseSpec.HasNumber && mpEaseSpec.Number == -100 && mpEaseSpec.Duration == 1.5 &&
      mpEaseSpec.Easing == TweenEasing.EaseInOut,
      "`moveplatform ... easing ease in out` carries distance -100, duration 1.5, EaseInOut");

var mpBadAxis = parser.Parse("when me appears\n  moveplatform Plat1 w 200 in 2\n");
var mpBadAxisSpec = ActionWords.Parse(mpBadAxis.Events[0].Body[0].Words, _ => { });
Check(mpBadAxisSpec.Verb == ActionVerb.Unknown, "a bad axis (w) makes moveplatform unknown");

var mpNoIn = parser.Parse("when me appears\n  moveplatform Plat1 x 200\n");
var mpNoInSpec = ActionWords.Parse(mpNoIn.Events[0].Body[0].Words, _ => { });
Check(mpNoInSpec.Verb == ActionVerb.Unknown, "moveplatform without `in <time>` is unknown");

var mpBadTime = parser.Parse("when me appears\n  moveplatform Plat1 x 200 in slow\n");
var mpBadTimeSpec = ActionWords.Parse(mpBadTime.Events[0].Body[0].Words, _ => { });
Check(mpBadTimeSpec.Verb == ActionVerb.Unknown, "moveplatform with a non-number time is unknown");

var mpBare = parser.Parse("when me appears\n  moveplatform\n");
var mpBareSpec = ActionWords.Parse(mpBare.Events[0].Body[0].Words, _ => { });
Check(mpBareSpec.Verb == ActionVerb.Unknown, "moveplatform with no subject is unknown");

// Runtime: OngoingPlatform ping-pong stepping (pure math, no Flax needed).
var plat = new PhysicsMovement.OngoingPlatform
{
    Axis = "x",
    Distance = 100,
    Duration = 2,
    Easing = TweenEasing.Linear,
    StartX = 10, StartY = 0, StartZ = 0,
};
Check(Math.Abs(plat.Progress - 0) < 0.0001, "a fresh platform starts at progress 0");
Check(Math.Abs(plat.AxisOffset - 0) < 0.0001, "a fresh platform has axis offset 0");

plat.Advance(1); // half the duration
Check(Math.Abs(plat.Progress - 0.5) < 0.0001, "linear progress is 0.5 at half duration");
Check(Math.Abs(plat.AxisOffset - 50) < 0.0001, "linear axis offset is half the distance at half duration");

bool done = plat.Advance(1); // completes the forward leg
Check(done && plat.Direction == -1, "the forward leg completes and direction flips to return");
Check(Math.Abs(plat.Elapsed - 0) < 0.0001, "elapsed resets to 0 when a leg completes");
Check(Math.Abs(plat.AxisOffset - 100) < 0.0001, "at the forward endpoint the offset equals the full distance");

plat.Advance(1); // half the return leg
Check(Math.Abs(plat.Progress - 0.5) < 0.0001, "return progress is 0.5 at half the return duration");
Check(Math.Abs(plat.AxisOffset - 50) < 0.0001, "return axis offset is half the distance");

done = plat.Advance(1); // completes the return leg
Check(done && plat.Direction == 1, "the return leg completes and direction flips back to forward");
Check(Math.Abs(plat.AxisOffset - 0) < 0.0001, "at the return endpoint the offset is back to 0 (no drift across legs)");

// Easing: EaseIn at half duration = 0.25
var easePlat = new PhysicsMovement.OngoingPlatform
{
    Axis = "z",
    Distance = 100,
    Duration = 2,
    Easing = TweenEasing.EaseIn,
    StartX = 0, StartY = 0, StartZ = 0,
};
easePlat.Advance(1);
Check(Math.Abs(easePlat.Progress - 0.25) < 0.0001, "EaseIn gives progress 0.25 at half duration (t*t)");

// Zero duration snaps immediately
var instantPlat = new PhysicsMovement.OngoingPlatform
{
    Axis = "x",
    Distance = 50,
    Duration = 0,
    StartX = 5, StartY = 0, StartZ = 0,
};
Check(instantPlat.Progress == 1, "a zero-duration platform snaps to progress 1");
Check(Math.Abs(instantPlat.AxisOffset - 50) < 0.0001, "a zero-duration platform applies the full distance");

// ---- Task 16 Part D: typed enemy definitions ----
var typeParser = new EventParser();
var zombieProg = typeParser.Parse(@"when me appears
  enemy type ""Zombie""
  my type is Zombie
  my health is lower than 60
  set Typed to 1
");
Check(zombieProg.Events.Count == 1 && zombieProg.Events[0].Body.Count == 4,
    "`enemy type \"Zombie\"` parses as a body line");
Check(zombieProg.Events[0].Body[0].Statement is RawActionNode typeAction &&
      typeAction.Words[0].Text == "enemy" && typeAction.Words[2].Text == "Zombie",
    "the `enemy type` line keeps the type name");

var typeRuntime = new EventRuntime();
var zombieActor = new object();
typeRuntime.AddSheet(zombieActor, zombieProg);
typeRuntime.Tick(0);
Check(typeRuntime.Variables.GetLocal(zombieActor, "Speed").AsNumber() == 2,
    "Zombie sets my Speed to 2");
Check(typeRuntime.Variables.GetLocal(zombieActor, "SightDistance").AsNumber() == 10,
    "Zombie sets my SightDistance to 10");
Check(typeRuntime.Variables.GetLocal(zombieActor, "Health").AsNumber() == 50,
    "Zombie sets my Health to 50");
CheckStrings("Claws", typeRuntime.Variables.GetLocal(zombieActor, "Weapon").AsText(),
    "Zombie sets my Weapon to \"Claws\"");
Check(typeRuntime.Variables.GetLocal(zombieActor, "Hostile").AsBoolean(),
    "Zombie sets my Hostile to true");
Check(!typeRuntime.Variables.GetLocal(zombieActor, "ExplosionDeath").AsBoolean(),
    "Zombie death is not an explosion");
CheckStrings("Zombie", typeRuntime.Variables.GetLocal(zombieActor, "Type").AsText(),
    "enemy type records my Type");
Check(typeRuntime.Variables.GetGlobal("Typed").AsNumber() == 1,
    "`my type is Zombie` and `my health is lower than 60` read the applied stats");

var turretProg = typeParser.Parse("when me appears\n  enemy type \"Turret\"\n");
var turretRuntime = new EventRuntime();
var turretActor = new object();
turretRuntime.AddSheet(turretActor, turretProg);
turretRuntime.Tick(0);
Check(turretRuntime.Variables.GetLocal(turretActor, "Speed").AsNumber() == 0,
    "Turret sets my Speed to 0 (it never moves)");
Check(turretRuntime.Variables.GetLocal(turretActor, "SightDistance").AsNumber() == 15,
    "Turret sets my SightDistance to 15");
Check(turretRuntime.Variables.GetLocal(turretActor, "Health").AsNumber() == 100,
    "Turret sets my Health to 100");
CheckStrings("Cannon", turretRuntime.Variables.GetLocal(turretActor, "Weapon").AsText(),
    "Turret sets my Weapon to \"Cannon\" (it still shoots)");
Check(turretRuntime.Variables.GetLocal(turretActor, "ExplosionDeath").AsBoolean(),
    "Turret dies in an explosion");

var overrideRuntime = new EventRuntime();
overrideRuntime.Variables.SetGlobal("ZombieHealth", ValueBox.OfNumber(80));
var overrideActor = new object();
overrideRuntime.AddSheet(overrideActor, zombieProg);
overrideRuntime.Tick(0);
Check(overrideRuntime.Variables.GetLocal(overrideActor, "Health").AsNumber() == 80,
    "a ZombieHealth variable overrides the built-in health");

var unknownRuntime = new EventRuntime();
string unknownWarning = "";
unknownRuntime.OnRuntimeWarning = message => unknownWarning = message;
var unknownActor = new object();
unknownRuntime.AddSheet(unknownActor, typeParser.Parse("when me appears\n  enemy type \"Ghost\"\n"));
unknownRuntime.Tick(0);
Check(unknownWarning.Contains("Ghost"), "an unknown enemy type warns instead of inventing stats");
Check(!unknownRuntime.Variables.HasLocal(unknownActor, "Type"),
    "an unknown enemy type writes nothing");

// A data file (EnemyTypes.events) is read before any sheet runs, so a type is complete on
// its first `me appears` — the engine bridge calls EnemyTypes.LoadData on load/reload.
EnemyTypes.LoadData(typeParser.Parse("when game starts\n  set ZombieSpeed to 120\n  set ZombieSightDistance to 250\n"));
var dataRuntime = new EventRuntime();
var dataActor = new object();
dataRuntime.AddSheet(dataActor, zombieProg);
dataRuntime.Tick(0);
Check(dataRuntime.Variables.GetLocal(dataActor, "Speed").AsNumber() == 120,
    "EnemyTypes.events tunes Zombie Speed before the sheet runs");
Check(dataRuntime.Variables.GetLocal(dataActor, "SightDistance").AsNumber() == 250,
    "EnemyTypes.events tunes Zombie SightDistance before the sheet runs");
Check(dataRuntime.Variables.GetLocal(dataActor, "Health").AsNumber() == 50,
    "a stat left out of the data file keeps its built-in value");
EnemyTypes.LoadData(null);

var sightProg = typeParser.Parse("when me sees Player by my SightDistance\n  set Spotted to 1\n");
var sightDescriptor = TriggerClassifier.Classify(sightProg.Events[0]);
Check(sightDescriptor.Kind == TriggerKind.Sees && sightDescriptor.DistanceVariable == "SightDistance",
    "`when me sees Player by my SightDistance` reads a per-enemy range");

// ---- Task 16 Part A: random-angle wander & still mode ----
var wanderParser = new EventParser();
var wanderDefaultSpec = ActionWords.Parse(RawWords(wanderParser, "when me appears\n  wander\n"), message => { });
Check(wanderDefaultSpec.Verb == ActionVerb.Wander && wanderDefaultSpec.HasNumber &&
      wanderDefaultSpec.Number == 5 && wanderDefaultSpec.Duration == 0,
    "bare `wander` walks at the default speed 5 with a random leg length");
var wanderSpec = ActionWords.Parse(RawWords(wanderParser, "when me appears\n  wander speed 7 duration 0.5\n"), message => { });
Check(wanderSpec.Verb == ActionVerb.Wander && wanderSpec.HasNumber && wanderSpec.Number == 7 &&
      Math.Abs(wanderSpec.Duration - 0.5) < 0.0001,
    "`wander speed 7 duration 0.5` parses both qualifiers");
var wanderBadDuration = ActionWords.Parse(RawWords(wanderParser, "when me appears\n  wander duration soon\n"), message => { });
Check(wanderBadDuration.Verb == ActionVerb.Unknown,
    "a non-number `wander duration` is a friendly error");
var stillSpec = ActionWords.Parse(RawWords(wanderParser, "when me appears\n  still\n"), message => { });
Check(stillSpec.Verb == ActionVerb.Still, "`still` parses as its own action");

// ---- editor-play `debug` overlay: sight ring + sight ray + guard-post leash ring ----
var sightDebugSpec = ActionWords.Parse(
    RawWords(wanderParser, "when me appears\n  debug sight 260 post GuardPost_Orc by 220\n"), message => { });
Check(sightDebugSpec.Verb == ActionVerb.DebugSight && sightDebugSpec.HasSightRadius &&
      sightDebugSpec.Number == 260 && sightDebugSpec.HasPostRadius && sightDebugSpec.PostRadius == 220 &&
      sightDebugSpec.Thing == "GuardPost_Orc",
    "`debug sight 260 post GuardPost_Orc by 220` parses both rings");
var barePostDebug = ActionWords.Parse(
    RawWords(wanderParser, "when me appears\n  debug post GuardPost_Orc by 220\n"), message => { });
Check(barePostDebug.Verb == ActionVerb.DebugSight && !barePostDebug.HasSightRadius &&
      barePostDebug.HasPostRadius && barePostDebug.PostRadius == 220,
    "`debug post ... by ...` draws the leash ring without a sight ring");
var debugOffSpec = ActionWords.Parse(RawWords(wanderParser, "when me appears\n  debug off\n"), message => { });
Check(debugOffSpec.Verb == ActionVerb.DebugOff, "`debug off` clears this actor's overlay");
string debugRadiusWarning = "";
var debugBadRadius = ActionWords.Parse(
    RawWords(wanderParser, "when me appears\n  debug sight soon\n"), message => debugRadiusWarning = message);
Check(debugBadRadius.Verb == ActionVerb.Unknown && debugRadiusWarning.Contains("radius"),
    "`debug sight` without a number explains the centimetres");
Check(Array.Exists(WordRegistry.All, entry => entry.Word == "debug"),
    "the word registry lists `debug` (docs, autocomplete and typo suggestions)");

// The store the bridge draws from: per actor, and an empty overlay is not an entry.
var sightDebug = new SightDebug();
var debuggedEnemy = new FakeActor("Orc");
var debuggedPost = new FakeActor("GuardPost_Orc");
sightDebug.Set(debuggedEnemy, 260, debuggedPost, 220);
Check(sightDebug.TryGet(debuggedEnemy, out SightDebug.Overlay debugOverlay) &&
      debugOverlay.ShowsSight && debugOverlay.ShowsPost && debugOverlay.SightRadius == 260 &&
      debugOverlay.PostRadius == 220 && ReferenceEquals(debugOverlay.Post, debuggedPost),
    "an overlay remembers the sight radius and the post its leash ring is centred on");
Check(sightDebug.ActiveActors().Count == 1, "only actors with an overlay are drawn");
var ringOnlyOverlay = new SightDebug.Overlay { SightRadius = 260 };
Check(ringOnlyOverlay.ShowsRayTo(0) && ringOnlyOverlay.ShowsRayTo(260) &&
      !ringOnlyOverlay.ShowsRayTo(261) && !new SightDebug.Overlay().ShowsRayTo(0),
    "the sight ray is drawn only while the player is inside the sight ring (edge included)");
sightDebug.Clear(debuggedEnemy);
Check(!sightDebug.IsShowing(debuggedEnemy), "`debug off` drops the overlay");
sightDebug.Set(debuggedEnemy, 0, null, 0);
Check(sightDebug.ActiveActors().Count == 0, "an overlay with no radius on either part stores nothing");

Rng.Seed(12345);
var wanderer = new Wanderer();
var wanderActor = new object();
wanderer.Start(wanderActor, 5, 0);
Check(wanderer.IsWandering(wanderActor), "`wander` puts the actor in wandering mode");
wanderer.TryGetLeg(wanderActor, out WanderLeg firstLeg);
Check(firstLeg.SecondsRemaining >= Wanderer.MinLegSeconds && firstLeg.SecondsRemaining <= Wanderer.MaxLegSeconds,
    "a random wander leg lasts between a third of a second and a second");
Check(firstLeg.AngleDegrees >= 0 && firstLeg.AngleDegrees < 360 && firstLeg.AngleDegrees == Math.Floor(firstLeg.AngleDegrees),
    "a wander heading is a whole angle from 0 to 359");
double secondsBefore = firstLeg.SecondsRemaining;
wanderer.Advance(wanderActor, 0.016);
Check(wanderer.TryGetLeg(wanderActor, out WanderLeg afterOneTick) &&
      Math.Abs(afterOneTick.SecondsRemaining - (secondsBefore - 0.016)) < 1e-9,
    "a leg is measured in seconds, so one tick spends only the time that passed");

var shortWanderer = new Wanderer();
var shortActor = new object();
shortWanderer.Start(shortActor, 3, 0.05);
shortWanderer.TryGetLeg(shortActor, out WanderLeg shortLeg);
Check(Math.Abs(shortLeg.SecondsRemaining - 0.05) < 1e-9,
    "`duration 0.05` is a 0.05 s leg, whatever the frame rate");
bool turned = false;
for (int tick = 0; tick < 4; tick++)
    turned = shortWanderer.Advance(shortActor, 0.016) || turned;
Check(turned, "a leg that runs out starts a new one (a fresh random angle)");
shortWanderer.TryGetLeg(shortActor, out WanderLeg newLeg);
Check(newLeg.SecondsRemaining >= Wanderer.MinLegSeconds && newLeg.SecondsRemaining <= Wanderer.MaxLegSeconds,
    "the replacement leg is again a random short stretch");

shortWanderer.SetStill(shortActor);
Check(shortWanderer.IsStill(shortActor) && !shortWanderer.IsWandering(shortActor),
    "`still` stops wandering and marks the actor still");
shortWanderer.Clear(shortActor);
Check(!shortWanderer.IsStill(shortActor), "a real move clears still mode");

var wanderRuntime = new EventRuntime();
var wanderContextActor = new object();
var wanderContext = new EventContext
{
    Variables = wanderRuntime.Variables,
    World = wanderRuntime.World,
    Me = wanderContextActor,
    Runtime = wanderRuntime,
};
var wanderingProg = new EventParser().Parse("when me appears\n  me is wandering\n");
var wanderingNode = Conditions.Parse(wanderingProg.Events[0].Body[0].Words);
Check(wanderingNode.Kind == ConditionKind.Wandering && !Conditions.Evaluate(wanderingNode, wanderContext),
    "`me is wandering` is false before wandering starts");
wanderRuntime.Wander.Start(wanderContextActor, 5, 0);
Check(Conditions.Evaluate(wanderingNode, wanderContext),
    "`me is wandering` is true while a wander leg is active");

var stillProg = new EventParser().Parse("when me appears\n  me is still\n");
var stillNode = Conditions.Parse(stillProg.Events[0].Body[0].Words);
Check(stillNode.Kind == ConditionKind.Still && !Conditions.Evaluate(stillNode, wanderContext),
    "`me is still` is false for a wandering actor");
wanderRuntime.Wander.SetStill(wanderContextActor);
Check(Conditions.Evaluate(stillNode, wanderContext),
    "`me is still` is true after `still`");

// ---- Task 16 Part B: hearing / sound reaction ----
var hearParser = new EventParser();
var hearDescriptor = TriggerClassifier.Classify(hearParser.Parse("when me hears \"gunshot\" by 12\n  set my mode to \"chase\"\n").Events[0]);
Check(hearDescriptor.Kind == TriggerKind.Hears && hearDescriptor.RequireName == "gunshot" &&
      hearDescriptor.Distance == 12,
    "`when me hears \"gunshot\" by 12` classifies to Hears with the sound name and range");
var hearStatDescriptor = TriggerClassifier.Classify(hearParser.Parse("when me hears \"gunshot\" by my SightDistance\n  set my mode to \"chase\"\n").Events[0]);
Check(hearStatDescriptor.Kind == TriggerKind.Hears && hearStatDescriptor.Distance == -1 &&
      hearStatDescriptor.DistanceVariable == "SightDistance",
    "`by my SightDistance` reads the listener's own variable as its hearing range");
var hearCondition = Conditions.Parse(hearParser.Parse("when me appears\n  me hears \"gunshot\" by 12\n").Events[0].Body[0].Words);
Check(hearCondition.Kind == ConditionKind.Hears && hearCondition.Thing == "gunshot" &&
      hearCondition.Distance == 12,
    "`me hears \"gunshot\" by 12` parses as a polled hearing condition");

// The bus: a sound carries as far as its radius (or the listener's `by`), and walls stop it.
var busWorld = new FakeWorld();
var busListener = new FakeActor("Guard");
var busGunman = new FakeActor("Player");
busWorld.AddActor(busListener);
busWorld.AddActor(busGunman);
busWorld.SetPosition(busListener, 0, 0);
var bus = new SoundBus();
bus.Emit("gunshot", busGunman, 10, 0, 0, SoundBus.DefaultRadius, 0);
Check(bus.IsAudible("gunshot", busListener, busWorld, 12),
    "a gunshot 10 units away is heard with `by 12`");
Check(!bus.IsAudible("gunshot", busListener, busWorld, 5),
    "`by 5` keeps that same gunshot out of range");
Check(!bus.IsAudible("footsteps", busListener, busWorld, 12),
    "a differently named sound is not what `hears \"gunshot\"` answers");
Check(!bus.IsAudible("gunshot", busGunman, busWorld, 12),
    "the shooter does not hear its own gunshot");
busWorld.SetPointBlocked(busListener, 10, 0, true);
Check(!bus.IsAudible("gunshot", busListener, busWorld, 12),
    "a wall between the listener and the shot blocks the sound");
busWorld.SetPointBlocked(busListener, 10, 0, false);
bus.Expire(SoundBus.Memory + 0.1);
Check(!bus.IsAudible("gunshot", busListener, busWorld, 12),
    "a sound stops being audible once it has expired");

// Inside the runtime: one gunshot fires the trigger once, behind a wall it never fires.
var hearWorld = new FakeWorld();
var hearEnemy = new FakeActor("Shooter");
var hearShooter = new FakeActor("Player");
hearWorld.AddActor(hearEnemy);
hearWorld.AddActor(hearShooter);
hearWorld.SetPosition(hearEnemy, 0, 0);
var hearEngine = FreshEngine(hearWorld);
hearEngine.AddSheet(hearEnemy, hearParser.Parse("when me hears \"gunshot\" by 12\n  add 1 to my Alerts\n"));
hearEngine.Tick(0);
Check(hearEngine.Variables.GetLocal(hearEnemy, "Alerts").AsNumber() == 0,
    "silence raises no hearing trigger");
hearEngine.Sounds.Emit("gunshot", hearShooter, 10, 0, 0, SoundBus.DefaultRadius, 1);
hearEngine.Tick(1);
Check(hearEngine.Variables.GetLocal(hearEnemy, "Alerts").AsNumber() == 1,
    "a gunshot within range and in line of sight fires `when me hears`");
hearEngine.Tick(1.1);
Check(hearEngine.Variables.GetLocal(hearEnemy, "Alerts").AsNumber() == 1,
    "the same gunshot does not fire again while it is still on the bus");
hearEngine.Sounds.Emit("gunshot", hearShooter, 10, 0, 0, SoundBus.DefaultRadius, 2);
hearEngine.Tick(2);
Check(hearEngine.Variables.GetLocal(hearEnemy, "Alerts").AsNumber() == 2,
    "a second gunshot fires again (a sound is an event, not a state)");
hearWorld.SetPointBlocked(hearEnemy, 10, 0, true);
hearEngine.Sounds.Emit("gunshot", hearShooter, 10, 0, 0, SoundBus.DefaultRadius, 3);
hearEngine.Tick(3);
Check(hearEngine.Variables.GetLocal(hearEnemy, "Alerts").AsNumber() == 2,
    "a gunshot behind a wall raises no hearing trigger");

// The condition reads the same bus, so it stays true while the sound is recent.
hearWorld.SetPointBlocked(hearEnemy, 10, 0, false);
hearEngine.Sounds.Clear();
var hearContext = new EventContext
{
    Variables = hearEngine.Variables,
    World = hearWorld,
    Me = hearEnemy,
    Runtime = hearEngine,
};
Check(!Conditions.Evaluate(hearCondition, hearContext), "`me hears` is false in silence");
hearEngine.Sounds.Emit("gunshot", hearShooter, 4, 0, 0, SoundBus.DefaultRadius, 4);
Check(Conditions.Evaluate(hearCondition, hearContext),
    "`me hears` is true while the gunshot is still recent");

// ---- Task 16 Part C: weapon & ammo data system ----
var weaponParser = new EventParser();
var parsedSetWeapon = weaponParser.Parse("when me appears\n  set weapon to \"Pistol\"\n");
Check(parsedSetWeapon.Events[0].Body[0].Statement is SetWeaponNode,
    "`set weapon to \"Pistol\"` parses as a weapon assignment");
var parsedWeaponShort = weaponParser.Parse("when me appears\n  weapon \"Shotgun\"\n");
Check(parsedWeaponShort.Events[0].Body[0].Statement is SetWeaponNode,
    "`weapon \"Shotgun\"` is the short form of the same action");
var parsedWeaponConditionLine = weaponParser.Parse("when me appears\n  weapon is Pistol\n");
Check(parsedWeaponConditionLine.Events[0].Body[0].IsCondition,
    "`weapon is Pistol` stays a condition line, not an action");
var parsedSetAmmo = weaponParser.Parse("when me appears\n  set ammo Pistol to 7\n");
Check(parsedSetAmmo.Events[0].Body[0].Statement is SetAmmoNode parsedSetAmmoNode &&
      parsedSetAmmoNode.Weapon == "Pistol",
    "`set ammo Pistol to 7` targets that weapon's count");
var parsedAddAmmo = weaponParser.Parse("when me appears\n  add -1 to ammo Pistol\n");
Check(parsedAddAmmo.Events[0].Body[0].Statement is AddAmmoNode parsedAddAmmoNode &&
      parsedAddAmmoNode.Weapon == "Pistol",
    "`add -1 to ammo Pistol` is the shot cost");
var parsedAddCurrentAmmo = weaponParser.Parse("when me appears\n  add -1 to ammo my Weapon\n");
Check(parsedAddCurrentAmmo.Events[0].Body[0].Statement is AddAmmoNode parsedCurrentAmmoNode &&
      parsedCurrentAmmoNode.WeaponVariable == "Weapon",
    "`add -1 to ammo my Weapon` spends the held weapon's ammo");
var parsedReload = weaponParser.Parse("when me appears\n  reload\n");
Check(parsedReload.Events[0].Body[0].Statement is ReloadNode, "`reload` parses as its own action");
var reloadDescriptor = TriggerClassifier.Classify(
    weaponParser.Parse("when reload completes\n  print \"done\"\n").Events[0]);
Check(reloadDescriptor.Kind == TriggerKind.ReloadComplete,
    "`when reload completes` classifies to ReloadComplete");

var weaponCondition = Conditions.Parse(
    weaponParser.Parse("when me appears\n  weapon is Pistol\n").Events[0].Body[0].Words);
Check(weaponCondition.Kind == ConditionKind.WeaponIs && weaponCondition.Name == "Pistol",
    "`weapon is Pistol` parses as a weapon condition");
var ammoConditionNode = Conditions.Parse(
    weaponParser.Parse("when me appears\n  ammo Pistol is 3\n").Events[0].Body[0].Words);
Check(ammoConditionNode.Kind == ConditionKind.AmmoIs && ammoConditionNode.Thing == "Pistol" &&
      ammoConditionNode.Right != null,
    "`ammo Pistol is 3` parses as an ammo condition");
var heldAmmoConditionNode = Conditions.Parse(
    weaponParser.Parse("when me appears\n  unless ammo my Weapon is 0\n").Events[0].Body[0].Words);
Check(heldAmmoConditionNode.Kind == ConditionKind.AmmoIs && heldAmmoConditionNode.Key == "Weapon",
    "`ammo my Weapon is 0` reads the held weapon's count");
var reloadingNode = Conditions.Parse(
    weaponParser.Parse("when me appears\n  reloading\n").Events[0].Body[0].Words);
Check(reloadingNode.Kind == ConditionKind.Reloading, "`reloading` parses as a condition");

// The sheet side: `set weapon` writes my Weapon, the shot spends one round, the data supplies
// the starting count, and `spawn Bullet` reads the held weapon's bullet type.
var gunWorld = new FakeWorld();
var gunEngine = FreshEngine(gunWorld);
var gunner = new FakeActor("Player");
gunEngine.AddSheet(gunner, weaponParser.Parse(@"when me appears
  set weapon to ""Pistol""
when Space is pressed
  unless reloading
  unless ammo my Weapon is 0
  add -1 to ammo my Weapon
"));
gunEngine.Tick(0);
CheckStrings("Pistol", gunEngine.Variables.GetLocal(gunner, "Weapon").AsText(),
    "`set weapon to \"Pistol\"` records my Weapon");
var gunContext = new EventContext
{
    Variables = gunEngine.Variables,
    World = gunWorld,
    Me = gunner,
    Runtime = gunEngine,
};
Check(WeaponData.ReadAmmo(gunContext, "Pistol") == 25,
    "an unfired weapon starts with the data's ammo");
Check(Conditions.Evaluate(weaponCondition, gunContext), "`weapon is Pistol` reads my Weapon");
gunEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Space" });
gunEngine.Tick(1);
Check(gunEngine.Variables.GetLocal(gunner, "PistolAmmo").AsNumber() == 24,
    "one shot spends one round of ammo");
var ammoNowNode = Conditions.Parse(
    weaponParser.Parse("when me appears\n  ammo Pistol is 24\n").Events[0].Body[0].Words);
Check(Conditions.Evaluate(ammoNowNode, gunContext), "`ammo Pistol is 24` reads the spent count");
Check(gunContext.ReadMy("Ammo").AsNumber() == 24,
    "`my Ammo` reads the held weapon's count (what the HUD line binds to)");

var heldPistol = WeaponData.ForActor(gunContext);
CheckStrings("Bullet", heldPistol.Bullet, "the held Pistol spawns the Bullet template");
gunEngine.Variables.SetLocal(gunner, "Weapon", ValueBox.OfText("Shotgun"));
var heldShotgun = WeaponData.ForActor(gunContext);
CheckStrings("ShotgunPellet", heldShotgun.Bullet, "switching weapons changes the bullet type");

// `reload` starts a timer, `reloading` suspends shooting, and the completion fires once.
var reloadGunWorld = new FakeWorld();
var reloadGunEngine = FreshEngine(reloadGunWorld);
var reloadGunner = new FakeActor("Player");
reloadGunEngine.AddSheet(reloadGunner, weaponParser.Parse(@"when me appears
  set weapon to ""Pistol""
when R is pressed
  reload
when reload completes
  add 1 to my Reloads
when Space is pressed
  unless reloading
  add 1 to my Shots
"));
reloadGunEngine.Tick(0);
reloadGunEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Space" });
reloadGunEngine.Tick(0.5);
Check(reloadGunEngine.Variables.GetLocal(reloadGunner, "Shots").AsNumber() == 1,
    "a weapon that is not reloading fires");
reloadGunEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "R" });
reloadGunEngine.Tick(1);
Check(reloadGunEngine.Cooldowns.Remaining(reloadGunner, Cooldowns.ReloadTimer) > 0,
    "`reload` starts the weapon's timer");
var reloadContext = new EventContext
{
    Variables = reloadGunEngine.Variables,
    World = reloadGunEngine.World,
    Me = reloadGunner,
    Runtime = reloadGunEngine,
};
Check(reloadContext.ReadMy("cooldown reload").AsNumber() > 0,
    "`reload` and `my \"reload\" cooldown` share the one timer table (Task 37 F5)");
reloadGunEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Space" });
reloadGunEngine.Tick(1.5);
Check(reloadGunEngine.Variables.GetLocal(reloadGunner, "Shots").AsNumber() == 1,
    "`unless reloading` suspends shooting during the reload");
reloadGunEngine.Tick(2.3);
Check(reloadGunEngine.Variables.GetLocal(reloadGunner, "Reloads").AsNumber() == 1,
    "`when reload completes` fires once the timer runs out");
reloadGunEngine.Tick(2.6);
Check(reloadGunEngine.Variables.GetLocal(reloadGunner, "Reloads").AsNumber() == 1,
    "a finished reload does not fire again on later ticks");

var reloadTimers = new Cooldowns();
var clockActor = new object();
reloadTimers.Start(clockActor, Cooldowns.ReloadTimer, 0);
Check(reloadTimers.Ready(clockActor, Cooldowns.ReloadTimer) &&
      reloadTimers.Completion(clockActor, Cooldowns.ReloadTimer) == 1,
    "a zero-second reload completes on the spot");
var cancelTimers = new Cooldowns();
var cancelledActor = new object();
cancelTimers.Start(cancelledActor, Cooldowns.ReloadTimer, 3);
cancelTimers.Forget(cancelledActor, Cooldowns.ReloadTimer);
Check(cancelTimers.Ready(cancelledActor, Cooldowns.ReloadTimer) &&
      cancelTimers.Completion(cancelledActor, Cooldowns.ReloadTimer) == 0,
    "switching weapons cancels a reload without completing it");

// ------------------------------------------------------------------
// Task 37 F7: cast feedback + a cooldown label that repaints once a second
// ------------------------------------------------------------------

// `when cast fails "<spell>"` is a trigger of its own, in the quoted and `my` forms.
var castFailDesc = TriggerClassifier.Classify(
    parser.Parse("when cast fails \"Fireball\"\n  set Failed to 1\n").Events[0]);
Check(castFailDesc.Kind == TriggerKind.CastFailed && castFailDesc.RequireName == "Fireball",
    "`when cast fails \"Fireball\"` classifies to the cast-failure trigger");
var myCastFailDesc = TriggerClassifier.Classify(
    parser.Parse("when my cast fails \"Heal\"\n  set Failed to 1\n").Events[0]);
Check(myCastFailDesc.Kind == TriggerKind.CastFailed && myCastFailDesc.RequireName == "Heal",
    "`when my cast fails \"Heal\"` reads the same refusal on the caster's own sheet");

// A refusal reaches the caster's sheet once per refused press, and only for that spell.
var feedbackWorld = new FakeWorld();
var feedbackEngine = FreshEngine(feedbackWorld);
var feedbackCaster = new FakeActor("Mage");
feedbackEngine.AddSheet(feedbackCaster, parser.Parse(@"
when me appears
  set Mana to 30
when cast fails ""Fireball""
  add 1 to my Failures
"));
feedbackEngine.Tick(0);
CastFeedback.RaiseFailed(feedbackEngine, feedbackCaster, "fireball");
feedbackEngine.Tick(0.1);
Check(feedbackEngine.Variables.GetLocal(feedbackCaster, "Failures").AsNumber() == 1,
    "a refused cast reaches the caster's sheet, whichever way the spell name is cased");
feedbackEngine.Tick(0.2);
Check(feedbackEngine.Variables.GetLocal(feedbackCaster, "Failures").AsNumber() == 1,
    "one refused press fires its feedback once, not on later ticks");
CastFeedback.RaiseFailed(feedbackEngine, feedbackCaster, "Heal");
feedbackEngine.Tick(0.3);
Check(feedbackEngine.Variables.GetLocal(feedbackCaster, "Failures").AsNumber() == 1,
    "`when cast fails \"Fireball\"` ignores another spell's refusal");

// An `and` clause on a cast-failure trigger is a condition, not part of the spell name.
var guardedDesc = TriggerClassifier.Classify(parser.Parse(
    "when cast fails \"Fireball\" and my Mana is 0\n  add 1 to my Broke\n").Events[0]);
Check(guardedDesc.Kind == TriggerKind.CastFailed && guardedDesc.RequireName == "Fireball" &&
      guardedDesc.ExtraConditions.Count == 1,
    "`when cast fails \"Fireball\" and my Mana is 0` keeps the `and` clause as one condition");
var guardedWorld = new FakeWorld();
var guardedEngine = FreshEngine(guardedWorld);
var guardedCaster = new FakeActor("Mage");
guardedEngine.AddSheet(guardedCaster, parser.Parse(@"
when me appears
  set Mana to 0
  set Broke to 0
  set Rested to 0
when cast fails ""Fireball"" and my Mana is 0
  add 1 to my Broke
when cast fails ""Fireball"" and my Mana is 10
  add 1 to my Rested
"));
guardedEngine.Tick(0);
CastFeedback.RaiseFailed(guardedEngine, guardedCaster, "Fireball");
guardedEngine.Tick(0.1);
Check(guardedEngine.Variables.GetLocal(guardedCaster, "Broke").AsNumber() == 1,
    "a cast-failure trigger whose `and` clause holds still fires");
Check(guardedEngine.Variables.GetLocal(guardedCaster, "Rested").AsNumber() == 0,
    "a cast-failure trigger whose `and` clause fails stays silent");

// The HUD half: a bound cooldown label repaints once a second instead of every frame.
var hudWorld = new FakeWorld();
var hudEngine = FreshEngine(hudWorld);
var hudActor = new FakeActor("Hud");
var hudLabels = new List<string>();
hudEngine.OnSetText = (context, thing, value, reveal) => hudLabels.Add(value.AsText());
hudEngine.AddSheet(hudActor, parser.Parse(@"
when me appears
  set Mana to 30
bind CooldownLabel to my ""Fireball"" cooldown
"));
hudEngine.Tick(0);
hudEngine.Cooldowns.Start(hudActor, "Fireball", 2.5);
for (int hudFrame = 1; hudFrame <= 60; hudFrame++)
    hudEngine.Tick(0.1 * hudFrame);
Check(hudLabels.Count > 0 && hudLabels.Count <= 4,
    $"a bound cooldown label repaints about once a second, not every frame (got {hudLabels.Count} writes in 6 s)");
Check(hudLabels.Count > 0 && hudLabels[0] == "3" && hudLabels[hudLabels.Count - 1] == "0" &&
      hudLabels.TrueForAll(text => !text.Contains(".")),
    "the bound label counts whole seconds down to 0");
hudEngine.Cooldowns.Start(hudActor, "Fireball", 1.2);
var hudContext = new EventContext { Runtime = hudEngine, Variables = hudEngine.Variables, Me = hudActor };
Check(Math.Abs(hudContext.ReadMy("cooldown fireball").AsNumber() - 1.2) < 1e-9 &&
      Math.Abs(hudEngine.Cooldowns.Remaining(hudActor, "Fireball") - 1.2) < 1e-9,
    "the readout stays exact — only the label text rounds (Task 37 F7 follow-up)");

// A progress bind on the same readout keeps the sub-second value; only a text bind rounds.
var barWorld = new FakeWorld();
var barEngine = FreshEngine(barWorld);
var barActor = new FakeActor("Hud");
double barFill = -1;
barEngine.OnSetProgress = (context, thing, value, reveal) => barFill = value.AsNumber();
barEngine.AddSheet(barActor, parser.Parse("bind progress of ManaBar to my \"Fireball\" cooldown\n"));
barEngine.Tick(0);
barEngine.Cooldowns.Start(barActor, "Fireball", 1.2);
barEngine.Tick(0.1);
Check(barFill > 1.0 && barFill < 1.2,
    $"a progress bind on a cooldown keeps its sub-second value (got {barFill})");

// Ammo can be set outright, and never runs below zero.
var emptyWorld = new FakeWorld();
var emptyGunEngine = FreshEngine(emptyWorld);
var emptyGunner = new FakeActor("Player");
emptyGunEngine.AddSheet(emptyGunner, weaponParser.Parse(@"when me appears
  set weapon to ""Pistol""
  set ammo Pistol to 0
when R is pressed
  add -1 to ammo Pistol
"));
emptyGunEngine.Tick(0);
Check(emptyGunEngine.Variables.GetLocal(emptyGunner, "PistolAmmo").AsNumber() == 0,
    "`set ammo Pistol to 0` writes the actor's count");
emptyGunEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "R" });
emptyGunEngine.Tick(1);
Check(emptyGunEngine.Variables.GetLocal(emptyGunner, "PistolAmmo").AsNumber() == 0,
    "spending ammo past empty clamps at 0");

// A name nobody defined warns, but is still recorded so the sheet keeps working.
var unknownGunEngine = FreshEngine(new FakeWorld());
string unknownGunWarning = "";
unknownGunEngine.OnRuntimeWarning = message => unknownGunWarning = message;
var unknownGunner = new FakeActor("Player");
unknownGunEngine.AddSheet(unknownGunner, weaponParser.Parse("when me appears\n  set weapon to \"Banana\"\n"));
unknownGunEngine.Tick(0);
Check(unknownGunWarning.Contains("Banana"), "an unknown weapon warns instead of inventing stats");
CheckStrings("Banana", unknownGunEngine.Variables.GetLocal(unknownGunner, "Weapon").AsText(),
    "the unknown weapon name is still recorded");

// WeaponData.events is read before any sheet runs, so a table edit takes effect on the first shot.
WeaponData.LoadData(weaponParser.Parse(
    "when game starts\n  set PistolBullet to \"Rocket\"\n  set PistolReload to 0.4\n"));
WeaponData.TryGet(null, "Pistol", out WeaponStats tunedPistol);
CheckStrings("Rocket", tunedPistol.Bullet, "WeaponData.events tunes a weapon's bullet type");
Check(Math.Abs(tunedPistol.Reload - 0.4) < 0.0001 && tunedPistol.Damage == 10,
    "a field left out of the data file keeps its built-in value");
WeaponData.LoadData(weaponParser.Parse(
    "when game starts\n  set SMGBullet to \"Bullet\"\n  set SMGReload to 0.6\n"));
WeaponData.TryGet(null, "SMG", out WeaponStats tunedSmg);
Check(tunedSmg != null && tunedSmg.Bullet == "Bullet" && Math.Abs(tunedSmg.Reload - 0.6) < 0.0001,
    "a weapon that exists only as data variables is a valid weapon");
WeaponData.LoadData(null);

// The shipped data file and player sheet parse, and the table loads into real stats.
var weaponDataEvents = weaponParser.Parse(File.ReadAllText("Source/Game/GameFiles/WeaponData.events"));
Check(weaponDataEvents.Events.Count == 1 && weaponDataEvents.Events[0].Body.Count == 136,
    "WeaponData.events parses (eight weapons, seventeen fields each)");
WeaponData.LoadData(weaponDataEvents);
WeaponData.TryGet(null, "Pistol", out WeaponStats filePistol);
Check(filePistol != null && filePistol.Ammo == 25 && Math.Abs(filePistol.Reload - 1.2) < 0.0001 &&
      filePistol.Bullet == "Bullet",
    "the shipped WeaponData.events defines the Pistol");
WeaponData.TryGet(null, "Rocket", out WeaponStats fileRocket);
Check(fileRocket != null && fileRocket.Explosive && Math.Abs(fileRocket.Blast - 320) < 0.0001 &&
      fileRocket.Speed < 200 && !fileRocket.Bounce,
    "the shipped WeaponData.events defines the Rocket's blast and slow flight");
WeaponData.LoadData(null);
var tkPlayerEvents = weaponParser.Parse(File.ReadAllText("Source/Game/GameFiles/TK_Player.events"));
Check(tkPlayerEvents.Events.Count > 0, "TK_Player.events parses (weapon swap, reload, ammo-gated fire)");

// ---- Task 16 Part C.5: weapon variants & wall impact ----
var variantParser = new EventParser();
var bounceSpec = ActionWords.Parse(RawWords(variantParser, "when me appears\n  bounce\n"), _ => { });
Check(bounceSpec.Verb == ActionVerb.Bounce, "`bounce` parses as a projectile reflection");
var explodeSpec = ActionWords.Parse(RawWords(variantParser, "when me appears\n  explode\n"), _ => { });
Check(explodeSpec.Verb == ActionVerb.Explode, "`explode` parses as a blast");
var explosiveAliasSpec = ActionWords.Parse(RawWords(variantParser, "when me appears\n  explosive\n"), _ => { });
Check(explosiveAliasSpec.Verb == ActionVerb.Explode, "`explosive` is the friendly alias of `explode`");
var explodeRadiusSpec = ActionWords.Parse(
    RawWords(variantParser, "when me appears\n  explode radius 250\n"), _ => { });
Check(explodeRadiusSpec.Verb == ActionVerb.Explode && Math.Abs(explodeRadiusSpec.Number - 250) < 0.0001,
    "`explode radius 250` carries its own blast radius");
var explodeBlastVarSpec = ActionWords.Parse(
    RawWords(variantParser, "when me appears\n  explode radius my blast\n"), _ => { });
Check(explodeBlastVarSpec.Verb == ActionVerb.Explode && explodeBlastVarSpec.AmountNode != null,
    "`explode radius my blast` reads the radius from the bullet's data");

// Per-weapon data: variants differ in the numbers that matter, not only in name.
WeaponData.TryGet(null, "Pistol", out WeaponStats variantPistol);
WeaponData.TryGet(null, "Shotgun", out WeaponStats variantShotgun);
WeaponData.TryGet(null, "Uzi", out WeaponStats variantUzi);
WeaponData.TryGet(null, "Grenade", out WeaponStats variantGrenade);
Check(variantShotgun.Multiplier == 6 && Math.Abs(variantShotgun.Spread - 12) < 0.0001,
    "the Shotgun fires six pellets across its spread");
Check(variantShotgun.Life < variantPistol.Life,
    "a shotgun pellet has shorter legs than a pistol round");
Check(variantUzi.FireRate < variantPistol.FireRate && variantUzi.Reload < variantPistol.Reload,
    "the Uzi fires faster and reloads faster than the Pistol");
Check(variantGrenade.Explosive && variantGrenade.Blast > fileRocket.Blast,
    "the Grenade explodes with the widest blast");
Check(!variantPistol.Explosive && !variantPistol.Bounce && !variantPistol.Pierce,
    "a pistol round is a plain bullet");

// The spread math: evenly fanned, centred on the aim, with the aim kept for a single pellet.
var shotgunAngles = BulletMath.SpreadAngles(12, 6);
Check(shotgunAngles.Length == 6 && Math.Abs(shotgunAngles[0] + 6) < 1e-9 &&
      Math.Abs(shotgunAngles[5] - 6) < 1e-9 && Math.Abs(shotgunAngles[2] + 1.2) < 1e-9,
    "six pellets fan evenly across the 12° spread");
Check(Math.Abs(shotgunAngles[0] + shotgunAngles[5]) < 1e-9 &&
      Math.Abs(shotgunAngles[1] + shotgunAngles[4]) < 1e-9,
    "the spread is symmetric around the aim");
Check(BulletMath.SpreadAngles(12, 1)[0] == 0 && BulletMath.SpreadAngles(12, 0).Length == 1,
    "one pellet keeps the exact heading");
var straightAngles = BulletMath.SpreadAngles(0, 4);
Check(straightAngles.Length == 4 && Array.TrueForAll(straightAngles, angle => angle == 0),
    "a weapon with no spread fires every pellet straight");

// The bounce math: a head-on hit reverses, a 45° graze mirrors, and the result is a unit vector.
BulletMath.Reflect(0, 1, 0, -1, out double bounceX, out double bounceZ);
Check(Math.Abs(bounceX) < 1e-9 && Math.Abs(bounceZ + 1) < 1e-9,
    "a head-on wall hit reverses the projectile");
BulletMath.Reflect(1, 1, -1, 0, out bounceX, out bounceZ);
Check(Math.Abs(bounceX + Math.Sqrt(0.5)) < 1e-9 && Math.Abs(bounceZ - Math.Sqrt(0.5)) < 1e-9,
    "a 45° graze reflects at the mirrored angle");
Check(Math.Abs((bounceX * bounceX + bounceZ * bounceZ) - 1) < 1e-9,
    "the reflected heading is a unit vector");
BulletMath.Reflect(2, 0, -3, 0, out bounceX, out bounceZ);
Check(Math.Abs(bounceX + 1) < 1e-9, "unnormalized inputs still reflect cleanly");
Check(BulletMath.WithinBlast(100, 0, 150) && !BulletMath.WithinBlast(200, 0, 150) &&
      !BulletMath.WithinBlast(0, 0, 0),
    "the blast radius decides who is caught in it");

// The bullet sheet the scene's templates share: flight, lifetime, wall impact, victim impact.
var tkBulletEvents = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/TK_Bullet.events"));
Check(tkBulletEvents.Events.Count == 5,
    "TK_Bullet.events parses (flight, lifetime, wall impact, enemy impact, player impact)");
var tkMuzzleEvents = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/TK4_MuzzleFlash.events"));
Check(tkMuzzleEvents.Events.Count == 1 && tkMuzzleEvents.Events[0].Body[0].IsCondition,
    "TK4_MuzzleFlash.events parses and gates the flash on the clone marker");
var tkExplosionEvents = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/TK4_Explosion.events"));
Check(tkExplosionEvents.Events.Count == 1 && tkExplosionEvents.Events[0].Body[0].IsCondition,
    "TK4_Explosion.events parses and gates the burst on the clone marker");
var wallBody = tkBulletEvents.Events[2].Body;
Check(wallBody.Count == 7 && wallBody[0].IsCondition && wallBody[3].IsCondition,
    "the wall event gates bounce and explode behind the bullet's own flags");
var wallBounce = ActionWords.Parse(((RawActionNode)wallBody[1].Statement!).Words, _ => { });
Check(wallBounce.Verb == ActionVerb.Bounce, "the wall event really calls `bounce`");
var wallExplode = ActionWords.Parse(((RawActionNode)wallBody[4].Statement!).Words, _ => { });
Check(wallExplode.Verb == ActionVerb.Explode, "the wall event really calls `explode`");
var victimBody = tkBulletEvents.Events[3].Body;
// The victim line reads the weapon's numbers through `my`, so check that shape really parses.
var knockSpec = ActionWords.Parse(
    RawWords(variantParser, "when me appears\n  push other back strength my knockback for 0.2 seconds\n"), _ => { });
Check(knockSpec.Verb == ActionVerb.Push && knockSpec.AmountNode is VariableValue knockVar &&
      knockVar.Owner == "my" && knockVar.Name == "knockback" && Math.Abs(knockSpec.Duration - 0.2) < 1e-9,
    "`push other back strength my knockback for 0.2 seconds` uses the weapon's own push");
var flightSpec = ActionWords.Parse(
    RawWords(variantParser, "when me appears\n  move forward speed my BulletSpeed\n"), _ => { });
Check(flightSpec.Verb == ActionVerb.Move && flightSpec.AmountNode is VariableValue flightVar &&
      flightVar.Owner == "my" && flightVar.Name == "BulletSpeed",
    "`move forward speed my BulletSpeed` flies at the stamped speed");
Check(victimBody.Count == 8 && victimBody[5].IsCondition && !victimBody[6].IsCondition,
    "the victim event damages, then stops or destroys the bullet (pierce keeps it flying)");

// ---- Task 16 Part E: TK4 particle effects (footprint, blood, gibs) ----
var footprintEvents = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/Footprint.events"));
Check(footprintEvents.Events.Count == 1 && footprintEvents.Events[0].Body[0].IsCondition,
    "Footprint.events parses and only runs on spawned clones");
var bloodEvents = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/Blood.events"));
Check(bloodEvents.Events.Count == 1 && bloodEvents.Events[0].Body[0].IsCondition,
    "Blood.events parses and only runs on spawned clones");
var gibEvents = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/Gib.events"));
Check(gibEvents.Events.Count == 1 && gibEvents.Events[0].Body[0].IsCondition,
    "Gib.events parses and only runs on spawned clones");

// Footprint gate: the trail falls while the player walks and stops when it stands.
var trailWorld = new FakeWorld();
var walker = new FakeActor("Player");
trailWorld.AddActor(walker);
var trailEngine = FreshEngine(trailWorld);
trailEngine.AddSheet(walker, variantParser.Parse(
    "when every 0.3 seconds\n  me is moving\n  add 1 to my Steps\n"));
trailEngine.Tick(0);
trailEngine.Tick(0.3);
Check(trailEngine.Variables.GetLocal(walker, "Steps").AsNumber() == 0,
    "a standing player leaves no footprints");
trailWorld.SetMoving(walker, true);
trailEngine.Tick(0.6);
trailEngine.Tick(0.9);
Check(trailEngine.Variables.GetLocal(walker, "Steps").AsNumber() == 2,
    "one footprint per 0.3 s while the player walks");
trailWorld.SetMoving(walker, false);
trailEngine.Tick(1.2);
Check(trailEngine.Variables.GetLocal(walker, "Steps").AsNumber() == 2,
    "the footprint trail stops when the player stands still");

// Blood rides the hurt: one spray per landed hit, at the body.
var bloodWorld = new FakeWorld();
var bloodVictim = new FakeActor("Player");
bloodWorld.AddActor(bloodVictim);
var bloodEngine = FreshEngine(bloodWorld);
bloodEngine.AddSheet(bloodVictim, variantParser.Parse(
    "when message \"hurt\" arrives\n  add 1 to my Sprays\n  add -10 to my Health\n"));
bloodEngine.Tick(0);
bloodEngine.RaisePush(bloodVictim, new PushSignal { Kind = TriggerKind.Message, Name = "hurt" });
bloodEngine.Tick(1);
Check(bloodEngine.Variables.GetLocal(bloodVictim, "Sprays").AsNumber() == 1 &&
      bloodEngine.Variables.GetLocal(bloodVictim, "Health").AsNumber() == -10,
    "a hurt message lands once and raises one blood spray");

// Gibs: the death watch fires once, not on every later tick.
var gibWorld = new FakeWorld();
var doomed = new FakeActor("Zombie");
gibWorld.AddActor(doomed);
var gibEngine = FreshEngine(gibWorld);
gibEngine.AddSheet(doomed, variantParser.Parse("when my health becomes 0\n  add 1 to my Bursts\n"));
gibEngine.Variables.SetLocal(doomed, "health", ValueBox.OfNumber(50));
gibEngine.Tick(0);
gibEngine.Variables.SetLocal(doomed, "health", ValueBox.OfNumber(0));
gibEngine.Tick(1);
gibEngine.Tick(2);
Check(gibEngine.Variables.GetLocal(doomed, "Bursts").AsNumber() == 1,
    "the gib burst fires once when health reaches 0");

// The shipped TK4 sheets carry the wiring those effects hang off.
var tkZombieEvents = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/Zombie.events"));
bool zombieTakesDamage = false, zombieDies = false;
foreach (var ev in tkZombieEvents.Events)
{
    var desc = TriggerClassifier.Classify(ev);
    if (desc.Kind == TriggerKind.Message && (desc.RequireName == "damage" || desc.Key == "damage"))
        zombieTakesDamage = true;
    if (desc.Kind == TriggerKind.WatchBecomes)
        zombieDies = true;
}
Check(zombieTakesDamage && zombieDies,
    "Zombie.events answers `damage` and bursts gibs on death (the TK4 enemy is killable)");
var tkEnemyEvents = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/Enemy.events"));
bool enemyTakesDamage = false, enemyDies = false;
foreach (var ev in tkEnemyEvents.Events)
{
    var desc = TriggerClassifier.Classify(ev);
    if (desc.Kind == TriggerKind.Message && (desc.RequireName == "damage" || desc.Key == "damage"))
        enemyTakesDamage = true;
    if (desc.Kind == TriggerKind.WatchBecomes)
        enemyDies = true;
}
Check(enemyTakesDamage && enemyDies, "Enemy.events sprays blood on damage and gibs on death");

// ---- Task 16 Part F: local multiplayer (2 players, one PC) ----
ConditionNode PlayerCondition(string line)
{
    var program = parser.Parse("when every 1 seconds\n  " + line + "\n");
    return Conditions.Parse(program.Events[0].Body[0].Words);
}

TriggerDescriptor ClassifyOne(string source)
{
    return TriggerClassifier.Classify(parser.Parse(source).Events[0]);
}

// The two-word per-player global is read by set / add / set text of.
var mpProgram = variantParser.Parse(@"when game starts
  set Player1 Score to 0
  add 1 to Player2 Kills
  set text of ScoreLabel to Player1 Score");
Check(mpProgram.Events[0].Body[0].Statement is SetNode mpSet && mpSet.Target.Name == "Player1 Score",
    "`set Player1 Score to 0` writes the two-word per-player global");
Check(mpProgram.Events[0].Body[1].Statement is AddNode mpAdd && mpAdd.Target.Name == "Player2 Kills",
    "`add 1 to Player2 Kills` counts a deathmatch kill");
Check(mpProgram.Events[0].Body[2].Statement is SetTextNode mpText &&
      mpText.Value is VariableValue mpTextValue && mpTextValue.Name == "Player1 Score",
    "a per-player counter also reads as a value (`set text of`)");
Check(variantParser.Parse("when game starts\n  set Player1Score to 4\n").Events[0].Body[0].Statement
        is SetNode runTogether && runTogether.Target.Name == "Player1 Score",
    "the run-together `Player1Score` reads as the same counter");

// Conditions.
var playerExistsCondition = PlayerCondition("player 1 exists");
Check(playerExistsCondition.Kind == ConditionKind.PlayerExists && playerExistsCondition.Player == 1,
    "`player 1 exists` reads player 1");
var playerMissingCondition = PlayerCondition("player 2 does not exist");
Check(playerMissingCondition.Kind == ConditionKind.PlayerExists && playerMissingCondition.Negated,
    "`player 2 does not exist` inverts the same check");
var playerNearCondition = PlayerCondition("player 2 is near me by 5");
Check(playerNearCondition.Kind == ConditionKind.PlayerNear && playerNearCondition.Player == 2 &&
      Math.Abs(playerNearCondition.Distance - 5) < 1e-9 && playerNearCondition.Thing == "me",
    "`player 2 is near me by 5` measures that player");
// The negated player form used to miss this shape and fall through to the generic near path,
// which read `player 2` as the subject, measured `me` to `me` and always answered false.
var playerNotNearCondition = PlayerCondition("player 2 is not near me by 5");
Check(playerNotNearCondition.Kind == ConditionKind.PlayerNear && playerNotNearCondition.Negated &&
      playerNotNearCondition.Player == 2 && playerNotNearCondition.Thing == "me" &&
      Math.Abs(playerNotNearCondition.Distance - 5) < 1e-9,
    "`player 2 is not near me by 5` keeps the player form and its negation");

var playerNotNearWorld = new FakeWorld();
var playerNotNearGuard = new FakeActor("Guard");
var playerNotNearTarget = new FakeActor("Player2");
playerNotNearWorld.AddActor(playerNotNearGuard);
playerNotNearWorld.AddActor(playerNotNearTarget);
playerNotNearWorld.SetDistance(playerNotNearGuard, playerNotNearTarget, 9);
var playerNotNearEngine = FreshEngine(playerNotNearWorld);
playerNotNearEngine.AddSheet(playerNotNearGuard,
    parser.Parse("when every 1 seconds\n  player 2 is not near me by 5\n  set PlayerAway to PlayerAway + 1"));
playerNotNearEngine.AddSheet(playerNotNearTarget, parser.Parse("# placeholder\n"));
playerNotNearEngine.Tick(1);
Check(playerNotNearEngine.Variables.GetGlobal("PlayerAway").AsNumber() == 1,
    "`player 2 is not near me by 5` passes with player 2 at 9 cm");
playerNotNearWorld.SetDistance(playerNotNearGuard, playerNotNearTarget, 2);
playerNotNearEngine.Tick(2);
Check(playerNotNearEngine.Variables.GetGlobal("PlayerAway").AsNumber() == 1,
    "...and fails at 2 cm, so it measures the player and not `me` to `me`");
var playerTagCondition = PlayerCondition("player 1 has tag Player");
Check(playerTagCondition.Kind == ConditionKind.PlayerHasTag && playerTagCondition.Tag == "Player",
    "`player 1 has tag Player` reads the tag");
Check(PlayerCondition("all players dead").Kind == ConditionKind.AllPlayersDead,
    "`all players dead` parses as a condition with no condition mark");
var playerScoreCondition = PlayerCondition("Player1 Score is 3");
Check(playerScoreCondition.Kind == ConditionKind.Equal && playerScoreCondition.Name == "Player1 Score",
    "`Player1 Score is 3` compares the per-player counter");

// Triggers.
var joinsTrigger = ClassifyOne("when player 1 joins\n  print \"a\"\n");
Check(joinsTrigger.Kind == TriggerKind.PlayerJoins && joinsTrigger.Player == 1,
    "`when player 1 joins` classifies to PlayerJoins");
var diesTrigger = ClassifyOne("when player 2 dies\n  print \"a\"\n");
Check(diesTrigger.Kind == TriggerKind.PlayerDies && diesTrigger.Player == 2,
    "`when player 2 dies` classifies to PlayerDies");
var scoreTrigger = ClassifyOne("when player 1 score changes\n  print \"a\"\n");
Check(scoreTrigger.Kind == TriggerKind.PlayerScoreChanges && scoreTrigger.Player == 1,
    "`when player 1 score changes` watches that player's score");
var killTrigger = ClassifyOne("when player 1 kills player 2\n  print \"a\"\n");
Check(killTrigger.Kind == TriggerKind.PlayerKills && killTrigger.Player == 1 && killTrigger.Player2 == 2,
    "`when player 1 kills player 2` names killer and victim");
Check(ClassifyOne("when all players dead\n  print \"a\"\n").Kind == TriggerKind.AllPlayersDead,
    "`when all players dead` classifies to AllPlayersDead");

// `spawn <thing> at player <n>` keeps the player as the spawn spot.
var playerSpawnSpec = ActionWords.Parse(RawWords(variantParser, "when game starts\n  spawn Gib at player 2\n"), _ => { });
Check(playerSpawnSpec.Verb == ActionVerb.Spawn && playerSpawnSpec.Thing == "Gib" && playerSpawnSpec.To == "player 2",
    "`spawn Gib at player 2` spawns on that player");
var nearestSpawnSpec = ActionWords.Parse(RawWords(variantParser, "when game starts\n  spawn Bullet at nearest player\n"), _ => { });
Check(nearestSpawnSpec.Verb == ActionVerb.Spawn && nearestSpawnSpec.To == "nearest player",
    "`spawn Bullet at nearest player` keeps the nearest-player qualifier");

// Two players in one scene, each with its own sheet.
var mpWorld = new FakeWorld();
var mpP1 = new FakeActor("Player1");
var mpP2 = new FakeActor("Player2");
var mpGame = new FakeActor("Game");
var mpSeeker = new FakeActor("Zombie");
var mpBullet = new FakeActor("Bullet");
mpWorld.AddActor(mpP1);
mpWorld.AddActor(mpP2);
mpWorld.AddActor(mpGame);
mpWorld.AddActor(mpSeeker);
mpWorld.AddActor(mpBullet);
mpWorld.SetDistance(mpP1, mpP2, 12);
mpWorld.SetDistance(mpSeeker, mpP1, 9);
mpWorld.SetDistance(mpSeeker, mpP2, 3);
var mpEngine = FreshEngine(mpWorld);
mpEngine.AddSheet(mpGame, variantParser.Parse(@"when player 1 joins
  add 1 to P1Joins
when player 2 joins
  add 1 to P2Joins
when player 1 dies
  add 1 to P1Deaths
when player 2 dies
  add 1 to P2Deaths
when player 1 kills player 2
  add 1 to Player1 Kills
when Player1 Score changes
  add 1 to P1ScoreChanges
when all players dead
  add 1 to GameOvers"));
mpEngine.AddSheet(mpP1, variantParser.Parse(@"when every 1 seconds
  set TargetName to my TargetPlayer
when message ""ping"" arrives
  add 1 to my Pings"));
mpEngine.AddSheet(mpP2, variantParser.Parse(@"when message ""ping"" arrives
  add 1 to my Pings"));
mpEngine.Tick(0);
Check(mpEngine.FindPlayer(1) == mpP1 && mpEngine.FindPlayer(2) == mpP2,
    "two player actors each have a sheet");
Check(mpEngine.Variables.GetGlobal("P1Joins").AsNumber() == 1 &&
      mpEngine.Variables.GetGlobal("P2Joins").AsNumber() == 1,
    "each player raises `joins` once on the first poll");
Check(mpEngine.NearestPlayer(mpSeeker) == mpP2,
    "vision picks the closer of the two players");

// Targeting one player, or broadcasting to all of them.
mpEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "ping", Other = mpGame }, "player 2");
mpEngine.Tick(1);
Check(mpEngine.Variables.GetLocal(mpP2, "Pings").AsNumber() == 1 &&
      mpEngine.Variables.GetLocal(mpP1, "Pings").AsNumber() == 0,
    "`send message ... to player 2` reaches only player 2");
Check(mpEngine.Variables.GetGlobal("TargetName").AsText() == "Player2",
    "`my TargetPlayer` names the nearest player");
mpEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "ping", Other = mpGame }, "all players");
mpEngine.Tick(2);
Check(mpEngine.Variables.GetLocal(mpP1, "Pings").AsNumber() == 1 &&
      mpEngine.Variables.GetLocal(mpP2, "Pings").AsNumber() == 2,
    "`send message ... to all players` reaches both");

// Deathmatch: the bullet carries `my shooter`, so the kill credits that player.
mpEngine.Variables.SetLocal(mpBullet, "shooter", ValueBox.OfText("Player1"));
mpEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "damage", Other = mpBullet }, "Player2");
mpEngine.Tick(3);
Check(mpEngine.IsPlayerAlive(2), "a damage message alone does not kill a player");
mpEngine.Variables.SetLocal(mpP2, "Health", ValueBox.OfNumber(0));
mpEngine.Tick(4);
Check(mpEngine.Variables.GetGlobal("P2Deaths").AsNumber() == 1 &&
      mpEngine.Variables.GetGlobal("P1Deaths").AsNumber() == 0,
    "a player's health reaching 0 raises only that player's death trigger");
Check(mpEngine.Variables.GetGlobal("Player1 Kills").AsNumber() == 1,
    "deathmatch credits the kill to the other player (Player1 Kills = 1)");
Check(mpEngine.NearestPlayer(mpSeeker) == mpP1,
    "the nearest-player pick passes over a dead player while the other is alive");

// Co-op end: the run ends when the last player is gone, and only once.
mpEngine.Variables.SetLocal(mpP1, "Health", ValueBox.OfNumber(0));
mpEngine.Tick(5);
mpEngine.Tick(6);
Check(mpEngine.Variables.GetGlobal("GameOvers").AsNumber() == 1,
    "`when all players dead` fires once the last player dies");

// Score edge: changing the per-player counter raises the change trigger.
mpEngine.Variables.SetGlobal("Player1 Score", ValueBox.OfNumber(7));
mpEngine.Tick(7);
Check(mpEngine.Variables.GetGlobal("P1ScoreChanges").AsNumber() == 1,
    "`when Player1 Score changes` fires when that counter moves");
Check(mpEngine.FindPlayer(3) == null && mpEngine.PlayerNumberOf(mpP2) == 2,
    "only players 1 and 2 exist, and each actor knows its number");

// The shipped sheets carry the two-player wiring.
var tkEnemySheet = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/TK_Enemy.events"));
Check(tkEnemySheet.Events.Count == 9, $"TK_Enemy.events parses into 9 events (got {tkEnemySheet.Events.Count})");
var shippedGame = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/Game.events"));
bool gameTracksJoins = false, gameTracksDeaths = false, gameTracksKills = false, gameTracksAllDead = false;
foreach (var ev in shippedGame.Events)
{
    var desc = TriggerClassifier.Classify(ev);
    if (desc.Kind == TriggerKind.PlayerJoins) gameTracksJoins = true;
    if (desc.Kind == TriggerKind.PlayerDies) gameTracksDeaths = true;
    if (desc.Kind == TriggerKind.PlayerKills) gameTracksKills = true;
    if (desc.Kind == TriggerKind.AllPlayersDead) gameTracksAllDead = true;
}
Check(gameTracksJoins && gameTracksDeaths && gameTracksKills && gameTracksAllDead,
    "Game.events tracks joins, deaths, deathmatch kills and all-players-dead");
var shippedEnemy = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/Enemy.events"));
bool enemyTargetsNearest = false;
foreach (var ev in shippedEnemy.Events)
    if (TriggerClassifier.Classify(ev).Kind == TriggerKind.Sees &&
        TriggerClassifier.Classify(ev).RequireName == "player")
        enemyTargetsNearest = true;
Check(enemyTargetsNearest, "Enemy.events sees `player`, the group that matches Player1 or Player2");

// ---- Task 16 input follow-ups: per-player keys, gamepad buttons, rebinding ----

// The default map is the shipped Keyboard.events data, applied by SessionStarted:
// player 1 on the arrows, player 2 on WASD.
var keyboardEngine = FreshEngine(new FakeWorld());
keyboardEngine.SessionStarted();
var defaultInput = keyboardEngine.Input;
Check(defaultInput.KeyFor(1, "Turn Left") == "Left Arrow" && defaultInput.KeyFor(1, "Shoot") == "Space" &&
      defaultInput.KeyFor(2, "Turn Left") == "A" && defaultInput.KeyFor(2, "Shoot") == "Left Ctrl",
    "player 1 turns with the arrows and shoots with Space; player 2 uses A/D and Left Ctrl");
var expectedDefaults = new (string Action, string P1, string P2)[]
{
    ("Turn Left", "Left Arrow", "A"), ("Turn Right", "Right Arrow", "D"),
    ("Move Forward", "Up Arrow", "W"), ("Move Backward", "Down Arrow", "S"),
    ("Shoot", "Space", "Left Ctrl"), ("Sprint", "Left Shift", "Left Alt"),
    ("Reload", "R", "Q"), ("Weapon 1", "1", "4"),
    ("Weapon 2", "2", "5"), ("Weapon 3", "3", "6"),
};
bool freshKeysMatch = true;
foreach (var expected in expectedDefaults)
{
    freshKeysMatch &= defaultInput.KeyFor(1, expected.Action) == expected.P1;
    freshKeysMatch &= defaultInput.KeyFor(2, expected.Action) == expected.P2;
}
Check(freshKeysMatch,
    "a fresh session gets all ten player 1 and all ten player 2 keys from Keyboard.events");

// A missing or broken Keyboard.events warns once and leaves the keys unbound (Part B).
var noKeysEngine = FreshEngine(new FakeWorld());
noKeysEngine.GameFilesFolder = Path.Combine(Path.GetTempPath(), "eventmanager-no-keyboard-" + Guid.NewGuid().ToString("N"));
var noKeyWarnings = new List<string>();
noKeysEngine.OnRuntimeWarning = noKeyWarnings.Add;
noKeysEngine.SessionStarted();
noKeysEngine.SessionStarted();
Check(noKeyWarnings.Count == 1 && noKeysEngine.Input.KeyFor(1, "Shoot") == "",
    "a missing Keyboard.events warns once and leaves player keys unbound");
string brokenKeyboardFolder = Path.Combine(Path.GetTempPath(), "eventmanager-broken-keyboard-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(brokenKeyboardFolder);
File.WriteAllText(Path.Combine(brokenKeyboardFolder, "Keyboard.events"), "set Player1 ShootKey\n");
var brokenKeyboardEngine = FreshEngine(new FakeWorld());
brokenKeyboardEngine.GameFilesFolder = brokenKeyboardFolder;
var brokenKeyboardWarnings = new List<string>();
brokenKeyboardEngine.OnRuntimeWarning = brokenKeyboardWarnings.Add;
brokenKeyboardEngine.SessionStarted();
Check(brokenKeyboardWarnings.Count == 1 && brokenKeyboardWarnings[0].Contains("doesn't parse") &&
      brokenKeyboardEngine.Input.KeyFor(1, "Shoot") == "",
    "a broken Keyboard.events warns with the parse error and does not throw");
Directory.Delete(brokenKeyboardFolder, true);

// Part C: keyboard.ini overrides the factory table, and a bad line warns instead of binding.
string keyboardIniFolder = Path.Combine(Path.GetTempPath(), "eventmanager-keyboard-ini-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(keyboardIniFolder);
File.WriteAllText(Path.Combine(keyboardIniFolder, "keyboard.ini"),
    "[player1]\nshoot = F\nweapon 1 = R\n\n[player2]\nshoot = J\nnonsense = K\nshoot = F1\n");
// The same folder supplies the factory sheet, so startup is factory -> ini.
File.Copy(Path.Combine("Source", "Game", "GameFiles", "Keyboard.events"),
    Path.Combine(keyboardIniFolder, "Keyboard.events"));
var iniEngine = FreshEngine(new FakeWorld());
iniEngine.GameFilesFolder = keyboardIniFolder;
var iniWarnings = new List<string>();
iniEngine.OnRuntimeWarning = iniWarnings.Add;
iniEngine.SessionStarted();
Check(iniEngine.Input.KeyFor(1, "Shoot") == "F" && iniEngine.Input.KeyFor(1, "Weapon 1") == "R" &&
      iniEngine.Input.KeyFor(2, "Shoot") == "J" && iniEngine.Input.KeyFor(2, "Turn Left") == "A",
    "keyboard.ini overrides the keys it names and leaves the rest of the factory table alone");
Check(iniWarnings.Any(message => message.Contains("nonsense")) &&
      iniWarnings.Any(message => message.Contains("F1")),
    "an unknown action or unscanned key in keyboard.ini warns and is skipped");

// `rebind` writes the changed key to keyboard.ini as well as the PlayerN globals.
var iniWriteWorld = new FakeWorld();
var iniWriteEngine = FreshEngine(iniWriteWorld);
iniWriteEngine.GameFilesFolder = keyboardIniFolder;
iniWriteEngine.SessionStarted();
var iniOptions = new FakeActor("Options");
iniWriteWorld.AddActor(iniOptions);
iniWriteEngine.AddSheet(iniOptions, variantParser.Parse("when me appears\n  rebind player 2 Shoot"));
iniWriteEngine.Tick(0);
iniWriteEngine.TryCompleteCapture("K", null);
string writtenIni = File.ReadAllText(Path.Combine(keyboardIniFolder, "keyboard.ini"));
Check(writtenIni.Contains("[player2]") && writtenIni.Contains("shoot = K"),
    "`rebind` writes the captured key to keyboard.ini");
Directory.Delete(keyboardIniFolder, true);
Check(PlayerInput.TryReadAction("forward", out string shortForward) && shortForward == "Move Forward" &&
      defaultInput.TryActionFor("Left Arrow", out string arrowAction) && arrowAction == "Turn Left",
    "an action reads by name or by short form, and a default key names its action");
Check(defaultInput.Resolve(2, "Left Arrow") == "A" && defaultInput.Resolve(1, "Left Arrow") == "Left Arrow" &&
      defaultInput.Resolve(2, "P") == "P" && defaultInput.Resolve(2, "shoot") == "Left Ctrl",
    "a written key or action resolves through that player's binding, and other keys stay themselves");
Check(defaultInput.OwnerOf("A") == 2 && defaultInput.OwnerOf("D1") == 1 && defaultInput.OwnerOf("P") == 0,
    "a key knows its owning player, and `D1` matches the bridge's spelling of 1");

// Routing: two player sheets in one scene hear only their own keys.
var inWorld = new FakeWorld();
var inP1 = new FakeActor("Player1");
var inP2 = new FakeActor("Player2");
var inGame = new FakeActor("Game");
inWorld.AddActor(inP1);
inWorld.AddActor(inP2);
inWorld.AddActor(inGame);
var inEngine = FreshEngine(inWorld);
inEngine.SessionStarted();
inEngine.AddSheet(inGame, variantParser.Parse("when P is pressed\n  add 1 to Pauses\nwhen 1 is pressed\n  add 1 to GlobalDigits"));
inEngine.AddSheet(inP1, variantParser.Parse(@"
when Left Arrow is pressed
  add 1 to my Lefts
when Space is pressed
  add 1 to my Shots
when Left Arrow is held
  add 1 to my HeldTicks
when Shoot is held
  add 1 to my PadShots"));
inEngine.AddSheet(inP2, variantParser.Parse(@"
when Left Arrow is pressed
  add 1 to my Lefts
when Space is pressed
  add 1 to my Shots
when Shoot is held
  add 1 to my PadShots"));
inEngine.Tick(0);
int inClock = 0;
void PressKey(string key)
{
    inEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = key, PlayerA = inEngine.PlayerForKey(key) });
    inEngine.Tick(++inClock);
}
PressKey("A");
Check(inEngine.Variables.GetLocal(inP2, "Lefts").AsNumber() == 1 && inEngine.Variables.GetLocal(inP1, "Lefts").AsNumber() == 0,
    "pressing A turns player 2 only — player 1's sheet ignores player 2's keys");
PressKey("Left Arrow");
Check(inEngine.Variables.GetLocal(inP1, "Lefts").AsNumber() == 1 && inEngine.Variables.GetLocal(inP2, "Lefts").AsNumber() == 1,
    "one `when Left Arrow is pressed` line answers player 1's arrow and player 2's A");
PressKey("Space");
Check(inEngine.Variables.GetLocal(inP1, "Shots").AsNumber() == 1 && inEngine.Variables.GetLocal(inP2, "Shots").AsNumber() == 0,
    "player 1's Space shoots for player 1 only");
PressKey("Left Ctrl");
Check(inEngine.Variables.GetLocal(inP2, "Shots").AsNumber() == 1, "player 2 shoots with Left Ctrl");
PressKey("P");
Check(inEngine.Variables.GetGlobal("Pauses").AsNumber() == 1, "an unbound key (P) stays global and reaches every sheet");
PressKey("1");
Check(inEngine.Variables.GetGlobal("GlobalDigits").AsNumber() == 1,
    "a player's key still reaches a global sheet (a menu can answer `when 1 is pressed`)");

double p1Held = inEngine.Variables.GetLocal(inP1, "HeldTicks").AsNumber();
inWorld.SetHeld("W", true);
inEngine.Tick(++inClock);
inEngine.Tick(++inClock);
inWorld.SetHeld("W", false);
Check(inEngine.Variables.GetLocal(inP1, "HeldTicks").AsNumber() == p1Held,
    "holding player 2's W does not hold player 1's `Left Arrow`");

// Gamepad: player 2's pad (slot 1) drives the same actions; player 1's sheet stays quiet.
double p2PadBefore = inEngine.Variables.GetLocal(inP2, "PadShots").AsNumber();
double p1PadBefore = inEngine.Variables.GetLocal(inP1, "PadShots").AsNumber();
inWorld.SetGamepadButton(1, "A", true);
inEngine.Tick(++inClock);
inEngine.Tick(++inClock);
inWorld.SetGamepadButton(1, "A", false);
inEngine.Tick(++inClock);
Check(inEngine.Variables.GetLocal(inP2, "PadShots").AsNumber() > p2PadBefore,
    "player 2's gamepad A holds their Shoot action");
Check(inEngine.Variables.GetLocal(inP1, "PadShots").AsNumber() == p1PadBefore,
    "player 1's pad is a different slot, so player 2's button never reaches them");

// Rebinding: `rebind player 2 Shoot`, capture the next key, persist it.
var optWorld = new FakeWorld();
var optActor = new FakeActor("Options");
optWorld.AddActor(optActor);
var optEngine = FreshEngine(optWorld);
optEngine.SessionStarted();
optEngine.AddSheet(optActor, variantParser.Parse(@"
when me appears
  rebind player 2 Shoot
when binding changes
  add 1 to Bound
  set BoundKey to my LastBoundKey
when message ""reload bindings"" arrives
  load bindings"));
optEngine.Tick(0);
Check(optEngine.IsCapturingKey, "`rebind player 2 Shoot` arms a capture");
Check(optEngine.TryCompleteCapture("J", null), "the next key press completes the capture");
Check(optEngine.Input.KeyFor(2, "Shoot") == "J" &&
      optEngine.Variables.GetGlobal("Player2 ShootKey").AsText() == "J",
    "the captured key becomes player 2's Shoot binding and is saved to `Player2 ShootKey`");
Check(!optEngine.IsCapturingKey && !optEngine.TryCompleteCapture("K", null),
    "the capture ends after one key");
optEngine.Tick(1);
Check(optEngine.Variables.GetGlobal("Bound").AsNumber() == 1 &&
      optEngine.Variables.GetGlobal("BoundKey").AsText() == "J",
    "`when binding changes` fires with the captured key in `my LastBoundKey`");
optEngine.Input.SetBinding(2, "Shoot", "K");
optEngine.RaisePush(optActor, new PushSignal { Kind = TriggerKind.Message, Name = "reload bindings" });
optEngine.Tick(2);
Check(optEngine.Input.KeyFor(2, "Shoot") == "J",
    "`load bindings` restores what the last save stored");

// After a rebind the old key is dead and the new one works, for that player only.
var rbWorld = new FakeWorld();
var rbOptions = new FakeActor("Options");
var rbP2 = new FakeActor("Player2");
rbWorld.AddActor(rbOptions);
rbWorld.AddActor(rbP2);
var rbEngine = FreshEngine(rbWorld);
rbEngine.SessionStarted();
rbEngine.AddSheet(rbOptions, variantParser.Parse(@"
when me appears
  rebind player 2 Shoot
when message ""rebind sprint"" arrives
  rebind player 2 Sprint"));
rbEngine.AddSheet(rbP2, variantParser.Parse("when Space is pressed\n  add 1 to my Shots"));
rbEngine.Tick(0);
rbEngine.TryCompleteCapture("J", null);
rbEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "J", PlayerA = rbEngine.PlayerForKey("J") });
rbEngine.Tick(1);
rbEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Space", PlayerA = rbEngine.PlayerForKey("Space") });
rbEngine.Tick(2);
Check(rbEngine.Variables.GetLocal(rbP2, "Shots").AsNumber() == 1 && rbEngine.PlayerForKey("J") == 2,
    "after `rebind`, the new key shoots for that player and the old one no longer does");

// A gamepad button can be captured too, and the sheet's held check answers it.
rbEngine.RaisePush(rbOptions, new PushSignal { Kind = TriggerKind.Message, Name = "rebind sprint" });
rbEngine.Tick(3);
Check(rbEngine.TryCompleteCapture(null, "LeftShoulder"), "a gamepad button completes a capture");
Check(rbEngine.Input.ButtonFor(2, "Sprint") == "LeftShoulder",
    "the captured button becomes player 2's Sprint button");
rbWorld.SetGamepadButton(1, "LeftShoulder", true);
Check(rbEngine.IsKeyHeldFor(rbEngine.FindActorSheet("Player2"), "Sprint"),
    "`Sprint is held` answers the captured gamepad button");

// Grammar: the trigger, the condition and the three actions.
Check(ClassifyOne("when binding changes\n  print \"a\"\n").Kind == TriggerKind.BindingChanges,
    "`when binding changes` classifies to BindingChanges");
Check(PlayerCondition("capturing a key").Kind == ConditionKind.Capturing,
    "`capturing a key` parses as a condition");
var rebindProgram = variantParser.Parse("when me appears\n  rebind player 2 Move Forward\n");
Check(rebindProgram.Events[0].Body[0].Statement is RawActionNode rebindRaw &&
      rebindRaw.Words[0].Text == "rebind" && rebindRaw.Words.Count == 5,
    "`rebind player 2 Move Forward` parses as a rebind action with the two-word action");
Check(variantParser.Parse("when me appears\n  save bindings\n").Events[0].Body[0].Statement is RawActionNode saveRaw &&
      saveRaw.Words[1].Text == "bindings",
    "`save bindings` parses as an action");
Check(variantParser.Parse("when me appears\n  load bindings\n").Events[0].Body[0].Statement is RawActionNode loadRaw &&
      loadRaw.Words[1].Text == "bindings",
    "`load bindings` parses as an action");
Check(WordRegistry.All.Any(e => e.Kind == "action" && e.Word == "rebind") &&
      WordRegistry.All.Any(e => e.Kind == "trigger" && e.Word == "when binding changes") &&
      WordRegistry.All.Any(e => e.Kind == "condition" && e.Word == "capturing a key"),
    "the registry documents rebind, `when binding changes` and `capturing a key`");

// A label can show what a player presses: `bind <label> to Player2 ShootKey`.
var bindSettingProgram = variantParser.Parse("bind P2ShootLabel to Player2 ShootKey\n");
Check(bindSettingProgram.Events.Count == 1 &&
      bindSettingProgram.Events[0].Body[0].Statement is SetTextNode bindSettingText &&
      bindSettingText.Target == "P2ShootLabel" &&
      bindSettingText.Value is VariableValue bindSettingValue && bindSettingValue.Name == "Player2 ShootKey",
    "`bind P2ShootLabel to Player2 ShootKey` reads the saved binding");

// The shipped options menu: every row binds a real setting, and every click rebinds one.
var optionsEvents = variantParser.Parse(File.ReadAllText("Source/Game/GameFiles/TK4Options.events"));
var boundSettings = new List<string>();
var rebindTargets = new List<string>();
var rebindPlayers = new List<long>();
foreach (var problemEvent in optionsEvents.Events)
    foreach (var line in problemEvent.Body)
    {
        if (line.Statement is SetTextNode optionText && optionText.Value is VariableValue optionValue &&
            optionValue.Name.Length > "Key".Length && optionValue.Name.EndsWith("Key"))
            boundSettings.Add(optionValue.Name);
        if (line.Statement is RawActionNode optionRaw && optionRaw.Words[0].Text == "rebind")
        {
            rebindPlayers.Add((long)optionRaw.Words[2].Number);
            var actionWordsWritten = new List<string>();
            for (int i = 3; i < optionRaw.Words.Count; i++)
                actionWordsWritten.Add(optionRaw.Words[i].Text);
            rebindTargets.Add(string.Join(" ", actionWordsWritten));
        }
    }
Check(boundSettings.Count == 20 && boundSettings.All(name => defaultInput.HasSetting(name)),
    $"TK4Options.events binds all 20 player settings (got {boundSettings.Count})");
Check(rebindTargets.Count == 20 && rebindTargets.All(action => PlayerInput.Find(action) != null) &&
      rebindPlayers.All(player => player == 1 || player == 2),
    $"TK4Options.events rebinds 20 real actions for players 1 and 2 (got {rebindTargets.Count})");

// Clicking a row on the options menu arms that player's action.
var optMenuWorld = new FakeWorld();
var optMenu = new FakeActor("TK4Options");
optMenuWorld.AddActor(optMenu);
var optMenuEngine = FreshEngine(optMenuWorld);
optMenuEngine.SessionStarted();
optMenuEngine.AddSheet(optMenu, optionsEvents);
optMenuEngine.Tick(0);
Check(optMenuEngine.Input.KeyFor(1, "Move Forward") == "Up Arrow" &&
      optMenuEngine.Input.KeyFor(2, "Shoot") == "Left Ctrl",
    "opening the options menu keeps the default bindings and saves them");
optMenuEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.Clicked, Name = "P1Forward" });
optMenuEngine.Tick(1);
Check(optMenuEngine.IsCapturingKey && optMenuEngine.TryCompleteCapture("K", null) &&
      optMenuEngine.Input.KeyFor(1, "Move Forward") == "K" &&
      optMenuEngine.Variables.GetGlobal("Player1 ForwardKey").AsText() == "K",
    "clicking Move Forward on the options menu rebinds player 1 and saves it");
Check(optMenuEngine.Variables.GetGlobal("Leaving").AsNumber() == 0,
    "the options menu changes scene only once, through its `Leaving` guard");

// ---- Task 16 Part G: level progression & statistics ----

// Grammar: the level triggers, the statistic conditions/values and the actions.
Check(ClassifyOne("when level starts\n  print \"a\"\n").Kind == TriggerKind.SceneStart,
    "`when level starts` is the level start edge (the same signal as `when scene starts`)");
Check(ClassifyOne("when level completes\n  print \"a\"\n").Kind == TriggerKind.LevelComplete,
    "`when level completes` classifies to LevelComplete");
Check(ClassifyOne("when all enemies dead\n  print \"a\"\n").Kind == TriggerKind.AllEnemiesDead,
    "`when all enemies dead` classifies to AllEnemiesDead");
var levelNumberCondition = PlayerCondition("level number is 3");
Check(levelNumberCondition.Kind == ConditionKind.Equal && levelNumberCondition.Name == "LevelNumber",
    "`level number is 3` compares the 1-based level number");
var levelNameCondition = PlayerCondition("level is \"Hospital\"");
Check(levelNameCondition.Kind == ConditionKind.Equal && levelNameCondition.Name == "LevelName",
    "`level is \"Hospital\"` compares the level name");
var killsCondition = PlayerCondition("kills Zombie is 5");
Check(killsCondition.Kind == ConditionKind.Equal && killsCondition.Name == "Kills Zombie",
    "`kills Zombie is 5` reads that type's kill counter");
var accuracyCondition = PlayerCondition("accuracy is lower than 50");
Check(accuracyCondition.Kind == ConditionKind.Lower && accuracyCondition.Name == "Accuracy",
    "`accuracy is lower than 50` compares the hit percentage");

var statReads = parser.Parse(@"when game starts
  set A to kills total
  set B to kills Zombie
  set C to accuracy
  set D to time elapsed
  set E to level number
  set F to level name");
string StatTarget(int index) =>
    ((SetNode)statReads.Events[0].Body[index].Statement).Value is VariableValue statValue ? statValue.Name : "?";
Check(StatTarget(0) == "Kills Total" && StatTarget(1) == "Kills Zombie" && StatTarget(2) == "Accuracy" &&
      StatTarget(3) == "Time Elapsed" && StatTarget(4) == "LevelNumber" && StatTarget(5) == "LevelName",
    "kills total / kills <type> / accuracy / time elapsed / level number / level name read as values");

var killNode = parser.Parse("when me appears\n  add 1 to kills Zombie\n").Events[0].Body[0].Statement;
Check(killNode is AddKillNode killByType && killByType.EnemyType == "Zombie",
    "`add 1 to kills Zombie` parses as a typed kill");
var typedKillNode = parser.Parse("when me appears\n  add 1 to kills my Type\n").Events[0].Body[0].Statement;
Check(typedKillNode is AddKillNode killByVariable && killByVariable.TypeVariable == "Type",
    "`add 1 to kills my Type` reads the type from the enemy");
Check(parser.Parse("when game starts\n  next level\n").Events[0].Body[0].Statement is RawActionNode nextRaw &&
      nextRaw.Words[0].Text == "next" && nextRaw.Words[1].Text == "level",
    "`next level` parses as an action");
Check(parser.Parse("when game starts\n  set level to 2\n").Events[0].Body[0].Statement is RawActionNode setLevelRaw &&
      setLevelRaw.Words[1].Text == "level" && setLevelRaw.Words[3].Number == 2,
    "`set level to 2` parses as a level action, not a variable called level");
Check(parser.Parse("when game starts\n  save stats\n  load stats\n  wipe game variables\n")
        .Events[0].Body[2].Statement is RawActionNode wipeRaw && wipeRaw.Words[0].Text == "wipe",
    "`save stats` / `load stats` / `wipe game variables` parse as actions");
Check(WordRegistry.All.Any(e => e.Kind == "trigger" && e.Word == "when all enemies dead") &&
      WordRegistry.All.Any(e => e.Kind == "action" && e.Word == "next") &&
      WordRegistry.All.Any(e => e.Kind == "action" && e.Word == "set level to <n>") &&
      WordRegistry.All.Any(e => e.Kind == "action" && e.Word == "wipe") &&
      WordRegistry.All.Any(e => e.Kind == "value" && e.Word == "kills total"),
    "the registry documents the level triggers, the statistics and the level actions");

// Five zombie deaths count five kills, for the type and for the run total.
var killsWorld = new FakeWorld();
var killsGame = new FakeActor("Game");
killsWorld.AddActor(killsGame);
var killsEngine = FreshEngine(killsWorld);
killsEngine.AddSheet(killsGame, parser.Parse("when message \"kill\" arrives\n  add 1 to kills Zombie"));
for (int i = 0; i < 5; i++)
{
    killsEngine.RaisePush(killsGame, new PushSignal { Kind = TriggerKind.Message, Name = "kill" });
    killsEngine.Tick(i);
}
Check(killsEngine.Variables.GetGlobal("Kills Zombie").AsNumber() == 5 &&
      killsEngine.Variables.GetGlobal("Kills Total").AsNumber() == 5,
    "five zombie kills read back as `kills Zombie` = 5 and `Kills Total` = 5");

// A generic enemy sheet counts its own type.
var typedWorld = new FakeWorld();
var typedEnemy = new FakeActor("Guard");
typedWorld.AddActor(typedEnemy);
var typedEngine = FreshEngine(typedWorld);
typedEngine.AddSheet(typedEnemy, parser.Parse("when message \"die\" arrives\n  add 1 to kills my Type"));
typedEngine.Variables.SetLocal(typedEnemy, "Type", ValueBox.OfText("Turret"));
typedEngine.RaisePush(typedEnemy, new PushSignal { Kind = TriggerKind.Message, Name = "die" });
typedEngine.Tick(0);
Check(typedEngine.Variables.GetGlobal("Kills Turret").AsNumber() == 1,
    "`add 1 to kills my Type` counts a kill for the type the enemy was given");

// Level start, `next level` and `set level to`.
var levelWorld = new FakeWorld();
var levelGame = new FakeActor("Game");
levelWorld.AddActor(levelGame);
var levelEngine = FreshEngine(levelWorld);
var advanced = new List<string>();
levelEngine.OnLevelAdvance = name => advanced.Add(name);
levelEngine.Levels.SetOrder(new[] { "Level1", "Level2", "Level3" });
levelEngine.AddSheet(levelGame, parser.Parse(@"when level starts
  add 1 to LevelStarts
when level completes
  add 1 to LevelCompletes
when message ""go"" arrives
  next level
when message ""jump"" arrives
  set level to 3"));
levelEngine.SessionStarted();
levelEngine.SceneStarted("Level1");
levelEngine.Tick(0);
Check(levelEngine.Variables.GetGlobal("LevelName").AsText() == "Level1" &&
      levelEngine.Variables.GetGlobal("LevelNumber").AsNumber() == 1,
    "a level start records Level1 as level 1");
Check(levelEngine.Variables.GetGlobal("LevelStarts").AsNumber() == 1,
    "`when level starts` fires on the scene load");
levelEngine.RaisePush(levelGame, new PushSignal { Kind = TriggerKind.Message, Name = "go" });
levelEngine.Tick(1);
Check(levelEngine.Variables.GetGlobal("LevelCompletes").AsNumber() == 1,
    "`next level` raises `when level completes` before the scene changes");
Check(advanced.Count == 1 && advanced[0] == "Level2",
    "`next level` loads the next scene in the level order");
levelEngine.RaisePush(levelGame, new PushSignal { Kind = TriggerKind.Message, Name = "jump" });
levelEngine.Tick(2);
Check(levelEngine.Variables.GetGlobal("LevelNumber").AsNumber() == 3 &&
      levelEngine.Variables.GetGlobal("LevelName").AsText() == "Level3",
    "`set level to 3` records the third level (and its name)");

// Statistics persist across a checkpoint, and `wipe game variables` starts a new run.
var statsWorld = new FakeWorld();
var statsGame = new FakeActor("Game");
statsWorld.AddActor(statsGame);
var statsEngine = FreshEngine(statsWorld);
statsEngine.Levels.SetOrder(new[] { "Level1", "Level2" });
statsEngine.AddSheet(statsGame, parser.Parse(@"when message ""kill"" arrives
  add 1 to kills Zombie
when message ""save"" arrives
  save stats
when message ""load"" arrives
  load stats
when message ""wipe"" arrives
  wipe game variables"));
statsEngine.SceneStarted("Level2");
void StatsMessage(string message, double time)
{
    statsEngine.RaisePush(statsGame, new PushSignal { Kind = TriggerKind.Message, Name = message });
    statsEngine.Tick(time);
}
foreach (int i in new[] { 0, 1, 2 })
    StatsMessage("kill", i);
StatsMessage("save", 3);
StatsMessage("kill", 4);
StatsMessage("kill", 5);
Check(statsEngine.Variables.GetGlobal("Kills Zombie").AsNumber() == 5,
    "two more kills after `save stats` read back as 5");
StatsMessage("load", 6);
Check(statsEngine.Variables.GetGlobal("Kills Zombie").AsNumber() == 3 &&
      statsEngine.Variables.GetGlobal("Kills Total").AsNumber() == 3,
    "`load stats` restores the saved kill counters");
StatsMessage("wipe", 7);
Check(statsEngine.Variables.GetGlobal("Kills Zombie").AsNumber() == 0 &&
      statsEngine.Variables.GetGlobal("LevelNumber").AsNumber() == 2,
    "`wipe game variables` clears the run's counters but keeps the current level");

// A player's shot and a landed hit drive `accuracy`; `time elapsed` counts the level.
var aimWorld = new FakeWorld();
var aimPlayer = new FakeActor("Player");
var aimEnemy = new FakeActor("Zombie");
aimWorld.AddActor(aimPlayer);
aimWorld.AddActor(aimEnemy);
var aimEngine = FreshEngine(aimWorld);
aimEngine.AddSheet(aimPlayer, parser.Parse("when Space is pressed\n  spawn Bullet at me offset 30"));
aimEngine.AddSheet(aimEnemy, parser.Parse("when message \"damage\" arrives\n  set my LastDmg to other's Damage"));
aimEngine.Variables.SetLocal(aimEnemy, "Type", ValueBox.OfText("Zombie"));
aimEngine.Variables.SetLocal(aimEnemy, "health", ValueBox.OfNumber(10));
aimEngine.SceneStarted("Level1");
aimEngine.Tick(0);
aimEngine.RaisePushAll(new PushSignal
{
    Kind = TriggerKind.KeyPressed,
    Name = "Space",
    PlayerA = aimEngine.PlayerForKey("Space"),
});
aimEngine.Tick(1);
Check(aimEngine.Variables.GetGlobal("Shots").AsNumber() == 1,
    "a player's `spawn Bullet` counts as a shot");
aimEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "damage", Other = aimPlayer }, "Zombie");
aimEngine.Tick(2);
Check(aimEngine.Variables.GetGlobal("Hits").AsNumber() == 1 &&
      Math.Abs(aimEngine.Variables.GetGlobal("Accuracy").AsNumber() - 100) < 1e-6,
    "a landed `\"damage\"` on an enemy counts as a hit (one shot, one hit → 100%)");
Check(Math.Abs(aimEngine.Variables.GetGlobal("Time Elapsed").AsNumber() - 2) < 1e-6,
    "`time elapsed` counts the seconds since this level started");

// `when all enemies dead` fires once, and only for a level that had enemies.
var clearWorld = new FakeWorld();
var clearGame = new FakeActor("Game");
var clearZombieA = new FakeActor("ZombieA");
var clearZombieB = new FakeActor("ZombieB");
clearWorld.AddActor(clearGame);
clearWorld.AddActor(clearZombieA);
clearWorld.AddActor(clearZombieB);
var clearEngine = FreshEngine(clearWorld);
clearEngine.AddSheet(clearGame, parser.Parse("when all enemies dead\n  add 1 to Clears"));
clearEngine.AddSheet(clearZombieA, parser.Parse("when me appears\n  set my mode to \"patrol\""));
clearEngine.AddSheet(clearZombieB, parser.Parse("when me appears\n  set my mode to \"patrol\""));
clearEngine.SceneStarted("Level1");
clearEngine.Tick(0);
Check(clearEngine.Variables.GetGlobal("Clears").AsNumber() == 0,
    "a level with no enemies is not a cleared level");
clearEngine.Variables.SetLocal(clearZombieA, "Type", ValueBox.OfText("Zombie"));
clearEngine.Variables.SetLocal(clearZombieA, "health", ValueBox.OfNumber(50));
clearEngine.Variables.SetLocal(clearZombieB, "Type", ValueBox.OfText("Zombie"));
clearEngine.Variables.SetLocal(clearZombieB, "health", ValueBox.OfNumber(50));
clearEngine.Tick(1);
Check(clearEngine.Variables.GetGlobal("Clears").AsNumber() == 0,
    "a living enemy keeps the level open");
clearEngine.Variables.SetLocal(clearZombieA, "health", ValueBox.OfNumber(0));
clearEngine.Tick(2);
Check(clearEngine.Variables.GetGlobal("Clears").AsNumber() == 0,
    "the level stays open while one enemy lives");
clearEngine.Variables.SetLocal(clearZombieB, "health", ValueBox.OfNumber(0));
clearEngine.Tick(3);
clearEngine.Tick(4);
Check(clearEngine.Variables.GetGlobal("Clears").AsNumber() == 1,
    "`when all enemies dead` fires once when the last enemy dies");

// The shipped sheets carry the wiring.
var shippedGameLevels = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Game.events"));
bool gameClearsLevel = false, gameAdvancesLevel = false;
foreach (var shippedEvent in shippedGameLevels.Events)
{
    if (TriggerClassifier.Classify(shippedEvent).Kind == TriggerKind.AllEnemiesDead)
        gameClearsLevel = true;
    foreach (var shippedLine in shippedEvent.Body)
        if (shippedLine.Statement is RawActionNode shippedRaw && shippedRaw.Words.Count >= 1 &&
            shippedRaw.Words[0].Text == "next")
            gameAdvancesLevel = true;
}
Check(gameClearsLevel && gameAdvancesLevel,
    "Game.events clears a level: `when all enemies dead` -> \"Level complete!\" -> `next level`");
var shippedZombieKills = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Zombie.events"));
bool zombieCountsKill = false;
foreach (var shippedEvent in shippedZombieKills.Events)
    foreach (var shippedLine in shippedEvent.Body)
        if (shippedLine.Statement is AddKillNode shippedKill && shippedKill.EnemyType == "Zombie")
            zombieCountsKill = true;
Check(zombieCountsKill, "Zombie.events counts its kills with `add 1 to kills Zombie`");
    }
}
