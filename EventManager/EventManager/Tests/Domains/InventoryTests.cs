using Game;
using System.Text;
using System.Text.Json;

// Bag, equip and the acceptance loop that picks up, equips and damages.
partial class Program
{
    static void RunInventoryTests()
    {
// ------------------------------------------------------------------
// Task 8 Part A: the bag (add / remove / has, `my bag` as text, possessive reads)
// ------------------------------------------------------------------

var removeSpec = parser.Parse("when me appears\n  remove Potion from my bag\n");
var removeNode = (BagRemoveNode)removeSpec.Events[0].Body[0].Statement!;
Check(removeNode.Thing == "Potion", "`remove Potion from my bag` parses to a BagRemoveNode");
ExpectParseError("when me appears\n  remove Potion\n", "looks like", "`remove` without `from my bag` is a friendly error");
ExpectParseError("when me appears\n  remove from my bag\n", "looks like", "`remove` needs a thing to remove");

var bagTextSpec = parser.Parse("when me appears\n  set text of BagLabel to my bag\n");
var setTextNode = (SetTextNode)bagTextSpec.Events[0].Body[0].Statement!;
Check(setTextNode.Value is VariableValue bv && bv.Owner == "my" && bv.Name == "bag",
    "`set text of BagLabel to my bag` reads `my bag` as a value");

var possessiveSpec = parser.Parse("when me appears\n  set Dmg to other's damage\n");
var possessiveSet = (SetNode)possessiveSpec.Events[0].Body[0].Statement!;
Check(possessiveSet.Value is VariableValue pv && pv.Owner == "other" && pv.Name == "damage",
    "`other's damage` parses as a possessive read");

// runtime: the bag holds things by name and count via the `add ... to my bag` word
var bagRun = FreshEngine(new FakeWorld());
var bagPlayer = new FakeActor("Player");
bagRun.AddSheet(bagPlayer, parser.Parse("when game starts\n  add Sword to my bag\n  add Sword to my bag\n  add Potion to my bag"));
bagRun.SessionStarted();
bagRun.Tick(0);
Check(bagRun.BagText(bagPlayer) == "Sword x2, Potion",
    "two Swords and a Potion read back as \"Sword x2, Potion\"");
Check(bagRun.BagHas(bagPlayer, "Sword") && bagRun.BagHas(bagPlayer, "Potion") &&
      !bagRun.BagHas(bagPlayer, "Shield"),
    "`my bag has <thing>` reflects the bag contents after `add`");

// `my bag` evaluates to the bag text summary (what `set text of BagLabel to my bag` writes)
var bagCtx = new EventContext { Variables = bagRun.Variables, Me = bagPlayer, Runtime = bagRun };
Check(bagCtx.Evaluate(new VariableValue { Owner = "my", Name = "bag" }).AsText() == "Sword x2, Potion",
    "`my bag` evaluates to the bag text summary");

// Task_FPS Phase 6 Part A: `my bag count of <thing>` — the stack number as a value, and the
// three item-footprint fields `ItemData.events` may now author.
var countSpec = parser.Parse("when me appears\n  set Count to my bag count of Sword\n");
var countSet = (SetNode)countSpec.Events[0].Body[0].Statement!;
Check(countSet.Value is VariableValue countValue && countValue.Owner == "my" &&
      countValue.Name == "bag count of Sword",
    "`my bag count of Sword` parses to one value read");
ExpectParseError("when me appears\n  set Count to my bag count of\n", "needs an item name",
    "a bare `my bag count of` is a friendly error, not an unset variable called `bag`");

var countEngine = FreshEngine(new FakeWorld());
var countedPlayer = new FakeActor("Player");
countEngine.AddSheet(countedPlayer, parser.Parse(@"
when game starts
  add Sword to my bag
  add Sword to my bag
  add Sword to my bag
  set Counted to my bag count of Sword
when Q is pressed
  remove Sword from my bag
  set CountedAfterRemove to my bag count of Sword
  set CountedMissing to my bag count of Shield
  set CountedLowercase to my bag count of sword"));
countEngine.SessionStarted();
countEngine.Tick(0);
Check(countEngine.Variables.GetGlobal("Counted").AsNumber() == 3,
    "`my bag count of Sword` reads 3 after three `add Sword to my bag` lines");
countEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
countEngine.Tick(1);
Check(countEngine.Variables.GetGlobal("CountedAfterRemove").AsNumber() == 2,
    "the count follows `remove Sword from my bag` (3 -> 2)");
Check(countEngine.Variables.GetGlobal("CountedMissing").AsNumber() == 0,
    "an item the bag does not hold reads 0, not an unset variable");
Check(countEngine.Variables.GetGlobal("CountedLowercase").AsNumber() == 2,
    "the item name matches however it is cased (`sword` reads the `Sword` stack)");

// ...and `my bag has` agrees with it: one bag, one casing rule for every bag word, so the count
// can never see a stack the `has` gate calls empty.
var casingEngine = FreshEngine(new FakeWorld());
var casingPlayer = new FakeActor("Player");
casingEngine.AddSheet(casingPlayer, parser.Parse(@"
when game starts
  add Sword to my bag
  add Potion to my bag
  my bag has sword
  set LowercaseHas to 1
  set LowercaseCount to my bag count of SWORD
  set CapitalizedCount to my bag count of potion
when Q is pressed
  remove sword from my bag
  set CountAfterRemove to my bag count of Sword"));
casingEngine.SessionStarted();
casingEngine.Tick(0);
Check(casingEngine.Variables.GetGlobal("LowercaseHas").AsNumber() == 1 &&
      casingEngine.Variables.GetGlobal("LowercaseCount").AsNumber() == 1 &&
      casingEngine.Variables.GetGlobal("CapitalizedCount").AsNumber() == 1,
    "`my bag has sword` and `my bag count of SWORD` see the stack `Sword` was added as");
casingEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
casingEngine.Tick(1);
Check(casingEngine.Variables.GetGlobal("CountAfterRemove").AsNumber() == 0 &&
      !casingEngine.BagHas(casingPlayer, "Sword") && !casingEngine.BagHas(casingPlayer, "sword"),
    "`remove sword from my bag` empties the `Sword` stack, like every other bag word");

// The count is a number, so it reads as a comparison too — the shape the registry promises.
var countCondSpec = parser.Parse(@"
when every 1 seconds
  my bag count of Potion is higher than 2
  set Anything to 1");
var countCond = Conditions.Parse(countCondSpec.Events[0].Body[0].Words);
Check(countCond.Kind == ConditionKind.Higher && countCond.Owner == "my" &&
      countCond.Name == "bag count of Potion",
    "`my bag count of Potion is higher than 2` parses to the count read with its threshold");

var countCondEngine = FreshEngine(new FakeWorld());
var countCondPlayer = new FakeActor("Player");
countCondEngine.AddSheet(countCondPlayer, parser.Parse(@"
when game starts
  add Potion to my bag
  add Potion to my bag
  add Potion to my bag
  my bag count of Potion is higher than 2
  set HighGate to 1
  my bag count of Potion is 2
  set TwoGate to 1
  my bag count of Shield is 0
  set EmptyGate to 1
when Q is pressed
  remove Potion from my bag
  my bag count of Potion is higher than 2
  set HighAfterRemove to 1"));
countCondEngine.SessionStarted();
countCondEngine.Tick(0);
Check(countCondEngine.Variables.GetGlobal("HighGate").AsNumber() == 1 &&
      countCondEngine.Variables.GetGlobal("TwoGate").Kind == ValueKind.None &&
      countCondEngine.Variables.GetGlobal("EmptyGate").AsNumber() == 1,
    "the count gates as a number: 3 is higher than 2, is not 2, and a missing item is 0");
countCondEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
countCondEngine.Tick(1);
Check(countCondEngine.Variables.GetGlobal("HighAfterRemove").Kind == ValueKind.None,
    "after a `remove` the same gate reads 2 and stops passing");

// The footprint fields: an absent one keeps 1x1 / no stacking, so a base authored before Part A
// still fits a grid — and a hand-authored item with no base row at all falls back to the same
// numbers in `ItemBase`.
var footprintParser = new EventParser();
ItemData.LoadData(footprintParser.Parse(@"
when game starts
  set CrateDamage to 0
  set CrateWidth to 2
  set CrateHeight to 2
  set CrateMaxStack to 5
  set BananaArmor to 1"));
Check(ItemData.TryGet(null, "Crate", out ItemBase sizedCrate) &&
      sizedCrate.Width == 2 && sizedCrate.Height == 2 && sizedCrate.MaxStack == 5,
    "`<Base>Width` / `<Base>Height` / `<Base>MaxStack` load through the shared data table");
Check(ItemData.TryGet(null, "Banana", out ItemBase unsizedBanana) &&
      unsizedBanana.Width == 1 && unsizedBanana.Height == 1 && unsizedBanana.MaxStack == 1,
    "a base that authors no footprint is 1x1 and does not stack");
Check(!ItemData.TryGet(null, "Ghost", out _),
    "an item with no base row has no footprint either — `ItemBase`'s 1x1 defaults are the fallback");
ItemData.LoadData(footprintParser.Parse(File.ReadAllText("Source/Game/GameFiles/ItemData.events")));
Check(ItemData.TryGet(null, "Sword", out ItemBase shippedSword) && shippedSword.Width == 1 &&
      shippedSword.Height == 2 && shippedSword.MaxStack == 1,
    "the shipped ItemData.events carries the three fields (a sword is 1x2, not a stack)");
Check(ItemData.TryGet(null, "Ring", out ItemBase shippedRing) && shippedRing.Width == 1 &&
      shippedRing.Height == 1 && shippedRing.MaxStack == 1,
    "the shipped Ring is 1x1");

// ------------------------------------------------------------------
// Task_FPS Phase 6 Part B: the 2-D inventory grid and its two words
// ------------------------------------------------------------------

// The pure model first: a footprint owns its cells, and every refusal is a value, not a throw.
var grid = new GridInventory(4, 3);
Check(grid.TryPlace("Crate", 0, 0, 2, 2, 1, out GridItem crate) &&
      grid.ItemAt(0, 0) == crate && grid.ItemAt(1, 1) == crate && grid.ItemAt(2, 0) == null,
    "a 2x2 item covers four cells, and the cells beside it stay free");
Check(grid.CountOf("Crate") == 1 && grid.Items.Count == 1,
    "`CountOf` counts the stack, not the cells it covers");
Check(!grid.TryPlace("Crate", 1, 1, 2, 2, 1, out _) && grid.LastRefusal == GridRefusal.CellTaken,
    "a placement that would overlap a footprint is refused as `CellTaken`");
Check(!grid.TryPlace("Crate", 3, 0, 2, 2, 1, out _) && grid.LastRefusal == GridRefusal.OutOfBounds,
    "a footprint that runs off the grid is refused as `OutOfBounds`");

// Auto-place takes the first free cells, row by row.
var autoGrid = new GridInventory(3, 2);
Check(autoGrid.TryAutoPlace("Potion", 1, 1, 1, out GridItem firstPotion) &&
      firstPotion.X == 0 && firstPotion.Y == 0 &&
      autoGrid.TryAutoPlace("Potion", 1, 1, 1, out GridItem secondPotion) &&
      secondPotion.X == 1 && secondPotion.Y == 0,
    "`TryAutoPlace` fills the first free cells, row by row");
Check(autoGrid.TryAutoPlace("Shield", 2, 1, 1, out GridItem shield) &&
      shield.X == 0 && shield.Y == 1,
    "...and drops to the next row when a 2-wide item cannot start at the free column");

// Stacking stops at MaxStack and starts a second stack instead.
var stackGrid = new GridInventory(2, 1);
Check(stackGrid.TryAutoPlace("Potion", 1, 1, 2, out _) &&
      stackGrid.TryAutoPlace("Potion", 1, 1, 2, out _) &&
      stackGrid.CountOf("Potion") == 2 && stackGrid.Items.Count == 1,
    "`MaxStack 2` fills one cell to two before a second cell is used");
Check(stackGrid.TryAutoPlace("Potion", 1, 1, 2, out GridItem thirdPotion) &&
      thirdPotion.Count == 1 && stackGrid.Items.Count == 2,
    "...and the third Potion starts a new stack because the first is full");

// Removal works from any cell of the item and frees exactly its cells.
var removeGrid = new GridInventory(3, 1);
removeGrid.TryPlace("Crate", 0, 0, 2, 1, 1, out _);
GridItem removedCrate = removeGrid.RemoveAt(1);
Check(removedCrate != null && removedCrate.Name == "Crate" &&
      removeGrid.ItemAt(0) == null && removeGrid.ItemAt(1) == null && removeGrid.Items.Count == 0,
    "`RemoveAt` on any covered cell frees exactly the cells the item covered");
Check(removeGrid.RemoveAt(0) == null && removeGrid.LastRefusal == GridRefusal.Empty,
    "removing from an empty cell reports `Empty` and changes nothing");

// The two words.
var addInvSpec = parser.Parse("when me appears\n  add Sword to my inventory\n  add Crate to my inventory at 2,2\n");
Check(addInvSpec.Events[0].Body[0].Statement is AddInventoryNode plainAdd &&
      plainAdd.Thing == "Sword" && !plainAdd.HasPoint,
    "`add Sword to my inventory` parses to an auto-placed AddInventoryNode");
Check(addInvSpec.Events[0].Body[1].Statement is AddInventoryNode pointAdd &&
      pointAdd.Thing == "Crate" && pointAdd.HasPoint && pointAdd.PointX == 2 && pointAdd.PointY == 2,
    "`add Crate to my inventory at 2,2` keeps its column and row");
ExpectParseError("when me appears\n  add Sword to my inventory at 2\n", "column,row",
    "a point without a comma is a friendly error");

var removeInvSpec = parser.Parse("when me appears\n  remove Sword from my inventory slot 3\n");
Check(removeInvSpec.Events[0].Body[0].Statement is RemoveInventoryNode inventoryRemove &&
      inventoryRemove.Thing == "Sword" && inventoryRemove.Slot == 3,
    "`remove Sword from my inventory slot 3` parses to a RemoveInventoryNode");
ExpectParseError("when me appears\n  remove Sword from my inventory\n", "looks like",
    "`remove ... from my inventory` without `slot` names the shape");

// Runtime: the words share the bag, and a refusal changes nothing at all.
ItemData.LoadData(new EventParser().Parse(@"
when game starts
  set CrateWidth to 2
  set CrateHeight to 2
  set CrateMaxStack to 1"));

var invEngine = FreshEngine(new FakeWorld());
var invPlayer = new FakeActor("Player");
var invWarnings = new List<string>();
invEngine.OnRuntimeWarning = message => invWarnings.Add(message);
invEngine.AddSheet(invPlayer, parser.Parse(@"
when game starts
  add Crate to my inventory at 1,1
  add Sword to my inventory
when Q is pressed
  add Crate to my inventory at 1,1
when R is pressed
  remove Sword from my inventory slot 1
when W is pressed
  remove Sword from my inventory slot 3
when E is pressed
  remove Crate from my inventory slot 1"));
invEngine.SessionStarted();
invEngine.Tick(0);
GridInventory invGrid = invEngine.InventoryFor(invPlayer);
Check(invGrid != null && invGrid.ItemAt(0, 0) != null && invGrid.ItemAt(1, 1) != null &&
      invGrid.ItemAt(0, 0).Width == 2 && invGrid.ItemAt(0, 0).Height == 2,
    "`add Crate to my inventory at 1,1` places a 2x2 item on the four cells from 1,1");
Check(invEngine.BagHas(invPlayer, "Crate") && invEngine.BagCount(invPlayer, "Sword") == 1,
    "the bag stays the store: both placements added the item to it");

invEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
invEngine.Tick(1);
Check(invEngine.BagCount(invPlayer, "Crate") == 1 && invWarnings.Count == 1 &&
      invWarnings[0].Contains("at 1,1") && invWarnings[0].Contains("covers that cell"),
    "a taken point warns once and adds nothing \u2014 not even to the bag");

invEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "R" });
invEngine.Tick(2);
Check(invWarnings.Count == 2 && invWarnings[1].Contains("holds Crate") &&
      invEngine.BagHas(invPlayer, "Crate") && invEngine.BagCount(invPlayer, "Sword") == 1,
    "a slot holding another item warns once and changes nothing");

invEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "W" });
invEngine.Tick(3);
Check(!invEngine.BagHas(invPlayer, "Sword") && invGrid.ItemAt(2, 0) == null,
    "`remove Sword from my inventory slot 3` frees its cell and the same stack leaves the bag");

invEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "E" });
invEngine.Tick(4);
Check(!invEngine.BagHas(invPlayer, "Crate") && invGrid.ItemAt(0, 0) == null &&
      invGrid.Items.Count == 0,
    "`remove Crate from my inventory slot 1` frees all four cells it covered");
Check(invEngine.InventoryFor(invPlayer).Width == EventRuntime.DefaultInventoryWidth &&
      invEngine.InventoryFor(invPlayer).Height == EventRuntime.DefaultInventoryHeight,
    "a grid made with no `InventoryWidth` / `InventoryHeight` globals is the 8x5 default");

// `add <thing> to my bag` places too (Task_FPS Phase 6 Part B decision): the grid is a view of
// the bag, so the one seam is the bag write, not a second line every pickup block remembers.
var gridBagEngine = FreshEngine(new FakeWorld());
var gridBagPlayer = new FakeActor("Player");
int gridBagPaints = 0;
gridBagEngine.OnInventoryChanged = actor =>
{
    if (ReferenceEquals(actor, gridBagPlayer))
        gridBagPaints++;
};
gridBagEngine.AddSheet(gridBagPlayer, parser.Parse(@"
when game starts
  add Crate to my bag
  add Sword to my bag"));
gridBagEngine.SessionStarted();
gridBagEngine.Tick(0);
GridInventory gridBagGrid = gridBagEngine.InventoryFor(gridBagPlayer);
Check(gridBagGrid != null && gridBagGrid.CountOf("Crate") == 1 && gridBagGrid.CountOf("Sword") == 1 &&
      gridBagGrid.Items.Count == 2 && gridBagEngine.BagCount(gridBagPlayer, "Sword") == 1,
    "`add Sword to my bag` also places it, so the bag count and the grid agree without a second word");
Check(gridBagPaints == 2, "...and each bag add repaints the grid once");

// A full grid never refuses the bag: the item is carried and one warning says it is not shown.
var gridFullEngine = FreshEngine(new FakeWorld());
var gridFullPlayer = new FakeActor("Player");
var gridFullWarnings = new List<string>();
gridFullEngine.OnRuntimeWarning = message => gridFullWarnings.Add(message);
gridFullEngine.AddSheet(gridFullPlayer, parser.Parse(@"
when game starts
  set InventoryWidth to 1
  set InventoryHeight to 1
  add Crate to my bag"));
gridFullEngine.SessionStarted();
gridFullEngine.Tick(0);
Check(gridFullEngine.BagCount(gridFullPlayer, "Crate") == 1 &&
      gridFullEngine.InventoryFor(gridFullPlayer).Items.Count == 0 && gridFullWarnings.Count == 1 &&
      gridFullWarnings[0].Contains("Crate") && gridFullWarnings[0].Contains("no room left"),
    "a bag add the grid has no room for still carries the item and warns once");

// An actor nobody paints costs nothing: the seam only touches a grid that exists, plus the
// player's, so an enemy pickup is still one dictionary write.
var gridNpcEngine = FreshEngine(new FakeWorld());
var gridGuard = new FakeActor("Guard");
int gridNpcPaints = 0;
gridNpcEngine.OnInventoryChanged = actor =>
{
    if (ReferenceEquals(actor, gridGuard))
        gridNpcPaints++;
};
gridNpcEngine.AddSheet(gridGuard, parser.Parse("when game starts\n  add Sword to my bag"));
gridNpcEngine.SessionStarted();
gridNpcEngine.Tick(0);
Check(gridNpcEngine.BagCount(gridGuard, "Sword") == 1 &&
      gridNpcEngine.InventoryFor(gridGuard) == null && gridNpcPaints == 0,
    "a non-player bag add builds no grid and never pokes the painter");
var gridMerchant = new FakeActor("Merchant");
gridNpcEngine.InventoryOf(gridMerchant);
gridNpcEngine.BagAdd(gridMerchant, "Sword", null);
Check(gridNpcEngine.InventoryFor(gridMerchant).CountOf("Sword") == 1 && gridNpcPaints == 0,
    "an actor that already has a grid is still placed, without painting this guard's cells");

// Taking from the bag takes the same instance off the grid.
var gridTakeEngine = FreshEngine(new FakeWorld());
var gridTakePlayer = new FakeActor("Player");
gridTakeEngine.AddSheet(gridTakePlayer, parser.Parse(@"
when game starts
  add Sword to my bag
  add Sword to my bag
when Q is pressed
  remove Sword from my bag"));
gridTakeEngine.SessionStarted();
gridTakeEngine.Tick(0);
Check(gridTakeEngine.InventoryFor(gridTakePlayer).CountOf("Sword") == 2,
    "two bag adds make two grid cells for an item that does not stack");
gridTakeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
gridTakeEngine.Tick(1);
Check(gridTakeEngine.BagCount(gridTakePlayer, "Sword") == 1 &&
      gridTakeEngine.InventoryFor(gridTakePlayer).CountOf("Sword") == 1,
    "`remove Sword from my bag` takes the same instance off the grid");

// A load re-derives the cells: same bag in, same cells out, and nothing stale left behind.
var beforeLoadCells = new List<string>();
foreach (GridItem gridBeforeItem in gridBagEngine.InventoryFor(gridBagPlayer).Items)
    beforeLoadCells.Add(gridBeforeItem.Name + "@" + gridBeforeItem.X + "," + gridBeforeItem.Y);
gridBagEngine.ClearBag(gridBagPlayer);
gridBagEngine.RebuildInventory(gridBagPlayer);
Check(gridBagEngine.InventoryFor(gridBagPlayer).Items.Count == 0,
    "`RebuildInventory` after `ClearBag` leaves no stale cells behind");
gridBagEngine.BagAdd(gridBagPlayer, "Crate", null);
gridBagEngine.BagAdd(gridBagPlayer, "Sword", null);
var afterLoadCells = new List<string>();
foreach (GridItem gridAfterItem in gridBagEngine.InventoryFor(gridBagPlayer).Items)
    afterLoadCells.Add(gridAfterItem.Name + "@" + gridAfterItem.X + "," + gridAfterItem.Y);
Check(string.Join("|", afterLoadCells) == string.Join("|", beforeLoadCells),
    "the same bag rebuilt by auto-place lands in the same cells");

// The named point still places exactly once: the bag add behind it must not auto-place again.
var gridPointEngine = FreshEngine(new FakeWorld());
var gridPointPlayer = new FakeActor("Player");
gridPointEngine.AddSheet(gridPointPlayer, parser.Parse("when game starts\n  add Crate to my inventory at 3,2"));
gridPointEngine.SessionStarted();
gridPointEngine.Tick(0);
Check(gridPointEngine.InventoryFor(gridPointPlayer).Items.Count == 1 &&
      gridPointEngine.InventoryFor(gridPointPlayer).ItemAt(2, 1) != null &&
      gridPointEngine.BagCount(gridPointPlayer, "Crate") == 1,
    "`add … to my inventory at 3,2` places once and adds one to the bag, not two");

ItemData.LoadData(new EventParser().Parse(File.ReadAllText("Source/Game/GameFiles/ItemData.events")));

// `remove <thing> from my bag` decrements the count
var removeEngine = FreshEngine(new FakeWorld());
var remPlayer = new FakeActor("Player");
removeEngine.AddSheet(remPlayer, parser.Parse("when game starts\n  add Sword to my bag\n  add Sword to my bag\n  remove Sword from my bag"));
removeEngine.SessionStarted();
removeEngine.Tick(0);
Check(removeEngine.BagText(remPlayer) == "Sword",
    "`remove Sword from my bag` decrements the count (Sword x2 -> Sword)");

// possessive reads: `other's damage` via a message — `other` is the message sender
var dmgEngine = FreshEngine(new FakeWorld());
var victim = new FakeActor("Victim");
var attacker = new FakeActor("Attacker");
dmgEngine.Variables.SetLocal(attacker, "damage", ValueBox.OfNumber(7));
dmgEngine.AddSheet(victim, parser.Parse("when message \"damage\" arrives\n  set Dmg to other's damage"));
dmgEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "damage", Other = attacker }, "Victim");
dmgEngine.Tick(1);
Check(dmgEngine.Variables.GetGlobal("Dmg").AsNumber() == 7,
    "`other's damage` reads the sender's `my` variable through a message");

// `Player's gold` reads a named actor's `my` variable
var goldEngine = FreshEngine(new FakeWorld());
var goldPlayer = new FakeActor("Player");
goldEngine.AddSheet(goldPlayer, parser.Parse("when game starts\n  set my gold to 50"));
goldEngine.SessionStarted();
var goldReader = new FakeActor("Reader");
goldEngine.AddSheet(goldReader, parser.Parse("when me appears\n  set Loot to Player's gold"));
goldEngine.Tick(0);
Check(goldEngine.Variables.GetLocal(goldPlayer, "gold").AsNumber() == 50,
    "the Player carries `my Gold`");
Check(goldEngine.Variables.GetGlobal("Loot").AsNumber() == 50,
    "`Player's gold` reads another actor's `my` variable");

// ------------------------------------------------------------------
// Task 8 Part B: equip & item events
// ------------------------------------------------------------------

var equipSpec = parser.Parse("when me appears\n  equip Sword\n");
var equipNode = (EquipNode)equipSpec.Events[0].Body[0].Statement!;
Check(equipNode.Thing == "Sword", "`equip Sword` parses to an EquipNode");
var dropSpec = parser.Parse("when me appears\n  drop Potion\n");
var dropNode = (DropNode)dropSpec.Events[0].Body[0].Statement!;
Check(dropNode.Thing == "Potion", "`drop Potion` parses to a DropNode");
ExpectParseError("when me appears\n  equip\n", "looks like", "`equip` without a thing is a friendly error");
ExpectParseError("when me appears\n  drop\n", "looks like", "`drop` without a thing is a friendly error");

// runtime: equipping takes the item from the bag, and the item's `gets equipped` event
// runs with `me` = the wearer, so `add 5 to my damage` raises the wearer's stat
var equipWorld = new FakeWorld();
var equipEngine = FreshEngine(equipWorld);
var eqPlayer = new FakeActor("Player");
var eqSword = new FakeActor("Sword");
equipWorld.AddActor(eqPlayer);
equipWorld.AddActor(eqSword);
equipEngine.AddSheet(eqPlayer, parser.Parse("when game starts\n  add Sword to my bag\n  equip Sword"));
equipEngine.AddSheet(eqSword, parser.Parse("when me gets equipped\n  add 5 to my damage"));
equipEngine.SessionStarted();
equipEngine.Tick(0);
Check(!equipEngine.BagHas(eqPlayer, "Sword"), "equipping takes the item out of the bag");
Check(equipEngine.Variables.GetLocal(eqPlayer, "damage").AsNumber() == 5,
    "`when me gets equipped` runs with `me` = the wearer (Player's damage = 5)");
Check(equipEngine.Variables.GetLocal(eqSword, "damage").Kind == ValueKind.None,
    "the wearer's stat changed, not the item's own stat");
Check(equipEngine.IsEquipped(eqPlayer, "Sword"), "Sword is equipped on Player after `equip Sword`");

// `drop Sword` unequips: `gets unequipped` runs with `me` = the wearer, taking the stat back
var dropWorld = new FakeWorld();
var dropEngine = FreshEngine(dropWorld);
var dPlayer = new FakeActor("Player");
var dSword = new FakeActor("Sword");
dropWorld.AddActor(dPlayer);
dropWorld.AddActor(dSword);
dropEngine.AddSheet(dPlayer, parser.Parse("when game starts\n  add Sword to my bag\n  equip Sword\nwhen Q is pressed\n  drop Sword"));
dropEngine.AddSheet(dSword, parser.Parse("when me gets equipped\n  add 5 to my damage\nwhen me gets unequipped\n  add -5 to my damage"));
dropEngine.SessionStarted();
dropEngine.Tick(0);
Check(dropEngine.Variables.GetLocal(dPlayer, "damage").AsNumber() == 5, "equipped: damage = 5");
dropEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
dropEngine.Tick(1);
Check(dropEngine.Variables.GetLocal(dPlayer, "damage").AsNumber() == 0,
    "`drop Sword` runs `gets unequipped` with `me` = the wearer (damage back to 0)");
Check(!dropEngine.IsEquipped(dPlayer, "Sword"), "after `drop`, the item is no longer equipped");

// `gets dropped` fires on the item's sheet with `me` = the item itself
var dropWorld2 = new FakeWorld();
var dropEngine2 = FreshEngine(dropWorld2);
var drPlayer = new FakeActor("Player");
var drSword = new FakeActor("Sword");
dropWorld2.AddActor(drPlayer);
dropWorld2.AddActor(drSword);
dropEngine2.AddSheet(drPlayer, parser.Parse("when game starts\n  add Sword to my bag\n  equip Sword\nwhen Q is pressed\n  drop Sword"));
dropEngine2.AddSheet(drSword, parser.Parse("when me gets dropped\n  set my WasDropped to true"));
dropEngine2.SessionStarted();
dropEngine2.Tick(0);
Check(dropEngine2.IsEquipped(drPlayer, "Sword"), "Sword equipped before drop");
dropEngine2.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
dropEngine2.Tick(1);
Check(dropEngine2.Variables.GetLocal(drSword, "WasDropped").AsBoolean() == true,
    "`when me gets dropped` fires on the item's sheet with `me` = the item itself");
Check(!dropEngine2.IsEquipped(drPlayer, "Sword"), "after `drop`, nothing is equipped");

// equipping an item not in the bag does nothing
var noBagEngine = FreshEngine(new FakeWorld());
var nbPlayer = new FakeActor("Player");
var nbSword = new FakeActor("Sword");
noBagEngine.AddSheet(nbPlayer, parser.Parse("when me appears\n  equip Sword"));
noBagEngine.AddSheet(nbSword, parser.Parse("when me gets equipped\n  set my Equipped to true"));
noBagEngine.SessionStarted();
noBagEngine.Tick(0);
Check(noBagEngine.Variables.GetLocal(nbSword, "Equipped").Kind == ValueKind.None,
    "`equip Sword` with Sword not in the bag does nothing");

// ------------------------------------------------------------------
// Task 8 Part C — Acceptance: the D2 loop (pickup -> equip -> stats change -> damage flows)
// ------------------------------------------------------------------

// All three DESIGN.md §5 listings must parse as real .events files.
var swordEvents = parser.Parse(File.ReadAllText("Source/Game/GameFiles/test/Sword.events"));
Check(swordEvents.Events.Count == 2, "Sword.events parses (gets-equipped + gets-unequipped)");
var playerEvents = parser.Parse(File.ReadAllText("Source/Game/GameFiles/test/Player.events"));
Check(playerEvents.Events.Count > 0, "Player.events parses (movement + hurt + loot/equip/attack)");
var enemyEvents = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Enemy.events"));
Check(enemyEvents.Events.Count > 0, "Enemy.events parses (patrol/chase/attack + damage + death loot)");

// Pure end-to-end loop (spawn/touches/send-to-nearest need the Flax bridge; the
// stat-and-message parts of the loop are pure runtime and fully testable here).
var loopWorld = new FakeWorld();
var loopEngine = FreshEngine(loopWorld);
var lpPlayer = new FakeActor("Player");
var lpEnemy = new FakeActor("Enemy");
var lpSword = new FakeActor("Sword");
loopWorld.AddActor(lpPlayer);
loopWorld.AddActor(lpEnemy);
loopWorld.AddActor(lpSword);

// Player: pickup (bag), equip on `1`, attack on mouse (sends "damage" to Enemy),
// drop on `Q`. ("to nearest Enemy" needs the bridge's nearest-actor resolution;
// pure runtime matches exact ActorName, so the test uses "to Enemy".)
loopEngine.AddSheet(lpPlayer, parser.Parse(@"when game starts
  add Sword to my bag
when 1 is pressed
  equip Sword
when Q is pressed
  drop Sword
when Left Mouse is pressed
  send message " + "\"damage\"" + @" to Enemy"));
// Sword: equip gives wearer +5 damage
loopEngine.AddSheet(lpSword, parser.Parse(@"when me gets equipped
  add 5 to my damage
when me gets unequipped
  add -5 to my damage"));
// Enemy: takes other's damage; dies below 1 health
loopEngine.AddSheet(lpEnemy, parser.Parse(@"when game starts
  set my health to 10
when message " + "\"damage\"" + @" arrives
  set my LastDmg to other's damage
  set my health to my health - my LastDmg"));

loopEngine.SessionStarted();
loopEngine.Tick(0);

// Before equip: Player has Sword in bag, damage is 0
Check(loopEngine.BagHas(lpPlayer, "Sword"), "after pickup, Sword is in the bag");
Check(loopEngine.Variables.GetLocal(lpPlayer, "damage").Kind == ValueKind.None,
    "before equip, Player has no damage stat");
Check(loopEngine.Variables.GetLocal(lpEnemy, "health").AsNumber() == 10,
    "Enemy starts at full health (10)");

// Press 1 → equip Sword → wearer's damage becomes +5
loopEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "1" });
loopEngine.Tick(1);
Check(loopEngine.Variables.GetLocal(lpPlayer, "damage").AsNumber() == 5,
    "after `equip Sword`, wearer's damage = +5");
Check(!loopEngine.BagHas(lpPlayer, "Sword"), "equipping removes Sword from the bag");
Check(loopEngine.IsEquipped(lpPlayer, "Sword"), "Sword is equipped on Player");

// Mouse swing → send "damage" to Enemy → Enemy takes other's damage (+5)
loopEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Left Mouse" });
loopEngine.Tick(1);
Check(loopEngine.Variables.GetLocal(lpEnemy, "health").AsNumber() == 5,
    "after equipped swing, Enemy health = 10 - 5 = 5 (other's damage flows)");

// Swing again without equip change: still +5 damage
loopEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Left Mouse" });
loopEngine.Tick(2);
Check(loopEngine.Variables.GetLocal(lpEnemy, "health").AsNumber() == 0,
    "second equipped swing brings Enemy health to 0");

// Drop Sword → unequip → wearer's damage back to 0
loopEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
loopEngine.Tick(3);
Check(loopEngine.Variables.GetLocal(lpPlayer, "damage").AsNumber() == 0,
    "after `drop Sword`, wearer's damage returns to baseline (0)");
Check(!loopEngine.IsEquipped(lpPlayer, "Sword"), "after `drop`, Sword is no longer equipped");

// `my bag has Sword` condition reflects the bag (used as a gate, not a trigger)
var bagCondEngine = FreshEngine(new FakeWorld());
var bcPlayer = new FakeActor("Player");
var bcSword = new FakeActor("Sword");
bagCondEngine.AddSheet(bcPlayer, parser.Parse(@"when game starts
  add Sword to my bag
  my bag has Sword
  set my BagFlag to 1"));
bagCondEngine.SessionStarted();
bagCondEngine.Tick(0);
Check(bagCondEngine.Variables.GetLocal(bcPlayer, "BagFlag").AsNumber() == 1,
    "`my bag has Sword` condition fires when Sword is in the bag");

var unsetEngine = new EventRuntime();
int runtimeWarnings = 0;
unsetEngine.OnRuntimeWarning = message => runtimeWarnings++;
unsetEngine.AddSheet(new FakeActor("Fresh"), parser.Parse("when me appears\n  set Order to Order + \"A\""));
unsetEngine.SessionStarted();
unsetEngine.Tick(0);
Check(runtimeWarnings == 1, "the engine surfaces one unset-read warning and no more");

var nearWorld = new FakeWorld();
var nearEngine = FreshEngine(nearWorld);
var humanGuy = new FakeActor("MeGuy");
var towerGuy = new FakeActor("Tower");
var nearProgram = parser.Parse(@"when every 1 seconds
  me is near Tower by 4
  set NearCount to NearCount + 1");
nearEngine.AddSheet(humanGuy, nearProgram);
nearEngine.AddSheet(towerGuy, parser.Parse("# placeholder\n"));
nearWorld.SetDistance(humanGuy, towerGuy, 2.5);
nearEngine.Tick(1);
nearWorld.SetDistance(humanGuy, towerGuy, 9.5);
nearEngine.Tick(2);
Check(nearEngine.Variables.GetGlobal("NearCount").AsNumber() == 1, "`me is near <thing> by <dist>` uses world distances");

// RPG_Temp follow-up: `me is not near <thing> by <dist>` is the direct negative the guard sheets
// used to write as `unless me is near …`. It is the whole answer inverted, so a thing that is not
// in the scene reads as "not near" exactly the way the `unless` form does.
var notNearLines = parser.Parse("when every 1 seconds\n" +
    "  me is not near Enemy by 5\n" +
    "  me is not near Ghost by my Watch\n" +
    "  set NotNear to 1\n");
var notNearNode = Conditions.Parse(notNearLines.Events[0].Body[0].Words);
var notNearVariable = Conditions.Parse(notNearLines.Events[0].Body[1].Words);
Check(notNearNode.Kind == ConditionKind.Near && notNearNode.Negated &&
      notNearNode.Thing == "Enemy" && Math.Abs(notNearNode.Distance - 5) < 1e-9,
    "`me is not near Enemy by 5` parses to the near condition with its negation");
Check(notNearVariable.Kind == ConditionKind.Near && notNearVariable.Negated &&
      notNearVariable.DistanceOwner == "my" && notNearVariable.DistanceName == "Watch",
    "`me is not near Ghost by my Watch` keeps the variable distance on the negated form");

var notNearWorld = new FakeWorld();
var notNearGuard = new FakeActor("Guard");
var notNearEnemy = new FakeActor("Enemy");
notNearWorld.AddActor(notNearGuard);
notNearWorld.AddActor(notNearEnemy);
notNearWorld.SetDistance(notNearGuard, notNearEnemy, 9);
var notNearEngine = FreshEngine(notNearWorld);
notNearEngine.AddSheet(notNearGuard,
    parser.Parse("when every 1 seconds\n  me is not near Enemy by 5\n  set AwayCount to AwayCount + 1"));
// The enemy is a scene actor with no sheet of its own, so the 9 cm tick is about distance rather
// than a name the condition path cannot see (a guard post is a bare EmptyActor too).
notNearEngine.Tick(1);
Check(notNearEngine.Variables.GetGlobal("AwayCount").AsNumber() == 1,
    "`me is not near Enemy by 5` passes at 9 cm");
notNearWorld.SetDistance(notNearGuard, notNearEnemy, 2);
notNearEngine.Tick(2);
Check(notNearEngine.Variables.GetGlobal("AwayCount").AsNumber() == 1,
    "...and fails at 2 cm, so the negative is the near answer inverted");

var ghostWorld = new FakeWorld();
var ghostGuard = new FakeActor("Guard");
ghostWorld.AddActor(ghostGuard);
var ghostEngine = FreshEngine(ghostWorld);
ghostEngine.AddSheet(ghostGuard,
    parser.Parse("when every 1 seconds\n  me is not near Ghost by 5\n  set DirectAway to DirectAway + 1"));
ghostEngine.AddSheet(ghostGuard,
    parser.Parse("when every 1 seconds\n  unless me is near Ghost by 5\n  set UnlessAway to UnlessAway + 1"));
ghostEngine.Tick(1);
Check(ghostEngine.Variables.GetGlobal("DirectAway").AsNumber() == 1 &&
      ghostEngine.Variables.GetGlobal("UnlessAway").AsNumber() == 1,
    "a thing that is not in the scene reads as `not near`, exactly like `unless me is near`");

// A guard post is a bare EmptyActor: no sheet, yet the leash has to measure against it. The
// condition path used to walk the sheet list only, so the post read as missing and every guard
// abandoned its chase on the next tick.
var postWorld = new FakeWorld();
var postGuard = new FakeActor("Guard");
var guardPost = new FakeActor("GuardPost");
postWorld.AddActor(postGuard);
postWorld.AddActor(guardPost);
postWorld.SetDistance(postGuard, guardPost, 100);
var postEngine = FreshEngine(postWorld);
postEngine.AddSheet(postGuard, parser.Parse("when every 1 seconds\n" +
    "  me is near GuardPost by 150\n" +
    "  set AtPost to AtPost + 1\n" +
    "  me is not near GuardPost by 150\n" +
    "  set OffPost to OffPost + 1"));
postEngine.Tick(1);
Check(postEngine.Variables.GetGlobal("AtPost").AsNumber() == 1 &&
      postEngine.Variables.GetGlobal("OffPost").AsNumber() == 0,
    "a post with no sheet of its own is still found: `me is near GuardPost by 150` holds at 100 cm");
postWorld.SetDistance(postGuard, guardPost, 300);
postEngine.Tick(2);
Check(postEngine.Variables.GetGlobal("AtPost").AsNumber() == 1 &&
      postEngine.Variables.GetGlobal("OffPost").AsNumber() == 1,
    "...and the negated leash reads true once the guard is 300 cm out");

// Task 21 Part C follow-up: `me is above <thing> by <dist>` is the height question `near` cannot
// answer (it is X/Z only), so the tall ladder's exits gate on it.
var aboveNode = Conditions.Parse(new List<Token>
{
    new Token { Type = TokenType.Word, Text = "me" },
    new Token { Type = TokenType.Word, Text = "is" },
    new Token { Type = TokenType.Word, Text = "above" },
    new Token { Type = TokenType.Word, Text = "Ledge2" },
    new Token { Type = TokenType.Word, Text = "by" },
    new Token { Type = TokenType.Number, Text = "2", Number = 2 },
});
Check(aboveNode.Kind == ConditionKind.Above && aboveNode.Thing == "Ledge2" && aboveNode.Distance == 2,
    "`me is above Ledge2 by 2` parses to a height comparison with a 2 cm margin");
var abovePlain = Conditions.Parse(new List<Token>
{
    new Token { Type = TokenType.Word, Text = "me" },
    new Token { Type = TokenType.Word, Text = "is" },
    new Token { Type = TokenType.Word, Text = "above" },
    new Token { Type = TokenType.Word, Text = "Ledge2" },
});
Check(abovePlain.Kind == ConditionKind.Above && abovePlain.Thing == "Ledge2" && abovePlain.Distance == 0,
    "`me is above Ledge2` needs no margin and reads as level-or-higher");
var aboveOther = Conditions.Parse(new List<Token>
{
    new Token { Type = TokenType.Word, Text = "other" },
    new Token { Type = TokenType.Word, Text = "is" },
    new Token { Type = TokenType.Word, Text = "above" },
    new Token { Type = TokenType.Word, Text = "me" },
    new Token { Type = TokenType.Word, Text = "by" },
    new Token { Type = TokenType.Number, Text = "5", Number = 5 },
});
Check(aboveOther.Kind == ConditionKind.Above && aboveOther.Thing == "me" && aboveOther.Name == "other",
    "`other is above me by 5` reads the other side's height, not my own");

var aboveWorld = new FakeWorld();
var aboveEngine = FreshEngine(aboveWorld);
var aboveClimber = new FakeActor("Climber");
var midLanding = new FakeActor("Ledge2");
var aboveProgram = parser.Parse(@"when every 1 seconds
  me is above Ledge2 by 2
  set AboveCount to AboveCount + 1");
aboveEngine.AddSheet(aboveClimber, aboveProgram);
aboveEngine.AddSheet(midLanding, parser.Parse("# placeholder\n"));
aboveWorld.SetHeight(midLanding, 300);
// Below the landing by 40: the exit must not fire mid-climb.
aboveWorld.SetHeight(aboveClimber, 260);
// The same X/Z as the landing, so only the height word can tell them apart.
aboveWorld.SetDistance(aboveClimber, midLanding, 0);
aboveEngine.Tick(1);
Check(aboveEngine.Variables.GetGlobal("AboveCount").AsNumber() == 0,
    "`me is above <thing> by <n>` stays false while the climber is below the landing");
aboveWorld.SetHeight(aboveClimber, 302);
aboveEngine.Tick(2);
Check(aboveEngine.Variables.GetGlobal("AboveCount").AsNumber() == 1,
    "`me is above <thing> by <n>` fires at the landing even with zero horizontal distance");

var existsWorld = new FakeWorld();
var existEngine = FreshEngine(existsWorld);
var existsProgram = parser.Parse(@"when every 1 seconds
  unless Key exists
  set NoKey to NoKey + 1
  unless Key does not exist
  set YesKey to YesKey + 1");
existEngine.AddSheet(new FakeActor("Digger"), existsProgram);
existEngine.Tick(1);
Check(existEngine.Variables.GetGlobal("NoKey").AsNumber() == 1 && existEngine.Variables.GetGlobal("YesKey").IsNone(), "`<thing> exists` / `does not exist` reads the scene");

var tagWorld = new FakeWorld();
var tagEngine = FreshEngine(tagWorld);
var tagProgram = parser.Parse(@"when me overlaps Bomb
  other has tag Enemy
  set TagHits to TagHits + 1
  other has tag Friend
  set FriendHits to FriendHits + 1");
var tagSheet = tagEngine.AddSheet(new FakeActor("Mapper"), tagProgram);
tagWorld.SetTag(bomb, "Enemy");
    tagEngine.PushContact(TriggerKind.Overlaps, tagSheet.Actor, bomb);
    tagEngine.Tick(0);
    Check(tagEngine.Variables.GetGlobal("TagHits").AsNumber() == 1 && tagEngine.Variables.GetGlobal("FriendHits").Kind == ValueKind.None, "tag conditions read world tags");

    // ------------------------------------------------------------------
    // Task 7 Part A: `goto` / `when me arrives at <thing>` (nav bridge)
    // ------------------------------------------------------------------

    var arrives = parser.Parse("when me appears\n  set Ready to 1\n\nwhen me arrives at Waypoint\n  set Arrived to 1\n");
    Check(arrives.Events.Count == 2, "`when me arrives at Waypoint` parses as an event");
    var arriveDesc = TriggerClassifier.Classify(arrives.Events[1]);
    Check(arriveDesc.Kind == TriggerKind.Arrives && arriveDesc.RequireName == "Waypoint",
        "`when me arrives at Waypoint` classifies to Arrives with RequireName \"Waypoint\"");

    var arriveWorld = new FakeWorld();
    var arriveSeeker = new FakeActor("Seeker");
    var arriveWaypoint = new FakeActor("Waypoint");
    arriveWorld.AddActor(arriveSeeker);
    arriveWorld.AddActor(arriveWaypoint);
    var arriveEngine = FreshEngine(arriveWorld);
    var arriveSheet = arriveEngine.AddSheet(arriveSeeker, parser.Parse("when me arrives at Waypoint\n  set Arrived to Arrived + 1"));
    arriveWorld.SetDistance(arriveSeeker, arriveWaypoint, 0.1);
    arriveEngine.Tick(0);
    Check(arriveEngine.Variables.GetGlobal("Arrived").AsNumber() == 1, "`when me arrives at <thing>` fires once on arrival");
    arriveEngine.Tick(1);
    Check(arriveEngine.Variables.GetGlobal("Arrived").AsNumber() == 1, "still in range does not refire (enter edge)");
    arriveWorld.SetDistance(arriveSeeker, arriveWaypoint, 99);
    arriveEngine.Tick(2);
    Check(arriveEngine.Variables.GetGlobal("Arrived").AsNumber() == 1, "leaving range arms arrival again");
    arriveWorld.SetDistance(arriveSeeker, arriveWaypoint, 0.1);
    arriveEngine.Tick(3);
    Check(arriveEngine.Variables.GetGlobal("Arrived").AsNumber() == 2, "coming back in range refires");

    var noArriveWorld = new FakeWorld();
    var noArriveSeeker = new FakeActor("Seeker");
    noArriveWorld.AddActor(noArriveSeeker);
    var noArriveEngine = FreshEngine(noArriveWorld);
    noArriveEngine.AddSheet(noArriveSeeker, parser.Parse("when me arrives at Nowhere\n  set Arrived to Arrived + 1"));
    noArriveEngine.Tick(0);
    Check(noArriveEngine.Variables.GetGlobal("Arrived").IsNone(), "an arrival target that does not exist never fires");

    // Test: arrival re-arms when goto same waypoint twice (fix for guard stopping after laps)
    var rearmWorld = new FakeWorld();
    var rearmSeeker = new FakeActor("Guard");
    var rearmWaypoint = new FakeActor("Waypoint");
    rearmWorld.AddActor(rearmSeeker);
    rearmWorld.AddActor(rearmWaypoint);
    rearmWorld.SetDistance(rearmSeeker, rearmWaypoint, 0.1); // already at waypoint (within ArrivalSlack)
    var rearmEngine = FreshEngine(rearmWorld);
    var rearmSheet = rearmEngine.AddSheet(rearmSeeker, parser.Parse("when me arrives at Waypoint\n  set Arrived to Arrived + 1"));
    rearmEngine.Tick(0);
    Check(rearmEngine.Variables.GetGlobal("Arrived").AsNumber() == 1, "initial arrival fires once");
    // Simulate what FlaxActions.Remember does: call ClearArrivalContact when new goto targets same position
    EventRuntime.ClearArrivalContact(rearmSeeker, rearmWaypoint);
    rearmEngine.Tick(1);
    Check(rearmEngine.Variables.GetGlobal("Arrived").AsNumber() == 2, "after ClearArrivalContact, arrival re-arms and fires again");


    // ------------------------------------------------------------------
    // Task 9 Part A: `when me is hovered` / `goto there` (point & click)
    // ------------------------------------------------------------------

    var hoveredProg = parser.Parse("when me is hovered\n  set Hint to 1\n");
    Check(hoveredProg.Events.Count == 1, "`when me is hovered` parses as an event");
    var hoverDesc = TriggerClassifier.Classify(hoveredProg.Events[0]);
    Check(hoverDesc.Kind == TriggerKind.Hovered && hoverDesc.RequireName.Length == 0,
        "`when me is hovered` classifies to Hovered with no require name");

    var hoverWorld = new FakeWorld();
    var hoverActor = new FakeActor("Hotspot");
    hoverWorld.AddActor(hoverActor);
    var hoverEngine = FreshEngine(hoverWorld);
    hoverEngine.AddSheet(hoverActor, parser.Parse("when me is hovered\n  add 1 to Hint\n"));
    hoverWorld.SetHovered(hoverActor, true);
    hoverEngine.Tick(0);
    Check(hoverEngine.Variables.GetGlobal("Hint").AsNumber() == 1, "`when me is hovered` fires while hovered");
    hoverEngine.Tick(1);
    Check(hoverEngine.Variables.GetGlobal("Hint").AsNumber() == 2, "`when me is hovered` is steady (fires each tick)");
    hoverWorld.SetHovered(hoverActor, false);
    hoverEngine.Tick(2);
    Check(hoverEngine.Variables.GetGlobal("Hint").AsNumber() == 2, "`when me is hovered` stops when unhovered");

    // ------------------------------------------------------------------
    // Task 15 Part A: UI button & image support
    // ------------------------------------------------------------------

    // Trigger classification.
    var dblProg = parser.Parse("when PlayButton is double-clicked\n  set Clicked2 to 1\n");
    Check(dblProg.Events.Count == 1, "`when PlayButton is double-clicked` parses as an event");
    var dblDesc = TriggerClassifier.Classify(dblProg.Events[0]);
    Check(dblDesc.Kind == TriggerKind.DoubleClicked && dblDesc.RequireName == "PlayButton",
        "`when PlayButton is double-clicked` classifies to DoubleClicked");

    var rightProg = parser.Parse("when RestartButton is right-clicked\n  set ClickedR to 1\n");
    var rightDesc = TriggerClassifier.Classify(rightProg.Events[0]);
    Check(rightDesc.Kind == TriggerKind.RightClicked && rightDesc.RequireName == "RestartButton",
        "`when RestartButton is right-clicked` classifies to RightClicked");

    var pressProg = parser.Parse("when RestartButton is pressed\n  set Pressed to 1\n");
    var pressDesc = TriggerClassifier.Classify(pressProg.Events[0]);
    Check(pressDesc.Kind == TriggerKind.ButtonPressed && pressDesc.RequireName == "RestartButton",
        "`when RestartButton is pressed` classifies to ButtonPressed");

    var releaseProg = parser.Parse("when RestartButton is released\n  set Released to 1\n");
    var releaseDesc = TriggerClassifier.Classify(releaseProg.Events[0]);
    Check(releaseDesc.Kind == TriggerKind.ButtonReleased && releaseDesc.RequireName == "RestartButton",
        "`when RestartButton is released` classifies to ButtonReleased");

    // `when W is pressed` is still a key press, not a button press.
    var keyPressProg = parser.Parse("when W is pressed\n  set K to 1\n");
    var keyPressDesc = TriggerClassifier.Classify(keyPressProg.Events[0]);
    Check(keyPressDesc.Kind == TriggerKind.KeyPressed, "`when W is pressed` stays a key press");

    // Condition parsing.
    var pressCondProg = parser.Parse(@"when every 1 seconds
  RestartButton is pressed
  set PressGate to 1
  RestartButton is released
  set ReleasedGate to 1
  RestartButton is disabled
  set DisabledGate to 1");
    Check(pressCondProg.Events.Count == 1, "`is pressed`/`released`/`disabled` conditions parse in one event");
    var pressCond = Conditions.Parse(pressCondProg.Events[0].Body[0].Words);
    Check(pressCond.Kind == ConditionKind.ButtonPressed, "`RestartButton is pressed` parses to ButtonPressed");
    var releasedCond = Conditions.Parse(pressCondProg.Events[0].Body[2].Words);
    Check(releasedCond.Kind == ConditionKind.ButtonReleased, "`RestartButton is released` parses to ButtonReleased");
    var disabledCond = Conditions.Parse(pressCondProg.Events[0].Body[4].Words);
    Check(disabledCond.Kind == ConditionKind.ButtonDisabled, "`RestartButton is disabled` parses to ButtonDisabled");

    // Action parsing.
    var setEnabledProg = parser.Parse("when W is pressed\n  set button RestartButton enabled\n");
    var setEnabledStmt = setEnabledProg.Events[0].Body[0].Statement as SetButtonEnabledNode;
    Check(setEnabledStmt != null && setEnabledStmt.Thing == "RestartButton" && setEnabledStmt.Enabled,
        "`set button RestartButton enabled` builds a SetButtonEnabledNode (enabled)");

    var setDisabledProg = parser.Parse("when W is pressed\n  set button RestartButton disabled\n");
    var setDisabledStmt = setDisabledProg.Events[0].Body[0].Statement as SetButtonEnabledNode;
    Check(setDisabledStmt != null && setDisabledStmt.Thing == "RestartButton" && !setDisabledStmt.Enabled,
        "`set button RestartButton disabled` builds a SetButtonEnabledNode (disabled)");

    var setTextProg = parser.Parse("when W is pressed\n  set button RestartButton text to \"Go\"\n");
    var setTextStmt = setTextProg.Events[0].Body[0].Statement as SetTextNode;
    Check(setTextStmt != null && setTextStmt.Target == "RestartButton" &&
          setTextStmt.Value is TextValue tv && tv.Text == "Go",
        "`set button RestartButton text to \"Go\"` builds a SetTextNode");

    var setImageProg = parser.Parse("when W is pressed\n  set image of HeartIcon to \"heart_full\"\n");
    var setImageStmt = setImageProg.Events[0].Body[0].Statement as SetImageBrushNode;
    Check(setImageStmt != null && setImageStmt.Thing == "HeartIcon" && setImageStmt.Sprite == "heart_full",
        "`set image of HeartIcon to \"heart_full\"` builds a SetImageBrushNode");

    var setColorProg = parser.Parse("when W is pressed\n  set color of HeartIcon to \"1 0 0\"\n");
    var setColorStmt = setColorProg.Events[0].Body[0].Statement as SetControlColorNode;
    Check(setColorStmt != null && setColorStmt.Thing == "HeartIcon" && setColorStmt.Color == "1 0 0",
        "`set color of HeartIcon to \"1 0 0\"` builds a SetControlColorNode");

    // Runtime: press/release edge triggers and disabled condition.
    var buttonProg = parser.Parse(@"when me is pressed
  set PressCount to PressCount + 1
when me is released
  set ReleaseCount to ReleaseCount + 1");
    var buttonWorld = new FakeWorld();
    var buttonActor = new FakeActor("RestartButton");
    buttonWorld.AddActor(buttonActor);
    var buttonEngine = FreshEngine(buttonWorld);
    buttonEngine.AddSheet(buttonActor, buttonProg);
    buttonEngine.Tick(0);
    Check(buttonEngine.Variables.GetGlobal("PressCount").IsNone() &&
          buttonEngine.Variables.GetGlobal("ReleaseCount").IsNone(),
        "button triggers do not fire before any press");
    buttonEngine.RaisePushAll(new PushSignal
    {
        Kind = TriggerKind.ButtonPressed,
        Name = buttonActor.Name,
        Other = buttonActor,
    });
    buttonEngine.Tick(1);
    Check(buttonEngine.Variables.GetGlobal("PressCount").AsNumber() == 1, "`when me is pressed` fires on the press edge");
    buttonEngine.Tick(2);
    Check(buttonEngine.Variables.GetGlobal("PressCount").AsNumber() == 1, "`when me is pressed` does not refire while held");
    buttonEngine.RaisePushAll(new PushSignal
    {
        Kind = TriggerKind.ButtonReleased,
        Name = buttonActor.Name,
        Other = buttonActor,
    });
    buttonEngine.Tick(3);
    Check(buttonEngine.Variables.GetGlobal("ReleaseCount").AsNumber() == 1, "`when me is released` fires on the release edge");

    // Condition: `me is disabled`.
    var disabledProg = parser.Parse(@"when every 1 seconds
  me is disabled
  set DisabledGate to 1");
    var disabledWorld = new FakeWorld();
    var disabledActor = new FakeActor("RestartButton");
    disabledWorld.AddActor(disabledActor);
    var disabledEngine = FreshEngine(disabledWorld);
    disabledEngine.AddSheet(disabledActor, disabledProg);
    disabledEngine.Tick(0);
    Check(disabledEngine.Variables.GetGlobal("DisabledGate").IsNone(),
        "`me is disabled` is false while enabled");
    disabledWorld.SetButtonDisabled(disabledActor, true);
    disabledEngine.Tick(1);
    Check(disabledEngine.Variables.GetGlobal("DisabledGate").AsNumber() == 1, "`me is disabled` fires while disabled");


    // ------------------------------------------------------------------
    // Task 15 Part B: ProgressBar & Slider
    // ------------------------------------------------------------------

    // Parser nodes: `set progress of <thing> to <value>` / `set slider <thing> to <value>`.
    var progressSpec = parser.Parse("when W is pressed\n  set progress of HealthBar to 0.5\n");
    var progressStmt = progressSpec.Events[0].Body[0].Statement as SetProgressNode;
    Check(progressStmt != null && progressStmt.Thing == "HealthBar" &&
          progressStmt.Value is NumberValue progNum && progNum.Value == 0.5,
        "`set progress of HealthBar to 0.5` builds a SetProgressNode");

    var sliderSpec = parser.Parse("when W is pressed\n  set slider HealthBar to 50\n");
    var sliderStmt = sliderSpec.Events[0].Body[0].Statement as SetSliderNode;
    Check(sliderStmt != null && sliderStmt.Thing == "HealthBar" &&
          sliderStmt.Value is NumberValue sliderNum && sliderNum.Value == 50,
        "`set slider HealthBar to 50` builds a SetSliderNode");

    var progressVarSpec = parser.Parse("when W is pressed\n  set progress of HealthBar to Score\n");
    var progressVarStmt = progressVarSpec.Events[0].Body[0].Statement as SetProgressNode;
    Check(progressVarStmt != null && progressVarStmt.Value is VariableValue progVal && progVal.Name == "Score",
        "`set progress of HealthBar to Score` reads a variable");

    ExpectParseError("when W is pressed\n  set progress of HealthBar\n", "variable",
        "`set progress of` without a value is a friendly error");
    ExpectParseError("when W is pressed\n  set slider HealthBar\n", "variable",
        "`set slider` without a value is a friendly error");

    // Condition parsing.
    var progressCondTokens = new List<Token>
    {
        new Token { Type = TokenType.Word, Text = "progress" },
        new Token { Type = TokenType.Word, Text = "of" },
        new Token { Type = TokenType.Word, Text = "HealthBar" },
        new Token { Type = TokenType.Word, Text = "is" },
        new Token { Type = TokenType.Number, Text = "1", Number = 1 },
    };
    var progressCond = Conditions.Parse(progressCondTokens);
    Check(progressCond.Kind == ConditionKind.ProgressIs && progressCond.Thing == "HealthBar" &&
          progressCond.Right is NumberValue pcn && pcn.Value == 1,
        "`progress of HealthBar is 1` parses to ProgressIs with thing \"HealthBar\"");

    var sliderCondTokens = new List<Token>
    {
        new Token { Type = TokenType.Word, Text = "slider" },
        new Token { Type = TokenType.Word, Text = "HealthBar" },
        new Token { Type = TokenType.Word, Text = "is" },
        new Token { Type = TokenType.Number, Text = "50", Number = 50 },
    };
    var sliderCond = Conditions.Parse(sliderCondTokens);
    Check(sliderCond.Kind == ConditionKind.SliderIs && sliderCond.Thing == "HealthBar" &&
          sliderCond.Right is NumberValue scn && scn.Value == 50,
        "`slider HealthBar is 50` parses to SliderIs with thing \"HealthBar\"");

    // Condition evaluation: progress reads the world value (0-1); 0-100 input normalizes.
    var pbA = new FakeActor("HealthBar");
    var worldA = new FakeWorld();
    worldA.AddActor(pbA);
    worldA.SetProgress(pbA, 0.5);
    var engineA = FreshEngine(worldA);
    engineA.AddSheet(pbA, parser.Parse(@"when me appears
  progress of HealthBar is 0.5
  set Half to 1
  progress of HealthBar is 1
  set Full to 1"));
    engineA.Tick(0);
    Check(engineA.Variables.GetGlobal("Half").AsNumber() == 1 &&
          engineA.Variables.GetGlobal("Full").Kind == ValueKind.None,
        "`progress of HealthBar is 0.5` matches a half bar; `is 1` does not");

    var pbB = new FakeActor("HealthBar");
    var worldB = new FakeWorld();
    worldB.AddActor(pbB);
    worldB.SetProgress(pbB, 1);
    var engineB = FreshEngine(worldB);
    engineB.AddSheet(pbB, parser.Parse("when me appears\n  progress of HealthBar is 1\n  set Full to 1\n"));
    engineB.Tick(0);
    Check(engineB.Variables.GetGlobal("Full").AsNumber() == 1, "`progress of HealthBar is 1` matches a full bar");

    var pbC = new FakeActor("HealthBar");
    var worldC = new FakeWorld();
    worldC.AddActor(pbC);
    worldC.SetProgress(pbC, 50);
    var engineC = FreshEngine(worldC);
    engineC.AddSheet(pbC, parser.Parse("when me appears\n  progress of HealthBar is 50\n  set Half50 to 1\n"));
    engineC.Tick(0);
    Check(engineC.Variables.GetGlobal("Half50").AsNumber() == 1,
        "`progress of HealthBar is 50` matches a bar written as 50 (0-100 form)");

    // Slider: `set slider ... to 0.5` writes 50 to a 0-100 slider; `slider ... is 50` reads it back.
    var sb = new FakeActor("HealthBar");
    var worldS = new FakeWorld();
    worldS.AddActor(sb);
    var engineS = FreshEngine(worldS);
    engineS.OnSetSlider = (context, thing, value) =>
    {
        var target = worldS.FindActor(thing);
        if (target != null) worldS.SetSlider(target, value.AsNumber());
    };
    engineS.AddSheet(sb, parser.Parse(@"when me appears
  set slider HealthBar to 0.5
  slider HealthBar is 50
  set Slid to 1"));
    engineS.Tick(0);
    Check(engineS.Variables.GetGlobal("Slid").AsNumber() == 1,
        "`set slider ... to 0.5` then `slider ... is 50` reads back the 0-100 value");

    // Runtime: the set actions reach the bridge hooks with the values as written.
    var hookActor = new FakeActor("HealthBar");
    var hookWorld = new FakeWorld();
    hookWorld.AddActor(hookActor);
    var hookEngine = FreshEngine(hookWorld);
    var hookLog = new List<string>();
    hookEngine.OnSetProgress = (context, thing, value, reveal) => hookLog.Add($"{thing}={value.AsNumber()}");
    hookEngine.OnSetSlider = (context, thing, value) => hookLog.Add($"{thing}={value.AsNumber()}");
    hookEngine.AddSheet(hookActor, parser.Parse("when me appears\n  set progress of HealthBar to 0.75\n  set slider HealthBar to 80\n"));
    hookEngine.Tick(0);
    Check(hookLog.Contains("HealthBar=0.75") && hookLog.Contains("HealthBar=80"),
        "`set progress of` / `set slider of` reach the runtime hooks");

    // ------------------------------------------------------------------
    // Task 13 Part A: `me is moving` (movement gate condition)
    // ------------------------------------------------------------------

    var movingProg = parser.Parse(@"when every 0 seconds
  me is moving
  set Moved to Moved + 1");
    Check(movingProg.Events.Count == 1, "`when every 0 seconds and me is moving` parses as one event");
    var movingDesc = TriggerClassifier.Classify(movingProg.Events[0]);
    Check(movingDesc.Kind == TriggerKind.Every, "`every 0 seconds` classifies to Every");
    var condNode = Conditions.Parse(movingProg.Events[0].Body[0].Words);
    Check(condNode.Kind == ConditionKind.Moving, "`me is moving` parses to ConditionKind.Moving");

    var moveWorld = new FakeWorld();
    var mover = new FakeActor("Mover");
    moveWorld.AddActor(mover);
    var moveEngine = FreshEngine(moveWorld);
    moveEngine.AddSheet(mover, movingProg);

    moveEngine.Tick(0);
    Check(moveEngine.Variables.GetGlobal("Moved").AsNumber() == 0, "`me is moving` is false while standing still");

    moveWorld.SetMoving(mover, true);
    moveEngine.Tick(1);
    Check(moveEngine.Variables.GetGlobal("Moved").AsNumber() == 1, "`me is moving` fires while moving");
    moveEngine.Tick(2);
    Check(moveEngine.Variables.GetGlobal("Moved").AsNumber() == 2, "`me is moving` keeps firing while moving");

    moveWorld.SetMoving(mover, false);
    moveEngine.Tick(3);
    Check(moveEngine.Variables.GetGlobal("Moved").AsNumber() == 2, "`me is moving` is false when stopped again");

    var thereProg = parser.Parse("when Ground is clicked\n  goto there\n\nwhen me arrives at there\n  set Arrived to 1\n");
    Check(thereProg.Events.Count == 2, "`goto there` / `when me arrives at there` parses as two events");
    var gotoStmt = thereProg.Events[0].Body[0].Statement as RawActionNode;
    Check(gotoStmt != null && gotoStmt.Words.Count >= 2 && gotoStmt.Words[1].Text == "there",
        "`goto there` parses with thing \"there\"");
    var arriveThereDesc = TriggerClassifier.Classify(thereProg.Events[1]);
    Check(arriveThereDesc.Kind == TriggerKind.Arrives && arriveThereDesc.RequireName == "there",
        "`when me arrives at there` classifies to Arrives with RequireName \"there\"");

    // Click routing: `when Ground is clicked` can live on the Player's sheet, while
    // `when me is clicked` fires only on the sheet attached to the clicked actor.
    var clickWorld = new FakeWorld();
    var clickPlayer = new FakeActor("Player");
    var clickGround = new FakeActor("Ground");
    var clickChest = new FakeActor("Chest");
    clickWorld.AddActor(clickPlayer);
    clickWorld.AddActor(clickGround);
    clickWorld.AddActor(clickChest);
    var clickEngine = FreshEngine(clickWorld);
    clickEngine.AddSheet(clickPlayer, parser.Parse("when Ground is clicked\n  add 1 to Walks\n"));
    clickEngine.AddSheet(clickGround, parser.Parse("when me is clicked\n  add 1 to GroundClicks\n"));
    clickEngine.AddSheet(clickChest, parser.Parse("when me is clicked\n  add 1 to ChestClicks\n"));
    clickEngine.RaiseClick(clickGround, TriggerKind.Clicked);
    clickEngine.Tick(0);
    Check(clickEngine.Variables.GetGlobal("Walks").AsNumber() == 1,
        "clicking Ground reaches `when Ground is clicked` on another sheet");
    Check(clickEngine.Variables.GetGlobal("GroundClicks").AsNumber() == 1,
        "`when me is clicked` fires on the clicked actor's own sheet");
    Check(clickEngine.Variables.GetGlobal("ChestClicks").IsNone(),
        "a click on Ground does not fire `when me is clicked` on an unrelated sheet");
    clickEngine.Tick(1);
    Check(clickEngine.Variables.GetGlobal("Walks").AsNumber() == 1,
        "a click is a one-shot push, not a steady trigger");

    clickEngine.RaiseClick(clickChest, TriggerKind.Clicked);
    clickEngine.Tick(2);
    Check(clickEngine.Variables.GetGlobal("ChestClicks").AsNumber() == 1,
        "clicking Chest fires its own `when me is clicked`");
    Check(clickEngine.Variables.GetGlobal("Walks").AsNumber() == 1,
        "clicking Chest does not fire `when Ground is clicked`");

    // ------------------------------------------------------------------
    // Task 7 Part B: `when me sees <thing> by <dist>` / `when me stops seeing <thing>`
    // ------------------------------------------------------------------

    var sees = parser.Parse("when me sees Player by 8\n  set Spotted to Spotted + 1\n");
    Check(sees.Events.Count == 1, "`when me sees Player by 8` parses as an event");
    var seesDesc = TriggerClassifier.Classify(sees.Events[0]);
    Check(seesDesc.Kind == TriggerKind.Sees && seesDesc.RequireName == "Player" && seesDesc.Distance == 8,
        "`when me sees Player by 8` classifies to Sees with RequireName \"Player\" and Distance 8");

    var stops = parser.Parse("when me stops seeing Player\n  set Lost to Lost + 1\n");
    Check(stops.Events.Count == 1, "`when me stops seeing Player` parses as an event");
    var stopsDesc = TriggerClassifier.Classify(stops.Events[0]);
    Check(stopsDesc.Kind == TriggerKind.StopsSeeing && stopsDesc.RequireName == "Player" && stopsDesc.Distance == -1,
        "`when me stops seeing Player` classifies to StopsSeeing with no distance (-1)");

    var stopsBy = parser.Parse("when me stops seeing Player by 8\n  set Lost to Lost + 1\n");
    var stopsByDesc = TriggerClassifier.Classify(stopsBy.Events[0]);
    Check(stopsByDesc.Kind == TriggerKind.StopsSeeing && stopsByDesc.Distance == 8,
        "`when me stops seeing Player by 8` keeps its own distance");

    var sightWorld = new FakeWorld();
    var sightSeeker = new FakeActor("Guard");
    var sightTarget = new FakeActor("Player");
    sightWorld.AddActor(sightSeeker);
    sightWorld.AddActor(sightTarget);
    sightWorld.SetDistance(sightSeeker, sightTarget, 2);
    var sightEngine = FreshEngine(sightWorld);
    sightEngine.AddSheet(sightSeeker, parser.Parse("when me sees Player by 8\n  set Spotted to Spotted + 1"));
    sightWorld.SetBlocking(sightSeeker, sightTarget, false);
    sightEngine.Tick(0);
    Check(sightEngine.Variables.GetGlobal("Spotted").AsNumber() == 1, "sight fires once when a target enters range with line of sight");
    sightEngine.Tick(1);
    Check(sightEngine.Variables.GetGlobal("Spotted").AsNumber() == 1, "still in sight does not refire (enter edge)");
    sightWorld.SetDistance(sightSeeker, sightTarget, 99);
    sightEngine.Tick(2);
    sightWorld.SetDistance(sightSeeker, sightTarget, 2);
    sightEngine.Tick(3);
    Check(sightEngine.Variables.GetGlobal("Spotted").AsNumber() == 2, "leaving sight and coming back refires");

    // Walls block sight.
    sightWorld.SetDistance(sightSeeker, sightTarget, 2);
    sightWorld.SetBlocking(sightSeeker, sightTarget, true);
    sightEngine.Tick(4);
    Check(sightEngine.Variables.GetGlobal("Spotted").AsNumber() == 2, "sight does not fire through a wall");
    sightWorld.SetBlocking(sightSeeker, sightTarget, false);
    sightEngine.Tick(5);
    Check(sightEngine.Variables.GetGlobal("Spotted").AsNumber() == 3, "sight refires once the wall is gone");

    // Falling edge: `stops seeing` fires once when sight ends.
    var lostWorld = new FakeWorld();
    var lostSeeker = new FakeActor("Guard");
    var lostTarget = new FakeActor("Player");
    lostWorld.AddActor(lostSeeker);
    lostWorld.AddActor(lostTarget);
    lostWorld.SetDistance(lostSeeker, lostTarget, 2);
    var lostEngine = FreshEngine(lostWorld);
    lostEngine.AddSheet(lostSeeker, parser.Parse("when me sees Player by 8\n  set Spotted to Spotted + 1\n\nwhen me stops seeing Player\n  set Lost to Lost + 1"));
    lostWorld.SetBlocking(lostSeeker, lostTarget, false);
    lostEngine.Tick(0);
    Check(lostEngine.Variables.GetGlobal("Spotted").AsNumber() == 1 && lostEngine.Variables.GetGlobal("Lost").IsNone(), "sight starts; nothing lost yet");
    lostWorld.SetBlocking(lostSeeker, lostTarget, true);
    lostEngine.Tick(1);
    Check(lostEngine.Variables.GetGlobal("Spotted").AsNumber() == 1 && lostEngine.Variables.GetGlobal("Lost").AsNumber() == 1, "`stops seeing` fires once when sight ends");
    lostEngine.Tick(2);
    Check(lostEngine.Variables.GetGlobal("Spotted").AsNumber() == 1 && lostEngine.Variables.GetGlobal("Lost").AsNumber() == 1, "still out of sight does not refire");
    lostWorld.SetBlocking(lostSeeker, lostTarget, false);
    lostEngine.Tick(3);
    Check(lostEngine.Variables.GetGlobal("Lost").AsNumber() == 1, "back in sight does not refire `stops seeing`");
    lostWorld.SetBlocking(lostSeeker, lostTarget, true);
    lostEngine.Tick(4);
    Check(lostEngine.Variables.GetGlobal("Lost").AsNumber() == 2, "losing sight again refires `stops seeing`");

    // `stops seeing` without `by <dist>` reuses the last `sees` range.
    var reuseWorld = new FakeWorld();
    var reuseSeeker = new FakeActor("Guard");
    var reuseTarget = new FakeActor("Player");
    reuseWorld.AddActor(reuseSeeker);
    reuseWorld.AddActor(reuseTarget);
    reuseWorld.SetDistance(reuseSeeker, reuseTarget, 6);
    var reuseEngine = FreshEngine(reuseWorld);
    reuseEngine.AddSheet(reuseSeeker, parser.Parse("when me sees Player by 8\n  set Spotted to Spotted + 1\n\nwhen me stops seeing Player\n  set Lost to Lost + 1"));
    reuseWorld.SetBlocking(reuseSeeker, reuseTarget, false);
    reuseEngine.Tick(0);
    Check(reuseEngine.Variables.GetGlobal("Spotted").AsNumber() == 1 && reuseEngine.Variables.GetGlobal("Lost").IsNone(), "sight established at range 6 within the configured 8");
    reuseWorld.SetDistance(reuseSeeker, reuseTarget, 10);
    reuseEngine.Tick(1);
    Check(reuseEngine.Variables.GetGlobal("Spotted").AsNumber() == 1 && reuseEngine.Variables.GetGlobal("Lost").AsNumber() == 1, "moving past 8 makes distance-less `stops seeing` fire (reuses range 8)");

    // ------------------------------------------------------------------
    // Task 7 Part B: `when me is near <thing> by <dist>` (near trigger)
    // ------------------------------------------------------------------

    var near = parser.Parse("when me is near Player by 1.5\n  set Nearing to Nearing + 1\n");
    Check(near.Events.Count == 1, "`when me is near Player by 1.5` parses as an event");
    var nearDesc = TriggerClassifier.Classify(near.Events[0]);
    Check(nearDesc.Kind == TriggerKind.Near && nearDesc.RequireName == "Player" && nearDesc.Distance == 1.5,
        "`when me is near Player by 1.5` classifies to Near with RequireName \"Player\" and Distance 1.5");

    var nearNoDist = parser.Parse("when me is near Player\n  set Nearing to Nearing + 1\n");
    var nearNoDistDesc = TriggerClassifier.Classify(nearNoDist.Events[0]);
    Check(nearNoDistDesc.Kind == TriggerKind.Near && nearNoDistDesc.Distance == -1,
        "`when me is near Player` classifies to Near with no distance (-1)");

    var nearTriggerWorld = new FakeWorld();
    var nearTriggerSeeker = new FakeActor("Guard");
    var nearTriggerTarget = new FakeActor("Player");
    nearTriggerWorld.AddActor(nearTriggerSeeker);
    nearTriggerWorld.AddActor(nearTriggerTarget);
    nearTriggerWorld.SetDistance(nearTriggerSeeker, nearTriggerTarget, 99); // out of range (> 1.5)
    var nearTriggerEngine = FreshEngine(nearTriggerWorld);
    nearTriggerEngine.AddSheet(nearTriggerSeeker, parser.Parse("when me is near Player by 1.5\n  set Nearing to Nearing + 1"));
    nearTriggerWorld.SetBlocking(nearTriggerSeeker, nearTriggerTarget, false);
    nearTriggerEngine.Tick(0);
    Check(nearTriggerEngine.Variables.GetGlobal("Nearing").IsNone(), "near does not fire when out of range");
    nearTriggerWorld.SetDistance(nearTriggerSeeker, nearTriggerTarget, 1); // enter range
    nearTriggerEngine.Tick(1);
    Check(nearTriggerEngine.Variables.GetGlobal("Nearing").AsNumber() == 1, "near fires once when a target enters range");
    nearTriggerEngine.Tick(2);
    Check(nearTriggerEngine.Variables.GetGlobal("Nearing").AsNumber() == 1, "still in range does not refire (enter edge)");
    nearTriggerWorld.SetDistance(nearTriggerSeeker, nearTriggerTarget, 99); // leave range
    nearTriggerEngine.Tick(3);
    Check(nearTriggerEngine.Variables.GetGlobal("Nearing").AsNumber() == 1, "leaving range does not refire");
    nearTriggerWorld.SetDistance(nearTriggerSeeker, nearTriggerTarget, 1); // re-enter range
    nearTriggerEngine.Tick(4);
    Check(nearTriggerEngine.Variables.GetGlobal("Nearing").AsNumber() == 2, "coming back into range refires near");

    // ------------------------------------------------------------------
    // Task 37 F3: a distance qualifier takes a number, `my <name>` or a global
    // ------------------------------------------------------------------
    // `by my Reach` used to parse and then read 0, which forced one melee/spell block per weapon.
    var reachLines = parser.Parse(
        "when every 1 seconds\n" +
        "  me is near Enemy by my Reach\n" +
        "  me is near Enemy by WatchRange\n" +
        "  me is near Enemy by 40\n" +
        "  me hears \"gunshot\" by my Hearing\n" +
        "  me is above Ledge by my Clearance\n" +
        "  set Probe to 1\n");
    var reachMy = Conditions.Parse(reachLines.Events[0].Body[0].Words);
    var reachGlobal = Conditions.Parse(reachLines.Events[0].Body[1].Words);
    var reachFixed = Conditions.Parse(reachLines.Events[0].Body[2].Words);
    var reachHear = Conditions.Parse(reachLines.Events[0].Body[3].Words);
    var reachAbove = Conditions.Parse(reachLines.Events[0].Body[4].Words);
    Check(reachMy.Kind == ConditionKind.Near && reachMy.Thing == "Enemy" &&
          reachMy.DistanceOwner == "my" && reachMy.DistanceName == "Reach",
        "`me is near Enemy by my Reach` parses its distance as the actor's own variable");
    Check(reachGlobal.Kind == ConditionKind.Near && reachGlobal.DistanceOwner == "global" &&
          reachGlobal.DistanceName == "WatchRange",
        "`by WatchRange` names a global instead");
    Check(reachFixed.Kind == ConditionKind.Near && reachFixed.DistanceOwner.Length == 0 &&
          Math.Abs(reachFixed.Distance - 40) < 1e-9,
        "`by 40` stays a fixed number");
    Check(reachHear.Kind == ConditionKind.Hears && reachHear.DistanceOwner == "my" &&
          reachHear.DistanceName == "Hearing",
        "`me hears \"gunshot\" by my Hearing` takes the same variable distance");
    Check(reachAbove.Kind == ConditionKind.Above && reachAbove.DistanceOwner == "my" &&
          reachAbove.DistanceName == "Clearance",
        "`me is above Ledge by my Clearance` takes it for the height margin too");

    // The condition reads it live: the same 50 cm gap passes at Reach 60 and fails at Reach 40.
    var reachCondWorld = new FakeWorld();
    var reachGuard = new FakeActor("Guard");
    var reachEnemy = new FakeActor("Enemy");
    reachCondWorld.AddActor(reachGuard);
    reachCondWorld.AddActor(reachEnemy);
    reachCondWorld.SetDistance(reachGuard, reachEnemy, 50);
    var reachCondEngine = FreshEngine(reachCondWorld);
    reachCondEngine.AddSheet(reachGuard,
        parser.Parse("when every 1 seconds\n  me is near Enemy by my Reach\n  set NearCount to NearCount + 1"));
    reachCondEngine.AddSheet(reachEnemy,
        parser.Parse("when every 1 seconds\n  me is near Guard by WatchRange\n  set WatchedCount to WatchedCount + 1"));
    reachCondEngine.Variables.SetLocal(reachGuard, "Reach", ValueBox.OfNumber(60));
    reachCondEngine.Tick(1);
    Check(reachCondEngine.Variables.GetGlobal("NearCount").AsNumber() == 1,
        "`me is near Enemy by my Reach` reaches 50 with `my Reach 60` (a 0 read would have failed)");
    reachCondEngine.Variables.SetLocal(reachGuard, "Reach", ValueBox.OfNumber(40));
    reachCondEngine.Tick(2);
    Check(reachCondEngine.Variables.GetGlobal("NearCount").AsNumber() == 1,
        "...and the distance is read live: `my Reach 40` stops passing at the same 50 cm");
    reachCondEngine.Variables.SetGlobal("WatchRange", ValueBox.OfNumber(60));
    reachCondEngine.Tick(3);
    Check(reachCondEngine.Variables.GetGlobal("WatchedCount").AsNumber() == 1,
        "`me is near Guard by WatchRange` reaches 50 from a 60 global");
    reachCondEngine.Variables.SetGlobal("WatchRange", ValueBox.OfNumber(40));
    reachCondEngine.Tick(4);
    Check(reachCondEngine.Variables.GetGlobal("WatchedCount").AsNumber() == 1,
        "...and the global is read live too");

    // The trigger edge: a variable range must arm, hold and re-arm like a literal one.
    var reachEdgeWorld = new FakeWorld();
    var reachEdgeGuard = new FakeActor("Guard");
    var reachEdgeEnemy = new FakeActor("Enemy");
    reachEdgeWorld.AddActor(reachEdgeGuard);
    reachEdgeWorld.AddActor(reachEdgeEnemy);
    reachEdgeWorld.SetDistance(reachEdgeGuard, reachEdgeEnemy, 100);
    var reachEdgeEngine = FreshEngine(reachEdgeWorld);
    reachEdgeEngine.AddSheet(reachEdgeGuard,
        parser.Parse("when me is near Enemy by my Reach\n  set Nearing to Nearing + 1"));
    reachEdgeEngine.Variables.SetLocal(reachEdgeGuard, "Reach", ValueBox.OfNumber(80));
    reachEdgeEngine.Tick(0);
    Check(reachEdgeEngine.Variables.GetGlobal("Nearing").IsNone(),
        "`when me is near Enemy by my Reach` stays quiet while the 100 gap is beyond `my Reach 80`");
    reachEdgeEngine.Variables.SetLocal(reachEdgeGuard, "Reach", ValueBox.OfNumber(150));
    reachEdgeEngine.Tick(1);
    Check(reachEdgeEngine.Variables.GetGlobal("Nearing").AsNumber() == 1,
        "widening Reach to 150 fires the near edge across the same 100 gap");
    reachEdgeEngine.Tick(2);
    Check(reachEdgeEngine.Variables.GetGlobal("Nearing").AsNumber() == 1,
        "still inside the variable range does not refire (enter edge)");
    reachEdgeWorld.SetDistance(reachEdgeGuard, reachEdgeEnemy, 200);
    reachEdgeEngine.Tick(3);
    reachEdgeWorld.SetDistance(reachEdgeGuard, reachEdgeEnemy, 100);
    reachEdgeEngine.Tick(4);
    Check(reachEdgeEngine.Variables.GetGlobal("Nearing").AsNumber() == 2,
        "leaving and coming back re-arms the variable-range edge");

    var reachGlobalDesc = TriggerClassifier.Classify(
        parser.Parse("when me is near Enemy by my Reach\n  set Nearing to Nearing + 1").Events[0]);
    Check(reachGlobalDesc.Kind == TriggerKind.Near && reachGlobalDesc.DistanceVariable == "Reach" &&
          reachGlobalDesc.DistanceVariableOwner == "my" && reachGlobalDesc.Distance == -1,
        "the near trigger records `my Reach` as its range, not a fixed distance");

    var globalRangeWorld = new FakeWorld();
    var globalRangeGuard = new FakeActor("Guard");
    var globalRangeEnemy = new FakeActor("Enemy");
    globalRangeWorld.AddActor(globalRangeGuard);
    globalRangeWorld.AddActor(globalRangeEnemy);
    globalRangeWorld.SetDistance(globalRangeGuard, globalRangeEnemy, 100);
    var globalRangeEngine = FreshEngine(globalRangeWorld);
    globalRangeEngine.AddSheet(globalRangeGuard,
        parser.Parse("when me is near Enemy by WatchRange\n  set Nearing to Nearing + 1"));
    globalRangeEngine.Variables.SetGlobal("WatchRange", ValueBox.OfNumber(150));
    globalRangeEngine.Tick(0);
    Check(globalRangeEngine.Variables.GetGlobal("Nearing").AsNumber() == 1,
        "`when me is near Enemy by WatchRange` uses the global");

    // ------------------------------------------------------------------
    // Task 7 Part G1: Enemy_LOS.events (line-of-sight chase, events only)
    // ------------------------------------------------------------------

    var losProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Enemy_LOS.events"));
    Check(losProgram.Events.Count == 7, $"Enemy_LOS.events parses into 7 events (got {losProgram.Events.Count})");

    // Patrol -> chase on the sight edge, hunt on the fall, patrol again after the 6 s timer.
    var losWorld = new FakeWorld();
    var losEnemy = new FakeActor("Enemy_LOS");
    var losPlayer = new FakeActor("Player");
    losWorld.AddActor(losEnemy);
    losWorld.AddActor(losPlayer);
    losWorld.SetDistance(losEnemy, losPlayer, 500); // outside the Zombie's 200 cm sight
    losWorld.SetBlocking(losEnemy, losPlayer, false);
    var losEngine = FreshEngine(losWorld);
    losEngine.AddSheet(losEnemy, losProgram);
    var losHurtProgram = parser.Parse("when message \"hurt\" arrives\n  set Hurts to Hurts + 1");
    losEngine.AddSheet(losPlayer, losHurtProgram);
    losEngine.Tick(0);
    Check(losEngine.Variables.GetLocal(losEnemy, "mode").AsText() == "patrol", "Enemy_LOS starts in patrol");
    Check(losEngine.Variables.GetLocal(losEnemy, "SightDistance").AsNumber() == 10,
        "Enemy_LOS copies the Zombie type's sight range");

    losWorld.SetDistance(losEnemy, losPlayer, 3);
    losEngine.Tick(0.1);
    Check(losEngine.Variables.GetLocal(losEnemy, "mode").AsText() == "chase", "seeing the player flips Enemy_LOS to chase");

    losWorld.SetBlocking(losEnemy, losPlayer, true);
    losEngine.Tick(0.2);
    Check(losEngine.Variables.GetLocal(losEnemy, "mode").AsText() == "hunt", "a broken ray flips Enemy_LOS to hunt");

    losEngine.Tick(6.3);
    Check(losEngine.Variables.GetLocal(losEnemy, "mode").AsText() == "patrol",
        "hunt gives up after 6 s without sight and returns to patrol");

    // Reacquiring inside the 6 s window keeps the chase (the `my mode is "hunt"` gate re-checks).
    var losReacquireWorld = new FakeWorld();
    var losReacquireEnemy = new FakeActor("Enemy_LOS");
    var losReacquirePlayer = new FakeActor("Player");
    losReacquireWorld.AddActor(losReacquireEnemy);
    losReacquireWorld.AddActor(losReacquirePlayer);
    losReacquireWorld.SetDistance(losReacquireEnemy, losReacquirePlayer, 500);
    losReacquireWorld.SetBlocking(losReacquireEnemy, losReacquirePlayer, false);
    var losReacquireEngine = FreshEngine(losReacquireWorld);
    losReacquireEngine.AddSheet(losReacquireEnemy, losProgram);
    losReacquireEngine.AddSheet(losReacquirePlayer, losHurtProgram);
    losReacquireEngine.Tick(0);
    losReacquireWorld.SetDistance(losReacquireEnemy, losReacquirePlayer, 3);
    losReacquireEngine.Tick(0.1);
    losReacquireWorld.SetBlocking(losReacquireEnemy, losReacquirePlayer, true);
    losReacquireEngine.Tick(0.2);
    losReacquireWorld.SetBlocking(losReacquireEnemy, losReacquirePlayer, false);
    losReacquireEngine.Tick(1);
    Check(losReacquireEngine.Variables.GetLocal(losReacquireEnemy, "mode").AsText() == "chase",
        "reacquiring during the hunt flips back to chase");
    losReacquireEngine.Tick(7);
    Check(losReacquireEngine.Variables.GetLocal(losReacquireEnemy, "mode").AsText() == "chase",
        "a reacquire inside the 6 s window is not reverted to patrol");

    // Melee contact still fires on the `near 1.5` enter edge during a chase.
    losReacquireWorld.SetDistance(losReacquireEnemy, losReacquirePlayer, 1);
    losReacquireEngine.Tick(7.1);
    losReacquireEngine.Tick(7.2); // messages are delivered on the next tick
    Check(losReacquireEngine.Variables.GetGlobal("Hurts").AsNumber() == 1,
        "Enemy_LOS sends `hurt` to the nearest player at melee range during a chase");

    // ------------------------------------------------------------------
    // Task 7 Part G3: arcade lane enemy + spawner (events only)
    // ------------------------------------------------------------------

    arcadeEnemyProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Arcade_Enemy.events"));
    Check(arcadeEnemyProgram.Events.Count == 7, $"Arcade_Enemy.events parses into 7 events (got {arcadeEnemyProgram.Events.Count})");

    var arcadeSpawnerProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Arcade_Spawner.events"));
    Check(arcadeSpawnerProgram.Events.Count == 5, $"Arcade_Spawner.events parses into 3 events (got {arcadeSpawnerProgram.Events.Count})");

    // Contact: the `near 1.5` enter edge hurts once per approach, never once per tick.
    var arcadeWorld = new FakeWorld();
    var arcadeEnemy = new FakeActor("Zombie");
    var arcadePlayer = new FakeActor("Player");
    arcadeWorld.AddActor(arcadeEnemy);
    arcadeWorld.AddActor(arcadePlayer);
    arcadeWorld.SetDistance(arcadeEnemy, arcadePlayer, 400);
    var arcadeEngine = FreshEngine(arcadeWorld);
    arcadeEngine.AddSheet(arcadeEnemy, arcadeEnemyProgram);
    arcadeEngine.AddSheet(arcadePlayer, parser.Parse("when message \"hurt\" arrives\n  set Hurts to Hurts + 1"));
    arcadeEngine.Tick(0);
    Check(arcadeEngine.Variables.GetGlobal("Hurts").IsNone(), "a lane further than 1.5 away does not hurt");

    arcadeWorld.SetDistance(arcadeEnemy, arcadePlayer, 1);
    arcadeEngine.Tick(0.1);
    arcadeEngine.Tick(0.2); // messages are delivered on the next tick
    Check(arcadeEngine.Variables.GetGlobal("Hurts").AsNumber() == 1,
        "the arcade enemy sends `hurt` on contact");
    arcadeEngine.Tick(0.3);
    Check(arcadeEngine.Variables.GetGlobal("Hurts").AsNumber() == 1, "standing in contact does not hurt again (enter edge)");

    arcadeWorld.SetDistance(arcadeEnemy, arcadePlayer, 40);
    arcadeEngine.Tick(0.4);
    arcadeWorld.SetDistance(arcadeEnemy, arcadePlayer, 1);
    arcadeEngine.Tick(0.5);
    arcadeEngine.Tick(0.6);
    Check(arcadeEngine.Variables.GetGlobal("Hurts").AsNumber() == 2, "a second approach hurts again");

    // Bullets: five 10-damage shots drop a zombie's 50 health, and the lane loses one alive.
    var arcadeBullet = new FakeActor("Bullet");
    arcadeWorld.AddActor(arcadeBullet);
    arcadeWorld.SetDistance(arcadeEnemy, arcadePlayer, 400); // out of melee, so only shots land
    arcadeEngine.Tick(0.7);
    Check(arcadeEngine.Variables.GetLocal(arcadeEnemy, "Health").AsNumber() == 50,
        $"the Zombie type gives the lane enemy 50 hit points (got {arcadeEngine.Variables.GetLocal(arcadeEnemy, "Health").AsNumber()})");

    for (int shot = 0; shot < 5; shot++)
    {
        arcadeEngine.PushContact(TriggerKind.Touches, arcadeEnemy, arcadeBullet);
        arcadeEngine.Tick(0.8 + shot * 0.1);
    }
    arcadeEngine.Tick(1.4); // the `health becomes 0` watch settles on the next tick
    Check(arcadeEngine.Variables.GetLocal(arcadeEnemy, "Health").AsNumber() == 0,
        $"five 10-damage shots empty a zombie's 50 health (got {arcadeEngine.Variables.GetLocal(arcadeEnemy, "Health").AsNumber()})");
    Check(arcadeEngine.Variables.GetGlobal("EnemiesAlive").AsNumber() == -1,
        $"dying decrements EnemiesAlive (the lane counter the spawner caps, got {arcadeEngine.Variables.GetGlobal("EnemiesAlive").AsNumber()})");
    Check(arcadeEngine.Variables.GetGlobal("Kills Zombie").AsNumber() == 1,
        $"the kill is counted against the enemy's type (got {arcadeEngine.Variables.GetGlobal("Kills Zombie").AsNumber()})");

    // Spawner: one enemy every 3 s while the player is near, and never past 4 alive.
    // The player needs a sheet too: a condition's `near <thing>` lookup finds actors through
    // the runtime's registered sheets (the same path `when me is near Player` takes in game).
    var spawnerWorld = new FakeWorld();
    var spawner = new FakeActor("Arcade_Spawner");
    var spawnerPlayer = new FakeActor("Player");
    spawnerWorld.AddActor(spawner);
    spawnerWorld.AddActor(spawnerPlayer);
    spawnerWorld.SetDistance(spawner, spawnerPlayer, 40);
    var spawnerEngine = FreshEngine(spawnerWorld);
    spawnerEngine.AddSheet(spawner, arcadeSpawnerProgram);
    spawnerEngine.AddSheet(spawnerPlayer, parser.Parse(@"when game starts
  set LaneReady to true"));
    spawnerEngine.Tick(0);
    Check(spawnerEngine.Variables.GetGlobal("EnemiesAlive").AsNumber() == 0, "the spawner zeroes the lane counter on appear");

    for (int beat = 1; beat <= 6; beat++)
        spawnerEngine.Tick(beat * 3);
    Check(spawnerEngine.Variables.GetGlobal("EnemiesAlive").AsNumber() == 4,
        $"the spawner fills to 4 alive and holds there (got {spawnerEngine.Variables.GetGlobal("EnemiesAlive").AsNumber()})");

    spawnerWorld.SetDistance(spawner, spawnerPlayer, 500);
    spawnerEngine.Tick(30);
    Check(spawnerEngine.Variables.GetGlobal("EnemiesAlive").AsNumber() == 4,
        $"the `me is near Player by 60` gate switches spawning off when the player walks away (got {spawnerEngine.Variables.GetGlobal("EnemiesAlive").AsNumber()})");

    // ------------------------------------------------------------------
    // Task 7 Part G4 phase 1: knockdown, stand-up and the Combo counter
    // ------------------------------------------------------------------

    var knockdownWorld = new FakeWorld();
    var knockdownEnemy = new FakeActor("Zombie");
    var knockdownPlayer = new FakeActor("Player");
    knockdownWorld.AddActor(knockdownEnemy);
    knockdownWorld.AddActor(knockdownPlayer);
    knockdownWorld.SetDistance(knockdownEnemy, knockdownPlayer, 400);
    var knockdownEngine = FreshEngine(knockdownWorld);
    var knockdownSheet = knockdownEngine.AddSheet(knockdownEnemy, arcadeEnemyProgram);
    knockdownEngine.AddSheet(knockdownPlayer, parser.Parse("when message \"hurt\" arrives\n  set Hurts to Hurts + 1"));
    var knockdownBullet = new FakeActor("Bullet");
    knockdownWorld.AddActor(knockdownBullet);
    knockdownEngine.Tick(0);
    Check(knockdownSheet.CurrentState == "walk",
        $"the lane enemy starts in the walk state (got {knockdownSheet.CurrentState})");

    // First hit: damage lands and the state flips to down on the same tick.
    knockdownEngine.PushContact(TriggerKind.Touches, knockdownEnemy, knockdownBullet);
    knockdownEngine.Tick(0.1);
    Check(knockdownSheet.CurrentState == "down",
        $"a shot knocks the lane enemy down (got {knockdownSheet.CurrentState})");
    Check(knockdownEngine.Variables.GetLocal(knockdownEnemy, "Health").AsNumber() == 40,
        $"the knockdown shot still costs 10 health (got {knockdownEngine.Variables.GetLocal(knockdownEnemy, "Health").AsNumber()})");

    // A downed enemy neither walks nor swings: standing in melee range does nothing.
    knockdownWorld.SetDistance(knockdownEnemy, knockdownPlayer, 1);
    knockdownEngine.Tick(0.2);
    knockdownEngine.Tick(0.3);
    Check(knockdownEngine.Variables.GetGlobal("Hurts").IsNone(), "a downed enemy cannot swing at the player");

    // Re-hit mid-stun: more damage, but the wait blocks are not restarted (still down at 0.5).
    knockdownEngine.PushContact(TriggerKind.Touches, knockdownEnemy, knockdownBullet);
    knockdownEngine.Tick(0.4);
    Check(knockdownEngine.Variables.GetLocal(knockdownEnemy, "Health").AsNumber() == 30,
        $"a burst still hurts a downed enemy (got {knockdownEngine.Variables.GetLocal(knockdownEnemy, "Health").AsNumber()})");
    knockdownEngine.Tick(0.5);
    Check(knockdownSheet.CurrentState == "getup",
        $"the enemy starts standing up 0.4 s after the first hit, not after the re-hit (got {knockdownSheet.CurrentState})");
    knockdownEngine.Tick(0.7);
    Check(knockdownSheet.CurrentState == "walk",
        $"the enemy is walking again 0.6 s after the hit (got {knockdownSheet.CurrentState})");
    Check(knockdownEngine.Variables.GetGlobal("Combo").AsNumber() == 1,
        $"standing up counts one combo hit (got {knockdownEngine.Variables.GetGlobal("Combo").AsNumber()})");

    // Two hits in a row: Combo 2, and the attack works again once the enemy is back on its feet.
    knockdownWorld.SetDistance(knockdownEnemy, knockdownPlayer, 40);
    knockdownEngine.Tick(0.8);
    knockdownWorld.SetDistance(knockdownEnemy, knockdownPlayer, 1);
    knockdownEngine.Tick(0.9);
    knockdownEngine.Tick(1.0); // messages are delivered on the next tick
    Check(knockdownEngine.Variables.GetGlobal("Hurts").AsNumber() == 1,
        $"the attack resumes once the enemy is walking again (got {knockdownEngine.Variables.GetGlobal("Hurts").AsNumber()})");

    knockdownEngine.PushContact(TriggerKind.Touches, knockdownEnemy, knockdownBullet);
    knockdownEngine.Tick(1.1);
    knockdownEngine.Tick(1.5); // 0.4 s down
    knockdownEngine.Tick(1.7); // 0.2 s stand-up
    Check(knockdownSheet.CurrentState == "walk" &&
          knockdownEngine.Variables.GetGlobal("Combo").AsNumber() == 2,
        $"two quick hits read Combo 2 (got {knockdownEngine.Variables.GetGlobal("Combo").AsNumber()})");

    // Combo decays one point per two seconds, run by the single spawner actor.
    spawnerEngine.Variables.SetGlobal("Combo", Game.ValueBox.OfNumber(3));
    spawnerEngine.Tick(32);
    Check(spawnerEngine.Variables.GetGlobal("Combo").AsNumber() == 2,
        $"the lane decays Combo by one every 2 s (got {spawnerEngine.Variables.GetGlobal("Combo").AsNumber()})");

    // ------------------------------------------------------------------
    // Task 7 Part G4 phase 2: the lane's three types share one sheet
    // ------------------------------------------------------------------

    // The shipped data file carries Knife and Brute next to the TK4 cast.
    EnemyTypes.LoadData(parser.Parse(File.ReadAllText("Source/Game/GameFiles/EnemyTypes.events")));

    var knifeRuntime = FreshEngine(new FakeWorld());
    var knifeActor = new FakeActor("Knife");
    knifeRuntime.AddSheet(knifeActor, arcadeEnemyProgram);
    knifeRuntime.Tick(0);
    Check(knifeRuntime.Variables.GetLocal(knifeActor, "Type").AsText() == "Knife" &&
          knifeRuntime.Variables.GetLocal(knifeActor, "Speed").AsNumber() == 110 &&
          knifeRuntime.Variables.GetLocal(knifeActor, "Health").AsNumber() == 30,
        $"a `Knife` template reads its type from its name: speed {knifeRuntime.Variables.GetLocal(knifeActor, "Speed").AsNumber()}, health {knifeRuntime.Variables.GetLocal(knifeActor, "Health").AsNumber()}");

    var bruteRuntime = FreshEngine(new FakeWorld());
    var bruteActor = new FakeActor("Brute");
    bruteRuntime.AddSheet(bruteActor, arcadeEnemyProgram);
    bruteRuntime.Tick(0);
    Check(bruteRuntime.Variables.GetLocal(bruteActor, "Type").AsText() == "Brute" &&
          bruteRuntime.Variables.GetLocal(bruteActor, "Speed").AsNumber() == 40 &&
          bruteRuntime.Variables.GetLocal(bruteActor, "Health").AsNumber() == 120,
        $"a `Brute` template reads its type from its name: speed {bruteRuntime.Variables.GetLocal(bruteActor, "Speed").AsNumber()}, health {bruteRuntime.Variables.GetLocal(bruteActor, "Health").AsNumber()}");

    // Three shots drop a Knife, and the kill is counted against Knife alone.
    var killWorld = new FakeWorld();
    var killKnife = new FakeActor("Knife");
    var killBullet = new FakeActor("Bullet");
    killWorld.AddActor(killKnife);
    killWorld.AddActor(killBullet);
    var killEngine = FreshEngine(killWorld);
    killEngine.AddSheet(killKnife, arcadeEnemyProgram);
    killEngine.Tick(0);
    for (int shot = 0; shot < 3; shot++)
    {
        killEngine.PushContact(TriggerKind.Touches, killKnife, killBullet);
        killEngine.Tick(0.1 + shot * 0.1);
    }
    killEngine.Tick(0.6); // the `Health becomes 0` watch settles on a later tick
    Check(killEngine.Variables.GetGlobal("Kills Knife").AsNumber() == 1 &&
          killEngine.Variables.GetGlobal("Kills Brute").IsNone(),
        $"the lane counts Knife kills apart from Brute (Knife {killEngine.Variables.GetGlobal("Kills Knife").AsNumber()}, Brute {killEngine.Variables.GetGlobal("Kills Brute").AsNumber()})");

    EnemyTypes.LoadData(null);

    // Condition lookups resolve player references the way triggers do (Task 7 G3 follow-up), so
    // the spawner's portable `me is near player by 60` works no matter what the hero is called.
    var thingWorld = new FakeWorld();
    var thingSeeker = new FakeActor("Seeker");
    var thingFirst = new FakeActor("Player1");
    var thingSecond = new FakeActor("Player2");
    thingWorld.AddActor(thingSeeker);
    thingWorld.AddActor(thingFirst);
    thingWorld.AddActor(thingSecond);
    thingWorld.SetDistance(thingSeeker, thingFirst, 5);
    thingWorld.SetDistance(thingSeeker, thingSecond, 50);
    var thingEngine = FreshEngine(thingWorld);
    thingEngine.AddSheet(thingSeeker, parser.Parse(@"when every 1 seconds
  me is near player by 10
  add 1 to NearAny

when every 1 seconds
  me is near nearest player by 10
  add 1 to NearNearest

when every 1 seconds
  me is near Player1 by 10
  add 1 to NearNamed

when every 1 seconds
  me is near player 2 by 10
  add 1 to NearSecond

when every 1 seconds
  me is near Player2 by 10
  add 1 to NearSecondNamed

when every 1 seconds
  player exists
  add 1 to PlayerExists

when every 1 seconds
  Ghost does not exist
  add 1 to GhostMissing"));
    thingEngine.AddSheet(thingFirst, parser.Parse(@"when game starts
  set Ready to true"));
    thingEngine.AddSheet(thingSecond, parser.Parse(@"when game starts
  set Ready to true"));
    thingEngine.Tick(0);
    thingEngine.Tick(1);
    Check(thingEngine.Variables.GetGlobal("NearAny").AsNumber() == 1,
        "a condition resolves lowercase `player` to the nearest player (`me is near player by 10`)");
    Check(thingEngine.Variables.GetGlobal("NearNearest").AsNumber() == 1,
        "`me is near nearest player by 10` is a two-word player reference in a condition");
    Check(thingEngine.Variables.GetGlobal("NearNamed").AsNumber() == 1,
        "an ordinary actor name still resolves by name (`me is near Player1 by 10`)");
    Check(thingEngine.Variables.GetGlobal("NearSecond").AsNumber() == 0 &&
          thingEngine.Variables.GetGlobal("NearSecondNamed").AsNumber() == 0,
        "`me is near player 2` / `Player2` measure the second player, not the nearest one");
    Check(thingEngine.Variables.GetGlobal("PlayerExists").AsNumber() == 1,
        "`player exists` answers through the same lookup");
    Check(thingEngine.Variables.GetGlobal("GhostMissing").AsNumber() == 1,
        "`Ghost does not exist` still reads a missing ordinary actor as missing");

actionParser = new EventParser();
actionHint = "";
GrabHint = message =>
{
    actionHint = message;
};

var moveSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  move forward speed 5"), null);
Check(moveSpec.Verb == ActionVerb.Move && moveSpec.Dir == "forward" && moveSpec.HasNumber && moveSpec.Number == 5,
    "`move forward speed 5` parses as Move_LEFT forward 5");

var fastSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  move left speed 9.5"), null);
Check(fastSpec.Verb == ActionVerb.Move && fastSpec.Dir == "left" && fastSpec.Number == 9.5,
    "`move left speed 9.5` keeps the decimal speed");

var bareMove = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  move backward"), null);
Check(bareMove.Verb == ActionVerb.Move && bareMove.Dir == "backward" && bareMove.HasNumber && bareMove.Number == 5,
    "`move backward` still maps the default speed 5");

var backMove = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  move back speed 5"), null);
Check(backMove.Verb == ActionVerb.Move && backMove.Dir == "backward" && backMove.HasNumber && backMove.Number == 5,
    "`move back speed 5` (the DESIGN �5 dir list) runs like `backward`");

var awaySpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  move away from Player"), null);
Check(awaySpec.Verb == ActionVerb.Move && awaySpec.Dir == "away" && awaySpec.Thing == "Player",
    "`move away from Player` reads the chaser target");

var stopSpec = ActionWords.Parse(RawWords(actionParser, @"when W is released
  stop moving"), null);
Check(stopSpec.Verb == ActionVerb.StopMoving, "`stop moving` parses");

var turnSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  turn left degrees 90"), null);
Check(turnSpec.Verb == ActionVerb.Turn && turnSpec.Dir == "left" && turnSpec.Number == 90,
    "`turn left degrees 90` parses");

var lookSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  look at Enemy"), null);
Check(lookSpec.Verb == ActionVerb.LookAt && lookSpec.Thing == "Enemy",
    "`look at Enemy` parses | V=" + lookSpec.Verb + " T=" + lookSpec.Thing + " LO=" + lookSpec.Leftover.Count);

var nearestLook = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  look at nearest Enemy"), null);
Check(nearestLook.Verb == ActionVerb.LookAt && nearestLook.Thing == "nearest Enemy",
    "`look at nearest Enemy` carries the qualifier through");

var thereLook = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  look at there"), null);
Check(thereLook.Verb == ActionVerb.LookAt && thereLook.Thing == "there",
    "`look at there` parses the clicked point as the thing to turn onto");

var randomGoto = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  goto random Waypoint"), null);
Check(randomGoto.Verb == ActionVerb.Goto && randomGoto.Thing == "random Waypoint",
    "`goto random Waypoint` carries the qualifier through");

var showTextSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  show text ""Game Over"""), null);
Check(showTextSpec.Verb == ActionVerb.ShowText && showTextSpec.Thing == "Game Over",
    "`show text \"Game Over\"` becomes the HUD text word");

var hideTextSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  hide text"), null);
Check(hideTextSpec.Verb == ActionVerb.HideText, "`hide text` becomes its own word");

var faceSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  face Player"), null);
Check(faceSpec.Verb == ActionVerb.Face && faceSpec.Thing == "Player",
    "`face Player` parses as the continuous tracker");

var teleportSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  teleport me to SpawnPoint"), null);
Check(teleportSpec.Verb == ActionVerb.Teleport && teleportSpec.Thing == "me" && teleportSpec.To == "SpawnPoint",
    "`teleport me to SpawnPoint` reads both things");

// Task 36 Part F: `save checkpoint` and `respawn at <thing>`.
var saveCheckpointSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  save checkpoint"), null);
Check(saveCheckpointSpec.Verb == ActionVerb.SaveCheckpoint && saveCheckpointSpec.Leftover.Count == 0,
    "`save checkpoint` parses as its own action | V=" + saveCheckpointSpec.Verb + " LO=" + saveCheckpointSpec.Leftover.Count);

var respawnSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  respawn at Checkpoint2"), null);
Check(respawnSpec.Verb == ActionVerb.Respawn && respawnSpec.To == "Checkpoint2",
    "`respawn at Checkpoint2` names the actor to come back at | V=" + respawnSpec.Verb + " TO=" + respawnSpec.To);

var respawnNumbered = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  respawn at Checkpoint 2"), null);
Check(respawnNumbered.Verb == ActionVerb.Respawn && respawnNumbered.To == "Checkpoint 2",
    "`respawn at Checkpoint 2` keeps Flax's duplicate number in the name");

string bareRespawnWarning = null;
var bareRespawn = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  respawn"), message => bareRespawnWarning = message);
Check(bareRespawn.Verb == ActionVerb.Unknown && bareRespawnWarning != null &&
      bareRespawnWarning.Contains("respawn at Checkpoint2"),
    "a bare `respawn` is refused with the shape to write | W=" + bareRespawnWarning);

// The checkpoint is four ordinary per-actor numbers, so Task 30's save carries it.
var checkpointVariables = new EventVariables();
var checkpointHost = new FakeActor("Player");
var checkpointWarnings = new List<string>();
checkpointVariables.OnWarning = message => checkpointWarnings.Add(message);
CheckpointPose missingPose;
Check(!Checkpoints.TryRead(checkpointVariables, checkpointHost, out missingPose) && checkpointWarnings.Count == 0,
    "a sheet that never saved a checkpoint reads none and warns nothing");

Checkpoints.Save(checkpointVariables, checkpointHost,
    new CheckpointPose { X = 120.5, Y = 30, Z = -4, Yaw = 90 });
CheckpointPose savedPose;
Check(Checkpoints.TryRead(checkpointVariables, checkpointHost, out savedPose) &&
      savedPose.X == 120.5 && savedPose.Y == 30 && savedPose.Z == -4 && savedPose.Yaw == 90,
    "`save checkpoint` round-trips X / Y / Z / yaw | read " + savedPose.X + ", " + savedPose.Y + ", " + savedPose.Z + ", " + savedPose.Yaw);
Check(checkpointVariables.LocalNames(checkpointHost).Contains(Checkpoints.XVariable) &&
      checkpointVariables.GetLocal(checkpointHost, Checkpoints.YVariable).AsNumber() == 30 &&
      checkpointVariables.GetLocal(checkpointHost, Checkpoints.ZVariable).AsNumber() == -4,
    "the checkpoint is per-actor variables a save file copies (and `my CheckpointX` can read)");
Check(Math.Abs(Checkpoints.YawOf(0, 0, 0, 1)) < 1e-9 &&
      Math.Abs(Checkpoints.YawOf(0, 0.7071067811865476, 0, 0.7071067811865476) - 90) < 1e-6 &&
      Math.Abs(Math.Abs(Checkpoints.YawOf(0, 1, 0, 0)) - 180) < 1e-6,
    "yaw reads out of the actor's orientation quaternion");

var pushSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  push other up strength 10"), null);
Check(pushSpec.Verb == ActionVerb.Push && pushSpec.Thing == "other" && pushSpec.Dir == "up" && pushSpec.Number == 10,
    "`push other up strength 10` parses");

var pushQuick = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  push other left"), null);
Check(pushQuick.Verb == ActionVerb.Push && pushQuick.Dir == "left" && pushQuick.HasNumber && pushQuick.Number == 5,
    "`push other left` sets the quiet strength 5");

var gotoSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  goto SpawnPoint"), null);
Check(gotoSpec.Verb == ActionVerb.Goto && gotoSpec.Thing == "SpawnPoint",
    "`goto SpawnPoint` parses");

var gotoSpeedSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  goto random Waypoint speed 40"), null);
Check(gotoSpeedSpec.Verb == ActionVerb.Goto && gotoSpeedSpec.Thing == "random Waypoint" &&
      gotoSpeedSpec.HasNumber && gotoSpeedSpec.Number == 40,
    "`goto random Waypoint speed 40` carries qualifier and speed");

var gotoDefaultSpeedSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  goto SpawnPoint"), null);
Check(gotoDefaultSpeedSpec.Verb == ActionVerb.Goto && gotoDefaultSpeedSpec.HasNumber &&
      gotoDefaultSpeedSpec.Number == 5,
    "`goto SpawnPoint` defaults to speed 5");

var gotoFacingSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  goto Player facing forward"), null);
Check(gotoFacingSpec.Verb == ActionVerb.Goto && gotoFacingSpec.Thing == "Player" &&
      gotoFacingSpec.FaceForward && gotoFacingSpec.Number == 5,
    "`goto Player facing forward` sets FaceForward and defaults speed");

var gotoFacingSpeedSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  goto random Waypoint speed 40 facing forward"), null);
Check(gotoFacingSpeedSpec.Verb == ActionVerb.Goto && gotoFacingSpeedSpec.Thing == "random Waypoint" &&
      gotoFacingSpeedSpec.HasNumber && gotoFacingSpeedSpec.Number == 40 && gotoFacingSpeedSpec.FaceForward,
    "`goto random Waypoint speed 40 facing forward` carries qualifier, speed, and FaceForward");

var gotoBySpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  goto nearest Enemy by 70 facing forward"), null);
Check(gotoBySpec.Verb == ActionVerb.Goto && gotoBySpec.Thing == "nearest Enemy" &&
      gotoBySpec.HasStopBy && gotoBySpec.StopBy == 70 && gotoBySpec.FaceForward &&
      gotoBySpec.HasNumber && gotoBySpec.Number == 5,
    "`goto nearest Enemy by 70 facing forward` carries a stop-short distance and still defaults the speed");

var gotoFacingBySpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  goto Player facing forward speed 40 by 60"), null);
Check(gotoFacingBySpec.Verb == ActionVerb.Goto && gotoFacingBySpec.StopBy == 60 &&
      gotoFacingBySpec.HasNumber && gotoFacingBySpec.Number == 40 && gotoFacingBySpec.FaceForward,
    "the `by` and `facing forward` qualifiers read in either order beside a speed");

var gotoPlainStopBySpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  goto SpawnPoint"), null);
Check(!gotoPlainStopBySpec.HasStopBy && gotoPlainStopBySpec.StopBy == 0,
    "a plain `goto` keeps walking the whole way: no stop distance unless the sheet wrote `by`");

var destroyMe = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  destroy me"), null);
Check(destroyMe.Verb == ActionVerb.Destroy && destroyMe.Thing == "me", "`destroy me` parses");

var spawnSpec = ActionWords.Parse(RawWords(actionParser, @"when me overlaps SpawnPoint
  spawn Bullet at me"), null);
Check(spawnSpec.Verb == ActionVerb.Spawn && spawnSpec.Thing == "Bullet" && spawnSpec.To == "me",
    "`spawn Bullet at me` parses");

var spawnAtThing = ActionWords.Parse(RawWords(actionParser, @"when me overlaps SpawnPoint
  spawn Coin at SpawnPoint"), null);
Check(spawnAtThing.Verb == ActionVerb.Spawn && spawnAtThing.Thing == "Coin" && spawnAtThing.To == "SpawnPoint",
    "`spawn Coin at SpawnPoint` parses");

var soundSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  play sound ""Thud.wav"""), null);
Check(soundSpec.Verb == ActionVerb.PlaySound && soundSpec.Thing == "Thud.wav",
    "`play sound \"Thud.wav\"` reads the file");

// Sound lookup keys ignore folder, .flax and the audio extension, case-insensitively.
Check(AssetNames.Key("sounds/hurt.wav.flax") == "hurt", "sound key strips folder and .flax and .wav");
Check(AssetNames.Key(@"Content\sounds\boom.flax") == "boom", "sound key accepts backslash paths");
Check(AssetNames.Key("Hurt.WAV") == "hurt", "sound key is case-insensitive");
Check(AssetNames.Key("shot") == "shot", "sound key leaves a plain name alone");
Check(AssetNames.Key("boom9") == "boom9", "sound key keeps digits");
Check(AssetNames.Key("") == "" && AssetNames.Key(null) == "", "sound key handles empty input");

// Verbose imported clip names answer to the action name at their end.
Check(AssetNames.Suffixes("bge dragon 2.07 animation walk").Contains("walk"),
    "a verbose clip path answers to its last word");
Check(AssetNames.Suffixes("bge dragon 2.07 animation idle pose").Contains("idle pose"),
    "multi-word clip names keep their tail");
Check(AssetNames.Suffixes("walk").Count() == 1, "a plain name yields only itself");
Check(AssetNames.Suffixes("").Count() == 0, "empty key yields nothing");

var animSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  play anim ""Attack"""), null);
Check(animSpec.Verb == ActionVerb.PlayAnim && animSpec.Thing == "Attack", "`play anim \"Attack\"` parses");

var stopSound = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  stop sound"), null);
Check(stopSound.Verb == ActionVerb.StopSound, "`stop sound` parses");

var stopAnim = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  stop anim"), null);
Check(stopAnim.Verb == ActionVerb.StopAnim, "`stop anim` parses");

var cameraSpec = ActionWords.Parse(RawWords(actionParser, @"when game starts
  camera follows me"), null);
Check(cameraSpec.Verb == ActionVerb.CameraFollow && cameraSpec.Thing == "me",
    "`camera follows me` parses to CameraFollow");

var cameraLooks = ActionWords.Parse(RawWords(actionParser, @"when game starts
  camera looks at Chest"), null);
Check(cameraLooks.Verb == ActionVerb.CameraLooksAt && cameraLooks.Thing == "Chest",
    "`camera looks at Chest` parses to CameraLooksAt");

var cameraAt = ActionWords.Parse(RawWords(actionParser, @"when game starts
  camera at CameraDoor"), null);
Check(cameraAt.Verb == ActionVerb.CameraAt && cameraAt.Thing == "CameraDoor",
    "`camera at CameraDoor` parses to CameraAt");

var cameraSwitch = ActionWords.Parse(RawWords(actionParser, @"when game starts
  camera switch CameraDoor"), null);
Check(cameraSwitch.Verb == ActionVerb.CameraSwitch && cameraSwitch.Thing == "CameraDoor",
    "`camera switch CameraDoor` parses to CameraSwitch");

var loopAnim = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  loop anim ""Walk"""), null);
Check(loopAnim.Verb == ActionVerb.LoopAnim && loopAnim.Thing == "Walk", "`loop anim \"Walk\"` parses");

var animSpeedSpec = ActionWords.Parse(RawWords(actionParser, "when W is held\n  set anim speed to 1.5"), null);
Check(animSpeedSpec.Verb == ActionVerb.SetAnimSpeed && Math.Abs(animSpeedSpec.Number - 1.5) < 1e-9,
    "`set anim speed to 1.5` parses to SetAnimSpeed, not a global called \"anim speed\"");

var animSpeedVariableSpec = ActionWords.Parse(RawWords(actionParser, "when W is held\n  set anim speed to my Speed / 60"), null);
Check(animSpeedVariableSpec.Verb == ActionVerb.SetAnimSpeed && !animSpeedVariableSpec.HasNumber &&
      animSpeedVariableSpec.AmountNode != null,
    "`set anim speed` takes any value: `set anim speed to my Speed / 60`");

string animSpeedHint = "";
var badAnimSpeed = ActionWords.Parse(RawWords(actionParser, "when W is held\n  set anim speed 1.5"), message => animSpeedHint = message);
Check(badAnimSpeed.Verb == ActionVerb.Unknown && animSpeedHint.Contains("set anim speed to 1.5"),
    "a broken `set anim speed` line explains the shape it wants");

Check(Math.Abs(AnimPlayback.ClampSpeed(0) - AnimPlayback.MinSpeed) < 1e-6 &&
      Math.Abs(AnimPlayback.ClampSpeed(99) - AnimPlayback.MaxSpeed) < 1e-6 &&
      Math.Abs(AnimPlayback.ClampSpeed(1.5) - 1.5) < 1e-6,
    "anim speed clamps into the range Flax can play");
Check(Math.Abs(AnimPlayback.EndTime(10, 2, 2) - 11) < 1e-9 &&
      Math.Abs(AnimPlayback.EndTime(10, 2, 0.5) - 14) < 1e-9,
    "a one-shot ends after its length divided by the speed");
Check(Math.Abs(AnimPlayback.RetimedEnd(11, 10, 2, 1, 2) - 11.5) < 1e-9 &&
      Math.Abs(AnimPlayback.RetimedEnd(12, 10, 2, 1, 2) - 12) < 1e-9,
    "changing speed mid-clip keeps the time already played");

var hideSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  hide me"), null);
Check(hideSpec.Verb == ActionVerb.Hide && hideSpec.Thing == "me", "`hide me` parses (hiding)");

var showSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  show PausePanel"), null);
Check(showSpec.Verb == ActionVerb.Show && showSpec.Thing == "PausePanel", "`show PausePanel` parses");

var restartSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  restart scene"), null);
Check(restartSpec.Verb == ActionVerb.RestartScene, "`restart scene` parses");

var loadSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  load scene ""Menus"""), null);
Check(loadSpec.Verb == ActionVerb.LoadScene && loadSpec.Thing == "Menus",
    "`load scene \"Menus\"` parses");

var quitSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  quit game"), null);
Check(quitSpec.Verb == ActionVerb.QuitGame, "`quit game` parses");

var printSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  print ""W is held"""), null);
Check(printSpec.Verb == ActionVerb.Print && printSpec.Thing == "W is held",
    "`print \"...\"` parses with quoted string");

var printPlain = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  print W is held"), null);
Check(printPlain.Verb == ActionVerb.Print && printPlain.Thing == "W is held",
    "`print W is held` parses plain text (joins remaining words)");

var debugSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  debug Score changed"), null);
Check(debugSpec.Verb == ActionVerb.Print && debugSpec.Thing == "Score changed",
    "`debug` is an alias for `print`");

var bananaAction = ActionWords.Parse(LooseWords("banana", "time"), GrabHint);
Check(bananaAction.Verb == ActionVerb.Unknown && actionHint.Contains("banana"),
    "an odd action line gets the unknown-word explanation");

actionHint = "";
var oddMove = ActionWords.Parse(LooseWords("move", "sideways"), GrabHint);
Check(oddMove.Verb == ActionVerb.Unknown && actionHint.Contains("\u201Cmove\u201D"),
    "a bent `move` line explains the shape (move looks like this)");

// ---- Task 4 Part C: physics-native movement (opt-in, pure decisions) ----

Check(PhysicsMovement.ModeFor(false, true, false) == PhysicsMoveMode.Transform,
    "physics movement stays off by default even when the actor has a RigidBody");
Check(PhysicsMovement.ModeFor(true, false, false) == PhysicsMoveMode.Transform,
    "opting in without a RigidBody keeps the transform path");
Check(PhysicsMovement.ModeFor(true, true, false) == PhysicsMoveMode.Dynamic,
    "an opted-in dynamic body is driven by LinearVelocity");
Check(PhysicsMovement.ModeFor(true, true, true) == PhysicsMoveMode.Kinematic,
    "an opted-in kinematic body is driven by a swept AddMovement");

PhysicsMovement.DynamicVelocity(0, 0, -1, 80, 0, out double pvx, out double pvy, out double pvz);
Check(Math.Abs(pvx) < 1e-9 && Math.Abs(pvy) < 1e-9 && Math.Abs(pvz + 80) < 1e-9,
    "a forward move at speed 80 becomes velocity (0, 0, -80)");

PhysicsMovement.DynamicVelocity(1, 0, 0, 5, -9.8, out pvx, out pvy, out pvz);
Check(Math.Abs(pvx - 5) < 1e-9 && Math.Abs(pvy + 9.8) < 1e-9 && Math.Abs(pvz) < 1e-9,
    "a horizontal move keeps the body's vertical speed (gravity still falls)");

PhysicsMovement.DynamicVelocity(0, 1, 0, 5, -9.8, out pvx, out pvy, out pvz);
Check(Math.Abs(pvx) < 1e-9 && Math.Abs(pvy - 5) < 1e-9 && Math.Abs(pvz) < 1e-9,
    "a vertical move overrides the current vertical speed");

PhysicsMovement.BrakeVelocity(4, out pvx, out pvy, out pvz);
Check(Math.Abs(pvx) < 1e-9 && Math.Abs(pvy - 4) < 1e-9 && Math.Abs(pvz) < 1e-9,
    "`stop moving` brakes horizontal velocity but keeps a fall");

Check(PhysicsMovement.PushModeFor(false, false) == PhysicsPushMode.Transform &&
      PhysicsMovement.PushModeFor(true, true) == PhysicsPushMode.Sweep,
    "`push` nudges with no body and sweeps a kinematic body");
Check(PhysicsMovement.PushModeFor(true, false) == PhysicsPushMode.Impulse,
    "`push` becomes a real impulse on a dynamic body");

// ---- Task 12 Part A: CharacterController as a third, opt-in movement type ----

Check(PhysicsMovement.ModeFor(true, true, false, false) == PhysicsMoveMode.Character,
    "an opted-in CharacterController walks with collide-and-slide Move");
Check(PhysicsMovement.ModeFor(true, true, true, true) == PhysicsMoveMode.Character,
    "a CharacterController wins over a RigidBody (it is the purpose-built walking body)");
Check(PhysicsMovement.ModeFor(false, true, true, false) == PhysicsMoveMode.Transform,
    "the CharacterController path is still opt-in (flag off = transform)");
Check(PhysicsMovement.ModeFor(true, false, true, false) == PhysicsMoveMode.Dynamic &&
      PhysicsMovement.ModeFor(true, false, true, true) == PhysicsMoveMode.Kinematic,
    "without a CharacterController the RigidBody modes are unchanged");

var characterDefaults = new CharacterBodySettings().Sanitized();
Check(characterDefaults.Radius == 50f && characterDefaults.Height == 150f &&
      characterDefaults.StepOffset == 30f && characterDefaults.SlopeLimit == 45f &&
      characterDefaults.GroundCheckDistance == 10f,
    "character body defaults match the Flax CharacterController defaults (radius 50, height 150, step 30, slope 45)");

var cleanedCharacter = new CharacterBodySettings
{
    Radius = -5f, Height = 20f, StepOffset = 80f, SlopeLimit = 140f, GroundCheckDistance = -1f,
}.Sanitized();
Check(cleanedCharacter.Radius >= 1f && cleanedCharacter.Height == 20f &&
      cleanedCharacter.StepOffset <= cleanedCharacter.Height &&
      cleanedCharacter.SlopeLimit == 100f && cleanedCharacter.GroundCheckDistance == 0f,
    "character settings are clamped (step offset never taller than the capsule, real angles/distances)");

PhysicsMovement.CharacterDisplacement(0, 0, -1, 120, 0.5, out double chx, out double chy, out double chz);
Check(Math.Abs(chx) < 1e-9 && Math.Abs(chy) < 1e-9 && Math.Abs(chz + 60) < 1e-9,
    "character displacement is direction × speed × tick (120/s for half a second = 60)");

// ---- Task 12 Part B: body-aware goto path following ----

Check(!PhysicsMovement.ReachesWaypoint(10, 120, 0.05) &&
      PhysicsMovement.ReachesWaypoint(6, 120, 0.05) &&
      PhysicsMovement.ReachesWaypoint(3, 120, 0.05),
    "a goto tick reaches the waypoint only when the remaining distance fits in one step");

Check(Math.Abs(PhysicsMovement.PathSpeed(10, 120, 0.05) - 120) < 1e-9,
    "goto keeps full speed while the waypoint is still ahead");
Check(Math.Abs(PhysicsMovement.PathSpeed(3, 120, 0.05) - 60) < 1e-9,
    "on the reaching tick goto slows just enough to land exactly on the waypoint");
Check(Math.Abs(PhysicsMovement.PathSpeed(4.9, 120, 0.05) - 98) < 1e-9,
    "the landing speed never exceeds the authored speed");
Check(Math.Abs(PhysicsMovement.PathSpeed(3, 120, 0) - 120) < 1e-9,
    "a zero-length tick cannot divide by zero (speed unchanged)");

// ---- Task 12 Part C: ground / slope / collision handling ----

Check(PhysicsMovement.IsWalkableSlope(1.0, 45) &&
      PhysicsMovement.IsWalkableSlope(Math.Cos(30 * Math.PI / 180), 45),
    "flat ground and a 30° slope are walkable under a 45° limit");
Check(!PhysicsMovement.IsWalkableSlope(Math.Cos(60 * Math.PI / 180), 45),
    "a 60° slope is rejected by a 45° limit (the character won't climb it)");
Check(PhysicsMovement.IsWalkableSlope(1.0, 0) &&
      !PhysicsMovement.IsWalkableSlope(Math.Cos(1 * Math.PI / 180), 0),
    "a 0° limit still allows flat ground but rejects any real slope");

Check(Math.Abs(PhysicsMovement.FeetY(500, false, 150, 50) - 375) < 1e-9 &&
      Math.Abs(PhysicsMovement.FeetY(500, true, 150, 50) - 500) < 1e-9,
    "feet sit half the capsule below a CapsuleCenter origin, and at the origin itself in Base mode");

Check(Math.Abs(PhysicsMovement.FallSpeed(-100, true, 981, 0.5)) < 1e-9,
    "a grounded character stops falling instead of accumulating speed");
Check(Math.Abs(PhysicsMovement.FallSpeed(0, false, PhysicsMovement.DefaultGravity, 0.5) + 490.5) < 1e-9,
    "an airborne character accelerates by gravity each tick (981 cm/s² for half a second)");

PhysicsMovement.CharacterStep(0, 0, -1, 100, 0, true, PhysicsMovement.DefaultGravity, 2, 0.1,
    out double gx, out double gy, out double gz, out double gFall);
Check(Math.Abs(gz + 10) < 1e-9 && Math.Abs(gx) < 1e-9 &&
      Math.Abs(gy + 0.2) < 1e-9 && Math.Abs(gFall + 2) < 1e-9,
    "a grounded character walks at speed and sticks to the floor with a small downward snap");

PhysicsMovement.CharacterStep(0, 0, -1, 100, -50, false, PhysicsMovement.DefaultGravity, 2, 0.1,
    out gx, out gy, out gz, out gFall);
Check(Math.Abs(gx) < 1e-9 && Math.Abs(gz) < 1e-9 &&
      Math.Abs(gy + 14.81) < 1e-9 && Math.Abs(gFall + 148.1) < 1e-9,
    "an airborne character falls straight down with no air steering");

PhysicsMovement.CharacterStep(0, 1, 0, 100, 0, false, PhysicsMovement.DefaultGravity, 2, 0.1,
    out gx, out gy, out gz, out gFall);
Check(Math.Abs(gy - 10) < 1e-9 && Math.Abs(gFall) < 1e-9,
    "an explicit up move still wins over gravity (elevators and flying characters)");

PhysicsMovement.CharacterStep(0, 0, -1, 100, 0, true, PhysicsMovement.DefaultGravity, 2, 0,
    out gx, out gy, out gz, out gFall);
Check(Math.Abs(gx) < 1e-9 && Math.Abs(gy) < 1e-9 && Math.Abs(gz) < 1e-9,
    "a zero-length character tick moves nothing");

// ---- Task 12 Part D: integration with the existing movement words ----

Check(PhysicsMovement.IsTurnDirection("left") && PhysicsMovement.IsTurnDirection("right") &&
      !PhysicsMovement.IsTurnDirection("up") && !PhysicsMovement.IsTurnDirection("forward"),
    "`turn` only accepts left/right (not every direction word)");
Check(PhysicsMovement.SignedTurnDegrees("left", 90) == -90 &&
      PhysicsMovement.SignedTurnDegrees("right", 90) == 90,
    "`turn left/right degrees 90` becomes the correct signed local yaw (Flax +Y turns right)");
Check(PhysicsMovement.SignedTurnDegrees("up", 90) == 0,
    "an unsupported turn direction cannot spin the actor");

Check(PhysicsMovement.PushModeFor(false, false, true, false) == PhysicsPushMode.Transform &&
      PhysicsMovement.PushModeFor(true, false, false, false) == PhysicsPushMode.Transform,
    "`push` stays a transform nudge when physics movement is off or the target has no body");
Check(PhysicsMovement.PushModeFor(true, true, false, false) == PhysicsPushMode.Character,
    "`push` moves a CharacterController through its collide-and-slide Move");
Check(PhysicsMovement.PushModeFor(true, false, true, true) == PhysicsPushMode.Sweep,
    "`push` sweeps a kinematic body so it cannot tunnel");
Check(PhysicsMovement.PushModeFor(true, false, true, false) == PhysicsPushMode.Impulse,
    "`push` is a real impulse on a dynamic body");
Check(PhysicsMovement.PushModeFor(true, true, true, false) == PhysicsPushMode.Character,
    "a CharacterController wins over a RigidBody for push, just like movement");

var physicsEngine = FreshEngine(new FakeWorld());
var physicsSheet = physicsEngine.AddSheet(new FakeActor("Mover"),
    parser.Parse("when me appears\n  move forward speed 5"));
Check(!physicsSheet.UsePhysicsMovement, "a sheet starts with physics movement off (transform default)");
Check(physicsSheet.GroundCheckDistance > 0f, "a sheet starts with a sane character ground-check distance");
physicsSheet.UsePhysicsMovement = true;
physicsSheet.GroundCheckDistance = 25f;
physicsEngine.SwapSheetProgram(physicsSheet, parser.Parse("when me appears\n  move forward speed 9"));
Check(physicsSheet.UsePhysicsMovement, "the physics opt-in survives a hot-reload swap");
Check(physicsSheet.GroundCheckDistance == 25f,
    "the character ground-check distance survives a hot-reload swap");

var flagWorld = new FakeWorld();
var flagEngine = FreshEngine(flagWorld);
var flagSheet = flagEngine.AddSheet(new FakeActor("Flagged"),
    parser.Parse("when me appears\n  move forward speed 5"));
flagSheet.UsePhysicsMovement = true;
SheetInstance seenSheet = null;
flagEngine.OnRawAction = (context, words) => seenSheet = context.Sheet;
flagEngine.Tick(0);
Check(ReferenceEquals(seenSheet, flagSheet),
    "actions can read their sheet's physics flag (context.Sheet is set while ticking)");

string tempBase = Path.Combine(Path.GetTempPath(), "evtest-" + Guid.NewGuid().ToString("N"));
string gameDir = Path.Combine(tempBase, "Source", "Game", "GameFiles");
Directory.CreateDirectory(gameDir);
File.WriteAllText(Path.Combine(gameDir, "Player.events"), "when game starts\n  set Score to 0");
File.WriteAllText(Path.Combine(gameDir, "Broken.events"), "when game starts\n  banana");
string located = EventFiles.LocateGameFiles(gameDir);
Check(located == gameDir, "the loader finds the GameFiles folder itself");
string fromDeep = EventFiles.LocateGameFiles(Path.Combine(tempBase, "Source", "Game"));
Check(fromDeep == gameDir, "the loader walks up from a deeper folder");
Check(EventFiles.LocateGameFiles(tempBase) == gameDir, "the loader finds GameFiles from the project root");
File.WriteAllText(Path.Combine(tempBase, "Solo.events"), "when game starts\n  set Score to 0");
string looseRoot = Path.Combine(tempBase, "Loose");
Directory.CreateDirectory(Path.Combine(looseRoot, "GameFiles"));
File.WriteAllText(Path.Combine(looseRoot, "GameFiles", "Solo.events"), "when game starts\n  set Score to 0");
Check(EventFiles.LocateGameFiles(looseRoot) == Path.Combine(looseRoot, "GameFiles"),
    "a loose GameFiles folder works too (GameFiles path found)");
Check(EventFiles.LocateGameFiles(Path.GetTempPath()) == null,
    "no GameFiles anywhere is null (not a crash)");

var loaded = EventFiles.LoadAll(gameDir);
Check(loaded.Count == 2, "the loader reads both .events files");
Check(loaded[0].Name == "Broken" && loaded[1].Name == "Player", "the loader sorts files by name");
Check(loaded[0].Error.Length > 0 && loaded[0].Error.Contains("banana"),
    "the broken file surfaces its friendly error");
Check(loaded[0].File != null && loaded[0].File.Events.Count == 0,
    "a broken parse yields an empty tree (the old tree keeps playing during hot reload)");
Check(loaded[1].Error.Length == 0 && loaded[1].File.Events.Count == 1,
    "the good file parses to one event");

var nameCandidates = new List<string> { "Player", "Game", "Bullet", "Enemy" };
Check(EventFiles.SuggestFileName("Playr", nameCandidates) == "Player",
    "a typo file name suggests the closest real file (Playr → Player)");
Check(EventFiles.SuggestFileName("bullet", nameCandidates) == "Bullet",
    "case differences still suggest the file (bullet → Bullet)");
Check(EventFiles.SuggestFileName("Wombat", nameCandidates) == null,
    "a far-off file name gets no suggestion instead of a wrong one");

Directory.Delete(tempBase, true);

var reloadParser = new EventParser();
var reloadEngine = FreshEngine(new FakeWorld());
var timerBefore = reloadParser.Parse(@"when every 1 seconds
  add 1 to TimerTicks");
var timerSheet = reloadEngine.AddSheet(new FakeActor("Watcher"), timerBefore);
reloadEngine.Tick(0.5);
Check(reloadEngine.Variables.GetGlobal("TimerTicks").Kind == ValueKind.None, "before the swap the timer keeps its old counting");
reloadEngine.Tick(1);
Check(reloadEngine.Variables.GetGlobal("TimerTicks").AsNumber() == 1, "the old program fires its own timer first");

reloadEngine.Variables.SetGlobal("Score", ValueBox.OfNumber(5));
reloadEngine.Variables.SetGlobal("TimerTicks", ValueBox.OfNumber(1));
var timerAfter = reloadParser.Parse(@"when every 0.5 seconds
  add 1 to HalfTicks");
reloadEngine.SwapSheetProgram(timerSheet, timerAfter);
Check(reloadEngine.Variables.GetGlobal("Score").AsNumber() == 5,
    "variable values survive the swap untouched");
reloadEngine.Tick(1.5);
Check(reloadEngine.Variables.GetGlobal("HalfTicks").AsNumber() == 1 && reloadEngine.Variables.GetGlobal("TimerTicks").AsNumber() == 1,
    "after the swap the new program's timer runs and the old one is gone");

var waitingBefore = reloadParser.Parse(@"when game starts
  wait 2 seconds
  set ResumeLog to Late");
var waitingSheet = reloadEngine.AddSheet(new FakeActor("Waiter"), waitingBefore);
reloadEngine.SessionStarted();
reloadEngine.SwapSheetProgram(waitingSheet, reloadParser.Parse(@"when game starts
  set ResumeLog to Nope"));
reloadEngine.Tick(3);
Check(reloadEngine.Variables.GetGlobal("ResumeLog").Kind == ValueKind.None,
    "a `wait` from the old tree is dropped on the swap (fresh state)");

var staleSheet = reloadEngine.AddSheet(new FakeActor("EdgeListener"), reloadParser.Parse(@"when K is pressed
  set StalePress to 1"));
reloadEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "K" });
reloadEngine.SwapSheetProgram(staleSheet, reloadParser.Parse(@"when K is pressed
  set StalePress to 2"));
reloadEngine.Tick(0);
Check(reloadEngine.Variables.GetGlobal("StalePress").Kind == ValueKind.None,
    "queued pushes from before the swap don't fire into the new tree");

var appearSheet = reloadEngine.AddSheet(new FakeActor("Reborn"), reloadParser.Parse(@"when game starts
  set DummyFlag to 1"));
reloadEngine.SessionStarted();
reloadEngine.Tick(0);
reloadEngine.SwapSheetProgram(appearSheet, reloadParser.Parse(@"when me appears
  set NewBorn to 1"));
reloadEngine.Tick(0.1);
Check(reloadEngine.Variables.GetGlobal("NewBorn").Kind == ValueKind.None,
    "the swapped tree does not auto-fire `appears` (that only happens on real adds)");

Check(reloadEngine.FindActorSheet("Watcher") == timerSheet && reloadEngine.FindActorSheet("Game") == null,
    "FindActorSheet dedupes attach lookups and never returns the global sheet");

var pairEngine = FreshEngine(new FakeWorld());
var sharedProgram = reloadParser.Parse(@"when every 1 seconds
  add 1 to Ticks");
var enemyA = new FakeActor("Enemy_A");
var enemyB = new FakeActor("Enemy_B");
var sheetA = pairEngine.AddSheet(enemyA, sharedProgram, "Enemy");
var sheetB = pairEngine.AddSheet(enemyB, sharedProgram, "Enemy");
Check(sheetA.SourceName == "Enemy" && sheetA.ActorName == "Enemy_A" && sheetB.ActorName == "Enemy_B",
    "SourceName (which file) stays separate from ActorName (which object)");
pairEngine.Tick(1);
Check(pairEngine.Variables.GetGlobal("Ticks").AsNumber() == 2, "two actors sharing one .events file both tick");
Check(pairEngine.Variables.GetLocal(enemyA, "Ticks").Kind == ValueKind.None,
    "a shared sheet still keeps `my` variables per-object");

var usingEnemy = pairEngine.SheetsUsingSource("Enemy");
Check(usingEnemy.Count == 2 && usingEnemy.Contains(sheetA) && usingEnemy.Contains(sheetB),
    "SheetsUsingSource fans out to every actor on one file");

var gameSheet = pairEngine.AddSheet(new GlobalHost(), sharedProgram);
Check(gameSheet.SourceName == "Game" && pairEngine.SheetsUsingSource("Game").Count == 1,
    "the global host rides in as a sheet sourced from Game.events");
Check(pairEngine.FindSheetFor(new GlobalHost()) == null && pairEngine.FindSheetFor(gameSheet.Actor) == null,
    "FindSheetFor never returns the Game host (it is not a real actor)");

pairEngine.RemoveSheet(sheetB);
Check(pairEngine.FindSheetFor(enemyB) == null && pairEngine.FindSheetFor(enemyA) == sheetA,
    "RemoveSheet drops exactly that one sheet");
pairEngine.RemoveSheet(sheetB);
Check(pairEngine.SheetsUsingSource("Enemy").Count == 1, "removing an already-removed sheet changes nothing");

    // ---------------------------------------------------------------- Task_FPS Phase 6 Part C
    // The pure move: the cells travel with the item, and a refusal never loses it.
    var cellGrid = new GridInventory(4, 3);
    cellGrid.TryPlace("Crate", 0, 0, 2, 2, 1, out _);
    Check(cellGrid.Move(0, 2) && cellGrid.ItemAt(0) == null && cellGrid.ItemAt(3, 1) != null &&
          cellGrid.ItemAt(3, 1).X == 2 && cellGrid.ItemAt(3, 1).Y == 0,
        "`Move` carries a 2x2 item to a new corner and frees the four cells it left");
    cellGrid.TryPlace("Rock", 0, 2, 1, 1, 1, out _);
    Check(!cellGrid.Move(2, 8) && cellGrid.LastRefusal == GridRefusal.CellTaken &&
          cellGrid.ItemAt(2).Name == "Crate" && cellGrid.ItemAt(8).Name == "Rock",
        "a move onto a taken cell is refused and leaves both items where they were");
    Check(!cellGrid.Move(0, 0) && cellGrid.LastRefusal == GridRefusal.Empty,
        "a move from an empty cell reports `Empty`");
    Check(!cellGrid.Move(2, 3) && cellGrid.LastRefusal == GridRefusal.OutOfBounds &&
          cellGrid.ItemAt(2).Name == "Crate",
        "a move that would run a 2x2 item off the edge is refused and nothing moves");

    var mergeGrid = new GridInventory(2, 1);
    mergeGrid.TryPlace("Potion", 0, 0, 1, 1, 2, out _);
    mergeGrid.TryPlace("Potion", 1, 0, 1, 1, 2, out _);
    Check(mergeGrid.Move(1, 0) && mergeGrid.Items.Count == 1 && mergeGrid.CountOf("Potion") == 2 &&
          mergeGrid.ItemAt(1) == null,
        "a move onto a same-named stack with room merges into the one cell");
    var fullStackGrid = new GridInventory(2, 1);
    fullStackGrid.TryPlace("Potion", 0, 0, 1, 1, 1, out _);
    fullStackGrid.TryPlace("Potion", 1, 0, 1, 1, 1, out _);
    Check(!fullStackGrid.Move(1, 0) && fullStackGrid.Items.Count == 2 &&
          fullStackGrid.LastRefusal == GridRefusal.CellTaken,
        "a move onto a full stack is refused rather than dropping an item");

    // Cells: the corner carries the name, every covered cell the same picture, dimmed.
    var cellView = GridManager.CellsOf(cellGrid);
    Check(cellView.Count == 12 && cellView[2].Text == "Crate" && !cellView[2].Covered &&
          cellView[3].Covered && cellView[3].Icon == "Crate" && cellView[7].Covered &&
          cellView[0].Text == "" && !cellView[0].Covered && cellView[0].Icon == "",
        "`CellsOf` gives one slot per cell: the corner carries the name and the rest are covered");

    // The two click-then-click words.
    var holdSpec = parser.Parse("when me appears\n  hold inventory slot 3\n");
    Check(holdSpec.Events[0].Body[0].Statement is HoldInventoryNode holdNode && holdNode.Slot == 3,
        "`hold inventory slot 3` parses to a HoldInventoryNode");
    ExpectParseError("when me appears\n  hold inventory\n", "hold inventory slot 3",
        "`hold` without a slot names the shape");
    var moveHeldSpec = parser.Parse("when me appears\n  move held item to slot 9\n");
    Check(moveHeldSpec.Events[0].Body[0].Statement is MoveHeldItemNode moveHeldNode &&
          moveHeldNode.Slot == 9,
        "`move held item to slot 9` parses to a MoveHeldItemNode");
    ExpectParseError("when me appears\n  move held item to slot\n", "move held item to slot 9",
        "`move held` without a cell names the shape");

    // Runtime: hold, move, refuse, keep holding, and the bag count never changes.
    var cellEngine = FreshEngine(new FakeWorld());
    var cellPlayer = new FakeActor("Player");
    var cellWarnings = new List<string>();
    int cellPaints = 0;
    cellEngine.OnRuntimeWarning = message => cellWarnings.Add(message);
    cellEngine.OnInventoryChanged = actor =>
    {
        if (ReferenceEquals(actor, cellPlayer))
            cellPaints++;
    };
    cellEngine.AddSheet(cellPlayer, parser.Parse(@"
when game starts
  add Sword to my bag
  add Ring to my bag
when Q is pressed
  hold inventory slot 1
when W is pressed
  move held item to slot 3
when E is pressed
  hold inventory slot 2
when R is pressed
  move held item to slot 3
when T is pressed
  move held item to slot 1
when Y is pressed
  move held item to slot 4"));
    cellEngine.SessionStarted();
    cellEngine.Tick(0);
    GridInventory cellInv = cellEngine.InventoryFor(cellPlayer);
    Check(cellInv != null && cellInv.ItemAt(0).Name == "Sword" && cellInv.ItemAt(1).Name == "Ring" &&
          cellInv.ItemAt(0, 1).Name == "Sword",
        "the shipped Sword (1x2) and Ring (1x1) auto-place side by side");
    cellEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
    cellEngine.Tick(1);
    Check(cellEngine.HeldCell(cellPlayer) == 1, "`hold inventory slot 1` holds that cell");
    cellEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "W" });
    cellEngine.Tick(2);
    Check(cellInv.ItemAt(0) == null && cellInv.ItemAt(2).Name == "Sword" &&
          cellInv.ItemAt(2, 1).Name == "Sword" && cellEngine.HeldCell(cellPlayer) == 0 &&
          cellEngine.BagCount(cellPlayer, "Sword") == 1,
        "`move held item to slot 3` moves the sword's two cells and leaves the bag count alone");
    cellEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "E" });
    cellEngine.Tick(3);
    cellEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "R" });
    cellEngine.Tick(4);
    Check(cellEngine.HeldCell(cellPlayer) == 2 && cellWarnings.Count == 1 &&
          cellWarnings[0].Contains("was refused") && cellInv.ItemAt(1).Name == "Ring",
        "a move onto a taken cell warns once, keeps holding and leaves the item alone");
    cellEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "T" });
    cellEngine.Tick(5);
    Check(cellInv.ItemAt(0).Name == "Ring" && cellInv.ItemAt(1) == null &&
          cellEngine.HeldCell(cellPlayer) == 0,
        "the next click moves the ring into the freed cell");
    cellEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Y" });
    cellEngine.Tick(6);
    Check(cellWarnings.Count == 2 && cellWarnings[1].Contains("needs a held item"),
        "a click with nothing held warns once instead of moving the wrong item");
    // The 2-D block is the painter's: a sheet word that names it is refused, so two sheets can
    // never take turns overwriting one block (Task_FPS Phase 6 Part C decision).
    var ownerEngine = FreshEngine(new FakeWorld());
    var ownerPlayer = new FakeActor("Player");
    var ownerWarnings = new List<string>();
    ownerEngine.OnRuntimeWarning = message => ownerWarnings.Add(message);
    ownerEngine.AddSheet(ownerPlayer, parser.Parse(@"
when game starts
  add Sword to my bag
when Q is pressed
  fill grid InventoryGrid from my bag
when W is pressed
  set slot 1 of grid InventoryGrid to Ring
when E is pressed
  clear grid InventoryGrid"));
    ownerEngine.SessionStarted();
    ownerEngine.Tick(0);
    ownerEngine.PaintInventory(ownerPlayer);
    Check(ownerEngine.Grids.CellsAuthored("InventoryGrid") &&
          ownerEngine.Grids.CountOf("InventoryGrid") == EventRuntime.DefaultInventoryWidth *
              EventRuntime.DefaultInventoryHeight &&
          ownerEngine.Grids.SlotsFor("InventoryGrid")[0].Text == "Sword",
        "the 2-D painter owns `InventoryGrid`: one slot per cell, the sword on the first one");
    ownerEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
    ownerEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "W" });
    ownerEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "E" });
    ownerEngine.Tick(1);
    Check(ownerWarnings.Count == 3 && ownerWarnings[0].Contains("2-D inventory") &&
          ownerEngine.Grids.CountOf("InventoryGrid") == 40 &&
          ownerEngine.Grids.SlotsFor("InventoryGrid")[0].Text == "Sword",
        "`fill grid`, `set slot` and `clear grid` on that block warn once and change nothing");

    // The flat stack list keeps its own block, so both sheets can live in one scene.
    var flatEngine = FreshEngine(new FakeWorld());
    var flatPlayer = new FakeActor("Player");
    flatEngine.AddSheet(flatPlayer, parser.Parse(@"
when game starts
  add Sword to my bag
  add Sword to my bag
  fill grid BagGrid from my bag"));
    flatEngine.SessionStarted();
    flatEngine.Tick(0);
    Check(flatEngine.Grids.SlotsFor("BagGrid").Count == 1 &&
          flatEngine.Grids.SlotsFor("BagGrid")[0].Text == "Sword x2",
        "`fill grid BagGrid from my bag` still writes its own flat block beside the 2-D one");

    // The shipped Part C content parses as written: the key, both crates and two triggers per cell.
    var inventorySheet = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Inventory.events"));
    Check(inventorySheet.Events.Count == 87,
        "`Inventory.events` parses: the open key, both crates, a pair of triggers for each cell, the recipe list and the craft key");
    Check(cellPaints == 4,
        "each bag add and each successful move repaints the grid once, a refusal never does");

    // ---------------------------------------------------------------- Task_FPS Phase 6 Part D
    // Prices are data: a vendor row says what it charges and pays, the line can override it, and
    // the base's `Value` is the fallback.
    VendorData.LoadData(parser.Parse(File.ReadAllText("Source/Game/GameFiles/VendorData.events")));
    ItemData.LoadData(parser.Parse(File.ReadAllText("Source/Game/GameFiles/ItemData.events")));

    var tradeSpec = parser.Parse("when me appears\n  buy Sword\n  buy Sword for 120 credits\n" +
        "  buy Sword for 7\n  sell Sword\n  sell Sword for 55 credits\n");
    Check(tradeSpec.Events[0].Body[0].Statement is BuyNode plainBuy && plainBuy.Thing == "Sword" &&
          !plainBuy.HasPrice,
        "`buy Sword` parses to a BuyNode with no price of its own");
    Check(tradeSpec.Events[0].Body[1].Statement is BuyNode pricedBuy && pricedBuy.HasPrice &&
          pricedBuy.Price == 120,
        "`buy Sword for 120 credits` keeps its price");
    Check(tradeSpec.Events[0].Body[2].Statement is BuyNode barePrice && barePrice.Price == 7,
        "...and `credits` may be left out");
    Check(tradeSpec.Events[0].Body[4].Statement is SellNode pricedSell && pricedSell.HasPrice &&
          pricedSell.Price == 55,
        "`sell Sword for 55 credits` parses to a SellNode with its price");
    ExpectParseError("when me appears\n  buy for 10 credits\n", "buy Sword for 120 credits",
        "`buy` without an item names the shape");
    ExpectParseError("when me appears\n  buy Sword for\n", "takes a price",
        "`for` without a number says what it needs");
    ExpectParseError("when me appears\n  sell Sword for 5 gold\n", "takes a price in credits",
        "a price in something other than credits names the word");

    // Runtime: the pool is `my Credits`, a refusal costs nothing, and a row's price wins unless
    // the line names one.
    var tradeEngine = FreshEngine(new FakeWorld());
    var tradePlayer = new FakeActor("Player");
    var tradeWarnings = new List<string>();
    tradeEngine.OnRuntimeWarning = message => tradeWarnings.Add(message);
    tradeEngine.AddSheet(tradePlayer, parser.Parse(@"
when game starts
  set my Credits to 100
when Q is pressed
  buy Sword
when W is pressed
  buy Sword for 40 credits
when E is pressed
  sell Sword
when R is pressed
  buy Crate
when Y is pressed
  buy Crate for 10
when I is pressed
  buy Crate for 10
when Z is pressed
  buy Crate for 10
when U is pressed
  sell Potion
when T is pressed
  sell Crate"));
    tradeEngine.SessionStarted();
    tradeEngine.Tick(0);
    Check(tradeEngine.MoneyOf(tradePlayer) == 100 && !tradeEngine.BagHas(tradePlayer, "Sword"),
        "a player starts with the credits the sheet wrote and an empty bag");

    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
    tradeEngine.Tick(1);
    Check(tradeWarnings.Count == 1 && tradeWarnings[0].Contains("costs 120") &&
          tradeWarnings[0].Contains("I have 100") &&
          tradeEngine.MoneyOf(tradePlayer) == 100 && !tradeEngine.BagHas(tradePlayer, "Sword"),
        "`buy Sword` with 100 of 120 credits warns once and buys nothing");

    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "W" });
    tradeEngine.Tick(2);
    Check(tradeEngine.MoneyOf(tradePlayer) == 60 && tradeEngine.BagHas(tradePlayer, "Sword") &&
          tradeEngine.InventoryFor(tradePlayer).CountOf("Sword") == 1 &&
          tradeEngine.InventoryFor(tradePlayer).ItemAt(0, 1) != null,
        "`buy Sword for 40 credits` pays exactly its own price and places the 1x2 sword");

    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "E" });
    tradeEngine.Tick(3);
    Check(tradeEngine.MoneyOf(tradePlayer) == 115 && !tradeEngine.BagHas(tradePlayer, "Sword") &&
          tradeEngine.InventoryFor(tradePlayer).CountOf("Sword") == 0,
        "`sell Sword` pays the row's 55 and takes the item and its cells");

    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "R" });
    tradeEngine.Tick(4);
    Check(tradeWarnings.Count == 2 && tradeWarnings[1].Contains("costs 150") &&
          tradeEngine.MoneyOf(tradePlayer) == 115,
        "the crate's data price is used when the line names none, and too little money refuses");

    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Y" });
    tradeEngine.Tick(5);
    Check(tradeEngine.MoneyOf(tradePlayer) == 105 && tradeEngine.BagHas(tradePlayer, "Crate") &&
          tradeEngine.InventoryFor(tradePlayer).ItemAt(1, 0) != null &&
          tradeEngine.InventoryFor(tradePlayer).ItemAt(1, 0).Width == 2,
        "`buy Crate for 10` overrides the data price and the 2x2 crate covers four cells");

    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Z" });
    tradeEngine.Tick(6);
    Check(tradeWarnings.Count == 3 && tradeWarnings[2].Contains("none left") &&
          tradeEngine.MoneyOf(tradePlayer) == 105,
        "`CrateStock 1` sells one and then refuses with `none left`");

    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "U" });
    tradeEngine.Tick(7);
    Check(tradeWarnings.Count == 4 && tradeWarnings[3].Contains("has no price"),
        "`sell Potion` names the missing price instead of paying nothing");

    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "T" });
    tradeEngine.Tick(8);
    Check(tradeEngine.MoneyOf(tradePlayer) == 175 && !tradeEngine.BagHas(tradePlayer, "Crate") &&
          tradeEngine.InventoryFor(tradePlayer).CountOf("Crate") == 0,
        "`sell Crate` pays the row's 70 and frees its four cells");

    // A hot reload of VendorData.events restocks the shelf instead of leaving it sold out.
    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "I" });
    tradeEngine.Tick(9);
    Check(tradeWarnings.Count == 5 && tradeEngine.VendorStock("Crate") == 0 &&
          tradeEngine.MoneyOf(tradePlayer) == 175,
        "the sold-out shelf refuses a second crate before the reload");
    VendorData.LoadData(parser.Parse(File.ReadAllText("Source/Game/GameFiles/VendorData.events")));
    Check(tradeEngine.VendorStock("Crate") == 1,
        "reloading VendorData.events puts the shelf back to the file's `Stock`");
    tradeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "I" });
    tradeEngine.Tick(10);
    Check(tradeEngine.MoneyOf(tradePlayer) == 165 && tradeEngine.BagHas(tradePlayer, "Crate"),
        "...and the next buy succeeds, so a hot reload restocks rather than replaying the refusal");

    // The shipped vendor content parses as written.
    Check(parser.Parse(File.ReadAllText("Source/Game/GameFiles/Vendor.events")).Events.Count == 6,
        "`Vendor.events` parses: the window, the click and one buy/sell pair per row");

    // ---------------------------------------------------------------- Task_FPS Phase 6 Part E
    // Recipes are data: a row names the second ingredient, what the pair makes and how many of
    // each, so `combine` reads the file and the sheet carries no numbers.
    RecipeData.LoadData(parser.Parse(File.ReadAllText("Source/Game/GameFiles/RecipeData.events")));

    var recipeSpec = parser.Parse("when me appears\n  combine Ring with Amulet\n" +
        "  combine Ring with Amulet into Crate\n");
    Check(recipeSpec.Events[0].Body[0].Statement is CombineNode plainCombine &&
          plainCombine.First == "Ring" && plainCombine.Second == "Amulet" && !plainCombine.HasTarget,
        "`combine Ring with Amulet` parses to a CombineNode with no named result");
    Check(recipeSpec.Events[0].Body[1].Statement is CombineNode targetCombine &&
          targetCombine.HasTarget && targetCombine.Target == "Crate",
        "`combine Ring with Amulet into Crate` keeps the result it expects");
    ExpectParseError("when me appears\n  combine Ring\n", "combine <thing> with <thing>",
        "`combine` without `with` names the shape");
    ExpectParseError("when me appears\n  combine Ring with\n", "needs the second item",
        "`with` without an item says what it needs");
    ExpectParseError("when me appears\n  combine Ring with Amulet into\n", "needs the result",
        "`into` without a result says what it needs");

    var craftEngine = FreshEngine(new FakeWorld());
    var craftPlayer = new FakeActor("Player");
    var craftWarnings = new List<string>();
    craftEngine.OnRuntimeWarning = message => craftWarnings.Add(message);
    craftEngine.AddSheet(craftPlayer, parser.Parse(@"
when game starts
  add Ring to my bag
  add Amulet to my bag
  add Ring to my bag
  add Sword to my bag
  add Sword to my bag
when Q is pressed
  combine Ring with Amulet into Sword
when W is pressed
  combine Ring with Amulet into Crate
when E is pressed
  combine Sword with Ring into Amulet
when R is pressed
  combine Ring with Amulet
when R is pressed
  combine Ring with Amulet
when T is pressed
  combine Potion with Sword
when Y is pressed
  combine Ring with Sword"));
    craftEngine.SessionStarted();
    craftEngine.Tick(0);
    Check(craftEngine.BagCount(craftPlayer, "Ring") == 2 &&
          craftEngine.BagCount(craftPlayer, "Sword") == 2 &&
          craftEngine.BagCount(craftPlayer, "Amulet") == 1 && craftWarnings.Count == 0,
        "the craft sheet starts with two rings, two swords and an amulet, and nothing to warn about");

    craftEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
    craftEngine.Tick(1);
    Check(craftWarnings.Count == 1 && craftWarnings[0].Contains("makes Crate") &&
          craftEngine.BagCount(craftPlayer, "Ring") == 2 &&
          craftEngine.BagCount(craftPlayer, "Amulet") == 1,
        "`combine Ring with Amulet into Sword` does not match the recipe and changes nothing");

    craftEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "W" });
    craftEngine.Tick(2);
    var craftGrid = craftEngine.InventoryFor(craftPlayer);
    Check(craftEngine.BagCount(craftPlayer, "Ring") == 1 &&
          craftEngine.BagCount(craftPlayer, "Amulet") == 0 &&
          craftEngine.BagCount(craftPlayer, "Crate") == 1 &&
          craftGrid.CountOf("Ring") == 1 && craftGrid.CountOf("Amulet") == 0 &&
          craftGrid.CountOf("Crate") == 1 && craftGrid.ItemAt(0, 0) != null &&
          craftGrid.ItemAt(0, 0).Width == 2 &&
          ReferenceEquals(craftGrid.ItemAt(0, 0), craftGrid.ItemAt(1, 1)),
        "`combine Ring with Amulet into Crate` eats one of each and places a crate over four cells");

    craftEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "E" });
    craftEngine.Tick(3);
    Check(craftEngine.BagCount(craftPlayer, "Sword") == 0 &&
          craftEngine.BagCount(craftPlayer, "Ring") == 0 &&
          craftEngine.BagCount(craftPlayer, "Amulet") == 1 &&
          craftEngine.InventoryFor(craftPlayer).CountOf("Sword") == 0 &&
          craftEngine.InventoryFor(craftPlayer).CountOf("Amulet") == 1,
        "`SwordCount 2` eats both swords and the ring, and makes one amulet");

    int beforeR = craftWarnings.Count;
    craftEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "R" });
    craftEngine.Tick(4);
    Check(craftWarnings.Count == beforeR + 1 && craftWarnings[beforeR].Contains("needs 1 Ring") &&
          craftEngine.BagCount(craftPlayer, "Crate") == 1,
        "a missing ingredient refuses and changes nothing, and the same refusal is one warning");

    craftEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "T" });
    craftEngine.Tick(5);
    Check(craftWarnings.Count == beforeR + 2 && craftWarnings[beforeR + 1].Contains("isn't a recipe"),
        "`combine Potion with Sword` is not a recipe and says so");

    craftEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Y" });
    craftEngine.Tick(6);
    Check(craftWarnings.Count == beforeR + 3 &&
          craftWarnings[beforeR + 2].Contains("combines with Amulet"),
        "...and a known row names the partner it does want");

    // A 2x2 result needs its four cells: on a 2x3 grid holding a crate, a ring and an amulet the
    // two freed cells are not enough, so nothing is combined and nothing moves.
    var roomEngine = FreshEngine(new FakeWorld());
    var roomPlayer = new FakeActor("Player");
    var roomWarnings = new List<string>();
    roomEngine.OnRuntimeWarning = message => roomWarnings.Add(message);
    roomEngine.AddSheet(roomPlayer, parser.Parse(@"
when game starts
  set InventoryWidth to 2
  set InventoryHeight to 3
  add Crate to my bag
  add Ring to my bag
  add Amulet to my bag
when Q is pressed
  combine Ring with Amulet"));
    roomEngine.SessionStarted();
    roomEngine.Tick(0);
    var roomGrid = roomEngine.InventoryFor(roomPlayer);
    Check(roomGrid.Width == 2 && roomGrid.Height == 3 && roomGrid.CountOf("Crate") == 1 &&
          roomGrid.CountOf("Ring") == 1 && roomGrid.CountOf("Amulet") == 1 && roomWarnings.Count == 0,
        "the 2x3 grid holds the crate, the ring and the amulet with no cell to spare");

    roomEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
    roomEngine.Tick(1);
    Check(roomWarnings.Count == 1 && roomWarnings[0].Contains("no room") &&
          roomEngine.BagCount(roomPlayer, "Ring") == 1 &&
          roomEngine.BagCount(roomPlayer, "Amulet") == 1 &&
          roomGrid.CountOf("Ring") == 1 && roomGrid.CountOf("Amulet") == 1 &&
          roomGrid.CountOf("Crate") == 1,
        "a 2x2 result needs four free cells, so a crowded grid refuses and keeps every item");

    // The shipped crafting content parses as written.
    Check(parser.Parse(File.ReadAllText("Source/Game/GameFiles/RecipeData.events")).Events.Count == 1,
        "`RecipeData.events` parses as one `when game starts` block of recipes");

    // ---------------------------------------------------------------- Task_FPS Phase 6 Part F
    // The hotbar is the one variable `equip` already writes: the item's slot holds the weapon and
    // the key's `set weapon to` line selects it. No `my Weapon1`...`my Weapon4`, no `equip in slot`.
    // The weapon names come from the shipped table (Sword is a row there, not a built-in).
    WeaponData.LoadData(parser.Parse(File.ReadAllText("Source/Game/GameFiles/WeaponData.events")));
    var hotbarEngine = FreshEngine(new FakeWorld());
    var hotbarPlayer = new FakeActor("Player");
    var hotbarWarnings = new List<string>();
    hotbarEngine.OnRuntimeWarning = message => hotbarWarnings.Add(message);
    hotbarEngine.AddSheet(hotbarPlayer, parser.Parse(@"
when game starts
  set InventoryWidth to 8
  set InventoryHeight to 5
  add Sword to my bag
  add Potion to my bag
  set my Health to 100
  set weapon to ""Pistol""
when E is pressed
  equip Sword
when 2 is pressed
  set weapon to my WeaponSlot
when Space is pressed
  unless ammo my Weapon is 0
  add -1 to ammo my Weapon
when Q is pressed
  set weapon to ""Shotgun""
when P is pressed
  set weapon to ""Pistol""
when H is pressed
  my bag has Potion
  remove Potion from my bag
  add 20 to my Health"));
    hotbarEngine.SessionStarted();
    hotbarEngine.Tick(0);
    Check(hotbarEngine.Variables.GetLocal(hotbarPlayer, "Weapon").AsText() == "Pistol" &&
          hotbarWarnings.Count == 0,
        "the hotbar sheet starts on the pistol, which every number key can swap");

    hotbarEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Space" });
    hotbarEngine.Tick(1);
    hotbarEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
    hotbarEngine.Tick(2);
    hotbarEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Space" });
    hotbarEngine.Tick(3);
    hotbarEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "P" });
    hotbarEngine.Tick(4);
    Check(hotbarEngine.Variables.GetLocal(hotbarPlayer, "PistolAmmo").AsNumber() == 24 &&
          hotbarEngine.Variables.GetLocal(hotbarPlayer, "ShotgunAmmo").AsNumber() == 7,
        "ammo stays per weapon per actor: the pistol's 24 and the shotgun's 7 share no pool");

    hotbarEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "E" });
    hotbarEngine.Tick(5);
    Check(hotbarEngine.Variables.GetLocal(hotbarPlayer, "WeaponSlot").AsText() == "Sword" &&
          !hotbarEngine.BagHas(hotbarPlayer, "Sword"),
        "`equip Sword` writes `my WeaponSlot` and takes the sword out of the bag");

    hotbarEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "2" });
    hotbarEngine.Tick(6);
    Check(hotbarEngine.Variables.GetLocal(hotbarPlayer, "Weapon").AsText() == "Sword" &&
          hotbarWarnings.Count == 0,
        "`set weapon to my WeaponSlot` on the 2 key selects the equipped weapon with no new word");

    hotbarEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Space" });
    hotbarEngine.Tick(7);
    Check(!hotbarEngine.Variables.HasLocal(hotbarPlayer, "SwordAmmo") &&
          hotbarEngine.Variables.GetLocal(hotbarPlayer, "PistolAmmo").AsNumber() == 24,
        "the sword holds no rounds, so the ammo gate skips it and the pistol keeps its 24");

    hotbarEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "H" });
    hotbarEngine.Tick(8);
    Check(hotbarEngine.Variables.GetLocal(hotbarPlayer, "Health").AsNumber() == 120 &&
          !hotbarEngine.BagHas(hotbarPlayer, "Potion"),
        "the hand-written potion block spends the potion and heals 20");

    hotbarEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "H" });
    hotbarEngine.Tick(9);
    Check(hotbarEngine.Variables.GetLocal(hotbarPlayer, "Health").AsNumber() == 120,
        "with no potion left the same block changes nothing, so `use <thing>` was not needed");
    // Leave the weapon table as the rest of the suite expects it (built-ins only).
    WeaponData.LoadData(null);
    }
}
