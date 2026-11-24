using Game;
using System.Text;
using System.Text.Json;

// Aim, tech values, buffs, research, cooldowns, timers and example content.
partial class Program
{
    static void RunRtsOrderTests()
    {
// ------------------------------------------------------------------
// Task 27 Part A: target-pick mode (`aim`) and the `damage area` primitive
// ------------------------------------------------------------------

var aimProg = parser.Parse("when Q is pressed\n  aim \"psi storm\"\n");
var aimSpec = ActionWords.Parse(((RawActionNode)aimProg.Events[0].Body[0].Statement!).Words, _ => { });
Check(aimSpec.Verb == ActionVerb.Aim && aimSpec.Ability == "psi storm",
    "`aim \"psi storm\"` parses as Aim with the ability name");
Check((aimSpec.Accepts & TargetAccepts.Point) != 0 && (aimSpec.Accepts & TargetAccepts.Unit) != 0,
    "`aim` accepts a point or a unit by default");

var aimPoint = parser.Parse("when Q is pressed\n  aim \"psi storm\" at a point for 6 seconds\n");
var aimPointSpec = ActionWords.Parse(((RawActionNode)aimPoint.Events[0].Body[0].Statement!).Words, _ => { });
Check(aimPointSpec.Verb == ActionVerb.Aim && aimPointSpec.Accepts == TargetAccepts.Point &&
      Math.Abs(aimPointSpec.Duration - 6) < 0.0001,
    "`aim ... at a point for 6 seconds` narrows the kind and the timeout");

var aimSelf = parser.Parse("when Q is pressed\n  aim \"stim\" at me\n");
var aimSelfSpec = ActionWords.Parse(((RawActionNode)aimSelf.Events[0].Body[0].Statement!).Words, _ => { });
Check(aimSelfSpec.Verb == ActionVerb.Aim && aimSelfSpec.Accepts == TargetAccepts.Me,
    "`aim ... at me` accepts only the caster");

var cancelAimProg = parser.Parse("when Escape is pressed\n  cancel aim\n");
var cancelAimSpec = ActionWords.Parse(((RawActionNode)cancelAimProg.Events[0].Body[0].Statement!).Words, _ => { });
Check(cancelAimSpec.Verb == ActionVerb.CancelAim, "`cancel aim` parses as CancelAim");

var damageAreaProg = parser.Parse("when Q is pressed\n  damage area around Mouse by 30 for radius 180\n");
var damageAreaSpec = ActionWords.Parse(((RawActionNode)damageAreaProg.Events[0].Body[0].Statement!).Words, _ => { });
Check(damageAreaSpec.Verb == ActionVerb.DamageArea && damageAreaSpec.Thing == "Mouse" &&
      Math.Abs(damageAreaSpec.Number - 30) < 0.0001 && Math.Abs(damageAreaSpec.Radius - 180) < 0.0001,
    "`damage area around Mouse by 30 for radius 180` carries its spot, amount and radius");

var damageAimProg = parser.Parse("when my aim picks a target\n  damage area around my aim target by 30 for radius 180\n");
var damageAimSpec = ActionWords.Parse(((RawActionNode)damageAimProg.Events[0].Body[0].Statement!).Words, _ => { });
Check(damageAimSpec.Verb == ActionVerb.DamageArea && damageAimSpec.Thing == "my aim target",
    "`damage area around my aim target` reads the pick");

// ---- Task 9 F2: typed damage ----
var typedHitProg = parser.Parse("when Q is pressed\n  damage other by 20 fire\n");
var typedHitSpec = ActionWords.Parse(((RawActionNode)typedHitProg.Events[0].Body[0].Statement!).Words, _ => { });
Check(typedHitSpec.Verb == ActionVerb.Damage && typedHitSpec.Thing == "other" &&
      Math.Abs(typedHitSpec.Number - 20) < 0.0001 && typedHitSpec.Type == "fire" &&
      typedHitSpec.Leftover.Count == 0,
    "`damage other by 20 fire` is one typed hit on one target");

var plainHitProg = parser.Parse("when Q is pressed\n  damage Mouse by 30\n");
var plainHitSpec = ActionWords.Parse(((RawActionNode)plainHitProg.Events[0].Body[0].Statement!).Words, _ => { });
Check(plainHitSpec.Verb == ActionVerb.Damage && plainHitSpec.Thing == "Mouse" && !plainHitSpec.HasType &&
      Math.Abs(plainHitSpec.Number - 30) < 0.0001 && plainHitSpec.Leftover.Count == 0,
    "`damage <target> by <n>` needs no type");

var poisonHitProg = parser.Parse("when Q is pressed\n  damage my aim target by 25 poison\n");
var poisonHitSpec = ActionWords.Parse(((RawActionNode)poisonHitProg.Events[0].Body[0].Statement!).Words, _ => { });
Check(poisonHitSpec.Verb == ActionVerb.Damage && poisonHitSpec.Thing == "my aim target" &&
      poisonHitSpec.Type == "poison" && Math.Abs(poisonHitSpec.Number - 25) < 0.0001,
    "`damage my aim target by 25 poison` hits the unit the aim picked");

var typedAreaProg = parser.Parse("when my aim picks a target\n  damage area around my aim target by 30 fire for radius 180\n");
var typedAreaSpec = ActionWords.Parse(((RawActionNode)typedAreaProg.Events[0].Body[0].Statement!).Words, _ => { });
Check(typedAreaSpec.Verb == ActionVerb.DamageArea && typedAreaSpec.Type == "fire" &&
      Math.Abs(typedAreaSpec.Radius - 180) < 0.0001 && typedAreaSpec.Leftover.Count == 0,
    "`damage area ... by 30 fire for radius 180` carries the type into the splash");

// The pure half: a type meets its own resist, then armor, shield and health.
var damageTypeVars = new EventVariables();
var fireTank = new FakeActor("FireTank");
HealthManager.Set(damageTypeVars, fireTank, "MaxHealth", 100);
HealthManager.Set(damageTypeVars, fireTank, "Health", 100);
HealthManager.Set(damageTypeVars, fireTank, "Armor", 5);
HealthManager.Set(damageTypeVars, fireTank, "MaxShield", 10);
HealthManager.Set(damageTypeVars, fireTank, "Shield", 10);
damageTypeVars.SetLocal(fireTank, "FireResist", ValueBox.OfNumber(50));
Check(DamageTypes.ResistStat("fire") == "FireResist" && DamageTypes.ResistStat("Cold") == "ColdResist" &&
      DamageTypes.ResistStat("poison") == "PoisonResist" && DamageTypes.ResistStat("") == "",
    "a damage type reads its own `<Type>Resist` stat");
Check(Math.Abs(DamageTypes.Mitigate(damageTypeVars, fireTank, 30, "fire") - 15) < 1e-9 &&
      Math.Abs(DamageTypes.Mitigate(damageTypeVars, fireTank, 30, "steel") - 30) < 1e-9,
    "`my FireResist 50` halves 30 fire, and a type it does not resist is untouched");
var fireHit = DamageTypes.Apply(damageTypeVars, fireTank, 30, "fire");
Check(Math.Abs(fireHit.AbsorbedByShield - 10) < 1e-9 && fireHit.HealthLost == 0 &&
      damageTypeVars.GetLocal(fireTank, "Health").AsNumber() == 100,
    "the resisted 15 then spends armor (5) and the 10 shield, leaving health untouched");

var steelVars = new EventVariables();
var steelTank = new FakeActor("SteelTank");
HealthManager.Set(steelVars, steelTank, "MaxHealth", 100);
HealthManager.Set(steelVars, steelTank, "Health", 100);
HealthManager.Set(steelVars, steelTank, "Armor", 5);
steelVars.SetLocal(steelTank, "FireResist", ValueBox.OfNumber(50));
var steelHit = DamageTypes.Apply(steelVars, steelTank, 30, "steel");
var fireOnSteelTank = DamageTypes.Apply(steelVars, steelTank, 30, "fire");
Check(steelHit.HealthLost == 25 && fireOnSteelTank.HealthLost == 10 &&
      steelVars.GetLocal(steelTank, "Health").AsNumber() == 65,
    "steel ignores `FireResist`: 25 off health where the same fire hit takes 10");

// Splash: every victim meets its own resistance with the same type.
var splashVars = new EventVariables();
var fireWarded = new FakeActor("FireWarded");
var coldWarded = new FakeActor("ColdWarded");
foreach (var warded in new[] { fireWarded, coldWarded })
{
    HealthManager.Set(splashVars, warded, "MaxHealth", 100);
    HealthManager.Set(splashVars, warded, "Health", 100);
}
splashVars.SetLocal(fireWarded, "FireResist", ValueBox.OfNumber(50));
splashVars.SetLocal(coldWarded, "ColdResist", ValueBox.OfNumber(50));
var fireOnWarded = DamageTypes.Apply(splashVars, fireWarded, 30, "fire");
var fireOnCold = DamageTypes.Apply(splashVars, coldWarded, 30, "fire");
Check(fireOnWarded.HealthLost == 15 && fireOnCold.HealthLost == 30,
    "a typed splash spends each victim's own resistance (fire hits the fire-warded unit for half)");

var immuneVars = new EventVariables();
var elemental = new FakeActor("Elemental");
HealthManager.Set(immuneVars, elemental, "MaxHealth", 100);
HealthManager.Set(immuneVars, elemental, "Health", 100);
immuneVars.SetLocal(elemental, "FireResist", ValueBox.OfNumber(999));
var immuneHit = DamageTypes.Apply(immuneVars, elemental, 30, "fire");
Check(immuneHit.HealthLost == 0 && immuneVars.GetLocal(elemental, "Health").AsNumber() == 100,
    "`my FireResist 999` is immunity, never healing");

var aimTriggerProg = parser.Parse("when my aim picks a target\n  set Picked to 1\n");
var aimTriggerDesc = TriggerClassifier.Classify(aimTriggerProg.Events[0]);
Check(aimTriggerDesc.Kind == TriggerKind.AimPicked,
    "`when my aim picks a target` classifies to AimPicked");
var bareAimTrigger = parser.Parse("when aim picks a target\n  set Picked to 1\n");
Check(TriggerClassifier.Classify(bareAimTrigger.Events[0]).Kind == TriggerKind.AimPicked,
    "the bare `when aim picks a target` spelling classifies too");

var aimCondTokens = new List<Token>
{
    new Token { Type = TokenType.Word, Text = "my" },
    new Token { Type = TokenType.Word, Text = "aim" },
    new Token { Type = TokenType.Word, Text = "is" },
    new Token { Type = TokenType.Word, Text = "a" },
    new Token { Type = TokenType.Word, Text = "unit" },
};
Check(Conditions.Parse(aimCondTokens).Kind == ConditionKind.AimIsUnit,
    "`my aim is a unit` parses to AimIsUnit");

var aimValueProg = parser.Parse("when Q is pressed\n  set AimX to my aim x\n  set AimZ to my aim z\n  set AimName to my aim target\n");
var aimXNode = (SetNode)aimValueProg.Events[0].Body[0].Statement!;
var aimZNode = (SetNode)aimValueProg.Events[0].Body[1].Statement!;
var aimNameNode = (SetNode)aimValueProg.Events[0].Body[2].Statement!;
Check(aimXNode.Value is VariableValue ax && ax.Owner == "my" && ax.Name == "aim x" &&
      aimZNode.Value is VariableValue az && az.Name == "aim z" &&
      aimNameNode.Value is VariableValue aimNameVar && aimNameVar.Name == "aim target",
    "`my aim x` / `my aim z` / `my aim target` read as one variable each");

// The pure state: kinds, reach, validity, timeout, cancel.
var targeting = new TargetingManager();
var aimCaster = new FakeActor("HighTemplar");
var aimVictim = new FakeActor("Marine");
var aimSession = targeting.Begin(aimCaster, "psi storm", TargetAccepts.Point | TargetAccepts.Unit,
    300, 8, 0, 0);
Check(targeting.IsAiming && Math.Abs(aimSession.Remaining - 8) < 0.0001,
    "starting an aim arms it with its timeout");
Check(targeting.TryPick(aimCaster, aimVictim, 100, 500) == null && !aimSession.HasPick,
    "a pick outside the caster's reach is refused");
var landedPick = targeting.TryPick(aimCaster, aimVictim, 100, 100);
Check(landedPick != null && aimSession.HasPick && aimSession.PickIsUnit &&
      ReferenceEquals(aimSession.PickActor, aimVictim) && Math.Abs(aimSession.PickX - 100) < 0.0001,
    "an in-range unit pick lands and records the unit and point");
Check(!targeting.IsAiming && targeting.SessionOf(aimCaster) != null,
    "a landed pick stops the waiting mode but keeps the pick readable");
Check(targeting.TryPick(aimCaster, aimVictim, 0, 0) == null,
    "a finished aim refuses a second pick");

var pointOnlyAim = targeting.Begin(aimCaster, "blizzard", TargetAccepts.Point, 0, 8, 0, 0);
Check(targeting.TryPick(aimCaster, aimVictim, 10, 0) == null && !pointOnlyAim.HasPick,
    "a point-only aim refuses a unit");
Check(targeting.TryPick(aimCaster, 10, 0) != null && !pointOnlyAim.PickIsUnit,
    "a point-only aim accepts the ground and records no unit");

var selfAim = targeting.Begin(aimCaster, "stim", TargetAccepts.Me, 0, 8, 0, 0);
Check(targeting.TryPick(aimCaster, aimVictim, 0, 0) == null && !selfAim.HasPick,
    "a self aim refuses another unit");
Check(targeting.TryPick(aimCaster, aimCaster, 0, 0) != null,
    "a self aim accepts the caster");

var ruledAim = targeting.Begin(aimCaster, "psi storm", TargetAccepts.Unit, 0, 8, 0, 0, _ => false);
Check(targeting.TryPick(aimCaster, aimVictim, 0, 0) == null && !ruledAim.HasPick,
    "the session's validity rule can refuse a unit (matchup / fog)");

var reachAim = targeting.Begin(aimCaster, "psi storm", TargetAccepts.Unit, 100, 8, 0, 0);
targeting.MoveCaster(aimCaster, 500, 0);
Check(targeting.TryPick(aimCaster, aimVictim, 550, 0) != null,
    "the reach follows the caster when it moves");

var expiryAim = targeting.Begin(aimCaster, "psi storm", TargetAccepts.Unit, 0, 2, 0, 0);
Check(targeting.Tick(1).Count == 0 && targeting.IsAiming,
    "an aim survives a tick shorter than its timeout");
var expiredAims = targeting.Tick(1.5);
Check(expiredAims.Count == 1 && ReferenceEquals(expiredAims[0], aimCaster) && !targeting.IsAiming,
    "an aim lapses when its timeout runs out");

var cancelTargeting = new TargetingManager();
cancelTargeting.Begin(aimCaster, "psi storm", TargetAccepts.Unit, 0, 8, 0, 0);
Check(cancelTargeting.Cancel(aimCaster) && cancelTargeting.SessionOf(aimCaster) == null &&
      !cancelTargeting.IsAiming,
    "cancel aim drops the session");
Check(!cancelTargeting.Cancel(aimCaster), "cancelling when nothing is aiming answers false");

var replaceTargeting = new TargetingManager();
var firstAim = replaceTargeting.Begin(aimCaster, "psi storm", TargetAccepts.Unit, 0, 8, 0, 0);
var secondAim = replaceTargeting.Begin(aimCaster, "stim", TargetAccepts.Me, 0, 8, 0, 0);
Check(!ReferenceEquals(firstAim, secondAim) && ReferenceEquals(replaceTargeting.Current, secondAim) &&
      ReferenceEquals(replaceTargeting.SessionOf(aimCaster), secondAim),
    "a second aim replaces the first, so only one picker is ever live");
Check(new TargetingManager().Begin(aimCaster, "x", TargetAccepts.Unit, 0, 0, 0, 0).Timeout ==
      TargetingManager.DefaultTimeout,
    "an aim without a timeout uses the 8 second default");

// The trigger reaches the caster's sheet and carries the ability name.
var aimPushWorld = new FakeWorld();
var aimPushCaster = new FakeActor("HighTemplar");
var aimPushTarget = new FakeActor("Marine");
var aimPushEngine = FreshEngine(aimPushWorld);
aimPushEngine.AddSheet(aimPushCaster,
    parser.Parse("when my aim picks a target\n  set my Picked to 1\n  set my PickedTag to other's Tag\n"));
var aimPushStray = new FakeActor("Stray");
aimPushEngine.AddSheet(aimPushStray, parser.Parse("when my aim picks a target\n  set my StrayPicked to 1\n"));
aimPushEngine.SceneStarted("Level1");
aimPushEngine.Variables.SetLocal(aimPushTarget, "Tag", ValueBox.OfText("Marine"));
aimPushEngine.Tick(1.0);
aimPushEngine.RaisePush(aimPushCaster, new PushSignal
{
    Kind = TriggerKind.AimPicked,
    Name = "psi storm",
    Other = aimPushTarget,
});
aimPushEngine.Tick(1.1);
Check(aimPushEngine.Variables.GetLocal(aimPushCaster, "Picked").AsNumber() == 1,
    "`when my aim picks a target` runs on the caster's sheet");
Check(aimPushEngine.Variables.GetLocal(aimPushCaster, "PickedTag").AsText() == "Marine",
    "the picked unit arrives as `other`");
Check(aimPushEngine.Variables.GetLocal(aimPushStray, "StrayPicked").IsNone() ||
      aimPushEngine.Variables.GetLocal(aimPushStray, "StrayPicked").AsNumber() == 0,
    "another actor's sheet does not hear the pick");

Check(WordRegistry.All.Any(entry => entry.Kind == "trigger" && entry.Word == "when my aim picks a target"),
    "the word book lists the aim trigger");
Check(WordRegistry.All.Any(entry => entry.Kind == "action" && entry.Word == "aim"),
    "the word book lists `aim`");
Check(WordRegistry.All.Any(entry => entry.Kind == "action" && entry.Word == "damage" &&
      entry.AltShape.Contains("damage <target> by <n> <type>", StringComparison.Ordinal)),
    "the word book lists the typed direct damage form");
Check(WordRegistry.All.Any(entry => entry.Kind == "action" && entry.Word == "damage" &&
      entry.Example.Contains("damage area", StringComparison.Ordinal)),
    "the word book lists `damage area`");

// ------------------------------------------------------------------
// Task 27 Part B — per-player tech and weapon values
// ------------------------------------------------------------------

var techVars = new EventVariables();
Check(Tech.LevelOf(techVars, 0, "UpgradeStim") == 0,
    "a tech level nobody wrote reads 0");
techVars.SetGlobal("Player2 UpgradeStim", ValueBox.OfNumber(1));
Check(Tech.LevelOf(techVars, 1, "UpgradeStim") == 1 &&
      Tech.LevelOf(techVars, 0, "UpgradeStim") == 0,
    "`Player2 UpgradeStim` is player 2's level alone");
Tech.SetLevel(techVars, 0, "UpgradeStim", 3);
Check(Tech.LevelOf(techVars, 0, "UpgradeStim") == 3 &&
      Tech.LevelOf(techVars, 1, "UpgradeStim") == 1,
    "SetLevel writes that player's global and leaves the other alone");
techVars.SetGlobal("Player1 UpgradeStim", ValueBox.OfNumber(-2));
Check(Tech.LevelOf(techVars, 0, "UpgradeStim") == 0,
    "a negative level reads as 0 — research only goes up");

// The parser joins `Player2 UpgradeStim` (and the run-together spelling) into one global.
var techProgram = parser.Parse(@"when game starts
  set Player2 UpgradeStim to 1
  set Player1 PistolDamage to 4
  set Player2 PistolDamageBonusMultiplier to 1.5
  set Player1UpgradeArmor to 2
  set Player1 Score to 5");
CheckStrings("Player2 UpgradeStim",
    ((SetNode)techProgram.Events[0].Body[0].Statement).Target.Name,
    "`set Player2 UpgradeStim to 1` parses as one global");
CheckStrings("Player1 PistolDamage",
    ((SetNode)techProgram.Events[0].Body[1].Statement).Target.Name,
    "`set Player1 PistolDamage to 4` parses as one global");
CheckStrings("Player2 PistolDamageBonusMultiplier",
    ((SetNode)techProgram.Events[0].Body[2].Statement).Target.Name,
    "the per-player multiplier global parses too");
CheckStrings("Player1 UpgradeArmor",
    ((SetNode)techProgram.Events[0].Body[3].Statement).Target.Name,
    "the run-together `Player1UpgradeArmor` reads as the same variable");
CheckStrings("Player1 Score",
    ((SetNode)techProgram.Events[0].Body[4].Statement).Target.Name,
    "`Player1 Score` keeps the Players spelling");

// A condition reads the level research raised (conditions gate the event, so the level is
// already there when the sheet runs).
var techCondEngine = FreshEngine(new FakeWorld());
techCondEngine.Variables.SetGlobal("Player2 UpgradeStim", ValueBox.OfNumber(1));
techCondEngine.AddSheet(new GlobalHost(), parser.Parse(@"when game starts
  if Player2 UpgradeStim is 1
  set Seen to Seen + 1"));
techCondEngine.SessionStarted();
techCondEngine.Tick(0);
Check(techCondEngine.Variables.GetGlobal("Seen").AsNumber() == 1,
    "`if Player2 UpgradeStim is 1` reads the per-player level");

// Weapons: base × multiplier + bonus, per player.
var techWeaponVars = new EventVariables();
Check(WeaponData.Effective(techWeaponVars, 0, "Pistol", "Damage").AsNumber() == 10,
    "an un-upgraded pistol keeps its base damage");
techWeaponVars.SetGlobal("Player1 PistolDamage", ValueBox.OfNumber(4));
Check(WeaponData.Effective(techWeaponVars, 0, "Pistol", "Damage").AsNumber() == 14,
    "`Player1 PistolDamage` is a bonus on that player's damage");
Check(WeaponData.Effective(techWeaponVars, 1, "Pistol", "Damage").AsNumber() == 10,
    "player 1's bonus never buffs player 2's guns");
techWeaponVars.SetGlobal("Player2 PistolDamageBonusMultiplier", ValueBox.OfNumber(1.5));
techWeaponVars.SetGlobal("Player2 PistolDamage", ValueBox.OfNumber(2));
Check(WeaponData.Effective(techWeaponVars, 1, "Pistol", "Damage").AsNumber() == 17,
    "base × multiplier + bonus (10 × 1.5 + 2)");
Check(WeaponData.Effective(techWeaponVars, 1, "Pistol", "FireRate").AsNumber() == 0.25,
    "a field with no player value keeps its base");
techWeaponVars.SetGlobal("Player2 PistolBullet", ValueBox.OfText("Rocket"));
CheckStrings("Rocket", WeaponData.Effective(techWeaponVars, 1, "Pistol", "Bullet").AsText(),
    "a text field takes a per-player override");
CheckStrings("Bullet", WeaponData.Effective(techWeaponVars, 0, "Pistol", "Bullet").AsText(),
    "the other player keeps the shared bullet type");
WeaponData.TryGet(techWeaponVars, "Pistol", out WeaponStats plainPistol);
Check(plainPistol != null && plainPistol.Damage == 10 &&
      WeaponData.Effective(techWeaponVars, 0, "Pistol", "Damage").AsNumber() == 14,
    "WeaponData.events keeps the base numbers, the player values sit on top");

// The acting unit's player comes from the fog, falling back to `my Player`.
var techWorld = new FakeWorld();
var techMarine = new FakeActor("Marine");
techWorld.AddActor(techMarine);
var techEngine = FreshEngine(techWorld);
techEngine.Variables.SetLocal(techMarine, "Weapon", ValueBox.OfText("Pistol"));
techEngine.Fog.SetActor(techMarine, 1, 0, 0, 100);
techEngine.Variables.SetGlobal("Player2 PistolDamage", ValueBox.OfNumber(5));
var techContext = new EventContext
{
    Me = techMarine,
    Variables = techEngine.Variables,
    Runtime = techEngine,
};
Check(Tech.PlayerIndexOf(techContext) == 1,
    "the fog's player is the acting unit's player");
var scopedPistol = WeaponData.ForActor(techContext);
Check(scopedPistol != null && scopedPistol.Damage == 15,
    "`spawn Bullet` stamps the shooter's own damage (10 + 5)");

var techFallback = new FakeActor("Gunner");
techEngine.Variables.SetLocal(techFallback, "Player", ValueBox.OfNumber(1));
techEngine.Variables.SetLocal(techFallback, "Weapon", ValueBox.OfText("Pistol"));
var techFallbackContext = new EventContext
{
    Me = techFallback,
    Variables = techEngine.Variables,
    Runtime = techEngine,
};
Check(Tech.PlayerIndexOf(techFallbackContext) == 1 &&
      WeaponData.ForActor(techFallbackContext).Damage == 15,
    "a unit the fog does not know falls back to `my Player`");
var techLocal = new FakeActor("Worker");
techEngine.Variables.SetLocal(techLocal, "Weapon", ValueBox.OfText("Pistol"));
var techLocalContext = new EventContext
{
    Me = techLocal,
    Variables = techEngine.Variables,
    Runtime = techEngine,
};
Check(Tech.PlayerIndexOf(techLocalContext) == 0 &&
      WeaponData.ForActor(techLocalContext).Damage == 10,
    "a unit with no player is player 1 and keeps the base damage");

// ------------------------------------------------------------------
// Task 27 Part C — buffs and debuffs
// ------------------------------------------------------------------

BuffInstance NewBuff(string name, double duration, BuffRule rule, string stat, double amount,
    double multiplier = 1, bool multiply = false)
{
    var instance = new BuffInstance { Name = name, Duration = duration, Rule = rule };
    var modifier = new BuffModifier { Stat = stat };
    if (multiply)
    {
        modifier.Multiplier = multiplier;
        modifier.HasMultiplier = true;
    }
    else
    {
        modifier.Amount = amount;
        modifier.HasAmount = true;
    }
    instance.Modifiers.Add(modifier);
    return instance;
}

var buffVars = new EventVariables();
var buffMarine = new FakeActor("Marine");
buffVars.SetLocal(buffMarine, "Speed", ValueBox.OfNumber(100));
var buffs = new Buffs();
Check(buffs.Add(buffVars, buffMarine, NewBuff("stim", 8, BuffRule.Refresh, "Speed", 40), out bool stimStarted) &&
      stimStarted,
    "a buff starts and reports the start");
Check(buffVars.GetLocal(buffMarine, "Speed").AsNumber() == 140 &&
      buffVars.GetLocal(buffMarine, "BaseSpeed").AsNumber() == 100,
    "the buff writes the aggregate and records the base (100 + 40)");
Check(Math.Abs(buffs.TimeLeft(buffMarine, "stim") - 8) < 0.0001,
    "`my \"stim\" time left` reads the full duration");

// Refresh: a second press restarts the timer without doubling the bonus.
Check(buffs.Add(buffVars, buffMarine, NewBuff("stim", 8, BuffRule.Refresh, "Speed", 40), out bool refreshed) &&
      !refreshed,
    "a refreshed buff runs on but reports no new start");
var stimEnds = buffs.Tick(buffVars, 3);
Check(stimEnds.Count == 0 && Math.Abs(buffs.TimeLeft(buffMarine, "stim") - 5) < 0.0001 &&
      buffVars.GetLocal(buffMarine, "Speed").AsNumber() == 140,
    "refresh keeps one copy: the timer counts down and the bonus is not doubled");

// Stack: two copies add up.
var stackBuffs = new Buffs();
var stackVars = new EventVariables();
var stackMarine = new FakeActor("Stacker");
stackVars.SetLocal(stackMarine, "Speed", ValueBox.OfNumber(100));
stackBuffs.Add(stackVars, stackMarine, NewBuff("stim", 8, BuffRule.Stack, "Speed", 40), out _);
stackBuffs.Add(stackVars, stackMarine, NewBuff("stim", 8, BuffRule.Stack, "Speed", 40), out bool stackedStarted);
Check(stackedStarted && stackBuffs.CountOf(stackMarine, "stim") == 2 &&
      stackVars.GetLocal(stackMarine, "Speed").AsNumber() == 180,
    "`stack` runs a second copy and the bonuses add up");

// Ignore: while one runs, the second is refused.
var ignoreBuffs = new Buffs();
var ignoreVars = new EventVariables();
var ignoreMarine = new FakeActor("Ignorer");
ignoreVars.SetLocal(ignoreMarine, "Armor", ValueBox.OfNumber(1));
ignoreBuffs.Add(ignoreVars, ignoreMarine, NewBuff("shield", 8, BuffRule.Ignore, "Armor", 3), out _);
Check(!ignoreBuffs.Add(ignoreVars, ignoreMarine, NewBuff("shield", 8, BuffRule.Ignore, "Armor", 3), out _) &&
      ignoreVars.GetLocal(ignoreMarine, "Armor").AsNumber() == 4,
    "`ignore` refuses a second copy while the first runs");

// Overlapping buffs on one stat: base × multipliers + amounts.
var mixBuffs = new Buffs();
var mixVars = new EventVariables();
var mixMarine = new FakeActor("Mixer");
mixVars.SetLocal(mixMarine, "Speed", ValueBox.OfNumber(100));
mixBuffs.Add(mixVars, mixMarine, NewBuff("adrenaline", 8, BuffRule.Refresh, "Speed", 0, 1.5, true), out _);
mixBuffs.Add(mixVars, mixMarine, NewBuff("haste", 8, BuffRule.Refresh, "Speed", 40), out _);
Check(mixVars.GetLocal(mixMarine, "Speed").AsNumber() == 190,
    "overlapping buffs combine as base × multipliers + amounts (100 × 1.5 + 40)");
Check(mixBuffs.Remove(mixVars, mixMarine, "adrenaline") &&
      Math.Abs(mixVars.GetLocal(mixMarine, "Speed").AsNumber() - 140) < 0.0001,
    "ending one buff leaves the other's bonus in place");
Check(!mixBuffs.Remove(mixVars, mixMarine, "nothing"),
    "removing a buff that is not running answers false");

// Expiry restores every stat and drops the Base<Stat> helper.
var expiryBuffs = new Buffs();
var expiryVars = new EventVariables();
var expiryMarine = new FakeActor("Expirer");
expiryVars.SetLocal(expiryMarine, "Speed", ValueBox.OfNumber(100));
expiryVars.SetLocal(expiryMarine, "MaxHealth", ValueBox.OfNumber(80));
expiryBuffs.Add(expiryVars, expiryMarine, NewBuff("stim", 0.5, BuffRule.Refresh, "Speed", 40), out _);
expiryBuffs.Add(expiryVars, expiryMarine, NewBuff("fortify", 0.5, BuffRule.Refresh, "Max Health", 20), out _);
Check(expiryVars.GetLocal(expiryMarine, "MaxHealth").AsNumber() == 100,
    "a two-word health stat is buffed through its canonical spelling");
var expiryEnds = expiryBuffs.Tick(expiryVars, 0.6);
Check(expiryEnds.Count == 2 && expiryVars.GetLocal(expiryMarine, "Speed").AsNumber() == 100 &&
      expiryVars.GetLocal(expiryMarine, "MaxHealth").AsNumber() == 80,
    "expiry restores every buffed stat and reports each end");
Check(!expiryVars.HasLocal(expiryMarine, "BaseSpeed") &&
      !expiryVars.HasLocal(expiryMarine, "BaseMaxHealth"),
    "the Base<Stat> helper goes away with the buff");
Check(expiryBuffs.Tick(expiryVars, 1).Count == 0 && expiryBuffs.ActiveNames(expiryMarine).Count == 0,
    "an expired buff is not reported twice");

// A sheet's own BaseSpeed comes back, and Clear restores everything.
var savedVars = new EventVariables();
var savedActor = new FakeActor("Saver");
savedVars.SetLocal(savedActor, "Speed", ValueBox.OfNumber(100));
savedVars.SetLocal(savedActor, "BaseSpeed", ValueBox.OfNumber(90));
var savedBuffs = new Buffs();
savedBuffs.Add(savedVars, savedActor, NewBuff("stim", 1, BuffRule.Refresh, "Speed", 40), out _);
Check(savedVars.GetLocal(savedActor, "BaseSpeed").AsNumber() == 100,
    "the buff records the pre-buff value as BaseSpeed");
savedBuffs.Tick(savedVars, 1.5);
Check(savedVars.GetLocal(savedActor, "BaseSpeed").AsNumber() == 90,
    "a sheet's own BaseSpeed is restored when the buff ends");

var clearVars = new EventVariables();
var clearActor = new FakeActor("Cleared");
clearVars.SetLocal(clearActor, "Speed", ValueBox.OfNumber(100));
var clearBuffs = new Buffs();
clearBuffs.Add(clearVars, clearActor, NewBuff("stim", 8, BuffRule.Refresh, "Speed", 40), out _);
clearBuffs.Clear(clearVars, clearActor);
Check(clearVars.GetLocal(clearActor, "Speed").AsNumber() == 100 && !clearBuffs.IsActive(clearActor, "stim"),
    "Clear ends an actor's buffs and puts its stats back");
// A destroyed actor's buffs must stop existing too: nothing left to tick, nothing left to
// rewrite, and no `when buff ... ends` fired for an actor that is already gone.
clearVars.SetLocal(clearActor, "Speed", ValueBox.OfNumber(7));
Check(clearBuffs.Tick(clearVars, 30).Count == 0 &&
      clearBuffs.ActiveActors().Count == 0 &&
      clearVars.GetLocal(clearActor, "Speed").AsNumber() == 7,
    "after Clear the manager never ticks or rewrites that actor again");

// A sheet that never buffs keeps writing `my Speed` by hand.
var plainVars = new EventVariables();
var plainActor = new FakeActor("Walker");
plainVars.SetLocal(plainActor, "Speed", ValueBox.OfNumber(55));
new Buffs().Tick(plainVars, 1);
Check(plainVars.GetLocal(plainActor, "Speed").AsNumber() == 55 &&
      !plainVars.HasLocal(plainActor, "BaseSpeed"),
    "a sheet that never adds a buff is untouched");

// The words: add / remove, defaults, rules and modifiers.
var addBuffProgram = parser.Parse("when Q is pressed\n  add buff \"stim\" to me for 8 seconds adding 40 to my Speed\n");
var addBuffSpec = ActionWords.Parse(
    ((RawActionNode)addBuffProgram.Events[0].Body[0].Statement!).Words, _ => { });
Check(addBuffSpec.Verb == ActionVerb.AddBuff && addBuffSpec.BuffName == "stim" &&
      addBuffSpec.To == "me" && Math.Abs(addBuffSpec.Duration - 8) < 1e-9 &&
      addBuffSpec.BuffModifiers.Count == 1 && addBuffSpec.BuffModifiers[0].Stat == "Speed",
    "`add buff \"stim\" to me for 8 seconds adding 40 to my Speed` parses");

var multiplyBuffProgram = parser.Parse(
    "when Q is pressed\n  add buff \"stim\" for 6 seconds stack multiplying my Speed by 1.5\n");
var multiplyBuffSpec = ActionWords.Parse(
    ((RawActionNode)multiplyBuffProgram.Events[0].Body[0].Statement!).Words, _ => { });
Check(multiplyBuffSpec.Verb == ActionVerb.AddBuff && multiplyBuffSpec.To == "me" &&
      multiplyBuffSpec.BuffRule == BuffRule.Stack &&
      multiplyBuffSpec.BuffModifiers.Count == 1 && multiplyBuffSpec.BuffModifiers[0].Multiply &&
      Math.Abs(multiplyBuffSpec.BuffModifiers[0].Number - 1.5) < 1e-9,
    "`add buff ... for 6 seconds stack multiplying my Speed by 1.5` parses");

var chainedBuffProgram = parser.Parse(
    "when Q is pressed\n  add buff \"stim\" to me for 8 seconds adding 40 to my Speed and multiplying my Speed by 1.5\n");
var chainedBuffSpec = ActionWords.Parse(
    ((RawActionNode)chainedBuffProgram.Events[0].Body[0].Statement!).Words, _ => { });
Check(chainedBuffSpec.BuffModifiers.Count == 2 &&
      !chainedBuffSpec.BuffModifiers[0].Multiply && chainedBuffSpec.BuffModifiers[1].Multiply,
    "modifier clauses chain with `and`");

var removeBuffProgram = parser.Parse("when Q is pressed\n  remove buff \"stim\" from other\n");
var removeBuffSpec = ActionWords.Parse(
    ((RawActionNode)removeBuffProgram.Events[0].Body[0].Statement!).Words, _ => { });
Check(removeBuffSpec.Verb == ActionVerb.RemoveBuff && removeBuffSpec.BuffName == "stim" &&
      removeBuffSpec.To == "other",
    "`remove buff \"stim\" from other` parses");

string shortenHint = "";
Action<string> GrabShortHint = message => shortenHint = message;
var bareBuffProgram = parser.Parse("when Q is pressed\n  add buff \"stim\" to me\n");
var bareBuffSpec = ActionWords.Parse(
    ((RawActionNode)bareBuffProgram.Events[0].Body[0].Statement!).Words, GrabShortHint);
Check(bareBuffSpec.Verb == ActionVerb.Unknown && shortenHint.Contains("duration"),
    "`add buff` without a duration explains the shape");

// Triggers and the value form.
var buffStartProgram = parser.Parse("when buff \"stim\" starts\n  set Started to 1\n");
var buffStartDesc = TriggerClassifier.Classify(buffStartProgram.Events[0]);
Check(buffStartDesc.Kind == TriggerKind.BuffStarts && buffStartDesc.RequireName == "stim",
    "`when buff \"stim\" starts` classifies to BuffStarts with the name");
var buffEndProgram = parser.Parse("when buff \"stim\" ends\n  set Done to 1\n");
var buffEndDesc = TriggerClassifier.Classify(buffEndProgram.Events[0]);
Check(buffEndDesc.Kind == TriggerKind.BuffEnds && buffEndDesc.RequireName == "stim",
    "`when buff \"stim\" ends` classifies to BuffEnds");

var timeLeftProgram = parser.Parse("when game starts\n  set Left to my \"stim\" time left\n");
var timeLeftSet = (SetNode)timeLeftProgram.Events[0].Body[0].Statement!;
Check(timeLeftSet.Value is VariableValue timeLeftValue && timeLeftValue.Owner == "my" &&
      timeLeftValue.Name == "buff stim time left",
    "`my \"stim\" time left` reads as one variable");

// End to end: the word buffs a named actor, and both pushes land on its own sheet.
var buffWorld = new FakeWorld();
var buffCaster = new FakeActor("Medic");
var buffedMarine = new FakeActor("Marine");
buffWorld.AddActor(buffCaster);
buffWorld.AddActor(buffedMarine);
var buffEngine = FreshEngine(buffWorld);
buffEngine.AddSheet(buffedMarine, parser.Parse(@"when buff ""stim"" starts
  set my Started to 1
  set my StarterTag to other's Tag
when buff ""stim"" ends
  set my Ended to 1"));
buffEngine.Variables.SetLocal(buffedMarine, "Speed", ValueBox.OfNumber(100));
buffEngine.Variables.SetLocal(buffCaster, "Tag", ValueBox.OfText("Medic"));
var buffContext = new EventContext
{
    Me = buffCaster,
    Variables = buffEngine.Variables,
    Runtime = buffEngine,
};
var stimSpec = new ActionSpec { BuffName = "stim", To = "Marine", Duration = 1 };
stimSpec.BuffModifiers.Add(new BuffModifierWord { Stat = "Speed", Number = 40 });
Check(BuffCommands.ExecuteAdd(buffContext, stimSpec) &&
      buffEngine.Variables.GetLocal(buffedMarine, "Speed").AsNumber() == 140,
    "`add buff \"stim\" to Marine` buffs the named actor");
buffEngine.Tick(0);
Check(buffEngine.Variables.GetLocal(buffedMarine, "Started").AsNumber() == 1 &&
      buffEngine.Variables.GetLocal(buffedMarine, "StarterTag").AsText() == "Medic",
    "`when buff \"stim\" starts` runs on the buffed actor with the source as `other`");
buffEngine.Tick(1);
Check(buffEngine.Variables.GetLocal(buffedMarine, "Ended").AsNumber() == 1 &&
      buffEngine.Variables.GetLocal(buffedMarine, "Speed").AsNumber() == 100,
    "`when buff \"stim\" ends` runs when the timer runs out and the stat is restored");

Check(WordRegistry.All.Any(e => e.Kind == "action" && e.Word == "add buff"),
    "the word book lists `add buff`");
Check(WordRegistry.All.Any(e => e.Kind == "trigger" && e.Word.Contains("when buff")),
    "the word book lists the buff triggers");
Check(WordRegistry.All.Any(e => e.Kind == "value" && e.Word.Contains("time left")),
    "the word book lists the buff time-left value");

// ------------------------------------------------------------------
// Task 27 Part D: research queues and the Upgrades.events table
// ------------------------------------------------------------------

// Parser shapes: a quoted upgrade name, the acting-building form and both cancels.
var rdParse = parser.Parse("when game starts\n  research \"Stim Pack\" at Barracks\n  research \"Psi Storm\"\n  research StimPack\n  cancel research \"Stim Pack\" at Barracks\n  cancel research \"Psi Storm\"\n");
var rdAtSpec = ActionWords.Parse(((RawActionNode)rdParse.Events[0].Body[0].Statement!).Words, _ => { });
Check(rdAtSpec.Verb == ActionVerb.Research && rdAtSpec.Thing == "Stim Pack" && rdAtSpec.To == "Barracks",
    "`research \"Stim Pack\" at Barracks` parses to Research with the upgrade and building");
var rdOwnSpec = ActionWords.Parse(((RawActionNode)rdParse.Events[0].Body[1].Statement!).Words, _ => { });
Check(rdOwnSpec.Verb == ActionVerb.Research && rdOwnSpec.Thing == "Psi Storm" && rdOwnSpec.To.Length == 0,
    "`research \"Psi Storm\"` queues on the acting building");
var rdBareSpec = ActionWords.Parse(((RawActionNode)rdParse.Events[0].Body[2].Statement!).Words, _ => { });
Check(rdBareSpec.Verb == ActionVerb.Research && rdBareSpec.Thing == "StimPack",
    "an unquoted one-word upgrade name also parses");
var rdCancelSpec = ActionWords.Parse(((RawActionNode)rdParse.Events[0].Body[3].Statement!).Words, _ => { });
Check(rdCancelSpec.Verb == ActionVerb.CancelResearch && rdCancelSpec.Thing == "Stim Pack" &&
      rdCancelSpec.To == "Barracks",
    "`cancel research \"Stim Pack\" at Barracks` parses to CancelResearch");
var rdCancelOwnSpec = ActionWords.Parse(((RawActionNode)rdParse.Events[0].Body[4].Statement!).Words, _ => { });
Check(rdCancelOwnSpec.Verb == ActionVerb.CancelResearch && rdCancelOwnSpec.To.Length == 0,
    "`cancel research \"Psi Storm\"` keeps the acting building");

// Triggers: both researched forms, the bare edges and the queue edges.
var rdFinish = TriggerClassifier.Classify(parser.Parse("when Barracks finishes researching \"Stim Pack\"\n  set Done to 1\n").Events[0]);
Check(rdFinish.Kind == TriggerKind.ResearchFinished && rdFinish.RequireName == "Barracks" &&
      rdFinish.RequireUnit == "Stim Pack",
    "`when Barracks finishes researching \"Stim Pack\"` carries the building and upgrade");
var rdStart = TriggerClassifier.Classify(parser.Parse("when Barracks starts researching \"Stim Pack\"\n  set Done to 1\n").Events[0]);
Check(rdStart.Kind == TriggerKind.ResearchStarted && rdStart.RequireName == "Barracks" &&
      rdStart.RequireUnit == "Stim Pack",
    "`when Barracks starts researching \"Stim Pack\"` carries both names too");
Check(TriggerClassifier.Classify(parser.Parse("when research starts\n  set Done to 1\n").Events[0]).Kind == TriggerKind.ResearchStarted,
    "`when research starts` is the bare start edge");
Check(TriggerClassifier.Classify(parser.Parse("when research finishes\n  set Done to 1\n").Events[0]).Kind == TriggerKind.ResearchFinished,
    "`when research finishes` is the bare finish edge");
var rdBareEmpty = TriggerClassifier.Classify(parser.Parse("when research queue is empty\n  set Done to 1\n").Events[0]);
Check(rdBareEmpty.Kind == TriggerKind.ResearchQueueEmpty && rdBareEmpty.RequireName.Length == 0,
    "`when research queue is empty` listens to every building");
var rdNamedEmpty = TriggerClassifier.Classify(parser.Parse("when Barracks research queue is empty\n  set Done to 1\n").Events[0]);
Check(rdNamedEmpty.Kind == TriggerKind.ResearchQueueEmpty && rdNamedEmpty.RequireName == "Barracks",
    "`when Barracks research queue is empty` filters by building");

// Upgrades.events: rows are read from literals, suffix by suffix.
Upgrades.Reset();
Upgrades.LoadData(parser.Parse("when game starts\n  set StimPackTime to 30\n  set StimPackCost to 100\n  set StimPackRequires to \"Barracks\"\n  set StimPackLevels to 2\n  set ArmorTime to 5\n  set Unrelated to 1\n"));
bool rdFound = Upgrades.TryGet("Stim Pack", out UpgradeData rdRow);
Check(rdFound && Math.Abs((rdRow.Time ?? -1) - 30) < 1e-9 &&
      Math.Abs((rdRow.Cost ?? -1) - 100) < 1e-9 && rdRow.Requires == "Barracks" &&
      Math.Abs(rdRow.MaxLevel - 2) < 1e-9,
    "Upgrades.events declares time, cost, required building and level cap for one upgrade");
Check(Upgrades.KeyOf("Stim Pack") == "StimPack" && Upgrades.KeyOf("StimPack") == "StimPack",
    "the spaced and run-together spellings reach the same upgrade row");
Check(!Upgrades.TryGet("Unrelated", out _), "a global with no upgrade suffix is ignored");
Check(Math.Abs(Upgrades.MaxLevelOf("Psi Storm") - 1) < 1e-9,
    "an upgrade with no row defaults to a single level");
Upgrades.Reset();
Check(!Upgrades.TryGet("Stim Pack", out _), "a reload with no file forgets every upgrade");

// Duration precedence: the live global, then the file, then the building, then the shared one.
var rdVars = new EventVariables();
Check(Math.Abs(Upgrades.DurationOf(rdVars, "StimPack", "Barracks") - Upgrades.DefaultResearchTime) < 1e-9,
    "research with no data takes the default time");
rdVars.SetGlobal("ResearchTime", ValueBox.OfNumber(12));
Check(Math.Abs(Upgrades.DurationOf(rdVars, "StimPack", "Barracks") - 12) < 1e-9,
    "`ResearchTime` overrides the default");
rdVars.SetGlobal("BarracksResearchTime", ValueBox.OfNumber(7));
Check(Math.Abs(Upgrades.DurationOf(rdVars, "StimPack", "Barracks") - 7) < 1e-9,
    "`BarracksResearchTime` overrides the shared global");
rdVars.SetGlobal("StimPackTime", ValueBox.OfNumber(30));
Check(Math.Abs(Upgrades.DurationOf(rdVars, "StimPack", "Barracks") - 30) < 1e-9,
    "`StimPackTime` overrides everything, so a sheet can retune one upgrade");

// The queue: charge up front, run, then raise the finish and apply the level.
var rdEngine = FreshEngine(new FakeWorld());
rdEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(250));
rdEngine.Variables.SetGlobal("StimPackCost", ValueBox.OfNumber(100));
rdEngine.Variables.SetGlobal("StimPackTime", ValueBox.OfNumber(2));
var rdBuilding = new FakeActor("Barracks");
rdEngine.AddSheet(rdBuilding, parser.Parse(@"when me starts researching ""Stim Pack""
  set my Started to 1
when me finishes researching ""Stim Pack""
  set my Finished to 1
when my research queue is empty
  set my Emptied to 1"));
rdEngine.AddSheet(new GlobalHost(), parser.Parse(@"when research finishes
  set AnyFinished to 1
when Barracks research queue is empty
  set NamedEmpty to 1"));
Check(rdEngine.Research.Enqueue(rdEngine.Variables, rdEngine, rdBuilding, "Barracks", "Stim Pack", 0) == ResearchStartResult.Started,
    "`research \"Stim Pack\" at Barracks` starts a queue");
Check(rdEngine.Variables.GetGlobal("Minerals").AsNumber() == 150,
    "the cost is charged when the order starts, not when it finishes");
Check(rdEngine.Research.QueueCount(rdBuilding) == 1 && rdEngine.Research.CurrentUpgrade(rdBuilding) == "Stim Pack",
    "the queue reports the upgrade it is working on");
rdEngine.Tick(0);
Check(rdEngine.Variables.GetLocal(rdBuilding, "Started").AsNumber() == 1,
    "`when me starts researching` fires on the building's own sheet");
rdEngine.Tick(1);
Check(Math.Abs(rdEngine.Research.ProgressOf(rdBuilding) - 50) < 1e-9 &&
      Math.Abs(rdEngine.Research.Remaining(rdBuilding) - 1) < 1e-9,
    "half the research time reads as 50% progress and 1 second left");
Check(Math.Abs(rdEngine.Variables.GetLocal(rdBuilding, "ResearchProgress").AsNumber() - 50) < 1e-9 &&
      rdEngine.Variables.GetLocal(rdBuilding, "ResearchName").AsText() == "Stim Pack",
    "the building carries `my ResearchProgress` and `my ResearchName` for a progress bar");
rdEngine.Tick(2);
Check(rdEngine.Variables.GetLocal(rdBuilding, "Finished").AsNumber() == 1 &&
      rdEngine.Variables.GetGlobal("AnyFinished").AsNumber() == 1,
    "`when me finishes researching` and the bare `when research finishes` both fire");
Check(rdEngine.Variables.GetLocal(rdBuilding, "Emptied").AsNumber() == 1 &&
      rdEngine.Variables.GetGlobal("NamedEmpty").AsNumber() == 1,
    "`when research queue is empty` fires bare and by building name");
Check(Math.Abs(rdEngine.Variables.GetGlobal("Player1 StimPack").AsNumber() - 1) < 1e-9,
    "finishing raises the owner's `Player1 StimPack` level");
Check(rdEngine.Variables.GetLocal(rdBuilding, "ResearchProgress").AsNumber() == 0 &&
      rdEngine.Research.IsIdle(rdBuilding),
    "a drained queue reads idle and resets its progress");

// Cancelling refunds exactly what was paid; a missing entry is a quiet false.
var rdCancelEngine = FreshEngine(new FakeWorld());
rdCancelEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(300));
rdCancelEngine.Variables.SetGlobal("StimPackCost", ValueBox.OfNumber(100));
var rdCancelBuilding = new FakeActor("Barracks");
rdCancelEngine.Research.Enqueue(rdCancelEngine.Variables, rdCancelEngine, rdCancelBuilding, "Barracks", "Stim Pack", 0);
Check(rdCancelEngine.Variables.GetGlobal("Minerals").AsNumber() == 200, "starting research spends 100");
Check(rdCancelEngine.Research.Cancel(rdCancelEngine.Variables, rdCancelEngine, rdCancelBuilding, "Stim Pack") &&
      rdCancelEngine.Variables.GetGlobal("Minerals").AsNumber() == 300,
    "cancelling refunds the full price");
Check(!rdCancelEngine.Research.Cancel(rdCancelEngine.Variables, rdCancelEngine, rdCancelBuilding, "Stim Pack"),
    "cancelling something that is not queued returns false");

// The refund factor is data: 0.5 refunds half.
var rdHalfEngine = FreshEngine(new FakeWorld());
rdHalfEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(300));
rdHalfEngine.Variables.SetGlobal("StimPackCost", ValueBox.OfNumber(100));
rdHalfEngine.Variables.SetGlobal("ResearchRefund", ValueBox.OfNumber(0.5));
var rdHalfBuilding = new FakeActor("Barracks");
rdHalfEngine.Research.Enqueue(rdHalfEngine.Variables, rdHalfEngine, rdHalfBuilding, "Barracks", "Stim Pack", 0);
rdHalfEngine.Research.Cancel(rdHalfEngine.Variables, rdHalfEngine, rdHalfBuilding, "Stim Pack");
Check(rdHalfEngine.Variables.GetGlobal("Minerals").AsNumber() == 250,
    "`ResearchRefund` 0.5 gives back half the price");

// Per-player banks: player 2 pays its own minerals and gets its own level.
var rdBankEngine = FreshEngine(new FakeWorld());
rdBankEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(500));
rdBankEngine.Variables.SetGlobal("Player2 Minerals", ValueBox.OfNumber(200));
rdBankEngine.Variables.SetGlobal("StimPackCost", ValueBox.OfNumber(100));
rdBankEngine.Variables.SetGlobal("StimPackTime", ValueBox.OfNumber(1));
var rdBankBuilding = new FakeActor("Barracks");
rdBankEngine.Research.Enqueue(rdBankEngine.Variables, rdBankEngine, rdBankBuilding, "Barracks", "Stim Pack", 1);
Check(rdBankEngine.Variables.GetGlobal("Player2 Minerals").AsNumber() == 100 &&
      rdBankEngine.Variables.GetGlobal("Minerals").AsNumber() == 500,
    "a player-2 building spends `Player2 Minerals`, never the player-1 stockpile");
rdBankEngine.Tick(0);
rdBankEngine.Tick(1);
Check(Math.Abs(rdBankEngine.Variables.GetGlobal("Player2 StimPack").AsNumber() - 1) < 1e-9 &&
      !rdBankEngine.Variables.HasGlobal("Player1 StimPack"),
    "the finished upgrade lands on player 2's tech only");

// Refusals: unaffordable, already queued, capped, and the wrong building.
var rdRefuseVars = new EventVariables();
rdRefuseVars.SetGlobal("Minerals", ValueBox.OfNumber(50));
rdRefuseVars.SetGlobal("StimPackCost", ValueBox.OfNumber(100));
var rdRefuseBuilding = new FakeActor("Barracks");
var rdRefuseManager = new ResearchManager();
Check(rdRefuseManager.Enqueue(rdRefuseVars, null, rdRefuseBuilding, "Barracks", "Stim Pack", 0) == ResearchStartResult.CannotAfford &&
      rdRefuseVars.GetGlobal("Minerals").AsNumber() == 50 &&
      rdRefuseManager.QueueCount(rdRefuseBuilding) == 0,
    "an unaffordable upgrade is refused without spending anything");
rdRefuseVars.SetGlobal("Minerals", ValueBox.OfNumber(500));
Check(rdRefuseManager.Enqueue(rdRefuseVars, null, rdRefuseBuilding, "Barracks", "Stim Pack", 0) == ResearchStartResult.Started &&
      rdRefuseManager.Enqueue(rdRefuseVars, null, rdRefuseBuilding, "Barracks", "Stim Pack", 0) == ResearchStartResult.AlreadyQueued,
    "the same upgrade cannot be queued twice at one building");
var rdCapVars = new EventVariables();
Tech.SetLevel(rdCapVars, 0, "StimPack", 1);
Check(new ResearchManager().Enqueue(rdCapVars, null, new FakeActor("Barracks"), "Barracks", "Stim Pack", 0) == ResearchStartResult.AtMaxLevel,
    "an upgrade already at its level cap is refused");
Upgrades.LoadData(parser.Parse("when game starts\n  set StimPackRequires to \"Barracks\"\n"));
var rdWrongManager = new ResearchManager();
Check(rdWrongManager.Enqueue(new EventVariables(), null, new FakeActor("Factory"), "Factory", "Stim Pack", 0) == ResearchStartResult.WrongBuilding,
    "`StimPackRequires` refuses research at a different building");
Upgrades.Reset();

// A second order starts when the first is cancelled or finishes, and a destroyed building drops
// its queue without a refund.
var rdQueueEngine = FreshEngine(new FakeWorld());
rdQueueEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(500));
rdQueueEngine.Variables.SetGlobal("StimPackCost", ValueBox.OfNumber(50));
rdQueueEngine.Variables.SetGlobal("ArmorCost", ValueBox.OfNumber(50));
var rdQueueBuilding = new FakeActor("Barracks");
rdQueueEngine.Research.Enqueue(rdQueueEngine.Variables, rdQueueEngine, rdQueueBuilding, "Barracks", "Stim Pack", 0);
rdQueueEngine.Research.Enqueue(rdQueueEngine.Variables, rdQueueEngine, rdQueueBuilding, "Barracks", "Armor", 0);
Check(rdQueueEngine.Research.QueueCount(rdQueueBuilding) == 2 &&
      rdQueueEngine.Research.CurrentUpgrade(rdQueueBuilding) == "Stim Pack",
    "the second upgrade waits behind the first");
rdQueueEngine.Research.Cancel(rdQueueEngine.Variables, rdQueueEngine, rdQueueBuilding, "Stim Pack");
Check(rdQueueEngine.Research.CurrentUpgrade(rdQueueBuilding) == "Armor" &&
      rdQueueEngine.Variables.GetGlobal("Minerals").AsNumber() == 450,
    "cancelling the active order promotes the next one and refunds only the cancelled price");
rdQueueEngine.Research.Destroyed(rdQueueBuilding);
Check(!rdQueueEngine.Research.HasQueue(rdQueueBuilding) && rdQueueEngine.Research.IsIdle(rdQueueBuilding),
    "a destroyed building drops its queue");

// The default: a manager nobody used never writes anything.
var rdUntouchedVars = new EventVariables();
var rdUntouchedBuilding = new FakeActor("Barracks");
var rdUntouched = new ResearchManager();
Check(rdUntouched.IsIdle(rdUntouchedBuilding) && rdUntouched.ProgressOf(rdUntouchedBuilding) == 0 &&
      rdUntouched.Remaining(rdUntouchedBuilding) == 0 &&
      !rdUntouchedVars.HasLocal(rdUntouchedBuilding, ResearchManager.ProgressVariable),
    "a scene that never researches is untouched");

Check(WordRegistry.All.Any(e => e.Kind == "action" && e.Word == "research") &&
      WordRegistry.All.Any(e => e.Kind == "action" && e.Example.StartsWith("cancel research")),
    "the word book lists `research` and `cancel research`");
Check(WordRegistry.All.Any(e => e.Kind == "trigger" && e.Word.Contains("finishes researching")) &&
      WordRegistry.All.Any(e => e.Kind == "trigger" && e.Word == "when research queue is empty"),
    "the word book lists the research triggers");

// ------------------------------------------------------------------
// Task 27 Part E: shared cooldowns
// ------------------------------------------------------------------

// The timers: one loop advances them, expiry is exact, and actors stay independent.
var cd = new Cooldowns();
var cdMarine = new FakeActor("Marine");
var cdOther = new FakeActor("Zergling");
Check(cd.Ready(cdMarine, "stim") && cd.Remaining(cdMarine, "stim") == 0,
    "a timer nobody started is ready");
cd.Start(cdMarine, "stim", 10);
Check(!cd.Ready(cdMarine, "stim") && Math.Abs(cd.Remaining(cdMarine, "stim") - 10) < 1e-9,
    "`put \"stim\" on cooldown for 10 seconds` starts a live timer");
cd.Tick(4);
Check(Math.Abs(cd.Remaining(cdMarine, "stim") - 6) < 1e-9, "one tick loop advances the timer");
cd.Tick(6);
Check(cd.Ready(cdMarine, "stim") && cd.Remaining(cdMarine, "stim") == 0,
    "the timer is exactly ready when its time is up");
cd.Tick(5);
Check(cd.Ready(cdMarine, "stim"), "an expired timer never goes negative");
cd.Start(cdMarine, "stim", 3);
cd.Start(cdMarine, "stim", 5);
Check(Math.Abs(cd.Remaining(cdMarine, "stim") - 5) < 1e-9 && !cd.Ready(cdMarine, "stim"),
    "starting the same timer again refreshes it instead of stacking");
cd.Start(cdMarine, "stim", 0);
Check(cd.Ready(cdMarine, "stim"), "`for 0 seconds` leaves the timer ready");
cd.Start(cdMarine, "stim", 4);
cd.Start(cdMarine, "storm", 2);
Check(!cd.Ready(cdMarine, "stim") && !cd.Ready(cdMarine, "storm") && cd.Count(cdMarine) == 2,
    "two abilities on one actor cool down independently");
cd.Start(cdOther, "stim", 4);
cd.Tick(2);
Check(cd.Ready(cdMarine, "storm") && !cd.Ready(cdMarine, "stim") && cd.Count(cdMarine) == 1,
    "the single loop expires only the timers that ran out");
Check(!cd.Ready(cdOther, "stim"), "another actor's same-named timer is untouched");
cd.Clear(cdMarine);
Check(cd.Ready(cdMarine, "stim") && cd.Count(cdMarine) == 0 && !cd.Ready(cdOther, "stim"),
    "Clear drops one actor's timers on death and leaves the others");
cd.Reset();
Check(cd.Ready(cdOther, "stim"), "Reset clears every timer");
Check(Cooldowns.VariableName("stim") == "cooldown stim" &&
      Cooldowns.TryReadVariable("cooldown stim", out string cdName) && cdName == "stim" &&
      !Cooldowns.TryReadVariable("cooldown", out _),
    "the value form maps to `cooldown <name>`");

// The words: action, condition and value.
var cdProgram = parser.Parse("when Q is pressed\n  put \"stim\" on cooldown for 10 seconds\n");
var cdSpec = ActionWords.Parse(((RawActionNode)cdProgram.Events[0].Body[0].Statement!).Words, _ => { });
Check(cdSpec.Verb == ActionVerb.PutOnCooldown && cdSpec.Thing == "stim" &&
      Math.Abs(cdSpec.Duration - 10) < 1e-9,
    "`put \"stim\" on cooldown for 10 seconds` parses to PutOnCooldown");
string cdHint = "";
Action<string> grabCdHint = message => cdHint = message;
var bareCdProgram = parser.Parse("when Q is pressed\n  put \"stim\" on cooldown\n");
var bareCdSpec = ActionWords.Parse(
    ((RawActionNode)bareCdProgram.Events[0].Body[0].Statement!).Words, grabCdHint);
Check(bareCdSpec.Verb == ActionVerb.Unknown && cdHint.Contains("10 seconds"),
    "`put` without a duration explains the shape");

var readyNode = Conditions.Parse(new List<Token>
{
    new Token { Type = TokenType.Word, Text = "my" },
    new Token { Type = TokenType.Str, Text = "stim" },
    new Token { Type = TokenType.Word, Text = "is" },
    new Token { Type = TokenType.Word, Text = "ready" },
});
Check(readyNode.Kind == ConditionKind.CooldownReady && readyNode.Name == "stim" && !readyNode.Negated,
    "`my \"stim\" is ready` parses to CooldownReady");
var notReadyNode = Conditions.Parse(new List<Token>
{
    new Token { Type = TokenType.Word, Text = "my" },
    new Token { Type = TokenType.Str, Text = "stim" },
    new Token { Type = TokenType.Word, Text = "is" },
    new Token { Type = TokenType.Word, Text = "not" },
    new Token { Type = TokenType.Word, Text = "ready" },
});
Check(notReadyNode.Kind == ConditionKind.CooldownReady && notReadyNode.Negated,
    "`my \"stim\" is not ready` inverts the same condition");

var cdValueProgram = parser.Parse("when game starts\n  set Left to my \"stim\" cooldown\n");
var cdValueSet = (SetNode)cdValueProgram.Events[0].Body[0].Statement!;
Check(cdValueSet.Value is VariableValue cdValue && cdValue.Owner == "my" &&
      cdValue.Name == "cooldown stim",
    "`my \"stim\" cooldown` reads as one variable");

// End to end: the word starts the acting unit's timer, the gate follows it, the value reads it.
var cdEngine = FreshEngine(new FakeWorld());
var cdUnit = new FakeActor("Marine");
// The bridge half of an action word: FlaxActions parses the line and hands it to the manager.
cdEngine.OnRawAction = (context, words) =>
{
    var spec = ActionWords.Parse(words, _ => { });
    if (spec.Verb == ActionVerb.PutOnCooldown)
        cdEngine.Cooldowns.Start(context.Me, spec.Thing, spec.Duration);
};
cdEngine.AddSheet(cdUnit, parser.Parse("when me appears\n  put \"stim\" on cooldown for 2 seconds\n"));
cdEngine.Tick(0);
Check(!cdEngine.Cooldowns.Ready(cdUnit, "stim") &&
      Math.Abs(cdEngine.Cooldowns.Remaining(cdUnit, "stim") - 2) < 1e-9,
    "`put ... on cooldown` starts the acting unit's timer");
var cdContext = new EventContext
{
    Variables = cdEngine.Variables,
    World = cdEngine.World,
    Me = cdUnit,
    Runtime = cdEngine,
};
Check(!Conditions.Evaluate(readyNode, cdContext),
    "`my \"stim\" is ready` is false while the timer runs");
Check(Conditions.Evaluate(notReadyNode, cdContext),
    "`my \"stim\" is not ready` is true while the timer runs");
Check(Math.Abs(cdContext.ReadMy("cooldown stim").AsNumber() - 2) < 1e-9,
    "`my \"stim\" cooldown` reads the live seconds left");
cdEngine.Tick(1);
Check(Math.Abs(cdContext.ReadMy("cooldown stim").AsNumber() - 1) < 1e-9,
    "the runtime advances the timer once per tick");
cdEngine.Tick(2);
Check(Conditions.Evaluate(readyNode, cdContext) && !Conditions.Evaluate(notReadyNode, cdContext),
    "the gate turns true when the timer runs out");
Check(cdContext.ReadMy("cooldown stim").AsNumber() == 0,
    "the value reads 0 once ready");

// ------------------------------------------------------------------
// Task 37 F5: one named-timer table + a ready edge
// ------------------------------------------------------------------

// `when "<name>" is ready` is the expiry edge of the same timer, with or without `my`.
var readyDesc = TriggerClassifier.Classify(parser.Parse(
    "when \"stim\" is ready\n  set Flipped to 1\n").Events[0]);
Check(readyDesc.Kind == TriggerKind.CooldownReady && readyDesc.RequireName == "stim",
    "`when \"stim\" is ready` classifies to the named timer's ready edge");
var myReadyDesc = TriggerClassifier.Classify(parser.Parse(
    "when my \"Fireball\" is ready\n  set Flipped to 1\n").Events[0]);
Check(myReadyDesc.Kind == TriggerKind.CooldownReady && myReadyDesc.RequireName == "Fireball",
    "`when my \"Fireball\" is ready` names the same timer");
Check(WordRegistry.All.Any(e => e.Kind == "trigger" && e.Word == "when \"<name>\" is ready"),
    "the word book lists the ready edge");

// End to end: the edge fires once per expiry, not on every tick the timer is ready.
var readyEngine = FreshEngine(new FakeWorld());
readyEngine.OnRawAction = (context, words) =>
{
    var spec = ActionWords.Parse(words, _ => { });
    if (spec.Verb == ActionVerb.PutOnCooldown)
        readyEngine.Cooldowns.Start(context.Me, spec.Thing, spec.Duration);
};
var readyHero = new FakeActor("Hero");
readyEngine.AddSheet(readyHero, parser.Parse(@"when me appears
  put ""stim"" on cooldown for 1 second

when ""stim"" is ready
  add 1 to my ReadyFlips
"));
readyEngine.Tick(0);
Check(readyEngine.Variables.GetLocal(readyHero, "ReadyFlips").AsNumber() == 0,
    "the ready edge does not fire while the timer runs");
readyEngine.Tick(0.5);
Check(readyEngine.Variables.GetLocal(readyHero, "ReadyFlips").AsNumber() == 0,
    "half a second in, the timer is still live");
readyEngine.Tick(1.5);
Check(readyEngine.Variables.GetLocal(readyHero, "ReadyFlips").AsNumber() == 1,
    "the ready edge fires once when the timer expires");
readyEngine.Tick(3);
Check(readyEngine.Variables.GetLocal(readyHero, "ReadyFlips").AsNumber() == 1,
    "a ready timer does not fire the edge again on later ticks");

// `for 0 seconds` clears the timer and still counts the one completion it means.
var zeroTimerEngine = FreshEngine(new FakeWorld());
zeroTimerEngine.OnRawAction = (context, words) =>
{
    var spec = ActionWords.Parse(words, _ => { });
    if (spec.Verb == ActionVerb.PutOnCooldown)
        zeroTimerEngine.Cooldowns.Start(context.Me, spec.Thing, spec.Duration);
};
var zeroTimerHero = new FakeActor("Hero");
zeroTimerEngine.AddSheet(zeroTimerHero, parser.Parse(@"when me appears
  put ""flash"" on cooldown for 0 seconds

when ""flash"" is ready
  add 1 to my Flashes
"));
zeroTimerEngine.Tick(0);
Check(zeroTimerEngine.Cooldowns.Ready(zeroTimerHero, "flash") &&
      zeroTimerEngine.Variables.GetLocal(zeroTimerHero, "Flashes").AsNumber() == 1,
    "`for 0 seconds` leaves the timer ready and raises its ready edge once");

// The reload completion edge comes from the same table's `reload` timer.
var reloadEdgeEngine = FreshEngine(new FakeWorld());
var reloadEdgeHero = new FakeActor("Player");
reloadEdgeEngine.AddSheet(reloadEdgeHero, parser.Parse(@"when me appears
  set weapon to ""Pistol""

when R is pressed
  reload

when ""reload"" is ready
  add 1 to my ReloadFlips
"));
reloadEdgeEngine.Tick(0);
reloadEdgeEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "R" });
// The runtime advances timers by at most one second per tick, so a 1.2 s reload needs three.
reloadEdgeEngine.Tick(0.5);
reloadEdgeEngine.Tick(1.5);
reloadEdgeEngine.Tick(2.5);
Check(reloadEdgeEngine.Variables.GetLocal(reloadEdgeHero, "ReloadFlips").AsNumber() == 1,
    "`when \"reload\" is ready` fires on the reload timer the `reload` word started");

// The old polling is untouched: `when every 1 seconds` still fires.
var pollEngine = FreshEngine(new FakeWorld());
pollEngine.AddSheet(new GlobalHost(), parser.Parse("when every 1 seconds\n  add 1 to Polled\n"));
pollEngine.Tick(0);
pollEngine.Tick(1.5);
Check(pollEngine.Variables.GetGlobal("Polled").AsNumber() >= 1,
    "a `when every 1 seconds` cooldown poll still works alongside the shared timers");

Check(WordRegistry.All.Any(e => e.Kind == "action" && e.Word == "put"),
    "the word book lists `put ... on cooldown`");
Check(WordRegistry.All.Any(e => e.Kind == "condition" && e.Word == "my \"<name>\" is ready"),
    "the word book lists the cooldown condition");
Check(WordRegistry.All.Any(e => e.Kind == "value" && e.Word == "my \"<name>\" cooldown"),
    "the word book lists the cooldown value");

// ------------------------------------------------------------------
// Task 27 Part F: example content (Marine / Barracks / HighTemplar)
// ------------------------------------------------------------------

var marineFile = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Marine.events"));
var barracksFile = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Barracks.events"));
var templarFile = parser.Parse(File.ReadAllText("Source/Game/GameFiles/HighTemplar.events"));
Check(marineFile.Events.Count >= 3 && barracksFile.Events.Count >= 4 && templarFile.Events.Count >= 4,
    "the three Part F example sheets parse");

var marineSpecs = SpecsOf(marineFile);
Check(marineSpecs.Any(s => s.Verb == ActionVerb.AddBuff && s.BuffName == "stim" &&
      Math.Abs(s.Duration - 8) < 1e-9 && s.BuffModifiers.Count == 1 &&
      s.BuffModifiers[0].Stat == "Speed" && Math.Abs(s.BuffModifiers[0].Number - 40) < 1e-9),
    "Marine's stim is an 8 second buff adding 40 to Speed");
Check(marineSpecs.Any(s => s.Verb == ActionVerb.PutOnCooldown && s.Thing == "stim" &&
      Math.Abs(s.Duration - 10) < 1e-9),
    "Marine's stim starts its 10 second shared cooldown");

barracksSpecs = SpecsOf(barracksFile);
Check(barracksSpecs.Any(s => s.Verb == ActionVerb.Research && s.Thing == "Stim Pack"),
    "Barracks researches Stim Pack through the manager");
Check(barracksSpecs.Any(s => s.Verb == ActionVerb.Train && s.Thing == "Marine"),
    "Barracks trains a Marine through the production queue");

var templarSpecs = SpecsOf(templarFile);
var stormAimSpec = templarSpecs.FirstOrDefault(s => s.Verb == ActionVerb.Aim);
Check(stormAimSpec != null && stormAimSpec.Ability == "psi storm" &&
      (stormAimSpec.Accepts & TargetAccepts.Point) != 0,
    "HighTemplar aims psi storm at a point");
var stormDamageSpec = templarSpecs.FirstOrDefault(s => s.Verb == ActionVerb.DamageArea);
Check(stormDamageSpec != null && stormDamageSpec.Thing == "my aim" &&
      stormDamageSpec.AmountNode is NumberValue stormDamage && stormDamage.Value == 30 &&
      Math.Abs(stormDamageSpec.Radius - 180) < 1e-9,
    "HighTemplar's storm damages a 180 radius around the pick for 30");
Check(stormDamageSpec != null && stormDamageSpec.Type == "fire",
    "HighTemplar's storm is fire, so the splash takes the resist the direct hit would");
Check(TriggerClassifier.Classify(templarFile.Events.First(e => e.Trigger.Any(t => t.Text == "picks"))).Kind == TriggerKind.AimPicked,
    "HighTemplar reacts to `when my aim picks a target`");

Upgrades.LoadData(parser.Parse(File.ReadAllText("Source/Game/GameFiles/Upgrades.events")));
Check(Upgrades.RequiresOf("Stim Pack") == "Barracks" &&
      Math.Abs(Upgrades.DeclaredCostOf("Stim Pack") - 100) < 1e-9,
    "Upgrades.events prices Stim Pack at 100 and restricts it to the Barracks");

// Headless acceptance: the Marine sheet really stims through the runtime's own managers.
var fWorld = new FakeWorld();
var fEngine = FreshEngine(fWorld);
var fMarine = new FakeActor("Marine");
fEngine.OnRawAction = (context, words) =>
{
    var spec = ActionWords.Parse(words, _ => { });
    if (spec.Verb == ActionVerb.AddBuff)
    {
        var buff = new BuffInstance { Name = spec.BuffName, Duration = spec.Duration, Source = context.Me };
        foreach (var m in spec.BuffModifiers)
            buff.Modifiers.Add(new BuffModifier
            {
                Stat = m.Stat,
                Amount = m.Number,
                HasAmount = !m.Multiply,
                Multiplier = m.Multiply ? m.Number : 1,
                HasMultiplier = m.Multiply,
            });
        fEngine.Buffs.Add(fEngine.Variables, context.Me, buff, out _);
    }
    else if (spec.Verb == ActionVerb.PutOnCooldown)
    {
        fEngine.Cooldowns.Start(context.Me, spec.Thing, spec.Duration);
    }
};
fEngine.AddSheet(fMarine, marineFile);
fEngine.Tick(0);
Check(fEngine.Variables.GetLocal(fMarine, "Speed").AsNumber() == 90 &&
      fEngine.Variables.GetLocal(fMarine, "Health").AsNumber() == 45,
    "Marine starts from its sheet's stats");
fEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
fEngine.Tick(1);
Check(fEngine.Variables.GetLocal(fMarine, "Mana").AsNumber() == 75,
    "pressing Q spends the 25 mana stim cost");
Check(fEngine.Variables.GetLocal(fMarine, "Speed").AsNumber() == 130,
    "the stim buff raises Marine Speed by 40 for its duration");
Check(!fEngine.Cooldowns.Ready(fMarine, "stim"),
    "the stim shared timer is running after the cast");
fEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
fEngine.Tick(2);
Check(fEngine.Variables.GetLocal(fMarine, "Mana").AsNumber() == 75,
    "a second Q while cooling down spends nothing");
for (int fTick = 3; fTick <= 9; fTick++)
    fEngine.Tick(fTick);
Check(fEngine.Variables.GetLocal(fMarine, "Speed").AsNumber() == 90,
    "the stim buff puts Speed back when its 8 seconds end");
Check(!fEngine.Cooldowns.Ready(fMarine, "stim"),
    "the 10 second cooldown outlives the 8 second buff");
for (int fTick = 10; fTick <= 11; fTick++)
    fEngine.Tick(fTick);
Check(fEngine.Cooldowns.Ready(fMarine, "stim"),
    "stim is ready again after its cooldown");

// Headless acceptance: the Barracks sheet researches Stim Pack and applies the level.
var bWorld = new FakeWorld();
var bEngine = FreshEngine(bWorld);
var fBarracks = new FakeActor("Barracks");
bEngine.OnRawAction = (context, words) =>
{
    var spec = ActionWords.Parse(words, _ => { });
    if (spec.Verb == ActionVerb.Research)
        bEngine.Research.Enqueue(bEngine.Variables, bEngine, context.Me,
            bEngine.World.NameOf(context.Me), spec.Thing, 0);
};
bEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(200));
bEngine.Variables.SetGlobal("StimPackTime", ValueBox.OfNumber(2));
bEngine.AddSheet(fBarracks, barracksFile);
bEngine.Tick(0);
// Hotkeys are selection-scoped (the play-check found W firing on a building nobody had
// selected), so the acceptance test selects the Barracks the way a player would first.
bEngine.Selection.ReplaceSelection(new object[] { fBarracks });
bEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "R" });
bEngine.Tick(1);
Check(bEngine.Research.CurrentUpgrade(fBarracks) == "Stim Pack" &&
      bEngine.Variables.GetGlobal("Minerals").AsNumber() == 100,
    "Barracks' R starts Stim Pack research and charges its 100 price");
bEngine.Tick(3);
Check(Math.Abs(bEngine.Variables.GetGlobal("Player1 StimPack").AsNumber() - 1) < 1e-9,
    "the finished research raises Player1 StimPack for that player only");
Check(!bEngine.Variables.HasGlobal("Player2 StimPack"),
    "the other player's tech is untouched");
Upgrades.Reset();
    }
}
