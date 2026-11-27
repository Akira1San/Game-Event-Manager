using Game;
using System.Text;
using System.Text.Json;

// Construction, production queues and orders.
partial class Program
{
    static void RunConstructionTests()
    {
// ------------------------------------------------------------------
// Task 18 Part C: construction & base building
// ------------------------------------------------------------------

// Trigger classification.
var buildingPlacedProg = parser.Parse("when Barracks is placed\n  set Placed to 1\n");
var buildingPlacedDesc = TriggerClassifier.Classify(buildingPlacedProg.Events[0]);
Check(buildingPlacedDesc.Kind == TriggerKind.BuildingPlaced && buildingPlacedDesc.RequireName == "Barracks",
      "`when Barracks is placed` classifies to BuildingPlaced with RequireName \"Barracks\"");

var constructionDesc = TriggerClassifier.Classify(parser.Parse("when construction completes\n  set Done to 1\n").Events[0]);
Check(constructionDesc.Kind == TriggerKind.ConstructionCompleted && constructionDesc.RequireName.Length == 0,
      "`when construction completes` classifies to ConstructionCompleted with no require name");

var myConstructionDesc = TriggerClassifier.Classify(parser.Parse("when my construction completes\n  set Done to 1\n").Events[0]);
Check(myConstructionDesc.Kind == TriggerKind.ConstructionCompleted && myConstructionDesc.RequireName == "my",
      "`when my construction completes` classifies with RequireName \"my\"");

var namedConstructionDesc = TriggerClassifier.Classify(parser.Parse("when Barracks construction completes\n  set Done to 1\n").Events[0]);
Check(namedConstructionDesc.Kind == TriggerKind.ConstructionCompleted && namedConstructionDesc.RequireName == "Barracks",
      "`when Barracks construction completes` classifies with the building name");

var buildingDestroyedDesc = TriggerClassifier.Classify(parser.Parse("when Barracks is destroyed\n  set Gone to 1\n").Events[0]);
Check(buildingDestroyedDesc.Kind == TriggerKind.BuildingDestroyed && buildingDestroyedDesc.RequireName == "Barracks",
      "`when Barracks is destroyed` classifies to BuildingDestroyed with RequireName \"Barracks\"");

// Action parsing.
var placeProg = parser.Parse(@"when game starts
  place Barracks at Mouse
  place Barracks at Mouse on grid
  place Barracks at Mouse on grid by 32
  cancel build");
var freePlaceSpec = ActionWords.Parse(((RawActionNode)placeProg.Events[0].Body[0].Statement).Words, null);
Check(freePlaceSpec.Verb == ActionVerb.PlaceBuilding && freePlaceSpec.Thing == "Barracks" &&
      freePlaceSpec.To == "Mouse" && !freePlaceSpec.OnGrid,
      "`place Barracks at Mouse` is free-form placement");
var gridPlaceSpec = ActionWords.Parse(((RawActionNode)placeProg.Events[0].Body[1].Statement).Words, null);
Check(gridPlaceSpec.Verb == ActionVerb.PlaceBuilding && gridPlaceSpec.OnGrid && !gridPlaceSpec.HasGridSize,
      "`place Barracks at Mouse on grid` opts into grid placement with no explicit size");
var sizedGridPlaceSpec = ActionWords.Parse(((RawActionNode)placeProg.Events[0].Body[2].Statement).Words, null);
Check(sizedGridPlaceSpec.Verb == ActionVerb.PlaceBuilding && sizedGridPlaceSpec.OnGrid &&
      sizedGridPlaceSpec.HasGridSize && sizedGridPlaceSpec.GridSize == 32,
      "`place Barracks at Mouse on grid by 32` keeps the explicit grid size");
var cancelSpec = ActionWords.Parse(((RawActionNode)placeProg.Events[0].Body[3].Statement).Words, null);
Check(cancelSpec.Verb == ActionVerb.CancelBuild, "`cancel build` parses to ActionVerb.CancelBuild");

var buildProgressProg = parser.Parse(@"when game starts
  set build progress to 0
  add 10 to build progress");
Check(buildProgressProg.Events[0].Body[0].Statement is SetBuildProgressNode setBuildProgressNode &&
      setBuildProgressNode.Value is NumberValue setBuildProgressValue && setBuildProgressValue.Value == 0,
      "`set build progress to 0` builds a SetBuildProgressNode");
Check(buildProgressProg.Events[0].Body[1].Statement is AddBuildProgressNode addBuildProgressNode &&
      addBuildProgressNode.Amount is NumberValue addBuildProgressValue && addBuildProgressValue.Value == 10,
      "`add 10 to build progress` builds an AddBuildProgressNode");

var namedBuildProgressProg = parser.Parse(@"when game starts
  set build progress of Barracks to 25
  add 5 to build progress of Barracks");
Check(namedBuildProgressProg.Events[0].Body[0].Statement is SetBuildProgressNode namedSetBuildProgress &&
      namedSetBuildProgress.Thing == "Barracks" && namedSetBuildProgress.Value is NumberValue namedSetValue &&
      namedSetValue.Value == 25,
      "`set build progress of Barracks to 25` keeps the named target");
Check(namedBuildProgressProg.Events[0].Body[1].Statement is AddBuildProgressNode namedAddBuildProgress &&
      namedAddBuildProgress.Thing == "Barracks" && namedAddBuildProgress.Amount is NumberValue namedAddValue &&
      namedAddValue.Value == 5,
      "`add 5 to build progress of Barracks` keeps the named target");
Check(((SetBuildProgressNode)buildProgressProg.Events[0].Body[0].Statement).Thing.Length == 0 &&
      ((AddBuildProgressNode)buildProgressProg.Events[0].Body[1].Statement).Thing.Length == 0,
      "the legacy progress forms still target the acting building");

// Condition parsing.
var underConstructionCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  Barracks is under construction").Events[0].Body[0].Words);
Check(underConstructionCondition.Kind == ConditionKind.UnderConstruction && underConstructionCondition.Thing == "Barracks",
      "`Barracks is under construction` parses to UnderConstruction");

var enoughCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  enough Minerals for Barracks").Events[0].Body[0].Words);
Check(enoughCondition.Kind == ConditionKind.EnoughFor && enoughCondition.Name == "Minerals" &&
      enoughCondition.Thing == "Barracks",
      "`enough Minerals for Barracks` parses to EnoughFor with canonical Minerals");

var buildingExistsCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  Barracks exists").Events[0].Body[0].Words);
Check(buildingExistsCondition.Kind == ConditionKind.ThingExists && buildingExistsCondition.Thing == "Barracks",
      "`Barracks exists` keeps using ThingExists");

var progressCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  build progress is higher than 100").Events[0].Body[0].Words);
Check(progressCondition.Kind == ConditionKind.Higher && progressCondition.Owner == "my" &&
      progressCondition.Name == "BuildProgress" &&
      progressCondition.Right is NumberValue progressRight && progressRight.Value == 100,
      "`build progress is higher than 100` reads the mirrored BuildProgress local");

// Zero-regression spot checks: the new branches must not steal existing lines.
var legacyConstructionProg = parser.Parse(@"when game starts
  set Score to 0
  add 1 to Score
  add 50 to Minerals");
Check(legacyConstructionProg.Events[0].Body[0].Statement is SetNode legacySet && legacySet.Target.Name == "Score",
      "`set Score to 0` still builds a SetNode");
Check(legacyConstructionProg.Events[0].Body[1].Statement is AddNode legacyAdd && legacyAdd.Target.Name == "Score",
      "`add 1 to Score` still targets Score");
Check(legacyConstructionProg.Events[0].Body[2].Statement is AddNode legacyMinerals && legacyMinerals.Target.Name == "Minerals",
      "`add 50 to Minerals` still targets Minerals");
Check(TriggerClassifier.Classify(parser.Parse("when Barracks is selected\n  set X to 1\n").Events[0]).Kind == TriggerKind.Selected,
      "`when Barracks is selected` still classifies to Selected");

// Construction state + mirrored local.
var buildVars = new EventVariables();
var builds = new ConstructionManager();
var barracksActor = new FakeActor("Barracks");
builds.RegisterPlaced(barracksActor, "Barracks", buildVars);
builds.SetProgress(buildVars, barracksActor, 50);
Check(builds.ProgressOf(barracksActor) == 50 && builds.IsUnderConstruction(barracksActor),
      "RegisterPlaced + SetProgress tracks 50% construction");
Check(buildVars.GetLocal(barracksActor, "BuildProgress").AsNumber() == 50,
      "construction progress mirrors into the my BuildProgress local");
builds.AddProgress(buildVars, barracksActor, -100);
Check(builds.ProgressOf(barracksActor) == 0, "AddProgress clamps construction progress at 0");

// Completion fires once, then stays quiet.
var completionWorld = new FakeWorld();
completionWorld.AddActor(barracksActor);
var completionEngine = FreshEngine(completionWorld);
completionEngine.AddSheet(new GlobalHost(), parser.Parse(
    "when construction completes\n  set Completed to Completed + 1\n"));
completionEngine.Construction.RegisterPlaced(barracksActor, "Barracks", completionEngine.Variables);
completionEngine.Construction.SetProgress(completionEngine.Variables, barracksActor, 100);
completionEngine.Tick(1);
Check(completionEngine.Variables.GetGlobal("Completed").AsNumber() == 1,
      "`when construction completes` fires when progress reaches 100");
completionEngine.Tick(2);
Check(completionEngine.Variables.GetGlobal("Completed").AsNumber() == 1,
      "completion does not refire while progress stays at 100");

// `when my construction completes` filters the broadcast to the sheet's own building.
var ownCompletionWorld = new FakeWorld();
var ownCompletionA = new FakeActor("Barracks");
var ownCompletionB = new FakeActor("Factory");
ownCompletionWorld.AddActor(ownCompletionA);
ownCompletionWorld.AddActor(ownCompletionB);
var ownCompletionEngine = FreshEngine(ownCompletionWorld);
ownCompletionEngine.AddSheet(ownCompletionA, parser.Parse("when my construction completes\n  set my Done to my Done + 1"));
ownCompletionEngine.AddSheet(ownCompletionB, parser.Parse("when my construction completes\n  set my Done to my Done + 1"));
ownCompletionEngine.Construction.RegisterPlaced(ownCompletionA, "Barracks", ownCompletionEngine.Variables);
ownCompletionEngine.Construction.RegisterPlaced(ownCompletionB, "Factory", ownCompletionEngine.Variables);
ownCompletionEngine.Construction.SetProgress(ownCompletionEngine.Variables, ownCompletionA, 100);
ownCompletionEngine.Construction.SetProgress(ownCompletionEngine.Variables, ownCompletionB, 100);
ownCompletionEngine.Tick(1);
Check(ownCompletionEngine.Variables.GetLocal(ownCompletionA, "Done").AsNumber() == 1 &&
      ownCompletionEngine.Variables.GetLocal(ownCompletionB, "Done").AsNumber() == 1,
      "`when my construction completes` fires once on each building's own sheet");

// `when <building> construction completes` filters by template name.
var namedCompletionWorld = new FakeWorld();
var namedCompletionBarracks = new FakeActor("Barracks");
var namedCompletionFactory = new FakeActor("Factory");
namedCompletionWorld.AddActor(namedCompletionBarracks);
namedCompletionWorld.AddActor(namedCompletionFactory);
var namedCompletionEngine = FreshEngine(namedCompletionWorld);
namedCompletionEngine.AddSheet(new GlobalHost(), parser.Parse(
    "when Barracks construction completes\n  set BarracksDone to BarracksDone + 1\n"));
namedCompletionEngine.Construction.RegisterPlaced(namedCompletionBarracks, "Barracks", namedCompletionEngine.Variables);
namedCompletionEngine.Construction.RegisterPlaced(namedCompletionFactory, "Factory", namedCompletionEngine.Variables);
namedCompletionEngine.Construction.SetProgress(namedCompletionEngine.Variables, namedCompletionBarracks, 100);
namedCompletionEngine.Construction.SetProgress(namedCompletionEngine.Variables, namedCompletionFactory, 100);
namedCompletionEngine.Tick(1);
Check(namedCompletionEngine.Variables.GetGlobal("BarracksDone").AsNumber() == 1,
      "`when Barracks construction completes` ignores a different building's completion");

// Cancel removes state + mirrored local; destruction removes state.
var cancelVars = new EventVariables();
var cancelManager = new ConstructionManager();
var cancelActor = new FakeActor("Barracks");
cancelManager.RegisterPlaced(cancelActor, "Barracks", cancelVars);
cancelManager.SetProgress(cancelVars, cancelActor, 30);
Check(cancelManager.Cancel(cancelVars, cancelActor), "Cancel reports that the building was under construction");
Check(!cancelManager.IsUnderConstruction(cancelActor) && !cancelVars.HasLocal(cancelActor, "BuildProgress"),
      "Cancel clears construction state and the mirrored BuildProgress local");

var destroyedManager = new ConstructionManager();
var destroyedActor = new FakeActor("Barracks");
destroyedManager.RegisterPlaced(destroyedActor, "Barracks", buildVars);
destroyedManager.Destroyed(buildVars, destroyedActor);
Check(!destroyedManager.IsUnderConstruction(destroyedActor) &&
      !buildVars.HasLocal(destroyedActor, "BuildProgress"),
      "Destroyed clears construction state and the mirrored local");

// Engine-level placed signals and the `me` form.
var placedEngine = FreshEngine(new FakeWorld());
placedEngine.AddSheet(new GlobalHost(), parser.Parse(
    "when Barracks is placed\n  set Placed to Placed + 1\n"));
placedEngine.Tick(0);
var placedActor = new FakeActor("Barracks");
placedEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.BuildingPlaced, Name = "Barracks", Other = placedActor });
placedEngine.Tick(1);
Check(placedEngine.Variables.GetGlobal("Placed").AsNumber() == 1,
      "`when Barracks is placed` fires on a BuildingPlaced broadcast");

var mePlacedEngine = FreshEngine(new FakeWorld());
var mePlacedA = new FakeActor("Barracks");
var mePlacedB = new FakeActor("Barracks");
mePlacedEngine.AddSheet(mePlacedA, parser.Parse("when me is placed\n  set my Placed to 1\n"));
mePlacedEngine.AddSheet(mePlacedB, parser.Parse("when me is placed\n  set my Placed to 1\n"));
mePlacedEngine.Tick(0);
mePlacedEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.BuildingPlaced, Name = "Barracks", Other = mePlacedA });
mePlacedEngine.Tick(1);
Check(mePlacedEngine.Variables.GetLocal(mePlacedA, "Placed").AsNumber() == 1 &&
      mePlacedEngine.Variables.GetLocal(mePlacedB, "Placed").IsNone(),
      "`when me is placed` fires only for the placed actor's own sheet");

// `enough Minerals for <building>` is data-driven.
var enoughEngine = FreshEngine(new FakeWorld());
enoughEngine.AddSheet(new GlobalHost(), parser.Parse(@"when every 1 seconds
  enough Minerals for Barracks
  set Enough to Enough + 1"));
enoughEngine.Tick(1);
Check(enoughEngine.Variables.GetGlobal("Enough").AsNumber() == 1,
      "`enough Minerals for Barracks` passes when the building declares no cost");
enoughEngine.Variables.SetGlobal("BarracksCost", ValueBox.OfNumber(150));
enoughEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(100));
enoughEngine.Tick(2);
Check(enoughEngine.Variables.GetGlobal("Enough").AsNumber() == 1,
      "`enough Minerals for Barracks` blocks while Minerals are short");
enoughEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(150));
enoughEngine.Tick(3);
Check(enoughEngine.Variables.GetGlobal("Enough").AsNumber() == 2,
      "`enough Minerals for Barracks` passes once the cost is covered");

// `<building> is under construction` flips after RegisterPlaced.
var underWorld = new FakeWorld();
var underActor = new FakeActor("Barracks");
underWorld.AddActor(underActor);
var underEngine = FreshEngine(underWorld);
underEngine.AddSheet(underActor, parser.Parse("when me appears\n  set my Ready to 1\n"));
underEngine.AddSheet(new GlobalHost(), parser.Parse(@"when every 1 seconds
  Barracks is under construction
  set Under to Under + 1"));
underEngine.Tick(1);
Check(underEngine.Variables.GetGlobal("Under").IsNone(),
      "`Barracks is under construction` blocks before placement");
underEngine.Construction.RegisterPlaced(underActor, "Barracks", underEngine.Variables);
underEngine.Tick(2);
Check(underEngine.Variables.GetGlobal("Under").AsNumber() == 1,
      "`Barracks is under construction` passes after placement");

// `build progress is higher than <n>` and the set/add dispatch.
var progressEngine = FreshEngine(new FakeWorld());
var progressActor = new FakeActor("Barracks");
progressEngine.AddSheet(progressActor, parser.Parse(@"when every 1 seconds
  build progress is higher than 40
  set my High to High + 1"));
progressEngine.Construction.RegisterPlaced(progressActor, "Barracks", progressEngine.Variables);
progressEngine.Construction.SetProgress(progressEngine.Variables, progressActor, 50);
progressEngine.Tick(1);
Check(progressEngine.Variables.GetLocal(progressActor, "High").AsNumber() == 1,
      "`build progress is higher than 40` passes at 50");
progressEngine.Construction.SetProgress(progressEngine.Variables, progressActor, 20);
progressEngine.Tick(2);
Check(progressEngine.Variables.GetLocal(progressActor, "High").AsNumber() == 1,
      "`build progress is higher than 40` blocks at 20");

var dispatchEngine = FreshEngine(new FakeWorld());
var dispatchActor = new FakeActor("Barracks");
dispatchEngine.AddSheet(dispatchActor, parser.Parse(@"when me appears
  set build progress to 50
  add 10 to build progress"));
dispatchEngine.Construction.RegisterPlaced(dispatchActor, "Barracks", dispatchEngine.Variables);
dispatchEngine.Tick(0);
Check(dispatchEngine.Construction.ProgressOf(dispatchActor) == 60,
      "`set build progress` and `add to build progress` dispatch to the ConstructionManager");

// The named forms let a global sheet drive a specific building.
var namedDispatchWorld = new FakeWorld();
var namedDispatchActor = new FakeActor("Barracks");
namedDispatchWorld.AddActor(namedDispatchActor);
var namedDispatchEngine = FreshEngine(namedDispatchWorld);
namedDispatchEngine.AddSheet(namedDispatchActor, parser.Parse("when me appears\n  set my Ready to 1"));
namedDispatchEngine.AddSheet(new GlobalHost(), parser.Parse(@"when every 1 seconds
  set build progress of Barracks to 25
  add 5 to build progress of Barracks"));
namedDispatchEngine.Construction.RegisterPlaced(namedDispatchActor, "Barracks", namedDispatchEngine.Variables);
namedDispatchEngine.Tick(1);
Check(namedDispatchEngine.Construction.ProgressOf(namedDispatchActor) == 30 &&
      namedDispatchEngine.Variables.GetLocal(namedDispatchActor, "BuildProgress").AsNumber() == 30,
      "`set/add build progress of Barracks` from a global sheet targets that building");

// Without an acting building and no named target, warn once instead of silently doing nothing.
var missingProgressEngine = FreshEngine(new FakeWorld());
int progressWarnings = 0;
missingProgressEngine.OnRuntimeWarning = message =>
{
    if (message.Contains("acting building", StringComparison.OrdinalIgnoreCase))
        progressWarnings++;
};
missingProgressEngine.AddSheet(new GlobalHost(), parser.Parse(@"when every 1 seconds
  set build progress to 10
  add 5 to build progress"));
missingProgressEngine.Tick(1);
missingProgressEngine.Tick(2);
Check(progressWarnings == 1,
      "a build-progress line with no acting building warns once");

// Grid helpers.
Check(ConstructionManager.SnapToGrid(0, 64) == 32 && ConstructionManager.SnapToGrid(63, 64) == 32 &&
      ConstructionManager.SnapToGrid(65, 64) == 96,
      "SnapToGrid returns cell centres");
Check(ConstructionManager.CellOf(63, 0, 64) == (0, 0) && ConstructionManager.CellOf(64, 129, 64) == (1, 2),
      "CellOf floors world positions into cells");

var gridVars = new EventVariables();
var grid = new ConstructionManager();
var gridA = new FakeActor("Barracks");
Check(grid.TryReserveCells(gridA, "Barracks", gridVars, 0, 0, 64),
      "a grid placement reserves an empty cell");
var gridB = new FakeActor("Barracks");
Check(!grid.TryReserveCells(gridB, "Barracks", gridVars, 1, 1, 64),
      "a second building cannot claim the same cell");

var footVars = new EventVariables();
footVars.SetGlobal("BarracksGridWidth", ValueBox.OfNumber(2));
footVars.SetGlobal("BarracksGridDepth", ValueBox.OfNumber(2));
var footGrid = new ConstructionManager();
var footA = new FakeActor("Barracks");
Check(footGrid.TryReserveCells(footA, "Barracks", footVars, 0, 0, 64),
      "a 2x2 building reserves its whole footprint");
var footInside = new FakeActor("Turret");
Check(!footGrid.TryReserveCells(footInside, "Turret", footVars, 0, 0, 64) &&
      !footGrid.TryReserveCells(footInside, "Turret", footVars, 64, 64, 64),
      "the footprint blocks its anchor and diagonal cells");
var footOutside = new FakeActor("Turret");
Check(footGrid.TryReserveCells(footOutside, "Turret", footVars, 128, 64, 64),
      "a cell just outside the footprint is still free");
footGrid.ReleaseCells(footA);
var footReuse = new FakeActor("Turret");
Check(footGrid.TryReserveCells(footReuse, "Turret", footVars, 0, 0, 64),
      "ReleaseCells frees the footprint for a later placement");

var cancelGrid = new ConstructionManager();
var cancelGridActor = new FakeActor("Barracks");
cancelGrid.RegisterPlaced(cancelGridActor, "Barracks", gridVars);
Check(cancelGrid.TryReserveCells(cancelGridActor, "Barracks", gridVars, 0, 0, 64),
      "cancel test reserves a cell");
cancelGrid.Cancel(gridVars, cancelGridActor);
var cancelGridReuse = new FakeActor("Turret");
Check(cancelGrid.TryReserveCells(cancelGridReuse, "Turret", gridVars, 0, 0, 64),
      "Cancel frees the grid cell");

var gridSizeVars = new EventVariables();
Check(ConstructionManager.ResolveGridSize(gridSizeVars, false, 0) == ConstructionManager.DefaultGridSize,
      "an unset BuildGridSize falls back to 64 for on-grid placement");
gridSizeVars.SetGlobal("BuildGridSize", ValueBox.OfNumber(32));
Check(ConstructionManager.ResolveGridSize(gridSizeVars, false, 0) == 32,
      "BuildGridSize sets the default cell size");
Check(ConstructionManager.ResolveGridSize(gridSizeVars, true, 16) == 16,
      "an explicit `on grid by <n>` overrides BuildGridSize");

string placeHint = null;
var badPlaceSpec = ActionWords.Parse(
    parser.Parse("when game starts\n  place Barracks\n").Events[0].Body[0].Words,
    message => placeHint = message);
Check(badPlaceSpec.Verb == ActionVerb.Unknown && placeHint != null &&
      placeHint.Contains("place", StringComparison.OrdinalIgnoreCase),
      "`place` without `at <target>` stays a friendly unknown action");

// ------------------------------------------------------------------
// Task 18 Part D: production queues & unit training
// ------------------------------------------------------------------

// Trigger classification.
var trainFinishedDesc = TriggerClassifier.Classify(parser.Parse(
    "when Barracks finishes training Marine\n  set Done to 1\n").Events[0]);
Check(trainFinishedDesc.Kind == TriggerKind.TrainingFinished &&
      trainFinishedDesc.RequireName == "Barracks" && trainFinishedDesc.RequireUnit == "Marine",
      "`when Barracks finishes training Marine` carries the building and unit names");

var trainFinishedOwnDesc = TriggerClassifier.Classify(parser.Parse(
    "when me finishes training Marine\n  set Done to 1\n").Events[0]);
Check(trainFinishedOwnDesc.Kind == TriggerKind.TrainingFinished &&
      trainFinishedOwnDesc.RequireName == "me" && trainFinishedOwnDesc.RequireUnit == "Marine",
      "`when me finishes training Marine` keeps the `me` building form");

var trainStartedDesc = TriggerClassifier.Classify(parser.Parse(
    "when Barracks starts producing Marine\n  set Started to 1\n").Events[0]);
Check(trainStartedDesc.Kind == TriggerKind.TrainingStarted &&
      trainStartedDesc.RequireName == "Barracks" && trainStartedDesc.RequireUnit == "Marine",
      "`when Barracks starts producing Marine` classifies to TrainingStarted");

var readyEmptyDesc = TriggerClassifier.Classify(parser.Parse(
    "when production queue is empty\n  set Empty to 1\n").Events[0]);
Check(readyEmptyDesc.Kind == TriggerKind.ProductionQueueEmpty && readyEmptyDesc.RequireName.Length == 0,
      "`when production queue is empty` listens to every building");

var namedEmptyDesc = TriggerClassifier.Classify(parser.Parse(
    "when Barracks production queue is empty\n  set Empty to 1\n").Events[0]);
Check(namedEmptyDesc.Kind == TriggerKind.ProductionQueueEmpty && namedEmptyDesc.RequireName == "Barracks",
      "`when Barracks production queue is empty` filters by building");

// Action parsing.
var trainProg = parser.Parse(@"when game starts
  train Marine at Barracks
  train Zergling at me
  train Marine
  cancel training Marine
  cancel training Zergling at Barracks");
var trainAtSpec = ActionWords.Parse(((RawActionNode)trainProg.Events[0].Body[0].Statement).Words, null);
Check(trainAtSpec.Verb == ActionVerb.Train && trainAtSpec.Thing == "Marine" && trainAtSpec.To == "Barracks",
      "`train Marine at Barracks` parses to Train with unit and building");
var trainOwnSpec = ActionWords.Parse(((RawActionNode)trainProg.Events[0].Body[1].Statement).Words, null);
Check(trainOwnSpec.Verb == ActionVerb.Train && trainOwnSpec.Thing == "Zergling" && trainOwnSpec.To == "me",
      "`train Zergling at me` keeps the acting-building target");
var trainBareSpec = ActionWords.Parse(((RawActionNode)trainProg.Events[0].Body[2].Statement).Words, null);
Check(trainBareSpec.Verb == ActionVerb.Train && trainBareSpec.Thing == "Marine" && trainBareSpec.To.Length == 0,
      "`train Marine` queues on the acting building");
var cancelTrainSpec = ActionWords.Parse(((RawActionNode)trainProg.Events[0].Body[3].Statement).Words, null);
Check(cancelTrainSpec.Verb == ActionVerb.CancelTraining && cancelTrainSpec.Thing == "Marine" &&
      cancelTrainSpec.To.Length == 0,
      "`cancel training Marine` parses to CancelTraining");
var cancelTrainNamedSpec = ActionWords.Parse(((RawActionNode)trainProg.Events[0].Body[4].Statement).Words, null);
Check(cancelTrainNamedSpec.Verb == ActionVerb.CancelTraining && cancelTrainNamedSpec.Thing == "Zergling" &&
      cancelTrainNamedSpec.To == "Barracks",
      "`cancel training Zergling at Barracks` keeps the named building");

// `set build time` is its own statement, so it never becomes a variable called "build time".
var buildTimeProg = parser.Parse(@"when game starts
  set build time to 10 seconds
  set build time of Barracks to 2.5 seconds
  set build time to my TrainSpeed");
Check(buildTimeProg.Events[0].Body[0].Statement is SetBuildTimeNode buildTimeBare &&
      buildTimeBare.Thing.Length == 0 && buildTimeBare.Value is NumberValue buildTimeBareValue &&
      buildTimeBareValue.Value == 10,
      "`set build time to 10 seconds` builds a SetBuildTimeNode");
Check(buildTimeProg.Events[0].Body[1].Statement is SetBuildTimeNode buildTimeNamed &&
      buildTimeNamed.Thing == "Barracks" && buildTimeNamed.Value is NumberValue buildTimeNamedValue &&
      buildTimeNamedValue.Value == 2.5,
      "`set build time of Barracks to 2.5 seconds` keeps the named target");
Check(buildTimeProg.Events[0].Body[2].Statement is SetBuildTimeNode buildTimeVariable &&
      buildTimeVariable.Value is VariableValue buildTimeVariableValue &&
      buildTimeVariableValue.Owner == "my" && buildTimeVariableValue.Name == "TrainSpeed",
      "`set build time to my TrainSpeed` reads a per-building variable");

// Condition parsing.
var idleCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  Barracks is idle").Events[0].Body[0].Words);
Check(idleCondition.Kind == ConditionKind.ProductionIdle && idleCondition.Thing == "Barracks",
      "`Barracks is idle` parses to ProductionIdle");
// A QUOTED "idle" is a value, not the production question: `my mode is "idle"` is a plain
// variable comparison. It used to take the ProductionIdle branch above, whose answer is
// `Production.IsIdle("my mode")` — false on every actor that never trained a unit, which silently
// switched off the RPG guards' whole roam block.
var quotedIdleCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  my mode is \"idle\"").Events[0].Body[0].Words);
Check(quotedIdleCondition.Kind == ConditionKind.Equal && quotedIdleCondition.Owner == "my" &&
      quotedIdleCondition.Name == "mode" && quotedIdleCondition.Right is TextValue quotedIdleValue &&
      quotedIdleValue.Text == "idle",
      "`my mode is \"idle\"` compares the variable to the string, it is not the `is idle` production question");
var queueCountCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  queue count is 2").Events[0].Body[0].Words);
Check(queueCountCondition.Kind == ConditionKind.QueueCount &&
      queueCountCondition.Right is NumberValue queueCountRight && queueCountRight.Value == 2,
      "`queue count is 2` parses to QueueCount");
var hasQueueCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me has build queue").Events[0].Body[0].Words);
Check(hasQueueCondition.Kind == ConditionKind.HasBuildQueue,
      "`me has build queue` parses to HasBuildQueue");

// Production state: queueing, data-driven duration, cancel and start/finish edges.
var productionVars = new EventVariables();
var productionManager = new ProductionManager();
var productionActor = new FakeActor("Barracks");
Check(productionManager.IsIdle(productionActor) && !productionManager.HasQueue(productionActor),
      "a building with no production is idle and has no queue yet");
productionVars.SetGlobal("MarineBuildTime", ValueBox.OfNumber(3));
productionVars.SetGlobal("ZerglingBuildTime", ValueBox.OfNumber(4));
productionManager.Enqueue(productionVars, null, productionActor, "Barracks", "Marine");
Check(!productionManager.IsIdle(productionActor) && productionManager.HasQueue(productionActor) &&
      productionManager.QueueCount(productionActor) == 1,
      "Enqueue starts a production queue and counts the pending unit");
Check(Math.Abs(productionManager.RemainingOf(productionActor) - 3) < 0.0001,
      "MarineBuildTime sets the order's duration");
productionManager.Enqueue(productionVars, null, productionActor, "Barracks", "Zergling");
Check(productionManager.QueueCount(productionActor) == 2 && productionManager.CurrentUnit(productionActor) == "Marine",
      "a second unit waits behind the active order");
productionManager.Tick(null, 0);
productionManager.Tick(null, 3);
Check(productionManager.CurrentUnit(productionActor) == "Zergling" &&
      productionManager.QueueCount(productionActor) == 1,
      "the first unit finishes and the queued unit starts");
Check(Math.Abs(productionManager.RemainingOf(productionActor) - 4) < 0.0001,
      "the next order reads its own ZerglingBuildTime");
productionManager.Tick(null, 7);
Check(productionManager.IsIdle(productionActor) && productionManager.QueueCount(productionActor) == 0,
      "the queue drains after the last unit finishes");

// `set build time` overrides the data default and the current order.
var timedVars = new EventVariables();
timedVars.SetGlobal("MarineBuildTime", ValueBox.OfNumber(20));
var timedManager = new ProductionManager();
var timedActor = new FakeActor("Barracks");
timedManager.SetBuildTime(timedVars, timedActor, "Barracks", 2);
timedManager.Enqueue(timedVars, null, timedActor, "Barracks", "Marine");
Check(Math.Abs(timedManager.RemainingOf(timedActor) - 2) < 0.0001,
      "`set build time` overrides the data-driven unit build time");
timedManager.SetBuildTime(timedVars, timedActor, "Barracks", 1);
Check(Math.Abs(timedManager.RemainingOf(timedActor) - 1) < 0.0001,
      "`set build time` changes the current order too");

// Cancel removes the matching unit; cancelling the active one promotes the next.
var cancelProductionManager = new ProductionManager();
var cancelProductionActor = new FakeActor("Barracks");
cancelProductionManager.Enqueue(productionVars, null, cancelProductionActor, "Barracks", "Marine");
cancelProductionManager.Enqueue(productionVars, null, cancelProductionActor, "Barracks", "Zergling");
Check(cancelProductionManager.Cancel(null, cancelProductionActor, "Zergling") &&
      cancelProductionManager.QueueCount(cancelProductionActor) == 1,
      "`cancel training` removes the matching queued unit");
Check(cancelProductionManager.Cancel(null, cancelProductionActor, "Marine") &&
      cancelProductionManager.IsIdle(cancelProductionActor),
      "cancelling the active unit leaves the building idle");
Check(!cancelProductionManager.Cancel(null, cancelProductionActor, "Marine"),
      "cancelling a unit that is not queued reports no change");

// Engine-level edges: start, finish and empty fire once at the right times.
var productionWorld = new FakeWorld();
var productionBuilding = new FakeActor("Barracks");
productionWorld.AddActor(productionBuilding);
var productionEngine = FreshEngine(productionWorld);
productionEngine.AddSheet(new GlobalHost(), parser.Parse(@"when Barracks starts producing Marine
  set Started to Started + 1
when Barracks finishes training Marine
  set Finished to Finished + 1
when Barracks production queue is empty
  set Emptied to Emptied + 1"));
productionEngine.Variables.SetGlobal("MarineBuildTime", ValueBox.OfNumber(3));
productionEngine.Production.Enqueue(productionEngine.Variables, productionEngine,
    productionBuilding, "Barracks", "Marine");
productionEngine.Tick(0);
Check(productionEngine.Variables.GetGlobal("Started").AsNumber() == 1,
      "`when <building> starts producing <unit>` fires when training begins");
Check(productionEngine.Variables.GetGlobal("Finished").IsNone(),
      "the finish edge waits for the build time");
productionEngine.Tick(3);
Check(productionEngine.Variables.GetGlobal("Finished").AsNumber() == 1 &&
      productionEngine.Variables.GetGlobal("Emptied").AsNumber() == 1,
      "training completes at its build time and the empty queue fires");
productionEngine.Tick(4);
Check(productionEngine.Variables.GetGlobal("Finished").AsNumber() == 1 &&
      productionEngine.Variables.GetGlobal("Emptied").AsNumber() == 1,
      "the finish and empty edges do not repeat while idle");

// A different unit's start event does not answer this one.
var unitFilterWorld = new FakeWorld();
var unitFilterBuilding = new FakeActor("Barracks");
unitFilterWorld.AddActor(unitFilterBuilding);
var unitFilterEngine = FreshEngine(unitFilterWorld);
unitFilterEngine.AddSheet(new GlobalHost(), parser.Parse("when Barracks starts producing Zergling\n  set Wrong to Wrong + 1"));
unitFilterEngine.Production.Enqueue(unitFilterEngine.Variables, unitFilterEngine,
    unitFilterBuilding, "Barracks", "Marine");
unitFilterEngine.Tick(0);
Check(unitFilterEngine.Variables.GetGlobal("Wrong").IsNone(),
      "`starts producing Zergling` ignores a Marine");

// Conditions read the acting building's queue, and an idle building passes even before
// it has ever trained anything.
var idleWorld = new FakeWorld();
var idleActor = new FakeActor("Barracks");
idleWorld.AddActor(idleActor);
var idleEngine = FreshEngine(idleWorld);
idleEngine.AddSheet(idleActor, parser.Parse("# placeholder\n"));
idleEngine.AddSheet(new GlobalHost(), parser.Parse(@"when every 1 seconds
  Barracks is idle
  set Idle to Idle + 1"));
idleEngine.Tick(1);
Check(idleEngine.Variables.GetGlobal("Idle").AsNumber() == 1,
      "`Barracks is idle` passes before any production");
idleEngine.Production.Enqueue(idleEngine.Variables, idleEngine, idleActor, "Barracks", "Marine");
idleEngine.Tick(2);
Check(idleEngine.Variables.GetGlobal("Idle").AsNumber() == 1,
      "`Barracks is idle` blocks while a unit is training");

var queueCondEngine = FreshEngine(new FakeWorld());
var queueCondActor = new FakeActor("Barracks");
queueCondEngine.AddSheet(queueCondActor, parser.Parse(@"when every 1 seconds
  queue count is 2
  me has build queue
  set my Ready to Ready + 1"));
queueCondEngine.Production.Enqueue(queueCondEngine.Variables, queueCondEngine,
    queueCondActor, "Barracks", "Marine");
queueCondEngine.Tick(1);
Check(queueCondEngine.Variables.GetLocal(queueCondActor, "Ready").IsNone(),
      "`queue count is 2` blocks with one unit queued");
queueCondEngine.Production.Enqueue(queueCondEngine.Variables, queueCondEngine,
    queueCondActor, "Barracks", "Zergling");
queueCondEngine.Tick(2);
Check(queueCondEngine.Variables.GetLocal(queueCondActor, "Ready").AsNumber() == 1,
      "`queue count is 2` and `me has build queue` pass with two units queued");

// Engine dispatch: `set build time` reaches the ProductionManager, named or acting.
var dispatchTimeEngine = FreshEngine(new FakeWorld());
var dispatchTimeActor = new FakeActor("Barracks");
dispatchTimeEngine.AddSheet(dispatchTimeActor, parser.Parse(@"when me appears
  set build time to 2 seconds"));
dispatchTimeEngine.Tick(0);
dispatchTimeEngine.Production.Enqueue(dispatchTimeEngine.Variables, dispatchTimeEngine,
    dispatchTimeActor, "Barracks", "Marine");
Check(Math.Abs(dispatchTimeEngine.Production.RemainingOf(dispatchTimeActor) - 2) < 0.0001,
      "`set build time` dispatches to the ProductionManager");

var namedTimeWorld = new FakeWorld();
var namedTimeActor = new FakeActor("Barracks");
namedTimeWorld.AddActor(namedTimeActor);
var namedTimeEngine = FreshEngine(namedTimeWorld);
namedTimeEngine.AddSheet(namedTimeActor, parser.Parse("# placeholder\n"));
namedTimeEngine.AddSheet(new GlobalHost(), parser.Parse(@"when every 1 seconds
  set build time of Barracks to 4 seconds"));
namedTimeEngine.Tick(1);
namedTimeEngine.Production.Enqueue(namedTimeEngine.Variables, namedTimeEngine,
    namedTimeActor, "Barracks", "Marine");
Check(Math.Abs(namedTimeEngine.Production.RemainingOf(namedTimeActor) - 4) < 0.0001,
      "`set build time of Barracks` from a global sheet targets that building");

string buildTimeHint = null;
try
{
    parser.Parse("when game starts\n  set build time to\n");
}
catch (ParseException error)
{
    buildTimeHint = error.Message;
}
Check(buildTimeHint != null && buildTimeHint.Contains("set build time", StringComparison.OrdinalIgnoreCase),
      "a malformed `set build time` gives the friendly shape hint");

// ------------------------------------------------------------------
// Task 18 Part E: orders & attack-move
// ------------------------------------------------------------------

// Trigger classification.
var orderCompleteDesc = TriggerClassifier.Classify(parser.Parse(
    "when order completes\n  set Done to 1\n").Events[0]);
Check(orderCompleteDesc.Kind == TriggerKind.OrderCompletes && orderCompleteDesc.RequireName.Length == 0,
      "`when order completes` listens on the acting unit");

var queuedOrderDesc = TriggerClassifier.Classify(parser.Parse(
    "when queued order starts\n  set Started to 1\n").Events[0]);
Check(queuedOrderDesc.Kind == TriggerKind.OrderStarts && queuedOrderDesc.RequireName.Length == 0,
      "`when queued order starts` classifies to OrderStarts");

var pathBlockedDesc = TriggerClassifier.Classify(parser.Parse(
    "when path blocked\n  set Blocked to 1\n").Events[0]);
Check(pathBlockedDesc.Kind == TriggerKind.PathBlocked && pathBlockedDesc.RequireName.Length == 0,
      "`when path blocked` classifies to PathBlocked");

var namedOrderDesc = TriggerClassifier.Classify(parser.Parse(
    "when attack-move order completes\n  set Done to 1\n").Events[0]);
Check(namedOrderDesc.Kind == TriggerKind.OrderCompletes && namedOrderDesc.RequireName == "attack-move",
      "`when attack-move order completes` filters by order name");

// Action parsing.
var orderProg = parser.Parse(@"when game starts
  attack-move to Enemy
  attack Enemy
  stop
  hold position
  add order to queue
  clear orders
  set rally point to Barracks");
var attackMoveSpec = ActionWords.Parse(((RawActionNode)orderProg.Events[0].Body[0].Statement).Words, null);
Check(attackMoveSpec.Verb == ActionVerb.AttackMove && attackMoveSpec.Thing == "Enemy",
      "`attack-move to Enemy` parses to AttackMove");
var attackSpec = ActionWords.Parse(((RawActionNode)orderProg.Events[0].Body[1].Statement).Words, null);
Check(attackSpec.Verb == ActionVerb.AttackOrder && attackSpec.Thing == "Enemy",
      "`attack Enemy` parses to AttackOrder");

// The work words a right click can also issue (Task 29 Part C follow-up).
var workProg = parser.Parse("when game starts\n  gather MineralField\n  repair Tank\n");
var gatherSpec = ActionWords.Parse(((RawActionNode)workProg.Events[0].Body[0].Statement).Words, null);
Check(gatherSpec.Verb == ActionVerb.Gather && gatherSpec.Thing == "MineralField",
      "`gather MineralField` parses to Gather");
var repairSpec = ActionWords.Parse(((RawActionNode)workProg.Events[0].Body[1].Statement).Words, null);
Check(repairSpec.Verb == ActionVerb.Repair && repairSpec.Thing == "Tank",
      "`repair Tank` parses to Repair");
var bareGatherProg = parser.Parse("when game starts\n  gather\n");
var bareGatherSpec = ActionWords.Parse(((RawActionNode)bareGatherProg.Events[0].Body[0].Statement).Words, null);
Check(bareGatherSpec.Verb == ActionVerb.Unknown,
      "a `gather` with no node is refused rather than guessed");
var stopOrderSpec = ActionWords.Parse(((RawActionNode)orderProg.Events[0].Body[2].Statement).Words, null);
Check(stopOrderSpec.Verb == ActionVerb.StopOrder,
      "bare `stop` parses to StopOrder");
var holdSpec = ActionWords.Parse(((RawActionNode)orderProg.Events[0].Body[3].Statement).Words, null);
Check(holdSpec.Verb == ActionVerb.HoldPosition,
      "`hold position` parses to HoldPosition");
var addOrderSpec = ActionWords.Parse(((RawActionNode)orderProg.Events[0].Body[4].Statement).Words, null);
Check(addOrderSpec.Verb == ActionVerb.AddOrderToQueue,
      "`add order to queue` parses to AddOrderToQueue");
var clearOrdersSpec = ActionWords.Parse(((RawActionNode)orderProg.Events[0].Body[5].Statement).Words, null);
Check(clearOrdersSpec.Verb == ActionVerb.ClearOrders,
      "`clear orders` parses to ClearOrders");
var rallySpec = ActionWords.Parse(((RawActionNode)orderProg.Events[0].Body[6].Statement).Words, null);
Check(rallySpec.Verb == ActionVerb.SetRallyPoint && rallySpec.Thing == "Barracks",
      "`set rally point to Barracks` parses to SetRallyPoint");

// `my current order` is state, not a variable holding a value the author sets.
var orderStateProg = parser.Parse("when game starts\n  set Target to my current order");
var orderStateNode = (SetNode)orderStateProg.Events[0].Body[0].Statement;
Check(orderStateNode.Value is VariableValue orderStateValue &&
      orderStateValue.Owner == "my" && orderStateValue.Name == "current order",
      "`my current order` parses as the multiword order state");

// Condition parsing and evaluation.
var currentOrderCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  my current order is attack-move").Events[0].Body[0].Words);
Check(currentOrderCondition.Kind == ConditionKind.CurrentOrderIs,
      "`my current order is attack-move` parses to CurrentOrderIs");
var orderQueueCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  my order queue is 2").Events[0].Body[0].Words);
Check(orderQueueCondition.Kind == ConditionKind.Equal &&
      orderQueueCondition.Right is NumberValue orderQueueRight && orderQueueRight.Value == 2,
      "`my order queue is 2` parses to a numeric comparison");
var orderTargetCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  my order target is Enemy").Events[0].Body[0].Words);
Check(orderTargetCondition.Kind == ConditionKind.Equal &&
      orderTargetCondition.Right is TextValue orderTargetText && orderTargetText.Text == "Enemy",
      "`my order target is Enemy` compares the target name");

// Order state: start, queue, promote, stop/hold and rally points.
var orderVars = new EventVariables();
var orderManager = new OrderManager();
var orderUnit = new FakeActor("Marine");
var orderEnemy = new FakeActor("Enemy");
var firstOrder = new UnitOrder { Kind = UnitOrderKind.AttackMove, Name = "attack-move", Target = orderEnemy, TargetName = "Enemy" };
orderManager.StartOrder(orderVars, null, orderUnit, firstOrder);
Check(orderManager.CurrentOrderName(orderUnit) == "attack-move" &&
      orderManager.OrderTargetName(orderUnit) == "Enemy" &&
      orderManager.OrderCount(orderUnit) == 1 &&
      orderManager.HasOrders(orderUnit),
      "StartOrder publishes the active order and its target");
orderManager.AddOrder(orderVars, null, orderUnit,
    new UnitOrder { Kind = UnitOrderKind.Attack, Name = "attack", Target = orderEnemy, TargetName = "Enemy" });
Check(orderManager.CurrentOrderName(orderUnit) == "attack-move" && orderManager.OrderCount(orderUnit) == 2,
      "a new order waits behind the active one");
Check(orderManager.Complete(orderVars, null, orderUnit) &&
      orderManager.CurrentOrderName(orderUnit) == "attack" &&
      orderManager.OrderCount(orderUnit) == 1,
      "completing an order promotes the next one");
Check(!orderManager.Complete(orderVars, null, new FakeActor("Idle")),
      "completing an idle unit reports no change");
orderManager.Complete(orderVars, null, orderUnit);
Check(orderManager.CurrentOrderName(orderUnit) == "idle" && !orderManager.HasOrders(orderUnit),
      "draining the queue leaves the unit idle");
orderManager.Stop(orderVars, orderUnit);
Check(orderManager.CurrentOrderName(orderUnit) == "stop" && orderManager.OrderCount(orderUnit) == 0,
      "`stop` leaves the unit stopped");
orderManager.AddOrder(orderVars, null, orderUnit,
    new UnitOrder { Kind = UnitOrderKind.Move, Name = "move", TargetName = "there", HasPositionTarget = true });
Check(orderManager.CurrentOrderName(orderUnit) == "move" && orderManager.OrderCount(orderUnit) == 1,
      "a new order clears the stop state");
orderManager.Hold(orderVars, orderUnit);
Check(orderManager.CurrentOrderName(orderUnit) == "hold" && orderManager.IsHolding(orderUnit),
      "`hold position` leaves the unit holding");
orderManager.Clear(orderVars, orderUnit);
Check(orderManager.CurrentOrderName(orderUnit) == "idle" && !orderManager.IsHolding(orderUnit),
      "`clear orders` returns the unit to idle");

var rallyManager = new OrderManager();
var rallyBuilding = new FakeActor("Barracks");
rallyManager.SetRallyPoint(rallyBuilding, orderEnemy, "Enemy");
Check(rallyManager.HasRallyPoint(rallyBuilding) &&
      ReferenceEquals(rallyManager.RallyPointOf(rallyBuilding), orderEnemy) &&
      rallyManager.RallyTargetNameOf(rallyBuilding) == "Enemy",
      "`set rally point` stores the building's rally target");
rallyManager.Destroyed(rallyBuilding);
Check(!rallyManager.HasRallyPoint(rallyBuilding),
      "destroying a building drops its rally point");

// Engine-level edges: completion, queued promotion and path blocked.
var orderFlowWorld = new FakeWorld();
var orderFlowUnit = new FakeActor("Marine");
orderFlowWorld.AddActor(orderFlowUnit);
var orderFlowEngine = FreshEngine(orderFlowWorld);
orderFlowEngine.AddSheet(orderFlowUnit, parser.Parse(@"when order completes
  add 1 to my Completed
when queued order starts
  add 1 to my Started
when path blocked
  add 1 to my Blocked"));
orderFlowEngine.Orders.StartOrder(orderFlowEngine.Variables, orderFlowEngine, orderFlowUnit,
    new UnitOrder { Kind = UnitOrderKind.Move, Name = "move", TargetName = "Waypoint" });
orderFlowEngine.Tick(0);
Check(orderFlowEngine.Variables.GetLocal(orderFlowUnit, "Started").AsNumber() == 1,
      "`when queued order starts` fires when a new order becomes active");
orderFlowEngine.Orders.AddOrder(orderFlowEngine.Variables, orderFlowEngine, orderFlowUnit,
    new UnitOrder { Kind = UnitOrderKind.Attack, Name = "attack", TargetName = "Enemy" });
orderFlowEngine.Orders.Complete(orderFlowEngine.Variables, orderFlowEngine, orderFlowUnit);
orderFlowEngine.Tick(1);
Check(orderFlowEngine.Variables.GetLocal(orderFlowUnit, "Completed").AsNumber() == 1 &&
      orderFlowEngine.Variables.GetLocal(orderFlowUnit, "Started").AsNumber() == 2,
      "completing an order fires the complete edge and starts the queued order");
orderFlowEngine.Orders.ReportPathBlocked(orderFlowEngine, orderFlowUnit);
orderFlowEngine.Tick(2);
Check(orderFlowEngine.Variables.GetLocal(orderFlowUnit, "Blocked").AsNumber() == 1,
      "`when path blocked` fires for a blocked order");

// The condition and the computed `my ...` state agree with the queue.
var orderFlowContext = new EventContext
{
    Variables = orderFlowEngine.Variables,
    World = orderFlowWorld,
    Me = orderFlowUnit,
    Runtime = orderFlowEngine,
};
Check(orderFlowContext.ReadMy("current order").AsText() == "attack" &&
      orderFlowContext.ReadMy("order target").AsText() == "Enemy" &&
      orderFlowContext.ReadMy("order queue").AsNumber() == 1,
      "`my current order` / `my order target` / `my order queue` read the live queue");
var liveOrderCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  my current order is attack").Events[0].Body[0].Words);
Check(Conditions.Evaluate(liveOrderCondition, orderFlowContext),
      "`my current order is attack` matches the live order");
var liveQueueCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  my order queue is 1").Events[0].Body[0].Words);
Check(Conditions.Evaluate(liveQueueCondition, orderFlowContext),
      "`my order queue is 1` matches the live queue size");
    }
}
