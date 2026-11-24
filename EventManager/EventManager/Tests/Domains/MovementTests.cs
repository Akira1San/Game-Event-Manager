using Game;
using System.Text;
using System.Text.Json;

// Jumping, double jumps, wall jumps and climbing.
partial class Program
{
    static void RunMovementTests()
    {
// ------------------------------------------------------------------
// Task 7 G4 phase 3: `jump` and the on-ground / airborne gates
// ------------------------------------------------------------------

// The word: `jump` alone is the default arc, `jump strength <n>` overrides it, and the amount
// may be the actor's own variable (an enemy whose sheet gives it a JumpPower).
var plainJump = parser.Parse("when every 0 seconds\n  jump");
var plainJumpSpec = ActionWords.Parse(plainJump.Events[0].Body[0].Words, null);
Check(plainJumpSpec.Verb == ActionVerb.Jump &&
      Math.Abs(plainJumpSpec.Number - PhysicsMovement.DefaultJumpStrength) < 1e-9,
    "`jump` parses to ActionVerb.Jump with the default take-off strength");

var strongJump = parser.Parse("when every 0 seconds\n  jump strength 500");
var strongJumpSpec = ActionWords.Parse(strongJump.Events[0].Body[0].Words, null);
Check(strongJumpSpec.Verb == ActionVerb.Jump && Math.Abs(strongJumpSpec.Number - 500) < 1e-9,
    "`jump strength 500` keeps the authored take-off strength");

var variableJump = parser.Parse("when every 0 seconds\n  jump strength my JumpPower");
var variableJumpSpec = ActionWords.Parse(variableJump.Events[0].Body[0].Words, null);
Check(variableJumpSpec.Verb == ActionVerb.Jump &&
      variableJumpSpec.AmountNode is VariableValue jumpAmount && jumpAmount.Name == "JumpPower",
    "`jump strength my JumpPower` reads the amount from the actor's own variable");

// The scripted arc (an actor with no body): up off the strength, down under gravity, landing
// exactly at the take-off height rather than sinking through it.
double jumpHeight = 0, jumpSpeed = PhysicsMovement.JumpVelocity(350), jumpPeak = 0;
bool jumpLanded = false;
for (int jumpTick = 0; jumpTick < 300 && !jumpLanded; jumpTick++)
{
    PhysicsMovement.JumpStep(jumpHeight, jumpSpeed, 981.0, 1.0 / 60.0, out jumpHeight, out jumpSpeed);
    jumpPeak = Math.Max(jumpPeak, jumpHeight);
    jumpLanded = PhysicsMovement.JumpLanded(jumpHeight, jumpSpeed);
}
Check(jumpLanded && jumpPeak > 50 && jumpPeak < 80,
    "a 350 cm/s jump rises about 62 cm and comes back down within the second");
Check(jumpHeight == 0 && jumpSpeed == 0,
    "the scripted arc lands exactly at its take-off height, not below it");
Check(Math.Abs(PhysicsMovement.JumpVelocity(-5) - PhysicsMovement.MinJumpStrength) < 1e-9,
    "a negative strength is floored to the minimum take-off instead of cancelling the jump");

// The conditions: `me is on ground` gates a jump, `me is airborne` is its opposite, and landing
// flips them back — the crate-and-back-down loop the phase's done-when describes.
var groundProg = parser.Parse(@"when every 0 seconds
  me is on ground
  add 1 to GroundTicks

when every 0 seconds
  me is airborne
  add 1 to AirTicks");
Check(groundProg.Events.Count == 2, "`me is on ground` / `me is airborne` parse inside an event body");
Check(Conditions.Parse(groundProg.Events[0].Body[0].Words).Kind == ConditionKind.OnGround,
    "`me is on ground` parses to ConditionKind.OnGround");
Check(Conditions.Parse(groundProg.Events[1].Body[0].Words).Kind == ConditionKind.Airborne,
    "`me is airborne` parses to ConditionKind.Airborne");

var jumpWorld = new FakeWorld();
var jumper = new FakeActor("Jumper");
jumpWorld.AddActor(jumper);
var jumpEngine = FreshEngine(jumpWorld);
jumpEngine.AddSheet(jumper, groundProg);
jumpWorld.SetGrounded(jumper, true);
jumpEngine.Tick(0);
Check(jumpEngine.Variables.GetGlobal("GroundTicks").AsNumber() == 1,
    "`me is on ground` is true for an actor standing on something");
Check(jumpEngine.Variables.GetGlobal("AirTicks").AsNumber() == 0,
    "`me is airborne` is false while the actor is grounded");

jumpWorld.SetGrounded(jumper, false);
jumpEngine.Tick(1);
Check(jumpEngine.Variables.GetGlobal("GroundTicks").AsNumber() == 1 &&
      jumpEngine.Variables.GetGlobal("AirTicks").AsNumber() == 1,
    "`me is airborne` flips true once the actor leaves the ground");

jumpWorld.SetGrounded(jumper, true);
jumpEngine.Tick(2);
Check(jumpEngine.Variables.GetGlobal("GroundTicks").AsNumber() == 2,
    "landing is detected — the on-ground gate goes true again");

// ------------------------------------------------------------------
// Task 21 Part A: double jumps — `jump again` and the `my Jumps` count
// ------------------------------------------------------------------

// The word: `jump again` shares the jump verb and carries the flag the bridge checks, with and
// without a strength, and a sheet may read the strength from a variable as `jump` does.
var againJump = parser.Parse("when every 0 seconds\n  jump again");
var againSpec = ActionWords.Parse(againJump.Events[0].Body[0].Words, null);
Check(againSpec.Verb == ActionVerb.Jump && againSpec.Again &&
      Math.Abs(againSpec.Number - PhysicsMovement.DefaultJumpStrength) < 1e-9,
    "`jump again` parses to the jump verb with the counted-exception flag");

var strongAgainJump = parser.Parse("when every 0 seconds\n  jump again strength 420");
var strongAgainSpec = ActionWords.Parse(strongAgainJump.Events[0].Body[0].Words, null);
Check(strongAgainSpec.Verb == ActionVerb.Jump && strongAgainSpec.Again &&
      Math.Abs(strongAgainSpec.Number - 420) < 1e-9,
    "`jump again strength 420` keeps the authored take-off strength");

var variableAgainJump = parser.Parse("when every 0 seconds\n  jump again strength my JumpPower");
var variableAgainSpec = ActionWords.Parse(variableAgainJump.Events[0].Body[0].Words, null);
Check(variableAgainSpec.Again && variableAgainSpec.AmountNode is VariableValue againAmount &&
      againAmount.Name == "JumpPower",
    "`jump again strength my JumpPower` reads the amount from the actor's own variable");

var plainJumpAgainCheck = parser.Parse("when every 0 seconds\n  jump");
Check(!ActionWords.Parse(plainJumpAgainCheck.Events[0].Body[0].Words, null).Again,
    "a plain `jump` does not carry the airborne bypass");

// The count: `my Jumps` defaults to one take-off per landing, so a sheet that never sets it
// cannot double jump; a higher count is spent one take-off at a time and comes back on landing.
Check(PhysicsMovement.JumpsLeft(PhysicsMovement.DefaultJumps, 0) == 1,
    "`my Jumps` defaults to one take-off, so a plain jump leaves nothing for the air");
Check(PhysicsMovement.JumpsLeft(2, 0) == 2 && PhysicsMovement.JumpsLeft(2, 1) == 1 &&
      PhysicsMovement.JumpsLeft(2, 2) == 0,
    "`my Jumps` 2 spends one take-off at a time and reaches zero after two");
Check(PhysicsMovement.JumpsLeft(2, 3) == 0 && PhysicsMovement.JumpsLeft(-1, 0) == 0,
    "the count never goes below zero, however many take-offs were spent");

Check(!PhysicsMovement.CanJump(false, false, 2) && PhysicsMovement.CanJump(true, false, 0),
    "a plain `jump` is refused in the air and allowed on the ground, even with no counted jump left");
Check(PhysicsMovement.CanJump(false, true, 1) && !PhysicsMovement.CanJump(false, true, 0),
    "`jump again` passes in the air only while a counted take-off is left");

// The loop the done-when describes: ground jump, one air jump, the third refused, and landing
// hands the whole count back.
int doubleJumpsSpent = 0;
int doubleJumpsLeft = PhysicsMovement.JumpsLeft(2, doubleJumpsSpent);
Check(PhysicsMovement.CanJump(true, false, doubleJumpsLeft),
    "double jump: the ground take-off is allowed");
doubleJumpsSpent++;
doubleJumpsLeft = PhysicsMovement.JumpsLeft(2, doubleJumpsSpent);
Check(PhysicsMovement.CanJump(false, true, doubleJumpsLeft),
    "double jump: the first air take-off succeeds");
doubleJumpsSpent++;
doubleJumpsLeft = PhysicsMovement.JumpsLeft(2, doubleJumpsSpent);
Check(!PhysicsMovement.CanJump(false, true, doubleJumpsLeft),
    "double jump: the third take-off is refused");
Check(PhysicsMovement.JumpsLeft(2, 0) == 2, "double jump: landing restores the whole count");
Check(PhysicsMovement.JumpsLeft(0, 0) == 0 && !PhysicsMovement.CanJump(false, true, 0),
    "an enemy with `my Jumps` 0 never double-jumps");

// ------------------------------------------------------------------
// Task 21 Part B: wall jumps — the probe, the airborne push, `me is touching wall`
// ------------------------------------------------------------------

// The word, with and without a strength; `my JumpPower` reads a variable as `jump` does.
var wallJumpProg = parser.Parse("when every 0 seconds\n  wall jump");
var wallJumpSpec = ActionWords.Parse(wallJumpProg.Events[0].Body[0].Words, null);
Check(wallJumpSpec.Verb == ActionVerb.WallJump &&
      Math.Abs(wallJumpSpec.Number - PhysicsMovement.DefaultJumpStrength) < 1e-9,
    "`wall jump` parses to ActionVerb.WallJump with the default take-off strength");

var strongWallProg = parser.Parse("when every 0 seconds\n  wall jump strength 420");
var strongWallSpec = ActionWords.Parse(strongWallProg.Events[0].Body[0].Words, null);
Check(strongWallSpec.Verb == ActionVerb.WallJump && Math.Abs(strongWallSpec.Number - 420) < 1e-9,
    "`wall jump strength 420` keeps the authored take-off strength");

var variableWallProg = parser.Parse("when every 0 seconds\n  wall jump strength my JumpPower");
var variableWallSpec = ActionWords.Parse(variableWallProg.Events[0].Body[0].Words, null);
Check(variableWallSpec.Verb == ActionVerb.WallJump &&
      variableWallSpec.AmountNode is VariableValue wallAmount && wallAmount.Name == "JumpPower",
    "`wall jump strength my JumpPower` reads the amount from the actor's own variable");

// The probe: the heading points away from the blocked side, a corner blends the two sides, and
// no hit at all refuses (so `wall jump` has nothing to push off).
var wallSides = new PhysicsMovement.WallProbeSide[4];
wallSides[0] = new PhysicsMovement.WallProbeSide { DirX = 0, DirZ = 1, Distance = 40 };
wallSides[1] = new PhysicsMovement.WallProbeSide { DirX = 0, DirZ = -1 };
wallSides[2] = new PhysicsMovement.WallProbeSide { DirX = 1, DirZ = 0 };
wallSides[3] = new PhysicsMovement.WallProbeSide { DirX = -1, DirZ = 0 };
Check(PhysicsMovement.WallProbe(wallSides, out double wallX, out double wallZ) &&
      Math.Abs(wallX) < 1e-9 && Math.Abs(wallZ - 1) < 1e-9,
    "the wall probe's heading points away from the blocked side");

wallSides[2].Distance = 40;
Check(PhysicsMovement.WallProbe(wallSides, out wallX, out wallZ) &&
      wallX > 0.7 && wallZ > 0.7 &&
      Math.Abs(Math.Sqrt(wallX * wallX + wallZ * wallZ) - 1) < 1e-9,
    "a corner blends the two touching sides into one diagonal heading");

Check(!PhysicsMovement.WallProbe(new PhysicsMovement.WallProbeSide[4], out _, out _),
    "no side in reach means no wall, so `wall jump` has nothing to push off");

Check(!PhysicsMovement.CanWallJump(true, true) && PhysicsMovement.CanWallJump(false, true) &&
      !PhysicsMovement.CanWallJump(false, false),
    "`wall jump` is refused on the ground and with no wall, and allowed only off a wall in the air");

// The airborne push: carried between ticks while airborne, cleared on the landing tick.
PhysicsMovement.CharacterStep(0, 0, 0, 100, -50, 200, 0, false,
    PhysicsMovement.DefaultGravity, 2, 0.1,
    out double airDx, out _, out double airDz, out _, out double keptAirX, out double keptAirZ);
Check(Math.Abs(airDx - 20) < 1e-9 && airDz == 0 &&
      Math.Abs(keptAirX - 200) < 1e-9 && keptAirZ == 0,
    "an airborne character carries the wall jump's sideways speed between ticks");

PhysicsMovement.CharacterStep(0, 0, 0, 100, 0, 200, 0, true,
    PhysicsMovement.DefaultGravity, 2, 0.1,
    out double landedDx, out _, out double landedDz, out _, out double landedAirX, out double landedAirZ);
Check(landedDx == 0 && landedDz == 0 && landedAirX == 0 && landedAirZ == 0,
    "landing clears the wall jump's air speed, so it cannot slide on the ground");

// The condition reads the same answer through the world.
var wallProg = parser.Parse("when every 0 seconds\n  me is touching wall\n  add 1 to WallTicks");
Check(Conditions.Parse(wallProg.Events[0].Body[0].Words).Kind == ConditionKind.TouchingWall,
    "`me is touching wall` parses to ConditionKind.TouchingWall");
var wallWorld = new FakeWorld();
var wallActor = new FakeActor("Climber");
wallWorld.AddActor(wallActor);
var wallEngine = FreshEngine(wallWorld);
wallEngine.AddSheet(wallActor, wallProg);
wallEngine.Tick(0);
Check(wallEngine.Variables.GetGlobal("WallTicks").AsNumber() == 0,
    "`me is touching wall` is false with nothing beside the actor");
wallWorld.SetTouchingWall(wallActor, true);
wallEngine.Tick(1);
Check(wallEngine.Variables.GetGlobal("WallTicks").AsNumber() == 1,
    "`me is touching wall` is true once a wall is in reach");

// ------------------------------------------------------------------
// Task 7 G4 phase 4: `climb` / `climb down` / `stop climbing`
// ------------------------------------------------------------------

var climbProg = parser.Parse(@"when every 0 seconds
  climb Ladder");
var climbSpec = ActionWords.Parse(climbProg.Events[0].Body[0].Words, null);
Check(climbSpec.Verb == ActionVerb.Climb && climbSpec.Thing == "Ladder" && climbSpec.Dir == "" &&
      Math.Abs(climbSpec.Number - PhysicsMovement.DefaultClimbSpeed) < 1e-9,
    "`climb Ladder` parses to ActionVerb.Climb with the default pace, climbing up");

var fastClimbProg = parser.Parse(@"when every 0 seconds
  climb Ladder speed 120");
var fastClimbSpec = ActionWords.Parse(fastClimbProg.Events[0].Body[0].Words, null);
Check(fastClimbSpec.Verb == ActionVerb.Climb && Math.Abs(fastClimbSpec.Number - 120) < 1e-9,
    "`climb Ladder speed 120` keeps the authored pace");

var downClimbProg = parser.Parse(@"when every 0 seconds
  climb down Ladder");
var downClimbSpec = ActionWords.Parse(downClimbProg.Events[0].Body[0].Words, null);
Check(downClimbSpec.Verb == ActionVerb.Climb && downClimbSpec.Dir == "down" &&
      downClimbSpec.Thing == "Ladder",
    "`climb down Ladder` parses with the downward direction");

var varClimbProg = parser.Parse(@"when every 0 seconds
  climb Ladder speed my ClimbSpeed");
var varClimbSpec = ActionWords.Parse(varClimbProg.Events[0].Body[0].Words, null);
Check(varClimbSpec.Verb == ActionVerb.Climb &&
      varClimbSpec.AmountNode is VariableValue climbAmount && climbAmount.Name == "ClimbSpeed",
    "`climb Ladder speed my ClimbSpeed` reads the pace from the actor's variable");

var letGoProg = parser.Parse(@"when every 0 seconds
  stop climbing");
var letGoSpec = ActionWords.Parse(letGoProg.Events[0].Body[0].Words, null);
Check(letGoSpec.Verb == ActionVerb.StopClimbing, "`stop climbing` parses to ActionVerb.StopClimbing");

// The climb math: a tick moves the authored distance, the span clamps both ends, and reaching
// the end the climb was heading for is reported — that is what ends a climb at the top/bottom.
Check(Math.Abs(PhysicsMovement.ClimbStep(0, 0, 400, 150, 1, 1.0) - 150) < 1e-9,
    "a climb tick moves speed x deltaTime upward");
Check(Math.Abs(PhysicsMovement.ClimbStep(150, 0, 400, 150, -1, 1.0) - 0) < 1e-9,
    "`climb down` moves the same distance downward");
Check(Math.Abs(PhysicsMovement.ClimbStep(390, 0, 400, 150, 1, 1.0) - 400) < 1e-9 &&
      !PhysicsMovement.ClimbFinished(390, 0, 400, 1),
    "the climb clamps at the ladder's top instead of overshooting it");
Check(PhysicsMovement.ClimbFinished(400, 0, 400, 1) &&
      PhysicsMovement.ClimbFinished(0, 0, 400, -1) &&
      !PhysicsMovement.ClimbFinished(400, 0, 400, -1),
    "a climb finishes at the end it was heading toward, not the one it started from");
Check(Math.Abs(PhysicsMovement.ClimbStep(200, 0, 400, -150, 1, 1.0) - 350) < 1e-9,
    "a negative pace is treated as a magnitude — direction comes from `down`");

// `me is climbing` — the ladder state as a condition, so a sheet does not need its own flag.
var climbingProg = parser.Parse(@"when every 0 seconds
  me is climbing
  add 1 to ClimbTicks");
Check(Conditions.Parse(climbingProg.Events[0].Body[0].Words).Kind == ConditionKind.Climbing,
    "`me is climbing` parses to ConditionKind.Climbing");

var climbWorld = new FakeWorld();
var climber = new FakeActor("Climber");
climbWorld.AddActor(climber);
var climbEngine = FreshEngine(climbWorld);
climbEngine.AddSheet(climber, climbingProg);
climbEngine.Tick(0);
Check(climbEngine.Variables.GetGlobal("ClimbTicks").AsNumber() == 0,
    "`me is climbing` is false for an actor standing on the ground");

climbWorld.SetClimbing(climber, true);
climbEngine.Tick(1);
Check(climbEngine.Variables.GetGlobal("ClimbTicks").AsNumber() == 1,
    "`me is climbing` fires while the actor holds a ladder");

climbWorld.SetClimbing(climber, false);
climbEngine.Tick(2);
Check(climbEngine.Variables.GetGlobal("ClimbTicks").AsNumber() == 1,
    "`me is climbing` goes false again once the actor lets go");
    }
}
