using Game;

// Fixtures and helpers that more than one domain file uses. Before the split these were locals
// of the single top-level Main; the assignments still run in their original place, so ordering
// is unchanged.
partial class Program
{
    // Tokenises one action line and returns its words.
    static List<Token> RawWords(EventParser parser, string source)
    {
        var program = parser.Parse(source);
        var raw = (RawActionNode)program.Events[0].Body[0].Statement!;
        return raw.Words;
    }

    // Builds the token list a hand-written action line would lex to.
    static List<Token> LooseWords(params string[] words)
    {
        var tokens = new List<Token>();
        foreach (string word in words)
        {
            var token = new Token { Type = TokenType.Word, Text = word, Line = 2 };
            if (double.TryParse(word, out double number))
            {
                token.Type = TokenType.Number;
                token.Number = number;
            }
            tokens.Add(token);
        }
        return tokens;
    }

    // Every raw action line a sheet file declares, parsed to specs.
    static List<ActionSpec> SpecsOf(ProgramFile file)
    {
        var specs = new List<ActionSpec>();
        foreach (var ev in file.Events)
            foreach (var line in ev.Body)
                if (line.Statement is RawActionNode raw)
                {
                    var spec = ActionWords.Parse(raw.Words, _ => { });
                    if (spec.Verb != ActionVerb.Unknown)
                        specs.Add(spec);
                }
        return specs;
    }

    static EventParser parser;
    static FakeActor bomb;
    static EventParser actionParser;
    static string actionHint;
    static Action<string> GrabHint;
    static List<ActionSpec> barracksSpecs;
    static ProgramFile arcadeEnemyProgram;
}
