using Game;
using System.Text;
using System.Text.Json;

// The deep word audit against the keyword reference.
partial class Program
{
    static void RunWordAuditTests()
    {
// ------------------------------------------------------------------
// Task 29 Part F: the word audit — the keyword reference and the language must agree
// ------------------------------------------------------------------

// `keywords.html` is the reference a game author reads, so both directions are checked: every
// word the editor offers (WordRegistry) has its example in the reference, and every example the
// reference prints is something the parser actually accepts.
string referencePath = Path.Combine("..", "..", "keywords.html");
Check(File.Exists(referencePath), "the keyword reference sits at the repo root");
string referenceHtml = File.Exists(referencePath) ? File.ReadAllText(referencePath) : "";
string referenceText = System.Net.WebUtility.HtmlDecode(referenceHtml);

var exampleSpans = new System.Text.RegularExpressions.Regex(
    "<span class=\"example\">(.*?)</span>",
    System.Text.RegularExpressions.RegexOptions.Singleline);
var documentedExamples = new List<string>();
foreach (System.Text.RegularExpressions.Match span in exampleSpans.Matches(referenceHtml))
{
    string sample = System.Net.WebUtility.HtmlDecode(span.Groups[1].Value).Trim();
    if (sample.Length > 0 && !documentedExamples.Contains(sample))
        documentedExamples.Add(sample);
}
Check(documentedExamples.Count > 200,
    "the keyword reference prints a sample for each word it documents");

// Shapes are compared with the markup stripped, because a documented shape is spread over several
// `<span>` pieces (`when me sees <thing> by <dist>`) while the registry stores it as one string.
// Tags go first and decoding second: `&lt;thing&gt;` is a placeholder in the text, not markup, so
// decoding before stripping would delete every `<thing>` with the tags. Block-level tags become a
// space (so two cells never run together) but inline ones vanish, because a row's own spaces are
// already in the text — `when buff "` + `<name>` + `" starts` must read back with no gaps.
string shapeHtml = System.Text.RegularExpressions.Regex.Replace(
    referenceHtml,
    "<(br|/td|/tr|/th|/p|/h2|/h3|/div|/section|/li)[^>]*>",
    " ",
    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
string referenceShapes = System.Net.WebUtility.HtmlDecode(
    System.Text.RegularExpressions.Regex.Replace(shapeHtml, "<[^>]+>", ""));
referenceShapes = System.Text.RegularExpressions.Regex.Replace(referenceShapes, "\\s+", " ");
var undocumented = new List<string>();
foreach (WordEntry entry in WordRegistry.All)
    if (!referenceShapes.Contains(entry.Word))
        undocumented.Add(entry.Word);
// The reference stopped growing while the registry kept going, so the words it has no row for are
// pinned in `Tests/keyword-gaps.txt` rather than ignored: a new undocumented word fails the test,
// and a pinned gap that has since been documented fails it too, so the list only shrinks.
string gapPath = Path.Combine("Tests", "keyword-gaps.txt");
Check(File.Exists(gapPath), "the pinned keyword-gap list sits next to the tests");
var knownGaps = new List<string>();
if (File.Exists(gapPath))
{
    foreach (string gapLine in File.ReadAllLines(gapPath))
    {
        string trimmed = gapLine.Trim();
        if (trimmed.Length > 0 && !trimmed.StartsWith("#", StringComparison.Ordinal))
            knownGaps.Add(trimmed);
    }
}
var newGaps = new List<string>();
foreach (string shape in undocumented)
    if (!knownGaps.Contains(shape))
        newGaps.Add(shape);
var closedGaps = new List<string>();
foreach (string shape in knownGaps)
    if (!undocumented.Contains(shape))
        closedGaps.Add(shape);
foreach (string missing in newGaps)
    Console.WriteLine("  UNDOCUMENTED: " + missing);
Check(newGaps.Count == 0,
    "a word the editor offers cannot be missing from keywords.html without joining the pinned list");
Check(closedGaps.Count == 0,
    "the pinned keyword-gap list carries no stale line: documenting a word means deleting its row");
Check(undocumented.Count == knownGaps.Count,
    "the pinned list is exactly the current documentation backlog");

// An example is read as what its row is: a `when` line is a whole trigger with a body under it,
// anything else is one body line (a condition or an action), or a value when it only makes sense
// after `set X to`. A sample that contains a placeholder or an ellipsis is a shape, not a sample,
// so it is counted separately instead of being parsed.
bool DocumentedLineParses(string sample)
{
    // `bind` is sugar that expands into its own event, so it stands on its own top level line
    // instead of sitting in a body.
    if (sample.StartsWith("bind ", StringComparison.Ordinal))
    {
        try
        {
            parser.Parse(sample);
            return true;
        }
        catch (ParseException)
        {
            return false;
        }
        catch (LexException)
        {
            return false;
        }
    }
    if (sample.StartsWith("when ", StringComparison.Ordinal))
    {
        try
        {
            parser.Parse(sample + "\n  print \"audit\"");
            return true;
        }
        catch (ParseException)
        {
            return false;
        }
        catch (LexException)
        {
            return false;
        }
    }

    try
    {
        var lineProgram = parser.Parse("when game starts\n  " + sample);
        if (lineProgram.Events.Count == 1 && lineProgram.Events[0].Body.Count == 1)
            return true;
    }
    catch (ParseException)
    {
    }
    catch (LexException)
    {
    }

    try
    {
        parser.Parse("when game starts\n  set AuditProbe to " + sample);
        return true;
    }
    catch (ParseException)
    {
        return false;
    }
    catch (LexException)
    {
        return false;
    }
}

// `otherwise` opens the block under the condition line above it, so it is the one sample that
// cannot be read on its own.
var contextOnly = new[] { "otherwise", "else" };

var shapeExamples = new List<string>();
var unparsedExamples = new List<string>();
foreach (string sample in documentedExamples)
{
    if (sample.Contains('<') || sample.Contains('…') || sample.Contains('\n'))
    {
        shapeExamples.Add(sample);
        continue;
    }
    if (Array.IndexOf(contextOnly, sample) >= 0)
        continue;
    if (!DocumentedLineParses(sample))
        unparsedExamples.Add(sample);
}
foreach (string broken in unparsedExamples.Take(12))
    Console.WriteLine("  UNPARSED: " + broken);
Check(unparsedExamples.Count == 0,
    "every example keywords.html prints is a line the parser accepts");
Check(shapeExamples.Count <= 6,
    "only the handful of shape rows (a placeholder inside the example) skip the parse check");

// The words this task added have to be in both places, not just in one.
string[] task29Words =
{
    "select all Marine", "selection count is 2", "selection is all units",
    "my selected kind is Marine", "selected units goto there", "queue has room",
    "when selection changes", "when me is selected", "me is selected",
};
var task29Missing = new List<string>();
foreach (string sample in task29Words)
{
    bool registered = false;
    foreach (WordEntry entry in WordRegistry.All)
        if (entry.Example == sample)
            registered = true;
    if (!registered)
        task29Missing.Add("registry: " + sample);
    if (!referenceText.Contains(sample))
        task29Missing.Add("keywords.html: " + sample);
}
foreach (string missing in task29Missing)
    Console.WriteLine("  MISSING: " + missing);
Check(task29Missing.Count == 0,
    "every word Task 29 added is in the registry and in the keyword reference");

// Task 30 Part A - the save file's format and location.
var saveProject = Path.Combine(Path.GetTempPath(), "event-manager-save-" + Guid.NewGuid().ToString("N"));
try
{
    Check(SaveFile.DefaultSlot == "default" && SaveFile.SchemaVersion == 1,
        "a save has a default slot and schema version 1");
    CheckStrings(Path.Combine(saveProject, "Saves", "slot1.json"),
        SaveFile.PathFor(saveProject, "slot1"),
        "a named slot lives under the project's Saves folder");
    CheckStrings(Path.Combine(saveProject, "Saves", "default.json"),
        SaveFile.PathFor(saveProject, " "),
        "a blank slot name falls back to the default slot");
    string escapedSlot = SaveFile.PathFor(saveProject, "../slot1");
    Check(escapedSlot.StartsWith(Path.Combine(saveProject, "Saves") + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
          !escapedSlot.Contains("..", StringComparison.Ordinal),
        "a slot name cannot escape the save folder");

    var save = new SaveData();
    save.Scene.Name = "Level1";
    save.Scene.Additive.Add("HUD");
    save.Scene.LevelName = "Level1";
    save.Scene.LevelNumber = 2;
    save.Globals.Add(SaveVariable.FromBox("Score", ValueBox.OfNumber(42)));
    save.Globals.Add(SaveVariable.FromBox("Title", ValueBox.OfText("Welcome back")));
    save.Globals.Add(SaveVariable.FromBox("HasKey", ValueBox.OfBoolean(true)));
    save.Globals.Add(SaveVariable.FromBox("NeverSet", new ValueBox()));

    var savedPlayer = new SaveActor
    {
        Source = "Player",
        Actor = "Player",
        Player = 1,
        Physics = true,
        Active = true,
        State = "playing",
        SpawnedFrom = "Hero",
    };
    savedPlayer.Transform.Position.X = 120;
    savedPlayer.Transform.Position.Y = 35;
    savedPlayer.Transform.Position.Z = -40;
    savedPlayer.Transform.Orientation.Y = 0.5;
    savedPlayer.Transform.Orientation.W = 0.8660254;
    savedPlayer.Transform.Scale.X = 2;
    savedPlayer.Variables.Add(SaveVariable.FromBox("Health", ValueBox.OfNumber(75)));
    savedPlayer.Bag.Add(new SaveBagEntry { Thing = "Sword", Count = 2 });
    savedPlayer.Equipped.Add("Ring");
    save.Actors.Add(savedPlayer);

    var savedSpawn = new SaveSpawned { Kind = "prefab", Source = "Hero", Name = "Hero 2", Parent = "Level" };
    savedSpawn.Transform.Position.X = 10;
    save.Spawned.Add(savedSpawn);
    save.Rng.Seed = 1234;

    SaveFile.Write(saveProject, "slot1", save);
    Check(File.Exists(SaveFile.PathFor(saveProject, "slot1")) && SaveFile.Exists(saveProject, "slot1"),
        "writing a save creates the Saves folder and the slot file");
    string savedJson = File.ReadAllText(SaveFile.PathFor(saveProject, "slot1"));
    Check(savedJson.Contains("\"format\": \"event-manager-save\"", StringComparison.Ordinal) &&
          savedJson.Contains("\"version\": 1", StringComparison.Ordinal),
        "the file carries the format marker and schema version");

    SaveFileResult loadedSave = SaveFile.TryRead(saveProject, "slot1");
    Check(loadedSave.Status == SaveFileStatus.Ok && loadedSave.Loaded && loadedSave.Data != null &&
          loadedSave.Data.Version == 1,
        "a written save reads back cleanly");
    SaveData loadedData = loadedSave.Data;
    Check(loadedData.Scene.Name == "Level1" && loadedData.Scene.Additive.Count == 1 &&
          loadedData.Scene.Additive[0] == "HUD" && loadedData.Scene.LevelName == "Level1" &&
          loadedData.Scene.LevelNumber == 2,
        "scene name, additive scenes and level round-trip");
    Check(loadedData.Globals.Count == 4 &&
          loadedData.Globals[0].Name == "Score" &&
          Math.Abs(loadedData.Globals[0].ToBox().AsNumber() - 42) < 0.000001 &&
          loadedData.Globals[1].ToBox().AsText() == "Welcome back" &&
          loadedData.Globals[2].ToBox().AsBoolean() &&
          loadedData.Globals[3].ToBox().IsNone(),
        "globals round-trip as numbers, text, booleans and never-set values");
    SaveActor loadedPlayer = loadedData.Actors.Count == 1 ? loadedData.Actors[0] : null;
    Check(loadedPlayer != null && loadedPlayer.Source == "Player" && loadedPlayer.Actor == "Player" &&
          loadedPlayer.Player == 1 && loadedPlayer.Physics && loadedPlayer.Active &&
          loadedPlayer.State == "playing" && loadedPlayer.SpawnedFrom == "Hero",
        "a sheet's source, actor, player, physics, active state and state round-trip");
    Check(loadedPlayer != null &&
          Math.Abs(loadedPlayer.Transform.Position.X - 120) < 0.000001 &&
          Math.Abs(loadedPlayer.Transform.Position.Z + 40) < 0.000001 &&
          Math.Abs(loadedPlayer.Transform.Scale.X - 2) < 0.000001 &&
          Math.Abs(loadedPlayer.Transform.Orientation.W - 0.8660254) < 0.000001,
        "position, orientation and scale round-trip");
    Check(loadedPlayer != null && loadedPlayer.Variables.Count == 1 &&
          loadedPlayer.Variables[0].Name == "Health" &&
          Math.Abs(loadedPlayer.Variables[0].ToBox().AsNumber() - 75) < 0.000001 &&
          loadedPlayer.Bag.Count == 1 && loadedPlayer.Bag[0].Thing == "Sword" &&
          loadedPlayer.Bag[0].Count == 2 && loadedPlayer.Equipped.Count == 1 &&
          loadedPlayer.Equipped[0] == "Ring",
        "per-object variables, bag stacks and equipment round-trip");
    Check(loadedData.Spawned.Count == 1 && loadedData.Spawned[0].Kind == "prefab" &&
          loadedData.Spawned[0].Name == "Hero 2" && loadedData.Spawned[0].Parent == "Level" &&
          loadedData.Rng.Seed == 1234,
        "spawned records and the RNG seed round-trip");

    SaveFileResult missingSave = SaveFile.TryRead(saveProject, "missing");
    Check(missingSave.Status == SaveFileStatus.Missing && !missingSave.Loaded &&
          missingSave.Message.Contains("no save file", StringComparison.OrdinalIgnoreCase),
        "a missing slot is a quiet missing status with a friendly message");

    File.WriteAllText(SaveFile.PathFor(saveProject, "broken"), "{ this is not json");
    SaveFileResult brokenSave = SaveFile.TryRead(saveProject, "broken");
    Check(brokenSave.Status == SaveFileStatus.Corrupt && !brokenSave.Loaded &&
          brokenSave.Message.Contains("damaged", StringComparison.OrdinalIgnoreCase),
        "a damaged file is a corrupt status, not an exception");

    File.WriteAllText(SaveFile.PathFor(saveProject, "noformat"),
        "{\"version\":1,\"globals\":[]}");
    SaveFileResult noFormatSave = SaveFile.TryRead(saveProject, "noformat");
    Check(noFormatSave.Status == SaveFileStatus.Corrupt && !noFormatSave.Loaded,
        "a JSON file without the save format marker is not half-loaded");

    File.WriteAllText(SaveFile.PathFor(saveProject, "noversion"),
        "{\"format\":\"event-manager-save\",\"globals\":[]}");
    SaveFileResult noVersionSave = SaveFile.TryRead(saveProject, "noversion");
    Check(noVersionSave.Status == SaveFileStatus.Corrupt && !noVersionSave.Loaded,
        "a save without a schema version is damaged, not guessed");

    File.WriteAllText(SaveFile.PathFor(saveProject, "newer"),
        "{\"format\":\"event-manager-save\",\"version\":99,\"globals\":[]}");
    SaveFileResult newerSave = SaveFile.TryRead(saveProject, "newer");
    Check(newerSave.Status == SaveFileStatus.NewerVersion && newerSave.Data == null &&
          newerSave.Message.Contains("newer", StringComparison.OrdinalIgnoreCase),
        "a newer schema is refused without touching the running game");

    File.WriteAllText(SaveFile.PathFor(saveProject, "older"),
        "{\"format\":\"event-manager-save\",\"version\":0,\"globals\":[{\"name\":\"Old\",\"kind\":\"number\",\"number\":7}]}");
    SaveFileResult olderSave = SaveFile.TryRead(saveProject, "older");
    Check(olderSave.Status == SaveFileStatus.OlderVersion && olderSave.Loaded && olderSave.HasWarning &&
          olderSave.Data.Globals[0].ToBox().AsNumber() == 7 &&
          olderSave.Message.Contains("older", StringComparison.OrdinalIgnoreCase),
        "an older schema loads with a warning");

    File.WriteAllText(SaveFile.PathFor(saveProject, "header"),
        "{\"format\":\"event-manager-save\",\"version\":1}");
    SaveFileResult headerOnly = SaveFile.TryRead(saveProject, "header");
    Check(headerOnly.Status == SaveFileStatus.Ok && headerOnly.Data.Scene != null &&
          headerOnly.Data.Globals != null && headerOnly.Data.Actors != null &&
          headerOnly.Data.Spawned != null && headerOnly.Data.Rng != null,
        "a save with only the header gets empty sections");

    SaveFile.Write(saveProject, "slot2", new SaveData());
    Check(SaveFile.Exists(saveProject, "slot1") && SaveFile.Exists(saveProject, "slot2"),
        "two slots keep their own files");
    Check(SaveFile.Delete(saveProject, "slot1") && !SaveFile.Exists(saveProject, "slot1"),
        "delete save removes one slot");
    Check(!SaveFile.Delete(saveProject, "slot1"),
        "deleting a missing slot reports that nothing was deleted");
}
finally
{
    if (Directory.Exists(saveProject))
        Directory.Delete(saveProject, true);
}

// Task 30 Part B - every global, the scene and the level a save restores.
{
    var saveSource = new EventRuntime();
    saveSource.Levels.SetOrder(new[] { "Level1", "Level2", "Level3" });
    saveSource.SceneStarted("Level2");
    saveSource.Tick(12.5);
    saveSource.Variables.SetGlobal("Score", ValueBox.OfNumber(42));
    saveSource.Variables.SetGlobal("Title", ValueBox.OfText("Run 2"));
    saveSource.Variables.SetGlobal("HasKey", ValueBox.OfBoolean(true));

    var knownScene = new SaveScene { Name = "Level2" };
    knownScene.Additive.Add("HUD");
    knownScene.Additive.Add("hud");     // same overlay, different case
    knownScene.Additive.Add("Level2");  // the level is not its own overlay
    knownScene.Additive.Add(" ");       // nothing at all

    SaveData snapshot = SaveSnapshot.Capture(saveSource, knownScene);
    Check(snapshot.Scene.Name == "Level2" && snapshot.Scene.Additive.Count == 1 &&
          snapshot.Scene.Additive[0] == "HUD",
        "an overlay is saved once and the level is never listed as its own overlay");
    Check(snapshot.Scene.LevelName == "Level2" && snapshot.Scene.LevelNumber == 2,
        "a snapshot records the run's level name and number");
    Check(snapshot.Actors.Count == 0 && snapshot.Spawned.Count == 0,
        "Part B saves no actors or spawned records (those are Parts C and D)");

    SaveVariable FindSaved(string name)
    {
        foreach (SaveVariable variable in snapshot.Globals)
            if (variable.Name == name)
                return variable;
        return null;
    }

    var sourceNames = new List<string>(saveSource.Variables.GlobalNames);
    SaveVariable savedScore = FindSaved("Score");
    SaveVariable savedTitle = FindSaved("Title");
    SaveVariable savedKey = FindSaved("HasKey");
    SaveVariable savedTime = FindSaved("Time Elapsed");
    Check(snapshot.Globals.Count == sourceNames.Count &&
          savedScore != null && savedScore.Kind == "number" && savedScore.ToBox().AsNumber() == 42 &&
          savedTitle != null && savedTitle.Kind == "text" && savedTitle.ToBox().AsText() == "Run 2" &&
          savedKey != null && savedKey.Kind == "boolean" && savedKey.ToBox().AsBoolean() &&
          savedTime != null && Math.Abs(savedTime.ToBox().AsNumber() - 12.5) < 0.000001,
        "every global is saved with its kind, including the level's clock");

    var firstWriter = new EventRuntime();
    firstWriter.Variables.SetGlobal("Zebra", ValueBox.OfNumber(1));
    firstWriter.Variables.SetGlobal("Apple", ValueBox.OfNumber(2));
    var secondWriter = new EventRuntime();
    secondWriter.Variables.SetGlobal("Apple", ValueBox.OfNumber(2));
    secondWriter.Variables.SetGlobal("Zebra", ValueBox.OfNumber(1));
    List<SaveVariable> partBFirstOrder = SaveSnapshot.CaptureGlobals(firstWriter.Variables);
    List<SaveVariable> partBSecondOrder = SaveSnapshot.CaptureGlobals(secondWriter.Variables);
    Check(partBFirstOrder.Count == 2 && partBSecondOrder.Count == 2 &&
          partBFirstOrder[0].Name == "Apple" && partBFirstOrder[1].Name == "Zebra" &&
          partBSecondOrder[0].Name == "Apple" && partBSecondOrder[1].Name == "Zebra",
        "globals are saved in a stable order, not the order they were written");

    saveSource.Variables.WipeGlobals();
    SaveScene fallbackScene = SaveSnapshot.CaptureScene(saveSource, "Level2", null);
    Check(fallbackScene.LevelName == "Level2" && fallbackScene.LevelNumber == 2,
        "the level order still answers when the level globals were wiped");

    var target = new EventRuntime();
    target.Variables.SetGlobal("Stale", ValueBox.OfNumber(99));
    var loadedScenes = new List<string>();
    var addedScenes = new List<string>();
    var loadWarnings = new List<string>();
    bool globalsAtSceneLoad = true;
    bool partBLoaded = SaveSnapshot.Load(target, snapshot,
        name =>
        {
            globalsAtSceneLoad = target.Variables.HasGlobal("Score");
            loadedScenes.Add(name);
            return true;
        },
        name => addedScenes.Add(name),
        message => loadWarnings.Add(message));
    Check(partBLoaded && loadedScenes.Count == 1 && loadedScenes[0] == "Level2" &&
          addedScenes.Count == 1 && addedScenes[0] == "HUD" && loadWarnings.Count == 0,
        "a load reloads the saved level and then its overlays");
    Check(!globalsAtSceneLoad,
        "the globals are written after the scene reload, not before it");
    Check(target.Variables.GetGlobal("Score").AsNumber() == 42 &&
          target.Variables.GetGlobal("Title").AsText() == "Run 2" &&
          target.Variables.GetGlobal("HasKey").AsBoolean(),
        "a load puts every saved global back with its kind");
    Check(!target.Variables.HasGlobal("Stale"),
        "a load replaces the globals instead of merging them");
    Check(target.Levels.Current == "Level2" && target.Levels.Number == 2 &&
          target.Variables.GetGlobal("LevelName").AsText() == "Level2" &&
          target.Variables.GetGlobal("LevelNumber").AsNumber() == 2,
        "a load puts the level name and number back");
    target.Tick(1);
    Check(Math.Abs(target.Variables.GetGlobal("Time Elapsed").AsNumber() - 13.5) < 0.000001,
        "time elapsed keeps counting from where the save left it");

    var untouched = new EventRuntime();
    untouched.Variables.SetGlobal("Score", ValueBox.OfNumber(5));
    var refusedWarnings = new List<string>();
    bool refused = SaveSnapshot.Load(untouched, snapshot, name => false, null,
        message => refusedWarnings.Add(message));
    Check(!refused && untouched.Variables.GetGlobal("Score").AsNumber() == 5 &&
          refusedWarnings.Count == 1 &&
          refusedWarnings[0].Contains("Level2", StringComparison.Ordinal),
        "a save whose level is missing is refused without touching the running game");

    var overlayOnly = new EventRuntime();
    var overlayWarnings = new List<string>();
    bool overlayLoaded = SaveSnapshot.Load(overlayOnly, snapshot, name => true, null,
        message => overlayWarnings.Add(message));
    Check(overlayLoaded && overlayWarnings.Count == 1 &&
          overlayOnly.Variables.GetGlobal("Score").AsNumber() == 42,
        "a missing overlay path warns but still restores the level and its globals");

    var authoritative = new SaveData();
    authoritative.Scene.Name = "Level3";
    authoritative.Scene.LevelName = "Level3";
    authoritative.Scene.LevelNumber = 3;
    authoritative.Globals.Add(SaveVariable.FromBox("LevelName", ValueBox.OfText("Level1")));
    authoritative.Globals.Add(SaveVariable.FromBox("LevelNumber", ValueBox.OfNumber(1)));
    var authoritativeTarget = new EventRuntime();
    SaveSnapshot.RestoreGlobals(authoritativeTarget, authoritative);
    Check(authoritativeTarget.Levels.Current == "Level3" && authoritativeTarget.Levels.Number == 3 &&
          authoritativeTarget.Variables.GetGlobal("LevelName").AsText() == "Level3" &&
          authoritativeTarget.Variables.GetGlobal("LevelNumber").AsNumber() == 3,
        "the scene section is the level's record of truth when a global disagrees");

    bool sceneAsked = false;
    var headerTarget = new EventRuntime();
    var headerData = new SaveData();
    headerData.Globals.Add(SaveVariable.FromBox("Score", ValueBox.OfNumber(7)));
    bool headerLoaded = SaveSnapshot.Load(headerTarget, headerData, name =>
    {
        sceneAsked = true;
        return true;
    });
    Check(headerLoaded && !sceneAsked &&
          headerTarget.Variables.GetGlobal("Score").AsNumber() == 7,
        "a save with no scene name still restores its globals in place");

    string partBProject = Path.Combine(Path.GetTempPath(), "event-manager-save-b-" + Guid.NewGuid().ToString("N"));
    try
    {
        SaveFile.Write(partBProject, "slot1", snapshot);
        SaveFileResult readBack = SaveFile.TryRead(partBProject, "slot1");
        var fileTarget = new EventRuntime();
        bool fileLoaded = SaveSnapshot.Load(fileTarget, readBack.Data, name => name == "Level2", name => { });
        Check(readBack.Loaded && fileLoaded &&
              fileTarget.Variables.GetGlobal("Score").AsNumber() == 42 &&
              fileTarget.Variables.GetGlobal("Title").AsText() == "Run 2" &&
              fileTarget.Levels.Current == "Level2" && fileTarget.Levels.Number == 2,
            "a saved scene and its globals come back from the file after a reload");
    }
    finally
    {
        if (Directory.Exists(partBProject))
            Directory.Delete(partBProject, true);
    }
}

// Task 30 Part C - one record per sheet: source, place, variables, bag, gear and state.
{
    var actorWorld = new FakeWorld();
    var saveRuntime = FreshEngine(actorWorld);
    var cMarine = new FakeActor("Marine");
    var cZombie = new FakeActor("Zombie");
    var gameHost = new GlobalHost();
    actorWorld.AddActor(cMarine);
    actorWorld.AddActor(cZombie);

    var marineProgram = parser.Parse(@"when me appears
  add 1 to Appears
  set my Arrived to 1");
    var zombieProgram = parser.Parse(@"when me appears
  set my Awake to 1");
    SheetInstance marineSheet = saveRuntime.AddSheet(cMarine, marineProgram, "Marine");
    saveRuntime.AddSheet(cZombie, zombieProgram, "Zombie");
    saveRuntime.AddSheet(gameHost, marineProgram, "Game");
    marineSheet.Player = 2;
    marineSheet.UsePhysicsMovement = true;
    marineSheet.CurrentState = "attack";
    saveRuntime.Variables.SetLocal(cMarine, "Health", ValueBox.OfNumber(80));
    saveRuntime.Variables.SetLocal(cMarine, "Mood", ValueBox.OfText("angry"));
    saveRuntime.Variables.SetLocal(cZombie, "Health", ValueBox.OfNumber(30));
    saveRuntime.BagAdd(cMarine, "Potion");
    saveRuntime.BagAdd(cMarine, "Potion");
    saveRuntime.BagAdd(cMarine, "Sword");
    saveRuntime.EquipItem(cMarine, "Sword");
    saveRuntime.MarkSpawned(cZombie, "EnemyPrefab");

    SaveTransform marinePlace = new SaveTransform
    {
        Position = new SaveVector { X = 1, Y = 2, Z = 3 },
        Orientation = new SaveQuaternion { X = 0.1, Y = 0.2, Z = 0.3, W = 0.9 },
        Scale = new SaveVector { X = 2, Y = 2, Z = 2 },
    };
    SaveData partCSnapshot = SaveSnapshot.Capture(saveRuntime, new SaveScene { Name = "Level1" },
        actor => actor == cMarine ? marinePlace : new SaveTransform(),
        actor => actor != cZombie);

    SaveActor SavedActor(SaveData data, string name)
    {
        foreach (SaveActor entry in data.Actors)
            if (entry.Actor == name)
                return entry;
        return null;
    }

    SaveActor savedMarine = SavedActor(partCSnapshot, "Marine");
    SaveActor savedZombie = SavedActor(partCSnapshot, "Zombie");
    Check(partCSnapshot.Actors.Count == 2 && partCSnapshot.Actors[0].Actor == "Marine" &&
          partCSnapshot.Actors[1].Actor == "Zombie",
        "every real sheet is saved once, sorted by actor name; the Game host is skipped");
    Check(savedMarine != null && savedMarine.Source == "Marine" && savedMarine.Player == 2 &&
          savedMarine.Physics && savedMarine.Active && savedMarine.State == "attack",
        "an actor record keeps its source, player, physics flag, active flag and state");
    Check(savedMarine.Transform.Position.X == 1 && savedMarine.Transform.Position.Y == 2 &&
          savedMarine.Transform.Position.Z == 3 && savedMarine.Transform.Scale.Y == 2 &&
          savedMarine.Transform.Orientation.W == 0.9,
        "an actor record keeps its world transform");
    Check(savedMarine.Variables.Count == 2 && savedMarine.Variables[0].Name == "Health" &&
          savedMarine.Variables[1].Name == "Mood" &&
          savedMarine.Variables[0].ToBox().AsNumber() == 80 &&
          savedMarine.Variables[1].ToBox().AsText() == "angry",
        "an actor's per-object variables are saved sorted with their kinds");
    Check(savedMarine.Bag.Count == 2 && savedMarine.Bag[0].Thing == "Potion" &&
          savedMarine.Bag[0].Count == 2 && savedMarine.Bag[1].Thing == "Sword" &&
          savedMarine.Bag[1].Count == 1,
        "a bag is saved as sorted stacks with their counts");
    Check(savedMarine.Equipped.Count == 1 && savedMarine.Equipped[0] == "Sword",
        "equipment is saved by name");
    Check(savedZombie != null && !savedZombie.Active && savedZombie.SpawnedFrom == "EnemyPrefab",
        "a record keeps the active flag and what spawned the actor");

    SaveData bareSnapshot = SaveSnapshot.Capture(saveRuntime, null);
    Check(bareSnapshot.Actors.Count == 2 && bareSnapshot.Actors[0].Active &&
          bareSnapshot.Actors[0].Transform.Scale.X == 1 &&
          bareSnapshot.Actors[0].Transform.Orientation.W == 1,
        "without engine readers an actor still saves with an identity transform and active");

    var targetWorld = new FakeWorld();
    var targetRuntime = FreshEngine(targetWorld);
    var targetMarine = new FakeActor("Marine");
    var targetZombie = new FakeActor("Zombie");
    var cNewcomer = new FakeActor("Newcomer");
    targetWorld.AddActor(targetMarine);
    targetWorld.AddActor(targetZombie);
    targetWorld.AddActor(cNewcomer);
    SheetInstance targetMarineSheet = targetRuntime.AddSheet(targetMarine, marineProgram, "Marine");
    targetRuntime.AddSheet(targetZombie, zombieProgram, "Zombie");
    targetRuntime.AddSheet(cNewcomer, zombieProgram, "Newcomer");
    targetRuntime.Variables.SetLocal(targetMarine, "Health", ValueBox.OfNumber(100));
    targetRuntime.Variables.SetLocal(targetMarine, "Armor", ValueBox.OfNumber(5));
    targetRuntime.Variables.SetLocal(cNewcomer, "Health", ValueBox.OfNumber(77));
    targetRuntime.BagAdd(targetMarine, "Arrow");
    targetRuntime.BagAdd(targetMarine, "Arrow");
    targetRuntime.BagAdd(targetMarine, "Arrow");
    targetRuntime.BagAdd(cNewcomer, "Rations");
    targetRuntime.EquipItem(targetMarine, "Bow");

    var actorLookup = new Dictionary<string, object>
    {
        ["Marine"] = targetMarine,
        ["Zombie"] = targetZombie,
    };
    var appliedTransforms = new Dictionary<object, SaveTransform>();
    var appliedActive = new Dictionary<object, bool>();
    var partCWarnings = new List<string>();
    SaveActors.Result partCRestore = SaveSnapshot.RestoreActors(targetRuntime, partCSnapshot,
        name => actorLookup.TryGetValue(name, out object found) ? found : null,
        null,
        (actor, transform) => appliedTransforms[actor] = transform,
        (actor, active) => appliedActive[actor] = active,
        message => partCWarnings.Add(message));
    Check(partCRestore.Restored == 2 && partCRestore.Rebuilt == 0 &&
          partCRestore.Missing.Count == 0 && partCWarnings.Count == 0,
        "a restore puts every saved actor back without warnings");
    Check(targetRuntime.Variables.GetLocal(targetMarine, "Health").AsNumber() == 80 &&
          targetRuntime.Variables.GetLocal(targetMarine, "Mood").AsText() == "angry" &&
          targetRuntime.Variables.GetLocal(targetMarine, "Armor").AsNumber() == 5,
        "saved variables are merged over the sheet, so an authored default survives");
    Check(targetRuntime.BagCount(targetMarine, "Potion") == 2 &&
          targetRuntime.BagCount(targetMarine, "Sword") == 1 &&
          targetRuntime.BagCount(targetMarine, "Arrow") == 0,
        "a restored bag replaces what the reload handed the actor");
    Check(targetRuntime.IsEquipped(targetMarine, "Sword") &&
          !targetRuntime.IsEquipped(targetMarine, "Bow"),
        "restored equipment replaces what the reload equipped");
    Check(targetMarineSheet.CurrentState == "attack" && targetMarineSheet.LastState == "attack" &&
          targetMarineSheet.Player == 2 && targetMarineSheet.UsePhysicsMovement &&
          appliedTransforms[targetMarine].Position.Z == 3 && !appliedActive[targetZombie],
        "a restore writes the state, player, physics flag, transform and active flag");
    Check(targetMarineSheet.PushQueue.Count == 0 && targetMarineSheet.Waiting.Count == 0,
        "a restored sheet drops the queued Appears and any waits");
    targetRuntime.Tick(1);
    Check(targetRuntime.Variables.GetGlobal("Appears").AsNumber() == 0,
        "a restored sheet does not re-run `when me appears` on the next tick");
    Check(targetRuntime.Variables.GetLocal(cNewcomer, "Health").AsNumber() == 77 &&
          targetRuntime.BagCount(cNewcomer, "Rations") == 1,
        "an actor the save never knew is left exactly as the scene authored it");

    var missingWarnings = new List<string>();
    var missingData = new SaveData();
    var missingRecord = new SaveActor { Actor = "Ghost", Source = "Ghost" };
    missingData.Actors.Add(missingRecord);
    SaveActors.Result missingResult = SaveSnapshot.RestoreActors(FreshEngine(new FakeWorld()), missingData,
        name => null, null, null, null, message => missingWarnings.Add(message));
    Check(missingResult.Restored == 0 && missingResult.Missing.Count == 1 &&
          missingResult.Missing[0] == "Ghost" && missingWarnings.Count == 1 &&
          missingWarnings[0].Contains("Ghost", StringComparison.Ordinal),
        "a saved actor missing from the scene is warned about and reported, not fatal");

    var rebuildWorld = new FakeWorld();
    var rebuildRuntime = FreshEngine(rebuildWorld);
    var rebuiltMarine = new FakeActor("Marine");
    rebuildWorld.AddActor(rebuiltMarine);
    var knownSources = new Dictionary<string, ProgramFile> { ["Marine"] = marineProgram };
    SaveActors.Result rebuildResult = SaveSnapshot.RestoreActors(rebuildRuntime, partCSnapshot,
        name => name == "Marine" ? rebuiltMarine : null,
        source => knownSources.TryGetValue(source, out ProgramFile program) ? program : null);
    SheetInstance rebuiltSheet = rebuildRuntime.FindSheetFor(rebuiltMarine);
    Check(rebuildResult.Restored == 1 && rebuildResult.Rebuilt == 1 && rebuiltSheet != null &&
          rebuiltSheet.SourceName == "Marine" && rebuiltSheet.CurrentState == "attack" &&
          rebuiltSheet.UsePhysicsMovement && rebuiltSheet.PushQueue.Count == 0,
        "a live actor with no sheet is rebuilt from the save's source and then restored");

    var noProgramWarnings = new List<string>();
    var noProgramRuntime = FreshEngine(new FakeWorld());
    var noProgramActor = new FakeActor("Marine");
    var noProgramData = new SaveData();
    noProgramData.Actors.Add(savedMarine);
    SaveActors.Result noProgramResult = SaveSnapshot.RestoreActors(noProgramRuntime, noProgramData,
        name => name == "Marine" ? noProgramActor : null, null, null, null,
        message => noProgramWarnings.Add(message));
    Check(noProgramResult.Restored == 1 && noProgramResult.Rebuilt == 0 &&
          noProgramWarnings.Count == 1 &&
          noProgramWarnings[0].Contains("Marine", StringComparison.Ordinal),
        "without a source program the actor keeps its variables and the missing sheet is warned about");

    string partCProject = Path.Combine(Path.GetTempPath(), "event-manager-save-c-" + Guid.NewGuid().ToString("N"));
    try
    {
        SaveFile.Write(partCProject, "actors", partCSnapshot);
        SaveFileResult readBackC = SaveFile.TryRead(partCProject, "actors");
        SaveActor fileMarine = SavedActor(readBackC.Data, "Marine");
        Check(readBackC.Loaded && fileMarine != null && fileMarine.State == "attack" &&
              fileMarine.Bag.Count == 2 && fileMarine.Equipped.Count == 1 &&
              fileMarine.Transform.Position.Y == 2 &&
              fileMarine.Variables[0].ToBox().AsNumber() == 80,
            "an actor record survives a write and read of the save file");
    }
    finally
    {
        if (Directory.Exists(partCProject))
            Directory.Delete(partCProject, true);
    }

    var loadWorld = new FakeWorld();
    var loadRuntime = FreshEngine(loadWorld);
    var loadMarine = new FakeActor("Marine");
    var loadZombie = new FakeActor("Zombie");
    loadWorld.AddActor(loadMarine);
    loadWorld.AddActor(loadZombie);
    bool actorRestoredBeforeScene = false;
    bool partCLoaded = SaveSnapshot.Load(loadRuntime, partCSnapshot,
        name =>
        {
            actorRestoredBeforeScene = loadRuntime.Variables.GetLocal(loadMarine, "Health").AsNumber() == 80;
            loadRuntime.AddSheet(loadMarine, marineProgram, "Marine");
            loadRuntime.AddSheet(loadZombie, zombieProgram, "Zombie");
            return true;
        },
        null, null,
        name => name == "Marine" ? loadMarine : name == "Zombie" ? loadZombie : null,
        null, null, null);
    SheetInstance loadMarineSheet = loadRuntime.FindSheetFor(loadMarine);
    Check(partCLoaded && !actorRestoredBeforeScene && loadMarineSheet != null &&
          loadMarineSheet.CurrentState == "attack" &&
          loadRuntime.Variables.GetLocal(loadMarine, "Health").AsNumber() == 80 &&
          loadRuntime.BagCount(loadMarine, "Potion") == 2,
        "a full load applies the actor records after the scene has reloaded");
    loadRuntime.Tick(1);
    Check(loadRuntime.Variables.GetGlobal("Appears").AsNumber() == 0,
        "the reload-then-load path also suppresses `when me appears`");
}

// Task 30 Part D - spawned roots are recreated before their sheets are restored.
{
    var spawnWorld = new FakeWorld();
    var spawnRuntime = FreshEngine(spawnWorld);
    var dHero = new FakeActor("Hero");
    var dHeroWeapon = new FakeActor("Hero Sword");
    var dTurret = new FakeActor("Turret");
    var dStaged = new FakeActor("Staged");
    foreach (FakeActor actor in new[] { dHero, dHeroWeapon, dTurret, dStaged })
        spawnWorld.AddActor(actor);

    spawnRuntime.MarkSpawnedRoot(dHero, "Hero", SaveSpawned.KindPrefab);
    spawnRuntime.MarkSpawnedRoot(dTurret, "Turret", SaveSpawned.KindClone);
    spawnRuntime.MarkSpawned(dHeroWeapon, "Hero"); // a prefab child carries a source but is not a root
    spawnRuntime.MarkSpawned(dStaged, "Turret");

    Check(spawnRuntime.SpawnKindOf(dHero) == SaveSpawned.KindPrefab &&
          spawnRuntime.SpawnKindOf(dTurret) == SaveSpawned.KindClone &&
          spawnRuntime.SpawnKindOf(dHeroWeapon) == "" &&
          spawnRuntime.SpawnedRoots().Count == 2,
        "only a spawned root is recorded, with the kind that made it");

    var sourceOnlyRuntime = FreshEngine(new FakeWorld());
    var sourceOnlyActor = new FakeActor("Staged");
    sourceOnlyRuntime.MarkSpawned(sourceOnlyActor, "Turret");
    Check(SaveSpawns.Capture(sourceOnlyRuntime).Count == 0 &&
          sourceOnlyRuntime.SpawnKindOf(sourceOnlyActor) == "",
        "an actor with a spawn source but no root mark is not saved as a spawn");

    var spawnTransforms = new Dictionary<object, SaveTransform>
    {
        [dHero] = new SaveTransform { Position = new SaveVector { X = 5 } },
        [dTurret] = new SaveTransform { Position = new SaveVector { X = 9 } },
    };
    List<SaveSpawned> capturedSpawns = SaveSpawns.Capture(spawnRuntime,
        actor => spawnTransforms[actor],
        actor => actor != dTurret,
        actor => actor == dHero ? "Base" : "");
    Check(capturedSpawns.Count == 2 && capturedSpawns[0].Name == "Hero" &&
          capturedSpawns[0].Kind == SaveSpawned.KindPrefab &&
          capturedSpawns[0].Source == "Hero" && capturedSpawns[0].Parent == "Base" &&
          capturedSpawns[1].Name == "Turret" &&
          capturedSpawns[1].Kind == SaveSpawned.KindClone &&
          !capturedSpawns[1].Active && capturedSpawns[1].Transform.Position.X == 9,
        "spawn capture writes roots sorted by name with source, parent, transform and active");

    Check(SaveSpawns.Capture(null).Count == 0, "a missing runtime captures no spawned records");

    var restoreRuntime = FreshEngine(new FakeWorld());
    var restoreOrder = new List<string>();
    var restoreParents = new Dictionary<object, object>();
    var restoreTransforms = new Dictionary<object, SaveTransform>();
    var restoreActive = new Dictionary<object, bool>();
    var restoreCreated = new Dictionary<string, FakeActor>();

    var restoreData = new SaveData();
    // Deliberately clone-first: the clone's template is the prefab root the same save recreates.
    restoreData.Spawned.Add(new SaveSpawned
    {
        Kind = SaveSpawned.KindClone,
        Source = "Hero",
        Name = "Hero 2",
        Parent = "Hero",
        Transform = new SaveTransform { Position = new SaveVector { X = 3 } },
        Active = false,
    });
    restoreData.Spawned.Add(new SaveSpawned
    {
        Kind = SaveSpawned.KindPrefab,
        Source = "Hero",
        Name = "Hero",
        Transform = new SaveTransform { Position = new SaveVector { X = 7 } },
    });

    SaveSpawns.Result restoreResult = SaveSpawns.Restore(restoreRuntime, restoreData,
        saved =>
        {
            restoreOrder.Add("create " + saved.Name);
            var actor = new FakeActor(saved.Name);
            restoreCreated[saved.Name] = actor;
            return actor;
        },
        (actor, saved) => restoreOrder.Add("finish " + saved.Name),
        (actor, parent) =>
        {
            restoreOrder.Add("parent " + ((FakeActor)actor).Name + " -> " + ((FakeActor)parent).Name);
            restoreParents[actor] = parent;
        },
        (actor, transform) => restoreTransforms[actor] = transform,
        (actor, active) => restoreActive[actor] = active,
        name => restoreCreated.TryGetValue(name, out FakeActor found) ? found : null);
    string restoreSteps = string.Join(",", restoreOrder);
    Check(restoreResult.Recreated == 2 && restoreResult.Failed.Count == 0 &&
          restoreResult.Skipped.Count == 0 &&
          restoreRuntime.SpawnKindOf(restoreCreated["Hero"]) == SaveSpawned.KindPrefab &&
          restoreRuntime.SpawnKindOf(restoreCreated["Hero 2"]) == SaveSpawned.KindClone &&
          restoreRuntime.SpawnedFrom(restoreCreated["Hero 2"]) == "Hero",
        "a restore recreates every root and records what kind it is");
    Check(restoreSteps == "create Hero,finish Hero,create Hero 2,finish Hero 2,parent Hero 2 -> Hero",
        "prefabs are recreated before clones, and parenting happens after every root exists");
    Check(restoreParents[restoreCreated["Hero 2"]] == restoreCreated["Hero"] &&
          restoreTransforms[restoreCreated["Hero"]].Position.X == 7 &&
          restoreTransforms[restoreCreated["Hero 2"]].Position.X == 3 &&
          !restoreActive[restoreCreated["Hero 2"]],
        "a restored root keeps its saved parent, transform and active flag");

    var spawnWarnData = new SaveData();
    spawnWarnData.Spawned.Add(new SaveSpawned { Kind = SaveSpawned.KindPrefab, Source = "Ghost", Name = "Ghost" });
    spawnWarnData.Spawned.Add(new SaveSpawned { Kind = SaveSpawned.KindScene, Source = "Arena", Name = "Arena" });
    spawnWarnData.Spawned.Add(new SaveSpawned { Kind = "portal", Source = "Gate", Name = "Gate" });
    spawnWarnData.Spawned.Add(new SaveSpawned { Kind = SaveSpawned.KindClone, Source = "", Name = "Blank" });
    var spawnWarnings = new List<string>();
    int spawnCreates = 0;
    SaveSpawns.Result spawnWarnResult = SaveSpawns.Restore(FreshEngine(new FakeWorld()), spawnWarnData,
        saved =>
        {
            spawnCreates++;
            return null;
        },
        null, null, null, null, null,
        message => spawnWarnings.Add(message));
    Check(spawnCreates == 1 && spawnWarnResult.Recreated == 0 &&
          spawnWarnResult.Failed.Count == 2 && spawnWarnResult.Failed.Contains("Ghost") &&
          spawnWarnResult.Failed.Contains("Blank") &&
          spawnWarnResult.Skipped.Count == 2 && spawnWarnResult.Skipped.Contains("Arena") &&
          spawnWarnResult.Skipped.Contains("Gate") && spawnWarnings.Count == 3 &&
          spawnWarnings.Exists(message => message.Contains("portal", StringComparison.Ordinal)),
        "a scene record is left to the scene section, an unknown kind is skipped, and a missing source is reported");

    var plainSaveData = new SaveData();
    plainSaveData.Spawned.Add(new SaveSpawned { Kind = SaveSpawned.KindPrefab, Source = "Hero", Name = "Hero" });
    var noFactoryWarnings = new List<string>();
    SaveSpawns.Result noFactoryResult = SaveSpawns.Restore(FreshEngine(new FakeWorld()), plainSaveData,
        null, null, null, null, null, null,
        message => noFactoryWarnings.Add(message));
    Check(noFactoryResult.Recreated == 0 && noFactoryWarnings.Count == 1 &&
          noFactoryWarnings[0].Contains("spawned", StringComparison.OrdinalIgnoreCase),
        "a build with no engine factory warns instead of silently dropping spawned actors");

    var parentWarnData = new SaveData();
    parentWarnData.Spawned.Add(new SaveSpawned
    {
        Kind = SaveSpawned.KindClone,
        Source = "Hero",
        Name = "Hero 2",
        Parent = "Gone",
    });
    var parentWarnings = new List<string>();
    SaveSpawns.Restore(FreshEngine(new FakeWorld()), parentWarnData,
        saved => new FakeActor(saved.Name), null, (actor, parent) => { }, null, null,
        name => null, message => parentWarnings.Add(message));
    Check(parentWarnings.Count == 1 && parentWarnings[0].Contains("Gone", StringComparison.Ordinal),
        "a missing saved parent leaves the recreated root at the scene root with a warning");

    var forgetRuntime = FreshEngine(new FakeWorld());
    var dForgotten = new FakeActor("Hero");
    forgetRuntime.MarkSpawnedRoot(dForgotten, "Hero", SaveSpawned.KindPrefab);
    forgetRuntime.RemoveActorSheet(dForgotten);
    Check(forgetRuntime.SpawnKindOf(dForgotten) == "" &&
          forgetRuntime.SpawnedFrom(dForgotten) == "",
        "an actor that leaves the scene is forgotten as a spawned root");
    forgetRuntime.MarkSpawnedRoot(dForgotten, "Hero", SaveSpawned.KindPrefab);
    forgetRuntime.RemoveAllSheets();
    Check(forgetRuntime.SpawnedRoots().Count == 0,
        "a scene reload clears every spawned root marker");

    var fullWorld = new FakeWorld();
    var fullRuntime = FreshEngine(fullWorld);
    var fullHero = new FakeActor("Hero");
    var fullSpawns = new Dictionary<string, object>();
    var fullOrder = new List<string>();
    var dHeroProgram = parser.Parse(@"when me appears
  set my Awake to 1");
    var fullData = new SaveData();
    fullData.Scene.Name = "Arena";
    fullData.Spawned.Add(new SaveSpawned
    {
        Kind = SaveSpawned.KindPrefab,
        Source = "Hero",
        Name = "Hero",
    });
    fullData.Actors.Add(new SaveActor { Actor = "Hero", Source = "Hero", State = "idle" });
    bool fullLoaded = SaveSnapshot.Load(fullRuntime, fullData,
        name =>
        {
            fullOrder.Add("scene");
            return true;
        },
        null, null,
        name => fullSpawns.TryGetValue(name, out object found) ? found : null,
        source =>
        {
            fullOrder.Add("actor");
            return source == "Hero" ? dHeroProgram : null;
        },
        null, null,
        saved =>
        {
            fullOrder.Add("spawn");
            fullHero = new FakeActor(saved.Name);
            fullSpawns[saved.Name] = fullHero;
            return fullHero;
        },
        (actor, saved) => { },
        (actor, parent) => { });
    string fullSteps = string.Join(",", fullOrder);
    SheetInstance fullHeroSheet = fullRuntime.FindSheetFor(fullHero);
    Check(fullLoaded && fullSteps == "scene,spawn,actor" &&
          fullRuntime.SpawnKindOf(fullHero) == SaveSpawned.KindPrefab &&
          fullHeroSheet != null && fullHeroSheet.CurrentState == "idle",
        "a full load reloads the scene, recreates the spawned roots, then applies the actor records");

    string partDProject = Path.Combine(Path.GetTempPath(), "event-manager-save-d-" + Guid.NewGuid().ToString("N"));
    try
    {
        var roundTripData = new SaveData { Scene = new SaveScene { Name = "Level1" } };
        roundTripData.Spawned.AddRange(capturedSpawns);
        SaveFile.Write(partDProject, "spawns", roundTripData);
        SaveFileResult readBackD = SaveFile.TryRead(partDProject, "spawns");
        Check(readBackD.Loaded && readBackD.Data.Spawned.Count == 2 &&
              readBackD.Data.Spawned[0].Kind == SaveSpawned.KindPrefab &&
              readBackD.Data.Spawned[0].Parent == "Base" &&
              readBackD.Data.Spawned[1].Source == "Turret" &&
              readBackD.Data.Spawned[1].Transform.Position.X == 9,
            "spawned records survive a write and read of the save file");
    }
    finally
    {
        if (Directory.Exists(partDProject))
            Directory.Delete(partDProject, true);
    }
}
    }
}
