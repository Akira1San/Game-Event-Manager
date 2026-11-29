using Game;

// Task 50 Part A: the `.dialog` format — a conversation tree read from text and compiled into
// exactly the Task 35 nodes a hand-written sheet runs.
partial class Program
{
    // Parses a dialogue snippet the way the loader will: the name comes from the file name.
    static DialogueProgram ParseDialog(string source, string fileName = "Innkeeper.dialog")
        => new DialogueFileParser().Parse(source, fileName);

    // Asserts that the dialogue parser rejects a file with a friendly message.
    static void ExpectDialogError(string source, string mustContain, string name)
    {
        try
        {
            new DialogueFileParser().Parse(source, "Innkeeper.dialog");
            failed++;
            Console.WriteLine($"FAIL  {name} (no error was thrown)");
        }
        catch (DialogueParseException e)
        {
            if (e.Message.Contains(mustContain, StringComparison.OrdinalIgnoreCase))
            {
                passed++;
                Console.WriteLine($"PASS  {name} -> {e.Message}");
            }
            else
            {
                failed++;
                Console.WriteLine($"FAIL  {name} (message is missing \"{mustContain}\")");
                Console.WriteLine($"  actual: {e.Message}");
            }
        }
        catch (Exception e)
        {
            failed++;
            Console.WriteLine($"FAIL  {name} (wrong error type: {e.GetType().Name}: {e.Message})");
        }
    }

