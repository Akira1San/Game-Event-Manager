using Game;
using System.Text;
using System.Text.Json;

// Parser: tokens to event tree, and the word registry.
partial class Program
{
    static void RunParserTests()
    {
// ------------------------------------------------------------------
// Parser (Task 2 Part B): tokens -> event tree
// ------------------------------------------------------------------

parser = new EventParser();

// doc self-test: the Section 7 shooter parses with zero errors and lands in 16 events
string shooterText = "";
{
    var lines3 = File.ReadAllLines(FindUpward2("DESIGN.md"));
    var fence3 = new List<string>();
    var inFence3 = false;
    foreach (var docLine in lines3)
    {
        if (docLine.StartsWith("```", StringComparison.Ordinal))
        {
            if (inFence3 && shooterText.Length == 0 && fence3.Contains("when me overlaps Enemy"))
                shooterText = string.Join("\n", fence3);
            inFence3 = !inFence3;
            fence3.Clear();
        }
        else if (inFence3)
        {
            fence3.Add(docLine);
        }
    }
}
ProgramFile shooter = parser.Parse(shooterText);
Check(shooter.Events.Count == 16, $"section 7 shooter parses into 16 events (got {shooter.Events.Count})");
bool shooterShaped = true;
foreach (var ev in shooter.Events)
    if (ev.Trigger.Count == 0 || ev.Body.Count == 0)
        shooterShaped = false;
Check(shooterShaped, "every shooter event has a trigger and at least one body line");

EventNode healthEvent = null!;
foreach (var ev in shooter.Events)
{
    bool hasHealth = false;
    bool hasBecomes = false;
    foreach (var t in ev.Trigger)
    {
        if (t.Type == TokenType.Word && t.Text == "health") hasHealth = true;
        if (t.Type == TokenType.Word && t.Text == "becomes") hasBecomes = true;
    }
    if (hasHealth && hasBecomes)
        healthEvent = ev;
}
Check(healthEvent != null, "the shooter has a `when my health becomes 0` event");
var scoreAdd = (AddNode)healthEvent!.Body[0].Statement!;
Check(scoreAdd.Amount is NumberValue an && an.Value == 1 && scoreAdd.Target.Owner.Length == 0 &&
      scoreAdd.Target.Name == "Score", "`add 1 to Score` is an AddNode with amount 1 target Score");
Check(healthEvent.Body[2].Statement is RawActionNode, "`destroy me` is a raw action line");

var dice = parser.Parse("when game starts\n  set Dice to random 1 to 4\n");
var diceSet = (SetNode)dice.Events[0].Body[0].Statement!;
var diceRange = (RandomRangeValue)diceSet.Value;
Check(diceRange.Min is NumberValue mn && mn.Value == 1 && diceRange.Max is NumberValue mx && mx.Value == 4,
      "`set Dice to random 1 to 4` becomes a RandomRangeValue(1, 4)");

var scoring = parser.Parse("when game starts\n  set Score to Score + 1\n");
var mathSet = (SetNode)scoring.Events[0].Body[0].Statement!;
Check(mathSet.Value is VariableValue && mathSet.Op == '+' && mathSet.Right is NumberValue rn && rn.Value == 1,
      "`set Score to Score + 1` keeps the one-op math shape");

// Task 29 Part A — two or three operators on one `set` line, with `* /` before `+ -`.
var expressionParse = parser.Parse("when game starts\n  set Damage to my Strength * 2 + 5\n");
var expressionSet = (SetNode)expressionParse.Events[0].Body[0].Statement!;
var expressionValue = expressionSet.Value as ExpressionValue;
Check(expressionValue != null && expressionValue.Parts.Count == 3 && expressionValue.Ops.Count == 2 &&
      expressionValue.Ops[0] == '*' && expressionValue.Ops[1] == '+' && expressionSet.Op == '\0',
      "`set Damage to my Strength * 2 + 5` becomes a three-part expression and leaves the one-op slot empty");
var threeParse = parser.Parse("when game starts\n  set Damage to 1 + 2 * 3 - 4\n");
var threeSet = (SetNode)threeParse.Events[0].Body[0].Statement!;
Check(threeSet.Value is ExpressionValue threeValue && threeValue.Ops.Count == 3,
      "three operators on one line still parse");
string tooManyOps = null;
try
{
    parser.Parse("when game starts\n  set Damage to 1 + 2 + 3 + 4 + 5\n");
}
catch (ParseException error)
{
    tooManyOps = error.Message;
}
Check(tooManyOps != null && tooManyOps.Contains("4 calculations") && tooManyOps.Contains("split it in two") &&
      tooManyOps.Contains("set running to 1 + 2"),
      "a fourth operator asks for the line to be split, pointing at the first half to keep");

var expressionEngine = FreshEngine(new FakeWorld());
expressionEngine.AddSheet(new GlobalHost(), parser.Parse(@"when game starts
  set Strength to 10
  set WeaponDamage to 3
  set Damage to Strength * 2 + WeaponDamage
  set Precedence to 2 + 3 * 4
  set LeftToRight to 10 - 2 - 3
  set ThreeOps to 1 + 2 * 3 - 4
  set Dividing to 20 / 2 / 5
  set Negated to Strength * -1 + 10
  set Greeting to ""Gold: "" + Strength + ""!"""));
expressionEngine.SessionStarted();
expressionEngine.Tick(0);
Check(expressionEngine.Variables.GetGlobal("Damage").AsNumber() == 23,
      "`set Damage to Strength * 2 + WeaponDamage` reads 23 for strength 10 and weapon damage 3");
Check(expressionEngine.Variables.GetGlobal("Precedence").AsNumber() == 14,
      "`*` runs before `+` (2 + 3 * 4 = 14)");
Check(expressionEngine.Variables.GetGlobal("LeftToRight").AsNumber() == 5,
      "`+` and `-` stay left to right (10 - 2 - 3 = 5)");
Check(expressionEngine.Variables.GetGlobal("ThreeOps").AsNumber() == 3,
      "three operators mix precedence and left-to-right (1 + 2 * 3 - 4 = 3)");
Check(expressionEngine.Variables.GetGlobal("Dividing").AsNumber() == 2,
      "division stays left to right (20 / 2 / 5 = 2)");
Check(expressionEngine.Variables.GetGlobal("Negated").AsNumber() == 0,
      "a negative number inside an expression reads as unary minus (10 * -1 + 10 = 0)");
Check(expressionEngine.Variables.GetGlobal("Greeting").AsText() == "Gold: 10!",
      "a `+` with text on either side still joins the texts inside an expression");

var divideByZeroEngine = FreshEngine(new FakeWorld());
divideByZeroEngine.AddSheet(new GlobalHost(), parser.Parse("when game starts\n  set Ratio to 10 / 0 + 1\n"));
divideByZeroEngine.SessionStarted();
divideByZeroEngine.Tick(0);
Check(divideByZeroEngine.Variables.GetGlobal("Ratio").AsNumber() == 1,
      "dividing by zero reads 0 inside an expression, like the one-operator line");

// Task 29 Part B — numeric helpers as value forms.
var helperParse = parser.Parse(@"when game starts
  set Mana to clamp my Mana to 0 and my MaxMana
  set Speed to min my BaseSpeed and 10
  set Speed to max my BaseSpeed and 10
  set Gold to round 2.5
  set Mana to floor 2.9
  set Mana to ceil 2.1
  set Move to abs -3
  set Tax to 10% of my Gold");
var clampNode = ((SetNode)helperParse.Events[0].Body[0].Statement!).Value as HelperValue;
var minNode = ((SetNode)helperParse.Events[0].Body[1].Statement!).Value as HelperValue;
var maxNode = ((SetNode)helperParse.Events[0].Body[2].Statement!).Value as HelperValue;
var roundNode = ((SetNode)helperParse.Events[0].Body[3].Statement!).Value as HelperValue;
var floorNode = ((SetNode)helperParse.Events[0].Body[4].Statement!).Value as HelperValue;
var ceilNode = ((SetNode)helperParse.Events[0].Body[5].Statement!).Value as HelperValue;
var absNode = ((SetNode)helperParse.Events[0].Body[6].Statement!).Value as HelperValue;
var percentNode = ((SetNode)helperParse.Events[0].Body[7].Statement!).Value as HelperValue;
Check(clampNode != null && clampNode.Kind == ValueHelper.Clamp &&
      clampNode.First is VariableValue clampValue && clampValue.Owner == "my" && clampValue.Name == "Mana" &&
      clampNode.Second is NumberValue clampLow && clampLow.Value == 0 &&
      clampNode.Third is VariableValue clampHigh && clampHigh.Owner == "my" && clampHigh.Name == "MaxMana",
      "`clamp my Mana to 0 and my MaxMana` is a HelperValue with the value and both bounds");
Check(minNode != null && minNode.Kind == ValueHelper.Min && maxNode != null && maxNode.Kind == ValueHelper.Max &&
      roundNode != null && roundNode.Kind == ValueHelper.Round && floorNode != null && floorNode.Kind == ValueHelper.Floor &&
      ceilNode != null && ceilNode.Kind == ValueHelper.Ceil && absNode != null && absNode.Kind == ValueHelper.Abs,
      "`min`, `max`, `round`, `floor`, `ceil` and `abs` are their own helper kinds");
Check(percentNode != null && percentNode.Kind == ValueHelper.PercentOf &&
      percentNode.First is NumberValue percentAmount && percentAmount.Value == 10 &&
      percentNode.Second is VariableValue percentTarget && percentTarget.Owner == "my" && percentTarget.Name == "Gold",
      "`10% of my Gold` is a PercentOf helper reading 10 and the value after `of`");

var helperEngine = FreshEngine(new FakeWorld());
helperEngine.AddSheet(new GlobalHost(), parser.Parse(@"when game starts
  set Gold to 250
  add 10% of Gold to Gold
  set Price to 50
  set Tax to 20% of Price
  set Mana to 80
  set MaxMana to 60
  set Mana to clamp Mana to 0 and MaxMana
  set Low to clamp -5 to 0 and 10
  set High to clamp 15 to 0 and 10
  set Swapped to clamp 15 to 10 and 0
  set Smallest to min 4 and 9
  set Largest to max 4 and 9
  set Rounded to round 2.5
  set RoundedNegative to round -2.5
  set Floored to floor 2.9
  set Ceiled to ceil 2.1
  set Absolute to abs -4
  set Nested to clamp round 9.6 to 0 and 9
  set InExpression to round 2.5 + 1
  set PercentRounded to round 10% of 55"));
helperEngine.SessionStarted();
helperEngine.Tick(0);
Check(helperEngine.Variables.GetGlobal("Gold").AsNumber() == 275,
      "`add 10% of Gold to Gold` raises 250 by 25");
Check(helperEngine.Variables.GetGlobal("Tax").AsNumber() == 10,
      "`20% of Price` reads a tenth of the variable, unrounded (50 -> 10)");
Check(helperEngine.Variables.GetGlobal("Mana").AsNumber() == 60,
      "a potion over the cap clamps down to MaxMana (80 -> 60)");
Check(helperEngine.Variables.GetGlobal("Low").AsNumber() == 0 &&
      helperEngine.Variables.GetGlobal("High").AsNumber() == 10,
      "`clamp` lifts a value under the low bound and pulls one over the high bound");
Check(helperEngine.Variables.GetGlobal("Swapped").AsNumber() == 10,
      "`clamp` bounds written high-to-low still clamp (15 with 10 and 0 reads 10)");
Check(helperEngine.Variables.GetGlobal("Smallest").AsNumber() == 4 &&
      helperEngine.Variables.GetGlobal("Largest").AsNumber() == 9,
      "`min 4 and 9` reads 4 and `max 4 and 9` reads 9");
Check(helperEngine.Variables.GetGlobal("Rounded").AsNumber() == 3 &&
      helperEngine.Variables.GetGlobal("RoundedNegative").AsNumber() == -3,
      "`round` sends halves away from zero (2.5 -> 3, -2.5 -> -3)");
Check(helperEngine.Variables.GetGlobal("Floored").AsNumber() == 2 &&
      helperEngine.Variables.GetGlobal("Ceiled").AsNumber() == 3,
      "`floor 2.9` reads 2 and `ceil 2.1` reads 3");
Check(helperEngine.Variables.GetGlobal("Absolute").AsNumber() == 4,
      "`abs -4` reads 4");
Check(helperEngine.Variables.GetGlobal("Nested").AsNumber() == 9,
      "helpers nest: `clamp round 9.6 to 0 and 9` rounds to 10 then clamps to 9");
Check(helperEngine.Variables.GetGlobal("InExpression").AsNumber() == 4,
      "a helper is an ordinary operand inside a multi-operator line (round 2.5 + 1 = 4)");
Check(helperEngine.Variables.GetGlobal("PercentRounded").AsNumber() == 6,
      "`round 10% of 55` rounds the percentage (5.5 -> 6)");

string clampShape = null;
try
{
    parser.Parse("when game starts\n  set Mana to clamp 5 to 1\n");
}
catch (ParseException error)
{
    clampShape = error.Message;
}
Check(clampShape != null && clampShape.Contains("clamp <value> to <min> and <max>") &&
      clampShape.Contains("\u201Cand\u201D"),
      "a `clamp` missing its `and` bound explains the full shape");
string minShape = null;
try
{
    parser.Parse("when game starts\n  set Fast to min 5\n");
}
catch (ParseException error)
{
    minShape = error.Message;
}
Check(minShape != null && minShape.Contains("min <a> and <b>"),
      "`min` without its second value explains the shape");
string percentShape = null;
try
{
    parser.Parse("when game starts\n  set Tax to 10% Price\n");
}
catch (ParseException error)
{
    percentShape = error.Message;
}
Check(percentShape != null && percentShape.Contains("10% of my Gold"),
      "a percentage missing its `of` explains the shape");

// Task 29 Part C — `field "<field>" of "<row>" in "<table>"` reads the <Row><Field> data global.
var lookupParse = parser.Parse("when game starts\n  set Damage to field \"Damage\" of \"Sword\" in \"item\"\n");
var fieldNode = ((SetNode)lookupParse.Events[0].Body[0].Statement!).Value as FieldValue;
Check(fieldNode != null && fieldNode.Field == "Damage" && fieldNode.Row == "Sword" && fieldNode.Table == "item",
      "`field \"Damage\" of \"Sword\" in \"item\"` parses into a FieldValue with all three names");
string lookupShape = null;
try
{
    parser.Parse("when game starts\n  set Damage to field \"Damage\" of \"Sword\"\n");
}
catch (ParseException error)
{
    lookupShape = error.Message;
}
Check(lookupShape != null && lookupShape.Contains("I expected \u201Cin\u201D") &&
      lookupShape.Contains("field \"<field>\" of \"<row>\" in \"<table>\""),
      "a `field` missing its `in \"<table>\"` explains the shape");

// A real table read: the shipped data files define the values, the sheet only names the row.
var dataEngine = FreshEngine(new FakeWorld());
dataEngine.AddSheet(new GlobalHost(), parser.Parse(File.ReadAllText("Source/Game/GameFiles/ItemData.events")));
dataEngine.AddSheet(new GlobalHost(), parser.Parse(File.ReadAllText("Source/Game/GameFiles/WeaponData.events")));
dataEngine.AddSheet(new GlobalHost(), parser.Parse(File.ReadAllText("Source/Game/GameFiles/EnemyTypes.events")));
dataEngine.AddSheet(new GlobalHost(), parser.Parse(@"when game starts
  set SwordHit to field ""Damage"" of ""Sword"" in ""item""
  set SwordSlotRead to field ""Slot"" of ""Sword"" in ""item""
  set PistolBlastRead to field ""Blast"" of ""Pistol"" in ""weapon""
  set Doubled to field ""Damage"" of ""Sword"" in ""item"" * 2
  set RoundedRate to round field ""FireRate"" of ""Shotgun"" in ""weapon""
  set ZombieHit to field ""Health"" of ""Zombie"" in ""enemy""
  set SpacedRow to field ""Health"" of ""Shotgun Maniac"" in ""enemy""
  set CasedNames to field ""damage"" of ""sword"" in ""item"""));
dataEngine.SessionStarted();
dataEngine.Tick(0);
Check(dataEngine.Variables.GetGlobal("SwordHit").AsNumber() == 12,
      "`field \"Damage\" of \"Sword\"` reads the SwordDamage ItemData.events ships (12)");
Check(dataEngine.Variables.GetGlobal("SwordSlotRead").AsText() == "weapon",
      "a text field reads as text (SwordSlot is \"weapon\")");
Check(dataEngine.Variables.GetGlobal("PistolBlastRead").AsNumber() == 0,
      "a zero field reads 0 instead of warning (PistolBlast)");
Check(dataEngine.Variables.GetGlobal("Doubled").AsNumber() == 24,
      "a data field works as an operand inside a multi-operator line (12 * 2)");
Check(dataEngine.Variables.GetGlobal("RoundedRate").AsNumber() == 1,
      "a data field nests inside a helper (round ShotgunFireRate 0.8 reads 1)");
Check(dataEngine.Variables.GetGlobal("ZombieHit").AsNumber() == 50,
      "`field \"Health\" of \"Zombie\"` reads EnemyTypes.events' ZombieHealth (50)");
Check(dataEngine.Variables.GetGlobal("SpacedRow").AsNumber() == 55,
      "spaces in the row name are ignored (`Shotgun Maniac` reaches ShotgunManiacHealth)");
Check(dataEngine.Variables.GetGlobal("CasedNames").AsNumber() == 12,
      "row and field names are matched case-insensitively (\"damage\" of \"sword\" reads SwordDamage)");

var missingFieldWarnings = new List<string>();
var missingFieldEngine = FreshEngine(new FakeWorld());
missingFieldEngine.OnRuntimeWarning = message => missingFieldWarnings.Add(message);
missingFieldEngine.AddSheet(new GlobalHost(), parser.Parse(@"when game starts
  set SwordDamage to 12
  set SwordSlot to ""weapon""
  set Missing to field ""Armour"" of ""Sword"" in ""item""
  set MissingAgain to field ""Armour"" of ""Sword"" in ""item""
  set NoRow to field ""Damage"" of ""Hammer"" in ""item"""));
missingFieldEngine.SessionStarted();
missingFieldEngine.Tick(0);
Check(missingFieldEngine.Variables.GetGlobal("Missing").AsNumber() == 0 &&
      missingFieldEngine.Variables.GetGlobal("NoRow").AsNumber() == 0,
      "a missing field or row reads 0, never a silent wrong number");
Check(missingFieldWarnings.Count == 2,
      "each missing field warns once, however many times the line reads it");
Check(missingFieldWarnings.Count > 0 && missingFieldWarnings[0].Contains("SwordArmour") &&
      missingFieldWarnings[0].Contains("has Damage and Slot"),
      "the missing-field warning names the global it looked for and lists the fields the row has");
Check(missingFieldWarnings.Count > 1 && missingFieldWarnings[1].Contains("HammerDamage") &&
      missingFieldWarnings[1].Contains("Rows with a") && missingFieldWarnings[1].Contains("Sword"),
      "a missing row suggests the rows that do have the field");

// Task 29 Part D — a typo gets the nearest name, the way `UnknownWord` and the file loader do.
var typoWarnings = new List<string>();
var typoEngine = FreshEngine(new FakeWorld());
typoEngine.OnRuntimeWarning = message => typoWarnings.Add(message);
typoEngine.AddSheet(new GlobalHost(), parser.Parse(@"when game starts
  set SwordDamage to 12
  set SwordSlot to ""weapon""
  set ZombieHealth to 50
  set ZombieSpeed to 60
  set TypoField to field ""Damag"" of ""Sword"" in ""item""
  set TypoRow to field ""Health"" of ""Zombiee"" in ""enemy""
  set FarOff to field ""Health"" of ""CompletelyDifferent"" in ""enemy"""));
typoEngine.SessionStarted();
typoEngine.Tick(0);
Check(typoWarnings.Count > 0 && typoWarnings[0].Contains("has Damage and Slot") &&
      typoWarnings[0].Contains("Did you mean \u201CDamage\u201D?"),
      "a mistyped field lists the row's fields and offers the nearest one (`Damag` -> `Damage`)");
Check(typoWarnings.Count > 1 && typoWarnings[1].Contains("Did you mean row \u201CZombie\u201D?"),
      "a mistyped row suggests the nearest row that has the field (`Zombiee` -> `Zombie`)");
Check(typoWarnings.Count > 2 && !typoWarnings[2].Contains("Did you mean"),
      "a name with no near match is listed without a silly suggestion");
Check(typoEngine.Variables.GetGlobal("TypoField").AsNumber() == 0 &&
      typoEngine.Variables.GetGlobal("TypoRow").AsNumber() == 0 &&
      typoEngine.Variables.GetGlobal("FarOff").AsNumber() == 0,
      "every mistyped lookup reads 0 instead of a wrong number");

// Task 29 Part D's three friendly errors, asserted together as the task words them.
Check(tooManyOps != null && tooManyOps.Contains("4 calculations") && tooManyOps.Contains("split it in two") &&
      tooManyOps.Contains("set running to 1 + 2"),
      "the too-long expression names the operator to split at and shows the half to keep");
Check(missingFieldWarnings.Count > 0 && missingFieldWarnings[0].Contains("has Damage and Slot") &&
      missingFieldWarnings[0].Contains("SwordArmour"),
      "an unknown field lists the fields the table actually has");
Check(typoWarnings.Count > 1 && typoWarnings[1].Contains("Did you mean row") &&
      typoWarnings[1].Contains("Rows with a"),
      "an unknown row lists and suggests the rows that exist");

// Task 29 Part E — the grammar change must leave every shipped `set` line parsing exactly as it did.
// Every `set` line in every GameFiles sheet is re-parsed on its own under a `when game starts`
// trigger, so a grammar regression points at the file and the message instead of failing a scene.
var setLineFailures = new List<string>();
int setLineCount = 0;
foreach (string sheetPath in Directory.GetFiles("Source/Game/GameFiles", "*.events", SearchOption.AllDirectories))
{
    var setBody = new System.Text.StringBuilder("when game starts\n");
    foreach (string rawLine in File.ReadAllLines(sheetPath))
    {
        string trimmedSet = rawLine.Trim();
        if (!trimmedSet.StartsWith("set ", StringComparison.Ordinal))
            continue;
        setLineCount++;
        setBody.Append("  ").Append(trimmedSet).Append('\n');
    }
    if (setBody.Length == "when game starts\n".Length)
        continue;
    try
    {
        parser.Parse(setBody.ToString());
    }
    catch (ParseException error)
    {
        setLineFailures.Add(Path.GetFileName(sheetPath) + ": " + error.Message);
    }
}
if (setLineFailures.Count > 0)
    Console.WriteLine("  first shipped `set` line that stopped parsing: " + setLineFailures[0]);
Check(setLineCount > 400 && setLineFailures.Count == 0,
      $"every `set` line the shipped sheets use still parses ({setLineCount} lines across GameFiles)");

// Task 36 Part G — the example platformer sheet is the acceptance sheet for the editor
// play-checks, so the suite loads it and proves every action line in it is a shipped word: an
// example that drifted into a word the engine does not know would otherwise only surface in the
// editor. `wait` is excluded on purpose — it is a runtime statement, not an action word.
string platformerPath = "Source/Game/GameFiles/Platformer.events";
// The sheet includes the shared movement controller, so it is read the way the runtime reads it:
// parsing the file alone would only see the include placeholder and miss the walk/jump lines this
// check is about.
var platformerBox = EventFiles.LoadAll(Path.GetDirectoryName(platformerPath));
EventFileResult platformerEntry = platformerBox.Find(entry => entry.Name == "Platformer");
var platformerProgram = platformerEntry == null ? new ProgramFile() : platformerEntry.File;
Check(platformerEntry != null && platformerEntry.Error.Length == 0,
    "the platformer example loads whole, with its include expanded");
var platformerUnknown = new List<string>();
int platformerActions = 0;
var platformerWords = new HashSet<string>();
foreach (var platformerEvent in platformerProgram.Events)
{
    foreach (var platformerLine in platformerEvent.Body)
    {
        if (platformerLine.IsCondition)
            continue;
        RawActionNode platformerRaw = platformerLine.Statement as RawActionNode;
        if (platformerRaw == null)
            continue;
        platformerActions++;
        platformerWords.Add(platformerRaw.Words[0].Text);
        ActionSpec platformerSpec = ActionWords.Parse(platformerRaw.Words, null);
        if (platformerSpec.Verb == ActionVerb.Unknown && platformerRaw.Words[0].Text != "wait")
            platformerUnknown.Add(string.Join(" ", platformerRaw.Words.ConvertAll(word => word.Text)));
    }
}
if (platformerUnknown.Count > 0)
    Console.WriteLine("  first example line that is not a shipped word: " + platformerUnknown[0]);
Check(platformerProgram.Events.Count >= 10 && platformerActions > 15 && platformerUnknown.Count == 0,
    $"every action line in the platformer example is a shipped word ({platformerActions} lines)");
Check(platformerWords.Contains("save") && platformerWords.Contains("respawn") &&
      platformerWords.Contains("jump") && platformerWords.Contains("climb") &&
      platformerWords.Contains("stop"),
    "the platformer example exercises jump, climb, save checkpoint and respawn at");
// The ladder grab and the shared walk line both answer W in the same tick, so the order the file
// puts them in (plus `unless me is climbing`) is what keeps a climb and a walk from running
// together. The include sits below the grab for exactly that reason.
Check(File.ReadAllText(platformerPath).Contains("include \"Platformer_Controls\"") &&
      File.Exists(Path.Combine(Path.GetDirectoryName(platformerPath), "Platformer_Controls.events")),
    "the platformer's movement keys come from the shared Platformer_Controls file");
int platformerClimbAt = platformerProgram.Events.FindIndex(node => node.Body.Exists(line =>
    line.Statement is RawActionNode raw && raw.Words.Count > 0 && raw.Words[0].Text == "climb"));
int platformerWalkAt = platformerProgram.Events.FindIndex(node => node.Body.Exists(line =>
    line.Statement is RawActionNode raw && raw.Words.Count > 0 && raw.Words[0].Text == "move"));
Check(platformerClimbAt >= 0 && platformerWalkAt > platformerClimbAt,
    "the ladder grab is checked before the shared controller's walk line, so W never climbs and walks in one tick");
int platformerJumpAt = platformerProgram.Events.FindIndex(node => node.Body.Exists(line =>
    line.Statement is RawActionNode raw && raw.Words.Count > 0 && raw.Words[0].Text == "jump"));
Check(platformerJumpAt >= 0 && platformerWords.Contains("move") && platformerWords.Contains("jump"),
    "the shared controller's walk and jump reach the platformer's event list");

// Task 21 Part C — the tall ladder is events-only, so its example sheet is the whole feature. The
// suite loads it like the platformer: every action line must be a shipped word, and the exits
// must stay `stop climbing` + `move toward nearest Ledge` with no `wait` in the path.
string ladderTallPath = "Source/Game/GameFiles/LadderTall.events";
var ladderTallProgram = parser.Parse(File.ReadAllText(ladderTallPath));
var ladderTallUnknown = new List<string>();
int ladderTallActions = 0;
var ladderTallWords = new HashSet<string>();
foreach (var ladderTallEvent in ladderTallProgram.Events)
{
    foreach (var ladderTallLine in ladderTallEvent.Body)
    {
        if (ladderTallLine.IsCondition)
            continue;
        RawActionNode ladderTallRaw = ladderTallLine.Statement as RawActionNode;
        if (ladderTallRaw == null)
            continue;
        ladderTallActions++;
        ladderTallWords.Add(ladderTallRaw.Words[0].Text);
        ActionSpec ladderTallSpec = ActionWords.Parse(ladderTallRaw.Words, null);
        if (ladderTallSpec.Verb == ActionVerb.Unknown)
            ladderTallUnknown.Add(string.Join(" ", ladderTallRaw.Words.ConvertAll(word => word.Text)));
    }
}
if (ladderTallUnknown.Count > 0)
    Console.WriteLine("  first tall-ladder line that is not a shipped word: " + ladderTallUnknown[0]);
Check(ladderTallProgram.Events.Count >= 4 && ladderTallActions >= 4 && ladderTallUnknown.Count == 0,
    $"every action line in the tall-ladder example is a shipped word ({ladderTallActions} lines)");
Check(ladderTallWords.Contains("climb") && ladderTallWords.Contains("stop") &&
      ladderTallWords.Contains("move") && !ladderTallWords.Contains("wait"),
    "the tall-ladder example exits with stop climbing and move toward nearest Ledge, with no wait");
// The mid exit is chosen by height, which is the one thing a climb cannot express any other way:
// `me is near` is X/Z only, so the sheet gates on `me is above <thing> by <n>`.
bool ladderTallHeightGate = false;
foreach (var ladderTallEvent in ladderTallProgram.Events)
{
    foreach (var ladderTallLine in ladderTallEvent.Body)
    {
        if (!ladderTallLine.IsCondition)
            continue;
        foreach (var ladderTallWord in ladderTallLine.Words)
            if (ladderTallWord.Text == "above")
                ladderTallHeightGate = true;
    }
}
Check(ladderTallHeightGate,
    "the tall-ladder example picks its landing with `me is above <thing> by <n>`");

// Task 21 Part D — the boss is events-only too, so its sheet is the feature. The suite loads it
// and pins the four things that make it a boss rather than another enemy: two health edges that
// change the attack, an attack that cannot start a second copy of itself, a retreat to an
// authored hide point, and a screen bar built from the shipped progress-bar words.
string bossPath = "Source/Game/GameFiles/Boss.events";
var bossProgram = parser.Parse(File.ReadAllText(bossPath));
var bossUnknown = new List<string>();
int bossActions = 0;
var bossWords = new HashSet<string>();
bool bossBarFilled = false;
bool bossBarShown = false;
bool bossBarHidden = false;
bool bossKillsCounted = false;
int bossHealthGates = 0;
bool bossTelegraph = false;
bool bossRetreats = false;
bool bossAttacksGuarded = true;
int bossAttackBlocks = 0;
foreach (var bossEvent in bossProgram.Events)
{
    bool everyBlock = bossEvent.Trigger.Count > 0 && bossEvent.Trigger[0].Text == "every";
    bool setsBusy = false;
    bool resetsBusy = false;
    bool opensWithGuard = false;
    bool telegraphHere = false;
    bool hurtHere = false;
    foreach (var bossLine in bossEvent.Body)
    {
        if (bossLine.IsCondition)
        {
            string bossGate = string.Join(" ", bossLine.Words.ConvertAll(word => word.Text));
            if (string.Equals(bossGate, "my Attacking is 0", StringComparison.OrdinalIgnoreCase))
                opensWithGuard = true;
            continue;
        }
        string bossAction = string.Join(" ", bossLine.Words.ConvertAll(word => word.Text));
        if (bossLine.Statement is SetProgressNode bossProgress && bossProgress.Thing == "BossBar")
            bossBarFilled = true;
        if (bossLine.Statement is AddKillNode bossKill && bossKill.TypeVariable == "Type")
            bossKillsCounted = true;
        if (bossAction == "set my Attacking to 1")
            setsBusy = true;
        if (bossAction == "set my Attacking to 0")
            resetsBusy = true;
        if (bossAction == "show BossBar")
            bossBarShown = true;
        if (bossAction == "hide BossBar")
            bossBarHidden = true;
        if (bossAction.StartsWith("goto random HidePoint", StringComparison.Ordinal))
            bossRetreats = true;
        if (bossLine.Words.Count >= 3 && bossLine.Words[0].Text == "play" &&
            bossLine.Words[1].Text == "anim" && bossLine.Words[2].Text == "Throw")
            telegraphHere = true;
        if (bossAction.StartsWith("send message", StringComparison.Ordinal) ||
            bossAction.StartsWith("spawn BossBullet", StringComparison.Ordinal))
            hurtHere = true;
        RawActionNode bossRaw = bossLine.Statement as RawActionNode;
        if (bossRaw == null)
            continue;
        bossActions++;
        bossWords.Add(bossRaw.Words[0].Text);
        ActionSpec bossSpec = ActionWords.Parse(bossRaw.Words, null);
        // `wait`, `enemy type` and `send message` are runtime statements rather than action
        // words, so the action parser is not the thing that validates them.
        if (bossSpec.Verb == ActionVerb.Unknown && bossRaw.Words[0].Text != "wait" &&
            bossRaw.Words[0].Text != "enemy" && bossRaw.Words[0].Text != "send")
            bossUnknown.Add(bossAction);
    }
    // `when my Health is lower than <n>` is a trigger here, so the phase gates are counted from
    // the event header rather than from a body condition.
    if (bossEvent.Trigger.Count >= 5 &&
        string.Equals(bossEvent.Trigger[1].Text, "Health", StringComparison.OrdinalIgnoreCase) &&
        bossEvent.Trigger[2].Text == "is" && bossEvent.Trigger[3].Text == "lower")
        bossHealthGates++;
    // A block that starts its own attack must gate itself on the flag and put it back in every
    // branch; without that a `when every` poll starts a second telegraph on top of the first.
    if (setsBusy)
    {
        bossAttackBlocks++;
        if (!opensWithGuard || !resetsBusy)
            bossAttacksGuarded = false;
    }
    if (telegraphHere && hurtHere)
        bossTelegraph = bossTelegraph || bossEvent.Body.Exists(line =>
            !line.IsCondition && line.Words.Count > 0 && line.Words[0].Text == "wait");
}
if (bossUnknown.Count > 0)
    Console.WriteLine("  first boss line that is not a shipped word: " + bossUnknown[0]);
Check(bossProgram.Events.Count >= 12 && bossActions > 25 && bossUnknown.Count == 0 &&
      bossWords.Contains("spawn") && bossWords.Contains("goto") && bossWords.Contains("play") &&
      bossWords.Contains("shake") && bossWords.Contains("show") && bossWords.Contains("hide") &&
      bossWords.Contains("send"),
    $"every action line in the boss example is a shipped word ({bossActions} lines)");
Check(bossHealthGates == 2,
    "the boss changes phase on two health thresholds (`when my Health is lower than <n>`)");
Check(bossAttackBlocks == 2 && bossAttacksGuarded,
    $"each attack block opens on `my Attacking is 0` and clears the flag in both branches ({bossAttackBlocks} blocks)");
Check(bossTelegraph,
    "each attack has a telegraph: `play anim \"Throw\"` and a `wait` before the hit lands");
Check(bossRetreats && bossWords.Contains("goto"),
    "after three attacks the boss walks off to an authored `HidePoint` (`goto random HidePoint`)");
Check(bossBarShown && bossBarFilled && bossBarHidden,
    "the boss shows a `BossBar`, fills it with `set progress of`, and hides it on death");
Check(bossKillsCounted,
    "the boss counts its own kill with `add 1 to kills my Type`");

// Enraging must be idempotent. `when my Health is lower than 100` is a re-arming health edge, so
// `set my Speed to my Speed * 2` would double the boss's pace again every time healing lifted it
// back over the threshold and damage crossed it once more. The sheet derives `my EnragedSpeed`
// once in `me appears` and assigns it at the gate; these checks read the shipped file.
bool enrageDerivedOnce = false;
bool enrageAssigns = false;
bool enrageCompounds = false;
foreach (var bossEvent in bossProgram.Events)
{
    bool appears = bossEvent.Trigger.Count >= 2 && bossEvent.Trigger[0].Text == "me" &&
                   bossEvent.Trigger[1].Text == "appears";
    bool enrage = bossEvent.Trigger.Count >= 6 &&
                  string.Equals(bossEvent.Trigger[1].Text, "Health", StringComparison.OrdinalIgnoreCase) &&
                  bossEvent.Trigger[3].Text == "lower" && bossEvent.Trigger[5].Text == "100";
    foreach (var bossLine in bossEvent.Body)
    {
        var bossSet = bossLine.Statement as SetNode;
        if (bossSet == null || bossSet.Target.Name != "Speed" && bossSet.Target.Name != "EnragedSpeed")
            continue;
        bool doubles = bossSet.Op == '*';
        if (appears && bossSet.Target.Name == "EnragedSpeed" && doubles)
            enrageDerivedOnce = true;
        if (enrage && bossSet.Target.Name == "Speed")
        {
            if (doubles)
                enrageCompounds = true;
            if (bossSet.Value is VariableValue bossRead && bossRead.Name == "EnragedSpeed")
                enrageAssigns = true;
        }
    }
}
Check(enrageDerivedOnce && enrageAssigns && !enrageCompounds,
    "enraging assigns the once-derived `my EnragedSpeed` instead of multiplying the live speed, so a health edge that re-arms cannot compound");

// The boss is read by its clips as much as by its numbers: a silent fight looks like a bug even
// when every rule is right. The sheet carries one clip per beat — the wake-up, the walk, the
// enraged run, the close swing, the throw, the flinch and the death — and each is an ordinary
// `play anim` / `loop anim`, so a model missing one warns once and the block still runs.
var bossClips = new HashSet<string>();
foreach (var bossEvent in bossProgram.Events)
{
    foreach (var bossLine in bossEvent.Body)
    {
        if (bossLine.Words.Count < 3)
            continue;
        if ((bossLine.Words[0].Text == "play" || bossLine.Words[0].Text == "loop") &&
            bossLine.Words[1].Text == "anim")
            bossClips.Add(bossLine.Words[2].Text);
    }
}
Check(bossClips.IsSupersetOf(new[] { "Roar", "Walk", "Run", "Attack", "Throw", "Flinch", "Die" }),
    "the boss plays a clip for every beat: Roar, Walk, Run, Attack, Throw, Flinch and Die");

// A close swing has to *start* before the damage lands. `play anim "Attack"` on the same line as
// `send message "hurt"` looks like the hit comes first, because the clip only begins drawing on
// the next tick — so both attack blocks open the swing, then wait, then hit.
int bossSwingBlocks = 0;
bool bossSwingOrdered = true;
foreach (var bossEvent in bossProgram.Events)
{
    int swingLine = -1;
    int swingHit = -1;
    for (int lineIndex = 0; lineIndex < bossEvent.Body.Count; lineIndex++)
    {
        var swingBody = bossEvent.Body[lineIndex];
        if (swingBody.Words.Count >= 3 && swingBody.Words[0].Text == "play" &&
            swingBody.Words[1].Text == "anim" && swingBody.Words[2].Text == "Attack" && swingLine < 0)
            swingLine = lineIndex;
        if (swingBody.Words.Count >= 2 && swingBody.Words[0].Text == "send" &&
            swingBody.Words[1].Text == "message")
            swingHit = lineIndex;
    }
    if (swingLine < 0)
        continue;
    bossSwingBlocks++;
    // The wait has to sit *between* the clip and the hit. Counting any wait in the block would
    // let a later block's wait stand in for this one, which is exactly the regression to catch.
    bool swingWaitBetween = false;
    if (swingHit > swingLine)
    {
        for (int between = swingLine + 1; between < swingHit; between++)
        {
            var betweenBody = bossEvent.Body[between];
            if (betweenBody.Words.Count > 0 && betweenBody.Words[0].Text == "wait")
                swingWaitBetween = true;
        }
    }
    if (!swingWaitBetween)
        bossSwingOrdered = false;
}
Check(bossSwingBlocks == 2 && bossSwingOrdered,
    "both close attacks start `play anim \"Attack\"` before the `wait` and the `send message \"hurt\"`, so the hit lands mid-swing");

// Where a close attack comes from is a `goto random AttackPoint` before the swing: the points are
// empties parented to the player, so the same two lines give a front, back or flank entrance and
// the boss still has to walk the last stretch (`goto nearest player`) before the hit.
int bossFlankBlocks = 0;
bool bossFlanks = true;
foreach (var bossEvent in bossProgram.Events)
{
    int bossSwing = -1;
    for (int lineIndex = 0; lineIndex < bossEvent.Body.Count && bossSwing < 0; lineIndex++)
    {
        var swingLine = bossEvent.Body[lineIndex].Words;
        if (swingLine.Count >= 3 && swingLine[0].Text == "play" && swingLine[1].Text == "anim" &&
            swingLine[2].Text == "Attack")
            bossSwing = lineIndex;
    }
    if (bossSwing < 0)
        continue;
    bossFlankBlocks++;
    bool flanked = false;
    for (int lineIndex = 0; lineIndex < bossSwing; lineIndex++)
    {
        var flankLine = bossEvent.Body[lineIndex].Words;
        if (flankLine.Count >= 3 && flankLine[0].Text == "goto" && flankLine[1].Text == "random" &&
            flankLine[2].Text == "AttackPoint")
            flanked = true;
    }
    if (!flanked)
        bossFlanks = false;
}
Check(bossFlankBlocks == 2 && bossFlanks,
    "both close attacks flank: `goto random AttackPoint` (the player's own empties) comes before the swing");

// Every way out of a fight clears the `my Attacking` flag: an attack run skipped by its own state
// guard leaves the flag at 1, so the state that interrupted it has to own the reset — otherwise
// the boss quietly stops attacking for the rest of the fight.
var bossInterruptStates = new HashSet<string> { "retreat", "flinch", "dying" };
var bossClearedInterrupts = new HashSet<string>();
bool bossSummonWaitsForGap = false;
foreach (var bossEvent in bossProgram.Events)
{
    // `retreat` and `flinch` are entered by `when state is <name>`; the death block is entered by
    // `when my Health becomes 0` and switches to `dying` itself, so it answers for that state.
    string interruptState = null;
    if (bossEvent.Trigger.Count >= 3 && bossEvent.Trigger[0].Text == "state" &&
        bossEvent.Trigger[1].Text == "is" && bossInterruptStates.Contains(bossEvent.Trigger[2].Text))
        interruptState = bossEvent.Trigger[2].Text;
    else if (bossEvent.Trigger.Count >= 3 && bossEvent.Trigger[0].Text == "my" &&
             bossEvent.Trigger[1].Text == "Health" && bossEvent.Trigger[2].Text == "becomes")
        interruptState = "dying";
    bool isInterrupt = interruptState != null;
    bool clearsFlag = bossEvent.Body.Any(clearLine =>
        clearLine.Words.Count >= 5 && clearLine.Words[0].Text == "set" && clearLine.Words[1].Text == "my" &&
        clearLine.Words[2].Text == "Attacking" && clearLine.Words[3].Text == "to" && clearLine.Words[4].Text == "0");
    if (isInterrupt && clearsFlag)
        bossClearedInterrupts.Add(interruptState);
    // The summon timer must wait for a gap between attacks: setting the state mid-swing would
    // fire the roar (and the add) across a close attack.
    bool summonTimer = bossEvent.Trigger.Count > 0 && bossEvent.Trigger[0].Text == "every" &&
                       bossEvent.Body.Any(stateLine => stateLine.Words.Count >= 3 &&
                           stateLine.Words[0].Text == "set" && stateLine.Words[1].Text == "state" &&
                           stateLine.Words[2].Text == "summon");
    bool gapGuard = bossEvent.Body.Any(guardLine => guardLine.IsCondition &&
        guardLine.Words.Count >= 4 && guardLine.Words[0].Text == "my" &&
        guardLine.Words[1].Text == "Attacking" && guardLine.Words[3].Text == "0");
    if (summonTimer && gapGuard)
        bossSummonWaitsForGap = true;
}
Check(bossClearedInterrupts.SetEquals(bossInterruptStates),
    "retreat, flinch and dying each clear `my Attacking`, so an interrupted swing cannot leave the boss unable to attack");
Check(bossSummonWaitsForGap,
    "the summon timer waits for `my Attacking is 0`, so the roar never fires across a close swing");

// The enraged throw is a three-knife fan. `spawn` copies the spawn spot's orientation onto the
// clone and a projectile flies along its own facing, so three separately rotated `Knife*` empties
// parented to the boss are what makes the directions differ — three spawns at the SAME spot would
// only be one knife three times. A short `wait` between them keeps it reading as a throw, and the
// single plain throw has to survive the earlier phase, so the fan is a change and not a loss.
var bossFanSpots = new List<string>();
int bossFanSpawns = 0;
int bossFanStaggers = 0;
int bossSingleThrows = 0;
bool bossSingleThrowAtMe = false;
foreach (var bossEvent in bossProgram.Events)
{
    bool enragedRanged = bossEvent.Body.Any(phaseLine => phaseLine.IsCondition &&
        phaseLine.Words.Count >= 4 && phaseLine.Words[0].Text == "my" &&
        phaseLine.Words[1].Text == "Phase" && phaseLine.Words[2].Text == "is" &&
        phaseLine.Words[3].Text == "3");
    bool earlyRanged = bossEvent.Body.Any(phaseLine => phaseLine.IsCondition &&
        phaseLine.Words.Count >= 5 && phaseLine.Words[0].Text == "my" &&
        phaseLine.Words[1].Text == "Phase" && phaseLine.Words[2].Text == "is" &&
        phaseLine.Words[3].Text == "lower");
    if (!enragedRanged && !earlyRanged)
        continue;
    int firstFanSpawn = -1;
    int lastFanSpawn = -1;
    for (int fanLine = 0; fanLine < bossEvent.Body.Count; fanLine++)
    {
        var thrown = bossEvent.Body[fanLine];
        bool isThrow = thrown.Words.Count >= 5 && thrown.Words[0].Text == "spawn" &&
                       thrown.Words[1].Text == "BossBullet" && thrown.Words[2].Text == "at";
        if (!isThrow)
            continue;
        if (enragedRanged)
        {
            bossFanSpawns++;
            bossFanSpots.Add(thrown.Words[3].Text);
            if (firstFanSpawn < 0)
                firstFanSpawn = fanLine;
            lastFanSpawn = fanLine;
        }
        else
        {
            bossSingleThrows++;
            if (thrown.Words[3].Text == "me")
                bossSingleThrowAtMe = true;
        }
    }
    if (enragedRanged && firstFanSpawn >= 0)
    {
        for (int gapLine = firstFanSpawn; gapLine < lastFanSpawn; gapLine++)
        {
            if (bossEvent.Body[gapLine].Words.Count > 0 && bossEvent.Body[gapLine].Words[0].Text == "wait")
                bossFanStaggers++;
        }
    }
}
Check(bossFanSpawns == 3 && bossFanSpots.Distinct(StringComparer.Ordinal).Count() == 3 &&
      bossFanSpots.All(fanSpot => fanSpot == "KnifeCenter" || fanSpot == "KnifeLeft" || fanSpot == "KnifeRight") &&
      bossFanStaggers == 2,
    "the enraged throw is a three-knife fan from three separate `Knife*` points, staggered so it reads as a throw");
Check(bossSingleThrows == 1 && bossSingleThrowAtMe,
    "the earlier phase still throws one plain knife, so the fan is an escalation rather than a replacement");

// Summoning is a chance ladder over lane types, paced by a polled timer and capped by a counter.
// A random *type* has no word of its own — `spawn` takes one template — so this pins the ladder,
// its three types and the cap that keeps a long fight from filling the room.
var bossSummonTypes = new HashSet<string>(StringComparer.Ordinal);
bool bossSummonCapped = false;
foreach (var bossEvent in bossProgram.Events)
{
    bool isSummon = bossEvent.Body.Any(summonLine =>
        summonLine.Words.Count >= 5 && summonLine.Words[0].Text == "add" &&
        summonLine.Words[3].Text == "my" && summonLine.Words[4].Text == "Summons");
    foreach (var summonLine in bossEvent.Body)
    {
        var summonWords = summonLine.Words;
        if (isSummon && summonWords.Count >= 2 && summonWords[0].Text == "spawn")
            bossSummonTypes.Add(summonWords[1].Text);
        if (summonWords.Count >= 6 && summonWords[0].Text == "my" && summonWords[1].Text == "Summons" &&
            summonWords[3].Text == "lower" && summonWords[4].Text == "than" && summonWords[5].Text == "4")
            bossSummonCapped = true;
    }
}
Check(bossSummonCapped && bossSummonTypes.SetEquals(new[] { "Pistolboy", "UziRebel", "ShotgunManiac" }),
    "the boss summons a random lane type (Pistolboy / UziRebel / ShotgunManiac) and stops at four adds");

// The death block in Enemy.events used to end with `destroy me` under an `otherwise`, and that
// gate holds until the next condition line — so an ExplosionDeath type (the Turret) spawned its
// explosion and was never destroyed. The gate before the destroy is the fix, pinned here so it
// cannot quietly fall out again.
var bossEnemyProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Enemy.events"));
bool enemyDestroyGuarded = false;
foreach (var bossEnemyEvent in bossEnemyProgram.Events)
{
    if (bossEnemyEvent.Trigger.Count < 4 ||
        !string.Equals(bossEnemyEvent.Trigger[1].Text, "Health", StringComparison.OrdinalIgnoreCase) ||
        bossEnemyEvent.Trigger[2].Text != "becomes")
        continue;
    for (int lineIndex = 1; lineIndex < bossEnemyEvent.Body.Count; lineIndex++)
    {
        var destroyLine = bossEnemyEvent.Body[lineIndex];
        if (destroyLine.IsCondition || destroyLine.Words.Count == 0 || destroyLine.Words[0].Text != "destroy")
            continue;
        if (bossEnemyEvent.Body[lineIndex - 1].IsCondition)
            enemyDestroyGuarded = true;
    }
}
Check(enemyDestroyGuarded,
    "the enemy death block re-opens its gate before `destroy me`, so an exploding type is still destroyed");

// The checkpoint block gates itself. `when me touches <actor>` is enter-edge, but a body that steps
// out of the marker and back in — or respawns right onto it — would save the same pose and print
// again, so the example keeps `my CheckpointSaved` beside the pose. These checks read the shipped
// file, so the guard cannot quietly drop out of the sheet the play-check list runs against.
EventNode platformerCheckpoint = null;
EventNode platformerAppear = null;
foreach (var platformerEvent in platformerProgram.Events)
{
    if (platformerEvent.Trigger.Count >= 3 && platformerEvent.Trigger[1].Text == "touches" &&
        platformerEvent.Trigger[2].Text == "Checkpoint")
        platformerCheckpoint = platformerEvent;
    if (platformerEvent.Trigger.Count >= 2 && platformerEvent.Trigger[0].Text == "me" &&
        platformerEvent.Trigger[1].Text == "appears")
        platformerAppear = platformerEvent;
}
Check(platformerCheckpoint != null && platformerAppear != null,
    "the platformer example still has its checkpoint block and its `me appears` block");
string checkpointGate = platformerCheckpoint != null && platformerCheckpoint.Body.Count > 0
    ? string.Join(" ", platformerCheckpoint.Body[0].Words.ConvertAll(word => word.Text))
    : "";
Check(platformerCheckpoint != null && platformerCheckpoint.Body.Count > 0 &&
      platformerCheckpoint.Body[0].IsCondition && checkpointGate == "my CheckpointSaved is 0",
    "the checkpoint block opens with a `my CheckpointSaved is 0` gate so one saved point saves once");
bool checkpointGateCloses = false;
if (platformerCheckpoint != null)
{
    foreach (var checkpointLine in platformerCheckpoint.Body)
    {
        if (checkpointLine.IsCondition || !(checkpointLine.Statement is SetNode checkpointSet))
            continue;
        if (checkpointSet.Target.Name == "CheckpointSaved" && checkpointSet.Value is NumberValue gateValue &&
            gateValue.Value == 1)
            checkpointGateCloses = true;
    }
}
Check(checkpointGateCloses,
    "the checkpoint block closes its gate with `set my CheckpointSaved to 1` after the save");
bool checkpointStartsClear = false;
if (platformerAppear != null)
{
    foreach (var appearLine in platformerAppear.Body)
    {
        if (!(appearLine.Statement is SetNode appearSet) || appearSet.Target.Name != "CheckpointSaved")
            continue;
        if (appearSet.Value is NumberValue appearValue && appearValue.Value == 0)
            checkpointStartsClear = true;
    }
}
Check(checkpointStartsClear,
    "`when me appears` starts `my CheckpointSaved` at 0, so a new game can save a checkpoint again");

var hurt = parser.Parse("when me appears\n  add -1 to Lives\n  add Potion to my bag\n");
var negative = (AddNode)hurt.Events[0].Body[0].Statement!;
Check(negative.Amount is NumberValue av && av.Value == -1 && negative.Target.Name == "Lives",
      "`add -1 to Lives` parses with the negative amount");
var bagFill = (AddNode)hurt.Events[0].Body[1].Statement!;
Check(bagFill.Amount is VariableValue && bagFill.Target.Owner == "my" && bagFill.Target.Name == "bag",
      "`add Potion to my bag` reads my bag as the target");

var gate = parser.Parse("when me appears\n  unless my Invulnerable is true\n  hide me\n");
Check(gate.Events[0].Body[0].IsCondition && gate.Events[0].Body[0].Statement == null,
      "an `unless` line classifies as a condition with no statement");
Check(!gate.Events[0].Body[1].IsCondition && gate.Events[0].Body[1].Statement is RawActionNode,
      "the line after an `unless` is still an action");

var brain = parser.Parse("when every 0.2 seconds\n  my mode is \"chase\"\n  goto Player\n");
Check(brain.Events[0].Body[0].IsCondition, "a bare condition line (my mode is ...) has no `unless` but is a condition");
var chase = (RawActionNode)brain.Events[0].Body[1].Statement!;
Check(chase.Words[0].Type == TokenType.Word && chase.Words[0].Text == "goto",
      "the action after a bare condition is kept as a raw action");

ExpectParseError("wen game starts\n  show text \"hi\"\n", "Did you mean", "typo'd `when` gets the near-miss suggestion");
ExpectParseError("when game starts\n  set Score 5\n", "`set` line", "set without `to` is a friendly error");
ExpectParseError("when game starts\n  add 1 Lives\n", "`add`", "add without `to <var>` is a friendly error");
ExpectParseError("when game starts\n  set Score to damage\n", "capital", "a lowercase value word explains the variable rule");
ExpectParseError("when game starts\n\nwhen scene starts\n  hide text\n", "nothing indented under it", "empty body is a friendly error");
ExpectParseError("when game starts\n  set Score to 0\n    set Lives to 3\n", "too deep", "a body line 4 spaces in is a friendly error");
ExpectParseError("when game starts\n  when scene starts\n  hide text\n", "never", "a nested `when` explains the stack rule");
ExpectParseError("when game starts\n  restar scane\n", "restart", "near-miss verb gets a did-you-mean");
ExpectParseError("when game starts\n  banana 3\n", "means yet", "far-off word gets the plain unknown-word error");
ExpectParseError("  hide me\n", "when", "an indented line with no `when` above is a friendly error");

// ------------------------------------------------------------------
// Word registry (Task 2 Part C): vocabulary as data
// ------------------------------------------------------------------

int examplesChecked = 0;
int exampleFailures = 0;
foreach (var entry in WordRegistry.All)
{
    if (entry.Example.Length == 0)
        continue;
    string source = entry.Kind == "trigger"
        ? entry.Example + "\n  show me\n"
        : entry.Kind == "directive"
            ? entry.Example + "\n"
            : entry.Kind == "structural"
                ? "when me appears\n  my score is 0\n  " + entry.Example + "\n"
                : "when me appears\n  " + entry.Example + "\n";
    try
    {
        parser.Parse(source);
        examplesChecked++;
    }
    catch (Exception e)
    {
        exampleFailures++;
        Console.WriteLine($"FAIL  registry example [{entry.Kind}] \"{entry.Word}\" -> {e.Message}");
    }
}
Check(examplesChecked > 0 && exampleFailures == 0,
      $"every registered word's example parses ({examplesChecked} examples checked)");
    }
}
