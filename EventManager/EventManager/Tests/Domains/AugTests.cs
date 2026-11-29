using Game;

// Augmentations, the energy pool and Praxis (Task_FPS Phase 2, Deus Ex track).
partial class Program
{
    static void RunAugTests()
    {
// ------------------------------------------------------------------
// The generic aug rules: no aug name is known to C#
// ------------------------------------------------------------------

Check(AugManager.IsLevelVariable("Aug_Cloak") && AugManager.IsLevelVariable("Aug_AnythingAtAll") &&
      !AugManager.IsLevelVariable("Aug_Cloak_Active") &&
      !AugManager.IsLevelVariable("Aug_Cloak_Cooldown") &&
      !AugManager.IsLevelVariable("Aug_Cloak_Drain") &&
      !AugManager.IsLevelVariable("Aug_Cloak_Speed") &&
      !AugManager.IsLevelVariable("Aug_Cloak_Hide") &&
      !AugManager.IsLevelVariable("AugEnergy") && !AugManager.IsLevelVariable("Praxis"),
    "every `Aug_<Name>` variable is an aug level; a flag, cooldown or knob suffix is not");

Check(AugManager.LevelVariable("Cloak") == "Aug_Cloak" &&
      AugManager.LevelVariable("Aug_Cloak") == "Aug_Cloak" &&
      AugManager.AugName("Aug_Cloak") == "Cloak" && AugManager.AugName("Cloak") == "Cloak" &&
      AugManager.ActiveVariable("Cloak") == "Aug_Cloak_Active" &&
      AugManager.CooldownVariable("Cloak") == "Aug_Cloak_Cooldown" &&
      AugManager.SpeedVariable("Cloak") == "Aug_Cloak_Speed",
    "an aug name and its variables translate both ways, with or without the `Aug_` prefix");

// One manager over an actor's flat variables, exactly as the bridge builds it.
var augVariables = new EventVariables();
object augHost = new object();
AugManager augs = AugManager.For(augVariables, augHost);
augVariables.SetLocal(augHost, AugManager.EnergyVariable, ValueBox.OfNumber(100));
augVariables.SetLocal(augHost, "Aug_Cloak", ValueBox.OfNumber(1));
augVariables.SetLocal(augHost, "Aug_Cloak_Drain", ValueBox.OfNumber(10));
Check(augs.AugNames().Count == 1 && augs.AugNames()[0] == "Aug_Cloak" &&
      augs.Level("Cloak") == 1 && augs.Level("Aug_Cloak") == 1 &&
      augs.MaxEnergy() == AugManager.DefaultMaxEnergy && augs.Praxis() == 0,
    "the manager discovers one aug by name, reading its level through either spelling");

augVariables.SetLocal(augHost, "Aug_Cloak_Active", ValueBox.OfBoolean(true));
AugTickReport augDrain = augs.Tick(1.0);
Check(Math.Abs(augDrain.Energy - 90) < 1e-9 && augDrain.AnyActive && augs.IsActive("Cloak") &&
      !augDrain.Depleted,
    "one second of a 10/s aug costs 10 energy and leaves it running");

AugTickReport augEmpty = augs.Tick(20.0);
Check(augEmpty.Depleted && augEmpty.Energy == 0 && !augs.IsActive("Cloak") &&
      !augVariables.GetLocal(augHost, "Aug_Cloak_Active").AsBoolean() &&
      augEmpty.Deactivated.Contains("Aug_Cloak"),
    "the pool cannot go below 0 and exhaustion writes every active flag false");

AugTickReport augRegen = augs.Tick(1.0);
Check(Math.Abs(augRegen.Energy - AugManager.DefaultRegenPerSecond) < 1e-9 && !augRegen.AnyActive,
    "with nothing on the pool refills at the default 4/s");

augVariables.SetLocal(augHost, "Aug_Cloak_Cooldown", ValueBox.OfNumber(2));
AugTickReport augCooling = augs.Tick(1.5);
Check(Math.Abs(augs.Cooldown("Cloak") - 0.5) < 1e-9 && augCooling.Ready.Count == 0,
    "a cooldown loses the tick's seconds");
AugTickReport augReady = augs.Tick(0.75);
Check(augs.Cooldown("Cloak") == 0 && augReady.Ready.Contains("Aug_Cloak"),
    "a cooldown lands on 0 and is never negative");

// A cooldown blocks the restart, even when the sheet writes the flag itself.
augVariables.SetLocal(augHost, "Aug_Cloak_Cooldown", ValueBox.OfNumber(3));
augVariables.SetLocal(augHost, AugManager.EnergyVariable, ValueBox.OfNumber(50));
bool augCooledDown = augs.CanActivate("Cloak");
augVariables.SetLocal(augHost, "Aug_Cloak_Active", ValueBox.OfBoolean(true));
augs.Tick(0.016);
Check(!augCooledDown && !augs.IsActive("Cloak"),
    "a cooldown blocks reactivation, and a flag the sheet writes anyway is written back off");

augs.Tick(3.0);
Check(augs.CanActivate("Cloak"), "once the cooldown reaches 0 the aug may start again");
Check(augs.TryActivate("Cloak") && augs.IsActive("Cloak"),
    "`TryActivate` switches on an unlocked aug that is off cooldown");

// A locked aug, and the 10-energy activation floor.
var lockedAugVariables = new EventVariables();
object lockedHost = new object();
AugManager lockedAugs = AugManager.For(lockedAugVariables, lockedHost);
lockedAugVariables.SetLocal(lockedHost, AugManager.EnergyVariable, ValueBox.OfNumber(100));
lockedAugVariables.SetLocal(lockedHost, "Aug_WallPunch", ValueBox.OfNumber(0));
Check(!lockedAugs.CanActivate("WallPunch") && !lockedAugs.TryActivate("WallPunch") &&
      !lockedAugs.IsActive("WallPunch"),
    "an aug at level 0 is locked: it cannot be switched on by C# or by a hand-written flag");
lockedAugVariables.SetLocal(lockedHost, "Aug_WallPunch", ValueBox.OfNumber(1));
lockedAugVariables.SetLocal(lockedHost, AugManager.EnergyVariable, ValueBox.OfNumber(5));
Check(!lockedAugs.CanActivate("WallPunch"),
    "the pool has to be above the 10-energy activation floor to start an aug");

// Two active augs drain at their own rates.
var multiVariables = new EventVariables();
object multiHost = new object();
AugManager multiAugs = AugManager.For(multiVariables, multiHost);
multiVariables.SetLocal(multiHost, AugManager.EnergyVariable, ValueBox.OfNumber(100));
multiVariables.SetLocal(multiHost, "Aug_A", ValueBox.OfNumber(1));
multiVariables.SetLocal(multiHost, "Aug_A_Drain", ValueBox.OfNumber(10));
multiVariables.SetLocal(multiHost, "Aug_B", ValueBox.OfNumber(1));
multiVariables.SetLocal(multiHost, "Aug_B_Drain", ValueBox.OfNumber(5));
multiVariables.SetLocal(multiHost, "Aug_A_Active", ValueBox.OfBoolean(true));
multiVariables.SetLocal(multiHost, "Aug_B_Active", ValueBox.OfBoolean(true));
AugTickReport multiDrain = multiAugs.Tick(1.0);
Check(Math.Abs(multiDrain.Energy - 85) < 1e-9 && multiAugs.AugNames().Count == 2,
    "two active augs pay their own `_Drain` in the same tick, and neither name is special");

// Praxis: the purse, not the aug, decides.
var praxisVariables = new EventVariables();
object praxisHost = new object();
AugManager praxis = AugManager.For(praxisVariables, praxisHost);
praxisVariables.SetLocal(praxisHost, AugManager.PraxisVariable, ValueBox.OfNumber(3));
Check(!praxis.TrySpendPraxis(5) && praxis.Praxis() == 3,
    "a spend larger than the purse is refused and takes nothing");
Check(praxis.TrySpendPraxis(3) && praxis.Praxis() == 0,
    "an affordable spend takes exactly its cost");
Check(!praxis.TryUnlock("Cloak", 5) && praxis.Level("Cloak") == 0,
    "an unlock with no Praxis leaves the aug locked");
praxisVariables.SetLocal(praxisHost, AugManager.PraxisVariable, ValueBox.OfNumber(12));
Check(praxis.TryUnlock("Cloak", 5) && praxis.Level("Cloak") == 1 && praxis.Praxis() == 7,
    "a paid unlock writes level 1 and takes the Praxis");
Check(praxis.TryUnlock("Cloak", 5) && praxis.Level("Cloak") == 2 && praxis.Praxis() == 2,
    "buying the same aug again raises its level");

// The two data-driven effects, both read off variable names.
var effectVariables = new EventVariables();
object effectHost = new object();
AugManager effectAugs = AugManager.For(effectVariables, effectHost);
effectVariables.SetLocal(effectHost, AugManager.EnergyVariable, ValueBox.OfNumber(100));
effectVariables.SetLocal(effectHost, "Aug_Run", ValueBox.OfNumber(1));
effectVariables.SetLocal(effectHost, "Aug_Run_Speed", ValueBox.OfNumber(1.5));
effectVariables.SetLocal(effectHost, "Aug_Hover", ValueBox.OfNumber(1));
effectVariables.SetLocal(effectHost, "Aug_Hover_Speed", ValueBox.OfNumber(2));
Check(effectAugs.SpeedFactor() == 1, "no active aug leaves the move speed alone");
effectVariables.SetLocal(effectHost, "Aug_Run_Active", ValueBox.OfBoolean(true));
Check(Math.Abs(effectAugs.SpeedFactor() - 1.5) < 1e-9,
    "an active aug whose `_Speed` says 1.5 multiplies the move speed");
effectVariables.SetLocal(effectHost, "Aug_Hover_Active", ValueBox.OfBoolean(true));
Check(Math.Abs(effectAugs.SpeedFactor() - 3) < 1e-9,
    "two active multipliers compound");
Check(!effectAugs.HidesBody(), "an active aug hides nothing unless it says so");
effectVariables.SetLocal(effectHost, "Aug_Run_Hide", ValueBox.OfNumber(1));
Check(effectAugs.HidesBody(), "`my Aug_<Name>_Hide` hides the body while that aug is on");

// ------------------------------------------------------------------
// The shipped sheet: Player_Augs.events
// ------------------------------------------------------------------

string augGameFiles = Path.Combine(Path.GetDirectoryName(FindUpward("DESIGN.md"))!,
    "EventManager", "EventManager", "Source", "Game", "GameFiles");
var augFiles = EventFiles.LoadAll(augGameFiles);
EventFileResult playerAugs = augFiles.Find(file => file.Name == "Player_Augs");
EventFileResult fpsPlayer = augFiles.Find(file => file.Name == "FPS_Player");
Check(playerAugs != null && string.IsNullOrEmpty(playerAugs.Error),
    "Player_Augs.events parses");
Check(fpsPlayer != null && string.IsNullOrEmpty(fpsPlayer.Error),
    "FPS_Player.events parses with both includes expanded");

var augWorld = new FakeWorld();
var augActor = new FakeActor("FPS_Player");
augWorld.AddActor(augActor);
var augEngine = FreshEngine(augWorld);
augEngine.AddSheet(augActor, playerAugs.File);
augEngine.SessionStarted();
augEngine.Tick(0);
Check(augEngine.Variables.GetLocal(augActor, AugManager.PraxisVariable).AsNumber() == 12 &&
      augEngine.Variables.GetLocal(augActor, AugManager.EnergyVariable).AsNumber() == 100,
    "the aug sheet starts with Praxis to spend and a full energy pool");
Check(augEngine.Variables.GetLocal(augActor, "BaseSpeed").AsNumber() == 240 &&
      augEngine.Variables.GetLocal(augActor, "Pace").AsNumber() == 240,
    "a sheet that never set a walk speed still walks at the FPS default of 240");

augEngine.Variables.SetLocal(augActor, "Aug_Speed", ValueBox.OfNumber(1));
augEngine.Variables.SetLocal(augActor, "Aug_Speed_Active", ValueBox.OfBoolean(true));
augEngine.Tick(0);
Check(Math.Abs(augEngine.Variables.GetLocal(augActor, "Pace").AsNumber() - 360) < 1e-9,
    "`when my Aug_Speed changes` raises `my Pace` by half the base speed per level while the aug is on");

augEngine.Variables.SetLocal(augActor, "Aug_Speed_Active", ValueBox.OfBoolean(false));
augEngine.Tick(0);
Check(Math.Abs(augEngine.Variables.GetLocal(augActor, "Pace").AsNumber() - 240) < 1e-9,
    "switching the speed aug off hands the base pace back");

augEngine.Variables.SetLocal(augActor, "Aug_Jump", ValueBox.OfNumber(1));
augEngine.Tick(0);
Check(Math.Abs(augEngine.Variables.GetLocal(augActor, "JumpPower").AsNumber() - 450) < 1e-9,
    "`when my Aug_Jump changes` adds 100 to `my JumpPower` per level");

AugManager sheetAugs = AugManager.For(augEngine.Variables, augActor);
augEngine.Variables.SetLocal(augActor, "Aug_Cloak", ValueBox.OfNumber(1));
augEngine.Variables.SetLocal(augActor, "Aug_Cloak_Active", ValueBox.OfBoolean(true));
AugTickReport cloakTick = sheetAugs.Tick(1.0);
Check(Math.Abs(cloakTick.Energy - 88) < 1e-9 && sheetAugs.HidesBody(),
    "the aug sheet's own 12/s cloak drain is what the pool pays, and the body is hidden while it is on");
    }
}
