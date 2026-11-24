using Game;
using System.Text;
using System.Text.Json;

// `expect` / `pass` self-test assertions, timeouts and the shipped sheet.
partial class Program
{
    static void RunSelfTestTests()
    {
// ------------------------------------------------------------------
// Task 51 Part A: `expect` / `pass` self-test assertions.
// ------------------------------------------------------------------

var expectParse = parser.Parse("when me appears\n  expect my Health is 0\n");
var expectNode = expectParse.Events[0].Body[0].Statement as ExpectNode;
Check(expectNode != null, "`expect my Health is 0` parses to an ExpectNode");
Check(expectNode != null && expectNode.Condition.Kind == ConditionKind.Equal &&
      expectNode.Condition.Owner == "my" && expectNode.Condition.Name == "Health" &&
      expectNode.Condition.Right is NumberValue expectNum && expectNum.Value == 0,
    "`expect my Health is 0` re-parses its tail through Conditions.Parse (my Health Equal 0)");

Check(parser.Parse("when me appears\n  pass\n").Events[0].Body[0].Statement is PassNode,
    "`pass` parses to a PassNode");

string expectBare = null;
try
{
    parser.Parse("when me appears\n  expect is 0\n");
}
catch (ParseException error)
{
    expectBare = error.Message;
}
Check(expectBare != null && expectBare.Contains("expect") && expectBare.Contains("condition"),
    "`expect` with no condition is a friendly parse error");

string expectEmpty = null;
try
{
    parser.Parse("when me appears\n  expect\n");
}
catch (ParseException error)
{
    expectEmpty = error.Message;
}
Check(expectEmpty != null && expectEmpty.Contains("expect"),
    "`expect` with no tail is a friendly parse error");

// Runtime: a true expectation followed by `pass` marks the case passed.
var passEngine = FreshEngine(new FakeWorld());
var passSheet = new FakeActor("Greeter");
var passWarnings = new List<string>();
passEngine.OnRuntimeWarning = message => passWarnings.Add(message);
passEngine.AddSheet(passSheet, parser.Parse(@"when game starts
  set my Health to 0
  expect my Health is 0
  pass"));
passEngine.SessionStarted();
passEngine.Tick(0);
Check(passWarnings.Count == 0 && SelfTest.TestPassed == 1 && SelfTest.TestFailed == 0,
    "a true `expect` followed by `pass` marks the case passed");
Check(SelfTest.Cases.Count == 1 && SelfTest.Cases[0].State == CaseState.Passed,
    "the case record reaches Passed");

// Runtime: a false expectation fails the case and `pass` is not counted again.
var failEngine = FreshEngine(new FakeWorld());
failEngine.AddSheet(new FakeActor("Greeter"), parser.Parse(@"when game starts
  set my Health to 10
  expect my Health is 0
  pass"));
failEngine.SessionStarted();
failEngine.Tick(0);
Check(SelfTest.TestFailed == 1 && SelfTest.TestPassed == 1,
    "a false `expect` marks the case failed (pass is guarded, not double-counted)");

// `pass` outside a case (no `expect` in the block) warns instead of passing anything.
var passOutside = FreshEngine(new FakeWorld());
var passOutsideWarnings = new List<string>();
passOutside.OnRuntimeWarning = message => passOutsideWarnings.Add(message);
passOutside.AddSheet(new FakeActor("Greeter"), parser.Parse("when game starts\n  pass\n"));
passOutside.SessionStarted();
passOutside.Tick(0);
Check(passOutsideWarnings.Count > 0 && passOutsideWarnings[0].Contains("outside a `test` case") &&
      SelfTest.TestPassed == 1 && SelfTest.TestFailed == 1,
    "`pass` outside a case is a friendly runtime warning and counts nothing");

// A false `expect` with no `pass` still fails the case.
var expectFalse = FreshEngine(new FakeWorld());
var expectFalseWarnings = new List<string>();
expectFalse.OnRuntimeWarning = message => expectFalseWarnings.Add(message);
expectFalse.AddSheet(new FakeActor("Greeter"), parser.Parse("when game starts\n  expect my Health is 5\n"));
expectFalse.SessionStarted();
expectFalse.Tick(0);
Check(SelfTest.TestFailed == 2 && SelfTest.TestPassed == 1,
    "a false `expect` fails the case even without `pass`");

// Counters accumulate across sheets: sheet A passes, sheet B fails.
var multi = FreshEngine(new FakeWorld());
multi.AddSheet(new FakeActor("A"), parser.Parse(@"when game starts
  set my X to 1
  expect my X is 1
  pass"));
multi.AddSheet(new FakeActor("B"), parser.Parse(@"when game starts
  set my Y to 2
  expect my Y is 3
  pass"));
multi.SessionStarted();
multi.Tick(0);
Check(SelfTest.TestPassed == 2 && SelfTest.TestFailed == 3 && SelfTest.Cases.Count == 5,
    "five cases give two passes and three fails");

// ------------------------------------------------------------------
// Task 51 Part B: `test`, timeouts, warnings and `when self test ends`.
// ------------------------------------------------------------------
// label defaulting
ResetSelfTest();
var labelEngine = FreshEngine(new FakeWorld());
labelEngine.AddSheet(new FakeActor("Greeter"), parser.Parse(@"when game starts
  expect my Health is 0
  pass"));
labelEngine.SessionStarted();
labelEngine.Tick(0);
Check(SelfTest.Cases.Count == 1 && SelfTest.Cases[0].Label == "case 1" && SelfTest.Cases[0].State == CaseState.Passed,
    "a case without `test` defaults to `case 1` and reaches Passed");

// explicit `test "<label>"` label + pass
ResetSelfTest();
var passB = FreshEngine(new FakeWorld());
passB.AddSheet(new FakeActor("Greeter"), parser.Parse(@"when game starts
  test ""first""
  set my Health to 0
  expect my Health is 0
  pass"));
passB.SessionStarted();
passB.Tick(0);
Check(SelfTest.TestPassed == 1 && SelfTest.TestFailed == 0, "a `test`-labeled case that passes counts one pass");
Check(SelfTest.Cases.Count == 1 && SelfTest.Cases[0].Label == "first" && SelfTest.Cases[0].State == CaseState.Passed,
    "the `test` label is captured onto the case");

// SKIP: a case whose gate never opens, plus `when self test ends` raised once
ResetSelfTest();
var partBSkipEngine = FreshEngine(new FakeWorld());
var partBSkipWarnings = new List<string>();
partBSkipEngine.OnRuntimeWarning = message => partBSkipWarnings.Add(message);
partBSkipEngine.AddSheet(new FakeActor("Greeter"), parser.Parse(@"when every 60 seconds
  test ""never""
  expect my X is 1
  pass"));
partBSkipEngine.SessionStarted();
partBSkipEngine.Tick(0);
Check(SelfTest.Cases.Count == 1 && SelfTest.Cases[0].Label == "never" && SelfTest.Cases[0].State == CaseState.Skipped,
    "a case whose gate never opens is Skipped, not Passed");
Check(SelfTest.Cases[0].GateText.Contains("60 seconds"), "the SKIP gate text names the trigger that never opened");
Check(SelfTest.SelfTestEndsRaises == 1, "`when self test ends` is raised once when every case has settled");

// timeout quotes the last line reached
ResetSelfTest();
var timeoutEngine = FreshEngine(new FakeWorld());
timeoutEngine.AddSheet(new FakeActor("Greeter"), parser.Parse(@"when game starts
  self test timeout 1 seconds
  test ""slow""
  wait 10 seconds
  expect my X is 1
  pass"));
timeoutEngine.SessionStarted();
timeoutEngine.Tick(0);
timeoutEngine.Tick(2);
Check(SelfTest.TestFailed == 1, "a case past its deadline fails once");
Check(SelfTest.Cases[0].State == CaseState.Failed && SelfTest.Cases[0].FailureReason.Contains("timed out after 1s"),
    "the FAIL reason reports the timeout");
Check(SelfTest.Cases[0].FailureReason.Contains("wait 10 seconds"), "the timeout quotes the last statement line reached");
Check(SelfTest.SelfTestEndsRaises == 1, "`when self test ends` is raised once after the timeout");

// warning capture on FAIL
ResetSelfTest();
var warnEngine = FreshEngine(new FakeWorld());
var warnMsgs = new List<string>();
warnEngine.OnRuntimeWarning = message => warnMsgs.Add(message);
warnEngine.AddSheet(new FakeActor("Greeter"), parser.Parse(@"when game starts
  test ""warns""
  set my Damage to field ""MissingField"" of ""Sword"" in ""item""
  expect my Damage is 5
  pass"));
warnEngine.SessionStarted();
warnEngine.Tick(0);
Check(warnMsgs.Count > 0, "the missing field raised a warning");
Check(SelfTest.TestFailed == 1, "the expect failed");
Check(SelfTest.Cases[0].State == CaseState.Failed && SelfTest.Cases[0].Warnings.Count > 0,
    "the warning was captured on the failing case");
Check(SelfTest.Cases[0].FailureReason.Contains("MissingField"), "the FAIL reason carries the captured warning");

// `when self test ends` fires once and its listener runs
ResetSelfTest();
var endsEngine = FreshEngine(new FakeWorld());
endsEngine.AddSheet(new FakeActor("Runner"), parser.Parse(@"when game starts
  test ""a""
  expect my Health is 0
  pass"));
endsEngine.AddSheet(new FakeActor("Listener"), parser.Parse(@"when self test ends
  set Ended to 1"));
endsEngine.SessionStarted();
endsEngine.Tick(0);
endsEngine.Tick(1);
Check(SelfTest.SelfTestEndsRaises == 1, "`when self test ends` is raised exactly once");
Check(endsEngine.Variables.GetGlobal("Ended").AsNumber() == 1, "the `when self test ends` listener ran");

// `self test timeout <n> seconds` changes the deadline
ResetSelfTest();
var deadlineEngine = FreshEngine(new FakeWorld());
deadlineEngine.AddSheet(new FakeActor("Greeter"), parser.Parse(@"when game starts
  self test timeout 0.5 seconds
  test ""quick""
  wait 2 seconds
  expect my X is 1
  pass"));
deadlineEngine.SessionStarted();
deadlineEngine.Tick(0);
deadlineEngine.Tick(1);
Check(SelfTest.TestFailed == 1 && SelfTest.Cases[0].FailureReason.Contains("timed out after 0.5s"),
    "the configured timeout overrides the default 5 seconds");

// the TestPassed / TestFailed counters are synced to globals each tick
ResetSelfTest();
var counterEngine = FreshEngine(new FakeWorld());
counterEngine.AddSheet(new FakeActor("Greeter"), parser.Parse(@"when game starts
  test ""c1""
  expect my Health is 0
  pass"));
counterEngine.AddSheet(new FakeActor("Greeter2"), parser.Parse(@"when game starts
  test ""c2""
  expect my Health is 5
  pass"));
counterEngine.SessionStarted();
counterEngine.Tick(0);
Check(SelfTest.TestPassed == 1 && SelfTest.TestFailed == 1, "one case passes and one fails");
Check(counterEngine.Variables.GetGlobal("TestPassed").AsNumber() == 1, "`TestPassed` is synced to a global");
Check(counterEngine.Variables.GetGlobal("TestFailed").AsNumber() == 1, "`TestFailed` is synced to a global");

// ------------------------------------------------------------------
// Task 51 Part C: the shipped self-test sheet and its scene.
// ------------------------------------------------------------------
SelfTest.Reset();
Check(SelfTest.Cases.Count == 0 && SelfTest.TestPassed == 0 && SelfTest.TestFailed == 0 &&
      SelfTest.SelfTestEndsRaises == 0 && Math.Abs(SelfTest.TimeoutSeconds - 5.0) < 1e-9,
    "`SelfTest.Reset` clears the static round so a second editor Play reports only itself");

string selfTestEventsPath = "Source/Game/GameFiles/SelfTest.events";
var selfTestProgram = parser.Parse(File.ReadAllText(selfTestEventsPath));
var selfTestUnknown = new List<string>();
var selfTestLabels = new List<string>();
int selfTestActions = 0;
foreach (var selfTestEvent in selfTestProgram.Events)
{
    bool carriesExpect = false;
    string selfTestLabel = "";
    foreach (var selfTestLine in selfTestEvent.Body)
    {
        if (selfTestLine.Statement is ExpectNode)
            carriesExpect = true;
        if (selfTestLine.Statement is TestNode selfTestTest && selfTestLabel.Length == 0)
            selfTestLabel = selfTestTest.Label;
        if (selfTestLine.IsCondition)
            continue;
        RawActionNode selfTestRaw = selfTestLine.Statement as RawActionNode;
        if (selfTestRaw == null)
            continue;
        selfTestActions++;
        string selfTestVerb = selfTestRaw.Words[0].Text;
        ActionSpec selfTestSpec = ActionWords.Parse(selfTestRaw.Words, null);
        // `wait`, `print` and `send` are runtime statements handled beside ActionWords, exactly
        // like the platformer example's own word check.
        if (selfTestSpec.Verb == ActionVerb.Unknown &&
            selfTestVerb != "wait" && selfTestVerb != "print" && selfTestVerb != "send")
            selfTestUnknown.Add(string.Join(" ", selfTestRaw.Words.ConvertAll(word => word.Text)));
    }
    if (carriesExpect)
        selfTestLabels.Add(selfTestLabel);
}
if (selfTestUnknown.Count > 0)
    Console.WriteLine("  first self-test line that is not a shipped word: " + selfTestUnknown[0]);
Check(selfTestActions > 50 && selfTestUnknown.Count == 0,
    $"every action line in SelfTest.events is a shipped word ({selfTestActions} lines), so the example cannot drift");
Check(selfTestLabels.Count == 13 && selfTestLabels[0] == "variables and set/add" &&
      selfTestLabels[selfTestLabels.Count - 1] == "destroy removes the prop (editor only)",
    $"SelfTest.events carries the 13 chained cases in order ({selfTestLabels.Count} found)");
Check(selfTestLabels.IndexOf("contact is enter-edge (editor only)") >= 0 &&
      selfTestLabels.IndexOf("sees then stops seeing (editor only)") >= 0 &&
      selfTestLabels.IndexOf("jump takes off and lands (editor only)") >= 0 &&
      selfTestLabels.IndexOf("ladder climb starts and lands (editor only)") >= 0 &&
      selfTestLabels.IndexOf("checkpoint saves on touch (editor only)") >= 0 &&
      selfTestLabels.IndexOf("respawn at returns to the marker (editor only)") >= 0 &&
      selfTestLabels.IndexOf("spawn runs the clone sheet (editor only)") >= 0 &&
      selfTestLabels.IndexOf("destroy removes the prop (editor only)") >= 0,
    "the editor-only cases keep their `(editor only)` tag, the documented Part D list");
Check(selfTestLabels.IndexOf("variables and set/add") >= 0 &&
      selfTestLabels.IndexOf("timers and wait") >= 0 &&
      selfTestLabels.IndexOf("an edge fires once, not per tick") >= 0 &&
      selfTestLabels.IndexOf("goto arrives at the marker") >= 0 &&
      selfTestLabels.IndexOf("message routes to the dummy") >= 0,
    "the headless-safe cases are present and untagged");
Check(string.Join(",", selfTestLabels.FindAll(l => l.Length == 0)) == "",
    "every self-test case carries a `test` label");

// The scene is authored JSON; these checks keep the sheet's actor names and the Self Test flag
// from drifting away from the file the suite just parsed.
string selfTestScenePath = "Content/scenes/SelfTest.scene";
string selfTestScene = File.ReadAllText(selfTestScenePath);
Check(selfTestScene.Contains("\"SelfTestSheet\": true") &&
      selfTestScene.Contains("\"EventFile\": \"SelfTest\"") &&
      selfTestScene.Contains("Game.EventsManager"),
    "SelfTest.scene marks its player's sheet `Self Test` and carries the required EventsManager");
string[] selfTestActors =
{
    "\"Name\": \"Player\"", "\"Name\": \"StartPad\"", "\"Name\": \"JumpPad\"", "\"Name\": \"Marker\"",
    "\"Name\": \"TouchPad\"", "\"Name\": \"WatchPoint\"", "\"Name\": \"FarAway\"",
    "\"Name\": \"LadderFoot\"", "\"Name\": \"Ladder\"", "\"Name\": \"CheckpointA\"",
    "\"Name\": \"SpawnPoint\"", "\"Name\": \"BreakPoint\"", "\"Name\": \"Dummy\"",
    "\"Name\": \"Breakable\"", "\"Name\": \"SelfTest_Coin\"", "\"Name\": \"ResultLabel\"",
};
bool selfTestSceneActors = true;
foreach (string selfTestActor in selfTestActors)
{
    if (!selfTestScene.Contains(selfTestActor))
    {
        selfTestSceneActors = false;
        Console.WriteLine("  SelfTest.scene is missing " + selfTestActor);
    }
}
Check(selfTestSceneActors, "SelfTest.scene holds every prop, marker and label the sheet names");

// ------------------------------------------------------------------
// Task 51 Part D: the headless tier — the shipped sheet against a fake world.
// ------------------------------------------------------------------
// The documented editor tier. A case belongs here only when the fake world cannot reach it
// (real ray-casts, collider contacts, a jump arc, the ladder probe, clone spawn); the suite
// compares this list with the file's own tags, so a case cannot be quietly demoted to it.
var headlessExcluded = new List<string>
{
    "contact is enter-edge (editor only)",
    "sees then stops seeing (editor only)",
    "jump takes off and lands (editor only)",
    "ladder climb starts and lands (editor only)",
    "checkpoint saves on touch (editor only)",
    "respawn at returns to the marker (editor only)",
    "spawn runs the clone sheet (editor only)",
    "destroy removes the prop (editor only)",
};
Check(string.Join(" | ", selfTestLabels.FindAll(label => label.EndsWith("(editor only)"))) ==
      string.Join(" | ", headlessExcluded),
    "the shipped `(editor only)` tags are exactly the documented Part D list, in file order");

SelfTest.Reset();
SelfTest.ExcludedLabels.Add("demo");
SelfTest.Reset();
Check(!SelfTest.IsExcluded("demo") && SelfTest.ExcludedLabels.Count == 0,
    "`SelfTest.Reset` clears the headless exclusions, so a Play runs every case");

foreach (string headlessLabel in headlessExcluded)
    SelfTest.ExcludedLabels.Add(headlessLabel);

var headlessWorld = new FakeWorld();
var headlessEngine = FreshEngine(headlessWorld);
var headlessPlayer = new FakeActor("Player");
var headlessDummy = new FakeActor("Dummy");
var headlessMarker = new FakeActor("Marker");
var headlessResult = new FakeActor("ResultLabel");
headlessWorld.AddActor(headlessPlayer);
headlessWorld.AddActor(headlessDummy);
headlessWorld.AddActor(headlessMarker);
headlessWorld.AddActor(headlessResult);
// The one bridge verb the headless cases reach is `goto <waypoint>`: the fake bridge answers the
// walk by landing the distance the `when me arrives at` poll reads, so the arrival edge is real
// runtime behaviour and only the movement itself is faked.
headlessEngine.OnRawAction = (context, words) =>
{
    if (words.Count >= 2 && words[0].Text == "goto")
    {
        object headlessTarget = headlessWorld.FindActor(words[1].Text);
        if (headlessTarget != null)
            headlessWorld.SetDistance(context.Me, headlessTarget, 0);
    }
};
var headlessDummyProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/SelfTest_Dummy.events"));
headlessEngine.AddSheet(headlessPlayer, selfTestProgram);
headlessEngine.AddSheet(headlessDummy, headlessDummyProgram);
headlessEngine.SessionStarted();
// ~20 s of 50 ms frames: the sheet's own waits total under 8 s, so this is generous rather than
// tuned to the run.
for (int headlessStep = 0; headlessStep <= 400 && SelfTest.SelfTestEndsRaises == 0; headlessStep++)
    headlessEngine.Tick(headlessStep * 0.05);

foreach (var headlessCase in SelfTest.Cases)
{
    if (headlessCase.State == CaseState.Failed)
        Console.WriteLine("  headless FAIL " + headlessCase.Label + " — " + headlessCase.FailureReason);
    else if (headlessCase.State == CaseState.Skipped && !headlessExcluded.Contains(headlessCase.Label))
        Console.WriteLine("  headless SKIP " + headlessCase.Label + " — " + headlessCase.GateText);
}
Check(SelfTest.Cases.Count == 13,
    $"the shipped file registers its 13 cases against the fake world ({SelfTest.Cases.Count} found)");
Check(SelfTest.TestFailed == 0, $"no headless case fails ({SelfTest.TestFailed} failed)");
var headlessPassed = SelfTest.Cases.FindAll(c => c.State == CaseState.Passed);
Check(SelfTest.TestPassed == 5 && headlessPassed.Count == 5,
    $"the five bridge-free cases pass headless ({SelfTest.TestPassed} passed)");
Check(string.Join(",", headlessPassed.ConvertAll(c => c.Label)) ==
      "variables and set/add,timers and wait,an edge fires once, not per tick,goto arrives at the marker,message routes to the dummy",
    "the headless PASS split is exactly the five documented bridge-free cases, in order");
Check(SelfTest.SkippedCount() == 8 && SelfTest.Cases.TrueForAll(c =>
          c.State != CaseState.Skipped || headlessExcluded.Contains(c.Label)),
    "the eight editor-only cases report SKIP and nothing else does");
Check(SelfTest.SelfTestEndsRaises == 1,
    "the shipped sheet raises `when self test ends` once in the headless tier");
SelfTest.ExcludedLabels.Clear();

var sight = parser.Parse("when me appears\n  hide me\n\nwhen me stops seeing Player by 8\n  show me\n");
Check(sight.Events.Count == 2 && sight.Events[1].Trigger.Count == 6,
      "`when me stops seeing Player by 8` validates through the alt trigger shape");

var animEnd = parser.Parse("when anim \"Shoot\" ends\n  play anim \"Idle\"\n");
Check(animEnd.Events.Count == 1, "`when anim \"Shoot\" ends` parses as an event");
var animDesc = TriggerClassifier.Classify(animEnd.Events[0]);
Check(animDesc.Kind == TriggerKind.AnimEnd && animDesc.RequireName == "Shoot",
    "`when anim \"Shoot\" ends` classifies to AnimEnd with RequireName \"Shoot\"");

var animEndEngine = FreshEngine(new FakeWorld());
animEndEngine.AddSheet(new FakeActor("Dragon"),
    parser.Parse("when anim \"shoot\" ends\n  set AnimEnded to 1\n"));
animEndEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.AnimEnd, Name = "Shoot" });
animEndEngine.Tick(0);
Check(animEndEngine.Variables.GetGlobal("AnimEnded").AsNumber() == 1,
    "`when anim \"shoot\" ends` matches the clip name case-insensitively");

// ---- Task 33 Part B: time/percent and marker triggers ----

var animReaches = parser.Parse("when anim \"Attack\" reaches 60%\n  set Impact to 1\n");
var reachesDesc = TriggerClassifier.Classify(animReaches.Events[0]);
Check(reachesDesc.Kind == TriggerKind.AnimReaches && reachesDesc.RequireName == "Attack" &&
      Math.Abs(reachesDesc.Percent - 60) < 1e-9,
    "`when anim \"Attack\" reaches 60%` classifies to AnimReaches at 60%");

var animStarts = parser.Parse("when anim \"Attack\" reaches 0%\n  set Impact to 1\n");
Check(TriggerClassifier.Classify(animStarts.Events[0]).Percent == 0,
    "`reaches 0%` is a legal edge");

var animMarker = parser.Parse("when anim \"Attack\" hits \"impact\"\n  set Impact to 1\n");
var markerDesc = TriggerClassifier.Classify(animMarker.Events[0]);
Check(markerDesc.Kind == TriggerKind.AnimMarker && markerDesc.RequireName == "Attack" &&
      markerDesc.RequireMarker == "impact",
    "`when anim \"Attack\" hits \"impact\"` classifies to AnimMarker");

var markerEngine = FreshEngine(new FakeWorld());
markerEngine.AddSheet(new FakeActor("Swordsman"),
    parser.Parse("when anim \"attack\" hits \"IMPACT\"\n  add 1 to Hits\n"));
markerEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.AnimMarker, Name = "Attack", Marker = "impact" });
markerEngine.Tick(0);
markerEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.AnimMarker, Name = "Attack", Marker = "whoosh" });
markerEngine.Tick(0.1);
Check(markerEngine.Variables.GetGlobal("Hits").AsNumber() == 1,
    "`when anim ... hits` matches clip and marker loosely; a different marker does not fire it");

var reachWorld = new FakeWorld();
var reachEngine = FreshEngine(reachWorld);
var hero = new FakeActor("Hero");
reachEngine.AddSheet(hero, parser.Parse("when anim \"Attack\" reaches 50%\n  add 1 to Ticks\n"));
reachWorld.SetAnimProgress(hero, "Attack", 0.2, 1);
reachEngine.Tick(0);
Check(reachEngine.Variables.GetGlobal("Ticks").AsNumber() == 0,
    "a percent trigger waits until playback reaches it");
reachWorld.SetAnimProgress(hero, "Attack", 0.5, 1);
reachEngine.Tick(0.1);
Check(reachEngine.Variables.GetGlobal("Ticks").AsNumber() == 1,
    "`when anim ... reaches 50%` fires on the crossing edge");
reachWorld.SetAnimProgress(hero, "Attack", 0.9, 1);
reachEngine.Tick(0.2);
Check(reachEngine.Variables.GetGlobal("Ticks").AsNumber() == 1,
    "the same play fires the percent trigger only once");
reachWorld.SetAnimProgress(hero, "Attack", 0.2, 2);
reachEngine.Tick(0.3);
reachWorld.SetAnimProgress(hero, "Attack", 0.7, 2);
reachEngine.Tick(0.4);
Check(reachEngine.Variables.GetGlobal("Ticks").AsNumber() == 2,
    "playing the clip again re-arms the percent trigger");

Check(Math.Abs(AnimPlayback.Progress(12, 10, 2, 1, false) - 1) < 1e-9 &&
      Math.Abs(AnimPlayback.Progress(11, 10, 2, 2, false) - 1) < 1e-9 &&
      Math.Abs(AnimPlayback.Progress(10, 10, 2, 1, false)) < 1e-9 &&
      Math.Abs(AnimPlayback.Progress(12, 10, 2, 1, true) - 1) < 1e-9 &&
      Math.Abs(AnimPlayback.Progress(14, 10, 2, 1, true) - 2) < 1e-9,
    "clip progress follows the speed, clamps a one-shot at 100% and keeps counting a loop");
Check(AnimPlayback.Crossed(0, 0) && AnimPlayback.Crossed(0.6, 60) && !AnimPlayback.Crossed(0.59, 60),
    "the percent edge covers 0% and the exact crossing");

// A speed change mid-clip must not make the percent jump: half a clip played at 1x, then
// switched to 2x, still reads 50% at that instant and continues to the end at the new pace.
double halfAtOne = AnimPlayback.Progress(11, 10, 2, 1, false);
double fasterAnchor = AnimPlayback.ReanchoredStart(11, 10, 2, 1, 2);
Check(Math.Abs(halfAtOne - 0.5) < 1e-9 &&
      Math.Abs(AnimPlayback.Progress(11, fasterAnchor, 2, 2, false) - 0.5) < 1e-9 &&
      Math.Abs(AnimPlayback.Progress(11.5, fasterAnchor, 2, 2, false) - 1) < 1e-9,
    "doubling the speed mid-clip continues the percent instead of jumping to the end");
double slowerAnchor = AnimPlayback.ReanchoredStart(11, 10, 2, 1, 0.5);
Check(Math.Abs(AnimPlayback.Progress(11, slowerAnchor, 2, 0.5, false) - 0.5) < 1e-9 &&
      Math.Abs(AnimPlayback.Progress(13, slowerAnchor, 2, 0.5, false) - 1) < 1e-9 &&
      Math.Abs(AnimPlayback.ReanchoredStart(11, 10, 2, 1, 1) - 10) < 1e-9,
    "halving the speed keeps the played half, walks the rest at the new pace, and an unchanged speed is a no-op");

// ---- Task 33 Part C: the upper-body slot words ----

var upperPlay = parser.Parse("when me appears\n  play anim \"Shoot\" upper body\n");
var upperPlaySpec = ActionWords.Parse(((RawActionNode)upperPlay.Events[0].Body[0].Statement!).Words, _ => { });
Check(upperPlaySpec.Verb == ActionVerb.PlayAnim && upperPlaySpec.Thing == "Shoot" && upperPlaySpec.UpperBody,
    "`play anim \"Shoot\" upper body` parses to PlayAnim with the layer flag set");

var upperLoop = parser.Parse("when me appears\n  loop anim \"Aim\" upper body\n");
var upperLoopSpec = ActionWords.Parse(((RawActionNode)upperLoop.Events[0].Body[0].Statement!).Words, _ => { });
Check(upperLoopSpec.Verb == ActionVerb.LoopAnim && upperLoopSpec.Thing == "Aim" && upperLoopSpec.UpperBody,
    "`loop anim \"Aim\" upper body` parses to LoopAnim with the layer flag set");

var upperStop = parser.Parse("when me appears\n  stop anim upper body\n");
var upperStopSpec = ActionWords.Parse(((RawActionNode)upperStop.Events[0].Body[0].Statement!).Words, _ => { });
Check(upperStopSpec.Verb == ActionVerb.StopAnim && upperStopSpec.UpperBody,
    "`stop anim upper body` parses to StopAnim with the layer flag set");

var fullBodyPlay = parser.Parse("when me appears\n  play anim \"Walk\"\n");
var fullBodyPlaySpec = ActionWords.Parse(((RawActionNode)fullBodyPlay.Events[0].Body[0].Statement!).Words, _ => { });
var fullBodyStop = parser.Parse("when me appears\n  stop anim\n");
var fullBodyStopSpec = ActionWords.Parse(((RawActionNode)fullBodyStop.Events[0].Body[0].Statement!).Words, _ => { });
Check(fullBodyPlaySpec.Verb == ActionVerb.PlayAnim && !fullBodyPlaySpec.UpperBody &&
      fullBodyStopSpec.Verb == ActionVerb.StopAnim && !fullBodyStopSpec.UpperBody,
    "the plain `play anim` / `stop anim` forms stay whole-body");

// `when anim "<name>" reaches <n>%` has to read whichever play is running the clip: the whole-body
// state when it matches, otherwise the upper-body layer, which has no whole-body state at all.
Check(AnimPlayback.PickForPercent("walk", "walk", 2, "swing", 2, out bool bodyWins) && !bodyWins,
    "the whole-body play answers the percent poll when it is the named clip, even with a layer running");
Check(AnimPlayback.PickForPercent("swing", null, 0, "swing", 2, out bool layerWins) && layerWins,
    "a layered attack with no whole-body state falls back to the upper-body play");
Check(!AnimPlayback.PickForPercent("swing", "walk", 2, "aim", 2, out _) &&
      !AnimPlayback.PickForPercent("swing", null, 0, null, 0, out _),
    "a different clip on either layer, or no play at all, stays unreachable");
Check(Math.Abs(AnimPlayback.Progress(11, 10, 2, 1, false) - 0.5) < 1e-9,
    "the layered clip's progress uses the same speed-scaled clock as the whole-body one");

// ---- Task 33 Part D: the root-motion toggle ----

var rootOn = parser.Parse("when me appears\n  set root motion on\n");
var rootOnSpec = ActionWords.Parse(((RawActionNode)rootOn.Events[0].Body[0].Statement!).Words, _ => { });
Check(rootOnSpec.Verb == ActionVerb.SetRootMotion && rootOnSpec.RootMotionOn,
    "`set root motion on` parses to SetRootMotion with the switch on");

var rootOff = parser.Parse("when me appears\n  set root motion off\n");
var rootOffSpec = ActionWords.Parse(((RawActionNode)rootOff.Events[0].Body[0].Statement!).Words, _ => { });
Check(rootOffSpec.Verb == ActionVerb.SetRootMotion && !rootOffSpec.RootMotionOn,
    "`set root motion off` parses to SetRootMotion with the switch off");

var rootBare = parser.Parse("when me appears\n  set root motion\n");
var rootBareSpec = ActionWords.Parse(((RawActionNode)rootBare.Events[0].Body[0].Statement!).Words, _ => { });
Check(rootBareSpec.Verb == ActionVerb.Unknown,
    "`set root motion` without on/off is a friendly unknown, not a variable write");

Check(RootMotion.OutcomeFor(true, false) == RootMotion.Outcome.AuthoredGraph &&
      RootMotion.OutcomeFor(true, true) == RootMotion.Outcome.FallbackIgnores &&
      RootMotion.OutcomeFor(false, false) == RootMotion.Outcome.NoGraph,
    "root motion is only reachable on an authored base graph — never on a bridge-built single-clip graph");

// ---- Task 33 Part E: start edges, the remaining edges, and the example sheet ----

var animStart = parser.Parse("when anim \"Attack\" starts\n  set Started to 1\n");
var animStartDesc = TriggerClassifier.Classify(animStart.Events[0]);
Check(animStartDesc.Kind == TriggerKind.AnimStart && animStartDesc.RequireName == "Attack",
    "`when anim \"Attack\" starts` classifies to AnimStart with the clip name");

var startEngine = FreshEngine(new FakeWorld());
startEngine.AddSheet(new FakeActor("Swordsman"),
    parser.Parse("when anim \"attack\" starts\n  add 1 to Starts\n"));
startEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.AnimStart, Name = "Attack" });
startEngine.Tick(0);
startEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.AnimStart, Name = "Walk" });
startEngine.Tick(0.1);
Check(startEngine.Variables.GetGlobal("Starts").AsNumber() == 1,
    "an anim start push answers its own clip and only its clip, matched loosely");

var markerOnceEngine = FreshEngine(new FakeWorld());
markerOnceEngine.AddSheet(new FakeActor("Swordsman"),
    parser.Parse("when anim \"attack\" hits \"impact\"\n  add 1 to Hits\n"));
markerOnceEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.AnimMarker, Name = "Attack", Marker = "impact" });
markerOnceEngine.Tick(0);
markerOnceEngine.Tick(0.1);
markerOnceEngine.Tick(0.2);
Check(markerOnceEngine.Variables.GetGlobal("Hits").AsNumber() == 1,
    "one marker crossing fires once — the push is an edge, not a per-tick poll");

var zeroWorld = new FakeWorld();
var zeroEngine = FreshEngine(zeroWorld);
var zeroHero = new FakeActor("Hero");
zeroEngine.AddSheet(zeroHero, parser.Parse("when anim \"Attack\" reaches 0%\n  add 1 to Zero\n"));
zeroWorld.SetAnimProgress(zeroHero, "Attack", 0, 1);
zeroEngine.Tick(0);
zeroWorld.SetAnimProgress(zeroHero, "Attack", 0.4, 1);
zeroEngine.Tick(0.1);
Check(zeroEngine.Variables.GetGlobal("Zero").AsNumber() == 1,
    "`reaches 0%` fires on the first tick and not again as the clip runs on");

var hundredWorld = new FakeWorld();
var hundredEngine = FreshEngine(hundredWorld);
var hundredHero = new FakeActor("Hero");
hundredEngine.AddSheet(hundredHero, parser.Parse("when anim \"Attack\" reaches 100%\n  add 1 to Done\n"));
hundredWorld.SetAnimProgress(hundredHero, "Attack", 0.99, 1);
hundredEngine.Tick(0);
hundredWorld.SetAnimProgress(hundredHero, "Attack", 1, 1);
hundredEngine.Tick(0.1);
Check(hundredEngine.Variables.GetGlobal("Done").AsNumber() == 1,
    "`reaches 100%` waits for the last frame, not the tick before it");

Check(Math.Abs(AnimPlayback.EndTime(10, 2, 2) - 11) < 1e-9 &&
      AnimPlayback.ClampSpeed(0) == AnimPlayback.MinSpeed &&
      AnimPlayback.ClampSpeed(99) == AnimPlayback.MaxSpeed &&
      Math.Abs(AnimPlayback.RetimedEnd(11, 10, 2, 1, 2) - 11.5) < 1e-9,
    "speed arithmetic: the end scales with speed, out-of-range speeds clamp, and a mid-clip change keeps what was played");

// The example sheet is the acceptance sheet for the editor play-checks, so the suite loads it and
// proves every action line in it is a shipped word — a sheet that drifted would otherwise only
// surface in the editor.
string animationPath = "Source/Game/GameFiles/Animation.events";
var animationProgram = parser.Parse(File.ReadAllText(animationPath));
var animationUnknown = new List<string>();
var animationTriggers = new List<TriggerKind>();
int animationActions = 0;
foreach (var animationEvent in animationProgram.Events)
{
    animationTriggers.Add(TriggerClassifier.Classify(animationEvent).Kind);
    foreach (var animationLine in animationEvent.Body)
    {
        if (animationLine.IsCondition)
            continue;
        RawActionNode animationRaw = animationLine.Statement as RawActionNode;
        if (animationRaw == null)
            continue;
        animationActions++;
        ActionSpec animationSpec = ActionWords.Parse(animationRaw.Words, null);
        if (animationSpec.Verb == ActionVerb.Unknown)
            animationUnknown.Add(string.Join(" ", animationRaw.Words.ConvertAll(word => word.Text)));
    }
}
if (animationUnknown.Count > 0)
    Console.WriteLine("  first animation line that is not a shipped word: " + animationUnknown[0]);
Check(animationProgram.Events.Count >= 8 && animationActions >= 8 && animationUnknown.Count == 0,
    $"every action line in the animation example is a shipped word ({animationActions} lines)");
Check(animationTriggers.Contains(TriggerKind.AnimStart) && animationTriggers.Contains(TriggerKind.AnimReaches) &&
      animationTriggers.Contains(TriggerKind.AnimEnd) && animationTriggers.Contains(TriggerKind.AnimMarker),
    "the animation example exercises the start, end, percent and marker triggers");
    }
}
