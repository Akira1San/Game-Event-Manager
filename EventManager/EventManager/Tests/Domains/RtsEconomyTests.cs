using Game;
using System.Text;
using System.Text.Json;

// RTS resource economy.
partial class Program
{
    static void RunRtsEconomyTests()
    {
// ------------------------------------------------------------------
// Task 18 Part B: RTS resource economy
// ------------------------------------------------------------------

Check(ResourceManager.TryCanonical("supply", out var supplyCanonical) && supplyCanonical == "SupplyUsed",
      "resource alias `supply` canonicalises to SupplyUsed");
Check(ResourceManager.TryCanonical("Supply Used", out var supplyUsedCanonical) && supplyUsedCanonical == "SupplyUsed",
      "resource alias `Supply Used` canonicalises to SupplyUsed");
Check(ResourceManager.TryCanonical("supply max", out var supplyMaxCanonical) && supplyMaxCanonical == "SupplyMax",
      "resource alias `supply max` canonicalises to SupplyMax");
Check(ResourceManager.TryCanonical("Food Cap", out var foodCanonical) && foodCanonical == "FoodCap",
      "resource alias `Food Cap` canonicalises to FoodCap");
Check(ResourceManager.TryCanonical("rus", out var rusCanonical) && rusCanonical == "RUs",
      "resource alias `rus` canonicalises to RUs");
Check(!ResourceManager.IsResource("Score"), "a normal variable is not mistaken for a resource");

var resourceWarnings = 0;
var resourceVars = new EventVariables();
resourceVars.OnWarning = _ => resourceWarnings++;
Check(ResourceManager.ReadNumber(resourceVars, "Minerals") == 0 && resourceWarnings == 0,
      "an unset resource reads as 0 without a read-before-set warning");

// Trigger parsing + canonicalisation.
var resourceTriggers = parser.Parse(@"when Minerals becomes 500
  set Hit to 1
when Supply becomes 10
  set Hit to 1
when Supply Used becomes 10
  set Hit to 1
when resources change
  set Hit to 1");
var mineralsBecomes = TriggerClassifier.Classify(resourceTriggers.Events[0]);
Check(mineralsBecomes.Kind == TriggerKind.WatchBecomes && mineralsBecomes.WatchName == "Minerals",
      "`when Minerals becomes 500` watches Minerals");
var supplyBecomes = TriggerClassifier.Classify(resourceTriggers.Events[1]);
Check(supplyBecomes.Kind == TriggerKind.WatchBecomes && supplyBecomes.WatchName == "SupplyUsed",
      "`when Supply becomes 10` watches the canonical SupplyUsed");
var supplyUsedBecomes = TriggerClassifier.Classify(resourceTriggers.Events[2]);
Check(supplyUsedBecomes.Kind == TriggerKind.WatchBecomes && supplyUsedBecomes.WatchName == "SupplyUsed",
      "`when Supply Used becomes 10` watches the canonical SupplyUsed");
var resourcesChange = TriggerClassifier.Classify(resourceTriggers.Events[3]);
Check(resourcesChange.Kind == TriggerKind.ResourceChanges,
      "`when resources change` classifies to ResourceChanges");

// Condition parsing.
var mineralCondition = Conditions.Parse(parser.Parse(@"when every 1 seconds
  Minerals is higher than 50").Events[0].Body[0].Words);
Check(mineralCondition.Kind == ConditionKind.Higher && mineralCondition.Name == "Minerals" &&
      mineralCondition.Right is NumberValue mineralValue && mineralValue.Value == 50,
      "`Minerals is higher than 50` parses to Higher with value 50");
var supplyCondition = Conditions.Parse(parser.Parse(@"when every 1 seconds
  Supply Used is lower than Supply Max").Events[0].Body[0].Words);
Check(supplyCondition.Kind == ConditionKind.Lower && supplyCondition.Name == "SupplyUsed" &&
      supplyCondition.Right is VariableValue supplyRight && supplyRight.Name == "SupplyMax",
      "`Supply Used is lower than Supply Max` compares the two canonical resources");
var affordCondition = Conditions.Parse(parser.Parse(@"when every 1 seconds
  can afford Barracks").Events[0].Body[0].Words);
Check(affordCondition.Kind == ConditionKind.CanAfford && affordCondition.Thing == "Barracks",
      "`can afford Barracks` parses to CanAfford");

// Action parsing.
var resourceActions = parser.Parse(@"when game starts
  set Minerals to 500
  add 50 to Minerals
  deduct 100 from Minerals
  increase Supply Max by 8
  set Supply Used to 0");
Check(resourceActions.Events[0].Body[0].Statement is SetNode setMinerals &&
      setMinerals.Target.Name == "Minerals",
      "`set Minerals to 500` targets Minerals");
Check(resourceActions.Events[0].Body[1].Statement is AddNode addMinerals &&
      addMinerals.Target.Name == "Minerals",
      "`add 50 to Minerals` targets Minerals");
Check(resourceActions.Events[0].Body[2].Statement is DeductNode deductMinerals &&
      deductMinerals.Target.Name == "Minerals",
      "`deduct 100 from Minerals` builds a DeductNode");
Check(resourceActions.Events[0].Body[3].Statement is AddNode increaseSupply &&
      increaseSupply.Target.Name == "SupplyMax" &&
      increaseSupply.Amount is NumberValue increaseValue && increaseValue.Value == 8,
      "`increase Supply Max by 8` reuses AddNode on the canonical SupplyMax");
Check(resourceActions.Events[0].Body[4].Statement is SetNode setSupply &&
      setSupply.Target.Name == "SupplyUsed",
      "`set Supply Used to 0` targets the canonical SupplyUsed");

// Runtime set/add/deduct/increase and clamping.
var resourceEngine = FreshEngine(new FakeWorld());
resourceEngine.AddSheet(new GlobalHost(), parser.Parse(@"when game starts
  set Minerals to 500
  add 50 to Minerals
  deduct 100 from Minerals
  increase Supply Max by 8
  set Supply Used to 3"));
resourceEngine.SessionStarted();
resourceEngine.Tick(0);
Check(resourceEngine.Variables.GetGlobal("Minerals").AsNumber() == 450,
      "set/add/deduct run in order (500 + 50 - 100 = 450)");
Check(resourceEngine.Variables.GetGlobal("SupplyMax").AsNumber() == 8,
      "`increase Supply Max by 8` raises SupplyMax");
Check(resourceEngine.Variables.GetGlobal("SupplyUsed").AsNumber() == 3,
      "`set Supply Used to 3` writes canonical SupplyUsed");

var clampEngine = FreshEngine(new FakeWorld());
clampEngine.AddSheet(new GlobalHost(), parser.Parse(@"when game starts
  set Minerals to 10
  deduct 999 from Minerals"));
clampEngine.SessionStarted();
clampEngine.Tick(0);
Check(clampEngine.Variables.GetGlobal("Minerals").AsNumber() == 0,
      "`deduct` clamps resources at 0");

// Aliases share one slot.
var aliasEngine = FreshEngine(new FakeWorld());
aliasEngine.AddSheet(new GlobalHost(), parser.Parse(@"when game starts
  set Supply to 5
  add 2 to Supply Used"));
aliasEngine.SessionStarted();
aliasEngine.Tick(0);
Check(aliasEngine.Variables.HasGlobal("SupplyUsed") &&
      aliasEngine.Variables.GetGlobal("SupplyUsed").AsNumber() == 7 &&
      !aliasEngine.Variables.HasGlobal("Supply"),
      "`Supply` and `Supply Used` write the same canonical global");

// `when Minerals becomes` fires on the change edge, not on the baseline tick.
var becomesWorld = new FakeWorld();
var becomesEngine = FreshEngine(becomesWorld);
becomesEngine.AddSheet(new FakeActor("Economy"), parser.Parse(@"when Minerals becomes 500
  set Hit to Hit + 1
when Supply becomes 10
  set SupplyHit to SupplyHit + 1"));
becomesEngine.Tick(0);
Check(becomesEngine.Variables.GetGlobal("Hit").IsNone(),
      "the first tick only establishes the resource baseline");
becomesEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(500));
becomesEngine.Tick(1);
Check(becomesEngine.Variables.GetGlobal("Hit").AsNumber() == 1,
      "`when Minerals becomes 500` fires when the resource reaches 500");
becomesEngine.Variables.SetGlobal("SupplyUsed", ValueBox.OfNumber(10));
becomesEngine.Tick(2);
Check(becomesEngine.Variables.GetGlobal("SupplyHit").AsNumber() == 1,
      "`when Supply becomes 10` reads the canonical SupplyUsed slot");
becomesEngine.Tick(3);
Check(becomesEngine.Variables.GetGlobal("Hit").AsNumber() == 1,
      "staying at 500 does not refire `when Minerals becomes 500`");

// `when resources change` fires for any resource, once per change.
var resourcesWorld = new FakeWorld();
var resourcesEngine = FreshEngine(resourcesWorld);
resourcesEngine.AddSheet(new GlobalHost(), parser.Parse(@"when resources change
  set ResourceChanges to ResourceChanges + 1"));
resourcesEngine.Tick(0);
Check(resourcesEngine.Variables.GetGlobal("ResourceChanges").IsNone(),
      "`when resources change` does not fire on its baseline tick");
resourcesEngine.Variables.SetGlobal("Gas", ValueBox.OfNumber(25));
resourcesEngine.Tick(1);
Check(resourcesEngine.Variables.GetGlobal("ResourceChanges").AsNumber() == 1,
      "`when resources change` fires when Gas changes");
resourcesEngine.Tick(2);
Check(resourcesEngine.Variables.GetGlobal("ResourceChanges").AsNumber() == 1,
      "unchanged resources do not refire `when resources change`");
resourcesEngine.Variables.SetGlobal("Ore", ValueBox.OfNumber(4));
resourcesEngine.Tick(3);
Check(resourcesEngine.Variables.GetGlobal("ResourceChanges").AsNumber() == 2,
      "a second resource change fires again");

// `can afford` uses data-driven cost variables.
var affordVars = new EventVariables();
Check(ResourceManager.CanAfford(affordVars, "Barracks"),
      "a building with no cost variables is affordable");
affordVars.SetGlobal("BarracksCost", ValueBox.OfNumber(150));
Check(!ResourceManager.CanAfford(affordVars, "Barracks"),
      "`BarracksCost` blocks when Minerals are short");
affordVars.SetGlobal("Minerals", ValueBox.OfNumber(200));
Check(ResourceManager.CanAfford(affordVars, "Barracks"),
      "`BarracksCost` passes when Minerals are enough");
affordVars.SetGlobal("BarracksGasCost", ValueBox.OfNumber(100));
Check(!ResourceManager.CanAfford(affordVars, "Barracks"),
      "a gas cost also blocks when Gas is short");
affordVars.SetGlobal("Gas", ValueBox.OfNumber(100));
Check(ResourceManager.CanAfford(affordVars, "Barracks"),
      "the building is affordable once Minerals and Gas are covered");
affordVars.SetGlobal("BarracksSupplyCost", ValueBox.OfNumber(2));
affordVars.SetGlobal("SupplyMax", ValueBox.OfNumber(10));
affordVars.SetGlobal("SupplyUsed", ValueBox.OfNumber(9));
Check(!ResourceManager.CanAfford(affordVars, "Barracks"),
      "a supply cost blocks when the supply cap would be exceeded");
affordVars.SetGlobal("SupplyUsed", ValueBox.OfNumber(8));
Check(ResourceManager.CanAfford(affordVars, "Barracks"),
      "a supply cost passes exactly at the cap");

var foodVars = new EventVariables();
foodVars.SetGlobal("FactorySupplyCost", ValueBox.OfNumber(1));
foodVars.SetGlobal("FoodCap", ValueBox.OfNumber(5));
foodVars.SetGlobal("SupplyUsed", ValueBox.OfNumber(4));
Check(ResourceManager.CanAfford(foodVars, "Factory"),
      "FoodCap is the supply ceiling when SupplyMax is unset");
foodVars.SetGlobal("SupplyUsed", ValueBox.OfNumber(5));
Check(!ResourceManager.CanAfford(foodVars, "Factory"),
      "FoodCap blocks a building that would exceed it");

// `can afford` gates actions at runtime, and the supply condition compares resources.
var resourceGateWorld = new FakeWorld();
var resourceGateEngine = FreshEngine(resourceGateWorld);
resourceGateEngine.AddSheet(new GlobalHost(), parser.Parse(@"when every 1 seconds
  can afford Barracks
  set CanBuild to CanBuild + 1
  Supply Used is lower than Supply Max
  set SupplyRoom to SupplyRoom + 1"));
resourceGateEngine.Variables.SetGlobal("BarracksCost", ValueBox.OfNumber(100));
resourceGateEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(50));
resourceGateEngine.Variables.SetGlobal("SupplyUsed", ValueBox.OfNumber(3));
resourceGateEngine.Variables.SetGlobal("SupplyMax", ValueBox.OfNumber(10));
resourceGateEngine.Tick(1);
Check(resourceGateEngine.Variables.GetGlobal("CanBuild").IsNone(),
      "`can afford Barracks` blocks while Minerals are short");
Check(resourceGateEngine.Variables.GetGlobal("SupplyRoom").AsNumber() == 1,
      "`Supply Used is lower than Supply Max` passes with spare supply");
resourceGateEngine.Variables.SetGlobal("Minerals", ValueBox.OfNumber(150));
resourceGateEngine.Tick(2);
Check(resourceGateEngine.Variables.GetGlobal("CanBuild").AsNumber() == 1,
      "`can afford Barracks` lets the event run once the cost is covered");
resourceGateEngine.Variables.SetGlobal("SupplyUsed", ValueBox.OfNumber(10));
resourceGateEngine.Tick(3);
Check(resourceGateEngine.Variables.GetGlobal("SupplyRoom").AsNumber() == 2,
      "`Supply Used is lower than Supply Max` blocks at the cap");

// Reading a resource through an event does not warn.
var quietWorld = new FakeWorld();
var quietEngine = FreshEngine(quietWorld);
int quietWarnings = 0;
quietEngine.Variables.OnWarning = _ => quietWarnings++;
quietEngine.AddSheet(new GlobalHost(), parser.Parse(@"when every 1 seconds
  set Seen to Minerals"));
quietEngine.Tick(1);
Check(quietEngine.Variables.GetGlobal("Seen").AsNumber() == 0 && quietWarnings == 0,
      "reading an unset resource from an event is quiet and reads 0");

    // ------------------------------------------------------------------
    // Task 15 Part C: TextBox / InputField
    // ------------------------------------------------------------------

    var textUiProg = parser.Parse(@"when NameBox text changes
  set TextChangedCount to TextChangedCount + 1

when NameBox is focused
  set FocusCount to FocusCount + 1

when NameBox loses focus
  set BlurCount to BlurCount + 1

when NameBox submits
  set SubmitCount to SubmitCount + 1");
    Check(textUiProg.Events.Count == 4, "the four TextBox triggers parse as four events");
    Check(TriggerClassifier.Classify(textUiProg.Events[0]).Kind == TriggerKind.TextChanged &&
          TriggerClassifier.Classify(textUiProg.Events[0]).RequireName == "NameBox",
        "`when NameBox text changes` classifies to TextChanged");
    Check(TriggerClassifier.Classify(textUiProg.Events[1]).Kind == TriggerKind.Focused &&
          TriggerClassifier.Classify(textUiProg.Events[1]).RequireName == "NameBox",
        "`when NameBox is focused` classifies to Focused");
    Check(TriggerClassifier.Classify(textUiProg.Events[2]).Kind == TriggerKind.LostFocus &&
          TriggerClassifier.Classify(textUiProg.Events[2]).RequireName == "NameBox",
        "`when NameBox loses focus` classifies to LostFocus");
    Check(TriggerClassifier.Classify(textUiProg.Events[3]).Kind == TriggerKind.Submitted &&
          TriggerClassifier.Classify(textUiProg.Events[3]).RequireName == "NameBox",
        "`when NameBox submits` classifies to Submitted");

    // `when me ...` forms use the sheet's own actor.
    var meTextProg = parser.Parse("when me text changes\n  set MeChanged to MeChanged + 1\n");
    Check(TriggerClassifier.Classify(meTextProg.Events[0]).Kind == TriggerKind.TextChanged &&
          TriggerClassifier.Classify(meTextProg.Events[0]).RequireName == "me",
        "`when me text changes` classifies to TextChanged with `me`");

    // Actions: focus / unfocus / select all.
    var focusProg = parser.Parse("when W is pressed\n  focus NameBox\n  unfocus NameBox\n  select all NameBox\n");
    Check(focusProg.Events[0].Body.Count == 3, "`focus`, `unfocus` and `select all` parse as body lines");
    var focusAction = ActionWords.Parse(focusProg.Events[0].Body[0].Words, null);
    Check(focusAction.Verb == ActionVerb.Focus && focusAction.Thing == "NameBox",
        "`focus NameBox` parses to ActionVerb.Focus");
    var unfocusAction = ActionWords.Parse(focusProg.Events[0].Body[1].Words, null);
    Check(unfocusAction.Verb == ActionVerb.Unfocus && unfocusAction.Thing == "NameBox",
        "`unfocus NameBox` parses to ActionVerb.Unfocus");
    var selectAllAction = ActionWords.Parse(focusProg.Events[0].Body[2].Words, null);
    Check(selectAllAction.Verb == ActionVerb.Select && selectAllAction.All && selectAllAction.Thing == "NameBox",
        "`select all NameBox` keeps the select-all spec (the bridge picks text over units)");

    // Conditions: `<thing> is focused` and `text of <thing> is <value>`.
    var focusedCond = Conditions.Parse(new List<Token>
    {
        new Token { Type = TokenType.Word, Text = "NameBox" },
        new Token { Type = TokenType.Word, Text = "is" },
        new Token { Type = TokenType.Word, Text = "focused" },
    });
    Check(focusedCond.Kind == ConditionKind.Focused && focusedCond.Thing == "NameBox",
        "`NameBox is focused` parses to ConditionKind.Focused");
    var textCond = Conditions.Parse(new List<Token>
    {
        new Token { Type = TokenType.Word, Text = "text" },
        new Token { Type = TokenType.Word, Text = "of" },
        new Token { Type = TokenType.Word, Text = "NameBox" },
        new Token { Type = TokenType.Word, Text = "is" },
        new Token { Type = TokenType.Str, Text = "Player" },
    });
    Check(textCond.Kind == ConditionKind.TextIs && textCond.Thing == "NameBox" &&
          textCond.Right is TextValue tcv && tcv.Text == "Player",
        "`text of NameBox is \"Player\"` parses to ConditionKind.TextIs");
    var textNotCond = Conditions.Parse(new List<Token>
    {
        new Token { Type = TokenType.Word, Text = "text" },
        new Token { Type = TokenType.Word, Text = "of" },
        new Token { Type = TokenType.Word, Text = "NameBox" },
        new Token { Type = TokenType.Word, Text = "is" },
        new Token { Type = TokenType.Word, Text = "not" },
        new Token { Type = TokenType.Str, Text = "Player" },
    });
    Check(textNotCond.Kind == ConditionKind.TextIs && textNotCond.Thing == "NameBox" &&
          textNotCond.Negated && textNotCond.Right is TextValue tnv && tnv.Text == "Player",
        "`text of NameBox is not \"Player\"` parses to a negated ConditionKind.TextIs, the value taken from after `not`");

    // Runtime: text-change / focus / blur / submit pushes reach the matching sheet.
    var nameBox = new FakeActor("NameBox");
    var textWorld = new FakeWorld();
    textWorld.AddActor(nameBox);
    var textEngine = FreshEngine(textWorld);
    textEngine.AddSheet(nameBox, textUiProg);
    textEngine.Tick(0);
    textEngine.RaisePush(nameBox, new PushSignal { Kind = TriggerKind.TextChanged, Name = "NameBox", Other = nameBox });
    textEngine.Tick(1);
    Check(textEngine.Variables.GetGlobal("TextChangedCount").AsNumber() == 1,
        "a TextChanged push fires `when NameBox text changes`");
    textEngine.RaisePush(nameBox, new PushSignal { Kind = TriggerKind.Focused, Name = "NameBox", Other = nameBox });
    textEngine.Tick(2);
    Check(textEngine.Variables.GetGlobal("FocusCount").AsNumber() == 1,
        "a Focused push fires `when NameBox is focused`");
    textEngine.RaisePush(nameBox, new PushSignal { Kind = TriggerKind.LostFocus, Name = "NameBox", Other = nameBox });
    textEngine.Tick(3);
    Check(textEngine.Variables.GetGlobal("BlurCount").AsNumber() == 1,
        "a LostFocus push fires `when NameBox loses focus`");
    textEngine.RaisePush(nameBox, new PushSignal { Kind = TriggerKind.Submitted, Name = "NameBox", Other = nameBox });
    textEngine.Tick(4);
    Check(textEngine.Variables.GetGlobal("SubmitCount").AsNumber() == 1,
        "a Submitted push fires `when NameBox submits`");

    // `when me text changes` ignores another text box's broadcast.
    var otherBox = new FakeActor("OtherBox");
    textWorld.AddActor(otherBox);
    var meBoxEngine = FreshEngine(textWorld);
    meBoxEngine.AddSheet(nameBox, meTextProg);
    meBoxEngine.Tick(0);
    meBoxEngine.RaisePush(otherBox, new PushSignal { Kind = TriggerKind.TextChanged, Name = "OtherBox", Other = otherBox });
    meBoxEngine.Tick(1);
    Check(meBoxEngine.Variables.GetGlobal("MeChanged").Kind == ValueKind.None,
        "`when me text changes` ignores another text box");
    meBoxEngine.RaisePush(nameBox, new PushSignal { Kind = TriggerKind.TextChanged, Name = "NameBox", Other = nameBox });
    meBoxEngine.Tick(2);
    Check(meBoxEngine.Variables.GetGlobal("MeChanged").AsNumber() == 1,
        "`when me text changes` fires for the sheet's own text box");

    // Condition evaluation against the world's focus/text state.
    var condBox = new FakeActor("NameBox");
    var condWorld = new FakeWorld();
    condWorld.AddActor(condBox);
    condWorld.SetFocused(condBox, true);
    condWorld.SetText(condBox, "Player");
    var condEngine = FreshEngine(condWorld);
    condEngine.AddSheet(condBox, parser.Parse(@"when me appears
  NameBox is focused
  text of NameBox is ""Player""
  set UiMatch to 1"));
    condEngine.Tick(0);
    Check(condEngine.Variables.GetGlobal("UiMatch").AsNumber() == 1,
        "`<thing> is focused` and `text of <thing> is <value>` read the UI state");

    var condWorldB = new FakeWorld();
    condWorldB.AddActor(condBox);
    condWorldB.SetText(condBox, "Enemy");
    var condEngineB = FreshEngine(condWorldB);
    condEngineB.AddSheet(condBox, parser.Parse(@"when me appears
  NameBox is focused
  text of NameBox is ""Player""
  set UiMatch to 1"));
    condEngineB.Tick(0);
    Check(condEngineB.Variables.GetGlobal("UiMatch").Kind == ValueKind.None,
        "an unfocused text box with different text fails both conditions");

    // `is not` inverts the same read: it passes on a different value and fails on the value itself.
    var notWorld = new FakeWorld();
    notWorld.AddActor(condBox);
    notWorld.SetText(condBox, "Enemy");
    var notEngine = FreshEngine(notWorld);
    notEngine.AddSheet(condBox, parser.Parse(@"when me appears
  text of NameBox is not ""Player""
  set UiNotMatch to 1"));
    notEngine.Tick(0);
    Check(notEngine.Variables.GetGlobal("UiNotMatch").AsNumber() == 1,
        "`text of <thing> is not <value>` passes when the box holds another value");

    var notWorldB = new FakeWorld();
    notWorldB.AddActor(condBox);
    notWorldB.SetText(condBox, "Player");
    var notEngineB = FreshEngine(notWorldB);
    notEngineB.AddSheet(condBox, parser.Parse(@"when me appears
  text of NameBox is not ""Player""
  set UiNotMatch to 1"));
    notEngineB.Tick(0);
    Check(notEngineB.Variables.GetGlobal("UiNotMatch").Kind == ValueKind.None,
        "`text of <thing> is not <value>` fails when the box holds exactly that value");

    // ------------------------------------------------------------------
    // Task 15 Part D: Tween / Animation helpers
    // ------------------------------------------------------------------

    // Trigger: `when tween <thing> ends`.
    var tweenEndProg = parser.Parse("when tween PausePanel ends\n  set PanelDone to 1\n");
    var tweenEndDesc = TriggerClassifier.Classify(tweenEndProg.Events[0]);
    Check(tweenEndDesc.Kind == TriggerKind.TweenEnd && tweenEndDesc.RequireName == "PausePanel",
        "`when tween PausePanel ends` classifies to TweenEnd");
    var tweenMeDesc = TriggerClassifier.Classify(parser.Parse("when tween me ends\n  set Mine to 1\n").Events[0]);
    Check(tweenMeDesc.Kind == TriggerKind.TweenEnd && tweenMeDesc.RequireName == "me",
        "`when tween me ends` classifies to TweenEnd with `me`");

    // Actions: position / alpha / scale / color and the easing qualifier.
    var tweenPositionProg = parser.Parse("when W is pressed\n  tween PausePanel position to CenterPoint in 0.5\n");
    var tweenPosition = ActionWords.Parse(tweenPositionProg.Events[0].Body[0].Words, null);
    Check(tweenPosition.Verb == ActionVerb.Tween && tweenPosition.HasTween &&
          tweenPosition.Thing == "PausePanel" && tweenPosition.TweenProperty == TweenKind.Position &&
          tweenPosition.TweenTarget == "CenterPoint" && tweenPosition.Duration == 0.5 &&
          tweenPosition.Easing == TweenEasing.Linear,
        "`tween ... position to ... in 0.5` parses to Tween/Position");

    var tweenAlpha = ActionWords.Parse(parser.Parse("when W is pressed\n  tween PausePanel alpha to 0 in 0.3\n").Events[0].Body[0].Words, null);
    Check(tweenAlpha.Verb == ActionVerb.Tween && tweenAlpha.TweenProperty == TweenKind.Alpha &&
          tweenAlpha.TweenValue is NumberValue alphaNum && alphaNum.Value == 0 &&
          tweenAlpha.Duration == 0.3,
        "`tween ... alpha to 0 in 0.3` parses to Tween/Alpha");

    var tweenScale = ActionWords.Parse(parser.Parse("when W is pressed\n  tween PausePanel scale to 1.2 in 0.25\n").Events[0].Body[0].Words, null);
    Check(tweenScale.Verb == ActionVerb.Tween && tweenScale.TweenProperty == TweenKind.Scale &&
          tweenScale.TweenValue is NumberValue scaleNum && scaleNum.Value == 1.2,
        "`tween ... scale to 1.2 in 0.25` parses to Tween/Scale");

    var tweenColor = ActionWords.Parse(parser.Parse("when W is pressed\n  tween PausePanel color to \"1 0 0\" in 0.5\n").Events[0].Body[0].Words, null);
    Check(tweenColor.Verb == ActionVerb.Tween && tweenColor.TweenProperty == TweenKind.Color &&
          tweenColor.TweenColor == "1 0 0" && tweenColor.Duration == 0.5,
        "`tween ... color to \"1 0 0\" in 0.5` parses to Tween/Color");

    var tweenEase = ActionWords.Parse(parser.Parse("when W is pressed\n  tween PausePanel alpha to 1 in 0.4 easing ease out\n").Events[0].Body[0].Words, null);
    Check(tweenEase.Verb == ActionVerb.Tween && tweenEase.Easing == TweenEasing.EaseOut,
        "`easing ease out` parses to TweenEasing.EaseOut");
    var tweenEaseInOut = ActionWords.Parse(parser.Parse("when W is pressed\n  tween PausePanel alpha to 1 in 0.4 easing ease in out\n").Events[0].Body[0].Words, null);
    Check(tweenEaseInOut.Verb == ActionVerb.Tween && tweenEaseInOut.Easing == TweenEasing.EaseInOut,
        "`easing ease in out` parses to TweenEasing.EaseInOut");

    // Pure tween timing/interpolation.
    var positionTrack = new TweenTrack
    {
        Kind = TweenKind.Position,
        Duration = 2,
        FromX = 0, FromY = 0, FromZ = 0,
        ToX = 10, ToY = 20, ToZ = -10,
    };
    positionTrack.Advance(1);
    Check(Math.Abs(positionTrack.X - 5) < 0.001 && Math.Abs(positionTrack.Y - 10) < 0.001 &&
          Math.Abs(positionTrack.Z + 5) < 0.001 && !positionTrack.Done,
        "a position tween is halfway at half the duration");
    Check(positionTrack.Advance(1) && Math.Abs(positionTrack.X - 10) < 0.001 &&
          Math.Abs(positionTrack.Y - 20) < 0.001 && Math.Abs(positionTrack.Z + 10) < 0.001,
        "a position tween lands exactly on the target and completes");
    Check(Math.Abs(TweenMath.Ease(0.5, TweenEasing.EaseIn) - 0.25) < 0.001 &&
          Math.Abs(TweenMath.Ease(0.5, TweenEasing.EaseOut) - 0.75) < 0.001 &&
          Math.Abs(TweenMath.Ease(0.5, TweenEasing.EaseInOut) - 0.5) < 0.001 &&
          Math.Abs(TweenMath.Ease(0.5, TweenEasing.Linear) - 0.5) < 0.001,
        "the four easing curves map 0.5 correctly");

    var alphaTrack = new TweenTrack { Kind = TweenKind.Alpha, Duration = 1, FromValue = 1, ToValue = 0 };
    alphaTrack.Advance(0.5);
    Check(Math.Abs(alphaTrack.Value - 0.5) < 0.001, "an alpha tween interpolates 1 to 0");
    Check(alphaTrack.Advance(0.5) && Math.Abs(alphaTrack.Value) < 0.001, "an alpha tween reaches 0");

    var colorTrack = new TweenTrack
    {
        Kind = TweenKind.Color,
        Duration = 1,
        FromR = 1, FromG = 1, FromB = 1, FromA = 1,
        ToR = 0, ToG = 0.5, ToB = 0, ToA = 0.5,
    };
    colorTrack.Advance(0.5);
    Check(Math.Abs(colorTrack.R - 0.5) < 0.001 && Math.Abs(colorTrack.G - 0.75) < 0.001 &&
          Math.Abs(colorTrack.B - 0.5) < 0.001 && Math.Abs(colorTrack.A - 0.75) < 0.001,
        "a color tween interpolates all four channels");
    Check(colorTrack.Advance(0.5) && Math.Abs(colorTrack.R) < 0.001 && Math.Abs(colorTrack.G - 0.5) < 0.001,
        "a color tween lands on the target color");

    var instantTrack = new TweenTrack { Kind = TweenKind.Scale, Duration = 0, FromX = 1, FromY = 1, FromZ = 1, ToX = 2, ToY = 2, ToZ = 2 };
    Check(instantTrack.Advance(0) && Math.Abs(instantTrack.X - 2) < 0.001,
        "a zero-duration tween snaps to its target and completes immediately");

    // Runtime: the end signal is broadcast, named listeners work from any sheet, and the
    // `me` form fires only on the tweened actor's own sheet.
    var tweenBox = new FakeActor("Box");
    var tweenBox2 = new FakeActor("Box2");
    var tweenWorld = new FakeWorld();
    tweenWorld.AddActor(tweenBox);
    tweenWorld.AddActor(tweenBox2);
    var tweenEngine = FreshEngine(tweenWorld);
    tweenEngine.AddSheet(tweenBox, parser.Parse("when tween me ends\n  set my Ends to Ends + 1\n"));
    tweenEngine.AddSheet(tweenBox2, parser.Parse("when tween me ends\n  set my Ends to Ends + 1\n"));
    tweenEngine.AddSheet(new GlobalHost(), parser.Parse("when tween Box ends\n  set BoxEnded to 1\n"));
    tweenEngine.Tick(0);
    tweenEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.TweenEnd, Name = "Box", Other = tweenBox });
    tweenEngine.Tick(1);
    Check(tweenEngine.Variables.GetLocal(tweenBox, "Ends").AsNumber() == 1,
        "`when tween me ends` fires on the tweened actor's sheet");
    Check(tweenEngine.Variables.GetLocal(tweenBox2, "Ends").Kind == ValueKind.None,
        "`when tween me ends` ignores another actor's tween");
    Check(tweenEngine.Variables.GetGlobal("BoxEnded").AsNumber() == 1,
        "`when tween Box ends` fires on a named listener (the Game sheet)");

    // ------------------------------------------------------------------
    // Task 15 Part E: Focus & keyboard/gamepad navigation
    // ------------------------------------------------------------------

    // The `navigate` word accepts the four directions and rejects anything else.
    foreach (string directionWord in new[] { "up", "down", "left", "right" })
    {
        var navigateProgram = parser.Parse($"when W is pressed\n  navigate {directionWord}\n");
        var navigateSpec = ActionWords.Parse(navigateProgram.Events[0].Body[0].Words, null);
        Check(navigateSpec.Verb == ActionVerb.Navigate && navigateSpec.Dir == directionWord,
            $"`navigate {directionWord}` parses to ActionVerb.Navigate");
    }
    string navigateHint = null;
    var badNavigate = ActionWords.Parse(
        parser.Parse("when W is pressed\n  navigate sideways\n").Events[0].Body[0].Words,
        message => navigateHint = message);
    Check(badNavigate.Verb == ActionVerb.Unknown &&
          navigateHint != null && navigateHint.Contains("down", StringComparison.OrdinalIgnoreCase),
        "`navigate sideways` is a friendly unknown action that lists the directions");
    Check(FocusNavigation.ParseDirection("Up") == FocusDirection.Up &&
          FocusNavigation.ParseDirection("nowhere") == null,
        "navigate directions parse case-insensitively and reject unknown words");

    // Pure directional navigation over a 2x2 menu (screen coordinates, Y down).
    FocusCandidate MenuButton(string name, double x, double y) => new FocusCandidate
    {
        Subject = name,
        Name = name,
        CenterX = x,
        CenterY = y,
        HalfWidth = 60,
        HalfHeight = 20,
    };
    var buttonA = MenuButton("PlayButton", 100, 100);
    var buttonB = MenuButton("OptionsButton", 300, 100);
    var buttonC = MenuButton("ResumeButton", 100, 200);
    var buttonD = MenuButton("QuitButton", 300, 200);
    var menu = new List<FocusCandidate> { buttonA, buttonB, buttonC, buttonD };
    Check(ReferenceEquals(FocusNavigation.Choose(menu, buttonA, FocusDirection.Right), buttonB),
        "navigate right moves focus to the nearest button on the right");
    Check(ReferenceEquals(FocusNavigation.Choose(menu, buttonB, FocusDirection.Down), buttonD),
        "navigate down follows the button column");
    Check(ReferenceEquals(FocusNavigation.Choose(menu, buttonD, FocusDirection.Left), buttonC),
        "navigate left follows the button row");
    Check(ReferenceEquals(FocusNavigation.Choose(menu, buttonC, FocusDirection.Up), buttonA),
        "navigate up returns to the button above");
    Check(FocusNavigation.Choose(menu, buttonA, FocusDirection.Left) == null &&
          FocusNavigation.Choose(menu, buttonD, FocusDirection.Down) == null,
        "navigation stops at the edge instead of wrapping");
    Check(ReferenceEquals(FocusNavigation.First(menu), buttonA),
        "the first focus picks the topmost-leftmost button");

    // A control further straight below beats a closer one far off to the side.
    var straightDown = MenuButton("StraightDown", 100, 320);
    var offToTheSide = MenuButton("OffToTheSide", 420, 130);
    Check(ReferenceEquals(FocusNavigation.Choose(new List<FocusCandidate> { offToTheSide, straightDown }, buttonA, FocusDirection.Down), straightDown),
        "navigate down prefers the button in the same column over a closer off-axis one");

    // Focus enter/exit is broadcast by name, so both `when me is focused` on the
    // control's own sheet and a named listener on the Game sheet fire.
    var focusPlay = new FakeActor("PlayButton");
    var focusQuit = new FakeActor("QuitButton");
    var focusWorld = new FakeWorld();
    focusWorld.AddActor(focusPlay);
    focusWorld.AddActor(focusQuit);
    var focusEngine = FreshEngine(focusWorld);
    focusEngine.AddSheet(focusPlay, parser.Parse("when me is focused\n  set my Focused to 1\n"));
    focusEngine.AddSheet(focusQuit, parser.Parse("when me is focused\n  set my Focused to 1\n"));
    focusEngine.AddSheet(new GlobalHost(), parser.Parse(
        "when PlayButton is focused\n  set MenuFocus to 1\n" +
        "when PlayButton loses focus\n  set MenuFocus to 0\n"));
    focusEngine.Tick(0);
    focusEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.Focused, Name = "PlayButton", Other = focusPlay });
    focusEngine.Tick(1);
    Check(focusEngine.Variables.GetLocal(focusPlay, "Focused").AsNumber() == 1,
        "`when me is focused` fires on the focused control's own sheet");
    Check(focusEngine.Variables.GetLocal(focusQuit, "Focused").Kind == ValueKind.None,
        "`when me is focused` ignores another control's focus");
    Check(focusEngine.Variables.GetGlobal("MenuFocus").AsNumber() == 1,
        "`when <thing> is focused` fires on a named listener (the Game sheet)");
    focusEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.LostFocus, Name = "PlayButton", Other = focusPlay });
    focusEngine.Tick(2);
    Check(focusEngine.Variables.GetGlobal("MenuFocus").AsNumber() == 0,
        "`when <thing> loses focus` fires when focus leaves the control");
    }
}
