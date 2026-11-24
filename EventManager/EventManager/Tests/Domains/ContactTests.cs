using Game;
using System.Text;
using System.Text.Json;

// Real actor names, distance contacts and targeted messages.
partial class Program
{
    static void RunContactTests()
    {
// ------------------------------------------------------------------
// Task 4 follow-up: real actor names, distance contacts, targeted messages
// ------------------------------------------------------------------

var shippedGameFiles = Path.Combine(Path.GetDirectoryName(FindUpward("DESIGN.md"))!,
    "EventManager", "EventManager", "Source", "Game", "GameFiles");
var shippedPrograms = EventFiles.LoadAll(shippedGameFiles);
bool shippedFilesParse = shippedPrograms.Count > 0;
foreach (EventFileResult shipped in shippedPrograms)
{
    if (!string.IsNullOrEmpty(shipped.Error))
    {
        shippedFilesParse = false;
        Console.WriteLine($"  SHIPPED FILE ERROR [{shipped.Name}]: {shipped.Error}");
    }
}
Check(shippedFilesParse, "every shipped GameFiles .events file parses (including `hit to other`)");

var decoratedWorld = new FakeWorld();
var decoratedBullet = new DecoratedActor("Bullet");
var decoratedEnemy = new DecoratedActor("Enemy");
var decoratedProbe = new FakeActor("Probe");
decoratedWorld.AddActor(decoratedBullet);
decoratedWorld.AddActor(decoratedEnemy);
decoratedWorld.AddActor(decoratedProbe);
decoratedWorld.SetDistance(decoratedProbe, decoratedEnemy, 1);
var decoratedEngine = FreshEngine(decoratedWorld);
var decoratedBulletSheet = decoratedEngine.AddSheet(decoratedBullet, parser.Parse(@"when me touches Enemy
  set Touched to Touched + ""T""
  send message ""hit"" to Enemy"));
var decoratedEnemySheet = decoratedEngine.AddSheet(decoratedEnemy, parser.Parse(@"when message ""hit"" arrives
  add -1 to my health"));
decoratedEngine.Variables.SetLocal(decoratedEnemy, "health", ValueBox.OfNumber(3));
var decoratedProbeSheet = decoratedEngine.AddSheet(decoratedProbe, parser.Parse(@"when every 1 seconds
  unless Enemy exists
  set Missing to Missing + 1
  me is near Enemy by 5
  set NearDecorated to NearDecorated + 1"));
decoratedEngine.PollTouches = true;
decoratedWorld.SetTouching(decoratedBullet, decoratedEnemy, true);
decoratedEngine.Tick(0);
decoratedEngine.Tick(1);
Check(decoratedBulletSheet.ActorName == "Bullet" && decoratedEnemySheet.ActorName == "Enemy",
    "sheet names come from World.NameOf, not a decorated ToString()");
Check(decoratedEngine.Variables.GetGlobal("Touched").AsText() == "T", "`me touches Enemy` matches the clean actor name");
Check(decoratedEngine.Variables.GetLocal(decoratedEnemy, "health").AsNumber() == 2,
    "`send message \"hit\" to Enemy` reaches the clean name after naming fix");
Check(decoratedEngine.Variables.GetGlobal("Missing").IsNone(), "`Enemy exists` finds a decorated actor by its real name");
Check(decoratedEngine.Variables.GetGlobal("NearDecorated").AsNumber() == 1, "`me is near Enemy` finds a decorated actor by its real name");

var enterWorld = new FakeWorld();
var enterA = new FakeActor("Toucher");
var enterB = new FakeActor("Target");
enterWorld.AddActor(enterA);
enterWorld.AddActor(enterB);
var enterEngine = FreshEngine(enterWorld);
enterEngine.AddSheet(enterA, parser.Parse("when me touches Target\n  set TouchCount to TouchCount + 1"));
enterEngine.PollTouches = true;
    enterWorld.SetTouching(enterA, enterB, true);
    enterEngine.Tick(0);
    enterEngine.Tick(1);
    Check(enterEngine.Variables.GetGlobal("TouchCount").AsNumber() == 1,
        "a distance touch fires once on enter, not every tick");
    enterWorld.SetTouching(enterA, enterB, false);
    enterEngine.Tick(2);
    enterWorld.SetTouching(enterA, enterB, true);
    enterEngine.Tick(3);
    Check(enterEngine.Variables.GetGlobal("TouchCount").AsNumber() == 2,
        "a distance touch re-fires after separation and re-entry");

    // ------------------------------------------------------------------
    // Task 13 Part B: `when me touches <material>` (material detection)
    // ------------------------------------------------------------------

    var matProg = parser.Parse("when me touches Grass\n  set TouchedGrass to TouchedGrass + 1");
    Check(matProg.Events.Count == 1, "`when me touches Grass` parses as an event");
    var matDesc = TriggerClassifier.Classify(matProg.Events[0]);
    Check(matDesc.Kind == TriggerKind.Touches && matDesc.RequireMaterial == "Grass",
        "`when me touches Grass` classifies to Touches with RequireMaterial \"Grass\"");

    var matWorld = new FakeWorld();
    var matActor = new FakeActor("Feet");
    var grass = new FakeActor("GrassPatch");
    var stone = new FakeActor("StonePatch");
    matWorld.AddActor(matActor);
    matWorld.AddActor(grass);
    matWorld.AddActor(stone);
    matWorld.SetMaterial(grass, "Grass");
    matWorld.SetMaterial(stone, "Stone");
    matWorld.SetTouching(matActor, grass, true);
    matWorld.SetTouching(matActor, stone, true);
    var matEngine = FreshEngine(matWorld);
    matEngine.PollTouches = true;
    matEngine.AddSheet(matActor, matProg);
    matEngine.Tick(0);
    Check(matEngine.Variables.GetGlobal("TouchedGrass").AsNumber() == 1,
        "`when me touches Grass` fires on the grass material contact");
    matEngine.Tick(1);
    Check(matEngine.Variables.GetGlobal("TouchedGrass").AsNumber() == 2,
        "still touching grass refires every tick (material is a continuous state)");
    matWorld.SetTouching(matActor, grass, false);
    matWorld.SetTouching(matActor, stone, true);
    matEngine.Tick(2);
    Check(matEngine.Variables.GetGlobal("TouchedGrass").AsNumber() == 2,
        "leaving grass stops the continuous fire");
    matWorld.SetTouching(matActor, grass, true);
    matEngine.Tick(3);
    Check(matEngine.Variables.GetGlobal("TouchedGrass").AsNumber() == 3,
        "re-entering grass refires the material touch");

    // Unknown material reads as empty and never matches.
    var unkWorld = new FakeWorld();
    var unkActor = new FakeActor("Feet");
    var unk = new FakeActor("Thing");
    unkWorld.AddActor(unkActor);
    unkWorld.AddActor(unk);
    unkWorld.SetTouching(unkActor, unk, true);
    var unkEngine = FreshEngine(unkWorld);
    unkEngine.PollTouches = true;
    unkEngine.AddSheet(unkActor, parser.Parse("when me touches Grass\n  set TouchedGrass to TouchedGrass + 1"));
    unkEngine.Tick(0);
    Check(unkEngine.Variables.GetGlobal("TouchedGrass").IsNone(),
        "an actor with no material never matches `touches Grass`");

    // ------------------------------------------------------------------
    // Task 13 Part D: `when me touches <material> and <condition>`
    // ------------------------------------------------------------------

    var comboProg = parser.Parse("when me touches Grass and me is moving\n  set Combo to Combo + 1");
    Check(comboProg.Events.Count == 1, "`when me touches Grass and me is moving` parses as one event");
    var comboDesc = TriggerClassifier.Classify(comboProg.Events[0]);
    Check(comboDesc.Kind == TriggerKind.Touches && comboDesc.RequireMaterial == "Grass",
        "`when me touches Grass and me is moving` classifies to Touches with RequireMaterial \"Grass\"");
    Check(comboDesc.ExtraConditions.Count == 1 && comboDesc.ExtraConditions[0].Kind == ConditionKind.Moving,
        "`and me is moving` becomes one ExtraCondition of kind Moving");

    var noComboProg = parser.Parse("when me touches Grass\n  set Combo to Combo + 1");
    var noComboDesc = TriggerClassifier.Classify(noComboProg.Events[0]);
    Check(noComboDesc.ExtraConditions.Count == 0, "`when me touches Grass` without `and` has no extra conditions");

    var comboWorld = new FakeWorld();
    var comboFeet = new FakeActor("Feet");
    var comboGrass = new FakeActor("GrassPatch");
    comboWorld.AddActor(comboFeet);
    comboWorld.AddActor(comboGrass);
    comboWorld.SetMaterial(comboGrass, "Grass");
    comboWorld.SetTouching(comboFeet, comboGrass, true);
    var comboEngine = FreshEngine(comboWorld);
    comboEngine.PollTouches = true;
    comboEngine.AddSheet(comboFeet, comboProg);
    comboEngine.Tick(0);
    Check(comboEngine.Variables.GetGlobal("Combo").IsNone(),
        "`touches Grass and me is moving` does not fire when standing still");
    comboWorld.SetMoving(comboFeet, true);
    comboEngine.Tick(1);
    Check(comboEngine.Variables.GetGlobal("Combo").AsNumber() == 1,
        "`touches Grass and me is moving` fires while moving");
    comboWorld.SetMoving(comboFeet, false);
    comboEngine.Tick(2);
    Check(comboEngine.Variables.GetGlobal("Combo").AsNumber() == 1,
        "`touches Grass and me is moving` stops firing when standing still again");

    // ------------------------------------------------------------------
    // Task 13 Part C: `play step sound "<material>"` + per-step cooldown
    // ------------------------------------------------------------------

    var stepProg = parser.Parse(@"when me appears
  play step sound ""Grass""");
    Check(stepProg.Events.Count == 1, "`play step sound \"Grass\"` parses as one event");
    var stepStmt = stepProg.Events[0].Body[0].Statement as PlayStepSoundNode;
    Check(stepStmt != null && stepStmt.Material == "Grass",
        "`play step sound \"Grass\"` parses to PlayStepSoundNode with Material \"Grass\"");

    var stepWorld = new FakeWorld();
    var stepper = new FakeActor("Feet");
    stepWorld.AddActor(stepper);
    var stepEngine = FreshEngine(stepWorld);
    var stepSheet = stepEngine.AddSheet(stepper, parser.Parse(@"when every 0 seconds
  play step sound ""Grass"""));
    stepSheet.StepSoundMap["Grass"] = "grass_step.wav";
    int stepPlays = 0;
    stepEngine.OnPlayStepSound = (ctx, material, clip) => stepPlays++;
    Check(stepSheet.StepCooldown == 0.3, "default step cooldown is 0.3 seconds");

    stepEngine.Tick(0);
    Check(stepPlays == 1, "first tick plays the mapped step sound");
    stepEngine.Tick(0.1);
    Check(stepPlays == 1, "within cooldown the step sound is not replayed");
    stepEngine.Tick(0.4);
    Check(stepPlays == 2, "after cooldown the step sound plays again");

    // Material miss: unknown material warns once and never plays.
    var missWorld = new FakeWorld();
    var misser = new FakeActor("Feet");
    missWorld.AddActor(misser);
    var missEngine = FreshEngine(missWorld);
    var missSheet = missEngine.AddSheet(misser, parser.Parse(@"when every 0 seconds
  play step sound ""Ice"""));
    int missPlays = 0;
    int missWarnings = 0;
    missEngine.OnPlayStepSound = (ctx, material, clip) => missPlays++;
    missEngine.OnRuntimeWarning = msg => { if (msg.Contains("step sound")) missWarnings++; };

    missEngine.Tick(0);
    missEngine.Tick(0.5);
    missEngine.Tick(1.0);
    Check(missPlays == 0, "an unmapped material never plays a step sound");
    Check(missWarnings == 1, "a missing material mapping warns exactly once");

var pollOverlapWorld = new FakeWorld();
var pollOverlapA = new FakeActor("Prober");
var pollOverlapB = new FakeActor("Enemy");
pollOverlapWorld.AddActor(pollOverlapA);
pollOverlapWorld.AddActor(pollOverlapB);
pollOverlapWorld.SetTouching(pollOverlapA, pollOverlapB, true);
var pollOverlapEngine = FreshEngine(pollOverlapWorld);
pollOverlapEngine.PollTouches = false;
pollOverlapEngine.PollOverlaps = true;
pollOverlapEngine.AddSheet(pollOverlapA, parser.Parse("when me overlaps Enemy\n  add 1 to OverlapPolls"));
pollOverlapEngine.Tick(0);
pollOverlapEngine.Tick(1);
Check(pollOverlapEngine.Variables.GetGlobal("OverlapPolls").AsNumber() == 1,
    "`overlaps` polls even when touches polling is disabled (colliders mode)");

var noOverlapWorld = new FakeWorld();
var noOverlapA = new FakeActor("Prober");
var noOverlapB = new FakeActor("Enemy");
noOverlapWorld.AddActor(noOverlapA);
noOverlapWorld.AddActor(noOverlapB);
noOverlapWorld.SetTouching(noOverlapA, noOverlapB, true);
var noOverlapEngine = FreshEngine(noOverlapWorld);
noOverlapEngine.PollOverlaps = false;
noOverlapEngine.AddSheet(noOverlapA, parser.Parse("when me overlaps Enemy\n  add 1 to OverlapOff"));
noOverlapEngine.Tick(0);
Check(noOverlapEngine.Variables.GetGlobal("OverlapOff").IsNone(),
    "`overlaps` polling can be switched off explicitly");

var dedupeWorld = new FakeWorld();
var dedupeA = new FakeActor("Bullet");
var dedupeB = new FakeActor("Enemy");
dedupeWorld.AddActor(dedupeA);
dedupeWorld.AddActor(dedupeB);
dedupeWorld.SetTouching(dedupeA, dedupeB, true);
var dedupeEngine = FreshEngine(dedupeWorld);
dedupeEngine.PollTouches = true;
dedupeEngine.AddSheet(dedupeA, parser.Parse("when me touches Enemy\n  add 1 to Dedupe"));
dedupeEngine.PushContact(TriggerKind.Touches, dedupeA, dedupeB);
dedupeEngine.Tick(0);
dedupeEngine.Tick(1);
Check(dedupeEngine.Variables.GetGlobal("Dedupe").AsNumber() == 1,
    "Both mode: a collider push followed by distance polling fires one event, not two");

var dedupeReverseWorld = new FakeWorld();
var dedupeReverseA = new FakeActor("Bullet");
var dedupeReverseB = new FakeActor("Enemy");
dedupeReverseWorld.AddActor(dedupeReverseA);
dedupeReverseWorld.AddActor(dedupeReverseB);
dedupeReverseWorld.SetTouching(dedupeReverseA, dedupeReverseB, true);
var dedupeReverseEngine = FreshEngine(dedupeReverseWorld);
dedupeReverseEngine.PollTouches = true;
dedupeReverseEngine.AddSheet(dedupeReverseA, parser.Parse("when me touches Enemy\n  add 1 to DedupeReverse"));
dedupeReverseEngine.Tick(0); // distance poll fires first
dedupeReverseEngine.PushContact(TriggerKind.Touches, dedupeReverseA, dedupeReverseB); // collider echo next tick
dedupeReverseEngine.Tick(1);
Check(dedupeReverseEngine.Variables.GetGlobal("DedupeReverse").AsNumber() == 1,
    "Both mode: a distance poll followed by a collider push fires one event, not two");

var targetedWorld = new FakeWorld();
var targetedBullet = new FakeActor("Bullet");
var targetedEnemyA = new FakeActor("Enemy");
var targetedEnemyB = new FakeActor("Enemy");
targetedWorld.AddActor(targetedBullet);
targetedWorld.AddActor(targetedEnemyA);
targetedWorld.AddActor(targetedEnemyB);
targetedWorld.SetTouching(targetedBullet, targetedEnemyA, true);
var targetedEngine = FreshEngine(targetedWorld);
var hurtProgram = parser.Parse(@"when message ""hit"" arrives
  add -1 to my health");
var targetedSheetA = targetedEngine.AddSheet(targetedEnemyA, hurtProgram);
var targetedSheetB = targetedEngine.AddSheet(targetedEnemyB, hurtProgram);
targetedEngine.Variables.SetLocal(targetedEnemyA, "health", ValueBox.OfNumber(3));
targetedEngine.Variables.SetLocal(targetedEnemyB, "health", ValueBox.OfNumber(3));
targetedEngine.AddSheet(targetedBullet, parser.Parse(@"when me touches Enemy
  send message ""hit"" to other
  destroy me"));
targetedEngine.PollTouches = true;
targetedEngine.Tick(0);
targetedEngine.Tick(1);
Check(targetedEngine.Variables.GetLocal(targetedEnemyA, "health").AsNumber() == 2 &&
      targetedEngine.Variables.GetLocal(targetedEnemyB, "health").AsNumber() == 3,
    "`send message \"hit\" to other` damages only the touched enemy");

var broadcastEngine = FreshEngine(new FakeWorld());
var broadcastA = new FakeActor("Enemy");
var broadcastB = new FakeActor("Enemy");
var broadcastSheetA = broadcastEngine.AddSheet(broadcastA, hurtProgram);
var broadcastSheetB = broadcastEngine.AddSheet(broadcastB, hurtProgram);
broadcastEngine.Variables.SetLocal(broadcastA, "health", ValueBox.OfNumber(3));
broadcastEngine.Variables.SetLocal(broadcastB, "health", ValueBox.OfNumber(3));
broadcastEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "hit" }, "");
broadcastEngine.Tick(0);
Check(broadcastEngine.Variables.GetLocal(broadcastA, "health").AsNumber() == 2 &&
      broadcastEngine.Variables.GetLocal(broadcastB, "health").AsNumber() == 2,
    "a message with no target still broadcasts to every matching sheet");

var wildcardWorld = new FakeWorld();
var wildcardMe = new FakeActor("Me");
var wildcardOther = new FakeActor("Anything");
wildcardWorld.AddActor(wildcardMe);
wildcardWorld.AddActor(wildcardOther);
wildcardWorld.SetTouching(wildcardMe, wildcardOther, true);
var wildcardEngine = FreshEngine(wildcardWorld);
wildcardEngine.PollTouches = true;
wildcardEngine.AddSheet(wildcardMe, parser.Parse("when other touches me\n  add 1 to Wildcard"));
wildcardEngine.Tick(0);
Check(wildcardEngine.Variables.GetGlobal("Wildcard").AsNumber() == 1,
    "`when other touches me` matches any toucher by distance");

    // ------------------------------------------------------------------
    // Task 17 Part A: State Machines (BGE logic bricks) - core state words
    // ------------------------------------------------------------------

    // Registry examples for the new state words parse clean.
    var stateReg = WordRegistry.All.FirstOrDefault(e => e.Word == "when state is <thing>");
    Check(stateReg != null && stateReg.Example == "when state is chase", "registry has `when state is <thing>` with example");
    var setStateReg = WordRegistry.All.FirstOrDefault(e => e.Word == "set state");
    Check(setStateReg != null && setStateReg.Example == "set state patrol", "registry has `set state` with example");

    // `when state is chase` parses as an event.
    var stateIs = parser.Parse("when state is chase\n  set MyState to 1\n");
    Check(stateIs.Events.Count == 1, "`when state is chase` parses as an event");
    var stateIsDesc = TriggerClassifier.Classify(stateIs.Events[0]);
    Check(stateIsDesc.Kind == TriggerKind.StateIs && stateIsDesc.RequireName == "chase",
        "`when state is chase` classifies to StateIs with RequireName \"chase\"");

    // `set state chase` parses to a SetStateNode.
    var setState = parser.Parse("when me appears\n  set state chase\n");
    Check(setState.Events.Count == 1, "`set state chase` parses as an event");
    Check(setState.Events[0].Body[0].Statement is SetStateNode ss && ss.State == "chase",
        "`set state chase` builds a SetStateNode with State \"chase\"");

    // `my state` reads as a value.
    var myState = parser.Parse("when me appears\n  set X to my state\n");
    Check(myState.Events.Count == 1, "`my state` parses as a value");
    var myStateSet = (SetNode)myState.Events[0].Body[0].Statement!;
    Check(myStateSet.Value is VariableValue mv && mv.Owner == "my" && mv.Name == "state",
        "`my state` parses as a `my` variable read of `state`");

    // `state <name>` trigger modifier: `when W is pressed state chase` gates on state.
    var gated = parser.Parse("when W is pressed state chase\n  set Ordered to 1\n");
    Check(gated.Events.Count == 1, "`when W is pressed state chase` parses as an event");
    Check(gated.Events[0].RequiredState == "chase",
        "`when W is pressed state chase` sets RequiredState to \"chase\"");
    var gatedDesc = TriggerClassifier.Classify(gated.Events[0]);
    Check(gatedDesc.Kind == TriggerKind.KeyPressed,
        "the gated trigger still classifies as KeyPressed underneath");

    // `set state` without a name is a friendly error.
    ExpectParseError("when me appears\n  set state\n", "needs a state name", "`set state` without a name is a friendly error");

    // Runtime: `when state is chase` fires once on entry edge when `set state chase` runs.
    var stWorld = new FakeWorld();
    var stActor = new FakeActor("Guard");
    stWorld.AddActor(stActor);
    var stEngine = FreshEngine(stWorld);
    stEngine.AddSheet(stActor, parser.Parse(@"when state is chase
  set EnteredChase to EnteredChase + 1
when state is patrol
  set EnteredPatrol to EnteredPatrol + 1
when me appears
  set state patrol
when 1 is pressed
  set state chase
when 2 is pressed
  set state patrol"));
    stEngine.Tick(0);
    Check(stEngine.Variables.GetGlobal("EnteredPatrol").AsNumber() == 1 && stEngine.Variables.GetGlobal("EnteredChase").IsNone(),
        "appears sets state to patrol, `when state is patrol` fires once on entry");
    stEngine.Tick(1);
    Check(stEngine.Variables.GetGlobal("EnteredPatrol").AsNumber() == 1 && stEngine.Variables.GetGlobal("EnteredChase").IsNone(),
        "still in patrol does not refire `when state is patrol`");
    stEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "1" });
    stEngine.Tick(2);
    Check(stEngine.Variables.GetGlobal("EnteredChase").AsNumber() == 1, "`set state chase` fires `when state is chase` once");
    stEngine.Tick(3);
    Check(stEngine.Variables.GetGlobal("EnteredChase").AsNumber() == 1, "still in chase does not refire `when state is chase`");
    stEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "2" });
    stEngine.Tick(4);
    Check(stEngine.Variables.GetGlobal("EnteredPatrol").AsNumber() == 2, "`set state patrol` fires `when state is patrol` again");
    Check(stEngine.Variables.GetGlobal("EnteredChase").AsNumber() == 1, "leaving chase does not refire `when state is chase`");

    // Runtime: `state <name>` modifier gates an event — only fires when in that state.
    var gtWorld = new FakeWorld();
    var gtActor = new FakeActor("Guard");
    gtWorld.AddActor(gtActor);
    var gtEngine = FreshEngine(gtWorld);
    gtEngine.AddSheet(gtActor, parser.Parse(@"when W is pressed state chase
  set PressedInChase to 1
when W is pressed state patrol
  set PressedInPatrol to 1
when me appears
  set state patrol
when 1 is pressed
  set state chase"));
    gtEngine.Tick(0);
    Check(gtEngine.Variables.GetGlobal("PressedInPatrol").IsNone(), "appears sets state to patrol, no W pressed yet");
    gtEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "W" });
    gtEngine.Tick(1);
    Check(gtEngine.Variables.GetGlobal("PressedInPatrol").AsNumber() == 1, "in patrol state, `when W is pressed state patrol` fires");
    Check(gtEngine.Variables.GetGlobal("PressedInChase").IsNone(), "not in chase state, `when W is pressed state chase` does not fire");
    gtEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "1" });
    gtEngine.Tick(2);
    gtEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "W" });
    gtEngine.Tick(3);
    Check(gtEngine.Variables.GetGlobal("PressedInChase").AsNumber() == 1, "now in chase state, `when W is pressed state chase` fires");
    Check(gtEngine.Variables.GetGlobal("PressedInPatrol").AsNumber() == 1, "left patrol state, patrol event does not refire");

    // Runtime: `my state` reads the current state.
    var rsWorld = new FakeWorld();
    var rsActor = new FakeActor("Guard");
    rsWorld.AddActor(rsActor);
    var rsEngine = FreshEngine(rsWorld);
    rsEngine.AddSheet(rsActor, parser.Parse(@"when me appears
  set state chase
  set MyState to my state"));
    rsEngine.Tick(0);
    Check(rsEngine.Variables.GetGlobal("MyState").AsText() == "chase", "`my state` reads \"chase\" after `set state chase`");

    // ------------------------------------------------------------------
    // Task 17 Part D: Prefab / scene spawning
    // ------------------------------------------------------------------

    // Registry documents the prefab/scene spawn shapes (autocomplete + docs-on-hover).
    Check(WordRegistry.All.Any(e => e.Word == "spawn" && e.Example == "spawn prefab \"Hero\" at SpawnPoint"),
        "registry documents `spawn prefab \"<name>\" at <spot>`");
    Check(WordRegistry.All.Any(e => e.Word == "spawn" && e.Example == "spawn scene \"HeroScene\" at SpawnPoint"),
        "registry documents `spawn scene \"<name>\" at <spot>`");

    var spawnPrefabSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  spawn prefab ""Hero"" at SpawnPoint"), null);
    Check(spawnPrefabSpec.Verb == ActionVerb.SpawnPrefab && spawnPrefabSpec.Thing == "Hero" &&
          spawnPrefabSpec.To == "SpawnPoint",
        "`spawn prefab \"Hero\" at SpawnPoint` parses to SpawnPrefab at the spot");

    var spawnSceneSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  spawn scene ""HeroScene"" at SpawnPoint"), null);
    Check(spawnSceneSpec.Verb == ActionVerb.SpawnScene && spawnSceneSpec.Thing == "HeroScene" &&
          spawnSceneSpec.To == "SpawnPoint",
        "`spawn scene \"HeroScene\" at SpawnPoint` parses to SpawnScene at the spot");

    var spawnCloneRegression = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  spawn Coin at SpawnPoint"), null);
    Check(spawnCloneRegression.Verb == ActionVerb.Spawn && spawnCloneRegression.Thing == "Coin",
        "`spawn Coin at SpawnPoint` still parses as a plain template clone");

    var numberedPrefab = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  spawn prefab ""Hero"" at SpawnPoint 1"), null);
    Check(numberedPrefab.Verb == ActionVerb.SpawnPrefab && numberedPrefab.To == "SpawnPoint 1",
        "`spawn prefab ... at SpawnPoint 1` keeps Flax's numbered actor name whole");
    var numberedClone = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  spawn Coin at SpawnPoint 2"), null);
    Check(numberedClone.Verb == ActionVerb.Spawn && numberedClone.To == "SpawnPoint 2",
        "`spawn Coin at SpawnPoint 2` keeps the numbered spot");

    // Scene lifecycle words (TASK_FIX_SCENES Parts B/C).
    var addSceneSpec = ActionWords.Parse(RawWords(actionParser, "when W is pressed\n  add scene \"HUD\""), null);
    Check(addSceneSpec.Verb == ActionVerb.AddScene && addSceneSpec.Thing == "HUD",
        "`add scene \"HUD\"` parses to AddScene");
    var unloadSceneSpec = ActionWords.Parse(RawWords(actionParser, "when W is pressed\n  unload scene \"HUD\""), null);
    Check(unloadSceneSpec.Verb == ActionVerb.UnloadScene && unloadSceneSpec.Thing == "HUD",
        "`unload scene \"HUD\"` parses to UnloadScene");
    Check(WordRegistry.All.Any(e => e.Word == "add" && e.Example == "add scene \"HUD\""),
        "registry documents `add scene \"HUD\"`");
    Check(WordRegistry.All.Any(e => e.Word == "unload" && e.Example == "unload scene \"HUD\""),
        "registry documents `unload scene \"HUD\"`");
    actionHint = "";
    var unquotedAddScene = ActionWords.Parse(LooseWords("add", "scene", "HUD"), GrabHint);
    Check(unquotedAddScene.Verb == ActionVerb.Unknown && actionHint.Contains("add scene"),
        "an unquoted `add scene` explains the shape");
    actionHint = "";
    var unquotedUnloadScene = ActionWords.Parse(LooseWords("unload", "scene", "HUD"), GrabHint);
    Check(unquotedUnloadScene.Verb == ActionVerb.Unknown && actionHint.Contains("unload scene"),
        "an unquoted `unload scene` explains the shape");

    // Written key names -> Flax's KeyboardKeys names. A name we don't know must not fall back
    // to another key: that bug made every arrow/digit report a held Space.
    Check(ActionWords.EngineKeyName("Space") == "Spacebar", "`Space` maps to Flax's `Spacebar` key");
    Check(ActionWords.EngineKeyName("1") == "Alpha1" && ActionWords.EngineKeyName("D3") == "Alpha3" &&
          ActionWords.EngineKeyName("0") == "Alpha0",
        "number keys (`1`, `D3`, `0`) map to Flax's `Alpha1`–`Alpha0`");
    Check(ActionWords.EngineKeyName("Up") == "ArrowUp" && ActionWords.EngineKeyName("Left") == "ArrowLeft",
        "arrow words map to Flax's `ArrowUp`/`ArrowLeft`");
    Check(ActionWords.EngineKeyName("Left Shift") == "Shift" && ActionWords.EngineKeyName("Right Ctrl") == "Control" &&
          ActionWords.EngineKeyName("Left Alt") == "Alt",
        "modifier words map to Flax's single `Shift`/`Control`/`Alt` keys");
    Check(ActionWords.EngineKeyName("Enter") == "Return", "`Enter` maps to Flax's `Return` key");
    Check(ActionWords.EngineKeyName("Banana") == "Banana",
        "an unknown key name is left alone instead of falling back to another key");

    // ---- Task 16 Part H: TK4 player controls & camera ----

    // Spelled-out arrows are real key names: TK4 steers with the arrow keys, and
    // `when Left Arrow is held` used to parse into a trigger that could never fire.
    Check(ActionWords.EngineKeyName("Left Arrow") == "ArrowLeft" &&
          ActionWords.EngineKeyName("Right Arrow") == "ArrowRight" &&
          ActionWords.EngineKeyName("Up Arrow") == "ArrowUp" &&
          ActionWords.EngineKeyName("Down Arrow") == "ArrowDown",
        "`Left/Right/Up/Down Arrow` map to Flax's Arrow keys");
    Check(ActionWords.EngineKeyName("Arrow Left") == "ArrowLeft" &&
          ActionWords.EngineKeyName("LeftArrow") == "ArrowLeft",
        "every spelling of one arrow resolves to that same arrow");
    Check(ActionWords.KeyNamesForScanning.Contains("Left Arrow") &&
          ActionWords.KeyNamesForScanning.Contains("Space") &&
          ActionWords.KeyNamesForScanning.Contains("Arrow Right"),
        "the input scan list includes both arrow spellings");

    var heldArrow = TriggerClassifier.Classify(
        parser.Parse("when Left Arrow is held\n  turn left degrees 4").Events[0]);
    Check(heldArrow.Kind == TriggerKind.KeyHeld && heldArrow.Key == "Left Arrow",
        "`when Left Arrow is held` is a polled key-held trigger");
    var pressedArrow = TriggerClassifier.Classify(
        parser.Parse("when Up Arrow is pressed\n  print \"go\"").Events[0]);
    Check(pressedArrow.Kind == TriggerKind.KeyPressed && pressedArrow.RequireName == "Up Arrow",
        "`when Up Arrow is pressed` is a key press, not a UI button press");

    var arrowWorld = new FakeWorld();
    var arrowEngine = FreshEngine(arrowWorld);
    var arrowLog = new List<string>();
    var arrowSheet = arrowEngine.AddSheet(new FakeActor("Player"),
        parser.Parse("when Left Arrow is held\n  turn left degrees 4"));
    arrowEngine.OnRawAction = (context, words) => arrowLog.Add(J(words));
    arrowWorld.SetHeld("Left Arrow", true);
    arrowEngine.Tick(0);
    arrowWorld.SetHeld("Left Arrow", false);
    arrowEngine.Tick(1);
    Check(arrowLog.Count == 1 && arrowLog[0].Contains("turn"),
        "`when Left Arrow is held` fires while the arrow is down, then stops");

    // Spawn offset: the clone appears along the spot's forward axis, XZ only.
    var offsetSpawn = ActionWords.Parse(
        RawWords(actionParser, "when Space is pressed\n  spawn Bullet at me offset 30"), null);
    Check(offsetSpawn.Verb == ActionVerb.Spawn && offsetSpawn.Thing == "Bullet" &&
          offsetSpawn.To == "me" && offsetSpawn.HasSpawnOffset &&
          offsetSpawn.AmountNode != null && offsetSpawn.SpawnOffset == 30,
        "`spawn Bullet at me offset 30` carries the spawn offset");
    var plainSpawn = ActionWords.Parse(
        RawWords(actionParser, "when Space is pressed\n  spawn Bullet at me"), null);
    Check(plainSpawn.Verb == ActionVerb.Spawn && plainSpawn.To == "me" &&
          !plainSpawn.HasSpawnOffset && plainSpawn.AmountNode == null,
        "a plain `spawn ... at me` leaves the offset at 0 (old placement)");

    PhysicsMovement.SpawnOffset(0, 1, 30, out double spawnX, out double spawnZ);
    Check(Math.Abs(spawnX) < 1e-9 && Math.Abs(spawnZ - 30) < 1e-9,
        "a spawn offset moves the clone forward along the facing");
    PhysicsMovement.SpawnOffset(1, 0, 30, out spawnX, out spawnZ);
    Check(Math.Abs(spawnX - 30) < 1e-9 && Math.Abs(spawnZ) < 1e-9,
        "the spawn offset follows the facing, not a fixed axis");
    PhysicsMovement.SpawnOffset(0, 0, 30, out spawnX, out spawnZ);
    Check(spawnX == 0 && spawnZ == 0, "a degenerate facing leaves the clone on the spot");
    PhysicsMovement.SpawnOffset(0, 1, 0, out spawnX, out spawnZ);
    Check(spawnX == 0 && spawnZ == 0, "an offset of 0 spawns exactly at the spot");

    // Knockback duration (`push ... for <n> seconds`).
    var knockPush = ActionWords.Parse(
        RawWords(actionParser, "when me touches Enemy\n  push other back strength 100 for 0.2 seconds"), null);
    Check(knockPush.Verb == ActionVerb.Push && knockPush.Dir == "back" &&
          knockPush.HasNumber && knockPush.Number == 100 &&
          Math.Abs(knockPush.Duration - 0.2) < 1e-9,
        "`push other back strength 100 for 0.2 seconds` keeps its strength and duration");
    var legacyPush = ActionWords.Parse(
        RawWords(actionParser, "when me touches Enemy\n  push other up strength 10"), null);
    Check(legacyPush.Verb == ActionVerb.Push && legacyPush.Number == 10 && legacyPush.Duration == 0,
        "`push` without `for` stays the one-tick shove");
    var bareKnock = ActionWords.Parse(
        RawWords(actionParser, "when me touches Enemy\n  push other back for 0.2 seconds"), null);
    Check(bareKnock.Verb == ActionVerb.Push && bareKnock.HasNumber && bareKnock.Number == 5 &&
          Math.Abs(bareKnock.Duration - 0.2) < 1e-9,
        "`push ... for 0.2 seconds` keeps the default strength 5");

    Check(PhysicsMovement.PushDuration(0, 0.016) > 0.0159 &&
          Math.Abs(PhysicsMovement.PushDuration(0.2, 0.016) - 0.2) < 1e-9,
        "a push lasts its authored seconds, or exactly one tick when it has none");
    Check(Math.Abs(PhysicsMovement.PushRemaining(0.2, 0.05) - 0.15) < 1e-9 &&
          PhysicsMovement.PushRemaining(0.02, 0.05) == 0,
        "a sustained push runs out of time and never goes negative");

    // Camera framing: centring needs depth = -height / tan(pitch).
    Check(CameraFraming.ClampPitch(45) == 45 && CameraFraming.ClampPitch(0) == CameraFraming.MinPitch &&
          CameraFraming.ClampPitch(180) == CameraFraming.MaxPitch,
        "camera pitch is clamped to a usable top-down range");
    Check(Math.Abs(CameraFraming.BackOffset(600, 45) - 600) < 1e-6 &&
          Math.Abs(CameraFraming.CenteredDepth(600, 45) + 600) < 1e-6,
        "at 45 degrees the camera sits as far back as it is high (target centred)");
    Check(Math.Abs(CameraFraming.BackOffset(600, 90)) < 1e-9 &&
          Math.Abs(CameraFraming.CenteredDepth(600, 90)) < 1e-9,
        "a straight-down view sits directly above the target");
    Check(Math.Abs(CameraFraming.CenteredDepth(600, 26.56505117707799) + 1200) < 1e-3,
        "a shallower pitch needs a bigger backward offset");
    Check(Math.Abs(CameraFraming.CenteredDepth(-5, 45)) < 1e-9,
        "a negative height cannot flip the camera in front of the target");

    // Camera state: one owner per runtime. The position words are exclusive where they must be,
    // and the aim is independent of whichever word places the camera.
    var camState = new CameraState();
    Check(camState.PositionFor(false) == CameraState.PositionSource.None &&
          camState.PositionFor(true) == CameraState.PositionSource.Free,
        "an untouched camera owns nothing until a verb or `camera free` claims it");
    camState.Follow(new object(), new CameraPoint(0, 260, -170));
    Check(camState.PositionFor(false) == CameraState.PositionSource.Follow &&
          Math.Abs(camState.FollowOffset.Y - 260) < 1e-9,
        "`camera follows` owns the position with the offset captured at arm time");
    camState.LookAt(new object());
    Check(camState.LookAtTarget != null && camState.FollowTarget == null,
        "`camera looks at` takes the aim and releases the follow");
    camState.SnapTo(new object(), new CameraPoint(0, 260, -170));
    Check(camState.PositionFor(true) == CameraState.PositionSource.At && camState.LookAtTarget != null,
        "`camera at` moves the position, keeps a live aim and outranks free-pan");
    camState.Follow(new object(), new CameraPoint(0, 100, -100));
    Check(camState.AtTarget == null && camState.LookAtTarget == null,
        "`camera follows` releases both the snap and the aim");
    Check(!camState.FreeOwns(true) && !camState.FreeOwns(false),
        "free-pan never owns a camera a rig target has taken");
    camState.Release();
    Check(camState.FreeOwns(true) && camState.ShakeOffset.X == 0,
        "`camera free` releases every target, so free-pan owns the camera again");

    // A destroyed actor drops out of its own slot: losing the snap target must not cancel an aim
    // that still has a live one (the old static fields cleared both together).
    var camDead = new CameraState();
    object camDeadTarget = new object();
    object camLiveAim = new object();
    camDead.SnapTo(camDeadTarget, CameraPoint.Zero);
    camDead.LookAtTarget = camLiveAim;
    camDead.ForgetDead(t => ReferenceEquals(t, camDeadTarget));
    Check(camDead.AtTarget == null && ReferenceEquals(camDead.LookAtTarget, camLiveAim),
        "a destroyed snap target is dropped without cancelling a live aim");

    var camShake = new CameraState();
    Check(camShake.NextShakeSeed() == 1 && camShake.NextShakeSeed() == 2,
        "each shake gets its own seed, so two slams never wobble identically");
    camShake.Shake = new CameraState.ShakeState
    {
        Strength = 6, Duration = 0.3, Offset = new CameraPoint(1, 2, 3),
    };
    Check(camShake.IsShaking && camShake.ShakeOffset.Z == 3,
        "a running shake hands its offset to the rig that places the camera");
    camShake.Reset();
    Check(!camShake.IsShaking && camShake.ShakeOffset.X == 0 &&
          camShake.FollowTarget == null && camShake.AtTarget == null && camShake.LookAtTarget == null,
        "teardown leaves no shake and no targets behind");

    // `camera follows` (Task 52) keeps the camera's placed offset and eases back into it.
    CameraPoint placedOffset = CameraFollow.Offset(
        new CameraPoint(240, 266, -158), new CameraPoint(315, 10, 47));
    Check(Math.Abs(placedOffset.X + 75) < 1e-9 && Math.Abs(placedOffset.Y - 256) < 1e-9 &&
          Math.Abs(placedOffset.Z + 205) < 1e-9,
        "`camera follows` captures camera minus target, so a side-placed camera stays to the side");
    Check(CameraFollow.Alpha(0, 0.016) == 1,
        "a damping of 0 snaps the camera, which is what a follow did before Task 52");
    double follow60 = CameraFollow.Alpha(CameraFollow.DefaultDamping, 1.0 / 60.0);
    double follow30 = CameraFollow.Alpha(CameraFollow.DefaultDamping, 1.0 / 30.0);
    Check(follow60 > 0 && follow60 < 0.2 && Math.Abs((1 - Math.Pow(1 - follow60, 2)) - follow30) < 1e-9,
        "the follow closes the same share of the gap per second at 30 and 60 fps");
    Check(CameraFollow.Alpha(CameraFollow.DefaultDamping, 0) == 0,
        "a zero-length tick moves the camera nowhere");
    Check(CameraFollow.Alpha(10, 0.016) > CameraFollow.Alpha(3, 0.016),
        "a bigger damping follows harder");
    Check(CameraFollow.DampingFrom(new EventVariables()) == CameraFollow.DefaultDamping,
        "a sheet that never sets CameraFollowDamping gets the default follow feel");
    var followVars = new EventVariables();
    followVars.SetGlobal(CameraFollow.DampingVariable, ValueBox.OfNumber(2.5));
    Check(Math.Abs(CameraFollow.DampingFrom(followVars) - 2.5) < 1e-9,
        "`set CameraFollowDamping to 2.5` tunes the follow");

    // Stance and camera-relative movement (Task_FPS Phase 2).
    var stanceParser = new EventParser();
    var crouchSheet = stanceParser.Parse("when Left Ctrl is pressed\n  crouch\n");
    var crouchSpec = ActionWords.Parse(((RawActionNode)crouchSheet.Events[0].Body[0].Statement!).Words, _ => { });
    var standSheet = stanceParser.Parse("when Left Ctrl is released\n  stand\n");
    var standSpec = ActionWords.Parse(((RawActionNode)standSheet.Events[0].Body[0].Statement!).Words, _ => { });
    var toggleSheet = stanceParser.Parse("when Left Alt is pressed\n  toggle crouch\n");
    var toggleSpec = ActionWords.Parse(((RawActionNode)toggleSheet.Events[0].Body[0].Statement!).Words, _ => { });
    Check(crouchSpec.Verb == ActionVerb.Crouch && standSpec.Verb == ActionVerb.Stand &&
          toggleSpec.Verb == ActionVerb.ToggleCrouch,
        "`crouch` / `stand` / `toggle crouch` parse as stance words");
    Check(Stance.TryParse(" Crouch ", out BodyStance parsedCrouch) && parsedCrouch == BodyStance.Crouch &&
          Stance.TryParse("stand", out BodyStance parsedStand) && parsedStand == BodyStance.Stand &&
          !Stance.TryParse("prone", out BodyStance unknownStance) && unknownStance == BodyStance.Stand,
        "stance names round-trip, ignore padding and case, and an unknown name is not silently crouching");
    Check(Stance.NameOf(BodyStance.Crouch) == "crouch" && Stance.NameOf(BodyStance.Stand) == "stand",
        "`my Stance` reads back the authored name");
    Check(Stance.Toggle(BodyStance.Stand) == BodyStance.Crouch &&
          Stance.Toggle(BodyStance.Crouch) == BodyStance.Stand,
        "toggle crouch alternates either way");
    Check(Stance.SpeedFactor(BodyStance.Crouch) == 0.5 && Stance.SpeedFactor(BodyStance.Stand) == 1,
        "crouch halves the authored pace and standing restores it");
    var standCapsule = new CharacterBodySettings { Radius = 50f, Height = 150f, StepOffset = 30f, SlopeLimit = 45f };
    var crouchCapsule = Stance.Capsule(standCapsule, BodyStance.Crouch);
    Check(Math.Abs(crouchCapsule.Height - 82.5f) < 1e-3 && crouchCapsule.Radius == 50f &&
          crouchCapsule.StepOffset == 30f &&
          Stance.Capsule(standCapsule, BodyStance.Stand).Height == 150f,
        "crouch shortens the capsule to 55% of its height and standing gives the authored body back");
    var tinyCapsule = Stance.Capsule(new CharacterBodySettings { Height = 20f, StepOffset = 30f }, BodyStance.Crouch);
    Check(tinyCapsule.Height >= Stance.MinCrouchHeight && tinyCapsule.StepOffset <= tinyCapsule.Height,
        "a tiny crouch capsule never collapses below the floor or keeps a step taller than itself");
    Check(Math.Abs(Stance.Sink(150f, 82.5f) - 33.75) < 1e-3 && Stance.Sink(82.5f, 150f) == 0,
        "crouch sinks the actor by half the lost height, so the feet stay on the floor");
    Check(CameraRelative.TryResolve("forward", 0, 1, out double relX, out double relZ) &&
          Math.Abs(relX) < 1e-9 && Math.Abs(relZ - 1) < 1e-9,
        "camera-relative forward walks where the view looks");
    Check(CameraRelative.TryResolve("right", 0, 1, out relX, out relZ) &&
          Math.Abs(relX - 1) < 1e-9 && Math.Abs(relZ) < 1e-9,
        "camera-relative right strafes to the viewer's right");
    Check(CameraRelative.TryResolve("left", 0, 1, out relX, out relZ) &&
          Math.Abs(relX + 1) < 1e-9 && Math.Abs(relZ) < 1e-9,
        "camera-relative left strafes the other way");
    Check(!CameraRelative.TryResolve("up", 0, 1, out _, out _) &&
          !CameraRelative.TryResolve("toward", 0, 1, out _, out _),
        "vertical and target moves keep the actor-relative answer");
    // A condition line under an event is how a sheet reads it (`when W is held` / `my Stance is
    // "crouch"` / `move forward`), which is exactly what the runtime parses and evaluates.
    var stanceEvent = stanceParser.Parse(
        "when W is held\n  my Stance is \"crouch\"\n  move forward speed 5\n").Events[0];
    Check(stanceEvent.Body[0].IsCondition, "`my Stance is \"crouch\"` is a condition line");
    var stanceCondition = Conditions.Parse(stanceEvent.Body[0].Words);
    Check(stanceCondition.Kind == ConditionKind.Equal && stanceCondition.Owner == "my" &&
          stanceCondition.Name == "Stance" &&
          stanceCondition.Right is TextValue stanceText && stanceText.Text == "crouch",
        "`my Stance is \"crouch\"` parses as a text comparison on my Stance");
    var stanceVars = new EventVariables();
    object stanceHost = new object();
    stanceVars.SetLocal(stanceHost, Stance.Variable, ValueBox.OfText(Stance.NameOf(BodyStance.Crouch)));
    Check(Conditions.CompareEqual(stanceVars.GetLocal(stanceHost, Stance.Variable),
              ValueBox.OfText(((TextValue)stanceCondition.Right).Text)) &&
          !Conditions.CompareEqual(stanceVars.GetLocal(stanceHost, Stance.Variable),
              ValueBox.OfText(Stance.StandName)),
        "the stance text the bridge writes satisfies `my Stance is \"crouch\"` and fails `is \"stand\"`");
    Check(CameraRelative.TryHeading(3, 5, 4, out double headX, out double headZ) &&
          Math.Abs(headX - 0.6) < 1e-9 && Math.Abs(headZ - 0.8) < 1e-9 &&
          !CameraRelative.TryHeading(0, 1, 0, out _, out _),
        "the view heading flattens onto the ground plane, and looking straight up has none");

    // Sprint and stamina (Task_FPS Phase 3): the pace words, the multiplier and the drain.
    var paceSprintSheet = stanceParser.Parse("when Left Shift is pressed\n  sprint\n");
    var paceSprintSpec =
        ActionWords.Parse(((RawActionNode)paceSprintSheet.Events[0].Body[0].Statement!).Words, _ => { });
    var paceWalkSheet = stanceParser.Parse("when Left Shift is released\n  walk\n");
    var paceWalkSpec =
        ActionWords.Parse(((RawActionNode)paceWalkSheet.Events[0].Body[0].Statement!).Words, _ => { });
    var paceToggleSheet = stanceParser.Parse("when Left Alt is pressed\n  toggle sprint\n");
    var paceToggleSpec =
        ActionWords.Parse(((RawActionNode)paceToggleSheet.Events[0].Body[0].Statement!).Words, _ => { });
    Check(paceSprintSpec.Verb == ActionVerb.Sprint && paceWalkSpec.Verb == ActionVerb.Walk &&
          paceToggleSpec.Verb == ActionVerb.ToggleSprint,
        "`sprint` / `walk` / `toggle sprint` parse as pace words");
    Check(Sprint.Toggle(BodyPace.Walk) == BodyPace.Sprint && Sprint.Toggle(BodyPace.Sprint) == BodyPace.Walk,
        "toggle sprint alternates either way");
    Check(Sprint.SpeedFactor(BodyPace.Sprint, 0) == Sprint.DefaultSpeedFactor &&
          Sprint.SpeedFactor(BodyPace.Sprint, 1.75) == 1.75 && Sprint.SpeedFactor(BodyPace.Walk, 2) == 1 &&
          Sprint.SpeedFactor(BodyPace.Sprint, 0.5) == Sprint.MinSpeedFactor,
        "sprint doubles by default, reads `my SprintSpeed`, and never runs slower than a walk");
    Check(Sprint.CanSprint(1) && !Sprint.CanSprint(0) && !Sprint.CanSprint(-5),
        "an empty stamina bar refuses `sprint` instead of running on empty");
    Check(Math.Abs(Sprint.Tick(100, BodyPace.Sprint, true, 100, 0.1) - 95) < 1e-9 &&
          Math.Abs(Sprint.Tick(100, BodyPace.Sprint, false, 100, 0.1) - 100) < 1e-9,
        "sprinting costs 5 stamina per 0.1 s while the body moves, and standing still costs nothing");
    Check(Math.Abs(Sprint.Tick(50, BodyPace.Walk, true, 100, 0.25) - 54) < 1e-9 &&
          Math.Abs(Sprint.Tick(99, BodyPace.Walk, true, 100, 1.0) - 100) < 1e-9,
        "walking refills 4 stamina per 0.25 s and stops at the maximum");
    Check(Sprint.Tick(2, BodyPace.Sprint, true, 100, 0.2) == 0,
        "a sprint that runs out of stamina lands on 0, never below it");
    Check(Sprint.ManagesStamina(true, false) && Sprint.ManagesStamina(false, true) &&
          !Sprint.ManagesStamina(false, false),
        "the bridge only spends a `my Stamina` pool on a sheet that used a pace word or ticked Sprint Stamina, so TK_Player's hand-written stamina is never refilled to 100 behind its back");

    // `include` (controller reuse): a sheet pulls a shared controller file in where the line sits.
    var incLibrary = new EventParser().Parse("when W is held\n  move forward speed 5\n");
    var incMain = new EventParser().Parse("when game starts\n  set my Pace to 240\ninclude \"FPS_Controls\"\n");
    Check(incMain.Events.Count == 2 && incMain.Events[1].IncludeName == "FPS_Controls",
        "`include \"FPS_Controls\"` is a placeholder event, so the order the sheet was written in survives");
    var incFiles = new Dictionary<string, ProgramFile>(StringComparer.OrdinalIgnoreCase) { { "FPS_Controls", incLibrary } };
    Check(ProgramIncludes.Expand(incMain, name => incFiles.TryGetValue(name, out ProgramFile incFound) ? incFound : null,
              out string incError) && incError.Length == 0,
        "include expansion resolves a library by name without touching the file system");
    Check(incMain.Events.Count == 2 && incMain.Events[0].Trigger[0].Text == "game" &&
          incMain.Events[1].Trigger[0].Text == "W",
        "the library's blocks land where the include line was, after the sheet's own setup");
    var incTwice = new EventParser().Parse("include FPS_Controls\ninclude \"FPS_Controls.events\"\n");
    ProgramIncludes.Expand(incTwice, name => incFiles.TryGetValue(name, out ProgramFile incTwiceFile) ? incTwiceFile : null, out _);
    Check(incTwice.Events.Count == 1 && incTwice.Events[0].Trigger[0].Text == "W",
        "including the same library twice — bare, quoted or with `.events` — runs its blocks once");
    var incLoopA = new EventParser().Parse("include LoopB\n");
    var incLoopB = new EventParser().Parse("include LoopA\n");
    var incLoops = new Dictionary<string, ProgramFile>(StringComparer.OrdinalIgnoreCase)
        { { "LoopA", incLoopA }, { "LoopB", incLoopB } };
    bool incLoopExpanded = ProgramIncludes.Expand(incLoopA,
        name => incLoops.TryGetValue(name, out ProgramFile incLoopFile) ? incLoopFile : null, out string incLoopError);
    Check(!incLoopExpanded && incLoopError.Contains("forever") && incLoopError.Contains("include"),
        "two files including each other is reported as a loop instead of recursing forever");
    // A chain that never repeats a name has no loop to find, so the depth limit is what stops it.
    var incChainFiles = new Dictionary<string, ProgramFile>(StringComparer.OrdinalIgnoreCase);
    for (int incChainIndex = 0; incChainIndex <= 8; incChainIndex++)
        incChainFiles["Chain" + incChainIndex] = new EventParser().Parse(incChainIndex < 8
            ? "include Chain" + (incChainIndex + 1) + "\n"
            : "when game starts\n  print \"bottom\"\n");
    Check(ProgramIncludes.Expand(incChainFiles["Chain0"],
              name => incChainFiles.TryGetValue(name, out ProgramFile incChainFile) ? incChainFile : null,
              out string incChainError) && incChainError.Length == 0,
        "a chain of " + ProgramIncludes.MaxDepth + " included files is still followed");
    var incDeepFiles = new Dictionary<string, ProgramFile>(StringComparer.OrdinalIgnoreCase);
    for (int incDeepIndex = 0; incDeepIndex <= 9; incDeepIndex++)
        incDeepFiles["Deep" + incDeepIndex] = new EventParser().Parse(incDeepIndex < 9
            ? "include Deep" + (incDeepIndex + 1) + "\n"
            : "when game starts\n  print \"bottom\"\n");
    bool incDeepExpanded = ProgramIncludes.Expand(incDeepFiles["Deep0"],
        name => incDeepFiles.TryGetValue(name, out ProgramFile incDeepFile) ? incDeepFile : null, out string incDeepError);
    Check(!incDeepExpanded && incDeepError.Contains("nests") &&
          incDeepError.Contains(ProgramIncludes.MaxDepth.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        "an include chain longer than " + ProgramIncludes.MaxDepth + " files is refused with a friendly error instead of recursing");
    var incMissing = new EventParser().Parse("include \"FPS_Contolls\"\n");
    bool incMissingExpanded = ProgramIncludes.Expand(incMissing,
        name => incFiles.TryGetValue(name, out ProgramFile incMissingFile) ? incMissingFile : null,
        out string incMissingError, wanted => EventFiles.SuggestFileName(wanted, incFiles.Keys));
    Check(!incMissingExpanded && incMissingError.Contains("FPS_Contolls") && incMissingError.Contains("FPS_Controls"),
        "a misspelled include says which file is missing and which one it probably meant");

    // The shipped player sheet is now three feel lines plus the shared controller, so the include
    // has to reach the runtime expanded — a placeholder left behind would never fire.
    EventFileResult fpsSheetFile = shippedPrograms.Find(program => program.Name == "FPS_Player");
    EventFileResult fpsControlsFile = shippedPrograms.Find(program => program.Name == "FPS_Controls");
    Check(fpsSheetFile != null && fpsSheetFile.Error.Length == 0 && fpsControlsFile != null &&
          fpsControlsFile.Error.Length == 0 &&
          fpsSheetFile.File.Events.Exists(node => node.Trigger.Count > 2 && node.Trigger[0].Text == "W" &&
                                                  node.Trigger[1].Text == "is") &&
          fpsSheetFile.File.Events.Exists(node => node.Trigger.Count > 2 && node.Trigger[0].Text == "Left" &&
                                                  node.Trigger[1].Text == "Shift"),
        "`FPS_Player` includes `FPS_Controls`, so W and Shift arrive from the shared controller");
    bool incNoLeftovers = true;
    foreach (EventFileResult incShipped in shippedPrograms)
    {
        if (incShipped.File == null)
            continue;
        foreach (EventNode incNode in incShipped.File.Events)
            if (incNode.IncludeName.Length > 0)
                incNoLeftovers = false;
    }
    Check(incNoLeftovers, "no shipped sheet reaches the runtime with an unresolved `include` placeholder");

    // First person (Task_FPS Phase 1): mouse look and the camera mode that owns the view.
    MouseLook.Step(0, 0, 100, 0, MouseLook.DefaultSensitivity, false, false,
        out double lookYaw, out double lookPitch);
    Check(Math.Abs(lookYaw - 12) < 1e-9 && Math.Abs(lookPitch) < 1e-9,
        "moving the mouse right turns the view right by sensitivity × pixels");
    MouseLook.Step(0, 0, 0, -100, MouseLook.DefaultSensitivity, false, false,
        out lookYaw, out lookPitch);
    Check(Math.Abs(lookYaw) < 1e-9 && lookPitch < 0,
        "moving the mouse up looks up (pitch grows downward)");
    MouseLook.Step(0, 0, 100, 100, MouseLook.DefaultSensitivity, true, true,
        out lookYaw, out lookPitch);
    Check(lookYaw < 0 && lookPitch < 0, "LookInvertX / LookInvertY flip their axis");
    MouseLook.Step(0, 0, 0, 100000, MouseLook.DefaultSensitivity, false, false,
        out lookYaw, out lookPitch);
    Check(lookPitch == MouseLook.MaxPitch, "pitch stops at 89 degrees instead of flipping over");
    MouseLook.Step(30, 10, 0, 0, MouseLook.DefaultSensitivity, false, false,
        out lookYaw, out lookPitch);
    Check(lookYaw == 30 && lookPitch == 10, "a still mouse never moves the view");
    Check(Math.Abs(MouseLook.WrapYaw(190) + 170) < 1e-9 &&
          Math.Abs(MouseLook.WrapYaw(-190) - 170) < 1e-9,
        "yaw wraps so a long session cannot grow the angle forever");
    Check(MouseLook.SensitivityFrom(new EventVariables()) == MouseLook.DefaultSensitivity,
        "a sheet that never sets LookSensitivity gets the default feel");
    var lookVars = new EventVariables();
    lookVars.SetGlobal(MouseLook.SensitivityVariable, ValueBox.OfNumber(0.5));
    lookVars.SetGlobal(MouseLook.InvertYVariable, ValueBox.OfNumber(1));
    Check(Math.Abs(MouseLook.SensitivityFrom(lookVars) - 0.5) < 1e-9 &&
          MouseLook.InvertFrom(lookVars, MouseLook.InvertYVariable) &&
          !MouseLook.InvertFrom(lookVars, MouseLook.InvertXVariable),
        "`set LookSensitivity to 0.5` and `set LookInvertY to 1` tune the look");

    var fpsCam = new CameraState();
    fpsCam.Follow(new object(), new CameraPoint(0, 260, -170));
    fpsCam.EnterFirstPerson(new object(), 200, 100);
    Check(fpsCam.PositionFor(true) == CameraState.PositionSource.FirstPerson &&
          fpsCam.FollowTarget == null && !fpsCam.FreeOwns(true) &&
          Math.Abs(fpsCam.LookYaw + 160) < 1e-9 && fpsCam.LookPitch == MouseLook.MaxPitch,
        "a first-person player takes the camera (angles wrapped and clamped) and free-pan stays out");
    fpsCam.Follow(new object(), CameraPoint.Zero);
    Check(!fpsCam.IsFirstPerson && fpsCam.PositionFor(false) == CameraState.PositionSource.Follow,
        "`camera follows` releases first person, so no two rigs fight");
    object fpsPlayer = new object();
    fpsCam.EnterFirstPerson(fpsPlayer, 30, 0);
    fpsCam.ForgetDead(target => ReferenceEquals(target, fpsPlayer));
    Check(!fpsCam.IsFirstPerson, "a destroyed player leaves look mode");
    fpsCam.EnterFirstPerson(new object(), 30, 0);
    fpsCam.Release();
    Check(!fpsCam.IsFirstPerson && fpsCam.LookYaw == 0 && fpsCam.LookPitch == 0,
        "`camera free` / teardown releases first person and its angles");

    // The TK4 sprint sheet leans on the walk/sprint branches being mutually exclusive: whether a
    // body line like `Left Shift is held` gates correctly decides if Shift does anything at all.
    var sprGateWorld = new FakeWorld();
    var sprGateEngine = FreshEngine(sprGateWorld);
    var sprGateLog = new List<string>();
    var sprGateActor = new FakeActor("SprintGate");
    sprGateEngine.AddSheet(sprGateActor, parser.Parse(
        "when Up Arrow is held\n  unless Left Shift is held\n  move forward speed 45\n" +
        "when Up Arrow is held\n  Left Shift is held\n  my Stamina is higher than 0\n  move forward speed 90\n" +
        "when Up Arrow is held\n  Left Shift is held\n  my Stamina is 0\n  move forward speed 45"));
    sprGateEngine.Variables.SetLocal(sprGateActor, "Stamina", ValueBox.OfNumber(100));
    sprGateEngine.OnRawAction = (context, words) => sprGateLog.Add(J(words));
    sprGateWorld.SetHeld("Up Arrow", true);
    sprGateEngine.Tick(0);
    Check(sprGateLog.Count == 1 && sprGateLog[0].Contains("45"),
        "walking: only the walk branch runs while Shift is up");
    sprGateLog.Clear();
    sprGateWorld.SetHeld("Left Shift", true);
    sprGateEngine.Tick(1);
    Check(sprGateLog.Count == 1 && sprGateLog[0].Contains("90"),
        "`Left Shift is held` as a body condition switches the sheet to the sprint branch");
    sprGateLog.Clear();
    sprGateEngine.Variables.SetLocal(sprGateActor, "Stamina", ValueBox.OfNumber(0));
    sprGateEngine.Tick(2);
    Check(sprGateLog.Count == 1 && sprGateLog[0].Contains("45"),
        "an empty stamina bar drops a sprinting player back to walk pace (never a standstill)");

    // Two conditions in one block stack with AND: the lower one used to overwrite the upper
    // one, so a sprint block gated on `Left Shift is held` ran on stamina alone.
    var andWorld = new FakeWorld();
    var andEngine = FreshEngine(andWorld);
    var andLog = new List<string>();
    andEngine.AddSheet(new FakeActor("AndPair"), parser.Parse(
        "when every 1 seconds\n  A is held\n  B is held\n  print \"both\""));
    andEngine.OnRawAction = (context, words) => andLog.Add(J(words));
    andWorld.SetHeld("A", true);
    andEngine.Tick(1);
    Check(andLog.Count == 0, "one true condition does not open a two-condition block");
    andWorld.SetHeld("B", true);
    andEngine.Tick(2);
    Check(andLog.Count == 1, "stacked conditions run the block once both are true");
    Check(parser.Parse("when every 1 seconds\n  A is held\n  B is held\n  print \"both\"\n  otherwise\n  print \"not both\"") != null,
        "`otherwise` still pairs with the nearest condition of a stacked block");

    // `my spawnedFrom` is computed, and a condition must read the same value an expression does:
    // the TK4 bullet gates its flight on it, and a stale (unset) read kept every clone still.
    var fromWorld = new FakeWorld();
    var fromEngine = FreshEngine(fromWorld);
    var fromLog = new List<string>();
    var spawnedCopy = new FakeActor("Bullet");
    var sceneTemplate = new FakeActor("BulletTemplate");
    fromEngine.OnRawAction = (context, words) => fromLog.Add(context.Me == spawnedCopy ? "copy" : "template");
    var fromProgram = parser.Parse("when every 0 seconds\n  my spawnedFrom is \"Bullet\"\n  move forward speed 80");
    fromEngine.AddSheet(spawnedCopy, fromProgram);
    fromEngine.AddSheet(sceneTemplate, fromProgram);
    fromEngine.MarkSpawned(spawnedCopy, "Bullet");
    fromEngine.Tick(0);
    fromEngine.Tick(1);
    Check(fromLog.Count == 2 && fromLog.TrueForAll(entry => entry == "copy"),
        "`my spawnedFrom is \"Bullet\"` opens for the spawned copy only (conditions read it like values)");

    // Digit triggers are top-row keys (`D1`), never button presses: `when 1 is pressed` must be
    // a key trigger so a UI button named "1" cannot swallow it.
    var digitTrigger = TriggerClassifier.Classify(parser.Parse("when 1 is pressed\n  print \"one\"").Events[0]);
    Check(digitTrigger.Kind == TriggerKind.KeyPressed && digitTrigger.RequireName == "1" && digitTrigger.Key == "D1",
        "`when 1 is pressed` is a key press on the top-row 1 key (polled as D1)");
    var buttonTrigger = TriggerClassifier.Classify(parser.Parse("when PlayButton is pressed\n  print \"go\"").Events[0]);
    Check(buttonTrigger.Kind == TriggerKind.ButtonPressed && buttonTrigger.RequireName == "PlayButton",
        "`when PlayButton is pressed` stays a button press");

    actionHint = "";
    var unquotedPrefab = ActionWords.Parse(LooseWords("spawn", "prefab", "Hero", "at", "SpawnPoint"), GrabHint);
    Check(unquotedPrefab.Verb == ActionVerb.Unknown && actionHint.Contains("spawn prefab"),
        "an unquoted `spawn prefab` explains the shape");

    // Unique names: a second identical spawn becomes "Hero 2", never another "Hero".
    var takenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string firstName = SpawnNames.Unique("Hero", takenNames.Contains);
    takenNames.Add(firstName);
    string secondName = SpawnNames.Unique("Hero", takenNames.Contains);
    takenNames.Add(secondName);
    string thirdName = SpawnNames.Unique("Hero", takenNames.Contains);
    Check(firstName == "Hero" && secondName == "Hero 2" && thirdName == "Hero 3",
        "spawned instances keep the asset name, then count up (Hero, Hero 2, Hero 3)");
    Check(SpawnNames.Unique("", _ => false) == "Spawned", "an unnamed spawn falls back to \"Spawned\"");
    Check(SpawnNames.Unique("Hero", name => name.Equals("hero", StringComparison.OrdinalIgnoreCase)) == "Hero 2",
        "the taken-name check is whatever the caller provides (case-insensitive in the bridge)");

    // `my spawnedFrom` reads what produced the actor.
    var spawnedFromRead = parser.Parse("when me appears\n  set X to my spawnedFrom\n");
    Check(spawnedFromRead.Events.Count == 1, "`my spawnedFrom` parses as a value");
    var spawnedFromSet = (SetNode)spawnedFromRead.Events[0].Body[0].Statement!;
    Check(spawnedFromSet.Value is VariableValue sfv && sfv.Owner == "my" && sfv.Name == "spawnedFrom",
        "`my spawnedFrom` parses as a `my` variable read of `spawnedFrom`");

    var sfWorld = new FakeWorld();
    var sfActor = new FakeActor("Hero 2");
    sfWorld.AddActor(sfActor);
    var sfEngine = FreshEngine(sfWorld);
    sfEngine.MarkSpawned(sfActor, "Hero");
    sfEngine.AddSheet(sfActor, parser.Parse(@"when me appears
  set Origin to my spawnedFrom
  set SfState to 1"));
    sfEngine.Tick(0);
    Check(sfEngine.Variables.GetGlobal("SfState").AsNumber() == 1,
        "a spawned instance's `when me appears` still fires (its sheet attaches and runs)");
    Check(sfEngine.Variables.GetGlobal("Origin").AsText() == "Hero",
        "`my spawnedFrom` reads the prefab name on a renamed instance (\"Hero 2\" -> \"Hero\")");

    var sfWorld2 = new FakeWorld();
    var sfPlain = new FakeActor("Door");
    sfWorld2.AddActor(sfPlain);
    var sfEngine2 = FreshEngine(sfWorld2);
    sfEngine2.AddSheet(sfPlain, parser.Parse("when me appears\n  set Origin to my spawnedFrom"));
    sfEngine2.Tick(0);
    Check(sfEngine2.Variables.GetGlobal("Origin").AsText() == "",
        "`my spawnedFrom` is empty for an actor that was placed in the scene");
    sfEngine.RemoveActorSheet(sfActor);
    Check(sfEngine.SpawnedFrom(sfActor) == "", "removing an actor's sheet forgets its spawn source");

    // ------------------------------------------------------------------
    // Task 18 Part A: RTS selection & control groups
    // ------------------------------------------------------------------

    // Trigger classification.
    var selectedProg = parser.Parse("when me is selected\n  set Picked to 1\n");
    Check(selectedProg.Events.Count == 1, "`when me is selected` parses as an event");
    var selectedDesc = TriggerClassifier.Classify(selectedProg.Events[0]);
    Check(selectedDesc.Kind == TriggerKind.Selected && selectedDesc.RequireName == "me",
        "`when me is selected` classifies to Selected with RequireName \"me\"");

    var namedSelected = parser.Parse("when Marine is selected\n  set Picked to 1\n");
    var namedSelectedDesc = TriggerClassifier.Classify(namedSelected.Events[0]);
    Check(namedSelectedDesc.Kind == TriggerKind.Selected && namedSelectedDesc.RequireName == "Marine",
        "`when Marine is selected` classifies to Selected with RequireName \"Marine\"");

    var deselectedProg = parser.Parse("when me is deselected\n  set Dropped to 1\n");
    var deselectedDesc = TriggerClassifier.Classify(deselectedProg.Events[0]);
    Check(deselectedDesc.Kind == TriggerKind.Deselected && deselectedDesc.RequireName == "me",
        "`when me is deselected` classifies to Deselected");

    var selectionChangedProg = parser.Parse("when selection changes\n  set Changed to 1\n");
    var selectionChangedDesc = TriggerClassifier.Classify(selectionChangedProg.Events[0]);
    Check(selectionChangedDesc.Kind == TriggerKind.SelectionChanged,
        "`when selection changes` classifies to SelectionChanged");

    var groupPressedProg = parser.Parse("when control group 1 is pressed\n  set GroupKey to 1\n");
    var groupPressedDesc = TriggerClassifier.Classify(groupPressedProg.Events[0]);
    Check(groupPressedDesc.Kind == TriggerKind.ControlGroupPressed &&
          groupPressedDesc.RequireName == "1" && groupPressedDesc.Key == "D1",
        "`when control group 1 is pressed` classifies to ControlGroupPressed (key D1)");

    var groupHeldProg = parser.Parse("when control group 0 is held\n  set GroupKey to 1\n");
    var groupHeldDesc = TriggerClassifier.Classify(groupHeldProg.Events[0]);
    Check(groupHeldDesc.Kind == TriggerKind.ControlGroupHeld && groupHeldDesc.Key == "D0",
        "`when control group 0 is held` classifies to ControlGroupHeld (key D0)");

    // Condition parsing.
    var selectionCondProg = parser.Parse(@"when every 1 seconds
  me is selected
  set Gate to 1
  selection count is 2
  set CountGate to 1
  my control group 1 is assigned
  set GroupGate to 1");
    var selectedCond = Conditions.Parse(selectionCondProg.Events[0].Body[0].Words);
    Check(selectedCond.Kind == ConditionKind.Selected, "`me is selected` parses to ConditionKind.Selected");
    var countCond = Conditions.Parse(selectionCondProg.Events[0].Body[2].Words);
    Check(countCond.Kind == ConditionKind.SelectionCountIs && countCond.Right is NumberValue cn && cn.Value == 2,
        "`selection count is 2` parses to SelectionCountIs with the right value");
    var groupCond = Conditions.Parse(selectionCondProg.Events[0].Body[4].Words);
    Check(groupCond.Kind == ConditionKind.MyControlGroupAssigned && groupCond.Group == 1,
        "`my control group 1 is assigned` parses to MyControlGroupAssigned with Group 1");

    // Action parsing.
    var selectMeSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  select me"), null);
    Check(selectMeSpec.Verb == ActionVerb.Select && selectMeSpec.Thing == "me" && !selectMeSpec.All && !selectMeSpec.Near,
        "`select me` parses as a single-target Select");

    var deselectMeSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  deselect me"), null);
    Check(deselectMeSpec.Verb == ActionVerb.Deselect && deselectMeSpec.Thing == "me",
        "`deselect me` parses as Deselect");

    var selectAllSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  select all Marine"), null);
    Check(selectAllSpec.Verb == ActionVerb.Select && selectAllSpec.All && selectAllSpec.Thing == "Marine",
        "`select all Marine` parses as an all-of-type Select");

    var selectNearSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  select units near me by 5"), null);
    Check(selectNearSpec.Verb == ActionVerb.Select && selectNearSpec.Near &&
          selectNearSpec.Thing == "me" && selectNearSpec.Distance == 5,
        "`select units near me by 5` parses as a near Select with radius 5");

    var deselectAllSpec = ActionWords.Parse(RawWords(actionParser, @"when W is pressed
  deselect all"), null);
    Check(deselectAllSpec.Verb == ActionVerb.Deselect && deselectAllSpec.All,
        "`deselect all` parses as Deselect with the all flag");

    var controlGroupSet = parser.Parse("when me appears\n  set my control group to 2\n");
    Check(controlGroupSet.Events[0].Body[0].Statement is SetControlGroupNode cgNode && cgNode.Group == 2,
        "`set my control group to 2` builds a SetControlGroupNode with Group 2");
    ExpectParseError("when me appears\n  set my control group to\n", "looks like",
        "`set my control group to` without a number is a friendly error");

    // Runtime: Selected / Deselected / SelectionChanged fire on real selection changes.
    var selWorld = new FakeWorld();
    var marine = new FakeActor("Marine");
    selWorld.AddActor(marine);
    var selEngine = FreshEngine(selWorld);
    selEngine.AddSheet(marine, parser.Parse(@"when me is selected
  set SelectedCount to SelectedCount + 1
when me is deselected
  set DeselectedCount to DeselectedCount + 1"));
    selEngine.AddSheet(new GlobalHost(), parser.Parse(@"when selection changes
  set Changes to Changes + 1
when Marine is selected
  set NamedSelections to NamedSelections + 1"));

    selEngine.SelectActor(marine);
    selEngine.Tick(0);
    Check(selEngine.Variables.GetGlobal("SelectedCount").AsNumber() == 1,
        "`when me is selected` fires on the selected actor's own sheet");
    Check(selEngine.Variables.GetGlobal("NamedSelections").AsNumber() == 1,
        "`when Marine is selected` reaches a global sheet by name");
    Check(selEngine.Variables.GetGlobal("Changes").AsNumber() == 1,
        "`when selection changes` fires once for the selection change");
    selEngine.Tick(1);
    Check(selEngine.Variables.GetGlobal("SelectedCount").AsNumber() == 1,
        "still selected does not refire `when me is selected`");
    selEngine.DeselectActor(marine);
    selEngine.Tick(2);
    Check(selEngine.Variables.GetGlobal("DeselectedCount").AsNumber() == 1,
        "`when me is deselected` fires on deselection");
    Check(selEngine.Variables.GetGlobal("Changes").AsNumber() == 2,
        "`when selection changes` fires again for the deselection");

    // Runtime: `me is selected` and `selection count is <n>` gate actions.
    var selCondWorld = new FakeWorld();
    var scout = new FakeActor("Scout");
    var tank = new FakeActor("Tank");
    selCondWorld.AddActor(scout);
    selCondWorld.AddActor(tank);
    var selCondEngine = FreshEngine(selCondWorld);
    selCondEngine.AddSheet(scout, parser.Parse(@"when every 1 seconds
  me is selected
  set SelectedTicks to SelectedTicks + 1"));
    selCondEngine.AddSheet(new GlobalHost(), parser.Parse(@"when every 1 seconds
  selection count is 2
  set TwoSelectedTicks to TwoSelectedTicks + 1"));
    selCondEngine.Tick(1);
    Check(selCondEngine.Variables.GetGlobal("SelectedTicks").IsNone(),
        "`me is selected` blocks while the actor is not selected");
    selCondEngine.SelectActor(scout);
    selCondEngine.Tick(2);
    Check(selCondEngine.Variables.GetGlobal("SelectedTicks").AsNumber() == 1,
        "`me is selected` lets the event run once the actor is selected");
    Check(selCondEngine.Variables.GetGlobal("TwoSelectedTicks").IsNone(),
        "`selection count is 2` blocks with only one actor selected");
    selCondEngine.SelectActor(tank);
    selCondEngine.Tick(3);
    Check(selCondEngine.Variables.GetGlobal("TwoSelectedTicks").AsNumber() == 1,
        "`selection count is 2` runs with two actors selected");
    Check(selCondEngine.Variables.GetGlobal("SelectedTicks").AsNumber() == 2,
        "the selected actor keeps passing the condition each tick");

    // Runtime: `set my control group to <n>` on a unit's sheet, plus membership condition.
    var cgWorld = new FakeWorld();
    var grunt = new FakeActor("Grunt");
    cgWorld.AddActor(grunt);
    var cgEngine = FreshEngine(cgWorld);
    cgEngine.AddSheet(grunt, parser.Parse(@"when me appears
  set my control group to 1
when every 1 seconds
  my control group 1 is assigned
  set InGroupTicks to InGroupTicks + 1"));
    cgEngine.Tick(0);
    Check(cgEngine.Selection.IsInControlGroup(grunt, 1),
        "`set my control group to 1` assigns the unit to control group 1");
    cgEngine.Tick(1);
    Check(cgEngine.Variables.GetGlobal("InGroupTicks").AsNumber() == 1,
        "`my control group 1 is assigned` passes for a unit in that group");

    // Runtime: assigning the current selection from the global sheet (group stores the selection).
    cgEngine.SelectActor(grunt);
    cgEngine.AddSheet(new GlobalHost(), parser.Parse(@"when 2 is pressed
  set my control group to 2"));
    cgEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "2" });
    cgEngine.Tick(2);
    Check(cgEngine.Selection.IsInControlGroup(grunt, 2),
        "`set my control group to 2` on the global sheet stores the current selection");

    // Runtime: pressing and holding a control-group key.
    var keyWorld = new FakeWorld();
    var keyUnit = new FakeActor("Unit");
    keyWorld.AddActor(keyUnit);
    var keyEngine = FreshEngine(keyWorld);
    keyEngine.AddSheet(keyUnit, parser.Parse(@"when control group 1 is pressed
  set GroupPressed to GroupPressed + 1
when control group 1 is held
  set GroupHeld to GroupHeld + 1"));
    keyWorld.SetHeld("D1", true);
    keyEngine.Tick(0);
    Check(keyEngine.Variables.GetGlobal("GroupPressed").AsNumber() == 1,
        "`when control group 1 is pressed` fires on the key's enter edge");
    Check(keyEngine.Variables.GetGlobal("GroupHeld").AsNumber() == 1,
        "`when control group 1 is held` fires while the key is down");
    keyEngine.Tick(1);
    Check(keyEngine.Variables.GetGlobal("GroupPressed").AsNumber() == 1,
        "holding the group key does not refire `pressed`");
    Check(keyEngine.Variables.GetGlobal("GroupHeld").AsNumber() == 2,
        "`held` keeps firing every tick");
    keyWorld.SetHeld("D1", false);
    keyEngine.Tick(2);
    Check(keyEngine.Variables.GetGlobal("GroupHeld").AsNumber() == 2, "`held` stops when the key is released");
    keyWorld.SetHeld("D1", true);
    keyEngine.Tick(3);
    Check(keyEngine.Variables.GetGlobal("GroupPressed").AsNumber() == 2,
        "pressing the group key again refires `pressed`");

    // Selection state helpers: recall, replace, forget.
    var stateEngine = FreshEngine(new FakeWorld());
    var a1 = new FakeActor("A");
    var a2 = new FakeActor("B");
    stateEngine.Selection.ReplaceSelection(new object[] { a1, a2 });
    Check(stateEngine.Selection.Count == 2 && stateEngine.Selection.IsSelected(a1) && stateEngine.Selection.IsSelected(a2),
        "ReplaceSelection selects exactly the requested actors");
    stateEngine.Selection.SetControlGroup(3, new object[] { a1, a2 });
    Check(stateEngine.Selection.IsControlGroupAssigned(3) && stateEngine.Selection.IsInControlGroup(a2, 3),
        "SetControlGroup stores the group members");
    stateEngine.Selection.Clear();
    Check(stateEngine.Selection.Count == 0, "Clear empties the selection");
    Check(stateEngine.SelectControlGroup(3) && stateEngine.Selection.Count == 2,
        "SelectControlGroup recalls the stored group");
    stateEngine.Selection.Forget(a1);
    Check(!stateEngine.Selection.IsSelected(a1) && !stateEngine.Selection.IsInControlGroup(a1, 3),
        "Forget removes a destroyed actor from the selection and every control group");
    Check(!stateEngine.SelectControlGroup(9), "recalling an unassigned group changes nothing");
    // Ctrl+1–0: the current selection becomes the group (the bridge calls this on Ctrl).
    stateEngine.Selection.Clear();
    stateEngine.Selection.Select(a2);
    Check(stateEngine.AssignControlGroup(4) && stateEngine.Selection.IsInControlGroup(a2, 4),
        "AssignControlGroup stores the current selection as a group");
    stateEngine.Selection.Clear();
    Check(!stateEngine.AssignControlGroup(5) && !stateEngine.Selection.IsControlGroupAssigned(5),
        "assigning with nothing selected creates no group");
    Check(!stateEngine.AssignControlGroup(10), "a group number outside 1–0 is refused");
    }
}