    static void RunDialogueFileTests()
    {
// ------------------------------------------------------------------
// Task 50 Part A: the grammar and the compiled nodes
// ------------------------------------------------------------------

const string innkeeper =
    "# --- Innkeeper.dialog ---\n" +
    "== greet ==\n" +
    "@speaker Innkeeper\n" +
    "@portrait InnkeeperPortrait innkeeper\n" +
    "@voice innkeeper_greet\n" +
    "A warm room, three coins a night. Interested?\n" +
    "@if my RentedRoom is true\n" +
    "> About that room again. -> rent\n" +
    "> I'll take it. -> rent\n" +
    "> Just looking. -> browse\n" +
    "\n" +
    "== rent ==\n" +
    "@flag RentedRoom\n" +
    "@voice innkeeper_rent\n" +
    "Third door on the left. Sleep well.\n" +
    "-> end\n" +
    "\n" +
    "== browse ==\n" +
    "@voice innkeeper_browse\n" +
    "Suit yourself. The door is always open.\n" +
    "@if my InnkeeperDisposition is higher than 2\n" +
    "Come back when you have the coin, friend.\n" +
    "-> end\n";

var conversation = ParseDialog(innkeeper);
Check(conversation.Name == "Innkeeper",
    "a `.dialog` file's name is the conversation's name, which is what `talk to \"Innkeeper\"` takes");
Check(conversation.Nodes.Count == 3 && conversation.Entry != null && conversation.Entry.Name == "greet",
    "the file's three nodes load, and the first one is the entry node");
Check(conversation.Find("RENT") != null && conversation.Find("browse") != null,
    "node names match ignoring case, so a target can be written either way");
Check(DialogueTags.All.Length == 7 && DialogueTags.Shape(DialogueTag.Portrait) == "@portrait <thing> <sprite>",
    "the closed tag set is one list the parser, the errors and the docs audit all read");

var greet = conversation.Entry;
Check(greet.Lines.Count == 1 && greet.Lines[0].Text == "A warm room, three coins a night. Interested?",
    "text on its own line is one spoken line");
Check(greet.Statements.Count == 8,
    $"the greeting node compiles to its five line nodes plus one `show choice` per choice (got {greet.Statements.Count})");
Check(greet.Statements[0] is SetSpeakerNode greetSpeaker && greetSpeaker.Value is TextValue greetName &&
      greetName.Text == "Innkeeper",
    "`@speaker` compiles to `set speaker to \"Innkeeper\"` before the line it belongs to");
Check(greet.Statements[1] is SetPortraitNode greetPortrait && greetPortrait.Thing == "InnkeeperPortrait" &&
      greetPortrait.Sprite == "innkeeper",
    "`@portrait` compiles to `set portrait of InnkeeperPortrait to \"innkeeper\"`");
Check(greet.Statements[2] is PlayVoiceNode greetVoice && greetVoice.Value is TextValue greetClip &&
      greetClip.Text == "innkeeper_greet",
    "`@voice` compiles to its clip immediately before the line's node");
Check(greet.Statements[3] is AddBacklogNode greetBacklog && greetBacklog.Value is TextValue greetHistory &&
      greetHistory.Text == "Innkeeper: A warm room, three coins a night. Interested?",
    "a spoken line joins the backlog as `speaker: text`");
Check(greet.Statements[4] is TypeTextNode greetType && greetType.Target == "DialogLabel" &&
      greetType.Value is TextValue greetWords &&
      greetWords.Text == "A warm room, three coins a night. Interested?" &&
      greetType.Speed is NumberValue greetRate && Math.Abs(greetRate.Value - 40) < 0.0001,
    "a spoken line types into `DialogLabel` at the default 40 characters per second");
Check(greet.Choices.Count == 3 && greet.Choices[0].Text == "About that room again." &&
      greet.Choices[0].Target == "rent" && greet.Choices[2].Target == "browse",
    "`> text -> target` is one numbered choice that knows where it jumps");
Check(greet.Statements[5] is ShowChoiceNode greetChoice && greetChoice.Value is TextValue greetChoiceText &&
      greetChoiceText.Text == "About that room again." &&
      ReferenceEquals(greetChoice, greet.Choices[0].Statement),
    "a choice compiles to one `show choice` node, shown after the node's last line");
Check(greet.Choices.All(choice => choice.Gated && choice.GateText == "my RentedRoom is true") &&
      greet.Choices[0].Gate.Kind != ConditionKind.Unknown,
    "an `@if` above the choices gates every one of them through the ordinary condition grammar");

var rent = conversation.Find("rent");
Check(rent.Flags.Count == 1 && rent.Flags[0] == "RentedRoom",
    "`@flag RentedRoom` is recorded on the node that sets it");
Check(rent.Statements[0] is SetNode rentFlag && rentFlag.Target.Owner == "my" &&
      rentFlag.Target.Name == "RentedRoom" && rentFlag.Value is BooleanValue rentTrue && rentTrue.Value,
    "`@flag` compiles to `set my RentedRoom to true`, before the node's lines");
Check(!rent.Statements.Any(statement => statement is SetSpeakerNode),
    "a node that keeps the speaker compiles no second `set speaker`");
Check(!rent.Statements.Any(statement => statement is SetPortraitNode),
    "`@speaker` and `@portrait` carry across nodes instead of repeating at each one");
Check(rent.Statements.Any(statement => statement is PlayVoiceNode),
    "a changed `@voice` compiles a new clip for the node it changed in");
Check(rent.Lines[0].Speaker == "Innkeeper" &&
      rent.Lines[0].BacklogText == "Innkeeper: Third door on the left. Sleep well.",
    "the carried speaker still names the backlog line in the next node");
Check(rent.Jump == "end" && rent.EndsConversation && rent.CloseStatement != null &&
      ReferenceEquals(rent.Statements[rent.Statements.Count - 1], rent.CloseStatement),
    "`-> end` closes the conversation with `clear dialogue` as the node's last node");

var browse = conversation.Find("browse");
Check(browse.Lines.Count == 2 && !browse.Lines[0].Gated && browse.Lines[1].Gated &&
      browse.Lines[1].GateText == "my InnkeeperDisposition is higher than 2" &&
      browse.Lines[1].Gate.Kind != ConditionKind.Unknown,
    "`@if` gates the lines below it and leaves the lines above alone");
Check(browse.Lines[1].Statements.Any(statement => statement is TypeTextNode) &&
      browse.Lines[1].Statements.Any(statement => statement is AddBacklogNode),
    "a gated line still compiles its nodes, with the gate carried beside them for the runner");
Check(browse.Lines[1].BacklogText == "Innkeeper: Come back when you have the coin, friend.",
    "a gated line's history text is `speaker: text` like any other");

// `@label` and `@speed` belong to their node, `@speaker` and `@portrait` to the rest of the file.
var pacing = ParseDialog(
    "== slow ==\n" +
    "@label OtherLabel\n" +
    "@speed 0\n" +
    "Line one\n" +
    "Line two\n" +
    "\n" +
    "== normal ==\n" +
    "Line three\n", "Dialogue/Pacing.dialog");
Check(pacing.Name == "Pacing",
    "the conversation name drops the folder and the `.dialog` extension");
Check(pacing.Nodes[0].Lines[0].Label == "OtherLabel" &&
      pacing.Nodes[0].Lines[1].Statements.OfType<TypeTextNode>().First().Target == "OtherLabel",
    "`@label` applies to every line below it in the node");
Check(pacing.Nodes[0].Lines[0].Statements.OfType<TypeTextNode>().First().Speed is NumberValue slowRate &&
      slowRate.Value == 0 && pacing.Nodes[0].Lines[1].Speed == 0,
    "`@speed 0` means the whole line at once, and the typewriter node carries it");
Check(pacing.Nodes[1].Lines[0].Label == "DialogLabel" &&
      Math.Abs(pacing.Nodes[1].Lines[0].Speed - 40) < 0.0001,
    "`@label` and `@speed` reset at the next node");

// `@speaker` and `@portrait` alone clear what the file set, and quoted names lose their quotes.
var clearing = ParseDialog(
    "== a ==\n" +
    "@speaker \"Innkeeper\"\n" +
    "Hello there.\n" +
    "@speaker\n" +
    "@portrait PortraitBox innkeeper\n" +
    "Who goes there?\n" +
    "@portrait\n" +
    "Still there?\n");
var clearingLines = clearing.Entry.Lines;
Check(clearingLines[0].Speaker == "Innkeeper" && clearingLines[0].BacklogText == "Innkeeper: Hello there.",
    "a quoted `@speaker \"Innkeeper\"` keeps the name and drops the quotes");
Check(clearingLines[1].Statements[0] is SetSpeakerNode clearedSpeaker &&
      clearedSpeaker.Value is TextValue clearedName && clearedName.Text == "",
    "`@speaker` alone compiles `set speaker to \"\"` before the next line");
Check(clearingLines[1].BacklogText == "Who goes there?",
    $"a line with no speaker joins the backlog as the bare text (got \"{clearingLines[1].BacklogText}\")");
Check(clearingLines[2].Statements.Any(statement => statement is SetPortraitNode clearedPortrait &&
      clearedPortrait.Thing == "PortraitBox" && clearedPortrait.Sprite == ""),
    "`@portrait` alone clears the sprite but keeps the actor it was set on");

// A choice's own `if` is more specific than the `@if` block above it.
var gated = ParseDialog(
    "== a ==\n" +
    "@if my Gold is higher than 2\n" +
    "> Buy it. if my Gold is higher than 5 -> b\n" +
    "> Leave. -> end\n" +
    "\n" +
    "== b ==\n" +
    "Sold.\n");
Check(gated.Entry.Choices[0].GateText == "my Gold is higher than 5",
    "`> text if condition -> target` gates one choice without opening a block");
Check(gated.Entry.Choices[1].GateText == "my Gold is higher than 2" && gated.Entry.Choices[1].EndsConversation,
    "a choice without its own `if` takes the block's gate, and `-> end` is a legal target");

// Comments run to the end of the line, and blank lines are nothing at all.
var commented = ParseDialog("# a whole-line comment\n\n== a ==   # the only node\nHello. # said quietly\n# done\n");
Check(commented.Nodes.Count == 1 && commented.Nodes[0].Name == "a" &&
      commented.Nodes[0].Lines.Count == 1 && commented.Nodes[0].Lines[0].Text == "Hello.",
    "`#` starts a comment to the end of the line, and blank lines are ignored");

// ------------------------------------------------------------------
// Task 50 Part A: the friendly errors, each naming the file, line and node
// ------------------------------------------------------------------

ExpectDialogError("", "at least one node",
    "a file with no nodes is an error");
ExpectDialogError("== greet ==\nHello.\n== GREET ==\nHello again.\n", "two nodes called",
    "a duplicate node name is an error, ignoring case");
ExpectDialogError("== greet ==\n@emote happy\nHello.\n", "@emote",
    "an unknown tag is an error that names it");
ExpectDialogError("== greet ==\nHello.\n-> nowhere\n", "isn't a node",
    "a jump to a node that does not exist is an error");
ExpectDialogError("== greet ==\n> Yes please -> also-nowhere\n", "isn't a node",
    "a choice to a node that does not exist is an error");
ExpectDialogError("== greet ==\n> -> a\n\n== a ==\nHi.\n", "words to read",
    "a choice with no text is an error");
ExpectDialogError("== greet ==\n> Yes please\n", "->",
    "a choice without `-> target` is an error");
ExpectDialogError("== greet ==\n> Yes -> greet\n-> greet\n", "choices and a jump",
    "a node with both choices and a jump is an error, because the jump could never run");
ExpectDialogError("== greet ==\n@speed fast\nHello.\n", "characters per second",
    "`@speed` that is not a number is an error");
ExpectDialogError("== greet ==\n@speed -1\nHello.\n", "negative",
    "a negative `@speed` is an error");
ExpectDialogError("== greet ==\n@flag\nHello.\n", "story flag",
    "`@flag` with no name is an error");
ExpectDialogError("== greet ==\n@portrait PortraitBox\nHello.\n", "portrait actor and the sprite",
    "`@portrait` with the wrong number of parts is an error");
ExpectDialogError("Hello.\n== greet ==\nHi.\n", "before any node",
    "a line before the first node is an error");
ExpectDialogError("-> greet\n== greet ==\nHi.\n", "belongs inside a node",
    "a jump outside a node is an error");
ExpectDialogError("== greet! ==\nHi.\n", "node names use letters",
    "a node name with punctuation is an error");
ExpectDialogError("== greet\nHi.\n", "a node starts with",
    "a node header missing its closing `==` is an error");
ExpectDialogError("== greet ==\n@if\nHi.\n", "needs a condition",
    "`@if` with no condition is an error");
ExpectDialogError("== greet ==\n@if +\nHi.\n", "don't know the condition",
    "an `@if` whose condition does not parse is an error");
ExpectDialogError("== greet ==\n@label Dialog Label\nHi.\n", "one actor name",
    "`@label` with two words is an error");

try
{
    new DialogueFileParser().Parse("== greet ==\n@emote sad\nHello.\n", "Innkeeper.dialog");
    failed++;
    Console.WriteLine("FAIL  a dialogue error names the file, the line and the node (no error was thrown)");
}
catch (DialogueParseException e)
{
    Check(e.Message.StartsWith("Innkeeper.dialog line 2 (node greet):", StringComparison.Ordinal),
        $"a dialogue error names the file, the line and the node -> {e.Message}");
}

// ------------------------------------------------------------------
// Task 50 Part A: what a dialogue file is not
// ------------------------------------------------------------------

var notWords = ParseDialog("== a ==\nset my Gold to 5\n");
Check(notWords.Entry.Lines.Count == 1 &&
      notWords.Entry.Lines[0].Text == "set my Gold to 5" &&
      notWords.Entry.Statements.Count == 2,
    "an event word written in a `.dialog` file is just spoken text — dialogue files carry no words of their own");

// ------------------------------------------------------------------
// Task 50 Part D: reachability, jump circles and the gate variables
// ------------------------------------------------------------------

var cleanAudit = ParseDialog("== a ==\n> Stay. -> a\n> Leave. -> end\n");
Check(DialogueAudit.Warnings(cleanAudit).Count == 0,
    "a conversation whose nodes all lead somewhere audits clean");

var leftoverAudit = ParseDialog("== a ==\nHello.\n-> end\n\n== leftover ==\nNobody comes here.\n-> end\n");
List<string> leftoverWarnings = DialogueAudit.Warnings(leftoverAudit);
Check(leftoverWarnings.Count == 1 && leftoverWarnings[0].Contains("leftover"),
    $"an unreachable node warns by name instead of failing the load -> {string.Join(" | ", leftoverWarnings)}");
Check(DialogueAudit.Unreachable(leftoverAudit).Count == 1 &&
      DialogueAudit.Unreachable(leftoverAudit)[0].Name == "leftover",
    "the audit names the nodes no path reaches, so an editor can point at them");

var circleAudit = ParseDialog("== a ==\n-> b\n\n== b ==\n-> a\n");
List<string> circleWarnings = DialogueAudit.Warnings(circleAudit);
Check(circleWarnings.Count == 1 && circleWarnings[0].Contains("a -> b -> a"),
    $"a jump-only circle is warned about once at load, as the loop it is -> {string.Join(" | ", circleWarnings)}");
Check(DialogueAudit.Warnings(ParseDialog("== a ==\n-> b\n\n== b ==\nLast words.\n-> end\n")).Count == 0,
    "a jump chain that ends at `end` is not a circle");
Check(DialogueAudit.JumpCycles(ParseDialog("== a ==\n> Back. -> a\n> Leave. -> end\n")).Count == 0,
    "a choice back to a node already seen is a conversation loop, not a jump circle");

var gateAudit = ParseDialog(
    "== a ==\n" +
    "@if my RentedRoom is true\n" +
    "The room is yours.\n" +
    "> Pay. if my Gold is higher than 2 -> end\n");
List<string> gateNames = DialogueAudit.GateVariables(gateAudit);
Check(gateNames.Count == 2 && gateNames.Contains("RentedRoom") && gateNames.Contains("Gold"),
    $"the audit reads which `my` values a conversation's gates ask about -> {string.Join(", ", gateNames)}");
List<string> unknownGates = DialogueAudit.UnknownGateVariables(gateAudit, new[] { "RentedRoom" });
Check(unknownGates.Count == 1 && unknownGates[0] == "Gold",
    $"a gate over a `my` value nothing sets is the one reported, like a typo'd word -> {string.Join(", ", unknownGates)}");
Check(DialogueAudit.GateVariables(ParseDialog("== a ==\n@if me is on ground\nJumping is easy.\n")).Count == 0,
    "a gate that is not about a `my` value is not a variable the audit can check");

// The load surfaces those warnings beside the file they came from, and still plays the tree.
string auditFolder = Path.Combine(Path.GetTempPath(), "event-manager-dialog-audit-" + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(auditFolder);
    File.WriteAllText(Path.Combine(auditFolder, "Orphan.dialog"),
        "== a ==\nHello.\n-> end\n\n== leftover ==\nNobody.\n-> end\n");
    File.WriteAllText(Path.Combine(auditFolder, "Neat.dialog"), "== only ==\nHello.\n-> end\n");
    var auditLibrary = new DialogueLibrary();
    List<string> loadWarnings = auditLibrary.Load(auditFolder);
    Check(loadWarnings.Count == 1 && loadWarnings[0].Contains("Orphan") &&
          loadWarnings[0].Contains("leftover"),
        $"a load reports an unreachable node once, naming the file -> {string.Join(" | ", loadWarnings)}");
    Check(auditLibrary.Find("Orphan") != null && auditLibrary.Find("Neat") != null &&
          auditLibrary.ErrorFor("Orphan").Length == 0,
        "a conversation with only audit warnings still loads and can be talked to");
}
finally
{
    if (Directory.Exists(auditFolder))
        Directory.Delete(auditFolder, true);
}

// An `@if` that cannot parse is an error naming the file, the line and the node.
try
{
    new DialogueFileParser().Parse("== greet ==\nHello.\n@if +\nHi.\n", "Innkeeper.dialog");
    failed++;
    Console.WriteLine("FAIL  an `@if` that cannot parse names the file, the line and the node (no error was thrown)");
}
catch (DialogueParseException e)
{
    Check(e.Message.StartsWith("Innkeeper.dialog line 3 (node greet): ", StringComparison.Ordinal) &&
          e.Message.Contains("condition", StringComparison.Ordinal) &&
          e.Message.Contains("@if my RentedRoom is true", StringComparison.Ordinal),
        $"an `@if` that cannot parse names the file, the line and the node -> {e.Message}");
}

// ------------------------------------------------------------------
// Task 50 Part D: the docs audit over the tag set, and the shipped files
// ------------------------------------------------------------------

string dialogueReferencePath = Path.Combine("..", "..", "keywords.html");
string dialogueReferenceHtml = File.Exists(dialogueReferencePath) ? File.ReadAllText(dialogueReferencePath) : "";
string dialogueReferenceText = System.Net.WebUtility.HtmlDecode(dialogueReferenceHtml);
var missingTagRows = new List<string>();
foreach (DialogueTag tag in DialogueTags.All)
{
    if (!dialogueReferenceText.Contains("@" + DialogueTags.Name(tag), StringComparison.Ordinal))
        missingTagRows.Add("@" + DialogueTags.Name(tag));
}
Check(missingTagRows.Count == 0,
    $"every tag in the closed set has a row in the dialogue-file section of keywords.html -> {string.Join(", ", missingTagRows)}");

var tagExampleSpans = new System.Text.RegularExpressions.Regex(
    "<span class=\"tag-example\">(.*?)</span>",
    System.Text.RegularExpressions.RegexOptions.Singleline);
var documentedTags = new List<string>();
foreach (System.Text.RegularExpressions.Match span in tagExampleSpans.Matches(dialogueReferenceHtml))
{
    string sample = System.Net.WebUtility.HtmlDecode(span.Groups[1].Value).Trim();
    if (sample.Length > 0 && !documentedTags.Contains(sample))
        documentedTags.Add(sample);
}
Check(documentedTags.Count == DialogueTags.All.Length,
    $"the reference prints one example per tag ({documentedTags.Count} of {DialogueTags.All.Length})");
var brokenTagExamples = new List<string>();
foreach (string sample in documentedTags)
{
    try
    {
        new DialogueFileParser().Parse("== a ==\n" + sample + "\nHello.\n", "Docs.dialog");
    }
    catch (DialogueParseException e)
    {
        brokenTagExamples.Add(sample + " -> " + e.Message);
    }
}
foreach (string broken in brokenTagExamples)
    Console.WriteLine("  BROKEN TAG EXAMPLE: " + broken);
Check(brokenTagExamples.Count == 0,
    "every tag example keywords.html prints is a tag the dialogue parser accepts");

string shippedGameFilesFolder = Path.Combine(Path.GetDirectoryName(FindUpward("DESIGN.md"))!,
    "EventManager", "EventManager", "Source", "Game", "GameFiles");
List<DialogueFileResult> shippedDialogs = DialogueFiles.LoadAll(shippedGameFilesFolder);
var shippedDialogErrors = new List<string>();
foreach (DialogueFileResult shipped in shippedDialogs)
{
    if (!string.IsNullOrEmpty(shipped.Error))
        shippedDialogErrors.Add($"{shipped.Name}: {shipped.Error}");
}
foreach (string error in shippedDialogErrors)
    Console.WriteLine("  SHIPPED DIALOG: " + error);
Check(shippedDialogErrors.Count == 0,
    $"every shipped GameFiles .dialog file parses, compiles and validates ({shippedDialogs.Count} conversation(s))");

// What the shipped sheets actually set, so a gate over a `my` value nothing writes is caught the
// way a typo'd word is: a flag a conversation sets counts, and so does any `set my … to …`.
var setMyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
foreach (string sheetPath in Directory.GetFiles(shippedGameFilesFolder, "*.events", SearchOption.AllDirectories))
{
    foreach (string line in File.ReadAllLines(sheetPath))
    {
        int at = line.IndexOf("set my ", StringComparison.Ordinal);
        if (at < 0)
            continue;
        string rest = line.Substring(at + "set my ".Length).Trim();
        int to = rest.LastIndexOf(" to ", StringComparison.Ordinal);
        if (to > 0)
            setMyNames.Add(rest.Substring(0, to).Trim());
    }
}
foreach (DialogueFileResult shipped in shippedDialogs)
{
    if (shipped.Program == null)
        continue;
    foreach (DialogueNodeDef shippedNode in shipped.Program.Nodes)
        foreach (string flag in shippedNode.Flags)
            setMyNames.Add(flag);
}
var unknownShippedGates = new List<string>();
var shippedAuditWarnings = new List<string>();
foreach (DialogueFileResult shipped in shippedDialogs)
{
    if (shipped.Program == null)
        continue;
    foreach (string note in DialogueAudit.Warnings(shipped.Program))
        shippedAuditWarnings.Add(shipped.Name + ": " + note);
    foreach (string name in DialogueAudit.UnknownGateVariables(shipped.Program, setMyNames))
        unknownShippedGates.Add($"{shipped.Name}: my {name}");
}
foreach (string warning in shippedAuditWarnings)
    Console.WriteLine("  SHIPPED AUDIT: " + warning);
foreach (string gate in unknownShippedGates)
    Console.WriteLine("  UNSET GATE: " + gate);
Check(shippedAuditWarnings.Count == 0,
    "no shipped conversation has an unreachable node or a jump circle");
Check(unknownShippedGates.Count == 0,
    $"no shipped conversation gates on a `my` value no shipped sheet ever sets -> {string.Join(", ", unknownShippedGates)}");
    }
}
