using Game;
using System.Text;
using System.Text.Json;

// The minimap, data-driven resources and the resource table audit.
partial class Program
{
    static void RunRtsMinimapTests()
    {
// ------------------------------------------------------------------
// Data-driven resources (Task 25 audit fix)
// ------------------------------------------------------------------

ResourceManager.Reset();
var resourceDataVars = new EventVariables();
var resourceParser = new EventParser();
Check(ResourceManager.IsResource("Minerals") && ResourceManager.IsResource("supply used") &&
      ResourceManager.IsResource("ore") && !ResourceManager.IsResource("Credits"),
      "without a data file the built-in resources and their spellings still parse");
Check(ResourceManager.CanonicalNames.Count == 9 &&
      ResourceManager.SupplyUsedName == "SupplyUsed" &&
      ResourceManager.SupplyCapName == "SupplyMax" &&
      ResourceManager.DefaultCostName == "Minerals",
      "the built-in resource table is the nine names the scenes already use");

// `set Resources to "..."` in Resources.events replaces the list and adds spellings.
var resourceFile = resourceParser.Parse(
    "when game starts\n" +
    "  set Resources to \"Credits, Tiberium, Supply, SupplyCap\"\n" +
    "  set ResourceAliases to \"Credits=creds,gold; Tiberium=tib\"\n" +
    "  set SupplyUsedResource to \"Supply\"\n" +
    "  set SupplyCapResource to \"SupplyCap\"\n" +
    "  set DefaultCostResource to \"Credits\"\n");
ResourceManager.LoadData(resourceFile);
Check(ResourceManager.IsResource("credits") && ResourceManager.IsResource("gold") &&
      ResourceManager.IsResource("tib") && !ResourceManager.IsResource("Minerals"),
      "a data file declares its own resources and spellings");
Check(ResourceManager.CanonicalOrName("creds") == "Credits" &&
      ResourceManager.SupplyUsedName == "Supply" &&
      ResourceManager.SupplyCapName == "SupplyCap" &&
      ResourceManager.DefaultCostName == "Credits",
      "the declared names drive canonical lookup, supply and the default cost resource");

// A building costing the new resources is gated by them, and `<Building>Cost` means Credits.
resourceDataVars.SetGlobal("Credits", ValueBox.OfNumber(100));
resourceDataVars.SetGlobal("Tiberium", ValueBox.OfNumber(0));
resourceDataVars.SetGlobal("Supply", ValueBox.OfNumber(5));
resourceDataVars.SetGlobal("SupplyCap", ValueBox.OfNumber(10));
resourceDataVars.SetGlobal("BarracksCost", ValueBox.OfNumber(150));
var resourceCosts = new EventVariables();
resourceCosts.SetGlobal("Credits", ValueBox.OfNumber(200));
resourceCosts.SetGlobal("BarracksCost", ValueBox.OfNumber(150));
resourceCosts.SetGlobal("SupplyCap", ValueBox.OfNumber(10));
Check(!ResourceManager.CanAfford(resourceDataVars, "Barracks"),
      "`<Building>Cost` is charged against the declared default resource");
Check(ResourceManager.TryCost(resourceCosts, "Barracks", "Credits", out double creditsCost) &&
      creditsCost == 150 &&
      !ResourceManager.TryCost(resourceCosts, "Unknown", "Credits", out _),
      "a cost variable names any declared resource");
resourceCosts.SetGlobal("BarracksTiberiumCost", ValueBox.OfNumber(10));
resourceCosts.SetGlobal("Tiberium", ValueBox.OfNumber(4));
Check(!ResourceManager.CanAfford(resourceCosts, "Barracks"),
      "a declared resource with no stock blocks the purchase");
resourceCosts.SetGlobal("Tiberium", ValueBox.OfNumber(20));
Check(ResourceManager.CanAfford(resourceCosts, "Barracks"),
      "enough of every declared resource makes it affordable");
resourceCosts.SetGlobal("BarracksSupplyCost", ValueBox.OfNumber(5));
resourceCosts.SetGlobal("Supply", ValueBox.OfNumber(8));
Check(!ResourceManager.CanAfford(resourceCosts, "Barracks") &&
      Math.Abs(ResourceManager.SupplyCap(resourceCosts) - 10) < 0.0001,
      "supply costs are checked against the declared supply used and cap");

// `Credits is higher than 5` parses as a resource condition once the file declared it.
var creditCondition = resourceParser.Parse("when game starts\n  if credits is higher than 5\n  set Rich to 1\n");
Check(creditCondition.Events.Count == 1, "a declared resource spelling works in a condition");

// A file that declares nothing (or no file at all) restores the built-in nine.
ResourceManager.LoadData(resourceParser.Parse("when game starts\n  set Score to 1\n"));
Check(ResourceManager.IsResource("Minerals") && !ResourceManager.IsResource("Credits") &&
      ResourceManager.CanonicalNames.Count == 9,
      "a file with no declarations leaves the built-in resource table alone");
ResourceManager.LoadData(null);
Check(ResourceManager.IsResource("Gas") && ResourceManager.SupplyUsedName == "SupplyUsed",
      "loading no file restores the built-in resource table");

// ------------------------------------------------------------------
// Task 24: RTS minimap
// ------------------------------------------------------------------

var minimapVars = new EventVariables();
Check(Minimap.Enabled(minimapVars) &&
      Math.Abs(Minimap.ExtentFrom(minimapVars) - Minimap.DefaultExtent) < 0.0001 &&
      Math.Abs(Minimap.SizeFrom(minimapVars) - Minimap.DefaultSize) < 0.0001 &&
      Minimap.GridFrom(minimapVars) == Minimap.DefaultGrid,
      "the minimap starts on, 2000 world units across, 220 pixels and 32 cells per side");
minimapVars.SetGlobal(Minimap.EnabledVariable, ValueBox.OfNumber(0));
Check(!Minimap.Enabled(minimapVars), "`set Minimap to 0` hides the panel");
minimapVars.SetGlobal(Minimap.GridVariable, ValueBox.OfNumber(999));
Check(Minimap.GridFrom(minimapVars) == Minimap.MaxGrid, "the minimap grid is clamped");

Minimap.WorldToPanel(0, 0, 0, 0, 200, 1000, out double mapCenterX, out double mapCenterY);
Check(Math.Abs(mapCenterX - 100) < 0.0001 && Math.Abs(mapCenterY - 100) < 0.0001,
      "the world centre is the middle of the minimap");
Minimap.WorldToPanel(0, 1000, 0, 0, 200, 1000, out _, out double mapNorthY);
Check(Math.Abs(mapNorthY) < 0.0001, "world +Z runs up the minimap");
Minimap.WorldToPanel(1000, 0, 0, 0, 200, 1000, out double mapEastX, out _);
Check(Math.Abs(mapEastX - 200) < 0.0001, "world +X runs right across the minimap");
Minimap.PanelToWorld(150, 50, 0, 0, 200, 1000, out double mapRoundX, out double mapRoundZ);
Check(Math.Abs(mapRoundX - 500) < 0.0001 && Math.Abs(mapRoundZ - 500) < 0.0001,
      "a minimap point maps back to its world point");
Check(Minimap.InPanel(10, 190, 200) && !Minimap.InPanel(-1, 10, 200),
      "minimap points outside the panel are rejected");

Minimap.DragRect(150, 150, 50, 50, 0, 0, 200, 1000,
    out double dragMinX, out double dragMinZ, out double dragMaxX, out double dragMaxZ);
Check(Math.Abs(dragMinX + 500) < 0.0001 && Math.Abs(dragMaxX - 500) < 0.0001 &&
      Math.Abs(dragMinZ + 500) < 0.0001 && Math.Abs(dragMaxZ - 500) < 0.0001,
      "a minimap drag works from either corner");
Minimap.DragRect(100, 100, 300, 300, 0, 0, 200, 1000,
    out double clippedMinX, out double clippedMinZ, out double clippedMaxX, out double clippedMaxZ);
Check(Math.Abs(clippedMinX) < 0.0001 && Math.Abs(clippedMaxX - 1000) < 0.0001 &&
      Math.Abs(clippedMaxZ) < 0.0001 && Math.Abs(clippedMinZ + 1000) < 0.0001,
      "a drag that leaves the panel is clipped to what the panel shows");
Check(Minimap.InRect(-10, -10, 10, 10, 0, 0) && !Minimap.InRect(-10, -10, 10, 10, 20, 0),
      "a world rectangle knows what it contains");

// Terrain, fog and units become one drawable frame.
var minimapTerrain = new TerrainMap();
minimapTerrain.MarkArea(0, 0, 200, UnitTypes.Ground.Water);
var minimapFog = new FogOfWarManager();
minimapFog.RevealArea(0, 0, 0, 200);
var minimapUnits = new[]
{
    new MinimapUnit(100, 100, 0, true),
    new MinimapUnit(9000, 0, 1, false),
};
var minimapShot = Minimap.Build(minimapVars, minimapTerrain, minimapFog, 0, 0, 0, 400, 300, minimapUnits);
Check(minimapShot.Columns == Minimap.MaxGrid &&
      minimapShot.Cells.Length == minimapShot.Columns * minimapShot.Rows,
      "a minimap frame samples one cell per grid square");
Check(minimapShot.CellAt(minimapShot.Columns / 2, minimapShot.Rows / 2).Water,
      "marked water shows up on the minimap");
Check(minimapShot.CellAt(minimapShot.Columns / 2, minimapShot.Rows / 2).Fog != FogState.Unexplored,
      "the area the fog was revealed for is lit on the minimap");
Check(minimapShot.CellAt(0, 0).Fog == FogState.Unexplored,
      "unexplored ground stays dark on the minimap");
Check(minimapShot.Units.Count == 1 && minimapShot.Units[0].Selected,
      "units outside the panel are dropped and selection is kept");
Check(minimapShot.ViewWidth > 0 && minimapShot.ViewHeight > 0 &&
      Math.Abs(minimapShot.ViewX - (minimapShot.PanelSize - minimapShot.ViewWidth) * 0.5) < 0.0001 &&
      Math.Abs(minimapShot.ViewY - (minimapShot.PanelSize - minimapShot.ViewHeight) * 0.5) < 0.0001,
      "the camera view rectangle sits centred on the panel");
    }
}
