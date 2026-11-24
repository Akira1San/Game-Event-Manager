using Game;
using System.Text;
using System.Text.Json;

// Click and box select, right-click orders and the command card numbers.
partial class Program
{
    static void RunSelectionTests()
    {
// ------------------------------------------------------------------
// Task 29 Part A: click-to-select
// ------------------------------------------------------------------

var clickVars = new EventVariables();
var clickMarine = new FakeActor("Marine");
Check(!ClickSelect.IsSelectable(clickVars, clickMarine, false) &&
      ClickSelect.IsSelectable(clickVars, clickMarine, true),
    "an actor with a sheet is clickable; scenery without one never is");
clickVars.SetLocal(clickMarine, "Selectable", ValueBox.OfNumber(0));
Check(!ClickSelect.IsSelectable(clickVars, clickMarine, true),
    "`set my Selectable to 0` opts a sheet out of click selection");
clickVars.SetLocal(clickMarine, "Selectable", ValueBox.OfText("no"));
Check(!ClickSelect.IsSelectable(clickVars, clickMarine, true),
    "a written `no` reads as not selectable");
clickVars.SetLocal(clickMarine, "Selectable", ValueBox.OfNumber(1));
Check(ClickSelect.IsSelectable(clickVars, clickMarine, true) &&
      ClickSelect.IsVariableName("selectable") && !ClickSelect.IsVariableName("Selectables"),
    "`my Selectable` opts back in and both spellings are one value");

Check(ClickSelect.Resolve(true, true, false, false) == ClickSelectMode.Replace &&
      ClickSelect.Resolve(true, true, true, false) == ClickSelectMode.Replace,
    "a plain click selects the clicked actor and drops the rest");
Check(ClickSelect.Resolve(true, true, false, true) == ClickSelectMode.Add &&
      ClickSelect.Resolve(true, true, true, true) == ClickSelectMode.Remove,
    "Shift-click adds an unselected actor and removes a selected one");
Check(ClickSelect.Resolve(true, false, false, false) == ClickSelectMode.None &&
      ClickSelect.Resolve(false, true, false, false) == ClickSelectMode.None,
    "an unselectable actor and one without a sheet both leave the selection alone");
Check(ClickSelect.ClearsOnGround(false) && !ClickSelect.ClearsOnGround(true),
    "a plain click on bare ground clears the selection and Shift keeps it");
Check(ClickSelect.SameKind("Marine", "marine") && !ClickSelect.SameKind("Marine", "Barracks") &&
      !ClickSelect.SameKind("", ""),
    "double click matches units driven by the same .events file");

var pickWorld = new FakeWorld();
var pickUnit = new FakeActor("Marine");
var pickDoodad = new FakeActor("Doodad");
pickWorld.AddActor(pickUnit);
pickWorld.AddActor(pickDoodad);
var pickEngine = FreshEngine(pickWorld);
pickEngine.AddSheet(pickUnit, parser.Parse("when me appears\n  set Ready to 1"));
pickEngine.AddSheet(pickDoodad, parser.Parse("when me appears\n  set my Selectable to 0"));
pickEngine.Tick(0);
Check(pickEngine.SelectOnClick(pickUnit, false) == ClickSelectMode.Replace &&
      pickEngine.Selection.Count == 1 && pickEngine.Selection.IsSelected(pickUnit),
    "a click selects the unit whose own sheet is running");
Check(pickEngine.SelectOnClick(pickUnit, true) == ClickSelectMode.Remove &&
      pickEngine.Selection.Count == 0,
    "Shift-click on the selected unit removes it again");
Check(pickEngine.SelectOnClick(pickDoodad, false) == ClickSelectMode.None &&
      pickEngine.Selection.Count == 0 &&
      !ClickSelect.IsSelectable(pickEngine.Variables, pickDoodad, true),
    "a sheet that opted out is not selected by a click");
Check(pickEngine.SelectOnClick(null, false) == ClickSelectMode.None &&
      pickEngine.Selection.Count == 0,
    "clicking bare ground with nothing selected is a no-op");
pickEngine.SelectOnClick(pickUnit, false);
Check(pickEngine.SelectOnClick(null, false) == ClickSelectMode.None &&
      pickEngine.Selection.Count == 0,
    "clicking bare ground clears the selection");

var kindWorld = new FakeWorld();
var kindMarine = new FakeActor("Marine");
var kindMarine2 = new FakeActor("Marine2");
var kindBarracks = new FakeActor("Barracks");
kindWorld.AddActor(kindMarine);
kindWorld.AddActor(kindMarine2);
kindWorld.AddActor(kindBarracks);
var kindEngine = FreshEngine(kindWorld);
kindEngine.AddSheet(kindMarine, parser.Parse("when me appears\n  set Ready to 1"), "Marine.events");
kindEngine.AddSheet(kindMarine2, parser.Parse("when me appears\n  set Ready to 1"), "Marine.events");
kindEngine.AddSheet(kindBarracks, parser.Parse("when me appears\n  set Ready to 1"), "Barracks.events");
kindEngine.Tick(0);
var kindScenery = new[] { (object)kindMarine, kindMarine2, kindBarracks };
Check(kindEngine.SelectSameKind(kindMarine, kindScenery, false) &&
      kindEngine.Selection.Count == 2 && kindEngine.Selection.IsSelected(kindMarine2) &&
      !kindEngine.Selection.IsSelected(kindBarracks),
    "double click selects every actor on screen driven by the same sheet");
Check(kindEngine.SelectSameKind(kindBarracks, kindScenery, true) && kindEngine.Selection.Count == 3,
    "Shift + double click adds the other kind instead of replacing");
Check(kindEngine.SelectSameKind(new FakeActor("NoSheet"), kindScenery, false) == false,
    "double click on an actor with no sheet selects nothing");

Console.WriteLine();

// ------------------------------------------------------------------
// Task 29 Part B: box (drag) select
// ------------------------------------------------------------------

var dragRect = BoxScreenRect.FromCorners(300, 200, 100, 400);
Check(dragRect.MinX == 100 && dragRect.MaxX == 300 && dragRect.MinY == 200 && dragRect.MaxY == 400 &&
      dragRect.Contains(100, 200) && dragRect.Contains(300, 400) &&
      !dragRect.Contains(99, 200) && !dragRect.Contains(200, 401),
    "a marquee normalises from either corner and counts its edges as inside");
var insideRect = BoxScreenRect.FromCorners(120, 220, 280, 380);
var spillingRect = BoxScreenRect.FromCorners(120, 220, 320, 380);
Check(dragRect.Covers(insideRect) && !dragRect.Covers(spillingRect),
    "Covers needs the whole rectangle inside, not just an overlap");
Check(!BoxSelect.IsDrag(100, 100, 103, 100) && BoxSelect.IsDrag(100, 100, 105, 100) &&
      BoxSelect.IsDrag(100, 100, 100, 94),
    "a few pixels of movement stay a plain click; past the threshold it is a marquee");

var boxUnitA = new FakeActor("Marine");
var boxUnitB = new FakeActor("Marine2");
var boxUnitC = new FakeActor("Marine3");
var boxBarracksA = new FakeActor("Barracks");

var unitInside = new BoxSelectCandidate
{
    Actor = boxUnitA, X = 200, Y = 300, Selectable = true, Friendly = true, OnScreen = true,
};
var unitOnEdge = new BoxSelectCandidate
{
    Actor = boxUnitB, X = 300, Y = 400, Selectable = true, Friendly = true, OnScreen = true,
};
var unitOutside = new BoxSelectCandidate
{
    Actor = boxUnitC, X = 301, Y = 300, Selectable = true, Friendly = true, OnScreen = true,
};
Check(BoxSelect.Includes(dragRect, unitInside) && BoxSelect.Includes(dragRect, unitOnEdge) &&
      !BoxSelect.Includes(dragRect, unitOutside),
    "a unit joins when its projected centre is inside the rectangle");

var barracksWhole = new BoxSelectCandidate
{
    Actor = boxBarracksA, Building = true, Selectable = true, Friendly = true, OnScreen = true,
};
barracksWhole.AddCorner(150, 250);
barracksWhole.AddCorner(250, 350);
var barracksClipped = new BoxSelectCandidate
{
    Actor = new FakeActor("Barracks2"), Building = true, Selectable = true, Friendly = true, OnScreen = true,
};
barracksClipped.AddCorner(150, 250);
barracksClipped.AddCorner(250, 450);
var barracksUnmeasured = new BoxSelectCandidate
{
    Actor = new FakeActor("Barracks3"), Building = true, Selectable = true, Friendly = true, OnScreen = true,
};
Check(BoxSelect.Includes(dragRect, barracksWhole) &&
      !BoxSelect.Includes(dragRect, barracksClipped) &&
      !BoxSelect.Includes(dragRect, barracksUnmeasured),
    "a building only joins when the marquee covers its whole box");

Check(!BoxSelect.Includes(dragRect, new BoxSelectCandidate
      { Actor = boxUnitA, X = 200, Y = 300, Selectable = false, Friendly = true, OnScreen = true }) &&
      !BoxSelect.Includes(dragRect, new BoxSelectCandidate
      { Actor = boxUnitA, X = 200, Y = 300, Selectable = true, Friendly = false, OnScreen = true }) &&
      !BoxSelect.Includes(dragRect, new BoxSelectCandidate
      { Actor = boxUnitA, X = 200, Y = 300, Selectable = true, Friendly = true, OnScreen = false }) &&
      !BoxSelect.Includes(dragRect, new BoxSelectCandidate
      { X = 200, Y = 300, Selectable = true, Friendly = true, OnScreen = true }),
    "unselectable, enemy, off-screen and actorless candidates stay out of a drag");

var boxKept = new FakeActor("Kept");
var boxCandidates = new[]
{
    unitInside, unitOnEdge, unitOutside, barracksWhole, barracksClipped, barracksUnmeasured,
};
var replacedBox = BoxSelect.Resolve(dragRect, boxCandidates, null);
Check(replacedBox.Count == 3 && replacedBox.Contains(boxUnitA) && replacedBox.Contains(boxUnitB) &&
      replacedBox.Contains(boxBarracksA) && !replacedBox.Contains(boxUnitC),
    "a plain drag takes the units and the fully covered building, and nothing else");
var keptBox = BoxSelect.Resolve(dragRect, boxCandidates, new object[] { boxKept, boxUnitA });
Check(keptBox.Count == 4 && keptBox[0] == boxKept && keptBox[1] == boxUnitA &&
      keptBox.Contains(boxUnitB) && keptBox.Contains(boxBarracksA),
    "Shift keeps the old selection and appends what the marquee adds, once each");
Check(BoxSelect.Resolve(BoxScreenRect.FromCorners(0, 0, 10, 10), boxCandidates, null).Count == 0,
    "a drag over empty ground selects nothing, which clears the selection");

var boxWorld = new FakeWorld();
var boxMarine = new FakeActor("Marine");
var boxMarine2 = new FakeActor("Marine2");
var boxBarracks = new FakeActor("Barracks");
boxWorld.AddActor(boxMarine);
boxWorld.AddActor(boxMarine2);
boxWorld.AddActor(boxBarracks);
var boxEngine = FreshEngine(boxWorld);
boxEngine.AddSheet(boxMarine, parser.Parse("when me appears\n  set Ready to 1"));
boxEngine.AddSheet(boxMarine2, parser.Parse("when me appears\n  set Ready to 1"));
boxEngine.AddSheet(boxBarracks, parser.Parse("when me appears\n  set Ready to 1"));
boxEngine.Tick(0);

var engineUnitA = new BoxSelectCandidate
{
    Actor = boxMarine, X = 150, Y = 150, Selectable = true, Friendly = true, OnScreen = true,
};
var engineUnitB = new BoxSelectCandidate
{
    Actor = boxMarine2, X = 250, Y = 200, Selectable = true, Friendly = true, OnScreen = true,
};
var engineBarracks = new BoxSelectCandidate
{
    Actor = boxBarracks, Building = true, Selectable = true, Friendly = true, OnScreen = true,
};
engineBarracks.AddCorner(300, 300);
engineBarracks.AddCorner(360, 380);
var engineCandidates = new[] { engineUnitA, engineUnitB, engineBarracks };

int boxChangedEvents = 0;
int boxSelectedEvents = 0;
boxEngine.Selection.OnSelectionChanged = () => boxChangedEvents++;
boxEngine.Selection.OnActorSelected = _ => boxSelectedEvents++;
Check(boxEngine.SelectInBox(BoxScreenRect.FromCorners(100, 100, 280, 280), engineCandidates, false) == 2 &&
      boxEngine.Selection.IsSelected(boxMarine) && boxEngine.Selection.IsSelected(boxMarine2) &&
      !boxEngine.Selection.IsSelected(boxBarracks),
    "a released marquee selects the units inside it and leaves the building it half-covers");
Check(boxChangedEvents == 1 && boxSelectedEvents == 2,
    "one drag is one `when selection changes` and one Selected per new unit");
Check(boxEngine.SelectInBox(BoxScreenRect.FromCorners(120, 120, 420, 420), engineCandidates, false) == 3 &&
      boxEngine.Selection.IsSelected(boxBarracks),
    "the building joins once the rectangle covers its whole box");
Check(boxEngine.SelectInBox(BoxScreenRect.FromCorners(120, 120, 340, 340), engineCandidates, false) == 2 &&
      !boxEngine.Selection.IsSelected(boxBarracks),
    "shrinking the marquee drops the building again instead of keeping it");

boxEngine.SelectInBox(BoxScreenRect.FromCorners(100, 100, 200, 200), engineCandidates, false);
Check(boxEngine.Selection.Count == 1 && boxEngine.Selection.IsSelected(boxMarine),
    "a small drag leaves just the one unit it covers");
Check(boxEngine.SelectInBox(BoxScreenRect.FromCorners(230, 180, 280, 220), engineCandidates, true) == 2 &&
      boxEngine.Selection.IsSelected(boxMarine) && boxEngine.Selection.IsSelected(boxMarine2),
    "Shift + drag keeps the old selection and adds the units in the new rectangle");
Check(boxEngine.SelectInBox(BoxScreenRect.FromCorners(0, 0, 20, 20), engineCandidates, true) == 2 &&
      boxEngine.Selection.Count == 2,
    "Shift + drag over empty ground changes nothing");
Check(boxEngine.SelectInBox(BoxScreenRect.FromCorners(0, 0, 20, 20), engineCandidates, false) == 0 &&
      boxEngine.Selection.Count == 0,
    "a plain drag over empty ground clears the selection");

Console.WriteLine();

// ------------------------------------------------------------------
// Task 29 Part C: right-click orders
// ------------------------------------------------------------------

Check(RightClickOrders.Classify(false, false, false, true, false) == RightClickTarget.Nothing &&
      RightClickOrders.Classify(false, true, false, true, false) == RightClickTarget.Ground,
    "a right click that missed the world is nothing, and bare ground with a point is ground");
Check(RightClickOrders.Classify(true, true, false, true, true) == RightClickTarget.ResourceNode &&
      RightClickOrders.Classify(true, true, true, true, false) == RightClickTarget.OwnBuilding &&
      RightClickOrders.Classify(true, true, true, false, false) == RightClickTarget.Enemy,
    "a node is a node, a same-player building is your own, and another player's building is an enemy");
Check(RightClickOrders.Classify(true, false, false, true, false) == RightClickTarget.Friendly &&
      RightClickOrders.Classify(true, false, false, false, false) == RightClickTarget.Enemy,
    "the fog grid's player decides friend from enemy");

// A normal scene authors no players, so every actor is on fog player 0 and the grid cannot
// tell friend from enemy. `my Hostile` — what `enemy type` writes and `when all enemies dead`
// reads — is the fallback, so the shipped enemy sheets are attackable with no setup.
var hostileVars = new EventVariables();
var hostileWorker = new FakeActor("Worker");
var hostileZombie = new FakeActor("Zombie");
var hostileCivilian = new FakeActor("Civilian");
hostileVars.SetLocal(hostileZombie, "Hostile", ValueBox.OfBoolean(true));
hostileVars.SetLocal(hostileCivilian, "Hostile", ValueBox.OfBoolean(false));
Check(!RightClickOrders.IsHostile(hostileVars, hostileWorker) &&
      RightClickOrders.IsHostile(hostileVars, hostileZombie) &&
      !RightClickOrders.IsHostile(hostileVars, hostileCivilian) &&
      !RightClickOrders.IsHostile(hostileVars, null),
    "`my Hostile` is the enemy flag, and an actor that never wrote it is not hostile");
Check(RightClickOrders.IsDeclaredEnemy(hostileVars, hostileWorker, hostileZombie) &&
      !RightClickOrders.IsDeclaredEnemy(hostileVars, hostileWorker, hostileCivilian) &&
      !RightClickOrders.IsDeclaredEnemy(hostileVars, hostileWorker, hostileWorker) &&
      !RightClickOrders.IsDeclaredEnemy(hostileVars, hostileZombie, hostileCivilian),
    "a hostile actor is an enemy of a non-hostile one, and two hostiles stay one team");
Check(RightClickOrders.Classify(true, true, false, true, false, hostile: true) == RightClickTarget.Enemy &&
      RightClickOrders.Resolve(true, false, false,
          RightClickOrders.Classify(true, true, false, true, false, hostile: true)) == DefaultOrderKind.Attack &&
      RightClickOrders.Classify(true, true, false, true, false) == RightClickTarget.Friendly &&
      RightClickOrders.Classify(true, true, true, true, false, hostile: true) == RightClickTarget.Enemy &&
      RightClickOrders.Classify(true, true, false, true, true, hostile: true) == RightClickTarget.ResourceNode,
    "a normal scene with no players authored still right-clicks a hostile unit (or building) as attack");
Check(RightClickOrders.Classify(true, true, false, true, false, hidden: true) == RightClickTarget.Ground &&
      RightClickOrders.Classify(true, false, false, true, false, hidden: true) == RightClickTarget.Nothing &&
      RightClickOrders.Classify(true, true, true, true, false, hidden: true) == RightClickTarget.Ground &&
      RightClickOrders.Resolve(true, false, false, RightClickTarget.Ground) == DefaultOrderKind.Move,
    "an actor the fog hides is bare ground: the click moves there instead of attacking it");

Check(RightClickOrders.RuleFor(RightClickTarget.Enemy) == DefaultOrderKind.Attack &&
      RightClickOrders.RuleFor(RightClickTarget.Ground) == DefaultOrderKind.Move &&
      RightClickOrders.RuleFor(RightClickTarget.ResourceNode) == DefaultOrderKind.Gather &&
      RightClickOrders.RuleFor(RightClickTarget.Friendly) == DefaultOrderKind.Repair &&
      RightClickOrders.RuleFor(RightClickTarget.OwnBuilding) == DefaultOrderKind.None &&
      RightClickOrders.RuleFor(RightClickTarget.Nothing) == DefaultOrderKind.None,
    "the table reads enemy -> attack, ground -> move, node -> gather, friendly -> repair");
Check(RightClickOrders.Table.Length == 6 &&
      RightClickOrders.OrderName(DefaultOrderKind.Move) == "move" &&
      RightClickOrders.OrderName(DefaultOrderKind.Attack) == "attack" &&
      RightClickOrders.OrderName(DefaultOrderKind.Rally) == "rally" &&
      RightClickOrders.OrderName(DefaultOrderKind.None) == "",
    "every target has one row and each order writes its canonical name");

Check(RightClickOrders.Resolve(false, false, false, RightClickTarget.Enemy) == DefaultOrderKind.None,
    "an order with nothing selected does nothing");
Check(RightClickOrders.Resolve(true, false, false, RightClickTarget.Enemy) == DefaultOrderKind.Attack &&
      RightClickOrders.Resolve(true, false, false, RightClickTarget.Friendly) == DefaultOrderKind.Repair &&
      RightClickOrders.Resolve(true, false, false, RightClickTarget.Ground) == DefaultOrderKind.Move,
    "units attack an enemy, move to the ground and repair a damaged ally");
Check(RightClickOrders.Resolve(true, true, false, RightClickTarget.Ground) == DefaultOrderKind.Rally &&
      RightClickOrders.Resolve(true, true, false, RightClickTarget.Friendly) == DefaultOrderKind.Rally,
    "a standing building sets a rally point wherever the click landed");
Check(RightClickOrders.Resolve(true, true, false, RightClickTarget.Nothing) == DefaultOrderKind.None,
    "a building gets no rally from a click that missed the world");
Check(RightClickOrders.Resolve(true, true, true, RightClickTarget.Ground) == DefaultOrderKind.Move &&
      RightClickOrders.Resolve(true, true, true, RightClickTarget.Enemy) == DefaultOrderKind.Attack,
    "a lifted building is airborne and takes the unit rules instead of a rally");

var nodeVars = new EventVariables();
var nodeActor = new FakeActor("MineralField");
var plainRock = new FakeActor("Rock");
Check(!RightClickOrders.IsResourceNode(nodeVars, plainRock) &&
      !RightClickOrders.IsResourceNode(nodeVars, null),
    "an actor with no node data is not a resource node");
nodeVars.SetLocal(nodeActor, "NodeAmount", ValueBox.OfNumber(1500));
Check(RightClickOrders.IsResourceNode(nodeVars, nodeActor),
    "`my NodeAmount` tags an actor as a resource node");

// gather / repair: the node is an order, and so is a damaged ally (the follow-up words).
var friendVars = new EventVariables();
var damagedMarine = new FakeActor("DamagedMarine");
var healthyMarine = new FakeActor("HealthyMarine");
var healthlessRock = new FakeActor("Rock");
friendVars.SetLocal(damagedMarine, "MaxHealth", ValueBox.OfNumber(45));
friendVars.SetLocal(damagedMarine, "Health", ValueBox.OfNumber(12));
friendVars.SetLocal(healthyMarine, "MaxHealth", ValueBox.OfNumber(45));
friendVars.SetLocal(healthyMarine, "Health", ValueBox.OfNumber(45));
Check(RightClickOrders.IsDamaged(friendVars, damagedMarine) &&
      !RightClickOrders.IsDamaged(friendVars, healthyMarine) &&
      !RightClickOrders.IsDamaged(friendVars, healthlessRock) &&
      !RightClickOrders.IsDamaged(friendVars, null),
    "`my Health` below `my MaxHealth` is damaged, and an actor with no health is not");
Check(RightClickOrders.Resolve(true, false, false, RightClickTarget.Friendly, targetDamaged: true) == DefaultOrderKind.Repair &&
      RightClickOrders.Resolve(true, false, false, RightClickTarget.Friendly, targetDamaged: false) == DefaultOrderKind.None,
    "a damaged ally is repaired and a healthy one orders nothing");
Check(RightClickOrders.Resolve(true, false, false, RightClickTarget.ResourceNode) == DefaultOrderKind.Gather &&
      RightClickOrders.OrderName(DefaultOrderKind.Gather) == "gather" &&
      RightClickOrders.OrderName(DefaultOrderKind.Repair) == "repair",
    "a resource node is a gather order, and both new orders write their own name");

var workEngine = FreshEngine(new FakeWorld());
var workUnit = new FakeActor("SCV");
workEngine.Orders.StartOrder(workEngine.Variables, workEngine, workUnit,
    new UnitOrder { Kind = UnitOrderKind.Gather, Name = "gather", Target = nodeActor, TargetName = "MineralField" });
Check(workEngine.Orders.CurrentOrderName(workUnit) == "gather" &&
      workEngine.Orders.CurrentOrderOf(workUnit).Kind == UnitOrderKind.Gather &&
      ReferenceEquals(workEngine.Orders.CurrentOrderOf(workUnit).Target, nodeActor),
    "a gather order reads back as gather, not as a move, and keeps the node it was given");
workEngine.Orders.StartOrder(workEngine.Variables, workEngine, workUnit,
    new UnitOrder { Kind = UnitOrderKind.Repair, Name = "repair", Target = healthyMarine, TargetName = "HealthyMarine" });
Check(workEngine.Orders.CurrentOrderName(workUnit) == "repair" &&
      workEngine.Orders.CurrentOrderOf(workUnit).Kind == UnitOrderKind.Repair,
    "a repair order reads back as repair");

var pointOrder = new UnitOrder { Kind = UnitOrderKind.Move, Name = "move", HasPositionTarget = true };
Check(!pointOrder.HasPoint, "an order starts without a point of its own");
pointOrder.SetPoint(120, 0, -40);
Check(pointOrder.HasPoint && pointOrder.PointX == 120 && pointOrder.PointZ == -40,
    "SetPoint keeps the clicked destination on the order itself");

var pointEngine = FreshEngine(new FakeWorld());
var pointUnit = new FakeActor("Marine");
pointEngine.Orders.StartOrder(pointEngine.Variables, pointEngine, pointUnit,
    new UnitOrder { Kind = UnitOrderKind.Move, Name = "move", TargetName = "there", HasPositionTarget = true });
var queuedMove = new UnitOrder { Kind = UnitOrderKind.Move, Name = "move", TargetName = "there", HasPositionTarget = true };
queuedMove.SetPoint(10, 0, 20);
pointEngine.Orders.AddOrder(pointEngine.Variables, pointEngine, pointUnit, queuedMove);
Check(pointEngine.Orders.OrderCount(pointUnit) == 2 &&
      !pointEngine.Orders.CurrentOrderOf(pointUnit).HasPoint,
    "a Shift-queued move waits behind the running order instead of replacing it");
Check(pointEngine.Orders.Complete(pointEngine.Variables, pointEngine, pointUnit) &&
      pointEngine.Orders.CurrentOrderOf(pointUnit) == queuedMove &&
      queuedMove.HasPoint && queuedMove.PointX == 10 && queuedMove.PointZ == 20,
    "the promoted order still carries the point it was given");

Check(RightClickOrders.StartsWalkNow(append: false, hasOrders: true) &&
      RightClickOrders.StartsWalkNow(append: false, hasOrders: false),
    "a replacing click starts the walk even while the unit walks to the previous one");
Check(!RightClickOrders.StartsWalkNow(append: true, hasOrders: true) &&
      RightClickOrders.StartsWalkNow(append: true, hasOrders: false),
    "a Shift click waits behind a running order and walks at once when nothing was running");

var retargetEngine = FreshEngine(new FakeWorld());
var retargetUnit = new FakeActor("Marine");
var firstWalk = new UnitOrder { Kind = UnitOrderKind.Move, Name = "move", TargetName = "there", HasPositionTarget = true };
firstWalk.SetPoint(30, 0, 30);
retargetEngine.Orders.StartOrder(retargetEngine.Variables, retargetEngine, retargetUnit, firstWalk);
var secondWalk = new UnitOrder { Kind = UnitOrderKind.Move, Name = "move", TargetName = "there", HasPositionTarget = true };
secondWalk.SetPoint(-20, 0, 70);
retargetEngine.Orders.StartOrder(retargetEngine.Variables, retargetEngine, retargetUnit, secondWalk);
Check(retargetEngine.Orders.OrderCount(retargetUnit) == 1 &&
      ReferenceEquals(retargetEngine.Orders.CurrentOrderOf(retargetUnit), secondWalk) &&
      secondWalk.PointX == -20 && secondWalk.PointZ == 70,
    "a second click on a walking unit leaves the new order as the one an arrival completes");

var rallyEngine = FreshEngine(new FakeWorld());
var rallyDepot = new FakeActor("Barracks");
rallyEngine.Orders.SetRallyPoint(rallyDepot, null, "there", true, 40, 0, -60);
Check(rallyEngine.Orders.HasRallyPoint(rallyDepot) &&
      rallyEngine.Orders.RallyHasPointOf(rallyDepot) &&
      rallyEngine.Orders.RallyPointOf(rallyDepot) == null,
    "a clicked rally is a point, not an actor");
rallyEngine.Orders.RallyPointPositionOf(rallyDepot, out double rallyX, out double rallyY, out double rallyZ);
Check(rallyX == 40 && rallyY == 0 && rallyZ == -60,
    "the rally keeps the clicked point for the unit trained later");
rallyEngine.Orders.SetRallyPoint(rallyDepot, null, "there");
Check(rallyEngine.Orders.HasRallyPoint(rallyDepot) &&
      !rallyEngine.Orders.RallyHasPointOf(rallyDepot),
    "the `set rally point to there` word still works and carries no stored point");

Console.WriteLine();

// ------------------------------------------------------------------
// Task 29 Part D: the selection as an event value
// ------------------------------------------------------------------

var scopedMarine = new FakeActor("Marine");
var scopedMarine2 = new FakeActor("Marine2");
var scopedBarracks = new FakeActor("Barracks");
Func<object, bool> isScopedBuilding = actor => ReferenceEquals(actor, scopedBarracks);
var mixedSelection = new List<object> { scopedMarine, scopedBarracks, scopedMarine2 };

Check(SelectionInfo.ForScope(mixedSelection, SelectionOrderScope.All, isScopedBuilding).Count == 3 &&
      SelectionInfo.ForScope(mixedSelection, SelectionOrderScope.Units, isScopedBuilding).Count == 2 &&
      SelectionInfo.ForScope(mixedSelection, SelectionOrderScope.Buildings, isScopedBuilding).Count == 1,
    "`selected` takes the whole selection, `selected units` the units and `selected buildings` the buildings");
Check(SelectionInfo.ForScope(mixedSelection, SelectionOrderScope.Buildings, isScopedBuilding)[0] == scopedBarracks &&
      SelectionInfo.ForScope(mixedSelection, SelectionOrderScope.Units, isScopedBuilding)[0] == scopedMarine,
    "the fan-out keeps selection order instead of re-sorting the group");
Check(ReferenceEquals(SelectionInfo.FirstUnit(mixedSelection, isScopedBuilding), scopedMarine) &&
      ReferenceEquals(SelectionInfo.FirstBuilding(mixedSelection, isScopedBuilding), scopedBarracks),
    "`my selected unit` and `my selected building` pick the first of each sort");
Check(SelectionInfo.FirstUnit(new List<object> { scopedBarracks }, isScopedBuilding) == null &&
      SelectionInfo.FirstBuilding(new List<object> { scopedMarine }, isScopedBuilding) == null &&
      SelectionInfo.FirstUnit(null, isScopedBuilding) == null,
    "a selection with nothing of that sort reads nothing rather than guessing");

Check(SelectionInfo.AllUnits(mixedSelection, isScopedBuilding) == false &&
      SelectionInfo.AllBuildings(mixedSelection, isScopedBuilding) == false &&
      SelectionInfo.AllUnits(new List<object> { scopedMarine, scopedMarine2 }, isScopedBuilding) &&
      SelectionInfo.AllBuildings(new List<object> { scopedBarracks }, isScopedBuilding),
    "a mixed selection is neither all units nor all buildings");
Check(!SelectionInfo.AllUnits(new List<object>(), isScopedBuilding) &&
      !SelectionInfo.AllBuildings(new List<object>(), isScopedBuilding) &&
      !SelectionInfo.AllKind(new List<object>(), _ => "Marine", "Marine"),
    "nothing selected is never all of anything, so no card draws for an empty selection");

Check(SelectionInfo.AllKind(new List<object> { scopedMarine, scopedMarine2 },
          _ => "Marine.events", "Marine") &&
      SelectionInfo.AllKind(new List<object> { scopedMarine }, _ => "Marine.events", "marine.events") &&
      !SelectionInfo.AllKind(new List<object> { scopedMarine, scopedBarracks }, _ => "Barracks", "Marine"),
    "`selection is all Marine` matches the .events name, with or without the extension and in any case");
Check(!SelectionInfo.AllKind(new List<object> { scopedMarine }, _ => "", "Marine") &&
      SelectionInfo.NormalizeKind("  Marine.events  ") == "Marine" &&
      SelectionInfo.NormalizeKind(null) == "",
    "an actor with no kind matches nothing, and the kind name is normalised");

Check(SelectionInfo.AllowsOrderScope(ActionVerb.Move) &&
      SelectionInfo.AllowsOrderScope(ActionVerb.Train) &&
      SelectionInfo.AllowsOrderScope(ActionVerb.StopOrder) &&
      SelectionInfo.AllowsOrderScope(ActionVerb.HoldPosition) &&
      SelectionInfo.AllowsOrderScope(ActionVerb.Gather) &&
      SelectionInfo.AllowsOrderScope(ActionVerb.SetRallyPoint),
    "the unit orders are what `selected` may prefix");
Check(!SelectionInfo.AllowsOrderScope(ActionVerb.Print) &&
      !SelectionInfo.AllowsOrderScope(ActionVerb.Select) &&
      !SelectionInfo.AllowsOrderScope(ActionVerb.CameraFollow) &&
      !SelectionInfo.AllowsOrderScope(ActionVerb.Unknown),
    "`set`, `print`, `select` and camera words are not per-actor orders");

var scopeParser = new EventParser();
var scopeMoveProgram = scopeParser.Parse("when every 1 seconds\n  selected units goto there");
var scopeMove = ActionWords.Parse(((RawActionNode)scopeMoveProgram.Events[0].Body[0].Statement).Words, _ => { });
Check(scopeMove.Verb == ActionVerb.Goto && scopeMove.Thing == "there" &&
      scopeMove.HasSelectionScope && scopeMove.SelectionScope == SelectionOrderScope.Units,
    "`selected units goto there` parses as the normal click-walk order plus the unit scope");
var scopeTrainProgram = scopeParser.Parse("when every 1 seconds\n  selected buildings train Marine");
var scopeTrain = ActionWords.Parse(((RawActionNode)scopeTrainProgram.Events[0].Body[0].Statement).Words, _ => { });
Check(scopeTrain.Verb == ActionVerb.Train && scopeTrain.HasSelectionScope &&
      scopeTrain.SelectionScope == SelectionOrderScope.Buildings && scopeTrain.Thing == "Marine",
    "`selected buildings train Marine` is one train order per selected building");
var scopeStopProgram = scopeParser.Parse("when every 1 seconds\n  selected stop");
var scopeStop = ActionWords.Parse(((RawActionNode)scopeStopProgram.Events[0].Body[0].Statement).Words, _ => { });
Check(scopeStop.Verb == ActionVerb.StopOrder && scopeStop.HasSelectionScope &&
      scopeStop.SelectionScope == SelectionOrderScope.All,
    "a bare `selected stop` means the whole selection, units and buildings together");
string scopeRefusal = "";
var scopePrintProgram = scopeParser.Parse("when every 1 seconds\n  selected print \"hi\"");
var scopePrint = ActionWords.Parse(((RawActionNode)scopePrintProgram.Events[0].Body[0].Statement).Words,
    message => scopeRefusal = message);
Check(scopePrint.Verb == ActionVerb.Unknown && !scopePrint.HasSelectionScope &&
      scopeRefusal.Contains("only goes with orders", StringComparison.OrdinalIgnoreCase),
    "a word with no per-actor meaning is refused instead of running once per selected actor");
var scopeBareProgram = scopeParser.Parse("when every 1 seconds\n  selected");
var scopeBare = ActionWords.Parse(((RawActionNode)scopeBareProgram.Events[0].Body[0].Statement).Words, _ => { });
Check(scopeBare.Verb == ActionVerb.Unknown,
    "`selected` on its own is a mistake, not an empty order");

var selectionWorld = new FakeWorld();
var selectionMarine = new FakeActor("Marine");
var selectionMarine2 = new FakeActor("Marine2");
var selectionBarracks = new FakeActor("Barracks");
selectionWorld.AddActor(selectionMarine);
selectionWorld.AddActor(selectionMarine2);
selectionWorld.AddActor(selectionBarracks);
var selectionEngine = FreshEngine(selectionWorld);
selectionEngine.AddSheet(selectionMarine, parser.Parse("when me appears\n  set Ready to 1"), "Marine.events");
selectionEngine.AddSheet(selectionMarine2, parser.Parse("when me appears\n  set Ready to 1"), "Marine.events");
selectionEngine.AddSheet(selectionBarracks, parser.Parse("when me appears\n  set Ready to 1"), "Barracks.events");
selectionEngine.Tick(0);
selectionEngine.Construction.RegisterPlaced(selectionBarracks, "Barracks", selectionEngine.Variables);
Check(selectionEngine.IsBuildingActor(selectionBarracks) && !selectionEngine.IsBuildingActor(selectionMarine),
    "the build registry is what makes a selected actor a building");
Check(!selectionEngine.IsBuildingActor(null) && !selectionEngine.IsBuildingActor(new GlobalHost()),
    "the global Game sheet is never a building");

var selectionContext = new EventContext
{
    Variables = selectionEngine.Variables,
    World = selectionWorld,
    Runtime = selectionEngine,
};
selectionEngine.Selection.ReplaceSelection(new object[] { selectionMarine, selectionBarracks });
Check(selectionContext.ReadMy("selected count").AsNumber() == 2 &&
      selectionContext.ReadMy("selection count").AsNumber() == 2,
    "`my selected count` and `my selection count` read the live selection size");
Check(selectionContext.ReadMy("selected unit").AsText() == "Marine" &&
      selectionContext.ReadMy("selected building").AsText() == "Barracks",
    "a mixed selection names its unit and its building separately");
Check(selectionContext.ReadMy("selected kind").AsText() == "Marine",
    "`my selected kind` is the .events name a shared card branches on, not the actor's own name");
Check(!selectionEngine.SelectionAllUnits && !selectionEngine.SelectionAllBuildings,
    "a mixed selection is neither card");

selectionEngine.Selection.ReplaceSelection(new object[] { selectionMarine, selectionMarine2 });
Check(selectionEngine.SelectionAllUnits &&
      selectionEngine.SelectionAllKind("Marine") &&
      selectionEngine.SelectionAllKind("marine.events") &&
      !selectionEngine.SelectionAllKind("Barracks"),
    "two Marines are all units and all one kind");
selectionEngine.Selection.ReplaceSelection(new object[] { selectionBarracks });
Check(selectionEngine.SelectionAllBuildings && !selectionEngine.SelectionAllUnits,
    "one building is the building card");
selectionEngine.Selection.Clear();
Check(!selectionEngine.SelectionAllUnits && !selectionEngine.SelectionAllBuildings &&
      !selectionEngine.SelectionAllKind("Marine") &&
      selectionContext.ReadMy("selected unit").AsText() == "" &&
      selectionContext.ReadMy("selected building").AsText() == "" &&
      selectionContext.ReadMy("selected count").AsNumber() == 0,
    "an empty selection reads blank values and matches no card");

var allUnitsCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  selection is all units").Events[0].Body[0].Words);
Check(allUnitsCondition.Kind == ConditionKind.SelectionAllIs && allUnitsCondition.Thing == "units" &&
      allUnitsCondition.Name == "",
    "`selection is all units` parses to the selection-kind condition");
var allBuildingsCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  selection is all buildings").Events[0].Body[0].Words);
Check(allBuildingsCondition.Kind == ConditionKind.SelectionAllIs && allBuildingsCondition.Thing == "buildings",
    "`selection is all buildings` asks for the building card");
var allMarinesCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  selection is all Marine").Events[0].Body[0].Words);
Check(allMarinesCondition.Kind == ConditionKind.SelectionAllIs && allMarinesCondition.Name == "Marine" &&
      allMarinesCondition.Thing == "",
    "`selection is all Marine` keeps the kind name to compare with");
Check(!Conditions.Evaluate(allMarinesCondition, selectionContext),
    "an empty selection fails `selection is all Marine`");
selectionEngine.Selection.ReplaceSelection(new object[] { selectionMarine, selectionMarine2 });
Check(Conditions.Evaluate(allMarinesCondition, selectionContext) &&
      Conditions.Evaluate(allUnitsCondition, selectionContext) &&
      !Conditions.Evaluate(allBuildingsCondition, selectionContext),
    "the condition reads the live selection: two Marines pass the unit and Marine forms, not the building form");
selectionEngine.Selection.ReplaceSelection(new object[] { selectionBarracks });
Check(Conditions.Evaluate(allBuildingsCondition, selectionContext) &&
      !Conditions.Evaluate(allUnitsCondition, selectionContext) &&
      !Conditions.Evaluate(allMarinesCondition, selectionContext),
    "a selected building passes only the building form");

var selectedValueProgram = parser.Parse("when game starts\n  set Kind to my selected kind");
var selectedValueSet = (SetNode)selectedValueProgram.Events[0].Body[0].Statement;
Check(selectedValueSet.Value is VariableValue selectedKindValue &&
      selectedKindValue.Owner == "my" && selectedKindValue.Name == "selected kind",
    "`my selected kind` parses as one value, like `my current order`");
var selectedCountProgram = parser.Parse("when game starts\n  set Count to my selected count");
var selectedCountSet = (SetNode)selectedCountProgram.Events[0].Body[0].Statement;
Check(selectedCountSet.Value is VariableValue selectedCountValue &&
      selectedCountValue.Owner == "my" && selectedCountValue.Name == "selected count",
    "`my selected count` parses as one value");

var selectedCountCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  my selected count is 2").Events[0].Body[0].Words);
Check(selectedCountCondition.Kind == ConditionKind.Equal &&
      selectedCountCondition.Name == "selected count",
    "`my selected count is 2` compares the live count instead of an unset variable called \"selected\"");
var selectedKindCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  my selected kind is Marine").Events[0].Body[0].Words);
Check(selectedKindCondition.Kind == ConditionKind.Equal &&
      selectedKindCondition.Name == "selected kind",
    "`my selected kind is Marine` compares the .events name");
selectionEngine.Selection.ReplaceSelection(new object[] { selectionMarine, selectionMarine2 });
Check(Conditions.Evaluate(selectedCountCondition, selectionContext) &&
      Conditions.Evaluate(selectedKindCondition, selectionContext),
    "both selection conditions read two Marines correctly");
selectionEngine.Selection.ReplaceSelection(new object[] { selectionBarracks });
Check(!Conditions.Evaluate(selectedCountCondition, selectionContext) &&
      !Conditions.Evaluate(selectedKindCondition, selectionContext),
    "a selected Barracks fails the count and the Marine-kind test");

Console.WriteLine();

// ------------------------------------------------------------------
// Task 29 Part E (first slice): the production numbers a command card needs
// ------------------------------------------------------------------

var capVars = new EventVariables();
Check(ProductionManager.ResolveQueueCap(capVars, "Barracks") == ProductionManager.DefaultQueueCap &&
      ProductionManager.DefaultQueueCap == 5,
    "a building with no cap data holds five orders");
capVars.SetGlobal(ProductionManager.DefaultQueueCapVariable, ValueBox.OfNumber(3));
Check(ProductionManager.ResolveQueueCap(capVars, "Barracks") == 3,
    "`ProductionQueueCap` caps every building's queue");
capVars.SetGlobal("BarracksQueueCap", ValueBox.OfNumber(2));
Check(ProductionManager.ResolveQueueCap(capVars, "Barracks") == 2 &&
      ProductionManager.ResolveQueueCap(capVars, "Gateway") == 3,
    "`<Building>QueueCap` wins for that building and leaves the others alone");
capVars.SetGlobal("BarracksQueueCap", ValueBox.OfNumber(-4));
Check(ProductionManager.ResolveQueueCap(capVars, "Barracks") == 0 &&
      ProductionManager.ResolveQueueCap(capVars, "") == 3,
    "a negative cap reads as zero, and a building with no name uses the global");

var capEngine = FreshEngine(new FakeWorld());
var capBarracks = new FakeActor("Barracks");
capEngine.Variables.SetGlobal("BarracksQueueCap", ValueBox.OfNumber(2));
Check(capEngine.Production.CanEnqueue(capEngine.Variables, capBarracks),
    "a building that never trained has room for its first order");
Check(!capEngine.Production.CanEnqueue(capEngine.Variables, null),
    "nothing selected has no queue and no room");
Check(capEngine.Production.Enqueue(capEngine.Variables, capEngine, capBarracks, "Barracks", "Marine") &&
      capEngine.Production.CanEnqueue(capEngine.Variables, capBarracks),
    "the first order fits and the queue still has room");
Check(capEngine.Production.Enqueue(capEngine.Variables, capEngine, capBarracks, "Barracks", "Firebat") &&
      !capEngine.Production.CanEnqueue(capEngine.Variables, capBarracks),
    "the second order fills a cap of two");
Check(!capEngine.Production.Enqueue(capEngine.Variables, capEngine, capBarracks, "Barracks", "Ghost") &&
      capEngine.Production.QueueCount(capBarracks) == 2,
    "an order past the cap is refused and the queue is left alone");
Check(capEngine.Production.QueueCapOf(capEngine.Variables, capBarracks) == 2,
    "`my queue cap` reads the cap the building actually uses");

var timeEngine = FreshEngine(new FakeWorld());
var timeBarracks = new FakeActor("Barracks");
timeEngine.Variables.SetGlobal("MarineBuildTime", ValueBox.OfNumber(7));
timeEngine.Production.Enqueue(timeEngine.Variables, timeEngine, timeBarracks, "Barracks", "Marine");
Check(timeEngine.Production.CurrentDurationOf(timeBarracks) == 7 &&
      ProductionManager.ResolveBuildTime(timeEngine.Variables, "Marine", "Barracks") == 7,
    "`my train time` is the data-driven build time of the unit being trained");
timeEngine.Production.Enqueue(timeEngine.Variables, timeEngine, timeBarracks, "Barracks", "Firebat");
Check(timeEngine.Production.CurrentDurationOf(timeBarracks) == 7 &&
      timeEngine.Production.RemainingOf(timeBarracks) == 7,
    "a queued second unit does not change the active train time");
var emptyBarracks = new FakeActor("EmptyBarracks");
Check(timeEngine.Production.CurrentDurationOf(emptyBarracks) == 0 &&
      timeEngine.Production.CurrentDurationOf(null) == 0,
    "an idle building reads a train time of zero");

var cardContext = new EventContext
{
    Variables = timeEngine.Variables,
    World = timeEngine.World,
    Runtime = timeEngine,
    Me = timeBarracks,
};
Check(cardContext.ReadMy("train time").AsNumber() == 7 &&
      cardContext.ReadMy("queue cap").AsNumber() == ProductionManager.DefaultQueueCap,
    "a card reads `my train time` and `my queue cap` on the building's own sheet");
Check(cardContext.ReadMy("queue count").AsNumber() == 2 &&
      cardContext.ReadMy("train left").AsNumber() == 7,
    "`my queue count` and `my train left` are the live numbers a Train button shows");
timeEngine.Production.Tick(timeEngine, 0);
timeEngine.Production.Tick(timeEngine, 2.5);
Check(cardContext.ReadMy("train left").AsNumber() == 5,
    "`my train left` counts down in whole seconds, so a bind can print it as text");
var idleContext = new EventContext
{
    Variables = timeEngine.Variables,
    World = timeEngine.World,
    Runtime = timeEngine,
    Me = emptyBarracks,
};
Check(idleContext.ReadMy("queue count").AsNumber() == 0 &&
      idleContext.ReadMy("train left").AsNumber() == 0,
    "an idle building reads no queued units and no seconds left");

var roomCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  queue has room").Events[0].Body[0].Words);
Check(roomCondition.Kind == ConditionKind.QueueHasRoom,
    "`queue has room` parses to the queue-cap condition");
var roomEngine = FreshEngine(new FakeWorld());
var roomBarracks = new FakeActor("Barracks");
var roomContext = new EventContext
{
    Variables = roomEngine.Variables,
    World = roomEngine.World,
    Runtime = roomEngine,
    Me = roomBarracks,
};
Check(Conditions.Evaluate(roomCondition, roomContext),
    "an empty queue passes `queue has room`");
roomEngine.Production.Enqueue(roomEngine.Variables, roomEngine, roomBarracks, "Barracks", "Marine");
Check(Conditions.Evaluate(roomCondition, roomContext),
    "one order in a five-slot queue still has room");
roomEngine.Variables.SetGlobal("BarracksQueueCap", ValueBox.OfNumber(1));
Check(!Conditions.Evaluate(roomCondition, roomContext),
    "the condition reads the cap live, so tightening it greys the button immediately");

var trainTimeProgram = parser.Parse("when game starts\n  set T to my train time");
var trainTimeSet = (SetNode)trainTimeProgram.Events[0].Body[0].Statement;
Check(trainTimeSet.Value is VariableValue trainTimeValue &&
      trainTimeValue.Owner == "my" && trainTimeValue.Name == "train time",
    "`my train time` parses as one value");
var queueCapProgram = parser.Parse("when game starts\n  set C to my queue cap");
var queueCapSet = (SetNode)queueCapProgram.Events[0].Body[0].Statement;
Check(queueCapSet.Value is VariableValue queueCapValue &&
      queueCapValue.Owner == "my" && queueCapValue.Name == "queue cap",
    "`my queue cap` parses as one value");
var queueCountProgram = parser.Parse("when game starts\n  set C to my queue count");
var queueCountSet = (SetNode)queueCountProgram.Events[0].Body[0].Statement;
Check(queueCountSet.Value is VariableValue queueCountValue &&
      queueCountValue.Owner == "my" && queueCountValue.Name == "queue count",
    "`my queue count` parses as one value");
var trainLeftProgram = parser.Parse("when game starts\n  set L to my train left");
var trainLeftSet = (SetNode)trainLeftProgram.Events[0].Body[0].Statement;
Check(trainLeftSet.Value is VariableValue trainLeftValue &&
      trainLeftValue.Owner == "my" && trainLeftValue.Name == "train left",
    "`my train left` parses as one value");

// A building's own lift height, so the L key and the card's Lift button rise the same amount.
var liftHeightVars = new EventVariables();
Check(LiftOffManager.ResolveHeight(liftHeightVars, null, 0) == LiftOffManager.DefaultHeight,
    "`lift off` still falls back to the default height");
liftHeightVars.SetGlobal(LiftOffManager.HeightVariable, ValueBox.OfNumber(120));
Check(LiftOffManager.ResolveHeight(liftHeightVars, null, 0) == 120,
    "`LiftOffHeight` sets the rise height for every building");
Check(LiftOffManager.ResolveHeight(liftHeightVars, null, 40) == 40,
    "a height written on the word wins over the global");
var liftHeightActor = new FakeActor("Barracks");
liftHeightVars.SetLocal(liftHeightActor, LiftOffManager.LiftHeightVariable, ValueBox.OfNumber(20));
Check(LiftOffManager.ResolveHeight(liftHeightVars, liftHeightActor, 0) == 20 &&
      LiftOffManager.ResolveHeight(liftHeightVars, null, 0) == 120,
    "`my LiftHeight` wins for that building and leaves every other building on the global");
liftHeightVars.SetLocal(liftHeightActor, LiftOffManager.LiftHeightVariable, ValueBox.OfNumber(0));
Check(LiftOffManager.ResolveHeight(liftHeightVars, liftHeightActor, 0) == 120,
    "a LiftHeight of zero counts as unset, like every other height");

// The shipped command card (Task 29 Part E) must stay a sheet the language can actually read.
var cardSheet = parser.Parse(File.ReadAllText("Source/Game/GameFiles/CommandCard.events"));
Check(cardSheet.Events.Count >= 12,
    "the shipped command-card sheet parses into its layout, button and refresh blocks");

int cardActions = 0;
bool cardUnknown = false;
bool cardSetButton = false;
bool cardQueueGate = false;
bool cardAllUnits = false;
foreach (var cardEvent in cardSheet.Events)
{
    foreach (var cardLine in cardEvent.Body)
    {
        if (cardLine.Statement is SetButtonEnabledNode)
            cardSetButton = true;
        if (cardLine.IsCondition)
        {
            var cardCondition = Conditions.Parse(cardLine.Words);
            if (cardCondition.Kind == ConditionKind.QueueHasRoom)
                cardQueueGate = true;
            if (cardCondition.Kind == ConditionKind.SelectionAllIs && cardCondition.Thing == "units")
                cardAllUnits = true;
            if (cardCondition.Kind == ConditionKind.Unknown)
                cardUnknown = true;
        }
        if (cardLine.Statement is RawActionNode cardRaw)
        {
            cardActions++;
            if (ActionWords.Parse(cardRaw.Words, _ => { }).Verb == ActionVerb.Unknown)
                cardUnknown = true;
        }
    }
}
Check(!cardUnknown,
    "every action and condition line in the command card is a word the language knows");
Check(cardActions >= 10 && cardSetButton && cardQueueGate && cardAllUnits,
    "the card orders the selection, greys its buttons and gates Train on the queue cap");

// The shipped Barracks sheet (Task 29 Part E follow-up): its hotkeys are selection-scoped, its
// finished unit reaches the map, and its Train button shows the queue as numbers.
var barracksText = File.ReadAllText("Source/Game/GameFiles/Barracks.events");
var barracksShip = parser.Parse(barracksText);
bool ShipBlockIsScoped(string key)
{
    foreach (var shipEvent in barracksShip.Events)
    {
        if (shipEvent.Trigger.Count < 3 ||
            shipEvent.Trigger[0].Text != key || shipEvent.Trigger[1].Text != "is" ||
            shipEvent.Trigger[2].Text != "pressed")
            continue;
        foreach (var line in shipEvent.Body)
            if (line.IsCondition && Conditions.Parse(line.Words).Kind == ConditionKind.Selected)
                return true;
        return false;
    }
    return false;
}
Check(ShipBlockIsScoped("W") && ShipBlockIsScoped("L") && ShipBlockIsScoped("K"),
    "the Barracks hotkeys only fire while the building is selected");
ActionSpec shipSpawn = null;
foreach (var shipEvent in barracksShip.Events)
    foreach (var line in shipEvent.Body)
        if (line.Statement is RawActionNode shipRaw)
        {
            var shipSpec = ActionWords.Parse(shipRaw.Words, _ => { });
            if (shipSpec.Verb == ActionVerb.Spawn)
                shipSpawn = shipSpec;
        }
Check(shipSpawn != null && shipSpawn.Thing == "Marine" && shipSpawn.To == "me",
    "a trained Marine is spawned at the building, so production ends with a unit on the map");
Check(barracksText.Contains("bind TrainMarineButton to my queue count and my train left") &&
      barracksText.Contains("set my LiftHeight to 20"),
    "the sheet shows the queue numbers on Train and lifts to its own authored height");

var cardTrainProgram = cardSheet;
ActionSpec CardSpec(string button)
{
    foreach (var cardEvent in cardTrainProgram.Events)
    {
        bool namesButton = false;
        bool isPressed = false;
        foreach (var token in cardEvent.Trigger)
        {
            if (token.Text == button)
                namesButton = true;
            if (token.Text == "pressed")
                isPressed = true;
        }
        if (!namesButton || !isPressed)
            continue;
        foreach (var cardLine in cardEvent.Body)
            if (cardLine.Statement is RawActionNode raw)
            {
                var parsed = ActionWords.Parse(raw.Words, _ => { });
                // Skip the diagnostic print each card button now carries; the order is the word
                // the test is about.
                if (parsed.Verb != ActionVerb.Print && parsed.Verb != ActionVerb.Unknown)
                    return parsed;
            }
    }
    return new ActionSpec();
}

var cardTrain = CardSpec("TrainMarineButton");
Check(cardTrain.Verb == ActionVerb.Train && cardTrain.Thing == "Marine" &&
      cardTrain.HasSelectionScope && cardTrain.SelectionScope == SelectionOrderScope.Buildings,
    "the card's Train button queues a Marine at every selected building");
var cardStop = CardSpec("StopButton");
Check(cardStop.Verb == ActionVerb.StopOrder && cardStop.HasSelectionScope &&
      cardStop.SelectionScope == SelectionOrderScope.Units,
    "the card's Stop button stops the selected units");
var cardLift = CardSpec("LiftButton");
Check(cardLift.Verb == ActionVerb.LiftOff && cardLift.SelectionScope == SelectionOrderScope.Buildings,
    "the card's Lift button lifts every selected building off");
var cardResearch = CardSpec("ResearchButton");
Check(cardResearch.Verb == ActionVerb.Research && cardResearch.Thing == "Stim Pack",
    "the card's Research button queues the named upgrade");

// Task 29 Part E (scene-authored buildings): a building dropped into a scene by hand was never
// placed by the build registry, so `set my Building to 1` is what makes the building card, the
// selection words and the right-click rally see it.
Check(ConstructionManager.IsMarkVariable("Building") &&
      ConstructionManager.IsMarkVariable("building") &&
      !ConstructionManager.IsMarkVariable("Unit") &&
      !ConstructionManager.IsMarkVariable(null),
    "`my Building` accepts both spellings and nothing else");
var markVars = new EventVariables();
var markedActor = new FakeActor("Barracks");
var unmarkedActor = new FakeActor("Marine");
Check(!ConstructionManager.IsMarkedBuilding(markVars, markedActor),
    "an actor that never wrote `my Building` is not a building");
markVars.SetLocal(markedActor, "Building", ValueBox.OfNumber(1));
Check(ConstructionManager.IsMarkedBuilding(markVars, markedActor) &&
      !ConstructionManager.IsMarkedBuilding(markVars, unmarkedActor),
    "`set my Building to 1` marks that actor alone");
markVars.SetLocal(markedActor, "Building", ValueBox.OfText("off"));
Check(!ConstructionManager.IsMarkedBuilding(markVars, markedActor),
    "`my Building` follows the same flag rules as `my Selectable`");
markVars.SetLocal(markedActor, "Building", ValueBox.OfBoolean(true));
Check(ConstructionManager.IsMarkedBuilding(markVars, markedActor) &&
      !ConstructionManager.IsMarkedBuilding(null, markedActor) &&
      !ConstructionManager.IsMarkedBuilding(markVars, null),
    "a true flag marks the building; missing variables or actors never do");

var markEngine = FreshEngine(new FakeWorld());
var sceneBuilding = new FakeActor("Barracks");
var sceneUnit = new FakeActor("Marine");
Check(!markEngine.IsBuildingActor(sceneBuilding),
    "a hand-dropped building is not a building until its sheet says so");
markEngine.Variables.SetLocal(sceneBuilding, "Building", ValueBox.OfNumber(1));
Check(markEngine.IsBuildingActor(sceneBuilding) && !markEngine.IsBuildingActor(sceneUnit) &&
      !markEngine.IsBuildingActor(null),
    "the runtime's single building answer honours `my Building` with no registry or queue");

var barracksSheet = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Barracks.events"));
bool barracksMarked = false;
foreach (var barracksEvent in barracksSheet.Events)
    foreach (var barracksLine in barracksEvent.Body)
        if (barracksLine.Statement is SetNode barracksSet &&
            barracksSet.Target.Owner == "my" &&
            ConstructionManager.IsMarkVariable(barracksSet.Target.Name))
            barracksMarked = true;
Check(barracksMarked,
    "the shipped Barracks marks itself a building on its first frame");
    }
}
