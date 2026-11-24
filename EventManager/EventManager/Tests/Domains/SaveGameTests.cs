using Game;
using System.Text;
using System.Text.Json;

// Save slots, autosave, deletion and the whole round trip.
partial class Program
{
    static void RunSaveGameTests()
    {
// ------------------------------------------------------------------
// Task 30 Part E - slots, autosave, deletion and the errors that keep the game running
// ------------------------------------------------------------------
{
    List<Token> PartEWords(string line)
    {
        ProgramFile lineProgram = parser.Parse("when game starts\n  " + line);
        return ((RawActionNode)lineProgram.Events[0].Body[0].Statement!).Words;
    }

    ConditionNode PartECondition(string line)
    {
        ProgramFile condProgram = parser.Parse("when game starts\n  unless " + line + "\n  print \"x\"");
        return Conditions.Parse(condProgram.Events[0].Body[0].Words);
    }

    // ---- the words and triggers ----
    ActionSpec saveDefaultSpec = ActionWords.Parse(PartEWords("save game"), null);
    ActionSpec saveNamedSpec = ActionWords.Parse(PartEWords("save game to \"slot1\""), null);
    ActionSpec loadDefaultSpec = ActionWords.Parse(PartEWords("load game"), null);
    ActionSpec loadNamedSpec = ActionWords.Parse(PartEWords("load game from \"slot1\""), null);
    ActionSpec deleteSpec = ActionWords.Parse(PartEWords("delete save \"slot1\""), null);
    ActionSpec autoSpec = ActionWords.Parse(PartEWords("autosave"), null);
    Check(saveDefaultSpec.Verb == ActionVerb.SaveGame && saveDefaultSpec.Thing == "" &&
          saveNamedSpec.Verb == ActionVerb.SaveGame && saveNamedSpec.Thing == "slot1",
        "`save game` writes the default slot and `save game to \"slot1\"` names one");
    Check(loadDefaultSpec.Verb == ActionVerb.LoadGame && loadDefaultSpec.Thing == "" &&
          loadNamedSpec.Verb == ActionVerb.LoadGame && loadNamedSpec.Thing == "slot1",
        "`load game` reads the default slot and `load game from \"slot1\"` names one");
    Check(deleteSpec.Verb == ActionVerb.DeleteSave && deleteSpec.Thing == "slot1",
        "`delete save \"slot1\"` names the slot to remove");
    Check(autoSpec.Verb == ActionVerb.Autosave && autoSpec.Thing == SaveFile.AutosaveSlot,
        "`autosave` always targets the fixed autosave slot");
    int saveGameWarnings = 0;
    ActionSpec badSaveSpec = ActionWords.Parse(PartEWords("save game to slot1"), _ => saveGameWarnings++);
    Check(badSaveSpec.Verb == ActionVerb.Unknown && saveGameWarnings == 1,
        "a slot name that isn't quoted is refused with one friendly hint");

    Check(TriggerClassifier.Classify(parser.Parse("when game saves\n  print \"x\"").Events[0]).Kind ==
          TriggerKind.GameSaves,
        "`when game saves` classifies as its own trigger");
    Check(TriggerClassifier.Classify(parser.Parse("when game loads\n  print \"x\"").Events[0]).Kind ==
          TriggerKind.GameLoads,
        "`when game loads` classifies as its own trigger, not as `game starts`");

    ConditionNode slotCondition = PartECondition("save slot exists \"slot1\"");
    Check(slotCondition.Kind == ConditionKind.SaveSlotExists && slotCondition.Thing == "slot1",
        "`save slot exists \"slot1\"` parses before the generic `<thing> exists` shape");

    string partEProject = Path.Combine(Path.GetTempPath(), "event-manager-save-e-" + Guid.NewGuid().ToString("N"));
    try
    {
        // ---- save, two named slots and autosave are independent ----
        var contentRuntime = FreshEngine(new FakeWorld());
        contentRuntime.SaveProjectFolder = partEProject;
        contentRuntime.Variables.SetGlobal("Score", ValueBox.OfNumber(42));
        SaveGames.Result defaultSave = SaveGames.Save(contentRuntime, "");
        Check(defaultSave.Ok && defaultSave.Outcome == SaveGames.Outcome.Saved &&
              defaultSave.Slot == SaveFile.DefaultSlot &&
              SaveFile.Exists(partEProject, SaveFile.DefaultSlot),
            "`save game` writes the default slot under the project's Saves folder");

        contentRuntime.Variables.SetGlobal("Score", ValueBox.OfNumber(7));
        SaveGames.Result namedSave = SaveGames.Save(contentRuntime, "slot1");
        contentRuntime.Variables.SetGlobal("Score", ValueBox.OfNumber(99));
        SaveGames.Result autoSave = SaveGames.Autosave(contentRuntime);
        Check(namedSave.Ok && namedSave.Slot == "slot1" &&
              autoSave.Ok && autoSave.Slot == SaveFile.AutosaveSlot &&
              SaveFile.Exists(partEProject, "slot1") &&
              SaveFile.Exists(partEProject, SaveFile.AutosaveSlot),
            "a named slot and the autosave slot are separate files beside the default");

        SaveVariable defaultScore = SaveFile.TryRead(partEProject, SaveFile.DefaultSlot).Data.Globals
            .Find(variable => variable.Name == "Score");
        SaveVariable namedScore = SaveFile.TryRead(partEProject, "slot1").Data.Globals
            .Find(variable => variable.Name == "Score");
        SaveVariable autoScore = SaveFile.TryRead(partEProject, SaveFile.AutosaveSlot).Data.Globals
            .Find(variable => variable.Name == "Score");
        Check(defaultScore != null && defaultScore.Number == 42 &&
              namedScore != null && namedScore.Number == 7 &&
              autoScore != null && autoScore.Number == 99,
            "each slot keeps its own globals: writing slot1 and autosave never touches default");

        // ---- loading restores the slot and raises `when game loads` ----
        var loadRuntime = FreshEngine(new FakeWorld());
        loadRuntime.SaveProjectFolder = partEProject;
        loadRuntime.Variables.SetGlobal("Score", ValueBox.OfNumber(0));
        loadRuntime.AddSheet(new FakeActor("LoadListener"), parser.Parse(
            "when game loads\n  set LoadSeen to LoadSeen + 1"), "LoadListener");
        SaveGames.Result defaultLoad = SaveGames.Load(loadRuntime, "");
        Check(defaultLoad.Ok && defaultLoad.Outcome == SaveGames.Outcome.Loaded &&
              loadRuntime.Variables.GetGlobal("Score").AsNumber() == 42,
            "`load game` restores the default slot's globals");
        loadRuntime.Tick(0);
        Check(loadRuntime.Variables.GetGlobal("LoadSeen").AsNumber() == 1,
            "`when game loads` runs after the restore, on the restored sheets");

        SaveGames.Load(loadRuntime, "slot1");
        Check(loadRuntime.Variables.GetGlobal("Score").AsNumber() == 7,
            "`load game from \"slot1\"` restores that slot instead of the default");
        SaveGames.Load(loadRuntime, SaveFile.AutosaveSlot);
        Check(loadRuntime.Variables.GetGlobal("Score").AsNumber() == 99,
            "`load game from \"autosave\"` resumes the checkpoint slot");

        // ---- `save slot exists` reads the disk ----
        var slotContext = new EventContext { Runtime = contentRuntime, Variables = contentRuntime.Variables };
        Check(Conditions.Evaluate(PartECondition("save slot exists \"default\""), slotContext) &&
              Conditions.Evaluate(PartECondition("save slot exists \"slot1\""), slotContext) &&
              !Conditions.Evaluate(PartECondition("save slot exists \"never\""), slotContext),
            "`save slot exists` is true only for slots with a file");
        var noFolderRuntime = FreshEngine(new FakeWorld());
        Check(!Conditions.Evaluate(PartECondition("save slot exists \"default\""),
                new EventContext { Runtime = noFolderRuntime, Variables = noFolderRuntime.Variables }),
            "a runtime with no project folder answers `save slot exists` with no instead of throwing");

        // ---- `when game saves` fires after the write ----
        var saveTriggerRuntime = FreshEngine(new FakeWorld());
        saveTriggerRuntime.SaveProjectFolder = partEProject;
        saveTriggerRuntime.AddSheet(new FakeActor("SaveListener"), parser.Parse(
            "when game saves\n  set SaveSeen to SaveSeen + 1"), "SaveListener");
        SaveGames.Result triggerSave = SaveGames.Save(saveTriggerRuntime, "event");
        saveTriggerRuntime.Tick(0);
        Check(triggerSave.Ok && saveTriggerRuntime.Variables.GetGlobal("SaveSeen").AsNumber() == 1,
            "`when game saves` fires once with the slot that was just written");

        // ---- delete, and the errors that leave the game alone ----
        SaveGames.Result deleted = SaveGames.Delete(contentRuntime, "slot1");
        SaveGames.Result deletedAgain = SaveGames.Delete(contentRuntime, "slot1");
        Check(deleted.Ok && deleted.Outcome == SaveGames.Outcome.Deleted &&
              !SaveFile.Exists(partEProject, "slot1") &&
              !deletedAgain.Ok && deletedAgain.Outcome == SaveGames.Outcome.Missing,
            "`delete save` removes the file, and deleting it again reports that it is gone");

        double scoreBeforeErrors = loadRuntime.Variables.GetGlobal("Score").AsNumber();
        var errorWarnings = new List<string>();
        SaveGames.Result missingLoad = SaveGames.Load(loadRuntime, "absent", null, null,
            message => errorWarnings.Add(message));
        Check(!missingLoad.Ok && missingLoad.Outcome == SaveGames.Outcome.Missing &&
              errorWarnings.Count == 1 &&
              loadRuntime.Variables.GetGlobal("Score").AsNumber() == scoreBeforeErrors,
            "loading a slot that isn't there warns and leaves the running game alone");

        File.WriteAllText(SaveFile.PathFor(partEProject, "broken"), "{ this is not a save");
        SaveGames.Result brokenLoad = SaveGames.Load(loadRuntime, "broken", null, null,
            message => errorWarnings.Add(message));
        Check(!brokenLoad.Ok && brokenLoad.Outcome == SaveGames.Outcome.Damaged &&
              loadRuntime.Variables.GetGlobal("Score").AsNumber() == scoreBeforeErrors,
            "a damaged save is reported without half-loading it");

        File.WriteAllText(SaveFile.PathFor(partEProject, "future"),
            "{\"format\":\"" + SaveFile.FormatName + "\",\"version\":999}");
        SaveGames.Result futureLoad = SaveGames.Load(loadRuntime, "future", null, null,
            message => errorWarnings.Add(message));
        Check(!futureLoad.Ok && futureLoad.Outcome == SaveGames.Outcome.NewerVersion &&
              loadRuntime.Variables.GetGlobal("Score").AsNumber() == scoreBeforeErrors,
            "a save from a newer schema is refused, not guessed at");

        File.WriteAllText(SaveFile.PathFor(partEProject, "old"),
            "{\"format\":\"" + SaveFile.FormatName + "\",\"version\":0," +
            "\"globals\":[{\"name\":\"Score\",\"kind\":\"number\",\"number\":5}]}");
        var oldWarnings = new List<string>();
        SaveGames.Result oldLoad = SaveGames.Load(loadRuntime, "old", null, null,
            message => oldWarnings.Add(message));
        Check(oldLoad.Ok && oldLoad.Outcome == SaveGames.Outcome.Loaded &&
              loadRuntime.Variables.GetGlobal("Score").AsNumber() == 5 &&
              oldWarnings.Count == 1,
            "an older schema loads with one migration warning");

        var refusedData = new SaveData { Scene = new SaveScene { Name = "NoSuchScene" } };
        SaveFile.Write(partEProject, "refused", refusedData);
        var refusedWarnings = new List<string>();
        SaveGames.Result refusedLoad = SaveGames.Load(loadRuntime, "refused",
            _ => false, null, message => refusedWarnings.Add(message));
        Check(refusedLoad.Outcome == SaveGames.Outcome.Refused && !refusedLoad.Ok &&
              refusedWarnings.Count == 1 &&
              loadRuntime.Variables.GetGlobal("Score").AsNumber() == 5,
            "a save whose scene is gone is refused before anything is changed");

        SaveGames.Result noFolderSave = SaveGames.Save(FreshEngine(new FakeWorld()), "anything");
        Check(!noFolderSave.Ok && noFolderSave.Outcome == SaveGames.Outcome.Failed,
            "saving with no project folder fails with a message instead of throwing");

        // ---- a sheet and its local variables travel through the coordinator ----
        var actorWriter = FreshEngine(new FakeWorld());
        actorWriter.SaveProjectFolder = partEProject;
        var heroWriter = new FakeActor("Hero");
        ProgramFile heroProgram = parser.Parse("when game starts\n  set my Hp to 10");
        actorWriter.AddSheet(heroWriter, heroProgram, "Hero");
        actorWriter.Variables.SetLocal(heroWriter, "Hp", ValueBox.OfNumber(3));
        SaveGames.Result actorSave = SaveGames.Save(actorWriter, "actor");
        SaveFileResult actorRead = SaveFile.TryRead(partEProject, "actor");
        SaveActor savedHero = actorRead.Data.Actors.Find(actor => actor.Actor == "Hero");
        SaveVariable savedHp = savedHero?.Variables.Find(variable => variable.Name == "Hp");
        Check(actorSave.Ok && savedHero != null && savedHero.Source == "Hero" &&
              savedHp != null && savedHp.Number == 3,
            "`save game` captures each sheet's source and per-actor variables");

        var actorReader = FreshEngine(new FakeWorld());
        actorReader.SaveProjectFolder = partEProject;
        var heroReader = new FakeActor("Hero");
        actorReader.AddSheet(heroReader, heroProgram, "Hero");
        SaveGames.Result actorLoad = SaveGames.Load(actorReader, "actor", null, null, null,
            name => name == "Hero" ? heroReader : null,
            source => source == "Hero" ? heroProgram : null);
        Check(actorLoad.Ok && actorReader.Variables.GetLocal(heroReader, "Hp").AsNumber() == 3,
            "`load game` puts a saved sheet's local variables back on the reloaded actor");

        // ---- `save stats` / `load stats` remain the in-memory checkpoint ----
        var statsRuntime = FreshEngine(new FakeWorld());
        statsRuntime.AddSheet(new FakeActor("Stats"), parser.Parse(
            "when game starts\n  set StatsProbe to 5\n  save stats\nwhen every 1 seconds\n  load stats"),
            "Stats");
        statsRuntime.SessionStarted();
        statsRuntime.Tick(0);
        statsRuntime.Variables.SetGlobal("StatsProbe", ValueBox.OfNumber(0));
        statsRuntime.Tick(1);
        Check(statsRuntime.Variables.GetGlobal("StatsProbe").AsNumber() == 5,
            "`save stats` / `load stats` still checkpoint globals in memory beside the disk saves");
    }
    finally
    {
        if (Directory.Exists(partEProject))
            Directory.Delete(partEProject, true);
    }
}

// ------------------------------------------------------------------
// Task 30 Part F - the whole round trip through a slot, on a clean scene
// ------------------------------------------------------------------
// Parts B-E test the halves directly. This block saves a run through `SaveGames.Save`,
// reads it back through `SaveGames.Load` into a scene that has never seen the hero, and
// checks the pieces the done-when names together: globals, per-object values, bag,
// equipment, the prefab hero and its weapon child, a missing saved actor beside an extra
// scene actor, and a hot reload after the restore. The old-schema, damaged-file and
// two-slot-isolation cases live in the Part E block above.
{
    string partFProject = Path.Combine(Path.GetTempPath(), "event-manager-save-f-" + Guid.NewGuid().ToString("N"));
    try
    {
        var sourceWorld = new FakeWorld();
        var sourceRuntime = FreshEngine(sourceWorld);
        sourceRuntime.SaveProjectFolder = partFProject;

        var fHero = new FakeActor("Hero");
        var weapon = new FakeActor("Hero Sword");
        var ghost = new FakeActor("Ghost");
        sourceWorld.AddActor(fHero);
        sourceWorld.AddActor(weapon);
        sourceWorld.AddActor(ghost);

        ProgramFile heroProgram = parser.Parse(
            "when me appears\n  add 1 to Appears\nwhen game starts\n  set my Health to 10\n  set my Lives to 3");
        ProgramFile weaponProgram = parser.Parse("when game starts\n  set my Damage to 5");
        ProgramFile ghostProgram = parser.Parse("when game starts\n  set my Health to 1");
        SheetInstance heroSheet = sourceRuntime.AddSheet(fHero, heroProgram, "Hero");
        sourceRuntime.AddSheet(weapon, weaponProgram, "HeroSword");
        sourceRuntime.AddSheet(ghost, ghostProgram, "Ghost");
        heroSheet.CurrentState = "attack";

        sourceRuntime.MarkSpawnedRoot(fHero, "Hero", SaveSpawned.KindPrefab);
        sourceRuntime.MarkSpawned(weapon, "Hero");
        sourceRuntime.Variables.SetLocal(fHero, "Health", ValueBox.OfNumber(80));
        sourceRuntime.Variables.SetLocal(weapon, "Damage", ValueBox.OfNumber(12));
        sourceRuntime.BagAdd(fHero, "Potion");
        sourceRuntime.BagAdd(fHero, "Potion");
        sourceRuntime.BagAdd(fHero, "Sword");
        sourceRuntime.EquipItem(fHero, "Sword");

        sourceRuntime.Variables.SetGlobal("Score", ValueBox.OfNumber(42));
        sourceRuntime.Variables.SetGlobal("Title", ValueBox.OfText("Run 2"));
        sourceRuntime.Variables.SetGlobal("HasKey", ValueBox.OfBoolean(true));
        sourceRuntime.Variables.SetGlobal("Time Elapsed", ValueBox.OfNumber(12.5));

        var heroPlace = new SaveTransform
        {
            Position = new SaveVector { X = 1, Y = 2, Z = 3 },
            Orientation = new SaveQuaternion { X = 0.1, Y = 0.2, Z = 0.3, W = 0.9 },
            Scale = new SaveVector { X = 2, Y = 2, Z = 2 },
        };
        var weaponPlace = new SaveTransform { Position = new SaveVector { X = 4 } };
        var savedScene = new SaveScene { Name = "Level1" };
        savedScene.Additive.Add("HUD");

        SaveGames.Result partFSave = SaveGames.Save(sourceRuntime, "manual", savedScene,
            actor => actor == fHero ? heroPlace : weaponPlace,
            actor => actor != weapon);
        Check(partFSave.Ok && partFSave.Outcome == SaveGames.Outcome.Saved &&
              SaveFile.Exists(partFProject, "manual"),
            "the whole run writes one slot file");

        // The target has never seen Hero or its weapon. Bystander is the extra scene actor
        // the save never knew, and Ghost is the saved actor this scene cannot provide.
        var targetWorld = new FakeWorld();
        var targetRuntime = FreshEngine(targetWorld);
        targetRuntime.SaveProjectFolder = partFProject;
        var bystander = new FakeActor("Bystander");
        targetWorld.AddActor(bystander);
        ProgramFile bystanderProgram = parser.Parse("when game starts\n  set my Health to 5");
        targetRuntime.AddSheet(bystander, bystanderProgram, "Bystander");
        targetRuntime.Variables.SetLocal(bystander, "Health", ValueBox.OfNumber(77));
        targetRuntime.BagAdd(bystander, "Rations");
        targetRuntime.EquipItem(bystander, "Stick");
        targetRuntime.Variables.SetGlobal("Stale", ValueBox.OfNumber(99));

        var actors = new Dictionary<string, object>();
        var createdRoots = new List<string>();
        var reloadedScenes = new List<string>();
        var overlays = new List<string>();
        var partFWarnings = new List<string>();
        var appliedTransforms = new Dictionary<object, SaveTransform>();
        var appliedActive = new Dictionary<object, bool>();

        SaveGames.Result partFLoad = SaveGames.Load(targetRuntime, "manual",
            name =>
            {
                reloadedScenes.Add(name);
                return name == "Level1";
            },
            name => overlays.Add(name),
            message => partFWarnings.Add(message),
            name => actors.TryGetValue(name, out object found) ? found : null,
            source => source == "Hero" ? heroProgram : source == "HeroSword" ? weaponProgram : null,
            (actor, transform) => appliedTransforms[actor] = transform,
            (actor, active) => appliedActive[actor] = active,
            saved =>
            {
                var created = new FakeActor(saved.Name);
                targetWorld.AddActor(created);
                actors[saved.Name] = created;
                createdRoots.Add(saved.Name);
                if (saved.Name == "Hero")
                {
                    // The prefab brings its weapon child; the save only records the root.
                    var child = new FakeActor("Hero Sword");
                    targetWorld.AddActor(child);
                    actors["Hero Sword"] = child;
                }
                return created;
            },
            (actor, saved) => { },
            (actor, parent) => { });

        FakeActor loadedHero = (FakeActor)actors["Hero"];
        FakeActor loadedWeapon = (FakeActor)actors["Hero Sword"];
        SheetInstance loadedHeroSheet = targetRuntime.FindSheetFor(loadedHero);
        Check(partFLoad.Ok && partFLoad.Outcome == SaveGames.Outcome.Loaded &&
              reloadedScenes.Count == 1 && reloadedScenes[0] == "Level1" &&
              overlays.Count == 1 && overlays[0] == "HUD",
            "a slot loads into a clean scene, reloading the level and its overlay first");

        Check(createdRoots.Count == 1 && createdRoots[0] == "Hero" &&
              targetRuntime.SpawnKindOf(loadedHero) == SaveSpawned.KindPrefab &&
              targetRuntime.SpawnedFrom(loadedWeapon) == "Hero",
            "the prefab hero is recreated and its weapon child comes back with it");

        Check(targetRuntime.Variables.GetGlobal("Score").AsNumber() == 42 &&
              targetRuntime.Variables.GetGlobal("Title").AsText() == "Run 2" &&
              targetRuntime.Variables.GetGlobal("HasKey").AsBoolean() &&
              !targetRuntime.Variables.HasGlobal("Stale"),
            "the loaded slot replaces the scene's globals with the saved ones");

        Check(targetRuntime.Variables.GetLocal(loadedHero, "Health").AsNumber() == 80 &&
              targetRuntime.Variables.GetLocal(loadedWeapon, "Damage").AsNumber() == 12,
            "per-object values come back on the recreated hero and its weapon child");
        Check(targetRuntime.BagCount(loadedHero, "Potion") == 2 &&
              targetRuntime.BagCount(loadedHero, "Sword") == 1 &&
              targetRuntime.IsEquipped(loadedHero, "Sword"),
            "the hero's bag and equipped sword come back from the slot");
        Check(loadedHeroSheet != null && loadedHeroSheet.CurrentState == "attack" &&
              appliedTransforms[loadedHero].Position.Z == 3 &&
              !appliedActive[loadedWeapon],
            "the loaded hero keeps its state, place and active flag");

        Check(partFWarnings.Count == 1 &&
              partFWarnings[0].Contains("Ghost", StringComparison.Ordinal),
            "a saved actor the scene cannot provide warns once and the rest still loads");
        Check(targetRuntime.Variables.GetLocal(bystander, "Health").AsNumber() == 77 &&
              targetRuntime.BagCount(bystander, "Rations") == 1 &&
              targetRuntime.IsEquipped(bystander, "Stick"),
            "an actor the save never knew keeps the scene's own values");

        targetRuntime.Tick(1);
        Check(targetRuntime.Variables.GetGlobal("Appears").AsNumber() == 0,
            "a loaded hero does not re-run `when me appears`");

        // A hot reload swaps the tree but keeps the restored store, bag and equipment.
        targetRuntime.SwapSheetProgram(loadedHeroSheet, parser.Parse(
            "when me appears\n  add 1 to Appears\nwhen game starts\n  set my Health to 10\n  set my Lives to 1"));
        Check(targetRuntime.Variables.GetLocal(loadedHero, "Health").AsNumber() == 80 &&
              targetRuntime.BagCount(loadedHero, "Potion") == 2 &&
              targetRuntime.IsEquipped(loadedHero, "Sword") &&
              targetRuntime.Variables.GetGlobal("Score").AsNumber() == 42,
            "a hot reload after a load keeps every restored global, local, bag stack and item");
    }
    finally
    {
        if (Directory.Exists(partFProject))
            Directory.Delete(partFProject, true);
    }
}
    }
}
