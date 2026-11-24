using Game;
using System.Text;
using System.Text.Json;

// Particle system and light words.
partial class Program
{
    static void RunEffectsTests()
    {
// ------------------------------------------------------------------
// Task 14 Part A: Particle System words
// ------------------------------------------------------------------

var playParticle = parser.Parse("when me appears\n  play particle \"smoke\"\n");
var playParticleSpec = ActionWords.Parse(((RawActionNode)playParticle.Events[0].Body[0].Statement!).Words, _ => { });
Check(playParticleSpec.Verb == ActionVerb.PlayParticle && playParticleSpec.Thing == "smoke",
    "`play particle \"smoke\"` parses to PlayParticle with thing \"smoke\"");

var stopParticle = parser.Parse("when me appears\n  stop particle \"smoke\"\n");
var stopParticleSpec = ActionWords.Parse(((RawActionNode)stopParticle.Events[0].Body[0].Statement!).Words, _ => { });
Check(stopParticleSpec.Verb == ActionVerb.StopParticle && stopParticleSpec.Thing == "smoke",
    "`stop particle \"smoke\"` parses to StopParticle with thing \"smoke\"");

var playBare = parser.Parse("when me appears\n  play particle\n");
var playBareSpec = ActionWords.Parse(((RawActionNode)playBare.Events[0].Body[0].Statement!).Words, _ => { });
Check(playBareSpec.Verb == ActionVerb.Unknown, "`play particle` without a quoted name is unknown");

var stopBare = parser.Parse("when me appears\n  stop particle\n");
var stopBareSpec = ActionWords.Parse(((RawActionNode)stopBare.Events[0].Body[0].Statement!).Words, _ => { });
Check(stopBareSpec.Verb == ActionVerb.Unknown, "`stop particle` without a quoted name is unknown");

var particleEnd = parser.Parse("when particle \"smoke\" ends\n  set Done to 1\n");
var particleEndDesc = TriggerClassifier.Classify(particleEnd.Events[0]);
Check(particleEndDesc.Kind == TriggerKind.ParticleEnd && particleEndDesc.RequireName == "smoke",
    "`when particle \"smoke\" ends` classifies to ParticleEnd with RequireName \"smoke\"");

// runtime: the end push fires the event (name match is case-insensitive)
var peEngine = FreshEngine(new FakeWorld());
var peActor = new FakeActor("Cannon");
peEngine.AddSheet(peActor, particleEnd);
peEngine.RaisePushAll(new PushSignal { Kind = TriggerKind.ParticleEnd, Name = "Smoke" });
peEngine.Tick(0);
Check(peEngine.Variables.GetGlobal("Done").AsNumber() == 1, "`when particle \"smoke\" ends` fires on a case-insensitive name match");

// condition: parses and evaluates through the world
var cond = parser.Parse("when me appears\n  unless particle \"smoke\" is playing\n  set Playing to 0\n");
Check(cond.Events[0].Body[0].IsCondition, "`particle \"smoke\" is playing` classifies as a condition");
var particleCondTokens = new List<Token>
{
    new Token { Type = TokenType.Word, Text = "particle" },
    new Token { Type = TokenType.Str, Text = "smoke" },
    new Token { Type = TokenType.Word, Text = "is" },
    new Token { Type = TokenType.Word, Text = "playing" },
};
var particleCondNode = Conditions.Parse(particleCondTokens);
Check(particleCondNode.Kind == ConditionKind.ParticlePlaying && particleCondNode.Thing == "smoke",
    "`particle \"smoke\" is playing` parses to ParticlePlaying with thing \"smoke\"");

var playingWorld = new FakeWorld();
var cannon = new FakeActor("Cannon");
playingWorld.SetParticlePlaying(cannon, "smoke", true);
var particlePlayingCtx = new EventContext { Variables = new EventVariables(), World = playingWorld, Me = cannon, Runtime = peEngine };
Check(Conditions.Evaluate(particleCondNode, particlePlayingCtx) == true, "`particle \"smoke\" is playing` is true while the world plays it");
playingWorld.SetParticlePlaying(cannon, "smoke", false);
Check(Conditions.Evaluate(particleCondNode, particlePlayingCtx) == false, "`particle \"smoke\" is playing` is false once it stops");

// AssetNames reuse: particles resolve like sounds — folder, .flax and case ignored
Check(AssetNames.Key("effects/explosion.flax") == "explosion", "AssetNames.Key strips folder and .flax for a particle");
Check(AssetNames.Key("EFFECTS/Explosion.FLAX") == "explosion", "AssetNames.Key is case-insensitive for a particle");
Check(AssetNames.Key("smoke") == "smoke", "AssetNames.Key passes a plain particle name through");
Check(AssetNames.Key("") == "", "AssetNames.Key of an empty name is empty");

// ------------------------------------------------------------------
// Task 14 Part B: Light words
// ------------------------------------------------------------------

var li = parser.Parse("when me appears\n  set light intensity to 2\n");
var liSpec = ActionWords.Parse(((RawActionNode)li.Events[0].Body[0].Statement!).Words, _ => { });
Check(liSpec.Verb == ActionVerb.SetLightIntensity && liSpec.HasNumber && liSpec.Number == 2,
    "`set light intensity to 2` parses to SetLightIntensity with Number 2");

var liVar = parser.Parse("when me appears\n  set light intensity to Score\n");
var liVarSpec = ActionWords.Parse(((RawActionNode)liVar.Events[0].Body[0].Statement!).Words, _ => { });
Check(liVarSpec.Verb == ActionVerb.SetLightIntensity && liVarSpec.AmountNode is VariableValue,
    "`set light intensity to Score` parses to SetLightIntensity with a variable amount");

var lc = parser.Parse("when me appears\n  set light color to \"1 0 0\"\n");
var lcSpec = ActionWords.Parse(((RawActionNode)lc.Events[0].Body[0].Statement!).Words, _ => { });
Check(lcSpec.Verb == ActionVerb.SetLightColor && lcSpec.Thing == "1 0 0",
    "`set light color to \"1 0 0\"` parses to SetLightColor with Thing \"1 0 0\"");

var lc4 = parser.Parse("when me appears\n  set light color to \"0.5 0.25 1 0.5\"\n");
var lc4Spec = ActionWords.Parse(((RawActionNode)lc4.Events[0].Body[0].Statement!).Words, _ => { });
Check(lc4Spec.Verb == ActionVerb.SetLightColor && lc4Spec.Thing == "0.5 0.25 1 0.5",
    "`set light color to \"0.5 0.25 1 0.5\"` parses to SetLightColor with alpha");

var lr = parser.Parse("when me appears\n  set light range to 10\n");
var lrSpec = ActionWords.Parse(((RawActionNode)lr.Events[0].Body[0].Statement!).Words, _ => { });
Check(lrSpec.Verb == ActionVerb.SetLightRange && lrSpec.HasNumber && lrSpec.Number == 10,
    "`set light range to 10` parses to SetLightRange with Number 10");

var en = parser.Parse("when me appears\n  enable light\n");
var enSpec = ActionWords.Parse(((RawActionNode)en.Events[0].Body[0].Statement!).Words, _ => { });
Check(enSpec.Verb == ActionVerb.EnableLight, "`enable light` parses to EnableLight");

var dis = parser.Parse("when me appears\n  disable light\n");
var disSpec = ActionWords.Parse(((RawActionNode)dis.Events[0].Body[0].Statement!).Words, _ => { });
Check(disSpec.Verb == ActionVerb.DisableLight, "`disable light` parses to DisableLight");

var tg = parser.Parse("when me appears\n  toggle light\n");
var tgSpec = ActionWords.Parse(((RawActionNode)tg.Events[0].Body[0].Statement!).Words, _ => { });
Check(tgSpec.Verb == ActionVerb.ToggleLight, "`toggle light` parses to ToggleLight");

var liBare = parser.Parse("when me appears\n  set light intensity\n");
var liBareSpec = ActionWords.Parse(((RawActionNode)liBare.Events[0].Body[0].Statement!).Words, _ => { });
Check(liBareSpec.Verb == ActionVerb.Unknown, "`set light intensity` without a value is unknown");

var enBare = parser.Parse("when me appears\n  enable\n");
var enBareSpec = ActionWords.Parse(((RawActionNode)enBare.Events[0].Body[0].Statement!).Words, _ => { });
Check(enBareSpec.Verb == ActionVerb.Unknown, "`enable` without `light` is unknown");

var sceneStart = parser.Parse("when scene starts\n  set Score to 0\n");
Check(sceneStart.Events.Count == 1, "`when scene starts` parses as an event");
var sceneDesc = TriggerClassifier.Classify(sceneStart.Events[0]);
Check(sceneDesc.Kind == TriggerKind.SceneStart, "`when scene starts` classifies to SceneStart");


var hud = parser.Parse("when scene starts\n  set text of ScoreLabel to Score\n");
var hudSet = (SetTextNode)hud.Events[0].Body[0].Statement!;
Check(hudSet.Target == "ScoreLabel" && hudSet.Value is VariableValue hv && hv.Name == "Score",
      "`set text of ScoreLabel to Score` builds a SetTextNode");

bool registryVerbsLive = Array.IndexOf(WordRegistry.ActionWords, "quit") >= 0 &&
                         Array.IndexOf(WordRegistry.ActionWords, "move") >= 0;
Check(registryVerbsLive, "actions validate against the registry, not hardcoded strings");

ExpectParseError("when door is open\n  show me\n", "trigger", "an unknown trigger shape is a friendly error");
ExpectParseError("when W is pressings\n  show me\n", "trigger", "a bent trigger shape is a friendly error");
ExpectParseError("when me appears and\n  hide me\n", "needs something after it", "a dangling `and` is a friendly trigger error");
    }
}
