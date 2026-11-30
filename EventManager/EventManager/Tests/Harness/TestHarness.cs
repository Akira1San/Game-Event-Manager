using Game;
using System.Text;

// Assertion helpers, shared fixtures and the pass/fail counters behind the EventManager test
// suite. Program.cs calls these from its top-level statements.
partial class Program
{
    static int passed;
    static int failed;

    // Records one assertion as a pass or a fail.
    static void Check(bool condition, string name)
    {
        if (condition)
        {
            passed++;
            Console.WriteLine($"PASS  {name}");
        }
        else
        {
            failed++;
            Console.WriteLine($"FAIL  {name}");
        }
    }

    // Compares two strings and prints both when they differ.
    static void CheckStrings(string expected, string actual, string name)
    {
        if (expected == actual)
        {
            passed++;
            Console.WriteLine($"PASS  {name}");
        }
        else
        {
            failed++;
            Console.WriteLine($"FAIL  {name}");
            Console.WriteLine($"  expected: {expected}");
            Console.WriteLine($"  actual:   {actual}");
        }
    }

    // Renders tokens as Word:x|Number:1 style text for assertions.
    static string Describe(List<Token> tokens)
    {
        var sb = new StringBuilder();
        foreach (var token in tokens)
        {
            if (sb.Length > 0)
                sb.Append('|');
            sb.Append(token.ToString());
        }
        return sb.ToString();
    }

    // Asserts that the lexer rejects a source with a friendly message.
    static void ExpectError(string source, string mustContain, string name)
    {
        try
        {
            new EventLexer().Tokenize(source);
            failed++;
            Console.WriteLine($"FAIL  {name} (no error was thrown)");
        }
        catch (LexException e)
        {
            Check(e.Message.Contains(mustContain, StringComparison.OrdinalIgnoreCase), $"{name} -> {e.Message}");
        }
        catch (Exception e)
        {
            failed++;
            Console.WriteLine($"FAIL  {name} (wrong error type: {e.GetType().Name}: {e.Message})");
        }
    }

    // Asserts that the parser rejects a source with a friendly message.
    static void ExpectParseError(string source, string mustContain, string name)
    {
        try
        {
            new EventParser().Parse(source);
            failed++;
            Console.WriteLine($"FAIL  {name} (no error was thrown)");
        }
        catch (ParseException e)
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

    // Finds a repository file by walking up from the build output.
    static string FindUpward(string fileName)
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 12; i++)
        {
            var candidate = Path.Combine(dir, fileName);
            if (File.Exists(candidate))
                return candidate;
            dir = Path.GetFullPath(Path.Combine(dir, ".."));
        }
        throw new FileNotFoundException($"could not find {fileName} above {AppContext.BaseDirectory}");
    }

    // Finds a repository file by walking up from the build output.
    static string FindUpward2(string fileName)
    {
        var dir3 = AppContext.BaseDirectory;
        for (int i = 0; i < 12; i++)
        {
            var candidate = Path.Combine(dir3, fileName);
            if (File.Exists(candidate))
                return candidate;
            dir3 = Path.GetFullPath(Path.Combine(dir3, ".."));
        }
        throw new FileNotFoundException($"could not find {fileName} above {AppContext.BaseDirectory}");
    }

    // Joins token words with spaces, which is what the raw-action hook records.
    static string J(List<Token> words)
    {
        var parts = new System.Text.StringBuilder();
        foreach (var w in words)
        {
            if (parts.Length > 0)
                parts.Append(' ');
            parts.Append(w.Text);
        }
        return parts.ToString();
    }

    // Builds an EventRuntime wired to a fake world.
    static EventRuntime FreshEngine(FakeWorld world)
    {
        var engine = new EventRuntime();
        engine.World = world;
        return engine;
    }

    // Task 57: the factory key bindings are data, not C#. Runs the shipped Keyboard.events
    // `when game starts` block the way the game does, then reads its globals into the map.
    static void LoadShippedKeyboard(EventRuntime engine, FakeWorld world)
    {
        var keyboard = new FakeActor("Keyboard");
        world.AddActor(keyboard);
        engine.AddSheet(keyboard, new EventParser().Parse(
            File.ReadAllText(Path.Combine("Source", "Game", "GameFiles", "Keyboard.events"))));
        engine.SessionStarted();
        engine.Tick(0);
        engine.Input.LoadFrom(engine.Variables);
    }

    // Clears the self-test bookkeeping between cases.
    static void ResetSelfTest()
    {
        SelfTest.Cases.Clear();
        SelfTest.TestPassed = 0;
        SelfTest.TestFailed = 0;
        SelfTest.SelfTestEndsRaises = 0;
        SelfTest.TimeoutSeconds = 5.0;
    }

}
