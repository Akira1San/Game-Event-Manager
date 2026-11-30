using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Game
{
    /// <summary>
    /// The optional <c>keyboard.ini</c> override store (Task 57 Part C).
    ///
    /// The shipped <c>GameFiles/Keyboard.events</c> is the factory table a project edits;
    /// this file is the player's own copy. Startup order is factory globals →
    /// <c>Input.LoadFrom</c> (saved bindings) → this file, so the last key a player chose in
    /// game wins. <c>rebind</c> writes the whole table back here, so the choice survives a
    /// relaunch without the settings menu or a rebuild.
    ///
    /// Plain <c>System.IO</c>, no Flax: a typo warns and is skipped, and a missing file is
    /// simply no overrides. Nothing in here ever throws at the caller.
    /// </summary>
    public static class KeyboardFile
    {
        public const string FileName = "keyboard.ini";

        /// <summary>
        /// The file to read and write: an existing one at the project root, then beside the
        /// GameFiles sheets, then under <c>Saves/</c>; when none exists yet, the write target is
        /// <c>&lt;project&gt;/Saves/keyboard.ini</c> (or beside the sheets when there is no project
        /// folder). Empty means the runtime has nowhere to look, which is "no overrides".
        /// </summary>
        public static string Locate(string projectFolder, string gameFilesFolder)
        {
            var candidates = new List<string>();
            Add(candidates, projectFolder, FileName);
            Add(candidates, gameFilesFolder, FileName);
            Add(candidates, projectFolder, Path.Combine("Saves", FileName));
            foreach (string candidate in candidates)
                if (File.Exists(candidate))
                    return candidate;
            if (!string.IsNullOrEmpty(projectFolder))
                return Path.Combine(projectFolder, "Saves", FileName);
            if (!string.IsNullOrEmpty(gameFilesFolder))
                return Path.Combine(gameFilesFolder, FileName);
            return "";
        }

        private static void Add(List<string> candidates, string folder, string relative)
        {
            if (!string.IsNullOrEmpty(folder))
                candidates.Add(Path.Combine(folder, relative));
        }

        /// <summary>
        /// Reads <c>[playerN]</c> sections of <c>action = key</c> into the per-player map.
        /// Returns one message per line it skipped, so the caller can warn without the session
        /// failing: an unknown section, an unknown action, an unknown key (outside the input
        /// scan set, so it could never fire) or a malformed line.
        ///
        /// When <paramref name="variables"/> is given, each applied key is also written to its
        /// <c>PlayerN &lt;Action&gt;Key</c> global. Without that, a hand-edited file would only
        /// reach the map, and the options menu's <c>load bindings</c> (which reads those globals)
        /// would put the stale saved keys back for the rest of the session.
        /// </summary>
        public static List<string> Load(string path, PlayerInput input, EventVariables variables = null)
        {
            var warnings = new List<string>();
            if (input == null || string.IsNullOrEmpty(path) || !File.Exists(path))
                return warnings;
            string[] lines;
            try
            {
                lines = File.ReadAllLines(path);
            }
            catch (Exception error)
            {
                warnings.Add($"I couldn't read {FileName} — {error.Message}. The saved keys from `save bindings` still apply.");
                return warnings;
            }
            int player = 0;
            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index].Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#')
                    continue;
                int lineNumber = index + 1;
                if (line[0] == '[')
                {
                    if (line[line.Length - 1] != ']' || !TryReadPlayer(line.Substring(1, line.Length - 2), out player))
                    {
                        player = 0;
                        warnings.Add($"{FileName}, line {lineNumber}: I don't know the section \u201C{line}\u201D — keyboard.ini has [player1] and [player2].");
                    }
                    continue;
                }
                int equals = line.IndexOf('=');
                if (equals <= 0)
                {
                    warnings.Add($"{FileName}, line {lineNumber}: I expected `action = key`, like `shoot = F`, and skipped it.");
                    continue;
                }
                if (player == 0)
                {
                    warnings.Add($"{FileName}, line {lineNumber}: \u201C{line}\u201D comes before a [playerN] section, so I skipped it.");
                    continue;
                }
                string writtenAction = line.Substring(0, equals).Trim();
                string key = line.Substring(equals + 1).Trim();
                if (key.Length == 0)
                {
                    warnings.Add($"{FileName}, line {lineNumber}: \u201C{writtenAction}\u201D has no key after `=`, so I skipped it.");
                    continue;
                }
                if (!PlayerInput.TryReadAction(writtenAction, out string action))
                {
                    warnings.Add($"{FileName}, line {lineNumber}: \u201C{writtenAction}\u201D is not an action — the actions are {PlayerInput.ActionNames()}.");
                    continue;
                }
                if (!IsKnownKey(key))
                {
                    warnings.Add($"{FileName}, line {lineNumber}: \u201C{key}\u201D is not a key the input scan polls, so it would never fire — I skipped it.");
                    continue;
                }
                input.SetBinding(player, action, key);
                if (variables != null)
                    variables.SetGlobal(PlayerInput.SettingName(player, action), ValueBox.OfText(key.Trim()));
            }
            return warnings;
        }

        /// <summary>
        /// Writes the current map as <c>[player1]</c> / <c>[player2]</c> sections. Returns a
        /// message when the file could not be written, or "" on success; the in-memory binding
        /// already changed either way, so a read-only project only loses the persistence.
        /// </summary>
        public static string Save(string path, PlayerInput input)
        {
            if (input == null || string.IsNullOrEmpty(path))
                return "";
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                    Directory.CreateDirectory(folder);
                var text = new StringBuilder();
                text.AppendLine("; Player key bindings (Task 57) — written by `rebind` in game.");
                text.AppendLine("; Each line is `action = key`; delete this file to use Keyboard.events again.");
                for (int player = 1; player <= PlayerInput.MaxPlayers; player++)
                {
                    text.AppendLine();
                    text.AppendLine("[player" + player + "]");
                    foreach (InputAction entry in PlayerInput.Actions)
                    {
                        string key = input.KeyFor(player, entry.Name);
                        if (string.IsNullOrEmpty(key))
                            continue;
                        text.AppendLine(entry.Name.ToLowerInvariant() + " = " + key);
                    }
                }
                File.WriteAllText(path, text.ToString());
                return "";
            }
            catch (Exception error)
            {
                return $"I couldn't write {FileName} — {error.Message}. The rebind still applies this run.";
            }
        }

        /// <summary>
        /// Whether the input scan polls this key (Task 57 edge case): a key outside
        /// <see cref="ActionWords.KeyNamesForScanning"/> would bind and never fire, so a typo is
        /// warned about and skipped instead. The written digit form (<c>1</c>) matches the
        /// bridge's <c>D1</c>.
        /// </summary>
        public static bool IsKnownKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return false;
            string wanted = ActionWords.NormalizeKeyName(key.Trim());
            foreach (string name in ActionWords.KeyNamesForScanning)
                if (string.Equals(ActionWords.NormalizeKeyName(name), wanted, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static bool TryReadPlayer(string section, out int player)
        {
            player = 0;
            string text = section.Trim();
            if (text.Equals("player1", StringComparison.OrdinalIgnoreCase))
            {
                player = 1;
                return true;
            }
            if (text.Equals("player2", StringComparison.OrdinalIgnoreCase))
            {
                player = 2;
                return true;
            }
            return false;
        }
    }
}
