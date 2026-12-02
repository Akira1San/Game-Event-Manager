using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

// Task_FPS Phase 5 Part E: `Security_Test.scene`. Nothing here can play the scene — the suite has
// no editor — so what it proves is the part a typo breaks: the scene exists, it is valid JSON, and
// it carries every actor the Phase 5 sheets name by hand, the tags their `show group` lines flip
// and the sheet each actor needs.
partial class Program
{
    static void RunSecuritySceneTests()
    {
string scenePath = "Content/scenes/Security_Test.scene";
Check(File.Exists(scenePath), "Security_Test.scene ships next to the other test scenes");
string sceneText = File.Exists(scenePath) ? File.ReadAllText(scenePath) : "";

var names = new List<string>();
var tags = new List<string>();
var types = new List<string>();
bool parsed = true;
string parseError = "";
try
{
    using var doc = JsonDocument.Parse(sceneText);
    foreach (JsonElement item in doc.RootElement.GetProperty("Data").EnumerateArray())
    {
        if (item.TryGetProperty("Name", out JsonElement name))
            names.Add(name.GetString());
        if (item.TryGetProperty("TypeName", out JsonElement type))
            types.Add(type.GetString());
        if (item.TryGetProperty("Tags", out JsonElement actorTags) &&
            actorTags.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement tag in actorTags.EnumerateArray())
                tags.Add(tag.GetString());
        }
    }
}
catch (Exception error)
{
    parsed = false;
    parseError = error.Message;
}
Check(parsed, "the scene is valid JSON, so Flax can open it" + (parsed ? "" : " — " + parseError));

// One list of the names the Phase 5 sheets say out loud: Security.events' panels and status labels,
// Hacking.events' terminal, bar, code box and six nodes, Lockpick.events' door, panel and two bars,
// and the two slabs this scene's player sheet hides.
string[] required =
{
    "Game", "FPS_Player", "Camera",
    "LaserGrid", "SecurityCam", "Turret",
    "LaserSwitch", "AlarmPanel", "AlarmStatus", "CameraSwitch", "CameraStatus",
    "TurretPanel", "TurretStatus",
    "HackTerminal", "HackBar", "HackStatus", "HackCodeBox",
    "HackNode1", "HackNode2", "HackNode3", "HackNode4", "HackNode5", "HackNode6",
    "SideDoor", "SideDoorSlab", "PickBar", "PickMarker", "VaultDoor",
};
var missing = new List<string>();
foreach (string wanted in required)
    if (!names.Contains(wanted))
        missing.Add(wanted);
Check(missing.Count == 0,
    "every actor the Phase 5 sheets name is in the scene" +
    (missing.Count > 0 ? " — missing: " + string.Join(", ", missing) : ""));

string[] groups = { "laser", "lockpick", "hack", "code", "nodes" };
var untagged = new List<string>();
foreach (string group in groups)
    if (!tags.Contains(group))
        untagged.Add(group);
Check(untagged.Count == 0,
    "each panel group is tagged, so `show group` / `hide group` have something to flip" +
    (untagged.Count > 0 ? " — untagged: " + string.Join(", ", untagged) : ""));

bool HasType(string type)
{
    foreach (string found in types)
        if (found == type)
            return true;
    return false;
}
Check(HasType("Game.SecurityCamera"),
    "the camera carries the SecurityCamera component, so the cone is the shipped one and not a lookalike");
Check(sceneText.Contains("\"IsTrigger\": true", StringComparison.Ordinal),
    "the laser grid is a trigger volume, so `me touches LaserGrid` fires on the crossing");
Check(sceneText.Contains("\"UsePhysicsMovement\": true", StringComparison.Ordinal) &&
      sceneText.Contains("\"FirstPerson\": true", StringComparison.Ordinal) &&
      sceneText.Contains("\"MoveRelativeToCamera\": true", StringComparison.Ordinal),
    "the player rig is flagged first-person, physics movement and camera-relative, like FPS_Temp");

string[] sheets = { "FPS_Security", "Hacking", "Lockpick", "Turret" };
var missingSheets = new List<string>();
foreach (string sheet in sheets)
    if (!sceneText.Contains("\"EventFile\": \"" + sheet + "\"", StringComparison.Ordinal))
        missingSheets.Add(sheet);
Check(missingSheets.Count == 0,
    "each actor points at the sheet Phase 5 wrote for it" +
    (missingSheets.Count > 0 ? " — missing: " + string.Join(", ", missingSheets) : ""));

// The player's file is not `FPS_Player.events`: the shared rig is used by scenes with no alarm
// label, no laser group and no turret, so the security set rides on this scene's own file.
string playerPath = "Source/Game/GameFiles/FPS_Security.events";
Check(File.Exists(playerPath), "the scene's own player sheet ships");
string playerText = File.Exists(playerPath) ? File.ReadAllText(playerPath) : "";
Check(playerText.Contains("include \"FPS_Player\"", StringComparison.Ordinal) &&
      playerText.Contains("include \"Security\"", StringComparison.Ordinal),
    "the player sheet joins the FPS rig and the security set, because one EventSheet carries one file");
Check(playerText.Contains("when VaultLocked changes", StringComparison.Ordinal) &&
      playerText.Contains("hide VaultDoor", StringComparison.Ordinal) &&
      playerText.Contains("when SideDoorLocked changes", StringComparison.Ordinal) &&
      playerText.Contains("hide SideDoorSlab", StringComparison.Ordinal),
    "both slabs watch the flag the terminal and the pick write, so anything that unlocks them opens them");

string sharedPath = "Source/Game/GameFiles/FPS_Player.events";
string sharedText = File.Exists(sharedPath) ? File.ReadAllText(sharedPath) : "";
Check(sharedText.Length > 0 && !sharedText.Contains("include \"Security\"", StringComparison.Ordinal),
    "the shared FPS sheet stays free of the security set, so the other first-person scenes are untouched");
    }
}
