using Game;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

// Task_FPS Phase 11: the world map sheet, its FPS_Temp hook, and the two bridge contracts the
// pins rely on — a hover push any sheet can name, and `when me is hovered` on a UI control.
partial class Program
{
    static void RunMapTests()
    {
        string mapPath = "Source/Game/GameFiles/Map.events";
        Check(File.Exists(mapPath), "Map.events ships in GameFiles");
        string mapText = File.Exists(mapPath) ? File.ReadAllText(mapPath) : "";

        bool mapParsed = true;
        string mapError = "";
        try
        {
            parser.Parse(mapText);
        }
        catch (Exception error)
        {
            mapParsed = false;
            mapError = error.Message;
        }
        Check(mapParsed, "the map sheet parses with the words that already exist" +
            (mapParsed ? "" : " — " + mapError));

        // ------------------------------------------------------------------
        // FPS_Temp.scene carries the panel, the pins, the spawns and the sheet
        // ------------------------------------------------------------------
        string scenePath = "Content/scenes/FPS_Temp.scene";
        Check(File.Exists(scenePath), "FPS_Temp.scene ships next to the other test scenes");
        string sceneText = File.Exists(scenePath) ? File.ReadAllText(scenePath) : "";

        var ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var parents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var controls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var inactive = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sheets = new List<(string Parent, string File)>();
        bool sceneParsed = true;
        string sceneError = "";
        try
        {
            using var doc = JsonDocument.Parse(sceneText);
            foreach (JsonElement item in doc.RootElement.GetProperty("Data").EnumerateArray())
            {
                string id = item.TryGetProperty("ID", out var i) ? i.GetString() : null;
                string name = item.TryGetProperty("Name", out var n) ? n.GetString() : null;
                string parent = item.TryGetProperty("ParentID", out var p) ? p.GetString() : null;
                string type = item.TryGetProperty("TypeName", out var t) ? t.GetString() : null;
                if (name != null && id != null)
                {
                    ids[name] = id;
                    parents[name] = parent;
                    if (item.TryGetProperty("Control", out var control))
                        controls[name] = control.GetString();
                    if (item.TryGetProperty("IsActive", out var active) && active.ValueKind == JsonValueKind.False)
                        inactive.Add(name);
                    if (item.TryGetProperty("Tags", out var list) && list.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement tag in list.EnumerateArray())
                            tags.Add(tag.GetString());
                }
                if (type == "Game.EventSheet" && item.TryGetProperty("V", out var v) &&
                    v.ValueKind == JsonValueKind.Object && v.TryGetProperty("EventFile", out var file))
                    sheets.Add((parent, file.GetString()));
            }
        }
        catch (Exception error)
        {
            sceneParsed = false;
            sceneError = error.Message;
        }
        Check(sceneParsed, "FPS_Temp.scene is valid JSON, so Flax can open it" +
            (sceneParsed ? "" : " — " + sceneError));

        string playerId = ids.TryGetValue("FPS_Player", out string foundPlayer) ? foundPlayer : "";
        bool mapHooked = false;
        bool playerHooked = false;
        foreach (var sheet in sheets)
        {
            if (sheet.Parent == playerId && sheet.File == "Map")
                mapHooked = true;
            if (sheet.Parent == playerId && sheet.File == "FPS_Player")
                playerHooked = true;
        }
        Check(mapHooked, "FPS_Temp hooks Map.events on `FPS_Player`, so `me` is the body that travels");
        Check(playerHooked, "the player keeps its own sheet beside the map");

        string[] required =
        {
            "MapPanel", "Marker_SarifHQ", "Marker_Safehouse", "Marker_Unknown", "MapInfoLabel",
            "SafehouseSpawn", "SarifSpawn", "Sarif",
        };
        var missing = new List<string>();
        foreach (string wanted in required)
            if (!ids.ContainsKey(wanted))
                missing.Add(wanted);
        Check(missing.Count == 0,
            "every actor the map sheet names is in FPS_Temp.scene" +
            (missing.Count > 0 ? " — missing: " + string.Join(", ", missing) : ""));

        bool children = ids.ContainsKey("MapPanel") && ids.ContainsKey("map ui") &&
            parents.TryGetValue("MapPanel", out string panelParent) && panelParent == ids["map ui"] &&
            parents.TryGetValue("Marker_SarifHQ", out string pin1) && pin1 == ids["MapPanel"] &&
            parents.TryGetValue("Marker_Safehouse", out string pin2) && pin2 == ids["MapPanel"] &&
            parents.TryGetValue("Marker_Unknown", out string pin3) && pin3 == ids["MapPanel"] &&
            parents.TryGetValue("MapInfoLabel", out string infoParent) && infoParent == ids["MapPanel"];
        Check(children, "the three pins and the description label are children of MapPanel, so hiding the panel hides them");

        Check(controls.TryGetValue("MapPanel", out string panelControl) &&
              panelControl == "FlaxEngine.GUI.ContainerControl" &&
              inactive.Contains("MapPanel") && tags.Contains("map"),
            "MapPanel is one tagged container that starts closed, so `show group map` / `hide group map` flip the window");

        bool pinsAreLeaves = true;
        foreach (string pinName in new[] { "Marker_SarifHQ", "Marker_Safehouse", "Marker_Unknown" })
            if (!controls.TryGetValue(pinName, out string pinControl) ||
                !pinControl.Contains("Button", StringComparison.Ordinal))
                pinsAreLeaves = false;
        Check(pinsAreLeaves,
            "each pin is a single Button control, so the deepest control under the cursor is the pin and not its panel");

        Check(controls.TryGetValue("MapInfoLabel", out string infoControl) &&
              infoControl == "FlaxEngine.GUI.Label",
            "MapInfoLabel is the Label the hover block writes");
        Check(inactive.Contains("Marker_SarifHQ") && inactive.Contains("Marker_Unknown"),
            "HQ and the unknown pin start hidden, so only the safehouse shows before discovery");

        // ------------------------------------------------------------------
        // The shipped sheet, played headlessly from the FPS_Temp hook
        // ------------------------------------------------------------------
        EventRuntime MapEngine(out FakeWorld world, out FakeActor player, out FakeActor sarif,
            out FakeActor pinSarif, out FakeActor pinSafe, out List<string> actions,
            out Dictionary<string, string> labels)
        {
            world = new FakeWorld();
            var engine = FreshEngine(world);
            player = new FakeActor("FPS_Player");
            sarif = new FakeActor("Sarif");
            var panel = new FakeActor("MapPanel");
            pinSarif = new FakeActor("Marker_SarifHQ");
            pinSafe = new FakeActor("Marker_Safehouse");
            var pinUnknown = new FakeActor("Marker_Unknown");
            var info = new FakeActor("MapInfoLabel");
            foreach (FakeActor actor in new[] { player, sarif, panel, pinSarif, pinSafe, pinUnknown, info })
                world.AddActor(actor);
            world.SetTag(panel, "map");
            var actionLog = new List<string>();
            var textLog = new Dictionary<string, string>();
            engine.OnRawAction = (context, words) => actionLog.Add(J(words));
            engine.OnSetText = (context, thing, value, reveal) => textLog[thing] = value.AsText();
            actions = actionLog;
            labels = textLog;
            engine.AddSheet(player, parser.Parse(mapText), "Map");
            engine.SessionStarted();
            engine.SceneStarted("FPS_Temp");
            engine.Tick(0);
            actions.Clear();
            labels.Clear();
            return engine;
        }

        void Press(EventRuntime engine, string key)
        {
            engine.RaisePushAll(new PushSignal
            {
                Kind = TriggerKind.KeyPressed,
                Name = key,
                PlayerA = engine.PlayerForKey(key),
            });
        }

        var map = MapEngine(out FakeWorld mapWorld, out FakeActor mapPlayer, out FakeActor mapSarif,
            out FakeActor mapPinSarif, out FakeActor mapPinSafe, out List<string> mapActions,
            out Dictionary<string, string> mapLabels);

        Check(map.Variables.GetLocal(mapPlayer, "MapKnows_Safehouse").AsBoolean(),
            "the safehouse is known from the first scene start");
        Check(!map.Variables.GetLocal(mapPlayer, "MapKnows_SarifHQ").AsBoolean(),
            "HQ is undiscovered until the run reaches it");

        Press(map, "M");
        map.Tick(0.1);
        Check(map.Variables.GetLocal(mapPlayer, "MapOpen").AsNumber() == 1, "M opens the map");
        Check(mapActions.Contains("show group map"), "opening shows the panel group");
        Check(mapActions.Contains("hide Marker_SarifHQ"),
            "an undiscovered pin is hidden again when the map opens — a group show cannot bring it back");
        Check(mapActions.Contains("hide Marker_Unknown"), "the never-discovered pin stays off the map");
        Check(mapLabels.TryGetValue("MapInfoLabel", out string hint) && hint == "Hover a marker.",
            "the description label starts with the hint");

        mapActions.Clear();
        mapLabels.Clear();
        map.RaisePushAll(new PushSignal
        {
            Kind = TriggerKind.Hovered,
            Name = "Marker_SarifHQ",
            Other = mapPinSarif,
        });
        map.Tick(0.2);
        Check(mapLabels.TryGetValue("MapInfoLabel", out string hqText) &&
              hqText == "Sarif Industries HQ - quest giver",
            "a hover push broadcast by name writes the pinned description label");

        mapActions.Clear();
        map.RaiseClick(mapPinSarif, TriggerKind.Clicked);
        map.Tick(0.3);
        bool travelled = false;
        foreach (string action in mapActions)
            if (action.StartsWith("teleport", StringComparison.Ordinal))
                travelled = true;
        Check(!travelled, "clicking an undiscovered pin fast-travels nowhere");
        Check(map.Variables.GetLocal(mapPlayer, "MapOpen").AsNumber() == 1,
            "and the map stays open on the refused click");

        mapWorld.SetDistance(mapPlayer, mapSarif, 400);
        mapActions.Clear();
        map.Tick(0.4);
        Check(map.Variables.GetLocal(mapPlayer, "MapKnows_SarifHQ").AsBoolean(),
            "walking up to Sarif discovers HQ");
        Check(mapActions.Contains("show Marker_SarifHQ"), "and shows the pin");

        Press(map, "M");
        map.Tick(0.5);
        Check(map.Variables.GetLocal(mapPlayer, "MapOpen").AsNumber() == 0,
            "M closes the map again (one toggle block, not two racing ones)");
        mapActions.Clear();
        Press(map, "M");
        map.Tick(0.6);
        Check(mapActions.Contains("show Marker_SarifHQ") && !mapActions.Contains("hide Marker_SarifHQ"),
            "a discovered pin opens with the map");

        mapActions.Clear();
        map.RaiseClick(mapPinSarif, TriggerKind.Clicked);
        map.Tick(0.7);
        Check(mapActions.Contains("teleport me to SarifSpawn"),
            "clicking a discovered pin fast-travels to its world spawn");
        Check(mapActions.Contains("hide group map") &&
              map.Variables.GetLocal(mapPlayer, "MapOpen").AsNumber() == 0,
            "and the map closes after the trip");

        mapActions.Clear();
        mapLabels.Clear();
        Press(map, "M");
        map.Tick(0.8);
        map.RaisePushAll(new PushSignal
        {
            Kind = TriggerKind.Hovered,
            Name = "Marker_Safehouse",
            Other = mapPinSafe,
        });
        map.Tick(0.9);
        Check(mapLabels.TryGetValue("MapInfoLabel", out string safeText) &&
              safeText == "Safehouse - save here",
            "the safehouse has its own description");
        mapActions.Clear();
        map.RaiseClick(mapPinSafe, TriggerKind.Clicked);
        map.Tick(1.0);
        Check(mapActions.Contains("teleport me to SafehouseSpawn"),
            "a known pin travels to its own spawn point");

        // ------------------------------------------------------------------
        // The bridge contract a UI marker's own sheet is written against
        // ------------------------------------------------------------------
        var uiWorld = new FakeWorld();
        var uiEngine = FreshEngine(uiWorld);
        var uiPin = new FakeActor("Marker_Safehouse");
        uiWorld.AddActor(uiPin);
        uiEngine.AddSheet(uiPin, parser.Parse("when me is hovered\n  add 1 to my Hovered\n"));
        uiEngine.Tick(0);
        uiEngine.RaisePushAll(new PushSignal
        {
            Kind = TriggerKind.Hovered,
            Name = "Marker_Safehouse",
            Other = uiPin,
        });
        uiEngine.Tick(0.1);
        Check(uiEngine.Variables.GetLocal(uiPin, "Hovered").AsNumber() == 1,
            "a UI control's own sheet answers `when me is hovered` when the bridge names the control in Other");

        // ------------------------------------------------------------------
        // Discovery rides the Task 30 save
        // ------------------------------------------------------------------
        // ------------------------------------------------------------------
        // The every-tick hover poll must respect the trigger's name: `when Marker_X is hovered`
        // on the player's sheet used to fire while the PLAYER was under the cursor, ignoring the
        // pin entirely. A named hover is the bridge's push to answer, not a poll of `me`.
        // ------------------------------------------------------------------
        var namedWorld = new FakeWorld();
        var namedEngine = FreshEngine(namedWorld);
        var namedPlayer = new FakeActor("FPS_Player");
        var namedPin = new FakeActor("Marker_SarifHQ");
        namedWorld.AddActor(namedPlayer);
        namedWorld.AddActor(namedPin);
        namedEngine.AddSheet(namedPlayer, parser.Parse(
            "when Marker_SarifHQ is hovered\n  add 1 to my Pinned\n"), "Map");
        namedWorld.SetHovered(namedPlayer, true);
        namedEngine.Tick(0);
        Check(namedEngine.Variables.GetLocal(namedPlayer, "Pinned").AsNumber() == 0,
            "a named hover trigger ignores the sheet's own actor being hovered");
        namedEngine.RaisePushAll(new PushSignal
        {
            Kind = TriggerKind.Hovered,
            Name = "Marker_SarifHQ",
            Other = namedPin,
        });
        namedEngine.Tick(0.1);
        Check(namedEngine.Variables.GetLocal(namedPlayer, "Pinned").AsNumber() == 1,
            "and it still answers the bridge's push that names the pin");
        namedEngine.Tick(0.2);
        Check(namedEngine.Variables.GetLocal(namedPlayer, "Pinned").AsNumber() == 1,
            "the poll does not refire it while only the sheet's actor is hovered");

        // The other side of that rule: a name that IS the sheet's own actor keeps polling, which
        // is how a hotspot's own sheet spells `when Hotspot is hovered`.
        var selfWorld = new FakeWorld();
        var selfEngine = FreshEngine(selfWorld);
        var selfHotspot = new FakeActor("Hotspot");
        selfWorld.AddActor(selfHotspot);
        selfEngine.AddSheet(selfHotspot, parser.Parse(
            "when Hotspot is hovered\n  add 1 to my Hovered\n"));
        selfWorld.SetHovered(selfHotspot, true);
        selfEngine.Tick(0);
        selfEngine.Tick(1);
        Check(selfEngine.Variables.GetLocal(selfHotspot, "Hovered").AsNumber() == 2,
            "a named hover trigger that names the sheet's OWN actor still polls every tick");

        var saveWorld = new FakeWorld();
        var saveSource = FreshEngine(saveWorld);
        var savedPlayer = new FakeActor("FPS_Player");
        saveWorld.AddActor(savedPlayer);
        saveSource.AddSheet(savedPlayer, parser.Parse(
            "when scene starts\n" +
            "  set my MapKnows_SarifHQ to true\n" +
            "  set my MapKnows_Safehouse to true\n"), "Map");
        saveSource.SessionStarted();
        saveSource.SceneStarted("FPS_Temp");
        saveSource.Tick(0);

        var savedData = new SaveData();
        savedData.Actors.AddRange(SaveActors.Capture(saveSource));

        var loadWorld = new FakeWorld();
        var loadEngine = FreshEngine(loadWorld);
        var loadedPlayer = new FakeActor("FPS_Player");
        loadWorld.AddActor(loadedPlayer);
        loadEngine.AddSheet(loadedPlayer, parser.Parse(
            "when scene starts\n  set my MapKnows_SarifHQ to false\n"), "Map");
        loadEngine.SessionStarted();
        loadEngine.SceneStarted("FPS_Temp");
        loadEngine.Tick(0);
        SaveActors.Restore(loadEngine, savedData,
            name => string.Equals(name, "FPS_Player", StringComparison.OrdinalIgnoreCase) ? loadedPlayer : null);
        Check(loadEngine.Variables.GetLocal(loadedPlayer, "MapKnows_SarifHQ").AsBoolean(),
            "a reload keeps the place the run discovered");

        // ------------------------------------------------------------------
        // The sheet adds no words the language did not already have
        // ------------------------------------------------------------------
        Check(!mapText.Contains("when my MapKnows", StringComparison.Ordinal) &&
              !mapText.Contains("is open", StringComparison.Ordinal),
            "the map keeps its state in ordinary `my` flags rather than inventing a word for it");
    }
}
