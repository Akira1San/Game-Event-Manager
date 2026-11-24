using Game;
using System.Text;
using System.Text.Json;

// RTS range, unit types, terrain, attack matchups, formations and camera.
partial class Program
{
    static void RunRtsCombatTests()
    {
// ------------------------------------------------------------------
// Task 21 Part A: attack range (`me is in range of <target>`)
// ------------------------------------------------------------------

var inRangeCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me is in range of Enemy").Events[0].Body[0].Words);
Check(inRangeCondition.Kind == ConditionKind.InRangeOf && inRangeCondition.Thing == "Enemy",
      "`me is in range of Enemy` parses to InRangeOf");

var rangeWorld = new FakeWorld();
var rangeUnit = new FakeActor("Marine");
var rangeEnemy = new FakeActor("Enemy");
rangeWorld.AddActor(rangeUnit);
rangeWorld.AddActor(rangeEnemy);
rangeWorld.SetDistance(rangeUnit, rangeEnemy, 40);
var rangeEngine = FreshEngine(rangeWorld);
rangeEngine.AddSheet(rangeUnit, parser.Parse("# placeholder\n"));
rangeEngine.AddSheet(rangeEnemy, parser.Parse("# placeholder\n"));
var rangeContext = new EventContext
{
    Variables = rangeEngine.Variables,
    World = rangeWorld,
    Me = rangeUnit,
    Runtime = rangeEngine,
};
Check(Conditions.Evaluate(inRangeCondition, rangeContext),
      "a unit that never wrote `my attack range` still reaches a target 40 away (default 50)");
rangeEngine.Variables.SetLocal(rangeUnit, "attack range", ValueBox.OfNumber(80));
rangeWorld.SetDistance(rangeUnit, rangeEnemy, 60);
Check(Conditions.Evaluate(inRangeCondition, rangeContext),
      "`my attack range` 80 reaches a target 60 away");
rangeWorld.SetDistance(rangeUnit, rangeEnemy, 120);
Check(!Conditions.Evaluate(inRangeCondition, rangeContext),
      "a target beyond `my attack range` reads out of range");

// The range is written and read by the language, not just by the manager.
var rangeSetWorld = new FakeWorld();
var rangeSetUnit = new FakeActor("Marine");
var rangeSetEnemy = new FakeActor("Enemy");
rangeSetWorld.AddActor(rangeSetUnit);
rangeSetWorld.AddActor(rangeSetEnemy);
rangeSetWorld.SetDistance(rangeSetUnit, rangeSetEnemy, 100);
var rangeSetEngine = FreshEngine(rangeSetWorld);
rangeSetEngine.AddSheet(rangeSetUnit, parser.Parse("when me appears\n  set my attack range to 120"));
rangeSetEngine.AddSheet(rangeSetEnemy, parser.Parse("# placeholder\n"));
rangeSetEngine.Tick(0);
Check(Math.Abs(OrderManager.DeclaredAttackRange(rangeSetEngine.Variables, rangeSetUnit) - 120) < 0.0001,
      "`set my attack range to 120` stores the multiword range");
var rangeSetContext = new EventContext
{
    Variables = rangeSetEngine.Variables,
    World = rangeSetWorld,
    Me = rangeSetUnit,
    Runtime = rangeSetEngine,
};
Check(Conditions.Evaluate(inRangeCondition, rangeSetContext),
      "`me is in range of Enemy` uses the range the sheet declared");
var rangeReadCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  my attack range is 120").Events[0].Body[0].Words);
Check(rangeReadCondition.Kind == ConditionKind.Equal && rangeReadCondition.Owner == "my" &&
      rangeReadCondition.Name == "attack range",
      "`my attack range is 120` reads the declared range back");
Check(Conditions.Evaluate(rangeReadCondition, rangeSetContext),
      "`my attack range is 120` matches what the sheet set");

var noRangeVars = new EventVariables();
var noRangeUnit = new FakeActor("Marine");
Check(OrderManager.DeclaredAttackRange(noRangeVars, noRangeUnit) == 0,
      "a sheet with no attack range declares 0 (and reads it silently)");
noRangeVars.SetLocal(noRangeUnit, "AttackRange", ValueBox.OfNumber(150));
Check(Math.Abs(OrderManager.DeclaredAttackRange(noRangeVars, noRangeUnit) - 150) < 0.0001,
      "the run-together `AttackRange` spelling declares the range too");

// `attack` walks to the edge of the range instead of into the target.
OrderManager.ApproachPoint(0, 0, 100, 0, 30, out double stopX, out double stopZ);
Check(Math.Abs(stopX - 70) < 0.0001 && Math.Abs(stopZ) < 0.0001,
      "an attack order stops at the edge of the unit's range");
OrderManager.ApproachPoint(0, 0, 10, 0, 30, out double closeX, out double closeZ);
Check(Math.Abs(closeX) < 0.0001 && Math.Abs(closeZ) < 0.0001,
      "a target already inside the range is never walked past");

// ------------------------------------------------------------------
// Task 22 Part A: unit types (land / air / sea)
// ------------------------------------------------------------------

var landCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me is land").Events[0].Body[0].Words);
Check(landCondition.Kind == ConditionKind.UnitTypeIs && landCondition.Name == "land",
      "`me is land` parses to UnitTypeIs");
var airCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me is air").Events[0].Body[0].Words);
var seaCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me is sea").Events[0].Body[0].Words);
Check(airCondition.Kind == ConditionKind.UnitTypeIs && airCondition.Name == "air" &&
      seaCondition.Kind == ConditionKind.UnitTypeIs && seaCondition.Name == "sea",
      "`me is air` and `me is sea` parse to UnitTypeIs");

var typeWorld = new FakeWorld();
var typeUnit = new FakeActor("Marine");
typeWorld.AddActor(typeUnit);
var typeEngine = FreshEngine(typeWorld);
typeEngine.AddSheet(typeUnit, parser.Parse("when me appears\n  set my unit type to \"air\""));
typeEngine.Tick(0);
var typeContext = new EventContext
{
    Variables = typeEngine.Variables,
    World = typeWorld,
    Me = typeUnit,
    Runtime = typeEngine,
};
Check(Conditions.Evaluate(airCondition, typeContext) && !Conditions.Evaluate(landCondition, typeContext) &&
      !Conditions.Evaluate(seaCondition, typeContext),
      "`set my unit type to \"air\"` makes `me is air` true and the others false");
Check(typeContext.ReadMy("unit type").AsText() == "air",
      "`my unit type` reads back what the sheet wrote");

var defaultTypeVars = new EventVariables();
var defaultTypeUnit = new FakeActor("Zombie");
Check(UnitTypes.TypeOf(defaultTypeVars, defaultTypeUnit) == "land",
      "a unit that never wrote `my unit type` is a land unit");
defaultTypeVars.SetLocal(defaultTypeUnit, "unit type", ValueBox.OfText("boat"));
Check(UnitTypes.TypeOf(defaultTypeVars, defaultTypeUnit) == "land",
      "an unknown unit type falls back to land");
defaultTypeVars.SetLocal(defaultTypeUnit, "UnitType", ValueBox.OfText("Sea"));
Check(UnitTypes.TypeOf(defaultTypeVars, defaultTypeUnit) == "sea",
      "the run-together `UnitType` spelling works, case-insensitively");

int typeWarnings = 0;
var typeWarnWorld = new FakeWorld();
var typeWarnUnit = new FakeActor("Marine");
typeWarnWorld.AddActor(typeWarnUnit);
var typeWarnEngine = FreshEngine(typeWarnWorld);
typeWarnEngine.OnRuntimeWarning = message =>
{
    if (message.Contains("unit type", StringComparison.OrdinalIgnoreCase))
        typeWarnings++;
};
typeWarnEngine.AddSheet(typeWarnUnit, parser.Parse("when me appears\n  set my unit type to \"boat\""));
typeWarnEngine.Tick(0);
Check(typeWarnings == 1,
      "an unknown unit type warns once instead of silently landing the unit");

// What each type may cross (Task 22 Part B feeds this the terrain map).
Check(UnitTypes.CanCross("land", UnitTypes.Ground.Land) &&
      !UnitTypes.CanCross("land", UnitTypes.Ground.Water),
      "ground units walk on land and are blocked by water");
Check(UnitTypes.CanCross("air", UnitTypes.Ground.Land) &&
      UnitTypes.CanCross("air", UnitTypes.Ground.Water),
      "air units ignore the ground under them");
Check(UnitTypes.CanCross("sea", UnitTypes.Ground.Water) &&
      !UnitTypes.CanCross("sea", UnitTypes.Ground.Land),
      "sea units are restricted to water");
Check(UnitTypes.CanCross("", UnitTypes.Ground.Land) &&
      !UnitTypes.CanCross("", UnitTypes.Ground.Water),
      "a unit with no type crosses like a land unit");
Check(!UnitTypes.CanCross("land", UnitTypes.Ground.Air) &&
      !UnitTypes.CanCross("sea", UnitTypes.Ground.Air) &&
      UnitTypes.CanCross("air", UnitTypes.Ground.Air),
      "open air cells only air units cross");

// ------------------------------------------------------------------
// Task 22 Part B: terrain passability
// ------------------------------------------------------------------

var markProg = parser.Parse("when game starts\n  mark water around Mouse by 300\n  mark land at Mouse");
var markAreaSpec = ActionWords.Parse(((RawActionNode)markProg.Events[0].Body[0].Statement).Words, null);
Check(markAreaSpec.Verb == ActionVerb.MarkTerrain && markAreaSpec.Thing == "water" &&
      markAreaSpec.To == "Mouse" && markAreaSpec.HasNumber && markAreaSpec.Number == 300,
      "`mark water around Mouse by 300` parses to MarkTerrain with a size");
var markCellSpec = ActionWords.Parse(((RawActionNode)markProg.Events[0].Body[1].Statement).Words, null);
Check(markCellSpec.Verb == ActionVerb.MarkTerrain && markCellSpec.Thing == "land" &&
      markCellSpec.To == "Mouse" && !markCellSpec.HasNumber,
      "`mark land at Mouse` marks one cell");
var markBadSpec = ActionWords.Parse(parser.Parse("when game starts\n  mark lava at Mouse").Events[0].Body[0].Words, null);
Check(markBadSpec.Verb == ActionVerb.Unknown, "an unknown terrain word makes `mark` unknown");

var terrain = new TerrainMap();
Check(terrain.KindAt(10, 10) == UnitTypes.Ground.Land && terrain.MarkedCells == 0,
      "an unmarked terrain map is land everywhere");
Check(terrain.IsPassable("land", 10, 10) && !terrain.IsPassable("sea", 10, 10),
      "sea units cannot stand on unmarked (land) ground");

int waterCells = terrain.MarkArea(1000, 1000, 200, UnitTypes.Ground.Water);
Check(waterCells > 0 && terrain.KindAt(1000, 1000) == UnitTypes.Ground.Water,
      "`mark water around` stores water cells");
Check(!terrain.IsPassable("land", 1000, 1000) && terrain.IsPassable("sea", 1000, 1000) &&
      terrain.IsPassable("air", 1000, 1000),
      "water blocks ground units, carries sea units and never blocks air");
Check(terrain.IsPassable("land", 5000, 5000),
      "ground outside the marked circle stays land");
terrain.MarkArea(1000, 1000, 200, UnitTypes.Ground.Land);
Check(terrain.IsPassable("land", 1000, 1000), "`mark land` clears the water back");

// One step at a time, and a unit already in water can always climb out.
var stepMap = new TerrainMap();
stepMap.Mark(0, 0, UnitTypes.Ground.Water);
Check(!stepMap.CanStep("land", -200, -200, 0, 0),
      "a ground unit cannot step into water");
Check(stepMap.CanStep("land", 0, 0, 300, 300),
      "a ground unit standing in water may walk out");
Check(!stepMap.CanStep("sea", 0, 0, 300, 300),
      "a sea unit cannot leave the water");
Check(stepMap.CanStep("air", -200, -200, 0, 0),
      "an air unit flies over water");

var voidMap = new TerrainMap();
voidMap.Mark(100, 100, UnitTypes.Ground.Air);
Check(!voidMap.IsPassable("land", 100, 100) && !voidMap.IsPassable("sea", 100, 100) &&
      voidMap.IsPassable("air", 100, 100),
      "an air cell only air units cross");

var sizedTerrainVars = new EventVariables();
sizedTerrainVars.SetGlobal(TerrainMap.CellSizeVariable, ValueBox.OfNumber(100));
var sizedMap = new TerrainMap();
sizedMap.ResolveCellSize(sizedTerrainVars);
sizedMap.Mark(150, 150, UnitTypes.Ground.Water);
Check(sizedMap.KindAt(199, 199) == UnitTypes.Ground.Water &&
      sizedMap.KindAt(99, 99) == UnitTypes.Ground.Land,
      "the TerrainCellSize global changes the grid");

var offMap = new TerrainMap { Enabled = false };
offMap.Mark(0, 0, UnitTypes.Ground.Water);
Check(offMap.IsPassable("land", 0, 0) && offMap.CanStep("land", -200, -200, 0, 0),
      "terrain blocking can be switched off");

// The actor's own `my unit type` drives the answer.
var terrainVars = new EventVariables();
var landUnit = new FakeActor("Marine");
var airUnit = new FakeActor("Bomber");
terrainVars.SetLocal(airUnit, "unit type", ValueBox.OfText("air"));
var typeMap = new TerrainMap();
typeMap.Mark(0, 0, UnitTypes.Ground.Water);
Check(!typeMap.IsPassableFor(landUnit, terrainVars, 0, 0) &&
      typeMap.IsPassableFor(airUnit, terrainVars, 0, 0),
      "`my unit type` decides who may cross a water cell");

// ------------------------------------------------------------------
// Task 23 Part A: attack types (melee / ranged)
// ------------------------------------------------------------------

var meleeCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me is melee").Events[0].Body[0].Words);
Check(meleeCondition.Kind == ConditionKind.AttackTypeIs && meleeCondition.Name == "melee",
      "`me is melee` parses to AttackTypeIs");
var rangedCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me is ranged").Events[0].Body[0].Words);
Check(rangedCondition.Kind == ConditionKind.AttackTypeIs && rangedCondition.Name == "ranged",
      "`me is ranged` parses to AttackTypeIs");

var attackWorld = new FakeWorld();
var attackUnit = new FakeActor("Marine");
attackWorld.AddActor(attackUnit);
var attackEngine = FreshEngine(attackWorld);
attackEngine.AddSheet(attackUnit, parser.Parse("when me appears\n  set my attack type to \"ranged\""));
attackEngine.Tick(0);
var attackContext = new EventContext
{
    Variables = attackEngine.Variables,
    World = attackWorld,
    Me = attackUnit,
    Runtime = attackEngine,
};
Check(Conditions.Evaluate(rangedCondition, attackContext) &&
      !Conditions.Evaluate(meleeCondition, attackContext),
      "`set my attack type to \"ranged\"` makes `me is ranged` true and `me is melee` false");
Check(attackContext.ReadMy("attack type").AsText() == "ranged",
      "`my attack type` reads back what the sheet wrote");

var plainAttackVars = new EventVariables();
var plainAttackUnit = new FakeActor("Zergling");
Check(AttackTypes.TypeOf(plainAttackVars, plainAttackUnit) == "melee",
      "a unit that never wrote `my attack type` strikes on contact (melee)");
plainAttackVars.SetLocal(plainAttackUnit, "AttackType", ValueBox.OfText("RANGED"));
Check(AttackTypes.TypeOf(plainAttackVars, plainAttackUnit) == "ranged",
      "the run-together `AttackType` spelling works, case-insensitively");
var oddAttackVars = new EventVariables();
var oddAttackUnit = new FakeActor("Militia");
oddAttackVars.SetLocal(oddAttackUnit, "attack type", ValueBox.OfText("sniper"));
Check(AttackTypes.TypeOf(oddAttackVars, oddAttackUnit) == "melee",
      "an unknown attack type falls back to melee");

int attackWarnings = 0;
var attackWarnWorld = new FakeWorld();
var attackWarnUnit = new FakeActor("Marine");
attackWarnWorld.AddActor(attackWarnUnit);
var attackWarnEngine = FreshEngine(attackWarnWorld);
attackWarnEngine.OnRuntimeWarning = message =>
{
    if (message.Contains("attack type", StringComparison.OrdinalIgnoreCase))
        attackWarnings++;
};
attackWarnEngine.AddSheet(attackWarnUnit, parser.Parse("when me appears\n  set my attack type to \"sniper\""));
attackWarnEngine.Tick(0);
Check(attackWarnings == 1,
      "an unknown attack type warns once instead of silently going melee");

// The type decides the reach a unit has before it declares `my attack range`.
var meleeRangeVars = new EventVariables();
var meleeRangeUnit = new FakeActor("Zergling");
var rangedRangeVars = new EventVariables();
var rangedRangeUnit = new FakeActor("Marine");
rangedRangeVars.SetLocal(rangedRangeUnit, "attack type", ValueBox.OfText("ranged"));
EventContext RangeContext(EventVariables variables, object unit) => new EventContext
{
    Variables = variables,
    World = new FakeWorld(),
    Me = unit,
    Runtime = null,
};
Check(Math.Abs(OrderManager.AttackRangeOf(RangeContext(meleeRangeVars, meleeRangeUnit)) -
               OrderManager.DefaultAttackRange) < 0.0001,
      "a melee unit that wrote no range reaches the melee default (50)");
Check(Math.Abs(OrderManager.AttackRangeOf(RangeContext(rangedRangeVars, rangedRangeUnit)) -
               OrderManager.DefaultRangedAttackRange) < 0.0001,
      "a ranged unit that wrote no range reaches the ranged default (300)");
rangedRangeVars.SetLocal(rangedRangeUnit, "attack range", ValueBox.OfNumber(120));
Check(Math.Abs(OrderManager.AttackRangeOf(RangeContext(rangedRangeVars, rangedRangeUnit)) - 120) < 0.0001,
      "a declared `my attack range` wins over the type's default");

Check(OrderManager.StopDistanceFor(RangeContext(meleeRangeVars, meleeRangeUnit)) == 0,
      "an `attack` order for a melee unit walks into contact (stop distance 0)");
var rangedStopVars = new EventVariables();
var rangedStopUnit = new FakeActor("Marine");
rangedStopVars.SetLocal(rangedStopUnit, "attack type", ValueBox.OfText("ranged"));
Check(Math.Abs(OrderManager.StopDistanceFor(RangeContext(rangedStopVars, rangedStopUnit)) -
               OrderManager.DefaultRangedAttackRange) < 0.0001,
      "an `attack` order for a ranged unit stops at its range instead of closing in");
meleeRangeVars.SetLocal(meleeRangeUnit, "attack range", ValueBox.OfNumber(80));
Check(Math.Abs(OrderManager.StopDistanceFor(RangeContext(meleeRangeVars, meleeRangeUnit)) - 80) < 0.0001,
      "a melee unit that declared a range stops at it too");

// A unit walks its orders at its own `my Speed`, never at a literal in the bridge (Task 29
// follow-up): a Marine that wrote 90 was crawling along at the hardcoded 5.
var paceVars = new EventVariables();
var paceUnit = new FakeActor("Marine");
Check(Math.Abs(OrderManager.MoveSpeedOf(paceVars, paceUnit) - OrderManager.DefaultMoveSpeed) < 0.0001,
      "a unit that never set a speed walks at the default pace");
paceVars.SetLocal(paceUnit, "Speed", ValueBox.OfNumber(90));
Check(Math.Abs(OrderManager.MoveSpeedOf(paceVars, paceUnit) - 90) < 0.0001,
      "`set my Speed to 90` is the pace the unit's orders walk at");
paceVars.SetLocal(paceUnit, "Speed", ValueBox.OfNumber(0));
Check(Math.Abs(OrderManager.MoveSpeedOf(paceVars, paceUnit) - OrderManager.DefaultMoveSpeed) < 0.0001,
      "a zero speed does not freeze the unit — it falls back to the default pace");
var paceMoveVars = new EventVariables();
var paceMoveUnit = new FakeActor("Marine");
paceMoveVars.SetLocal(paceMoveUnit, "MoveSpeed", ValueBox.OfNumber(60));
Check(Math.Abs(OrderManager.MoveSpeedOf(paceMoveVars, paceMoveUnit) - 60) < 0.0001,
      "`my MoveSpeed` is the pace too, for a sheet that spells it that way");
Check(Math.Abs(OrderManager.MoveSpeedOf(null, paceMoveUnit) - OrderManager.DefaultMoveSpeed) < 0.0001 &&
      Math.Abs(OrderManager.MoveSpeedOf(paceMoveVars, null) - OrderManager.DefaultMoveSpeed) < 0.0001,
      "the pace read is safe with no variables or no unit (the global Game sheet)");

// A walk's NavMesh answer is three things, not two (Task 29 play-check follow-up): a route, a way
// that is really closed, and a mesh that simply cannot answer. Only the closed way stops the unit
// and fires `when path blocked`; a mesh that is missing, still building or off the clicked point
// walks the straight line and raises nothing, because nothing is actually in the way.
Check(NavRoute.Classify(false, true, false, double.PositiveInfinity, false,
          double.PositiveInfinity, false) == NavRouteAnswer.Found,
      "a route the mesh found is walked as it is");
Check(NavRoute.Classify(true, false, false, double.PositiveInfinity, false,
          double.PositiveInfinity, false) == NavRouteAnswer.Unavailable,
      "a mesh Flax is still baking is not a block — the unit walks the straight line");
Check(NavRoute.Classify(false, false, false, double.PositiveInfinity, false,
          double.PositiveInfinity, false) == NavRouteAnswer.Unavailable,
      "a level with no baked mesh is not a block either");
Check(NavRoute.Classify(false, false, true, 0, false, double.PositiveInfinity, false) ==
      NavRouteAnswer.Unavailable,
      "a click off the mesh is not a block — the spot has no mesh under it");
Check(NavRoute.Classify(false, false, true, 300, true, 0, false) == NavRouteAnswer.Unavailable,
      "a unit stranded far off the mesh walks straight rather than reporting a blocked path");
Check(NavRoute.Classify(false, false, true, 0.4, true, 0.4, true) == NavRouteAnswer.Found,
      "both ends snapping onto the mesh finds the route the raw query missed");
Check(NavRoute.Classify(false, false, true, 0, true, 0, false) == NavRouteAnswer.Blocked,
      "both ends on a baked mesh with no way between them is a real block");
Check(NavRoute.Classify(true, false, true, 0, true, 0, false) == NavRouteAnswer.Unavailable,
      "a mesh that is still building cannot refute a route yet, so it never blocks");
Check(NavRoute.WalksStraight(NavRouteAnswer.Unavailable) &&
      !NavRoute.WalksStraight(NavRouteAnswer.Blocked) &&
      !NavRoute.WalksStraight(NavRouteAnswer.Found),
      "only a mesh that cannot answer sends the unit along the straight line");
Check(NavRoute.Stops(NavRouteAnswer.Blocked) && !NavRoute.Stops(NavRouteAnswer.Unavailable) &&
      !NavRoute.Stops(NavRouteAnswer.Found),
      "`when path blocked` is raised only when the unit really stops");
Check(Math.Abs(NavRoute.OffMesh(0, 0, 3, 4) - 5) < 0.0001,
      "the off-mesh distance is horizontal, so a pivot above the floor still counts as on it");

// The two type axes are independent: a ranged air unit is both.
var mixedVars = new EventVariables();
var mixedUnit = new FakeActor("Bomber");
mixedVars.SetLocal(mixedUnit, "unit type", ValueBox.OfText("air"));
mixedVars.SetLocal(mixedUnit, "attack type", ValueBox.OfText("ranged"));
var mixedContext = RangeContext(mixedVars, mixedUnit);
Check(UnitTypes.Is(mixedContext, "air") && AttackTypes.Is(mixedContext, "ranged") &&
      !UnitTypes.Is(mixedContext, "land") && !AttackTypes.Is(mixedContext, "melee"),
      "unit type and attack type are independent (a ranged air unit)");

// ------------------------------------------------------------------
// Task 23 Part B: attack matchups
// ------------------------------------------------------------------

var canAttackCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me can attack other").Events[0].Body[0].Words);
Check(canAttackCondition.Kind == ConditionKind.CanAttackTarget && canAttackCondition.Thing == "other",
      "`me can attack other` parses to CanAttackTarget");
var namedMatchupCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me can attack Bomber").Events[0].Body[0].Words);
Check(namedMatchupCondition.Kind == ConditionKind.CanAttackTarget &&
      namedMatchupCondition.Thing == "Bomber",
      "`me can attack Bomber` names its target");

Matchups.LoadData(null);
Check(Matchups.CanAttack(null, "land", "land") && Matchups.CanAttack(null, "land", "sea") &&
      !Matchups.CanAttack(null, "land", "air"),
      "by default ground units fight ground and sea but not air");
Check(Matchups.CanAttack(null, "sea", "sea") && !Matchups.CanAttack(null, "sea", "air"),
      "by default sea units fight sea but cannot hit air");
Check(Matchups.CanAttack(null, "air", "air") && Matchups.CanAttack(null, "air", "land") &&
      Matchups.CanAttack(null, "air", "sea"),
      "by default air units hit everything");

var matchupVars = new EventVariables();
matchupVars.SetGlobal(Matchups.VariableFor("land", "air"), ValueBox.OfBoolean(true));
Check(Matchups.CanAttack(matchupVars, "land", "air"),
      "`LandCanAttackAir` overrides the default at runtime");
matchupVars.SetGlobal(Matchups.VariableFor("air", "sea"), ValueBox.OfNumber(0));
Check(!Matchups.CanAttack(matchupVars, "air", "sea"),
      "`AirCanAttackSea` 0 switches that pair off");

Matchups.LoadData(parser.Parse(
    "when game starts\n  set LandCanAttackAir to true\n  set AirCanAttackLand to false"));
Check(Matchups.CanAttack(null, "land", "air") && !Matchups.CanAttack(null, "air", "land"),
      "Matchups.events authors the table before any sheet runs");
Matchups.LoadData(null);
Check(!Matchups.CanAttack(null, "land", "air"),
      "dropping the data file returns to the built-in defaults");
Check(Matchups.TrySplit("LandCanAttackAir", out string splitAttacker, out string splitDefender) &&
      splitAttacker == "land" && splitDefender == "air" &&
      !Matchups.TrySplit("ZombieHealth", out _, out _),
      "only `<Attacker>CanAttack<Defender>` names are read from the data file");

// The condition reads both units' own types.
var matchupWorld = new FakeWorld();
var marineActor = new FakeActor("Marine");
var bomberActor = new FakeActor("Bomber");
matchupWorld.AddActor(marineActor);
matchupWorld.AddActor(bomberActor);
var matchupEngine = FreshEngine(matchupWorld);
matchupEngine.AddSheet(marineActor, parser.Parse("# placeholder\n"));
matchupEngine.AddSheet(bomberActor, parser.Parse("# placeholder\n"));
matchupEngine.Variables.SetLocal(bomberActor, "unit type", ValueBox.OfText("air"));
var matchupContext = new EventContext
{
    Variables = matchupEngine.Variables,
    World = matchupWorld,
    Me = marineActor,
    Other = bomberActor,
    Runtime = matchupEngine,
};
Check(!Conditions.Evaluate(canAttackCondition, matchupContext),
      "a land unit cannot attack an air unit by default");
matchupEngine.Variables.SetGlobal(Matchups.VariableFor("land", "air"), ValueBox.OfBoolean(true));
Check(Conditions.Evaluate(canAttackCondition, matchupContext),
      "allowing `LandCanAttackAir` makes the condition pass");

// A mismatched shot is dropped before it reaches the target's sheet.
var matchupGateWorld = new FakeWorld();
var matchupShooter = new FakeActor("Marine");
var matchupTarget = new FakeActor("Bomber");
matchupGateWorld.AddActor(matchupShooter);
matchupGateWorld.AddActor(matchupTarget);
var matchupGateEngine = FreshEngine(matchupGateWorld);
matchupGateEngine.AddSheet(matchupShooter, parser.Parse("# placeholder\n"));
matchupGateEngine.AddSheet(matchupTarget,
    parser.Parse("when message \"damage\" arrives\n  add 1 to my Hits"));
matchupGateEngine.Variables.SetLocal(matchupTarget, "unit type", ValueBox.OfText("air"));
matchupGateEngine.SendRawMessage(
    new PushSignal { Kind = TriggerKind.Message, Name = "damage", Other = matchupShooter }, "Bomber");
matchupGateEngine.Tick(0);
Check(matchupGateEngine.Variables.GetLocal(matchupTarget, "Hits").IsNone(),
      "damage from a type that cannot attack the target never reaches its sheet");
matchupGateEngine.Variables.SetGlobal(Matchups.VariableFor("land", "air"), ValueBox.OfBoolean(true));
matchupGateEngine.SendRawMessage(
    new PushSignal { Kind = TriggerKind.Message, Name = "damage", Other = matchupShooter }, "Bomber");
matchupGateEngine.Tick(1);
Check(matchupGateEngine.Variables.GetLocal(matchupTarget, "Hits").AsNumber() == 1,
      "the same damage lands once the matchup allows the pair");

// ------------------------------------------------------------------
// Task 23 Part C: formation movement
// ------------------------------------------------------------------

Check(Formations.TryParse("wedge", out FormationKind wedgeKind) && wedgeKind == FormationKind.Wedge &&
      Formations.TryParse("COLUMN", out FormationKind columnKind) && columnKind == FormationKind.Column &&
      Formations.TryParse("row", out FormationKind rowKind) && rowKind == FormationKind.Line &&
      !Formations.TryParse("blob", out _),
      "line/row, wedge and column/file name the three formations");

var formationVars = new EventVariables();
Check(Formations.KindFrom(formationVars) == FormationKind.Line &&
      Math.Abs(Formations.SpacingFrom(formationVars) - Formations.DefaultSpacing) < 0.0001,
      "an unset Formation reads as line with the default spacing");
formationVars.SetGlobal(Formations.Variable, ValueBox.OfText("wedge"));
formationVars.SetGlobal(Formations.SpacingVariable, ValueBox.OfNumber(120));
Check(Formations.KindFrom(formationVars) == FormationKind.Wedge &&
      Math.Abs(Formations.SpacingFrom(formationVars) - 120) < 0.0001,
      "`set Formation to \"wedge\"` and `FormationSpacing` 120 are read back");
formationVars.SetGlobal(Formations.Variable, ValueBox.OfText("blob"));
Check(Formations.KindFrom(formationVars) == FormationKind.Line,
      "an unknown formation falls back to line");

// A line is a row across the direction of travel (+X heading), centred on the destination.
Formations.Slot(FormationKind.Line, 0, 3, 100, 1, 0, out double lineX0, out double lineZ0);
Formations.Slot(FormationKind.Line, 1, 3, 100, 1, 0, out double lineX1, out double lineZ1);
Formations.Slot(FormationKind.Line, 2, 3, 100, 1, 0, out double lineX2, out double lineZ2);
Check(Math.Abs(lineX0) < 0.0001 && Math.Abs(lineX1) < 0.0001 && Math.Abs(lineX2) < 0.0001,
      "a line never steps along the direction of travel");
Check(Math.Abs(Math.Abs(lineZ0) - 100) < 0.0001 && Math.Abs(lineZ1) < 0.0001 &&
      Math.Abs(Math.Abs(lineZ2) - 100) < 0.0001 && Math.Sign(lineZ0) != Math.Sign(lineZ2),
      "a line of three spaces the units one gap apart, centred on the point");

Formations.Slot(FormationKind.Column, 0, 3, 100, 0, 1, out double colX0, out double colZ0);
Formations.Slot(FormationKind.Column, 2, 3, 100, 0, 1, out double colX2, out double colZ2);
Check(Math.Abs(colX0) < 0.0001 && Math.Abs(colZ0) < 0.0001 &&
      Math.Abs(colX2) < 0.0001 && Math.Abs(colZ2 + 200) < 0.0001,
      "a column trails one gap behind the point for each unit");

Formations.Slot(FormationKind.Wedge, 0, 3, 100, 0, 1, out double wedgeX0, out double wedgeZ0);
Formations.Slot(FormationKind.Wedge, 1, 3, 100, 0, 1, out double wedgeX1, out double wedgeZ1);
Formations.Slot(FormationKind.Wedge, 2, 3, 100, 0, 1, out double wedgeX2, out double wedgeZ2);
Check(Math.Abs(wedgeX0) < 0.0001 && Math.Abs(wedgeZ0) < 0.0001,
      "a wedge keeps its leader on the point");
Check(Math.Abs(wedgeX1 - 100) < 0.0001 && Math.Abs(wedgeZ1 + 100) < 0.0001 &&
      Math.Abs(wedgeX2 + 100) < 0.0001 && Math.Abs(wedgeZ2 + 100) < 0.0001,
      "a wedge puts two flankers one gap out and one gap back");

Formations.Slot(FormationKind.Wedge, 0, 1, 100, 0, 1, out double loneX, out double loneZ);
Check(loneX == 0 && loneZ == 0, "a lone unit keeps the exact point it was given");
Formations.Slot(FormationKind.Line, 5, 3, 100, 0, 1, out double badX, out double badZ);
Check(badX == 0 && badZ == 0, "an index outside the group gets no offset");
Formations.Slot(FormationKind.Line, 1, 3, 0, 0, 1, out double noGapX, out double noGapZ);
Check(noGapX == 0 && noGapZ == 0, "zero spacing leaves the group on one point");

// The heading is what turns a row: the same line along +Z spreads over X instead of Z.
Formations.Slot(FormationKind.Line, 2, 3, 100, 0, 1, out double turnedX, out double turnedZ);
Check(Math.Abs(Math.Abs(turnedX) - 100) < 0.0001 && Math.Abs(turnedZ) < 0.0001,
      "a line turns with the direction the group is heading");

// ------------------------------------------------------------------
// Task 26: RTS camera controls
// ------------------------------------------------------------------

Check(Math.Abs(CameraRig.ClampZoom(0.01) - CameraRig.MinZoom) < 0.0001 &&
      Math.Abs(CameraRig.ClampZoom(99) - CameraRig.MaxZoom) < 0.0001 &&
      Math.Abs(CameraRig.ClampZoom(1.5) - 1.5) < 0.0001,
      "camera zoom is clamped between the closest and furthest factors");
Check(Math.Abs(CameraRig.ZoomedIn(1) - (1 + CameraRig.ZoomStep)) < 0.0001 &&
      Math.Abs(CameraRig.ZoomedOut(1) - (1 - CameraRig.ZoomStep)) < 0.0001 &&
      Math.Abs(CameraRig.ZoomBy(CameraRig.MaxZoom, 1) - CameraRig.MaxZoom) < 0.0001,
      "zoom in/out step by one notch and stop at the clamp");

// Zoom changes the framing without letting the camera reach the floor.
Check(Math.Abs(CameraRig.HeightFor(260, 2) - 130) < 0.0001 &&
      Math.Abs(CameraRig.HeightFor(260, 0.5) - 520) < 0.0001 &&
      Math.Abs(CameraRig.HeightFor(20, 1) - 20) < 0.0001,
      "zooming in halves the authored height, zooming out doubles it");
Check(Math.Abs(CameraRig.HeightFor(260, CameraRig.MaxZoom) - 65) < 0.0001 &&
      CameraRig.HeightFor(60, CameraRig.MaxZoom) >= CameraRig.MinHeight,
      "zoom never pushes the camera into the floor");
Check(Math.Abs(CameraRig.DepthFor(-170, 2) + 85) < 0.0001,
      "the depth offset scales with the same zoom as the height");
Check(Math.Abs(CameraRig.PanSpeedFor(600, 2) - 300) < 0.0001 &&
      Math.Abs(CameraRig.PanSpeedFor(600, 0.5) - 1200) < 0.0001,
      "panning is slower when zoomed in and faster when zoomed out");

// Edge panning: each edge asks for the ground direction under it, diagonals normalised.
Check(CameraRig.EdgeDirection(2, 400, 800, 800, 12, out double edgeLeftX, out double edgeLeftZ) &&
      edgeLeftX < 0 && edgeLeftZ == 0,
      "the left edge pans left");
Check(CameraRig.EdgeDirection(798, 400, 800, 800, 12, out double edgeRightX, out _) && edgeRightX > 0,
      "the right edge pans right");
Check(CameraRig.EdgeDirection(400, 2, 800, 800, 12, out double edgeTopX, out double edgeTopZ) &&
      edgeTopX == 0 && edgeTopZ > 0,
      "the top edge pans forward");
Check(CameraRig.EdgeDirection(400, 798, 800, 800, 12, out _, out double edgeBottomZ) && edgeBottomZ < 0,
      "the bottom edge pans backward");
Check(CameraRig.EdgeDirection(2, 2, 800, 800, 12, out double cornerX, out double cornerZ) &&
      Math.Abs(Math.Sqrt(cornerX * cornerX + cornerZ * cornerZ) - 1) < 0.0001,
      "a corner pans diagonally at the same speed as a straight edge");
Check(!CameraRig.EdgeDirection(400, 400, 800, 800, 12, out _, out _),
      "the middle of the screen does not pan");
Check(!CameraRig.EdgeDirection(400, 400, 0, 800, 12, out _, out _),
      "a zero-size viewport does not pan");

Check(CameraRig.KeyDirection(false, true, false, false, out double keyRightX, out double keyRightZ) &&
      keyRightX == 1 && keyRightZ == 0,
      "holding right pans right");
Check(!CameraRig.KeyDirection(true, true, true, true, out _, out _),
      "opposite keys held together cancel out");
Check(!CameraRig.KeyDirection(false, false, false, false, out _, out _),
      "no keys held does not pan");
Check(CameraRig.KeyDirection(true, false, true, false, out double diagX, out double diagZ) &&
      Math.Abs(Math.Sqrt(diagX * diagX + diagZ * diagZ) - 1) < 0.0001,
      "two keys held pan diagonally at the same speed");

CameraRig.Step(100, 100, 1, 0, 60, out double stepX, out double stepZ);
Check(Math.Abs(stepX - 160) < 0.0001 && Math.Abs(stepZ - 100) < 0.0001,
      "a pan step moves the focus by the distance it was given");
CameraRig.Step(100, 100, 1, 1, 60, out double diagStepX, out double diagStepZ);
Check(Math.Abs(Math.Sqrt((diagStepX - 100) * (diagStepX - 100) + (diagStepZ - 100) * (diagStepZ - 100)) - 60) < 0.0001,
      "a diagonal pan step moves 60 units in total, not 60 in each axis");
CameraRig.Step(100, 100, 0, 0, 60, out double stillX, out double stillZ);
Check(stillX == 100 && stillZ == 100, "no direction leaves the focus where it was");

Check(CameraRig.TryDirection("left", out double wordLeftX, out _) && wordLeftX == -1 &&
      CameraRig.TryDirection("Forward", out double wordForwardX, out double wordForwardZ) &&
      wordForwardX == 0 && wordForwardZ == 1 &&
      CameraRig.TryDirection("back", out _, out double wordBackZ) && wordBackZ == -1 &&
      !CameraRig.TryDirection("sideways", out _, out _),
      "pan words read left, right, forward and backward");

var cameraVars = new EventVariables();
Check(Math.Abs(CameraRig.ZoomFrom(cameraVars) - CameraRig.DefaultZoom) < 0.0001,
      "camera zoom starts at the authored framing");
cameraVars.SetGlobal(CameraRig.ZoomVariable, ValueBox.OfNumber(9));
Check(Math.Abs(CameraRig.ZoomFrom(cameraVars) - CameraRig.MaxZoom) < 0.0001,
      "an authored zoom beyond the clamp reads as the clamp");

// The new words parse from sheets, including the multiword `my camera ...` variable.
var zoomInEvent = parser.Parse("when me appears\n  camera zoom in\n");
var zoomInSpec = ActionWords.Parse(((RawActionNode)zoomInEvent.Events[0].Body[0].Statement!).Words, _ => { });
Check(zoomInSpec.Verb == ActionVerb.ZoomCamera && zoomInSpec.Dir == "in",
      "`camera zoom in` parses to ZoomCamera");

var zoomByEvent = parser.Parse("when me appears\n  zoom camera by 0.2\n");
var zoomBySpec = ActionWords.Parse(((RawActionNode)zoomByEvent.Events[0].Body[0].Statement!).Words, _ => { });
Check(zoomBySpec.Verb == ActionVerb.ZoomCamera && zoomBySpec.HasNumber &&
      Math.Abs(zoomBySpec.Number - 0.2) < 0.000001,
      "`zoom camera by 0.2` parses to ZoomCamera with its amount");

var panEvent = parser.Parse("when me appears\n  pan camera left by 100\n");
var panSpec = ActionWords.Parse(((RawActionNode)panEvent.Events[0].Body[0].Statement!).Words, _ => { });
Check(panSpec.Verb == ActionVerb.PanCamera && panSpec.Dir == "left" && panSpec.Number == 100,
      "`pan camera left by 100` parses to PanCamera");

// Task 21 Part E — `shake camera`: the word, and the engine-free decay maths behind it.
var shakeEvent = parser.Parse("when me appears\n  shake camera strength 8 for 0.3 seconds\n");
var shakeSpec = ActionWords.Parse(((RawActionNode)shakeEvent.Events[0].Body[0].Statement!).Words, _ => { });
Check(shakeSpec.Verb == ActionVerb.ShakeCamera && shakeSpec.HasNumber &&
      Math.Abs(shakeSpec.Number - 8) < 0.000001 && Math.Abs(shakeSpec.Duration - 0.3) < 0.000001,
      "`shake camera strength 8 for 0.3 seconds` parses to ShakeCamera with its strength and time");

var bareShakeEvent = parser.Parse("when me appears\n  shake camera\n");
var bareShakeSpec = ActionWords.Parse(((RawActionNode)bareShakeEvent.Events[0].Body[0].Statement!).Words, _ => { });
Check(bareShakeSpec.Verb == ActionVerb.ShakeCamera && !bareShakeSpec.HasNumber && bareShakeSpec.Duration == 0,
      "a bare `shake camera` parses with no numbers, so the bridge uses its defaults");

Check(Math.Abs(CameraShake.Amplitude(8, 0.3, 0) - 8) < 0.000001,
      "a shake starts at its full strength");
Check(Math.Abs(CameraShake.Amplitude(8, 0.3, 0.15) - 4) < 0.000001,
      "a shake's amplitude halves halfway through its time");
Check(CameraShake.Amplitude(8, 0.3, 0.3) == 0 && CameraShake.Amplitude(8, 0.3, 5) == 0,
      "a shake's amplitude is exactly zero once its time is up, and stays there");
Check(CameraShake.Amplitude(8, 0, 0) == 0 && Math.Abs(CameraShake.Amplitude(-6, 0.3, 0) - 6) < 0.000001,
      "a shake with no duration is already over, and a negative strength is read as its size");

CameraShake.Offset(6, 7, 3, out double shakeX, out double shakeY, out double shakeZ);
CameraShake.Offset(6, 7, 3, out double repeatX, out double repeatY, out double repeatZ);
Check(shakeX == repeatX && shakeY == repeatY && shakeZ == repeatZ,
      "the same seed and tick always give the same camera offset");
Check(Math.Abs(shakeX) <= 6 && Math.Abs(shakeY) <= 6 && Math.Abs(shakeZ) <= 6,
      "every offset stays inside the current amplitude");
Check(Math.Abs(shakeX) + Math.Abs(shakeY) + Math.Abs(shakeZ) > 0.001,
      "a running shake actually moves the camera");
CameraShake.Offset(6, 7, 4, out double nextX, out _, out _);
Check(nextX != shakeX, "the next tick is a fresh wobble, so the view does not sit still");
CameraShake.Offset(0, 7, 3, out double endedX, out double endedY, out double endedZ);
Check(endedX == 0 && endedY == 0 && endedZ == 0,
      "a finished shake contributes no offset at all, so the framing is exact");

CameraShake.Merge(8, 0.1, 0.3, 3, 0.2,
    out double weakerMergedStrength, out double weakerMergedDuration);
Check(weakerMergedStrength == 8 && Math.Abs(weakerMergedDuration - 0.2) < 0.000001,
      "a weaker second shake keeps the stronger strength and the longer remaining time");
CameraShake.Merge(4, 0.05, 0.3, 9, 0.1,
    out double strongerMergedStrength, out double strongerMergedDuration);
Check(strongerMergedStrength == 9 && Math.Abs(strongerMergedDuration - 0.25) < 0.000001,
      "a stronger second shake takes over and still runs to the longer end");

var zoomCondition = parser.Parse("when game starts\n  if my camera zoom is 2\n  set Zoomed to 1\n");
Check(zoomCondition.Events.Count == 1,
      "`if my camera zoom is 2` joins the multiword camera variable");

// `my camera zoom` / `my camera position` read the free-pan state (Task 26 Part D).
var cameraSheetActor = new FakeActor("Rifleman");
var cameraWorld = new FakeWorld();
cameraWorld.AddActor(cameraSheetActor);
var cameraRuntime = new EventRuntime();
var cameraContext = new EventContext
{
    Variables = new EventVariables(),
    World = cameraWorld,
    Me = cameraSheetActor,
    Runtime = cameraRuntime,
};
cameraContext.Variables.SetGlobal(CameraRig.ZoomVariable, ValueBox.OfNumber(2));
cameraContext.Variables.SetGlobal(CameraRig.PanXVariable, ValueBox.OfNumber(120));
cameraContext.Variables.SetGlobal(CameraRig.PanZVariable, ValueBox.OfNumber(-80));
Check(Math.Abs(cameraContext.ReadMy("camera zoom").AsNumber() - 2) < 0.0001,
      "`my camera zoom` reads the zoom global");
Check(cameraContext.ReadMy("camera position").AsText() == "120, 0, -80",
      "`my camera position` reads the pan focus as x, 0, z");
    }
}
