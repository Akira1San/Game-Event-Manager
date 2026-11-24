using Game;
using System.Text;
using System.Text.Json;

// Fog of war, per-unit health and the extended world queries.
partial class Program
{
    static void RunRtsStatusTests()
    {
// ------------------------------------------------------------------
// Task 18 Part F: fog of war & visibility
// ------------------------------------------------------------------

// Trigger classification.
var areaRevealedDesc = TriggerClassifier.Classify(parser.Parse(
    "when area becomes revealed\n  set Seen to 1\n").Events[0]);
Check(areaRevealedDesc.Kind == TriggerKind.AreaRevealed,
      "`when area becomes revealed` classifies to AreaRevealed");

var areaHiddenDesc = TriggerClassifier.Classify(parser.Parse(
    "when area becomes hidden\n  set Lost to 1\n").Events[0]);
Check(areaHiddenDesc.Kind == TriggerKind.AreaHidden,
      "`when area becomes hidden` classifies to AreaHidden");

var entersFogDesc = TriggerClassifier.Classify(parser.Parse(
    "when Marine enters fog\n  set Fogged to 1\n").Events[0]);
Check(entersFogDesc.Kind == TriggerKind.EntersFog && entersFogDesc.RequireName == "Marine",
      "`when Marine enters fog` classifies to EntersFog and keeps the unit name");

var meEntersFogDesc = TriggerClassifier.Classify(parser.Parse(
    "when me enters fog\n  set Fogged to 1\n").Events[0]);
Check(meEntersFogDesc.Kind == TriggerKind.EntersFog && meEntersFogDesc.RequireName == "me",
      "`when me enters fog` listens on the acting unit");

// Action parsing.
var fogProg = parser.Parse(@"when game starts
  reveal area around me by 200
  hide area around me by 50
  set visibility to 300");
var revealSpec = ActionWords.Parse(((RawActionNode)fogProg.Events[0].Body[0].Statement).Words, null);
Check(revealSpec.Verb == ActionVerb.RevealArea && revealSpec.Number == 200,
      "`reveal area around me by 200` parses to RevealArea");
var hideAreaSpec = ActionWords.Parse(((RawActionNode)fogProg.Events[0].Body[1].Statement).Words, null);
Check(hideAreaSpec.Verb == ActionVerb.HideArea && hideAreaSpec.Number == 50,
      "`hide area around me by 50` parses to HideArea");
var visibilitySpec = ActionWords.Parse(((RawActionNode)fogProg.Events[0].Body[2].Statement).Words, null);
Check(visibilitySpec.Verb == ActionVerb.SetVisibility && visibilitySpec.Number == 300,
      "`set visibility to 300` parses to SetVisibility");

// Condition parsing.
var visibleToEnemyCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me is visible to enemy").Events[0].Body[0].Words);
Check(visibleToEnemyCondition.Kind == ConditionKind.IsVisibleToEnemy,
      "`me is visible to enemy` parses to IsVisibleToEnemy");
var hiddenCondition = Conditions.Parse(
    parser.Parse("when every 1 seconds\n  me is hidden").Events[0].Body[0].Words);
Check(hiddenCondition.Kind == ConditionKind.IsHidden,
      "`me is hidden` parses to IsHidden");

// Fog grid: vision, explored memory, and explicit reveal/hide.
var fog = new FogOfWarManager { CellSize = 10 };
var fogScout = new FakeActor("Scout");
var fogRaider = new FakeActor("Raider");
fog.SetActor(fogScout, 0, 0, 0, 25);
fog.SetActor(fogRaider, 1, 15, 0, 0);
fog.Tick(null);
Check(fog.IsVisibleTo(0, fogRaider),
      "an enemy inside a scout's vision is visible");
Check(fog.IsVisibleToEnemy(fogRaider) && !fog.IsHidden(fogRaider),
      "`me is visible to enemy` is true while the enemy sits in vision");
fog.SetActor(fogScout, 0, 500, 500, 25);
fog.Tick(null);
Check(!fog.IsVisibleTo(0, fogRaider),
      "moving vision away hides the enemy");
Check(fog.IsHidden(fogRaider),
      "`me is hidden` is true outside enemy vision");
Check(fog.IsExplored(0, 15, 0) && fog.StateAt(0, 15, 0) == FogState.Explored,
      "cells seen once stay explored after vision leaves");
fog.HideArea(0, 15, 0, 5);
Check(fog.StateAt(0, 15, 0) == FogState.Unexplored,
      "`hide area` reverts explored cells to unexplored");
fog.RevealArea(0, 15, 0, 5);
Check(fog.StateAt(0, 15, 0) == FogState.Visible,
      "`reveal area` makes cells visible");
fog.HideArea(0, 15, 0, 5);
fog.RevealAround(fogScout, 15);
Check(fog.StateAt(0, 500, 500) == FogState.Visible,
      "`reveal area around me` reveals the acting unit's cells");
fog.HideAround(fogScout, 15);
Check(fog.StateAt(0, 500, 500) == FogState.Unexplored,
      "`hide area around me` hides the acting unit's cells");
fog.SetVisionRadius(fogScout, 100);
Check(fog.VisionRadiusOf(fogScout) == 100,
      "`set visibility to` updates the actor's vision radius");

// Runtime integration: area edges and the enters-fog edge reach event sheets.
var fogEngine = FreshEngine(new FakeWorld());
var fogWatcher = new FakeActor("FogWatcher");
var fogEventProgram = parser.Parse(@"when area becomes revealed
  set Revealed to Revealed + 1
when Marine enters fog
  set Fogged to Fogged + 1");
fogEngine.Variables.SetGlobal("Revealed", ValueBox.OfNumber(0));
fogEngine.Variables.SetGlobal("Fogged", ValueBox.OfNumber(0));
fogEngine.AddSheet(fogWatcher, fogEventProgram);
fogEngine.Fog.CellSize = 10;
var fogLocal = new FakeActor("Scout");
var fogEnemy = new FakeActor("Marine");
fogEngine.Fog.SetActor(fogLocal, 0, 0, 0, 30);
fogEngine.Fog.SetActor(fogEnemy, 1, 10, 0, 0);
fogEngine.Tick(1);
Check(fogEngine.Variables.GetGlobal("Revealed").AsNumber() == 1,
      "`when area becomes revealed` fires when vision first covers cells");
fogEngine.Fog.SetActor(fogLocal, 0, 500, 500, 30);
fogEngine.Tick(2);
Check(fogEngine.Variables.GetGlobal("Fogged").AsNumber() == 1,
      "`when Marine enters fog` fires when local vision loses the unit");

var fogConditionContext = new EventContext { Runtime = fogEngine, World = fogEngine.World, Me = fogEnemy };
Check(Conditions.Evaluate(hiddenCondition, fogConditionContext),
      "`me is hidden` reads the live fog grid");
Check(!Conditions.Evaluate(visibleToEnemyCondition, fogConditionContext),
      "`me is visible to enemy` is false outside enemy vision");

// ------------------------------------------------------------------
// Task 18 Part G: damage & per-unit health
// ------------------------------------------------------------------

// Trigger classification: the `damage <amount>` message is a template, and the health
// threshold is its own polled trigger.
var damageMessageDesc = TriggerClassifier.Classify(parser.Parse(
    "when message \"damage <amount>\" arrives\n  set Hit to 1\n").Events[0]);
Check(damageMessageDesc.Kind == TriggerKind.Message && damageMessageDesc.MessagePattern &&
      damageMessageDesc.RequireName == "damage <amount>",
      "`when message \"damage <amount>\" arrives` classifies to a Message pattern");

var plainDamageDesc = TriggerClassifier.Classify(parser.Parse(
    "when message \"damage\" arrives\n  set Hit to 1\n").Events[0]);
Check(plainDamageDesc.Kind == TriggerKind.Message && !plainDamageDesc.MessagePattern,
      "a slot-less message name stays an exact match");

var healthLowDesc = TriggerClassifier.Classify(parser.Parse(
    "when my Health is lower than 30\n  set Wounded to 1\n").Events[0]);
Check(healthLowDesc.Kind == TriggerKind.HealthLow && healthLowDesc.WatchName == "Health" &&
      healthLowDesc.Threshold == 30,
      "`when my Health is lower than 30` classifies to HealthLow with its threshold");

var shieldLowDesc = TriggerClassifier.Classify(parser.Parse(
    "when Shield is lower than 5\n  set Broken to 1\n").Events[0]);
Check(shieldLowDesc.Kind == TriggerKind.HealthLow && shieldLowDesc.WatchName == "Shield",
      "the bare `Shield is lower than 5` form listens to the acting unit's shield");

Check(MessagePattern.IsPattern("damage <amount>") && !MessagePattern.IsPattern("damage"),
      "only quoted text with a <slot> is a message pattern");
Check(MessagePattern.TryMatch("damage <amount>", "damage 25", out var damageCaptures) &&
      damageCaptures.Count == 1 && damageCaptures[0].Key == "amount" && damageCaptures[0].Value == 25,
      "`damage 25` matches `damage <amount>` and captures 25");
Check(!MessagePattern.TryMatch("damage <amount>", "damage big", out _) &&
      !MessagePattern.TryMatch("damage <amount>", "hurt 25", out _) &&
      !MessagePattern.TryMatch("damage <amount>", "damage 25 now", out _),
      "non-numeric, wrongly named and longer messages do not match a pattern");

// Per-unit health: assignment clamps, damage spends armor then shields then health.
var healthState = new EventVariables();
var marineUnit = new FakeActor("Marine");
HealthManager.Set(healthState, marineUnit, "MaxHealth", 100);
HealthManager.Set(healthState, marineUnit, "Health", 60);
Check(HealthManager.Read(healthState, marineUnit, HealthManager.Health) == 60,
      "`set Health to 60` writes the unit's own health");
HealthManager.Set(healthState, marineUnit, "Health", 500);
Check(HealthManager.Read(healthState, marineUnit, HealthManager.Health) == 100,
      "`set Health to` clamps at MaxHealth");
HealthManager.Set(healthState, marineUnit, "Health", -5);
Check(HealthManager.Read(healthState, marineUnit, HealthManager.Health) == 0,
      "`set Health to` clamps at 0");
HealthManager.Set(healthState, marineUnit, "Health", 50);
HealthManager.Set(healthState, marineUnit, "MaxShield", 20);
HealthManager.Set(healthState, marineUnit, "Shield", 20);
HealthManager.Set(healthState, marineUnit, "Armor", 5);
var armorHit = HealthManager.Damage(healthState, marineUnit, 30);
Check(armorHit.Mitigated == 25 && armorHit.AbsorbedByShield == 20 &&
      HealthManager.Read(healthState, marineUnit, HealthManager.Shield) == 0 &&
      HealthManager.Read(healthState, marineUnit, HealthManager.Health) == 45,
      "damage spends armor, then the shield, then health (30 - 5 armor, 20 shield, 5 health)");
HealthManager.Add(healthState, marineUnit, "Health", -10);
Check(HealthManager.Read(healthState, marineUnit, HealthManager.Health) == 40,
      "`add -10 to Health` goes through armor (5) and takes 5 health");
HealthManager.Add(healthState, marineUnit, "Health", 1000);
Check(HealthManager.Read(healthState, marineUnit, HealthManager.Health) == 100,
      "healing clamps at MaxHealth");
HealthManager.Set(healthState, marineUnit, "MaxHealth", 30);
Check(HealthManager.Read(healthState, marineUnit, HealthManager.Health) == 30,
      "lowering MaxHealth pulls the current health down with it");

// An actor that never declared health keeps the old plain arithmetic (and no clamping).
var legacyState = new EventVariables();
var legacyUnit = new FakeActor("OldTimer");
HealthManager.Add(legacyState, legacyUnit, "health", -1);
Check(HealthManager.Read(legacyState, legacyUnit, "health") == -1,
      "an actor with no health variables keeps the plain arithmetic");

// Mana is a pool with the same bounds (Task 37 F4): a potion fills to the cap, regen stops
// there, and a spend never goes below 0 whatever the sheet's arithmetic says.
var manaState = new EventVariables();
var casterUnit = new FakeActor("Caster");
HealthManager.Set(manaState, casterUnit, "MaxMana", 100);
HealthManager.Set(manaState, casterUnit, "Mana", 40);
HealthManager.Add(manaState, casterUnit, "Mana", 90);
Check(HealthManager.Read(manaState, casterUnit, HealthManager.Mana) == 100,
      "a potion fills Mana to MaxMana and never past it (40 + 90 -> 100)");
HealthManager.Add(manaState, casterUnit, "Mana", 5);
Check(HealthManager.Read(manaState, casterUnit, HealthManager.Mana) == 100,
      "regen at the cap leaves Mana at MaxMana");
Check(HealthManager.TrySpendMana(manaState, casterUnit, 30) &&
      HealthManager.Read(manaState, casterUnit, HealthManager.Mana) == 70,
      "a cast spends 30 through the pool (100 -> 70)");
Check(!HealthManager.TrySpendMana(manaState, casterUnit, 500) &&
      HealthManager.Read(manaState, casterUnit, HealthManager.Mana) == 70,
      "a short purse refuses the cast and spends nothing");
HealthManager.Add(manaState, casterUnit, "Mana", -80);
Check(HealthManager.Read(manaState, casterUnit, HealthManager.Mana) == 0,
      "`add -80 to Mana` clamps at 0 instead of going negative");
HealthManager.Add(manaState, casterUnit, "Mana", -10);
Check(HealthManager.Read(manaState, casterUnit, HealthManager.Mana) == 0,
      "spending an already empty pool stops at 0");
HealthManager.Set(manaState, casterUnit, "Mana", 60);
HealthManager.Set(manaState, casterUnit, "MaxMana", 25);
Check(HealthManager.Read(manaState, casterUnit, HealthManager.Mana) == 25,
      "lowering MaxMana pulls the current Mana down with it");
var noPurse = new FakeActor("Commoner");
Check(!HealthManager.TrySpendMana(manaState, noPurse, 10) &&
      !manaState.HasLocal(noPurse, "Mana"),
      "an actor with no `my Mana` has no purse: the cast is refused and nothing is written");
Check(HealthManager.TrySpendMana(manaState, noPurse, 0),
      "a free spell needs no purse");

// Runtime: the statements themselves route to the pool, so a sheet needs no `clamp` dance.
var manaEngine = FreshEngine(new FakeWorld());
var manaMage = new FakeActor("Mage");
manaEngine.AddSheet(manaMage, parser.Parse(@"when me appears
  set my MaxMana to 50
  set my Mana to 45
  set Filled to my Mana
  add 20 to my Mana
  set Capped to my Mana
  set my Mana to 999
  set Overfilled to my Mana
  deduct 80 from my Mana
  set Emptied to my Mana"));
manaEngine.Tick(0);
Check(manaEngine.Variables.GetGlobal("Filled").AsNumber() == 45 &&
      manaEngine.Variables.GetGlobal("Capped").AsNumber() == 50 &&
      manaEngine.Variables.GetGlobal("Overfilled").AsNumber() == 50 &&
      manaEngine.Variables.GetGlobal("Emptied").AsNumber() == 0,
      "`set` / `add` / `deduct` on `my Mana` hold the 0..MaxMana bounds (45, potion 50, 999 -> 50, spend -> 0)");

// Runtime: a `damage 25` message hands its number to the sheet and damage clamps at 0.
var healthEngine = FreshEngine(new FakeWorld());
var soldier = new FakeActor("Marine");
var marineHealthProgram = parser.Parse(@"when me appears
  set my MaxHealth to 60
  set my Health to 60
  set my Armor to 0
  set my Shield to 10
  set my MaxShield to 10

when message ""damage <amount>"" arrives
  add -10 to my Health

when my Health is lower than 30
  set Wounded to 1

when my Health becomes 0
  set Died to Died + 1");
healthEngine.AddSheet(soldier, marineHealthProgram);
healthEngine.Tick(0);
Check(healthEngine.Variables.GetLocal(soldier, "Health").AsNumber() == 60,
      "the Marine sheet seeds its own health from data");
healthEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "damage 25" }, "Marine");
healthEngine.Tick(1);
Check(healthEngine.Variables.GetLocal(soldier, "DamageTaken").AsNumber() == 25 &&
      healthEngine.Variables.GetLocal(soldier, "amount").AsNumber() == 25,
      "a `damage 25` message binds `my DamageTaken` and the slot name on the receiver");
Check(healthEngine.Variables.GetLocal(soldier, "Health").AsNumber() == 60,
      "the damage event ran (`add -10 to my Health`: the 10 shield absorbed all of it)");
for (int hit = 2; hit <= 9; hit++)
{
    healthEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "damage 25" }, "Marine");
    healthEngine.Tick(hit);
}
Check(healthEngine.Variables.GetLocal(soldier, "Health").AsNumber() == 0,
      "`add -<n> to Health` never takes health below 0");
Check(healthEngine.Variables.GetGlobal("Wounded").AsNumber() == 1,
      "`when my Health is lower than 30` fires once on the way down");
Check(healthEngine.Variables.GetGlobal("Died").AsNumber() == 1,
      "`when my Health becomes 0` fires exactly once");
healthEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "damage 25" }, "Marine");
healthEngine.Tick(20);
Check(healthEngine.Variables.GetGlobal("Died").AsNumber() == 1,
      "hits on a dead unit do not refire `when my Health becomes 0`");

// Part G follow-up: a negated variable as a value, so one action can spend a captured amount.
var negatedAdd = parser.Parse("when me appears\n  add -my DamageTaken to Health\n")
    .Events[0].Body[0].Statement as AddNode;
Check(negatedAdd?.Amount is VariableValue negatedAmount && negatedAmount.Owner == "my" &&
      negatedAmount.Name == "DamageTaken" && negatedAmount.Negated,
      "`add -my DamageTaken to Health` parses the negated amount");

var negatedSet = parser.Parse("when me appears\n  set Score to -my DamageTaken\n")
    .Events[0].Body[0].Statement as SetNode;
Check(negatedSet?.Value is VariableValue negatedValue && negatedValue.Negated &&
      negatedValue.Name == "DamageTaken",
      "`set Score to -my DamageTaken` keeps the negation on the value");

var negatedGlobalSet = parser.Parse("when me appears\n  set Debt to -Score\n")
    .Events[0].Body[0].Statement as SetNode;
Check(negatedGlobalSet?.Value is VariableValue negatedGlobal && negatedGlobal.Negated &&
      negatedGlobal.Name == "Score",
      "`set Debt to -Score` negates a plain global");

var negatedEngine = FreshEngine(new FakeWorld());
var gladiator = new FakeActor("Gladiator");
negatedEngine.AddSheet(gladiator, parser.Parse(@"when me appears
  set my MaxHealth to 40
  set my Health to 40
  set my MaxShield to 10
  set my Shield to 10

when message ""damage <amount>"" arrives
  add -my DamageTaken to Health"));
negatedEngine.Tick(0);
negatedEngine.SendRawMessage(new PushSignal { Kind = TriggerKind.Message, Name = "damage 25" }, "Gladiator");
negatedEngine.Tick(1);
Check(negatedEngine.Variables.GetLocal(gladiator, "Health").AsNumber() == 25 &&
      negatedEngine.Variables.GetLocal(gladiator, "Shield").AsNumber() == 0,
      "`add -my DamageTaken to Health` spends 25 through the shield (10) and then health");

// Part G follow-up: multiword health stat names keep their spelling and still clamp.
var multiEngine = FreshEngine(new FakeWorld());
var ogre = new FakeActor("Ogre");
multiEngine.AddSheet(ogre, parser.Parse(@"when me appears
  set my Max Health to 80
  set my Health to 100
  set my Max Shield to 10
  set my Shield to 40
  add 5 to Max Health"));
multiEngine.Tick(0);
Check(multiEngine.Variables.GetLocal(ogre, "Max Health").AsNumber() == 85 &&
      HealthManager.Read(multiEngine.Variables, ogre, HealthManager.MaxHealth) == 85,
      "`set my Max Health to 80` / `add 5 to Max Health` keep the written spelling");
Check(multiEngine.Variables.GetLocal(ogre, "Health").AsNumber() == 80,
      "`set my Health to 100` clamps at the multiword `my Max Health`");
Check(multiEngine.Variables.GetLocal(ogre, "Shield").AsNumber() == 10 &&
      HealthManager.Read(multiEngine.Variables, ogre, HealthManager.MaxShield) == 10,
      "`set my Shield to 40` clamps at the multiword `my Max Shield`");

// ------------------------------------------------------------------
// Task 18 Part H: extended IEventWorld (RTS state queries)
// ------------------------------------------------------------------

// A bare world has no economy, selection or vision: every query answers empty.
var arcDebugWorld = new DefaultEventWorld();
Check(arcDebugWorld.GetSelectedCount() == 0 && arcDebugWorld.GetSelection().Count == 0 &&
      arcDebugWorld.GetResource("Minerals") == 0 && !arcDebugWorld.IsRevealed(null, 1) &&
      arcDebugWorld.GetBuildProgress(null) == 0 && arcDebugWorld.GetOrderQueue(null).Count == 0,
      "the default world answers the RTS queries with empty/no-op values");

// The runtime owns the state the world reports.
var apiEngine = FreshEngine(new FakeWorld());
var apiMarine = new FakeActor("Marine");
apiEngine.AddSheet(apiMarine, parser.Parse("when me appears\n  set my Health to 10"));
apiEngine.Tick(0);
Check(apiEngine.SelectedCount == 0 && apiEngine.SelectedActors.Count == 0,
      "`GetSelection` is empty before anything is selected");
apiEngine.SelectActor(apiMarine);
Check(apiEngine.SelectedCount == 1 && ReferenceEquals(apiEngine.SelectedActors[0], apiMarine),
      "`GetSelection` reports the selected actor");

apiEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(325));
Check(apiEngine.ResourceValue("minerals") == 325 && apiEngine.ResourceValue("Supply Used") == 0,
      "`GetResource` reads a resource by any spelling and defaults to 0");

apiEngine.Fog.CellSize = 10;
var apiRaider = new FakeActor("Raider");
apiEngine.Fog.SetActor(apiRaider, 1, 15, 0, 0);
apiEngine.RevealArea(0, 15, 0, 5);
Check(apiEngine.IsRevealedFor(apiRaider, 0),
      "`RevealArea` makes an enemy visible to that player");
apiEngine.HideArea(0, 15, 0, 5);
Check(!apiEngine.IsRevealedFor(apiRaider, 0),
      "`HideArea` takes the enemy back out of that player's vision");

var apiBarracks = new FakeActor("Barracks");
apiEngine.Construction.RegisterPlaced(apiBarracks, "Barracks", apiEngine.Variables);
apiEngine.Construction.SetProgress(apiEngine.Variables, apiBarracks, 40);
Check(apiEngine.BuildProgressOf(apiBarracks) == 40 && apiEngine.BuildProgressOf(apiMarine) == 0,
      "`GetBuildProgress` reads the placed building's progress (0 for a non-building)");

var apiScout = new FakeActor("Scout");
apiEngine.Orders.StartOrder(apiEngine.Variables, apiEngine, apiScout,
    new UnitOrder { Kind = UnitOrderKind.Move, Name = "move", TargetName = "there" });
apiEngine.Orders.AddOrder(apiEngine.Variables, apiEngine, apiScout,
    new UnitOrder { Kind = UnitOrderKind.Attack, Name = "attack", TargetName = "Raider" });
var apiQueue = apiEngine.OrderQueueOf(apiScout);
Check(apiQueue.Count == 2 && apiQueue[0] == "move" && apiQueue[1] == "attack" &&
      apiEngine.OrderQueueOf(apiMarine).Count == 0,
      "`GetOrderQueue` lists the unit's orders, active first");

// ---- Task 16 Part I: the rest of TK4's enemy cast (data-driven) ----

// `wander speed my Speed` takes the pace from the actor's own stat, so a sheet can follow a
// type's data instead of repeating a number.
var perActorWander = ActionWords.Parse(RawWords(parser, "when me appears\n  wander speed my Speed\n"), message => { });
Check(perActorWander.Verb == ActionVerb.Wander && perActorWander.AmountNode is VariableValue wanderAmount &&
      wanderAmount.Name == "Speed",
    "`wander speed my Speed` takes the pace from the actor's own stat");

// The shipped data file is the whole cast: ten Part I types on top of Zombie and Turret.
var enemyTypeFile = File.ReadAllText("Source/Game/GameFiles/EnemyTypes.events");
var shippedTypeProgram = parser.Parse(enemyTypeFile);
EnemyTypes.LoadData(shippedTypeProgram);
WeaponData.LoadData(parser.Parse(File.ReadAllText("Source/Game/GameFiles/WeaponData.events")));
var tk4TypeNames = new[]
{
    "Zombie", "Turret", "Pistolboy", "ShotgunManiac", "UziRebel", "Commando",
    "BazookaBoy", "Civilian", "Punisher", "Flamer", "Punk", "GrenadeGay",
};

var typeSnapshot = new List<(string Name, double Speed, double Sight, double Health, string Weapon, bool Hostile, bool Explodes)>();
bool everyTypeApplies = true;
foreach (string typeName in tk4TypeNames)
{
    var applyRuntime = new EventRuntime();
    var applyActor = new object();
    applyRuntime.AddSheet(applyActor, parser.Parse("when me appears\n  enemy type \"" + typeName + "\"\n"));
    applyRuntime.Tick(0);
    if (!applyRuntime.Variables.HasLocal(applyActor, "Type") ||
        applyRuntime.Variables.GetLocal(applyActor, "Type").AsText() != typeName)
        everyTypeApplies = false;
    typeSnapshot.Add((
        typeName,
        applyRuntime.Variables.GetLocal(applyActor, "Speed").AsNumber(),
        applyRuntime.Variables.GetLocal(applyActor, "SightDistance").AsNumber(),
        applyRuntime.Variables.GetLocal(applyActor, "Health").AsNumber(),
        applyRuntime.Variables.GetLocal(applyActor, "Weapon").AsText(),
        applyRuntime.Variables.GetLocal(applyActor, "Hostile").AsBoolean(),
        applyRuntime.Variables.GetLocal(applyActor, "ExplosionDeath").AsBoolean()));
}
Check(everyTypeApplies, $"all {tk4TypeNames.Length} TK4 types apply via `enemy type` (data file only)");
Check(typeSnapshot.Select(t => t.Speed + "/" + t.Sight + "/" + t.Health).Distinct().Count() == tk4TypeNames.Length,
    "every type has its own speed/sight/health triple");

var typeBy = typeSnapshot.ToDictionary(t => t.Name);
Check(!typeBy["Civilian"].Hostile && typeBy["Civilian"].Weapon == "" && typeBy["Civilian"].Health == 30,
    "Civilian is non-hostile, unarmed, and as weak as its data says");
Check(typeBy["Turret"].Speed == 0, "Turret is still the one type that cannot walk");
Check(typeBy["Pistolboy"].Weapon == "Pistol" && typeBy["ShotgunManiac"].Weapon == "Shotgun" &&
      typeBy["UziRebel"].Weapon == "Uzi" && typeBy["BazookaBoy"].Weapon == "Rocket" &&
      typeBy["GrenadeGay"].Weapon == "Grenade" && typeBy["Flamer"].Weapon == "Flamer",
    "each gunner type carries its own weapon from the data table");
Check(typeBy["BazookaBoy"].Explodes && typeBy["Punisher"].Explodes && typeBy["Flamer"].Explodes &&
      typeBy["GrenadeGay"].Explodes && !typeBy["Punk"].Explodes,
    "only the volatile types die in an explosion");
Check(EnemyTypes.KnownTypeNames().Contains("Pistolboy") &&
      EnemyTypes.KnownTypeNames().Contains("Civilian") &&
      EnemyTypes.KnownTypeNames().Contains("GrenadeGay"),
    "the unknown-type help names every data-defined type");
Check(WeaponData.CanonicalFor(new EventVariables(), "Flamer") == "Flamer",
    "the Flamer weapon exists as data (WeaponData.events)");

// Turret vs Zombie: the same gates the shipped sheets use — a Turret never patrols.
string PatrolSheet(string typeName) =>
    "when me appears\n  enemy type \"" + typeName + "\"\nwhen every 1 seconds\n  my Speed is higher than 0\n  add 1 to Moves";

var turretWorld = new FakeWorld();
var turretBody = new FakeActor("Turret");
turretWorld.AddActor(turretBody);
var turretEngine = FreshEngine(turretWorld);
turretEngine.AddSheet(turretBody, parser.Parse(PatrolSheet("Turret")));
turretEngine.Tick(0);
turretEngine.Tick(1);
turretEngine.Tick(2);
Check(!turretEngine.Variables.HasGlobal("Moves") || turretEngine.Variables.GetGlobal("Moves").AsNumber() == 0,
    "a spawned Turret never patrols (Speed 0 closes the `my Speed is higher than 0` gate)");

var zombiePatrolWorld = new FakeWorld();
var zombieBody = new FakeActor("Zombie");
zombiePatrolWorld.AddActor(zombieBody);
var zombiePatrolEngine = FreshEngine(zombiePatrolWorld);
zombiePatrolEngine.AddSheet(zombieBody, parser.Parse(PatrolSheet("Zombie")));
zombiePatrolEngine.Tick(0);
zombiePatrolEngine.Tick(1);
zombiePatrolEngine.Tick(2);
Check(zombiePatrolEngine.Variables.GetGlobal("Moves").AsNumber() > 0,
    "a spawned Zombie patrols on the same sheet");

// The Civilian sheet: calm at the type's pace, then shot -> flee faster.
var civilianProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Civilian.events"));
var civilianWorld = new FakeWorld();
var civilian = new FakeActor("Civilian");
var civilianBullet = new FakeActor("Bullet");
civilianWorld.AddActor(civilian);
var civilianEngine = FreshEngine(civilianWorld);
civilianEngine.AddSheet(civilian, civilianProgram);
civilianEngine.Tick(0);
Check(!civilianEngine.Variables.GetLocal(civilian, "Hostile").AsBoolean(),
    "Civilian.events puts a civilian on the non-hostile type");
Check(civilianEngine.Variables.GetLocal(civilian, "Health").AsNumber() == 30,
    "a civilian's health is the type's data, not a number in the sheet");
// The calm wander reads the type's pace (`wander speed my Speed`), and the flee leg its own
// faster one; the engine-free runtime does not run engine actions, so read the two lines.
var calmWanderNode = civilianProgram.Events[0].Body[3].Statement as RawActionNode;
Check(calmWanderNode != null && calmWanderNode.Words[1].Text == "speed" &&
      calmWanderNode.Words[2].Text == "my" && calmWanderNode.Words[3].Text == "Speed",
    "a calm civilian wanders at the type's own walking speed");
var fleeWanderNode = civilianProgram.Events[1].Body[5].Statement as RawActionNode;
Check(fleeWanderNode != null && fleeWanderNode.Words[1].Text == "speed" &&
      fleeWanderNode.Words[3].Text == "FleeSpeed",
    "the flee leg wanders at the civilian's own FleeSpeed");
Check(civilianEngine.Variables.GetLocal(civilian, "FleeSpeed").AsNumber() == 140,
    "FleeSpeed is derived from the type's Speed (70 + 70), not authored twice");
civilianEngine.Variables.SetLocal(civilianBullet, "damage", ValueBox.OfNumber(10));
civilianEngine.RaisePush(civilian, new PushSignal { Kind = TriggerKind.Message, Name = "damage", Other = civilianBullet });
civilianEngine.Tick(1);
Check(civilianEngine.Variables.GetLocal(civilian, "Health").AsNumber() == 20,
    "a shot takes the bullet's damage off the civilian");
Check(civilianEngine.Variables.GetLocal(civilian, "mode").AsText() == "flee",
    "a shot sends the civilian into flee mode");

// A civilian is not an enemy: a level with a civilian in it still clears (Part G trigger).
var civilianClearWorld = new FakeWorld();
var civilianClearGame = new FakeActor("Game");
var civilianClearZombie = new FakeActor("ZombieA");
var civilianBystander = new FakeActor("Bystander");
civilianClearWorld.AddActor(civilianClearGame);
civilianClearWorld.AddActor(civilianClearZombie);
civilianClearWorld.AddActor(civilianBystander);
var civilianClearEngine = FreshEngine(civilianClearWorld);
civilianClearEngine.AddSheet(civilianClearGame, parser.Parse("when all enemies dead\n  add 1 to Clears"));
civilianClearEngine.AddSheet(civilianClearZombie, parser.Parse("when me appears\n  set my mode to \"patrol\"\n"));
civilianClearEngine.AddSheet(civilianBystander, parser.Parse("when me appears\n  enemy type \"Civilian\"\n"));
civilianClearEngine.SceneStarted("Level1");
civilianClearEngine.Tick(0);
Check(!civilianClearEngine.Variables.HasGlobal("Clears") ||
      civilianClearEngine.Variables.GetGlobal("Clears").AsNumber() == 0,
    "a level populated only by civilians has no enemies to clear");
civilianClearEngine.Variables.SetLocal(civilianClearZombie, "Type", ValueBox.OfText("Zombie"));
civilianClearEngine.Variables.SetLocal(civilianClearZombie, "health", ValueBox.OfNumber(50));
civilianClearEngine.Tick(1);
civilianClearEngine.Variables.SetLocal(civilianClearZombie, "health", ValueBox.OfNumber(0));
civilianClearEngine.Tick(2);
civilianClearEngine.Tick(3);
Check(civilianClearEngine.Variables.GetGlobal("Clears").AsNumber() == 1,
    "a civilian still standing does not keep the level from completing");

// ---- Task 16 Part I follow-up: one shared gunner sheet, type taken from the actor name ----

// `my name` is the actor's own name, and `goto ... speed my Speed` reads the pace from a stat.
var gunnerWorld = new FakeWorld();
var gunnerPistolboy = new FakeActor("Pistolboy");
var gunnerCommando = new FakeActor("Commando");
var gunnerCivilian = new FakeActor("Civilian");
gunnerWorld.AddActor(gunnerPistolboy);
gunnerWorld.AddActor(gunnerCommando);
gunnerWorld.AddActor(gunnerCivilian);
var gunnerEngine = FreshEngine(gunnerWorld);
var gunnerProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/TK_Gunner.events"));
Check(gunnerProgram.Events.Count == 10, "TK_Gunner.events parses into its ten events");
var nameReadEngine = FreshEngine(gunnerWorld);
nameReadEngine.AddSheet(gunnerPistolboy, parser.Parse("when me appears\n  set LastSeenName to my name\n"));
nameReadEngine.Tick(0);
Check(nameReadEngine.Variables.GetGlobal("LastSeenName").AsText() == "Pistolboy",
    "`my name` reads the actor's own name");
var perActorGoto = ActionWords.Parse(RawWords(parser, "when me appears\n  goto Waypoint speed my Speed\n"), message => { });
Check(perActorGoto.Verb == ActionVerb.Goto && perActorGoto.AmountNode is VariableValue gotoAmount &&
      gotoAmount.Name == "Speed",
    "`goto ... speed my Speed` walks at the actor's own pace");

gunnerEngine.AddSheet(gunnerPistolboy, gunnerProgram);
gunnerEngine.AddSheet(gunnerCommando, gunnerProgram);
gunnerEngine.AddSheet(gunnerCivilian, gunnerProgram);
gunnerEngine.Tick(0);
Check(gunnerPistolboy.Name == "Pistolboy" &&
      gunnerEngine.Variables.GetLocal(gunnerPistolboy, "Type").AsText() == "Pistolboy" &&
      gunnerEngine.Variables.GetLocal(gunnerPistolboy, "Health").AsNumber() == 45 &&
      gunnerEngine.Variables.GetLocal(gunnerPistolboy, "Weapon").AsText() == "Pistol",
    "a scene actor named Pistolboy gets the Pistolboy type from the shared sheet");
Check(gunnerEngine.Variables.GetLocal(gunnerCommando, "Type").AsText() == "Commando" &&
      gunnerEngine.Variables.GetLocal(gunnerCommando, "Speed").AsNumber() == 100 &&
      gunnerEngine.Variables.GetLocal(gunnerCommando, "SightDistance").AsNumber() == 300,
    "the same sheet gives a Commando its own speed and sight");
Check(gunnerEngine.Variables.GetLocal(gunnerCommando, "Armed").AsBoolean() &&
      !gunnerEngine.Variables.GetLocal(gunnerCivilian, "Armed").AsBoolean(),
    "an armed type shoots and an unarmed type bites (`my Armed` follows the type's weapon)");
Check(gunnerEngine.Variables.GetLocal(gunnerCommando, "mode").AsText() == "patrol",
    "a gunner starts patrolling on its own");
Check(!gunnerEngine.Variables.GetLocal(gunnerCivilian, "Hostile").AsBoolean(),
    "a non-hostile type wearing the gunner sheet stays passive");

// A name that is not a type warns once and leaves the actor on its defaults.
var strayWorld = new FakeWorld();
var strayActor = new FakeActor("Barrel");
strayWorld.AddActor(strayActor);
var strayEngine = FreshEngine(strayWorld);
string strayWarning = "";
strayEngine.OnRuntimeWarning = message =>
{
    if (message.Contains("enemy type")) strayWarning = message;
};
strayEngine.AddSheet(strayActor, parser.Parse("when me appears\n  enemy type my name\n"));
strayEngine.Tick(0);
Check(strayWarning.Contains("Barrel") && strayWarning.Contains("Pistolboy"),
    "an actor name that is not a type warns and lists the types it could be");

// A spawned copy keeps its type: "Pistolboy 2" is a Pistolboy, "Zombies" is not a Zombie.
var cloneWorld = new FakeWorld();
var cloneActor = new FakeActor("Pistolboy 2");
var pluralActor = new FakeActor("Zombies");
cloneWorld.AddActor(cloneActor);
cloneWorld.AddActor(pluralActor);
var cloneEngine = FreshEngine(cloneWorld);
int pluralWarnings = 0;
cloneEngine.OnRuntimeWarning = message =>
{
    if (message.Contains("enemy type")) pluralWarnings++;
};
cloneEngine.AddSheet(cloneActor, parser.Parse("when me appears\n  enemy type my name\n"));
cloneEngine.AddSheet(pluralActor, parser.Parse("when me appears\n  enemy type my name\n"));
cloneEngine.Tick(0);
Check(cloneEngine.Variables.GetLocal(cloneActor, "Type").AsText() == "Pistolboy",
    "a spawned copy named \"Pistolboy 2\" keeps the Pistolboy type");
Check(!cloneEngine.Variables.HasLocal(pluralActor, "Type") && pluralWarnings == 1,
    "a plural name is not a type match (\"Zombies\" warns instead of guessing)");

// The enemy sheets read the same data: no stat is repeated in code.
var shippedZombieSheet = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Zombie.events"));
bool zombieReadsStats = false;
foreach (var shippedEvent in shippedZombieSheet.Events)
    foreach (var shippedLine in shippedEvent.Body)
        if (shippedLine.Words.Count >= 3 && shippedLine.Words[0].Text == "enemy" &&
            shippedLine.Words[2].Text == "Zombie")
            zombieReadsStats = true;
Check(zombieReadsStats, "Zombie.events still gets its stats from `enemy type \"Zombie\"`");

// ---- Task 7 Part G2: wall negotiation for the no-NavMesh chase (C# steering) ----

// The word contract: an opt-in qualifier on the existing chase, so no sheet has to change.
var wallsSpec = ActionWords.Parse(
    RawWords(parser, "when me appears\n  move toward player speed 60 around walls\n"), _ => { });
Check(wallsSpec.Verb == ActionVerb.Move && wallsSpec.Thing == "player" && wallsSpec.AroundWalls &&
      wallsSpec.HasNumber && Math.Abs(wallsSpec.Number - 60) < 0.0001 && wallsSpec.Leftover.Count == 0,
    "`move toward player speed 60 around walls` parses with the opt-in flag and its speed");

var wallsDefaultSpeed = ActionWords.Parse(
    RawWords(parser, "when me appears\n  move toward player around walls\n"), _ => { });
Check(wallsDefaultSpeed.AroundWalls && wallsDefaultSpeed.HasNumber &&
      Math.Abs(wallsDefaultSpeed.Number - 5) < 0.0001 && wallsDefaultSpeed.Leftover.Count == 0,
    "`around walls` keeps the default speed 5 when no `speed` is written");

var wallsMySpeed = ActionWords.Parse(
    RawWords(parser, "when me appears\n  move toward player speed my Speed around walls\n"), _ => { });
Check(wallsMySpeed.AroundWalls && wallsMySpeed.AmountNode is VariableValue wallsSpeedValue &&
      wallsSpeedValue.Owner == "my" && wallsSpeedValue.Name == "Speed",
    "`move toward ... speed my Speed around walls` reads the pace from a variable");

var straightChase = ActionWords.Parse(
    RawWords(parser, "when me appears\n  move toward player speed 60\n"), _ => { });
Check(!straightChase.AroundWalls && straightChase.HasNumber &&
      Math.Abs(straightChase.Number - 60) < 0.0001,
    "the plain chase stays a straight line — wall negotiation is opt-in only");

var gotoWalls = ActionWords.Parse(
    RawWords(parser, "when me appears\n  goto player around walls\n"), _ => { });
Check(gotoWalls.Verb == ActionVerb.Goto && !gotoWalls.AroundWalls &&
      gotoWalls.Leftover.Any(token => token.Text == "walls"),
    "`around walls` is not a `goto` qualifier — the NavMesh already routes");

// The fan spends the whole per-tick budget on the innermost deviations, both sides.
var fanAngles = WallSteering.FanCandidates(SteerSide.Right, WallSteering.MaxRaysPerTick);
Check(fanAngles.Count == 6 &&
      fanAngles[0] == 15 && fanAngles[1] == -15 &&
      fanAngles[2] == 30 && fanAngles[3] == -30 &&
      fanAngles[4] == 45 && fanAngles[5] == -45,
    "the fan tries ±15/30/45 smallest-first within its 7-ray budget");

// A blocked direct probe samples the fan and steers at the smallest clear deviation.
static SteerQuery MakeSteerQuery(object actor, double x, double z, bool directClear, Func<double, bool> isClear)
{
    return new SteerQuery
    {
        Actor = actor,
        DeltaTime = 0.1,
        X = x,
        Z = z,
        ForwardX = 0,
        ForwardZ = 1,
        BearingX = 0,
        BearingZ = 1,
        DirectClear = directClear,
        IsClear = isClear,
        MinStep = 0.5,
    };
}

var steerActor = new FakeActor("Enemy_Walls");
var wallSteering = new WallSteering();
var steeredAngles = new List<double>();
var steerChoice = wallSteering.Step(MakeSteerQuery(steerActor, 0, 0, false, angle =>
{
    steeredAngles.Add(angle);
    return Math.Abs(angle - 15) < 0.001;
}));
Check(steerChoice.Steer && Math.Abs(steerChoice.DeviationDegrees - 15) < 0.001 &&
      steerChoice.Side == SteerSide.Right && steerChoice.RaysCast == 2 && steeredAngles.Count == 1 &&
      Math.Abs(steerChoice.HeadingX - Math.Sin(Math.PI / 12)) < 0.001 &&
      Math.Abs(steerChoice.HeadingZ - Math.Cos(Math.PI / 12)) < 0.001,
    "a blocked chase picks the smallest clear deviation (15° right) after two rays");

// Only the left side is clear: the same rule picks it.
var leftActor = new FakeActor("Enemy_Walls_Left");
var leftSteering = new WallSteering();
var leftChoice = leftSteering.Step(MakeSteerQuery(leftActor, 0, 0, false, angle => angle < 0));
Check(leftChoice.Steer && Math.Abs(leftChoice.DeviationDegrees + 15) < 0.001 &&
      leftChoice.Side == SteerSide.Left && leftChoice.RaysCast == 3,
    "a wall only on the right steers 15° left instead");

// Hysteresis: once a side is chosen, an equally-clear tick keeps it (no vibration).
var hysteresisTicks = new List<double>();
for (int i = 0; i < 3; i++)
    hysteresisTicks.Add(leftSteering.Step(MakeSteerQuery(leftActor, 0, 0, false, _ => true)).DeviationDegrees);
Check(hysteresisTicks.All(deviation => deviation < 0) &&
      Math.Abs(hysteresisTicks[0] + 15) < 0.001,
    "the chosen side sticks for ~0.3 s even when both sides become clear");

// ... and after the window the actor's own lean breaks the tie, so it may switch once.
var leanedQuery = MakeSteerQuery(leftActor, 0, 0, false, _ => true);
leanedQuery.ForwardX = -0.2588; // 15° left of the bearing
leanedQuery.ForwardZ = 0.9659;
var leanedChoice = leftSteering.Step(leanedQuery);
Check(leanedChoice.Side == SteerSide.Left && leanedChoice.DeviationDegrees < 0,
    "when both sides are equally clear the smaller turn (the actor's own lean) wins");

// A clear direct path spends exactly the one probe ray and no fan rays.
int fanRays = 0;
var clearChoice = new WallSteering().Step(MakeSteerQuery(
    new FakeActor("Enemy_Clear"), 0, 0, true, _ => { fanRays++; return true; }));
Check(!clearChoice.Steer && clearChoice.RaysCast == 1 && fanRays == 0,
    "a clear chase casts the probe only — zero fan rays");

// Stuck fallback: standing still for 0.4 s forces a sampling cycle even though the probe is clear.
var stuckActor = new FakeActor("Enemy_Stuck");
var stuckSteering = new WallSteering();
var stuckFirst = stuckSteering.Step(MakeSteerQuery(stuckActor, 0, 0, true, angle => Math.Abs(angle + 15) < 0.001));
Check(!stuckFirst.Steer && stuckFirst.RaysCast == 1,
    "a clear path does not sample before the stuck window elapses");
for (int i = 0; i < 3; i++)
    stuckSteering.Step(MakeSteerQuery(stuckActor, 0, 0, true, angle => Math.Abs(angle + 15) < 0.001));
var stuckChoice = stuckSteering.Step(MakeSteerQuery(stuckActor, 0, 0, true, angle => Math.Abs(angle + 15) < 0.001));
Check(stuckChoice.Stuck && stuckChoice.Steer &&
      Math.Abs(stuckChoice.DeviationDegrees + 15) < 0.001 && stuckChoice.RaysCast == 3,
    "a stuck chase (0.4 s without moving) samples the fan even when the probe reads clear");

// Moving again clears the stuck timer.
var unstuckActor = new FakeActor("Enemy_Unstuck");
var unstuckSteering = new WallSteering();
unstuckSteering.Step(MakeSteerQuery(unstuckActor, 0, 0, true, _ => true));
unstuckSteering.Step(MakeSteerQuery(unstuckActor, 5, 0, true, _ => true));
var unstuckChoice = unstuckSteering.Step(MakeSteerQuery(unstuckActor, 10, 0, true, _ => true));
Check(!unstuckChoice.Steer && unstuckChoice.RaysCast == 1,
    "walking again clears the stuck timer (no forced sampling)");

// No fan ray clear: the wall tangent of the hit that blocked the probe is followed instead.
var tangentQuery = MakeSteerQuery(new FakeActor("Enemy_Tangent"), 0, 0, false, _ => false);
tangentQuery.HasHitNormal = true;
tangentQuery.HitNormalX = 0;
tangentQuery.HitNormalZ = 1; // a wall facing back along the +Z approach
var tangentChoice = new WallSteering().Step(tangentQuery);
Check(tangentChoice.Steer && tangentChoice.Tangent &&
      Math.Abs(tangentChoice.DeviationDegrees - 90) < 0.001 &&
      Math.Abs(tangentChoice.HeadingX - 1) < 0.001 && Math.Abs(tangentChoice.HeadingZ) < 0.001 &&
      tangentChoice.RaysCast == WallSteering.MaxRaysPerTick,
    "a wall wider than the fan falls back to its tangent, still within 7 rays");

// The tangent flips to the side that makes progress toward a target behind the actor.
var tangentBackQuery = MakeSteerQuery(new FakeActor("Enemy_Tangent_Back"), 0, 0, false, _ => false);
tangentBackQuery.BearingX = -1;
tangentBackQuery.BearingZ = 0;
tangentBackQuery.ForwardX = -1;
tangentBackQuery.HitNormalX = 0;
tangentBackQuery.HitNormalZ = 1;
tangentBackQuery.HasHitNormal = true;
var tangentBackChoice = new WallSteering().Step(tangentBackQuery);
Check(tangentBackChoice.Steer && Math.Abs(tangentBackChoice.HeadingX + 1) < 0.001,
    "the wall tangent is flipped to the side that points at the target");

// Nothing clear and no normal to follow: keep the straight bearing, but never overspend rays.
var blindChoice = new WallSteering().Step(MakeSteerQuery(
    new FakeActor("Enemy_Blind"), 0, 0, false, _ => false));
Check(!blindChoice.Steer && blindChoice.RaysCast == WallSteering.MaxRaysPerTick,
    "a fully blocked fan with no hit normal keeps the bearing after exactly 7 rays");

// `stop moving` / a plain move forgets the committed side so the next chase starts fresh.
var forgetActor = new FakeActor("Enemy_Forget");
var forgetSteering = new WallSteering();
forgetSteering.Step(MakeSteerQuery(forgetActor, 0, 0, false, _ => true));
forgetSteering.Clear(forgetActor);
var freshQuery = MakeSteerQuery(forgetActor, 0, 0, false, _ => true);
freshQuery.ForwardX = -0.2588;
freshQuery.ForwardZ = 0.9659;
Check(forgetSteering.Step(freshQuery).DeviationDegrees < 0,
    "clearing the steering state lets the smaller-turn tie-break decide again");

// The G2 companion sheet: the chase carries the qualifier and the corner round-trip is events-only.
var wallsProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Enemy_Walls.events"));
bool wallsChaseUsesQualifier = false;
int wallsChaseBlocks = 0;
foreach (var wallsEvent in wallsProgram.Events)
{
    foreach (var wallsLine in wallsEvent.Body)
    {
        if (wallsLine.Words.Count < 2 || wallsLine.Words[0].Text != "move" ||
            wallsLine.Words[1].Text != "toward")
            continue;
        wallsChaseBlocks++;
        if (wallsLine.Words.Any(word => word.Text == "walls"))
            wallsChaseUsesQualifier = true;
    }
}
Check(wallsProgram.Events.Count == 7 && wallsChaseBlocks == 1 && wallsChaseUsesQualifier,
    "Enemy_Walls.events parses and its chase is the wall-aware move");

// ---- Task 7 G2 follow-up: facing, character spacing and hitched-frame movement ----

// `facing forward` is the second opt-in qualifier on the same chase, after `around walls`.
var wallsFaceSpec = ActionWords.Parse(
    RawWords(parser, "when me appears\n  move toward player speed 60 around walls facing forward\n"), _ => { });
Check(wallsFaceSpec.Verb == ActionVerb.Move && wallsFaceSpec.Thing == "player" &&
      wallsFaceSpec.AroundWalls && wallsFaceSpec.FaceForward &&
      wallsFaceSpec.HasNumber && Math.Abs(wallsFaceSpec.Number - 60) < 0.0001 &&
      wallsFaceSpec.Leftover.Count == 0,
    "`move toward player speed 60 around walls facing forward` parses both qualifiers");

var faceDefaultSpeed = ActionWords.Parse(
    RawWords(parser, "when me appears\n  move toward player facing forward\n"), _ => { });
Check(faceDefaultSpeed.FaceForward && faceDefaultSpeed.HasNumber &&
      Math.Abs(faceDefaultSpeed.Number - 5) < 0.0001 &&
      !faceDefaultSpeed.AroundWalls && faceDefaultSpeed.Leftover.Count == 0,
    "`facing forward` alone keeps the default speed and the straight line");

var faceStraight = ActionWords.Parse(
    RawWords(parser, "when me appears\n  move toward player speed 60 facing forward\n"), _ => { });
Check(faceStraight.FaceForward && !faceStraight.AroundWalls &&
      Math.Abs(faceStraight.Number - 60) < 0.0001 && faceStraight.Leftover.Count == 0,
    "`move toward ... speed 60 facing forward` faces the walk without wall steering");

var plainMove = ActionWords.Parse(
    RawWords(parser, "when me appears\n  move forward speed 5\n"), _ => { });
Check(!plainMove.FaceForward && plainMove.Verb == ActionVerb.Move,
    "`facing forward` stays opt-in - a plain move does not turn the body");

var faceThenWalls = ActionWords.Parse(
    RawWords(parser, "when me appears\n  move toward player facing forward around walls\n"), _ => { });
Check(faceThenWalls.FaceForward && !faceThenWalls.AroundWalls && faceThenWalls.Leftover.Count > 0,
    "the qualifier order is fixed: `facing forward` comes after `around walls`");

// Separation: two bodies only react inside radius + neighbourRadius + Gap.
var farNeighbour = new List<SeparationNeighbour>
{
    new SeparationNeighbour { X = 100, Z = 0, Radius = 1 },
};
Check(!Separation.Push(0, 0, 1, farNeighbour, 1, 0, out _, out _, out _),
    "a neighbour outside radius + radius + gap produces no push");
Check(!Separation.Push(0, 0, 1, null, 1, 0, out _, out _, out _),
    "no neighbours means no push");

// Dead ahead: the escape is sideways, never a reversal.
var aheadNeighbour = new List<SeparationNeighbour>
{
    new SeparationNeighbour { X = 5, Z = 0, Radius = 1 },
};
bool aheadPush = Separation.Push(0, 0, 1, aheadNeighbour, 1, 0,
    out double aheadPushX, out double aheadPushZ, out double aheadWeight);
Check(aheadPush && Math.Abs(aheadPushX) < 0.001 && Math.Abs(aheadPushZ + 1) < 0.001 &&
      aheadWeight > 0 && aheadWeight < 1,
    "a neighbour dead ahead pushes exactly sideways (the actor sidesteps, never reverses)");

// A neighbour off to one side pushes away from it; weight grows as the overlap deepens.
var sideNeighbour = new List<SeparationNeighbour>
{
    new SeparationNeighbour { X = 5, Z = 3, Radius = 1 },
};
bool sidePush = Separation.Push(0, 0, 1, sideNeighbour, 1, 0,
    out double sidePushX, out double sidePushZ, out double sideWeight);
Check(sidePush && Math.Abs(sidePushX) < 0.001 && sidePushZ < -0.9,
    "a neighbour ahead-and-to-the-side pushes to the opposite side");

var touchingNeighbour = new List<SeparationNeighbour>
{
    new SeparationNeighbour { X = 2, Z = 0, Radius = 1 },
};
Separation.Push(0, 0, 1, touchingNeighbour, 1, 0, out _, out _, out double touchWeight);
Check(touchWeight > sideWeight && touchWeight <= 1.0,
    "the push weight grows as the overlap deepens and never exceeds 1");

var behindNeighbour = new List<SeparationNeighbour>
{
    new SeparationNeighbour { X = -5, Z = 0, Radius = 1 },
};
Check(!Separation.Push(0, 0, 1, behindNeighbour, 1, 0, out _, out _, out _),
    "a neighbour already behind the actor produces nothing (no reversing)");

var stackedNeighbour = new List<SeparationNeighbour>
{
    new SeparationNeighbour { X = 0, Z = 0, Radius = 1 },
};
bool stackedPush = Separation.Push(0, 0, 1, stackedNeighbour, 0, 1,
    out double stackedPushX, out double stackedPushZ, out _);
Check(stackedPush && Math.Abs(stackedPushX - 1) < 0.001 && Math.Abs(stackedPushZ) < 0.001,
    "two bodies on the exact same spot separate deterministically toward the actor's right");

// BlendHeading: zero push is byte-for-byte unchanged, any push stays a unit heading.
Separation.BlendHeading(1, 0, 0, 1, 0, out double untouchedX, out double untouchedZ);
Check(Math.Abs(untouchedX - 1) < 1e-9 && Math.Abs(untouchedZ) < 1e-9,
    "a zero-weight push leaves the walk heading exactly as it was");
Separation.BlendHeading(1, 0, 0, 1, 1, out double blendedX, out double blendedZ);
Check(Math.Abs(Math.Sqrt(blendedX * blendedX + blendedZ * blendedZ) - 1) < 1e-9 &&
      blendedX > 0.7 && blendedZ > 0.5 && blendedX < 1,
    "a full-weight push bends the heading sideways and keeps it normalized");

// MoveStep: a normal frame is untouched, a hitch is clamped in both directions.
Check(Math.Abs(PhysicsMovement.MoveStep(100, 0.016) - 1.6) < 1e-9,
    "an ordinary frame's step is speed x deltaTime");
Check(Math.Abs(PhysicsMovement.MoveStep(100, 1.0) - PhysicsMovement.MaxStepPerTick) < 1e-9,
    "a hitched frame is clamped to the per-tick cap");
Check(Math.Abs(PhysicsMovement.MoveStep(-100, 1.0) + PhysicsMovement.MaxStepPerTick) < 1e-9,
    "a negative (reverse) step is clamped too");
Check(PhysicsMovement.MoveStep(100, 0) == 0 && PhysicsMovement.MoveStep(100, -1) == 0,
    "no time (or a negative delta) moves nothing");

// Both shipped chases ask for the body to face its walk.
static bool ChaseFacesForward(ProgramFile program)
{
    foreach (var chaseEvent in program.Events)
        foreach (var chaseLine in chaseEvent.Body)
            if (chaseLine.Words.Count >= 2 && chaseLine.Words[0].Text == "move" &&
                chaseLine.Words[1].Text == "toward" &&
                !chaseLine.Words.Any(word => word.Text == "forward"))
                return false;
    return true;
}
var losChaseProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Enemy_LOS.events"));
Check(ChaseFacesForward(wallsProgram) && ChaseFacesForward(losChaseProgram),
    "both enemy sheets chase with `facing forward`");
    }
}
