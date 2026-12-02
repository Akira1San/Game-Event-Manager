using Game;

// Task_FPS Phase 5 Part D: axis constraints x / y / z. The interface is three tick boxes on the
// actor's EventSheet — no new word — and the rule is arithmetic the suite owns: a ticked axis is
// dropped from the move heading, and a heading that was entirely along it does nothing at all.
partial class Program
{
    static void RunAxisConstraintTests()
    {
// ------------------------------------------------------------------
// The flags: three independent bits, and "none" is a real value
// ------------------------------------------------------------------
Check(AxisConstraint.Of(false, false, false) == AxisFreeze.None,
    "no box ticked is free movement, so an existing sheet moves exactly as it did");
Check(AxisConstraint.Of(true, false, false) == AxisFreeze.X &&
      AxisConstraint.Of(false, true, false) == AxisFreeze.Y &&
      AxisConstraint.Of(false, false, true) == AxisFreeze.Z,
    "each tick box is its own axis, not one shared switch");
Check(AxisConstraint.Of(true, true, true) == AxisFreeze.All &&
      AxisConstraint.Of(true, true, true) == (AxisFreeze.X | AxisFreeze.Y | AxisFreeze.Z),
    "all three ticked is a pin, and the set is a plain OR so combinations add up");
Check(AxisConstraint.IsFrozen(AxisFreeze.X, 'x') && !AxisConstraint.IsFrozen(AxisFreeze.X, 'y') &&
      !AxisConstraint.IsFrozen(AxisFreeze.X, 'z') && AxisConstraint.IsFrozen(AxisFreeze.All, 'z'),
    "an axis reads as frozen only when its own bit is set");
Check(!AxisConstraint.IsFrozen(AxisFreeze.All, 'w') && !AxisConstraint.IsFrozen(AxisFreeze.None, 'X') &&
      AxisConstraint.IsFrozen(AxisFreeze.X, 'X'),
    "a letter that is not an axis is never frozen, so a typo stops nothing instead of everything");

// ------------------------------------------------------------------
// The heading: the frozen components go, everything else is untouched
// ------------------------------------------------------------------
double x, y, z;
AxisConstraint.Heading(AxisFreeze.None, 0.6, -0.8, 0.25, out x, out y, out z);
Check(x == 0.6 && y == -0.8 && z == 0.25,
    "a free actor's heading passes through untouched, so an unlocked move cannot change");
AxisConstraint.Heading(AxisFreeze.X, 1, 0, 0, out x, out y, out z);
Check(x == 0 && y == 0 && z == 0 && AxisConstraint.StopsMove(x, y, z),
    "walking straight into a frozen axis stands still, so the bridge skips the tick instead of sliding");
AxisConstraint.Heading(AxisFreeze.X, 0.5, 0, 0.5, out x, out y, out z);
Check(x == 0 && y == 0 && z == 0.5 && !AxisConstraint.StopsMove(x, y, z),
    "a diagonal keeps the part it may travel: an X-frozen actor slides along Z");
AxisConstraint.Heading(AxisFreeze.Y, 0, 1, 0, out x, out y, out z);
Check(y == 0 && AxisConstraint.StopsMove(x, y, z),
    "Y frozen is no rising or falling, which is what holds a body at its own height");
AxisConstraint.Heading(AxisFreeze.Z, 0, -1, 0.75, out x, out y, out z);
Check(z == 0 && y == -1 && x == 0,
    "Z frozen drops only Z, so a climb along Y still works on a rail that cannot advance");
AxisConstraint.Heading(AxisFreeze.All, 0.2, 0.3, 0.4, out x, out y, out z);
Check(AxisConstraint.StopsMove(x, y, z), "a pin leaves nothing to walk at all");
Check(!AxisConstraint.StopsMove(0, 0, 0.0001),
    "a small but real component is still travel, so the stop test cannot swallow a slow move");

// ------------------------------------------------------------------
// The mirror: `my ConstraintX is 1` reads the same bit the bridge reads
// ------------------------------------------------------------------
Check(AxisConstraint.VariableName('x') == "ConstraintX" &&
      AxisConstraint.VariableName('Y') == "ConstraintY" &&
      AxisConstraint.VariableName('z') == "ConstraintZ",
    "each axis mirrors under the name a sheet would gate on, so `my ConstraintX is 1` is the readable form");
Check(AxisConstraint.VariableName('w') == AxisConstraint.VariablePrefix,
    "an unknown letter mirrors as the bare prefix rather than a half-built name");

// ------------------------------------------------------------------
// The wiring: a box on the sheet, the flag on the runtime sheet, the bridge reading it
// ------------------------------------------------------------------
var axisEngine = FreshEngine(new FakeWorld());
var axisSheet = axisEngine.AddSheet(new FakeActor("Rail"),
    parser.Parse("when me appears\n  move forward speed 5"));
Check(axisSheet.Frozen == AxisFreeze.None,
    "a sheet starts free: no axis is constrained unless a box says so");
axisSheet.Frozen = AxisConstraint.Of(true, false, false);
axisEngine.SwapSheetProgram(axisSheet, parser.Parse("when me appears\n  move forward speed 9"));
Check(axisSheet.Frozen == AxisFreeze.X,
    "the freeze survives a hot-reload swap, like the other per-actor opt-ins");

string sheetSource = File.ReadAllText("Source/Game/Bridge/EventSheet.cs");
Check(sheetSource.Contains("public bool ConstrainX", StringComparison.Ordinal) &&
      sheetSource.Contains("public bool ConstrainY", StringComparison.Ordinal) &&
      sheetSource.Contains("public bool ConstrainZ", StringComparison.Ordinal),
    "the editor interface is three tick boxes, so the constraint costs the language no word");
string bridgeSource = File.ReadAllText("Source/Game/Bridge/FlaxActions/FlaxActions.Movement.cs");
Check(bridgeSource.Contains("AxisConstraint.Heading", StringComparison.Ordinal) &&
      bridgeSource.Contains("AxisFreeze frozen = FrozenAxes(subject)", StringComparison.Ordinal),
    "the move bridge drops the frozen components before any body mode moves the actor");
string managerSource = File.ReadAllText("Source/Game/Bridge/EventsManager.cs");
Check(managerSource.Contains("AxisConstraint.Of(", StringComparison.Ordinal) &&
      managerSource.Contains("AxisConstraint.VariableName", StringComparison.Ordinal),
    "attaching a sheet copies the boxes and mirrors them, so the flag and the mirror cannot disagree");

bool axisWord = false;
foreach (var entry in WordRegistry.All)
    if (entry.Word.Contains("constrain", StringComparison.OrdinalIgnoreCase) ||
        entry.Word.Contains("axis", StringComparison.OrdinalIgnoreCase))
        axisWord = true;
Check(!axisWord,
    "no keyword was added: the constraint is a tick box, and the mirror is an ordinary `my` variable");
    }
}
