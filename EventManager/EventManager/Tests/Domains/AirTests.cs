using Game;
using System.Text;
using System.Text.Json;

// Flight altitude, air paths, lift-off, air targeting and the shipped air content.
partial class Program
{
    static void RunAirTests()
    {
// ------------------------------------------------------------------
// Task 28 Part A: flight altitude (`my Altitude`)
// ------------------------------------------------------------------

var altVars = new EventVariables();
var altUnit = new FakeActor("Observer");
Check(Altitude.Of(altVars, altUnit) == 0,
    "a unit that never wrote an altitude is on the ground");
altVars.SetLocal(altUnit, "altitude", ValueBox.OfNumber(120));
Check(Math.Abs(Altitude.Of(altVars, altUnit) - 120) < 1e-9 && Altitude.IsAirborne(altVars, altUnit),
    "`my altitude` reads as the flying height");
var altUnit2 = new FakeActor("Wraith");
altVars.SetLocal(altUnit2, "Altitude", ValueBox.OfNumber(80));
Check(Math.Abs(Altitude.Of(altVars, altUnit2) - 80) < 1e-9,
    "`my Altitude` and `my altitude` are one value");
altVars.SetLocal(altUnit2, "Altitude", ValueBox.OfNumber(-5));
Check(Altitude.Of(altVars, altUnit2) == 0, "a negative altitude reads as the ground");
Check(Math.Abs(Altitude.GroundY(125, 120) - 5) < 1e-9 && Math.Abs(Altitude.PinY(5, 120) - 125) < 1e-9,
    "ground Y and pinned Y convert both ways");
Check(Altitude.IsVariableName("Altitude") && Altitude.IsVariableName("altitude") &&
      !Altitude.IsVariableName("Altitudes"),
    "both spellings name the altitude variable");

var altWorld = new FakeWorld();
var altActor = new FakeActor("Observer");
altWorld.AddActor(altActor);
var altEngine = FreshEngine(altWorld);
altEngine.AddSheet(altActor, parser.Parse(@"
when me appears
  set my altitude to 120
  set my ReadBack to my Altitude
when W is pressed
  my Altitude is higher than 0
  set Flying to Flying + 1"));
altEngine.Tick(0);
Check(Math.Abs(altEngine.Variables.GetLocal(altActor, "ReadBack").AsNumber() - 120) < 1e-9,
    "`my Altitude` reads 120 after the sheet wrote `my altitude`");
altEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "W" });
altEngine.Tick(1);
Check(altEngine.Variables.GetGlobal("Flying").AsNumber() == 1,
    "`my Altitude is higher than 0` gates the event that follows it");

// ------------------------------------------------------------------
// Task 28 Part B: air path (`fly to`, no NavMesh, no path blocked)
// ------------------------------------------------------------------

var airPathVars = new EventVariables();
var airPathUnit = new FakeActor("Observer");
Check(!AirPath.IsFlying(airPathVars, airPathUnit) && AirPath.ReportsBlocked(airPathVars, airPathUnit),
    "a land unit with no altitude walks the NavMesh and can report a blocked path");
airPathVars.SetLocal(airPathUnit, "UnitType", ValueBox.OfText("air"));
Check(AirPath.IsFlying(airPathVars, airPathUnit) && !AirPath.ReportsBlocked(airPathVars, airPathUnit),
    "`my unit type` air flies a direct route and never reports `when path blocked`");
var airPathLifted = new FakeActor("Barracks");
airPathVars.SetLocal(airPathLifted, "Altitude", ValueBox.OfNumber(90));
Check(AirPath.IsFlying(airPathVars, airPathLifted),
    "a land building that lifted off is airborne because it holds an altitude");
var airPathGrounded = new FakeActor("Depot");
airPathVars.SetLocal(airPathGrounded, "Altitude", ValueBox.OfNumber(0));
Check(!AirPath.IsFlying(airPathVars, airPathGrounded),
    "a building that wrote altitude 0 is on the ground again");

Check(Math.Abs(AirPath.ChaseAltitude(120, 200, true) - 200) < 1e-9 &&
      Math.Abs(AirPath.ChaseAltitude(120, 0, true) - 120) < 1e-9 &&
      Math.Abs(AirPath.ChaseAltitude(120, 60, false) - 120) < 1e-9,
    "a flyer copies a flying target's height and keeps its own over a grounded one");
var airChaseVars = new EventVariables();
var airChaser = new FakeActor("Scout");
var airChaseTarget = new FakeActor("Bomber");
airChaseVars.SetLocal(airChaseTarget, "Altitude", ValueBox.OfNumber(150));
Check(Math.Abs(AirPath.ChaseAltitudeFor(airChaseVars, airChaser, airChaseTarget) - 150) < 1e-9,
    "ChaseAltitudeFor reads the target's own altitude");
airChaseVars.SetLocal(airChaseTarget, "unit type", ValueBox.OfText("air"));
airChaseVars.SetLocal(airChaseTarget, "Altitude", ValueBox.OfNumber(0));
Check(AirPath.ChaseAltitudeFor(airChaseVars, airChaser, airChaseTarget) == 0,
    "a grounded target leaves the chaser at 0");

var airFlySpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  fly to LZ at 120"), null);
Check(airFlySpec.Verb == ActionVerb.Fly && airFlySpec.Thing == "LZ" && airFlySpec.HasNumber &&
      Math.Abs(airFlySpec.Number - 120) < 1e-9,
    "`fly to LZ at 120` parses the spot and the height");

var airFlyValueSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  fly to there at my CruiseHeight"), null);
Check(airFlyValueSpec.Verb == ActionVerb.Fly && airFlyValueSpec.Thing == "there" &&
      !airFlyValueSpec.HasNumber && airFlyValueSpec.AmountNode != null,
    "`fly to there at my CruiseHeight` takes a value for the height");

actionHint = "";
var airFlyBroken = ActionWords.Parse(LooseWords("fly", "to", "LZ"), GrabHint);
Check(airFlyBroken.Verb == ActionVerb.Unknown && actionHint.Contains("fly"),
    "a `fly` line without a height explains the shape");
Check(WordRegistry.All.Any(e => e.Word == "fly" && e.Example == "fly to LZ at 120"),
    "the registry documents `fly to ... at ...`");

// ------------------------------------------------------------------
// Task 28 Part C: lift-off and landing (buildings)
// ------------------------------------------------------------------

var liftVars = new EventVariables();
Check(Math.Abs(LiftOffManager.ResolveHeight(liftVars, 120) - 120) < 1e-9,
    "the height on the lift-off line wins");
Check(Math.Abs(LiftOffManager.ResolveHeight(liftVars, 0) - LiftOffManager.DefaultHeight) < 1e-9,
    "a building with no authored height rises to the default");
liftVars.SetGlobal("LiftOffHeight", ValueBox.OfNumber(90));
Check(Math.Abs(LiftOffManager.ResolveHeight(liftVars, 0) - 90) < 1e-9,
    "LiftOffHeight overrides the default rise");

var liftWorld = new FakeWorld();
var liftBarracks = new FakeActor("Barracks");
liftWorld.AddActor(liftBarracks);
var liftEngine = FreshEngine(liftWorld);
var liftManager = liftEngine.LiftOff;
liftEngine.Construction.RegisterPlaced(liftBarracks, "Barracks", liftEngine.Variables);
Check(liftEngine.Construction.TryReserveCells(liftBarracks, "Barracks", liftEngine.Variables, 0, 0, 64) &&
      liftEngine.Construction.OwnsCells(liftBarracks),
    "a placed building reserves its grid footprint");
Check(liftEngine.Construction.CanReserveCells(liftBarracks, "Barracks", liftEngine.Variables, 320, 0, 64),
    "CanReserveCells is a dry run for a free footprint");

liftEngine.AddSheet(liftBarracks, parser.Parse(@"
when Barracks lifts off
  add 1 to Lifted
when Barracks lands
  add 1 to Landed
when path blocked
  add 1 to LandingBlocked"));

Check(liftManager.TryLift(liftEngine.Variables, liftEngine, liftBarracks, "Barracks", 120, true),
    "lift off raises a placed building");
Check(liftManager.IsFlying(liftBarracks) &&
      Math.Abs(Altitude.Of(liftEngine.Variables, liftBarracks) - 120) < 1e-9,
    "lifting writes `my Altitude`, which Part A pins");
Check(!liftEngine.Construction.OwnsCells(liftBarracks),
    "a flying building frees its build-grid footprint");
Check(!liftManager.TryLift(liftEngine.Variables, liftEngine, liftBarracks, "Barracks", 120, true),
    "a building that is already up cannot lift off twice");
liftEngine.Tick(0);
Check(liftEngine.Variables.GetGlobal("Lifted").AsNumber() == 1,
    "`when Barracks lifts off` fires on the lift");

liftEngine.Production.Enqueue(liftEngine.Variables, liftEngine, liftBarracks, "Barracks", "Marine");
liftEngine.Production.Tick(liftEngine, 1);
liftEngine.Production.Tick(liftEngine, 2);
double pausedAt = liftEngine.Production.RemainingOf(liftBarracks);
liftEngine.Production.Tick(liftEngine, 9);
Check(Math.Abs(liftEngine.Production.RemainingOf(liftBarracks) - pausedAt) < 1e-9 &&
      Math.Abs(pausedAt - ProductionManager.DefaultBuildTime) < 1e-9,
    "a lifted building's training queue keeps its remaining time and does not advance");
Check(liftEngine.Production.IsPaused(liftBarracks) && liftEngine.Research.IsPaused(liftBarracks),
    "lifting pauses both the production and research queues");

Check(liftManager.TryLand(liftEngine.Variables, liftEngine, liftBarracks, groundPassable: false, gridFree: true)
        == LandResult.GroundRefused && liftManager.IsFlying(liftBarracks),
    "a landing on ground its own type cannot cross is refused and the building stays up");
liftEngine.Tick(3);
Check(liftEngine.Variables.GetGlobal("LandingBlocked").AsNumber() == 1,
    "a refused landing reports `when path blocked` with the name land");

var liftDepot = new FakeActor("Depot");
liftEngine.Construction.TryReserveCells(liftDepot, "Depot", liftEngine.Variables, 0, 0, 64);
Check(liftManager.TryLand(liftEngine.Variables, liftEngine, liftBarracks, groundPassable: true, gridFree: false)
        == LandResult.GridRefused && liftManager.IsFlying(liftBarracks),
    "a landing on a footprint another building took is refused");
liftEngine.Construction.ReleaseCells(liftDepot);
Check(liftEngine.Construction.CanReserveCells(liftBarracks, "Barracks", liftEngine.Variables, 0, 0, 64),
    "the freed footprint can be reserved again");

// A building raised by `fly to … at …` never lifted off, so it still holds its grid cells.
// Landing it must not read its own footprint as somebody else's (GridRefused).
var keptWorld = new FakeWorld();
var keptBarracks = new FakeActor("Barracks");
keptWorld.AddActor(keptBarracks);
var keptEngine = FreshEngine(keptWorld);
keptEngine.Construction.RegisterPlaced(keptBarracks, "Barracks", keptEngine.Variables);
Check(keptEngine.Construction.TryReserveCells(keptBarracks, "Barracks", keptEngine.Variables, 0, 0, 64),
    "a building that flies without lifting off keeps its grid cells");
keptEngine.Variables.SetLocal(keptBarracks, Altitude.Variable, ValueBox.OfNumber(150));
Check(keptEngine.Construction.CanReserveCells(keptBarracks, "Barracks", keptEngine.Variables, 0, 0, 64),
    "a building's own cells count as free in the reservation dry run");
Check(keptEngine.LiftOff.TryLand(keptEngine.Variables, keptEngine, keptBarracks, groundPassable: true,
            gridFree: keptEngine.Construction.CanReserveCells(keptBarracks, "Barracks", keptEngine.Variables, 0, 0, 64))
        == LandResult.Landed &&
      keptEngine.Construction.OwnsCells(keptBarracks),
    "a building that kept its grid cells can land on them");
var keptOther = new FakeActor("Turret");
Check(!keptEngine.Construction.CanReserveCells(keptOther, "Turret", keptEngine.Variables, 0, 0, 64),
    "another building still cannot claim a footprint those cells belong to");

// A 2x2 building that kept its cells: the landing dry run has to clear the whole footprint,
// not just the anchor cell, and re-reserving takes all four cells back.
var wideKeptWorld = new FakeWorld();
var wideKeptBarracks = new FakeActor("Barracks");
wideKeptWorld.AddActor(wideKeptBarracks);
var wideKept = FreshEngine(wideKeptWorld);
wideKept.Variables.SetGlobal("BarracksGridWidth", ValueBox.OfNumber(2));
wideKept.Variables.SetGlobal("BarracksGridDepth", ValueBox.OfNumber(2));
wideKept.Construction.RegisterPlaced(wideKeptBarracks, "Barracks", wideKept.Variables);
Check(wideKept.Construction.TryReserveCells(wideKeptBarracks, "Barracks", wideKept.Variables, 0, 0, 64),
    "a 2x2 building that flies without lifting off keeps its whole footprint");
wideKept.Variables.SetLocal(wideKeptBarracks, Altitude.Variable, ValueBox.OfNumber(150));
Check(wideKept.LiftOff.TryLand(wideKept.Variables, wideKept, wideKeptBarracks, groundPassable: true,
            gridFree: wideKept.Construction.CanReserveCells(wideKeptBarracks, "Barracks", wideKept.Variables, 0, 0, 64))
        == LandResult.Landed,
    "a 2x2 building that kept its cells can land on them whole");
Check(wideKept.Construction.TryReserveCells(wideKeptBarracks, "Barracks", wideKept.Variables, 0, 0, 64),
    "landing re-reserves the whole 2x2 footprint");
var wideIntruder = new FakeActor("Turret");
Check(!wideKept.Construction.CanReserveCells(wideIntruder, "Turret", wideKept.Variables, 64, 64, 64) &&
      !wideKept.Construction.CanReserveCells(wideIntruder, "Turret", wideKept.Variables, 0, 64, 64) &&
      !wideKept.Construction.CanReserveCells(wideIntruder, "Turret", wideKept.Variables, 64, 0, 64),
    "all four cells of the landed 2x2 footprint are taken");

Check(liftManager.TryLand(liftEngine.Variables, liftEngine, liftBarracks, groundPassable: true, gridFree: true)
        == LandResult.Landed,
    "land puts the building down");
Check(!liftManager.IsFlying(liftBarracks) && Altitude.Of(liftEngine.Variables, liftBarracks) == 0 &&
      !liftEngine.Production.IsPaused(liftBarracks) && !liftEngine.Research.IsPaused(liftBarracks),
    "landing clears the altitude and resumes the paused queues");
liftEngine.Tick(4);
Check(liftEngine.Variables.GetGlobal("Landed").AsNumber() == 1,
    "`when Barracks lands` fires on the landing");
liftEngine.Production.Tick(liftEngine, 10);
Check(liftEngine.Production.RemainingOf(liftBarracks) < pausedAt,
    "the resumed queue starts advancing again");
Check(liftManager.TryLand(liftEngine.Variables, liftEngine, liftBarracks, true, true) == LandResult.NotFlying,
    "landing a building that is already down is refused");

var liftTriggerDesc = TriggerClassifier.Classify(parser.Parse("when Barracks lifts off\n  set Lifted to 1\n").Events[0]);
Check(liftTriggerDesc.Kind == TriggerKind.LiftOff && liftTriggerDesc.RequireName == "Barracks",
    "`when Barracks lifts off` classifies to LiftOff with the building name");
var meLiftDesc = TriggerClassifier.Classify(parser.Parse("when me lifts off\n  set Lifted to 1\n").Events[0]);
Check(meLiftDesc.Kind == TriggerKind.LiftOff && meLiftDesc.RequireName == "me",
    "`when me lifts off` belongs to the building's own sheet");
var bareLiftDesc = TriggerClassifier.Classify(parser.Parse("when lift off\n  set Lifted to 1\n").Events[0]);
Check(bareLiftDesc.Kind == TriggerKind.LiftOff && bareLiftDesc.RequireName.Length == 0,
    "bare `when lift off` listens to any building");
var landsDesc = TriggerClassifier.Classify(parser.Parse("when me lands\n  set Landed to 1\n").Events[0]);
Check(landsDesc.Kind == TriggerKind.Lands && landsDesc.RequireName == "me",
    "`when me lands` classifies to Lands");
var bareLandDesc = TriggerClassifier.Classify(parser.Parse("when land\n  set Landed to 1\n").Events[0]);
Check(bareLandDesc.Kind == TriggerKind.Lands && bareLandDesc.RequireName.Length == 0,
    "bare `when land` listens to any building");

var liftOffSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  lift off"), null);
Check(liftOffSpec.Verb == ActionVerb.LiftOff, "`lift off` parses as the LiftOff action");
var landActionSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  land"), null);
Check(landActionSpec.Verb == ActionVerb.Land, "`land` parses as the Land action");
actionHint = "";
var liftBrokenSpec = ActionWords.Parse(LooseWords("lift", "up"), GrabHint);
Check(liftBrokenSpec.Verb == ActionVerb.Unknown && actionHint.Contains("lift"),
    "a bent `lift` line explains the shape");
Check(WordRegistry.All.Any(e => e.Word == "lift" && e.Example == "lift off") &&
      WordRegistry.All.Any(e => e.Word == "land" && e.Example == "land") &&
      WordRegistry.All.Any(e => e.Word == "when <building> lifts off") &&
      WordRegistry.All.Any(e => e.Word == "when <building> lands"),
    "the registry documents lift-off and landing");

var liftCondWorld = new FakeWorld();
var skyBarracks = new FakeActor("SkyBarracks");
liftCondWorld.AddActor(skyBarracks);
var liftCondEngine = FreshEngine(liftCondWorld);
liftCondEngine.AddSheet(skyBarracks, parser.Parse(@"
when me appears
  set my Altitude to 120
when W is pressed
  me is airborne
  set AirborneGate to AirborneGate + 1
when E is pressed
  me is on ground
  set GroundGate to GroundGate + 1"));
liftCondEngine.Tick(0);
liftCondEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "W" });
liftCondEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "E" });
liftCondEngine.Tick(1);
Check(liftCondEngine.Variables.GetGlobal("AirborneGate").AsNumber() == 1 &&
      liftCondEngine.Variables.GetGlobal("GroundGate").AsNumber() == 0,
    "`me is airborne` is true for a building holding an altitude, and `me is on ground` is not");

// ------------------------------------------------------------------
// Task 28 Part D: air targeting gate
// ------------------------------------------------------------------

var targetTypeCond = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  target is air").Events[0].Body[0].Words);
Check(targetTypeCond.Kind == ConditionKind.TargetTypeIs && targetTypeCond.Name == UnitTypes.Air,
    "`target is air` parses to TargetTypeIs");
var targetGroundCond = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  target is ground").Events[0].Body[0].Words);
Check(targetGroundCond.Kind == ConditionKind.TargetTypeIs && targetGroundCond.Name == UnitTypes.Land,
    "`target is ground` reads the land unit type");
Check(Conditions.Parse(parser.Parse("when every 1 seconds\n  target is shiny").Events[0].Body[0].Words).Kind
        != ConditionKind.TargetTypeIs,
    "`target is <something else>` is not a unit type check");
var canAttackAirCond = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me can attack air").Events[0].Body[0].Words);
Check(canAttackAirCond.Kind == ConditionKind.CanAttackType && canAttackAirCond.Name == UnitTypes.Air,
    "`me can attack air` parses to CanAttackType instead of the actor matchup check");
var canAttackGroundCond = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me can attack ground").Events[0].Body[0].Words);
Check(canAttackGroundCond.Kind == ConditionKind.CanAttackType &&
      canAttackGroundCond.Name == UnitTypes.Land,
    "`me can attack ground` is the land type");
Check(Conditions.Parse(parser.Parse("when every 1 seconds\n  me can attack other").Events[0].Body[0].Words).Kind
        == ConditionKind.CanAttackTarget,
    "`me can attack other` still names an actor");

var airGateWorld = new FakeWorld();
var gateMarine = new FakeActor("Marine");
var gateBomber = new FakeActor("Bomber");
var gateRaider = new FakeActor("Raider");
airGateWorld.AddActor(gateMarine);
airGateWorld.AddActor(gateBomber);
airGateWorld.AddActor(gateRaider);
var airGate = FreshEngine(airGateWorld);
airGate.Variables.SetLocal(gateBomber, "unit type", ValueBox.OfText("air"));
EventContext AirGateContext(object me, object other = null) => new EventContext
{
    Variables = airGate.Variables,
    World = airGateWorld,
    Me = me,
    Other = other,
    Runtime = airGate,
};
airGate.Orders.StartOrder(airGate.Variables, airGate, gateMarine,
    new UnitOrder { Kind = UnitOrderKind.Attack, Name = "attack", Target = gateBomber, TargetName = "Bomber" });
Check(Conditions.Evaluate(targetTypeCond, AirGateContext(gateMarine)),
    "`target is air` reads the unit's current order target");
var targetLandCond = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  target is land").Events[0].Body[0].Words);
Check(!Conditions.Evaluate(targetLandCond, AirGateContext(gateMarine)),
    "`target is land` is false for an air order target");
var idleScout = new FakeActor("Scout");
airGateWorld.AddActor(idleScout);
Check(!airGate.Orders.HasOrders(idleScout) &&
      Conditions.Evaluate(targetTypeCond, AirGateContext(idleScout, gateBomber)),
    "`target is air` falls back to `other` for a unit with no order");
Check(!Conditions.Evaluate(targetTypeCond, AirGateContext(idleScout)),
    "`target is air` is false with neither an order target nor `other`");

Check(!Conditions.Evaluate(canAttackAirCond, AirGateContext(gateMarine)) &&
      Conditions.Evaluate(canAttackGroundCond, AirGateContext(gateMarine)),
    "a land unit cannot attack air but can attack ground");
airGate.Variables.SetLocal(gateBomber, "unit type", ValueBox.OfText("air"));
Check(Conditions.Evaluate(canAttackAirCond, AirGateContext(gateBomber)),
    "an air unit can attack air, as the default table says");

var canAttackPronounCond = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me can attack target").Events[0].Body[0].Words);
Check(canAttackPronounCond.Kind == ConditionKind.CanAttackTarget &&
      !Conditions.Evaluate(canAttackPronounCond, AirGateContext(gateMarine)) &&
      Conditions.Evaluate(canAttackPronounCond, AirGateContext(gateBomber, gateMarine)),
    "`me can attack target` resolves the pronoun to the order target, then `other`");

Check(AirTargeting.Canonical("Ground") == UnitTypes.Land && AirTargeting.Canonical("Air") == UnitTypes.Air &&
      AirTargeting.Canonical("swimming") == null,
    "`ground` is the only extra spelling the type words take");
Check((AirTargeting.Refusal(AirGateContext(gateMarine), gateBomber) ?? "").Contains("LandCanAttackAir"),
    "the refusal names the matchup global that would allow the pair");
Check(AirTargeting.Refusal(AirGateContext(gateMarine), gateRaider) == null,
    "a pair the table allows is not refused");
Check(AirTargeting.Refusal(AirGateContext(gateMarine), null) == null,
    "a point order with no actor target is never refused");

// A building lifted with `lift off` (Task 28 Part C) is still a land-type unit, but it is
// holding an altitude: it is in the sky, not standing where a ground army can reach it.
var skyTower = new FakeActor("SkyTower");
airGateWorld.AddActor(skyTower);
airGate.Variables.SetLocal(skyTower, Altitude.Variable, ValueBox.OfNumber(120));
Check(UnitTypes.TypeOf(airGate.Variables, skyTower) == UnitTypes.Land &&
      AirTargeting.EffectiveTypeOf(airGate.Variables, skyTower) == UnitTypes.Air,
    "a lifted building counts as air for the gate even though its unit type is land");
var skySiege = new FakeActor("Siege");
airGateWorld.AddActor(skySiege);
airGate.Orders.StartOrder(airGate.Variables, airGate, skySiege,
    new UnitOrder { Kind = UnitOrderKind.Attack, Name = "attack", Target = skyTower, TargetName = "SkyTower" });
Check(Conditions.Evaluate(targetTypeCond, AirGateContext(skySiege)),
    "`target is air` is true for a lifted building under attack");
Check((AirTargeting.Refusal(AirGateContext(skySiege), skyTower) ?? "").Contains("LandCanAttackAir"),
    "a ground unit's `attack` on a lifted building is refused by the same row");
Check(Conditions.Evaluate(canAttackAirCond, AirGateContext(skyTower)),
    "a lifted building can itself attack air, as an air unit does");
var canAttackSkyCond = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me can attack other").Events[0].Body[0].Words);
Check(!Conditions.Evaluate(canAttackSkyCond, AirGateContext(skySiege, skyTower)),
    "`me can attack other` agrees: a lifted building is out of a ground unit's reach");
airGate.Variables.SetLocal(skyTower, Altitude.Variable, ValueBox.OfNumber(0));
Check(AirTargeting.EffectiveTypeOf(airGate.Variables, skyTower) == UnitTypes.Land &&
      AirTargeting.Refusal(AirGateContext(skySiege), skyTower) == null,
    "landing the building returns it to a land target");

airGate.Variables.SetGlobal(Matchups.VariableFor(UnitTypes.Land, UnitTypes.Air), ValueBox.OfBoolean(true));
Check(Conditions.Evaluate(canAttackAirCond, AirGateContext(gateMarine)) &&
      AirTargeting.Refusal(AirGateContext(gateMarine), gateBomber) == null,
    "`LandCanAttackAir` opens the gate for both the condition and the order");

Check(WordRegistry.All.Any(e => e.Word == "target is air") &&
      WordRegistry.All.Any(e => e.Word == "me can attack air"),
    "the registry documents the air target gate");

// ------------------------------------------------------------------
// Task 28 Part E: the shipped air content (Observer + flying Barracks)
// ------------------------------------------------------------------

var observerFile = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Observer.events"));
Check(observerFile.Events.Count >= 5,
    $"Observer.events parses into its events (got {observerFile.Events.Count})");
var observerSpecs = SpecsOf(observerFile);
Check(observerSpecs.Any(s => s.Verb == ActionVerb.Fly && s.Thing == "there" && s.AmountNode != null) &&
      observerSpecs.Any(s => s.Verb == ActionVerb.Land),
    "Observer flies at its own cruise height and lands with the Part B/C words");

var observerWorld = new FakeWorld();
var observerUnit = new FakeActor("Observer");
observerWorld.AddActor(observerUnit);
var observerEngine = FreshEngine(observerWorld);
observerEngine.AddSheet(observerUnit, observerFile);
observerEngine.Tick(0);
Check(UnitTypes.TypeOf(observerEngine.Variables, observerUnit) == UnitTypes.Air,
    "Observer spawns as an `air` unit");
Check(Math.Abs(Altitude.Of(observerEngine.Variables, observerUnit) - 140) < 1e-9 &&
      AirPath.IsFlying(observerEngine.Variables, observerUnit),
    "Observer spawns hovering at its CruiseHeight (140)");

var observerContext = new EventContext
{
    Variables = observerEngine.Variables,
    World = observerWorld,
    Me = observerUnit,
    Runtime = observerEngine,
};
Check(AirTargeting.CanAttackType(observerContext, "air"),
    "Observer is the anti-air half of the walkthrough: an air attacker engages aircraft");
var observerMarine = new FakeActor("Marine");
observerWorld.AddActor(observerMarine);
var marineContext = new EventContext
{
    Variables = observerEngine.Variables,
    World = observerWorld,
    Me = observerMarine,
    Runtime = observerEngine,
};
Check((AirTargeting.Refusal(marineContext, observerUnit) ?? "").Contains("LandCanAttackAir"),
    "a Marine's `attack` on the Observer is refused by the default table");

var untouchedUnit = new FakeActor("Rifleman");
observerWorld.AddActor(untouchedUnit);
Check(!AirPath.IsFlying(observerEngine.Variables, untouchedUnit) &&
      !Altitude.IsAirborne(observerEngine.Variables, untouchedUnit) &&
      AirTargeting.EffectiveTypeOf(observerEngine.Variables, untouchedUnit) == UnitTypes.Land,
    "a unit that writes none of the new words is still a plain ground unit");

Check(barracksSpecs.Any(s => s.Verb == ActionVerb.LiftOff) &&
      barracksSpecs.Any(s => s.Verb == ActionVerb.Land),
    "Barracks lifts off and lands with the Part C words");

Console.WriteLine();
    }
}
