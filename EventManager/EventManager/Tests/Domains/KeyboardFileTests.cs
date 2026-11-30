using Game;

// Task 57: the shipped Keyboard.events factory table and the optional keyboard.ini override
// store, driven through EventRuntime.SessionStarted the way the game starts a session.
partial class Program
{
    static void RunKeyboardFileTests()
    {
        var shippedDefaults = new (string Action, string P1, string P2)[]
        {
            ("Turn Left", "Left Arrow", "A"), ("Turn Right", "Right Arrow", "D"),
            ("Move Forward", "Up Arrow", "W"), ("Move Backward", "Down Arrow", "S"),
            ("Shoot", "Space", "Left Ctrl"), ("Sprint", "Left Shift", "Left Alt"),
            ("Reload", "R", "Q"), ("Weapon 1", "1", "4"),
            ("Weapon 2", "2", "5"), ("Weapon 3", "3", "6"),
        };
        string shippedKeyboardPath = Path.Combine("Source", "Game", "GameFiles", "Keyboard.events");

        string root = Path.Combine(Path.GetTempPath(), "eventmanager-keyboard-" + Guid.NewGuid().ToString("N"));
        string gameFiles = Path.Combine(root, "GameFiles");
        string overrideRoot = Path.Combine(root, "override");
        string overrideGameFiles = Path.Combine(overrideRoot, "GameFiles");
        Directory.CreateDirectory(gameFiles);
        Directory.CreateDirectory(overrideGameFiles);
        Directory.CreateDirectory(Path.Combine(root, "no-overrides"));
        try
        {
            File.Copy(shippedKeyboardPath, Path.Combine(gameFiles, "Keyboard.events"));
            File.Copy(shippedKeyboardPath, Path.Combine(overrideGameFiles, "Keyboard.events"));

            // ---- 1. The shipped .events table is the factory map ----
            var factoryEngine = FreshEngine(new FakeWorld());
            factoryEngine.GameFilesFolder = gameFiles;
            factoryEngine.SessionStarted();
            bool factoryMatches = true;
            foreach (var expected in shippedDefaults)
            {
                factoryMatches &= factoryEngine.Input.KeyFor(1, expected.Action) == expected.P1;
                factoryMatches &= factoryEngine.Input.KeyFor(2, expected.Action) == expected.P2;
            }
            Check(factoryMatches, "Keyboard.events fills all twenty factory keys on a fresh session");

            // ---- 2. keyboard.ini overrides, and the project-root copy wins ----
            File.WriteAllText(Path.Combine(overrideGameFiles, "keyboard.ini"), "[player1]\nshoot = G\n");
            File.WriteAllText(Path.Combine(overrideRoot, "keyboard.ini"),
                "; a player's own keys\n[player1]\nshoot = F\nweapon 1 = R\n\n[player2]\nshoot = J\n");
            var overrideEngine = FreshEngine(new FakeWorld());
            overrideEngine.GameFilesFolder = overrideGameFiles;
            overrideEngine.SaveProjectFolder = overrideRoot;
            var overrideWarnings = new List<string>();
            overrideEngine.OnRuntimeWarning = overrideWarnings.Add;
            overrideEngine.SessionStarted();
            Check(overrideEngine.Input.KeyFor(1, "Shoot") == "F" &&
                  overrideEngine.Input.KeyFor(1, "Weapon 1") == "R" &&
                  overrideEngine.Input.KeyFor(2, "Shoot") == "J" &&
                  overrideEngine.Input.KeyFor(1, "Turn Left") == "Left Arrow" &&
                  overrideEngine.Input.KeyFor(2, "Turn Left") == "A",
                "keyboard.ini overrides the keys it names, the project-root copy wins, and the rest stay factory");
            Check(overrideWarnings.Count == 0, "a well-formed keyboard.ini warns nothing");

            // The applied keys are also the `Player1 ShootKey` globals, so the options menu's
            // scene-start `load bindings` reads the hand-edited file back instead of undoing it.
            var menuWorld = new FakeWorld();
            var menuEngine = FreshEngine(menuWorld);
            menuEngine.GameFilesFolder = overrideGameFiles;
            menuEngine.SaveProjectFolder = overrideRoot;
            menuEngine.SessionStarted();
            var menuActor = new FakeActor("Options");
            menuWorld.AddActor(menuActor);
            menuEngine.AddSheet(menuActor, new EventParser().Parse("when me appears\n  load bindings"));
            menuEngine.Tick(0);
            Check(menuEngine.Variables.GetGlobal("Player1 ShootKey").AsText() == "F" &&
                  menuEngine.Variables.GetGlobal("Player2 ShootKey").AsText() == "J" &&
                  menuEngine.Input.KeyFor(1, "Shoot") == "F" &&
                  menuEngine.Input.KeyFor(2, "Shoot") == "J",
                "keyboard.ini keys reach the PlayerN <Action>Key globals, so `load bindings` keeps them");

            // A project with no root copy reads the Saves/ fallback.
            string savesRoot = Path.Combine(root, "saves-project");
            Directory.CreateDirectory(Path.Combine(savesRoot, "Saves"));
            File.WriteAllText(Path.Combine(savesRoot, "Saves", "keyboard.ini"), "[player1]\nshoot = S\n");
            var savesEngine = FreshEngine(new FakeWorld());
            savesEngine.GameFilesFolder = gameFiles;
            savesEngine.SaveProjectFolder = savesRoot;
            savesEngine.SessionStarted();
            Check(savesEngine.Input.KeyFor(1, "Shoot") == "S" &&
                  savesEngine.Input.KeyFor(1, "Reload") == "R",
                "keyboard.ini is found under Saves/ when the project root has none");

            // ---- 3. Bad lines warn and are skipped, never throw ----
            string badRoot = Path.Combine(root, "bad");
            Directory.CreateDirectory(badRoot);
            File.WriteAllText(Path.Combine(badRoot, "keyboard.ini"),
                "[player3]\nshoot = F\n[player2]\nnonsense = K\nshoot = F1\nshoot\n");
            var badEngine = FreshEngine(new FakeWorld());
            badEngine.GameFilesFolder = gameFiles;
            badEngine.SaveProjectFolder = badRoot;
            var badWarnings = new List<string>();
            badEngine.OnRuntimeWarning = badWarnings.Add;
            badEngine.SessionStarted();
            Check(badWarnings.Count == 5 &&
                  badWarnings.Any(message => message.Contains("player3")) &&
                  badWarnings.Any(message => message.Contains("nonsense")) &&
                  badWarnings.Any(message => message.Contains("F1")) &&
                  badEngine.Input.KeyFor(2, "Shoot") == "Left Ctrl",
                "each bad keyboard.ini line warns and is skipped, leaving the factory key");

            // ---- 4. Missing and broken files degrade gracefully ----
            string emptyFolder = Path.Combine(root, "empty");
            Directory.CreateDirectory(emptyFolder);
            var noSheetEngine = FreshEngine(new FakeWorld());
            noSheetEngine.GameFilesFolder = emptyFolder;
            var noSheetWarnings = new List<string>();
            noSheetEngine.OnRuntimeWarning = noSheetWarnings.Add;
            noSheetEngine.SessionStarted();
            noSheetEngine.SessionStarted();
            Check(noSheetWarnings.Count == 1 && noSheetEngine.Input.KeyFor(1, "Shoot") == "",
                "a missing Keyboard.events warns once and leaves player keys unbound");

            string brokenFolder = Path.Combine(root, "broken");
            Directory.CreateDirectory(brokenFolder);
            File.WriteAllText(Path.Combine(brokenFolder, "Keyboard.events"), "set Player1 ShootKey\n");
            var brokenEngine = FreshEngine(new FakeWorld());
            brokenEngine.GameFilesFolder = brokenFolder;
            var brokenWarnings = new List<string>();
            brokenEngine.OnRuntimeWarning = brokenWarnings.Add;
            brokenEngine.SessionStarted();
            Check(brokenWarnings.Count == 1 && brokenWarnings[0].Contains("doesn't parse") &&
                  brokenEngine.Input.KeyFor(1, "Shoot") == "",
                "a broken Keyboard.events warns with the parse error and does not throw");

            var noIniEngine = FreshEngine(new FakeWorld());
            noIniEngine.GameFilesFolder = gameFiles;
            noIniEngine.SaveProjectFolder = Path.Combine(root, "no-overrides");
            var noIniWarnings = new List<string>();
            noIniEngine.OnRuntimeWarning = noIniWarnings.Add;
            noIniEngine.SessionStarted();
            Check(noIniWarnings.Count == 0 && noIniEngine.Input.KeyFor(1, "Shoot") == "Space",
                "a missing keyboard.ini is no overrides and warns nothing");

            // ---- 5. `rebind` writes keyboard.ini, and a new session reads it back ----
            var writeWorld = new FakeWorld();
            var writer = FreshEngine(writeWorld);
            writer.GameFilesFolder = overrideGameFiles;
            writer.SaveProjectFolder = overrideRoot;
            writer.SessionStarted();
            var options = new FakeActor("Options");
            writeWorld.AddActor(options);
            writer.AddSheet(options, new EventParser().Parse("when me appears\n  rebind player 2 Shoot"));
            writer.Tick(0);
            Check(writer.TryCompleteCapture("K", null), "`rebind` captures the next key");
            string iniPath = Path.Combine(overrideRoot, "keyboard.ini");
            string written = File.ReadAllText(iniPath);
            Check(written.Contains("[player2]") && written.Contains("shoot = K"),
                "`rebind` writes the captured key to keyboard.ini");

            var relaunchEngine = FreshEngine(new FakeWorld());
            relaunchEngine.GameFilesFolder = overrideGameFiles;
            relaunchEngine.SaveProjectFolder = overrideRoot;
            relaunchEngine.SessionStarted();
            Check(relaunchEngine.Input.KeyFor(2, "Shoot") == "K" &&
                  relaunchEngine.Input.KeyFor(1, "Shoot") == "F",
                "a relaunch reads the rewritten keyboard.ini and keeps the player's choice");
        }
        finally
        {
            try
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
            catch (IOException)
            {
                // A leftover temp folder must not fail the suite.
            }
        }
    }
}
