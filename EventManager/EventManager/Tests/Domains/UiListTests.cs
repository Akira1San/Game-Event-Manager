using Game;
using System.Text;
using System.Text.Json;

// List and grid words, row/slot routing, tooltips and the text-only fallback.
partial class Program
{
    static void RunUiListTests()
    {
// ------------------------------------------------------------------
// Task 34 Part A: the list words
// ------------------------------------------------------------------

// The four shapes each parse into their own statement, not into a variable called "list".
var listShapeProg = parser.Parse(@"
when game starts
  clear list QuestList
  add row to list QuestList with ""Find the key""
  set row 1 of list QuestList to my Quest
  fill list BagList from my bag
");
Check(listShapeProg.Events[0].Body[0].Statement is ClearListNode listClearNode &&
      listClearNode.Thing == "QuestList",
    "`clear list QuestList` parses to a ClearListNode");
Check(listShapeProg.Events[0].Body[1].Statement is AddListRowNode listAddNode &&
      listAddNode.Thing == "QuestList" && listAddNode.Value is TextValue listAddText &&
      listAddText.Text == "Find the key",
    "`add row to list QuestList with \"…\"` parses to an AddListRowNode with its value");
Check(listShapeProg.Events[0].Body[2].Statement is SetListRowNode listSetNode &&
      listSetNode.Thing == "QuestList" && listSetNode.Index == 1 &&
      listSetNode.Value is VariableValue listSetValue && listSetValue.Owner == "my" &&
      listSetValue.Name == "Quest",
    "`set row 1 of list QuestList to my Quest` parses to a SetListRowNode with index 1");
Check(listShapeProg.Events[0].Body[3].Statement is FillListNode listFillNode &&
      listFillNode.Thing == "BagList",
    "`fill list BagList from my bag` parses to a FillListNode");

// A row is numbered from 1; 0 is a friendly load-time error rather than a silent no-op.
string rowZeroError = null;
try
{
    parser.Parse("when game starts\n  set row 0 of list QuestList to \"x\"\n");
}
catch (ParseException error)
{
    rowZeroError = error.Message;
}
Check(rowZeroError != null && rowZeroError.Contains("from 1"),
    "`set row 0` explains that rows are numbered from 1");

// `fill list` is the one fill word: it reads the bag, not a hand-written line per item.
string fillShapeError = null;
try
{
    parser.Parse("when game starts\n  fill list BagList from my bag now\n");
}
catch (ParseException error)
{
    fillShapeError = error.Message;
}
Check(fillShapeError != null && fillShapeError.Contains("fill list BagList from my bag"),
    "a bent `fill list` explains its shape");

// The runtime: add/set, padding, case-insensitive names and the bag fill.
var listWorld = new FakeWorld();
var listEngine = FreshEngine(listWorld);
var listActor = new FakeActor("Player");
listWorld.AddActor(listActor);
var listPaints = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
var listWarnings = new List<string>();
listEngine.OnRuntimeWarning = message => listWarnings.Add(message);
listEngine.OnListChanged = (name, rows) => listPaints[name] = System.Linq.Enumerable.ToArray(rows);
listEngine.AddSheet(listActor, parser.Parse(@"
when game starts
  add Sword to my bag
  add Sword to my bag
  add Potion to my bag
  clear list QuestList
  add row to list QuestList with ""Find the key""
  add row to list QuestList with ""Reward: 100 gold""
  add row to list QuestList with ""Third""
  set row 2 of list QuestList to ""Reward: 250 gold""
  set row 5 of list QuestList to ""Last""
  fill list BagList from my bag
"));
listEngine.SessionStarted();
listEngine.Tick(0);
var questRows = listEngine.Lists.RowsFor("QuestList");
Check(questRows.Count == 5 && questRows[0] == "Find the key" &&
      questRows[1] == "Reward: 250 gold" && questRows[2] == "Third" &&
      questRows[3] == "" && questRows[4] == "Last",
    "add/set fills the rows in place and pads the gap with a blank row");
Check(listEngine.Lists.RowsFor("questlist").Count == 5,
    "list names are matched case-insensitively, like actor names");
var bagRows = listEngine.Lists.RowsFor("BagList");
Check(bagRows.Count == 2 && bagRows[0] == "Potion" && bagRows[1] == "Sword x2",
    "`fill list BagList from my bag` makes one row per stack with a count (`Sword x2`)");
Check(listPaints.TryGetValue("QuestList", out string[] paintedQuest) &&
      paintedQuest.Length == 5 && paintedQuest[4] == "Last",
    "every list word repaints the whole list, so the bridge always has the current rows");
Check(listPaints.TryGetValue("BagList", out string[] paintedBag) && paintedBag.Length == 2,
    "a filled list repaints too, so a bag window can update from `when my bag changes`");
Check(listWarnings.Count == 0, "well-formed list words warn nothing");

// `clear list` empties, and `set row` still fills after a clear.
var listClearEngine = FreshEngine(new FakeWorld());
var listClearActor = new FakeActor("Player");
listClearEngine.AddSheet(listClearActor, parser.Parse(@"
when game starts
  add row to list L with ""A""
  add row to list L with ""B""
  clear list L
  add row to list L with ""C""
"));
listClearEngine.SessionStarted();
listClearEngine.Tick(0);
Check(listClearEngine.Lists.CountOf("L") == 1 && listClearEngine.Lists.RowsFor("L")[0] == "C",
    "`clear list` forgets the rows, and the next `add row` starts again at 1");

// A blank value is a row that exists but shows nothing; the indices after it stay put.
var listBlankEngine = FreshEngine(new FakeWorld());
listBlankEngine.AddSheet(new FakeActor("Player"), parser.Parse(@"
when game starts
  add row to list L with ""A""
  add row to list L with """"
  add row to list L with ""C""
"));
listBlankEngine.SessionStarted();
listBlankEngine.Tick(0);
Check(listBlankEngine.Lists.CountOf("L") == 3 &&
      listBlankEngine.Lists.RowsFor("L")[1] == "" &&
      listBlankEngine.Lists.RowsFor("L")[2] == "C",
    "a blank `add row` keeps its index (row 3 is still row 3)");

// An empty bag replaces the list with nothing, so a stale row never survives a refill.
var listRefillEngine = FreshEngine(new FakeWorld());
var listRefillActor = new FakeActor("Player");
listRefillEngine.AddSheet(listRefillActor, parser.Parse(@"
when game starts
  add row to list L with ""Stale""
  fill list L from my bag
"));
listRefillEngine.SessionStarted();
listRefillEngine.Tick(0);
Check(listRefillEngine.Lists.CountOf("L") == 0,
    "`fill list … from my bag` replaces the list, so an empty bag leaves no stale rows");

// A hot reload keeps the last filled rows, and a new scene repaints them.
var listReloadEngine = FreshEngine(new FakeWorld());
var listReloadActor = new FakeActor("Player");
listReloadEngine.AddSheet(listReloadActor, parser.Parse("when game starts\n  add row to list L with \"A\"\n"));
listReloadEngine.SessionStarted();
listReloadEngine.Tick(0);
var listReloadSheet = listReloadEngine.FindSheetFor(listReloadActor);
listReloadEngine.SwapSheetProgram(listReloadSheet, parser.Parse("when game starts\n  add row to list L with \"B\"\n"));
Check(listReloadEngine.Lists.CountOf("L") == 1 && listReloadEngine.Lists.RowsFor("L")[0] == "A",
    "a hot reload keeps the last filled rows (the new `when game starts` never ran)");
string[] listRepaint = null;
listReloadEngine.OnListChanged = (name, rows) =>
{
    if (string.Equals(name, "L", StringComparison.OrdinalIgnoreCase))
        listRepaint = System.Linq.Enumerable.ToArray(rows);
};
listReloadEngine.SceneStarted("");
Check(listRepaint != null && listRepaint.Length == 1 && listRepaint[0] == "A",
    "a scene that authors the rows repaints the list the runtime already has");

Check(WordRegistry.All.Any(e => e.Word == "clear list <thing>") &&
      WordRegistry.All.Any(e => e.Word == "add row to list <thing> with <value>") &&
      WordRegistry.All.Any(e => e.Word == "set row <n> of list <thing> to <value>") &&
      WordRegistry.All.Any(e => e.Word == "fill list <thing> from my bag"),
    "the word book lists all four list words");

// ------------------------------------------------------------------
// Task 34 Part B: the grid words
// ------------------------------------------------------------------

// The four shapes each parse into their own statement, not into a variable called "grid" or "slot".
var gridShapeProg = parser.Parse(@"
when game starts
  clear grid BagGrid
  set slot 1 of grid BagGrid to Sword
  set slot 3 of grid BagGrid empty
  fill grid BagGrid from my bag
");
Check(gridShapeProg.Events[0].Body[0].Statement is ClearGridNode gridClearNode &&
      gridClearNode.Thing == "BagGrid",
    "`clear grid BagGrid` parses to a ClearGridNode");
Check(gridShapeProg.Events[0].Body[1].Statement is SetGridSlotNode gridSetNode &&
      gridSetNode.Thing == "BagGrid" && gridSetNode.Index == 1 && !gridSetNode.IsEmpty &&
      gridSetNode.Value is VariableValue gridSetValue && gridSetValue.Name == "Sword",
    "`set slot 1 of grid BagGrid to Sword` parses to a SetGridSlotNode with index 1");
Check(gridShapeProg.Events[0].Body[2].Statement is SetGridSlotNode gridEmptyNode &&
      gridEmptyNode.Thing == "BagGrid" && gridEmptyNode.Index == 3 && gridEmptyNode.IsEmpty,
    "`set slot 3 of grid BagGrid empty` parses to a SetGridSlotNode marked empty");
Check(gridShapeProg.Events[0].Body[3].Statement is FillGridNode gridFillNode &&
      gridFillNode.Thing == "BagGrid",
    "`fill grid BagGrid from my bag` parses to a FillGridNode");

// A slot is numbered from 1; 0 is a friendly load-time error rather than a silent no-op.
string slotZeroError = null;
try
{
    parser.Parse("when game starts\n  set slot 0 of grid BagGrid to Sword\n");
}
catch (ParseException error)
{
    slotZeroError = error.Message;
}
Check(slotZeroError != null && slotZeroError.Contains("from 1"),
    "`set slot 0` explains that slots are numbered from 1");

// `set slot` joins with `to`, or clears with `empty`; anything else names both shapes.
string slotShapeError = null;
try
{
    parser.Parse("when game starts\n  set slot 1 of grid BagGrid Sword\n");
}
catch (ParseException error)
{
    slotShapeError = error.Message;
}
Check(slotShapeError != null && slotShapeError.Contains("empty"),
    "a `set slot` line that neither says `to` nor `empty` explains both shapes");

string fillGridShapeError = null;
try
{
    parser.Parse("when game starts\n  fill grid BagGrid from my bag now\n");
}
catch (ParseException error)
{
    fillGridShapeError = error.Message;
}
Check(fillGridShapeError != null && fillGridShapeError.Contains("fill grid BagGrid from my bag"),
    "a bent `fill grid` explains its shape");

// The runtime: a bare item name, a variable value, and the bag fill's text/icon split.
var gridWorld = new FakeWorld();
var gridEngine = FreshEngine(gridWorld);
var gridActor = new FakeActor("Player");
gridWorld.AddActor(gridActor);
var gridPaints = new Dictionary<string, GridSlot[]>(StringComparer.OrdinalIgnoreCase);
var gridWarnings = new List<string>();
gridEngine.OnRuntimeWarning = message => gridWarnings.Add(message);
gridEngine.OnGridChanged = (name, slots) => gridPaints[name] = System.Linq.Enumerable.ToArray(slots);
gridEngine.AddSheet(gridActor, parser.Parse(@"
when game starts
  add Sword to my bag
  add Sword to my bag
  add Potion to my bag
  set my Quest to ""Find the key""
  set slot 1 of grid TestGrid to my Quest
  set slot 2 of grid TestGrid to Sword
  fill grid BagGrid from my bag
"));
gridEngine.SessionStarted();
gridEngine.Tick(0);
var testSlots = gridEngine.Grids.SlotsFor("TestGrid");
Check(testSlots.Count == 2 && testSlots[0].Text == "Find the key",
    "`set slot … to my Quest` shows the variable's value");
Check(testSlots[1].Text == "Sword" && testSlots[1].Icon == "Sword",
    "a bare `to Sword` keeps the item name even though no variable called Sword exists");
var bagSlots = gridEngine.Grids.SlotsFor("BagGrid");
Check(bagSlots.Count == 2 && bagSlots[0].Text == "Potion" &&
      bagSlots[1].Text == "Sword x2" && bagSlots[1].Icon == "Sword",
    "`fill grid BagGrid from my bag` is one slot per stack, the icon keeping the bare name");
Check(gridEngine.Grids.SlotsFor("baggrid").Count == 2,
    "grid names are matched case-insensitively, like actor names");
Check(gridPaints.TryGetValue("BagGrid", out GridSlot[] paintedGrid) && paintedGrid.Length == 2 &&
      paintedGrid[1].Text == "Sword x2",
    "every grid word repaints the whole grid, so the bridge always has the current slots");
Check(gridWarnings.Count == 0,
    "well-formed grid words warn nothing — a bare `to Sword` is not an unset variable read");

// Padding and empty slots: writing past the end keeps the numbering, `empty` clears one slot,
// and a defined global still reads its value where an undefined word keeps its name.
var gridPadEngine = FreshEngine(new FakeWorld());
gridPadEngine.AddSheet(new FakeActor("Player"), parser.Parse(@"
when game starts
  set Gold to 42
  set slot 1 of grid G to Gold
  set slot 2 of grid G to ""B""
  set slot 4 of grid G empty
"));
gridPadEngine.SessionStarted();
gridPadEngine.Tick(0);
var paddedSlots = gridPadEngine.Grids.SlotsFor("G");
Check(paddedSlots.Count == 4 && paddedSlots[0].Text == "42" &&
      paddedSlots[1].Text == "B" && paddedSlots[2].Text == "" && paddedSlots[3].Text == "",
    "`set slot` past the end pads empty slots, and a defined global reads its value (42)");
Check(paddedSlots[3].Icon == "",
    "`set slot … empty` clears the icon as well as the text");

// `clear grid` empties, and refilling from an empty bag leaves no stale slots.
var gridClearEngine = FreshEngine(new FakeWorld());
gridClearEngine.AddSheet(new FakeActor("Player"), parser.Parse(@"
when game starts
  set slot 1 of grid C to ""Stale""
  clear grid C
  set slot 1 of grid E to ""Stale""
  fill grid E from my bag
"));
gridClearEngine.SessionStarted();
gridClearEngine.Tick(0);
Check(gridClearEngine.Grids.CountOf("C") == 0,
    "`clear grid` forgets every slot");
Check(gridClearEngine.Grids.CountOf("E") == 0,
    "`fill grid … from my bag` replaces the grid, so an empty bag leaves no stale slots");

// A hot reload keeps the slots, and a new scene repaints them.
var gridReloadEngine = FreshEngine(new FakeWorld());
var gridReloadActor = new FakeActor("Player");
gridReloadEngine.AddSheet(gridReloadActor, parser.Parse("when game starts\n  set slot 1 of grid G to \"A\"\n"));
gridReloadEngine.SessionStarted();
gridReloadEngine.Tick(0);
var gridReloadSheet = gridReloadEngine.FindSheetFor(gridReloadActor);
gridReloadEngine.SwapSheetProgram(gridReloadSheet, parser.Parse("when game starts\n  set slot 1 of grid G to \"B\"\n"));
Check(gridReloadEngine.Grids.CountOf("G") == 1 &&
      gridReloadEngine.Grids.SlotsFor("G")[0].Text == "A",
    "a hot reload keeps the last filled slots (the new `when game starts` never ran)");
GridSlot[] gridRepaint = null;
gridReloadEngine.OnGridChanged = (name, slots) =>
{
    if (string.Equals(name, "G", StringComparison.OrdinalIgnoreCase))
        gridRepaint = System.Linq.Enumerable.ToArray(slots);
};
gridReloadEngine.SceneStarted("");
Check(gridRepaint != null && gridRepaint.Length == 1 && gridRepaint[0].Text == "A",
    "a scene that authors the slots repaints the grid the runtime already has");

Check(WordRegistry.All.Any(e => e.Word == "clear grid <thing>") &&
      WordRegistry.All.Any(e => e.Word == "set slot <n> of grid <thing> to <value>") &&
      WordRegistry.All.Any(e => e.Word == "set slot <n> of grid <thing> empty") &&
      WordRegistry.All.Any(e => e.Word == "fill grid <thing> from my bag"),
    "the word book lists all four grid words");

// ------------------------------------------------------------------
// Task 34 Part C: row/slot click routing
// ------------------------------------------------------------------

// The two trigger shapes classify to their own model and index, not to an actor name.
var cellProg = parser.Parse(@"
when row 2 of list QuestList is clicked
  set Picked to my ClickedRow

when slot 1 of grid BagGrid is clicked
  set Picked to my ClickedSlot
");
var rowClickDesc = TriggerClassifier.Classify(cellProg.Events[0]);
Check(rowClickDesc.Kind == TriggerKind.Clicked && rowClickDesc.Cell == ClickedCell.List &&
      rowClickDesc.CellIndex == 2 && rowClickDesc.RequireName == "QuestList",
    "`when row 2 of list QuestList is clicked` classifies to a list-cell click at index 2");
var slotClickDesc = TriggerClassifier.Classify(cellProg.Events[1]);
Check(slotClickDesc.Kind == TriggerKind.Clicked && slotClickDesc.Cell == ClickedCell.Grid &&
      slotClickDesc.CellIndex == 1 && slotClickDesc.RequireName == "BagGrid",
    "`when slot 1 of grid BagGrid is clicked` classifies to a grid-cell click at index 1");

var multiNameCell = TriggerClassifier.Classify(parser.Parse(
    "when row 1 of list Big Quest List is clicked\n  set Picked to my ClickedRow\n").Events[0]);
Check(multiNameCell.RequireName == "Big Quest List",
    "a list name with spaces survives the row-click shape");

// A mistyped cell shape is an unknown trigger, like every other mistyped trigger: it never
// fires, and it is never read as an actor called "row 1 of list QuestList".
Check(TriggerClassifier.Classify(parser.Parse(
          "when row 1 of grid BagGrid is clicked\n  set Picked to 1\n").Events[0]).Kind == TriggerKind.Unknown &&
      TriggerClassifier.Classify(parser.Parse(
          "when slot 0 of grid BagGrid is clicked\n  set Picked to 1\n").Events[0]).Kind == TriggerKind.Unknown,
    "`row … of grid` and slot 0 are unknown triggers, not silent actor-name matches");

// Runtime: the click lands on the authored row/slot actor, empty cells never fire, and the
// body reads the cell's text.
var cellWorld = new FakeWorld();
var cellEngine = FreshEngine(cellWorld);
var cellPlayer = new FakeActor("Player");
var questRow1 = new FakeActor("QuestListRow1");
var questRow2 = new FakeActor("QuestListRow2");
var bagSlot1 = new FakeActor("BagGridSlot1");
var bagSlot2 = new FakeActor("BagGridSlot2");
var bagIcon = new FakeActor("Icon");
bagIcon.Parent = bagSlot1;
foreach (var actor in new object[] { cellPlayer, questRow1, questRow2, bagSlot1, bagSlot2, bagIcon })
    cellWorld.AddActor(actor);
cellEngine.AddSheet(cellPlayer, parser.Parse(@"
when row 1 of list QuestList is clicked
  set PickedRow to my ClickedRow
  add 1 to RowClicks

when row 2 of list QuestList is clicked
  add 1 to EmptyRowClicks

when slot 1 of grid baggrid is clicked
  set PickedSlot to my ClickedSlot
  add 1 to SlotClicks

when slot 2 of grid BagGrid is clicked
  add 1 to EmptySlotClicks
"));
cellEngine.Lists.Add("QuestList", "Find the key");
cellEngine.Lists.Add("QuestList", "");
cellEngine.Grids.Set("BagGrid", 1, "Sword", "Sword");
cellEngine.Grids.Set("BagGrid", 2, "", "");
cellEngine.RaiseClick(questRow1, TriggerKind.Clicked);
cellEngine.Tick(1);
Check(cellEngine.Variables.GetGlobal("PickedRow").AsText() == "Find the key" &&
      cellEngine.Variables.GetGlobal("RowClicks").AsNumber() == 1,
    "clicking a list's row actor fires that row's block and `my ClickedRow` is its text");
cellEngine.RaiseClick(questRow2, TriggerKind.Clicked);
cellEngine.Tick(2);
Check(cellEngine.Variables.GetGlobal("EmptyRowClicks").AsNumber() == 0,
    "a blank row never fires, even though its actor is still clicked");
cellEngine.RaiseClick(bagSlot1, TriggerKind.Clicked);
cellEngine.Tick(3);
Check(cellEngine.Variables.GetGlobal("PickedSlot").AsText() == "Sword" &&
      cellEngine.Variables.GetGlobal("SlotClicks").AsNumber() == 1,
    "clicking a grid slot fires its block and `my ClickedSlot` is the slot's text");
cellEngine.RaiseClick(bagSlot2, TriggerKind.Clicked);
cellEngine.Tick(4);
Check(cellEngine.Variables.GetGlobal("EmptySlotClicks").AsNumber() == 0,
    "an empty slot never fires");
cellEngine.RaiseClick(bagIcon, TriggerKind.Clicked);
cellEngine.Tick(5);
Check(cellEngine.Variables.GetGlobal("SlotClicks").AsNumber() == 2,
    "a click on the slot's `Icon` counts as a click on the slot");
cellEngine.RaiseClick(new FakeActor("SomethingElse"), TriggerKind.Clicked);
cellEngine.Tick(6);
Check(cellEngine.Variables.GetGlobal("RowClicks").AsNumber() == 1 &&
      cellEngine.Variables.GetGlobal("SlotClicks").AsNumber() == 2,
    "a click on an unrelated actor fires neither row nor slot block");

// The `Row1` / `Slot1` child-of-the-container convention resolves through the scene parent.
var cellChildWorld = new FakeWorld();
var cellChildEngine = FreshEngine(cellChildWorld);
var childPlayer = new FakeActor("Player");
var bagContainer = new FakeActor("BagGrid");
var bagChildSlot = new FakeActor("Slot1");
bagChildSlot.Parent = bagContainer;
foreach (var actor in new object[] { childPlayer, bagContainer, bagChildSlot })
    cellChildWorld.AddActor(actor);
cellChildEngine.AddSheet(childPlayer, parser.Parse(
    "when slot 1 of grid BagGrid is clicked\n  set PickedChild to my ClickedSlot\n"));
cellChildEngine.Grids.Set("BagGrid", 1, "Shield", "Shield");
cellChildEngine.RaiseClick(bagChildSlot, TriggerKind.Clicked);
cellChildEngine.Tick(1);
Check(cellChildEngine.Variables.GetGlobal("PickedChild").AsText() == "Shield",
    "a `Slot1` child of an actor named after the grid answers `when slot 1 of grid … is clicked`");

Check(WordRegistry.All.Any(e => e.Word == "when row <n> of list <thing> is clicked") &&
      WordRegistry.All.Any(e => e.Word == "when slot <n> of grid <thing> is clicked") &&
      WordRegistry.All.Any(e => e.Word == "my ClickedRow") &&
      WordRegistry.All.Any(e => e.Word == "my ClickedSlot"),
    "the word book lists both cell triggers and both clicked-value names");

// ------------------------------------------------------------------
// Task 34 Part C follow-up: a clipped row/slot is not clickable
// ------------------------------------------------------------------

// The bridge falls back to its own screen rectangle when Flax's canvas delivered no mouse
// event; that fallback now intersects the control with every clipping parent. The geometry is
// engine-free, so the rules are checked here.
var plainControl = new UiRect(100, 50, 200, 40);
Check(UiHitTest.IsClickablePoint(plainControl, null, 150, 70),
    "a point inside a control with no clipping parents is clickable");
Check(!UiHitTest.IsClickablePoint(plainControl, null, 50, 70),
    "a point outside the control is not clickable");

// A row scrolled half past the bottom edge of its panel is drawn clipped: the visible half
// answers, the clipped half does not, even though both are inside the row's own rectangle.
var clippedRow = new UiRect(100, 300, 200, 60);
var panelClip = new UiRect(80, 40, 260, 280); // bottom edge at y = 320
Check(UiHitTest.IsClickablePoint(clippedRow, new List<UiRect> { panelClip }, 150, 310),
    "the visible part of a partially clipped row is clickable");
Check(!UiHitTest.IsClickablePoint(clippedRow, new List<UiRect> { panelClip }, 150, 330),
    "the clipped part of that row is not clickable");

// Every clipping parent counts, not just the nearest one.
var outerClip = new UiRect(0, 0, 120, 1000);
Check(!UiHitTest.IsClickablePoint(plainControl,
        new List<UiRect> { new UiRect(0, 0, 1000, 1000), outerClip }, 150, 70),
    "a point outside an outer clipping parent is not clickable");

// Closed/collapsed parents and controls hold nothing.
Check(!UiHitTest.IsClickablePoint(plainControl,
        new List<UiRect> { new UiRect(0, 0, 0, 500) }, 150, 70),
    "a collapsed clipping parent blocks the click");
Check(!UiHitTest.IsClickablePoint(new UiRect(100, 50, 0, 0), null, 100, 50),
    "a zero-size control is never clickable");

// ------------------------------------------------------------------
// Task 34 Part D: tooltips and groups
// ------------------------------------------------------------------

var tooltipLiteral = parser.Parse("when BagGridSlot1 is clicked\n  set tooltip of SwordSlot to \"12 damage\"\n");
Check(tooltipLiteral.Events[0].Body[0].Statement is SetTooltipNode tooltipNode &&
      tooltipNode.Thing == "SwordSlot" && tooltipNode.Value is TextValue tooltipText &&
      tooltipText.Text == "12 damage",
    "`set tooltip of SwordSlot to \"12 damage\"` parses to a SetTooltipNode");

var tooltipVariable = parser.Parse("when BagGridSlot1 is clicked\n  set tooltip of BagGrid to my SelectedItem\n");
Check(tooltipVariable.Events[0].Body[0].Statement is SetTooltipNode tooltipVarNode &&
      tooltipVarNode.Thing == "BagGrid" && tooltipVarNode.Value is VariableValue tooltipVarValue &&
      tooltipVarValue.Name == "SelectedItem",
    "`set tooltip of BagGrid to my SelectedItem` takes the hover text from a variable");

ExpectParseError("when me is clicked\n  set tooltip of SwordSlot\n", "to",
    "`set tooltip of` without `to <value>` is a friendly error");

var tooltipWorld = new FakeWorld();
var tooltipEngine = FreshEngine(tooltipWorld);
var tooltipActor = new FakeActor("BagGrid");
string tooltipShown = null;
tooltipEngine.OnSetTooltip = (context, thing, text) => tooltipShown = thing + "=" + text;
tooltipEngine.AddSheet(tooltipActor, parser.Parse("when game starts\n  set my SelectedItem to \"Sword\"\n  set tooltip of BagGrid to my SelectedItem\n"));
tooltipEngine.SessionStarted();
tooltipEngine.Tick(0);
Check(tooltipShown == "BagGrid=Sword",
    "the runtime resolves the tooltip's value and hands it to the bridge | got " + (tooltipShown ?? "nothing"));

var showGroupProgram = parser.Parse("when game starts\n  show group bag\n");
var showGroupSpec = ActionWords.Parse(((RawActionNode)showGroupProgram.Events[0].Body[0].Statement!).Words, _ => { });
Check(showGroupSpec.Verb == ActionVerb.ShowGroup && showGroupSpec.Thing == "bag" &&
      showGroupSpec.Leftover.Count == 0,
    "`show group bag` parses to ShowGroup with the tag");

var hideGroupProgram = parser.Parse("when game starts\n  hide group bag\n");
var hideGroupSpec = ActionWords.Parse(((RawActionNode)hideGroupProgram.Events[0].Body[0].Statement!).Words, _ => { });
Check(hideGroupSpec.Verb == ActionVerb.HideGroup && hideGroupSpec.Thing == "bag",
    "`hide group bag` parses to HideGroup with the tag");

var bareGroupProgram = parser.Parse("when game starts\n  show group\n");
string bareGroupWarning = null;
var bareGroupSpec = ActionWords.Parse(((RawActionNode)bareGroupProgram.Events[0].Body[0].Statement!).Words,
    message => bareGroupWarning = message);
Check(bareGroupSpec.Verb == ActionVerb.Unknown && bareGroupWarning != null &&
      bareGroupWarning.Contains("show group bag"),
    "a bare `show group` is refused with the shape to write | W=" + bareGroupWarning);

// The bridge's `Actors()` cannot see an inactive actor, so `show group` needs its own query.
var groupWorld = new FakeWorld();
var bagPanel = new FakeActor("BagPanel");
var questPanel = new FakeActor("QuestPanel");
groupWorld.AddActor(bagPanel);
groupWorld.AddActor(questPanel);
groupWorld.SetTag(bagPanel, "bag");
groupWorld.SetTag(questPanel, "quest");
groupWorld.SetHidden(bagPanel, true);
Check(!new List<object>(groupWorld.Actors()).Contains(bagPanel) &&
      new List<object>(groupWorld.ActorsWithTag("bag")).Contains(bagPanel) &&
      !new List<object>(groupWorld.ActorsWithTag("bag")).Contains(questPanel),
    "a hidden panel is still found by its tag, which the ordinary actor list cannot do");
groupWorld.SetHidden(bagPanel, false);
Check(new List<object>(groupWorld.Actors()).Contains(bagPanel) &&
      new List<object>(groupWorld.ActorsWithTag("bag")).Contains(bagPanel),
    "showing the panel again puts it back in the ordinary actor list");

// The slot's art is a child control, and Flax only asks the hovered control for its tooltip, so
// the text has to reach the subtree the cursor can land on.
var tooltipRoot = new FakeControlNode("BagGridSlot1");
var tooltipArt = new FakeControlNode("Icon");
var tooltipLabel = new FakeControlNode("Label");
var tooltipGlyph = new FakeControlNode("Glyph");
tooltipRoot.Children.Add(tooltipArt);
tooltipRoot.Children.Add(tooltipLabel);
tooltipArt.Children.Add(tooltipGlyph);
var tooltipTargets = UiTooltipTargets.Collect(tooltipRoot, node => node.Children);
Check(tooltipTargets.Count == 4 && tooltipTargets[0] == tooltipRoot &&
      tooltipTargets.Contains(tooltipArt) && tooltipTargets.Contains(tooltipLabel) &&
      tooltipTargets.Contains(tooltipGlyph),
    "a tooltip on a slot reaches the child art the cursor actually hits, root first");
Check(UiTooltipTargets.Collect<FakeControlNode>(null, node => node.Children).Count == 0,
    "an actor with no control has no tooltip targets");
var tooltipLeafOnly = UiTooltipTargets.Collect(tooltipLabel, node => node.Children);
Check(tooltipLeafOnly.Count == 1 && tooltipLeafOnly[0] == tooltipLabel,
    "a control with no children is its own only tooltip target");

// ------------------------------------------------------------------
// Task 34 Part F: the text-only fallback and the model's own bounds
// ------------------------------------------------------------------
// No scene actors at all: the words are data, so a sheet still records what a later paint (or a
// hot reload) will show. Warning about missing row/slot actors is the bridge's job, not the model's.
var bareWorld = new FakeWorld();
var bareEngine = FreshEngine(bareWorld);
var bareActor = new FakeActor("BareSheet");
bareEngine.AddSheet(bareActor, parser.Parse("when game starts\n  set slot 1 of grid Bare to Sword\n  add row to list BareList with \"Find the key\"\n"));
bareEngine.SessionStarted();
bareEngine.Tick(0);
var bareSlots = bareEngine.Grids.SlotsFor("Bare");
Check(bareWorld.Actors().Count == 0 && bareSlots.Count == 1 &&
      bareSlots[0].Text == "Sword" && bareSlots[0].Icon == "Sword",
    "a grid slot fills with no scene actor to paint it, the bare name kept for its icon");
Check(bareEngine.Lists.CountOf("BareList") == 1 &&
      bareEngine.Lists.RowsFor("BareList")[0] == "Find the key",
    "a list row fills with no scene actor either");
Check(bareEngine.Grids.SlotsFor("NoSuchGrid").Count == 0 &&
      bareEngine.Grids.CountOf("NoSuchGrid") == 0 &&
      bareEngine.Lists.RowsFor("NoSuchList").Count == 0,
    "reading an unknown list or grid is empty, not a new ghost record");

// A slot whose art is only its text: no icon name is fine, the text still shows.
bareEngine.Grids.Set("Bare", 2, "Torch", "");
Check(bareEngine.Grids.SlotsFor("Bare")[1].Text == "Torch" &&
      bareEngine.Grids.SlotsFor("Bare")[1].Icon == "",
    "a text-only slot keeps its text with no icon name");

// No cap on rows: twenty quests are twenty rows. Scrolling them is the scene's job.
for (int bareRow = 1; bareRow <= 20; bareRow++)
    bareEngine.Lists.Add("Quests", "Quest " + bareRow);
Check(bareEngine.Lists.CountOf("Quests") == 20 &&
      bareEngine.Lists.RowsFor("Quests")[19] == "Quest 20",
    "twenty quests are twenty rows, in order, with no truncation");
    }
}
