using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Game
{
    /// <summary>
    /// Body for the scene-wide global sheet — no actor, but <c>me</c> reads as that file's name.
    /// The name is read live from the <c>GameFile</c> global (Task 23), so it follows
    /// <c>set game file to "rpg_game"</c>; a host built without variables answers the default
    /// <c>Game</c>.
    /// </summary>
    public class GlobalHost
    {
        private readonly EventVariables _variables;

        public GlobalHost()
        {
        }

        public GlobalHost(EventVariables variables)
        {
            _variables = variables;
        }

        public override string ToString()
        {
            return GameFile.NameFrom(_variables);
        }
    }

    public class EventContext
    {
        public EventVariables Variables;
        public IEventWorld World;
        public object Me;
        public object Other;
        public EventRuntime Runtime;
        public SheetInstance Sheet;
        public bool Stopped;

        public ValueBox ReadGlobal(string name)
        {
            // A statistic nobody wrote yet reads as 0 instead of warning: a fresh run asks
            // `kills Zombie` before the first zombie dies (Task 16 Part G).
            if (Levels.IsStatName(name) && !Variables.HasGlobal(name))
                return Levels.DefaultFor(name);
            return ResourceManager.Read(Variables, name);
        }

        /// <summary>
        /// Reads one of the sheet actor's own variables. A few names are computed rather than
        /// stored — <c>my bag</c>, <c>my state</c> and <c>my spawnedFrom</c> — and they live here
        /// so a condition (<c>my spawnedFrom is "Bullet"</c>) sees exactly what an expression
        /// (<c>set X to my spawnedFrom</c>) sees. They used to be special-cased only in
        /// <see cref="Resolver"/>, which made every condition on them read an unset variable.
        /// </summary>
        public ValueBox ReadMy(string name)
        {
            if (Runtime == null)
                return Variables.GetLocal(Me, name);
            if (name == "bag")
                return ValueBox.OfText(Runtime.BagText(Me));
            // `my bag items` (Task 37 F11): the same bag by the name each carried instance shows the
            // player — a rolled ring's display name — so two rings are not just "Ring x2".
            if (name == "bag items")
                return ValueBox.OfText(Runtime.BagItemsText(Me));
            // `my bag count of <thing>` (Task_FPS Phase 6 Part A): the stack number, 0 for
            // anything not carried, so a count label or a gate needs no mirrored variable.
            if (name.StartsWith(EventRuntime.BagCountPrefix, StringComparison.OrdinalIgnoreCase))
                return ValueBox.OfNumber(Runtime.BagCount(
                    Me, name.Substring(EventRuntime.BagCountPrefix.Length).Trim()));
            // `my HeldCell` (Task_FPS Phase 6 Part C): the cell `hold inventory slot 3` put in
            // hand, 0 when nothing is held, so a click block can tell the first click from the
            // second without a mirrored variable.
            if (string.Equals(name, "HeldCell", StringComparison.OrdinalIgnoreCase))
                return ValueBox.OfNumber(Runtime.HeldCell(Me));
            if (name == "state")
            {
                var sheet = Runtime.FindSheetFor(Me);
                return ValueBox.OfText(sheet == null ? "default" : sheet.CurrentState);
            }
            if (name == "spawnedFrom")
                return ValueBox.OfText(Runtime.SpawnedFrom(Me));
            // `my name` is the actor's own name, so one sheet can serve every actor in a scene —
            // `enemy type my name` reads the type from a scene actor called "Pistolboy".
            if (string.Equals(name, "name", StringComparison.OrdinalIgnoreCase))
                return ValueBox.OfText(Runtime.NameOfActor(Me));
            // `my Altitude` / `my altitude` — the height a flying unit holds (Task 28 Part A).
            // Both spellings read the one value, so a sheet cannot end up with two heights.
            if (Altitude.IsVariableName(name))
                return ValueBox.OfNumber(Altitude.Of(Variables, Me));
            // `my TargetPlayer` (Task 16 Part F) is computed rather than stored: the nearest
            // living player, recomputed on every read, so vision/hearing can never leave a
            // stale name behind. Compare it with `my TargetPlayer is Player1`.
            if (name == "TargetPlayer" || name == "Target Player")
            {
                object target = Runtime.NearestPlayer(Me);
                return ValueBox.OfText(target == null ? "" : Runtime.NameOfActor(target));
            }
            // Order state is owned by the OrderManager, so `my current order` and friends
            // always agree with the queue even before the first command.
            if (name == "current order" || name == "CurrentOrder")
                return ValueBox.OfText(Runtime.Orders.CurrentOrderName(Me));
            if (name == "order target" || name == "OrderTarget")
                return ValueBox.OfText(Runtime.Orders.OrderTargetName(Me));
            if (name == "order queue" || name == "OrderQueue")
                return ValueBox.OfNumber(Runtime.Orders.OrderCount(Me));
            // Production read-outs a command card shows (Task 29 Part E): `my train time` is how
            // long the unit being trained takes in total (0 when the queue is empty),
            // `my queue cap` is the cap this building's queue fills up to, `my queue count` is
            // how many orders are waiting and `my train left` the seconds left on the active one.
            if (name == "train time" || name == "TrainTime")
                return ValueBox.OfNumber(Runtime.Production.CurrentDurationOf(Me));
            if (name == "queue cap" || name == "QueueCap")
                return ValueBox.OfNumber(Runtime.Production.QueueCapOf(Runtime.Variables, Me));
            // The two live numbers a card shows beside a Train button: how many units are still
            // queued, and how many whole seconds the active one has left (0 when idle). Both are
            // computed reads, so a `bind` polls them every tick and a countdown updates itself
            // without the sheet mirroring a timer into a variable.
            if (name == "queue count" || name == "QueueCount")
                return ValueBox.OfNumber(Runtime.Production.QueueCount(Me));
            if (name == "train left" || name == "TrainLeft")
                return ValueBox.OfNumber(System.Math.Ceiling(Runtime.Production.RemainingOf(Me)));
            // The selection as an event value (Task 29 Part D): what a shared command card
            // names instead of hard-coding one sheet per unit. `selected unit` is the first
            // selected unit, `selected building` the first building, `selected kind` the unit's
            // `.events` name (so `my selected kind is "Marine"` works for every Marine), and
            // `selected count` / `selection count` the number of actors. A selection that holds
            // nothing of that sort reads "".
            if (name == "selected count" || name == "selection count" ||
                name == "SelectedCount" || name == "SelectionCount")
                return ValueBox.OfNumber(Runtime.SelectedCount);
            if (name == "selected unit" || name == "SelectedUnit")
            {
                object unit = SelectionInfo.FirstUnit(Runtime.Selection.Selected, Runtime.IsBuildingActor);
                return ValueBox.OfText(unit == null ? "" : Runtime.NameOfActor(unit));
            }
            if (name == "selected building" || name == "SelectedBuilding")
            {
                object building = SelectionInfo.FirstBuilding(Runtime.Selection.Selected, Runtime.IsBuildingActor);
                return ValueBox.OfText(building == null ? "" : Runtime.NameOfActor(building));
            }
            if (name == "selected kind" || name == "SelectedKind")
            {
                object unit = SelectionInfo.FirstUnit(Runtime.Selection.Selected, Runtime.IsBuildingActor);
                // The bare kind name, so `my selected kind is Marine` compares equal to a sheet
                // loaded from `Marine.events` (the same normalising `selection is all Marine` uses).
                return ValueBox.OfText(unit == null ? "" : SelectionInfo.NormalizeKind(Runtime.KindOfActor(unit)));
            }
            // `my aim x` / `my aim z` / `my aim target` (Task 27 Part A): the pick an `aim`
            // left behind, so a trigger body can read where the click landed.
            if (name == "aim x" || name == "AimX")
                return ValueBox.OfNumber(AimSession()?.PickX ?? 0);
            if (name == "aim z" || name == "AimZ")
                return ValueBox.OfNumber(AimSession()?.PickZ ?? 0);
            if (name == "aim target" || name == "AimTarget")
            {
                TargetingSession aim = AimSession();
                return ValueBox.OfText(aim != null && aim.PickIsUnit && aim.PickActor != null
                    ? Runtime.NameOfActor(aim.PickActor)
                    : "");
            }
            // `my "stim" time left` (Task 27 Part C): the seconds this actor's buff still has.
            if (Buffs.TryReadTimeLeft(name, out string buffName))
                return ValueBox.OfNumber(Runtime.Buffs.TimeLeft(Me, buffName));
            // `my "stim" cooldown` (Task 27 Part E): the countdown left on this actor's shared
            // timer, computed like the buff readout so a HUD or gate never mirrors it. The value is
            // exact (Task 37 F7 follow-up): whole seconds belong to the label text a `bind` writes,
            // so a gate and a progress bar keep the sub-second number.
            if (Cooldowns.TryReadVariable(name, out string cooldownName))
                return ValueBox.OfNumber(Runtime.Cooldowns.Remaining(Me, cooldownName));
            // `my camera zoom` / `my camera position` (Task 26 Part D): the state the free-pan
            // controls keep, readable from any sheet — a HUD readout or a debug print. The
            // position is the ground point the camera is centred on, as "x, 0, z".
            if (name == "camera zoom" || name == "CameraZoom")
                return ValueBox.OfNumber(CameraRig.ZoomFrom(Variables));
            if (name == "camera position" || name == "CameraPosition")
            {
                var culture = System.Globalization.CultureInfo.InvariantCulture;
                double x = Variables.GetGlobal(CameraRig.PanXVariable).AsNumber();
                double z = Variables.GetGlobal(CameraRig.PanZVariable).AsNumber();
                return ValueBox.OfText(x.ToString("0.##", culture) + ", 0, " +
                    z.ToString("0.##", culture));
            }
            // `my Ammo` is the held weapon's count, so one HUD line can show the selected
            // weapon and its rounds without the sheet mirroring a variable per weapon.
            if (string.Equals(name, "Ammo", StringComparison.OrdinalIgnoreCase))
                return ValueBox.OfNumber(WeaponData.ReadAmmo(this, ReadMy(WeaponData.CurrentWeaponVariable).AsText()));
            // `my FireballCooldown` (Task 9 E3): the countdown on that spell's cooldown, computed
            // like `my Ammo` so a HUD bind reads live without the sheet mirroring a timer. Exact,
            // like the quoted readout (Task 37 F7 follow-up); the label text a `bind` writes rounds.
            // Only names that really are a spell are treated this way, so an ordinary `my Cooldown`
            // variable still reads as a variable.
            if (name.Length > 8 && name.EndsWith("Cooldown", StringComparison.OrdinalIgnoreCase))
            {
                string spellName = name.Substring(0, name.Length - 8);
                string canonical = SpellData.CanonicalFor(Variables, spellName);
                if (canonical != null)
                    return ValueBox.OfNumber(Runtime.Cooldowns.Remaining(Me, canonical));
            }
            // `my "Fire Mastery" level` (Task 54 Part B): this actor's level in a skill tree node,
            // stored as <Skill>Level on the actor. The name arrives as `skill level <skill>`.
            if (name.StartsWith("skill level ", StringComparison.OrdinalIgnoreCase))
            {
                string skillName = name.Substring("skill level ".Length).Trim();
                string canonical = SkillData.CanonicalFor(Variables, skillName);
                if (canonical != null)
                    return ValueBox.OfNumber(Variables.GetLocal(Me, canonical + "Level").AsNumber());
            }
            return Variables.GetLocal(Me, name);
        }

        public void WriteGlobal(string name, ValueBox value)
            => Variables.SetGlobal(ResourceManager.CanonicalOrName(name), value);

        public void WriteMy(string name, ValueBox value)
            => Variables.SetLocal(Me, name, value);

        public ValueBox ReadOther(string name)
            => Other == null ? new ValueBox() : Variables.GetLocal(Other, name);

        /// <summary>This sheet actor's aim session (picked or still waiting), or null.</summary>
        private TargetingSession AimSession()
            => Runtime == null || Me == null ? null : Runtime.Targeting.SessionOf(Me);

        public VariableResolver Resolver()
            => variable =>
            {
                // `my bag` / `my state` / `my spawnedFrom` are computed inside ReadMy, so
                // values and conditions share one implementation.
                ValueBox value;
                if (variable.Owner == "my" || variable.Owner == "me")
                    value = ReadMy(variable.Name);
                else if (variable.Owner == "other")
                    value = ReadOther(variable.Name);
                // `Player's gold` — a named actor's `my` variable (read-only)
                else if (variable.Owner.Length > 0)
                {
                    var actor = Runtime.FindNamedActor(variable.Owner);
                    value = actor == null ? new ValueBox() : Variables.GetLocal(actor, variable.Name);
                }
                else
                    value = ReadGlobal(variable.Name);
                // `-my DamageTaken` — read, then negate (Task 18 Part G).
                return variable.Negated ? ValueBox.OfNumber(-value.AsNumber()) : value;
            };

        public ValueBox Evaluate(ValueNode node)
            => ValueEvaluator.Evaluate(node, Resolver(), ReadField);

        /// <summary>
        /// <c>field "Damage" of "Sword" in "item"</c> (Task 29 Part C): reads the
        /// <c>&lt;Row&gt;&lt;Field&gt;</c> global the data files already set — <c>SwordDamage</c> here —
        /// matching case-insensitively and ignoring spaces in either name. A row or field that does
        /// not exist warns once and reads 0, so a typo never becomes a silent wrong number.
        /// </summary>
        public ValueBox ReadField(FieldValue field)
        {
            string name = DataLookup.Name(field.Row, field.Field);
            string actual = Variables.FindGlobalName(name);
            if (actual != null)
                return ReadGlobal(actual);
            if (Runtime != null)
                Runtime.WarnMissingField(field, name);
            else
                Variables.OnWarning(DataLookup.MissingMessage(field, name, Variables.GlobalNames));
            return new ValueBox();
        }
    }

    public class WatchState
    {
        public ValueBox Last = new ValueBox();
        public bool Initialized;
    }

    public class PendingRun
    {
        public SheetInstance Sheet;
        public EventNode Event;
        public EventContext Context;
        public int LineIndex;
        public bool Gate;
        /// <summary>The gate of the condition block the wait sits in, so a later
        /// <c>otherwise</c> still knows whether that condition was true.</summary>
        public bool ConditionGate;
        public double ResumeAt;
    }

    public class SheetInstance
    {
        public object Actor;
        public string ActorName = "";
        /// <summary>Which .events file drives this sheet (e.g. "Enemy"); several actors can share one.</summary>
        public string SourceName = "";
        /// <summary>Opt-in (EventSheet "Use Physics Movement"): move through the actor's
        /// body instead of assigning Position. Off = the normal transform path.</summary>
        public bool UsePhysicsMovement;
        /// <summary>Opt-in (EventSheet "First Person"): this actor is a first-person player —
        /// the mouse turns it and pitches its camera child, and that camera is the one the view
        /// uses (Task_FPS Phase 1). Off = the ordinary top-down / RTS controls.</summary>
        public bool FirstPerson;
        /// <summary>Opt-in (EventSheet "Move Relative To Camera"): <c>move forward/back/left/right</c>
        /// resolves from the camera's view direction instead of the actor's own facing, so a
        /// strafe never turns the body (Task_FPS Phase 2). Off = the historical actor-relative
        /// answer, which every top-down sheet still gets.</summary>
        public bool MoveRelativeToCamera;
        /// <summary>Opt-in (EventSheet "Constrain X / Y / Z"): axes a walking move may not travel
        /// along (Task_FPS Phase 5 Part D). <see cref="AxisFreeze.None"/> is free movement, which
        /// every existing sheet keeps. Also mirrored into the readable <c>my ConstraintX</c>,
        /// <c>my ConstraintY</c> and <c>my ConstraintZ</c> variables.</summary>
        public AxisFreeze Frozen;
        /// <summary>Posture from <c>crouch</c> / <c>stand</c> / <c>toggle crouch</c>; also mirrored
        /// into the readable <c>my Stance</c> variable (Task_FPS Phase 2).</summary>
        public BodyStance Stance = BodyStance.Stand;
        /// <summary>Pace from <c>sprint</c> / <c>walk</c> / <c>toggle sprint</c>; multiplies every
        /// <c>move</c> speed and drains <c>my Stamina</c> while moving (Task_FPS Phase 3). Mirrored
        /// into the readable <c>my Sprinting</c> variable.</summary>
        public BodyPace Pace = BodyPace.Walk;
        /// <summary>Set by the first <c>sprint</c> / <c>walk</c> / <c>toggle sprint</c> this sheet runs:
        /// the bridge only spends and refills a stamina pool it was asked to manage, so a sheet with
        /// its own <c>my Stamina</c> counter (TK4) is never topped up behind its back (Task_FPS
        /// Phase 3).</summary>
        public bool UsesPace;
        /// <summary>Opt-in (EventSheet "Sprint Stamina"): manage <c>my Stamina</c> even for a sheet
        /// whose events never say a pace word, e.g. one that calls the pool by hand.</summary>
        public bool SprintStamina;
        /// <summary>
        /// Opt-in (EventSheet "Stealth Aware", Task_FPS Phase 3): this sheet is a stealth guard.
        /// The scene's <c>AwarenessRegistry</c> component reads its <c>my mode</c> / <c>my Zone</c>
        /// and writes its <c>my SightDistance</c>. Off by default, so a sheet that never opted in
        /// keeps every variable its own lines wrote.
        /// </summary>
        public bool StealthAware;
        /// <summary>Set by the EventSheet "Self Test" flag (or a sheet named `SelfTest`): this
        /// file is the project's self-test sheet (Task 51 Part C). Case discovery still comes
        /// from the `expect` lines, so the marker never changes how an ordinary sheet runs.</summary>
        public bool IsSelfTest;
        /// <summary>Which local player this sheet belongs to (1 or 2, from the actor name), or 0
        /// for a sheet that is not a player and reads physical keys globally.</summary>
        public int Player;
        /// <summary>How far below the feet still counts as ground for a CharacterController
        /// (EventSheet "Character Ground Check Distance").</summary>
        public float GroundCheckDistance = 10f;
        /// <summary>The sheet's current state (default "default"). `set state` writes it;
        /// `when state is` fires on entry edge; `state &lt;name&gt;` gates triggers by it.</summary>
        public string CurrentState = "default";
        /// <summary>The state at the end of the previous tick, used for StateIs edge detection.</summary>
        public string LastState = "default";
        public ProgramFile Program = new ProgramFile();
        public List<TriggerDescriptor> Triggers = new List<TriggerDescriptor>();
        public Queue<PushSignal> PushQueue = new Queue<PushSignal>();
        public List<PendingRun> Waiting = new List<PendingRun>();
        /// <summary>One case record per event index that carries an `expect`/`pass` (Task 51).</summary>
        public Dictionary<int, CaseRecord> CasesByEvent = new Dictionary<int, CaseRecord>();
        /// <summary>The case this sheet is currently executing, or null when not in a case.</summary>
        public CaseRecord CurrentCase;
        /// <summary>One enter-edge set per trigger: pairs already touching, so a poll fires once.</summary>
        public HashSet<object>[] Contacts = new HashSet<object>[0];
        /// <summary>Pairs the distance poll fired for; lets Both mode ignore a later collider push for the same pair.</summary>
        public HashSet<object>[] PolledContacts = new HashSet<object>[0];
        /// <summary>Actors currently in sight for each polled sight trigger (enter/falling edge state).</summary>
        public HashSet<object>[] InSight = new HashSet<object>[0];
        /// <summary>Ids of the sounds each hearing trigger already answered, so one gunshot
        /// fires `when me hears` once instead of every tick while it is still on the bus.</summary>
        public HashSet<int>[] Heard = new HashSet<int>[0];
        /// <summary>Reloads finished so far, per `when reload completes` event, so a sheet that
        /// polls sees each completion exactly once.</summary>
        public int[] ReloadSeen = new int[0];
        /// <summary>Timer completions so far, per `when "&lt;name&gt;" is ready` event (Task 37 F5),
        /// so each expiry fires that trigger exactly once.</summary>
        public int[] CooldownSeen = new int[0];
        /// <summary>The play token each <c>when anim ... reaches ...%</c> last saw, so a new play of
        /// the clip re-arms it and the same play only fires once (Task 33 Part B).</summary>
        public int[] AnimPlays = new int[0];
        /// <summary>Whether each percent trigger already fired during the current play.</summary>
        public bool[] AnimReached = new bool[0];
        /// <summary>Last distance at which <c>sees name</c> established sight; reused by a
        /// distance-less <c>stops seeing name</c>.</summary>
        public Dictionary<string, double> LastSeenRange = new Dictionary<string, double>();
        /// <summary>Material → clip name map for <c>play step sound "&lt;material&gt;"</c>.
        /// Populated per-project (e.g. Grass → "grass_step.wav").</summary>
        public Dictionary<string, string> StepSoundMap = new Dictionary<string, string>();
        /// <summary>Minimum seconds between two step sounds on the same material, per actor.</summary>
        public double StepCooldown = 0.3;
        /// <summary>Last play time per material, used to enforce StepCooldown.</summary>
        public Dictionary<string, double> StepLastPlay = new Dictionary<string, double>();
        /// <summary>Materials already warned about a missing clip mapping (warn once each).</summary>
        public HashSet<string> StepWarned = new HashSet<string>();
        public bool[] FiredThisTick = new bool[0];
        public double[] LastFire = new double[0];
        public WatchState[] Watches = new WatchState[0];
        public double AnchorTime;
    }

    public partial class EventRuntime
    {
        public EventVariables Variables = new EventVariables();
        public IEventWorld World = new DefaultEventWorld();
        /// <summary>RTS selection + control groups (Task 18 Part A).</summary>
        public Selection Selection;
        /// <summary>The camera's targets, captured framing offsets and running shake. One owner
        /// per runtime, so the camera is runtime state like any other manager rather than a set of
        /// static fields on the bridge — a new play session starts from a clean camera.</summary>
        public CameraState Camera = new CameraState();
        /// <summary>RTS construction state, progress and grid occupancy (Task 18 Part C).</summary>
        public ConstructionManager Construction = new ConstructionManager();
        /// <summary>RTS production queues and training timers (Task 18 Part D).</summary>
        public ProductionManager Production = new ProductionManager();
        /// <summary>RTS research queues, refunds and per-player upgrade levels (Task 27 Part D).</summary>
        public ResearchManager Research = new ResearchManager();
        /// <summary>Building lift-off and landing: airborne state, pausing and footprint
        /// (Task 28 Part C).</summary>
        public LiftOffManager LiftOff = new LiftOffManager();
        /// <summary>RTS per-unit order queues, attack-move and rally points (Task 18 Part E).</summary>
        public OrderManager Orders = new OrderManager();
        /// <summary>RTS per-player fog of war and visibility (Task 18 Part F).</summary>
        public FogOfWarManager Fog = new FogOfWarManager();
        /// <summary>Timed stat changes with a stack rule (Task 27 Part C).</summary>
        public Buffs Buffs = new Buffs();
        /// <summary>What learned skill levels added, so `reset skills` can take it back (Task 54 Part C).</summary>
        public SkillEffects Skills = new SkillEffects();
        private double lastBuffTick;
        /// <summary>Shared named ability timers (Task 27 Part E).</summary>
        public Cooldowns Cooldowns = new Cooldowns();
        private double lastCooldownTick;
        /// <summary>RTS terrain passability — land/water/air cells (Task 22 Part B).</summary>
        public TerrainMap Terrain = new TerrainMap();
        /// <summary>Random-angle wander legs and still mode per actor (Task 16 Part A).</summary>
        public Wanderer Wander = new Wanderer();
        /// <summary>Per-enemy editor-play sight overlay behind the `debug` words — read only by the
        /// bridge's drawing pass, never by gameplay.</summary>
        public SightDebug Sight = new SightDebug();
        /// <summary>Corner sampling / wall negotiation behind `move toward ... around walls`
        /// (Task 7 Part G2). Per-actor state, cleared by a plain move or a destroyed actor.</summary>
        public WallSteering Steering = new WallSteering();
        /// <summary>Per-player key / gamepad bindings (Task 16 input follow-ups).</summary>
        public PlayerInput Input = new PlayerInput();
        /// <summary>Recent sounds that `when me hears` / `me hears` poll (Task 16 Part B).</summary>
        public SoundBus Sounds = new SoundBus();
        /// <summary>Music, volume groups, fades and ducking behind the audio words (Task 31).</summary>
        public AudioMix Audio = new AudioMix();
        // Reload (Task 16 Part C) and spell cooldowns (Task 9 E3) are named timers in
        // `Cooldowns` now (Task 37 F5): `reload` under `Cooldowns.ReloadTimer`, a cast under the
        // spell's own name — one table, so `when "Fireball" is ready` and `when reload completes`
        // are the same kind of edge.
        /// <summary>Target-pick mode behind `aim` (Task 27 Part A).</summary>
        public TargetingManager Targeting = new TargetingManager();
        /// <summary>Lines revealing a character at a time behind `type text` (Task 35 Part A).</summary>
        public Typewriter Typing = new Typewriter();
        /// <summary>The numbered choices behind `show choice` (Task 35 Part C).</summary>
        public ChoiceManager Choices = new ChoiceManager();
        /// <summary>What each sheet's dialogue put on screen, for `clear dialogue` (Task 35 Part D).</summary>
        public DialogueState Dialogue = new DialogueState();
        /// <summary>The game's dialogue history behind `add to backlog` (Task 35 Part D).</summary>
        public BacklogManager Backlog = new BacklogManager();
        /// <summary>The runtime lists behind `clear list` / `add row` / `set row` / `fill list`
        /// (Task 34 Part A). The rows survive a hot reload and a scene change.</summary>
        public ListManager Lists = new ListManager();
        /// <summary>The runtime grids behind `clear grid` / `set slot` / `fill grid`
        /// (Task 34 Part B). The slots survive a hot reload and a scene change.</summary>
        public GridManager Grids = new GridManager();
        /// <summary>actor -> its 2-D inventory grid (Task_FPS Phase 6 Part B). Runtime state like
        /// the bag: the bag is the store and these cells are where its items sit.</summary>
        private readonly Dictionary<object, GridInventory> inventories =
            new Dictionary<object, GridInventory>();
        /// <summary>actor -> the cell `hold inventory slot 3` put in hand, 1-based; absent means
        /// nothing is held (Task_FPS Phase 6 Part C).</summary>
        private readonly Dictionary<object, int> heldCells = new Dictionary<object, int>();
        /// <summary>item -> how many a vendor has left, -1 for unlimited (Task_FPS Phase 6 Part D).
        /// Seeded from `VendorData.events` the first time a price is asked, so reloading the data
        /// after a fresh load starts from the file again.</summary>
        private readonly Dictionary<string, int> vendorStock =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The `VendorData` version the shelves above were seeded from, so a hot reload
        /// restocks them instead of leaving a sold-out vendor sold out (Task_FPS Phase 6 Part D).</summary>
        private int vendorStockVersion = -1;
        /// <summary>Refusals already said (Task_FPS Phase 6 Part E): a key held down repeats the
        /// same `combine` line, and the same refusal should not be logged twice.</summary>
        private readonly HashSet<string> combineWarned = new HashSet<string>();
        /// <summary>Objective ids already warned about (Task_FPS Phase 7): a door re-entered every
        /// tick must not repeat "I don't know that objective" on every touch.</summary>
        private readonly HashSet<string> objectiveWarned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The global `my cursor` reads and `when cursor changes` watches (Task 48
        /// Part E). The bridge writes the resolved name here every frame.</summary>
        public const string CursorGlobal = "Cursor";

        /// <summary>The global `set speaker to` writes (Task 35 Part B), so a backlog line or a
        /// bind can read the current speaker without the portrait actor being involved.</summary>
        public const string SpeakerGlobal = "Speaker";

        /// <summary>Cursor names a sheet pushed with <c>push cursor</c> (Task 48 Part E).</summary>
        public readonly CursorStack CursorStack = new CursorStack();

        /// <summary>The name <c>set cursor</c> wrote, or blank (Task 48 Part E).</summary>
        public string CursorName = "";

        /// <summary>True between <c>hide cursor</c> and <c>show cursor</c>.</summary>
        public bool CursorHidden;
        /// <summary>`lock cursor` (Task_FPS Phase 1): the pointer is captured for look control —
        /// the OS cursor is pinned to the window centre and hidden, and the drawn cursor stops
        /// chasing it. The bridge applies it every frame; `unlock cursor` hands the pointer back.</summary>
        public bool CursorLocked;
        /// <summary>Last tick time, so the aim timeout advances with real tick delta.</summary>
        private double lastTargetingTick;
        /// <summary>Last tick time, so a typewriter line reveals at its own speed (Task 35).</summary>
        private double lastTypingTick;
        /// <summary>Rolled item instances and what they added to their wearer (Task 9 E7).</summary>
        public ItemAffixes Affixes = new ItemAffixes();
        /// <summary>The damage numbers the typed hits popped (Task 37 F15); the bridge paints them.</summary>
        public DamageNumbers DamageNumbers = new DamageNumbers();
        /// <summary>Level order, current level and run statistics (Task 16 Part G).</summary>
        public Levels Levels = new Levels();
        /// <summary>The bridge loads the scene `next level` picks; a test can just record it.</summary>
        public Action<string> OnLevelAdvance = name => { };
        /// <summary>
        /// The project root that <c>Saves/</c> lives under (Task 30 Part E). The bridge sets it
        /// when it finds the GameFiles folder; a runtime without one treats every slot as
        /// missing and every save/load as unavailable rather than throwing.
        /// </summary>
        public string SaveProjectFolder = "";
        /// <summary>
        /// The GameFiles folder the bridge found, so `SessionStarted` can read the shipped
        /// `Keyboard.events` factory table (Task 57 Part B). Empty lets the runtime locate it
        /// from the working directory, which is what the engine-free tests rely on.
        /// </summary>
        public string GameFilesFolder = "";
        /// <summary>True once `SessionStarted` has tried the factory key table, so a missing or
        /// broken file warns exactly once per session.</summary>
        private bool keyboardDefaultsSettled;
        /// <summary>True once `SessionStarted` has applied the optional `keyboard.ini` overrides
        /// (Task 57 Part C).</summary>
        private bool keyboardOverridesSettled;
        /// <summary>The level `next level` asked for, loaded at the end of the tick so the
        /// `when level completes` events queued with it still run first.</summary>
        private string pendingLevel = "";
        /// <summary>True once an enemy (`my Type` set) has stood in this level, so a scene with
        /// no enemies never claims "all enemies dead".</summary>
        private bool enemiesSeen;
        private bool allEnemiesDeadRaised;
        public double Time;
        /// <summary>Bridge flag: poll `touches` from world contacts (distance mode / both mode).</summary>
        public bool PollTouches;
        /// <summary>Bridge flag: poll `overlaps` from world contacts (always on under EventsManager).</summary>
        public bool PollOverlaps = true;
        /// <summary>Close enough to count as having arrived at a <c>goto</c> target.</summary>
        public const double ArrivalSlack = 0.5;

        public static Action<object, object> ClearArrivalContact = (subject, target) => { };

        private Action<string> _runtimeWarning = message => { };
        /// <summary>The case that warnings raised while a body statement runs are attributed to.</summary>
        private CaseRecord _warningCase;
        /// <summary>Warnings raised while a body statement runs are attributed to the running
        /// self-test case (Task 51 Part B) and are not swallowed.</summary>
        public Action<string> OnRuntimeWarning
        {
            get => _runtimeWarning;
            set
            {
                var outer = value;
                _runtimeWarning = message =>
                {
                    if (_warningCase != null)
                        _warningCase.Warnings.Add(message);
                    outer(message);
                };
            }
        }

        /// <summary>One warning per missing data field, so a per-tick read stays quiet after the first.</summary>
        private readonly HashSet<string> warnedDataFields = new HashSet<string>();

        /// <summary>The missing-row/field warning for <c>field "…" of "…" in "…"</c> (Task 29 Part C).</summary>
        public void WarnMissingField(FieldValue field, string name)
        {
            if (!warnedDataFields.Add(name))
                return;
            OnRuntimeWarning(DataLookup.MissingMessage(field, name, Variables.GlobalNames));
        }
        public Action<EventContext, List<Token>> OnRawAction = (context, words) => { };
        /// <summary>Write a UI text. <c>reveal</c> is false for a bind, which writes a value but
        /// must not un-hide a control the sheet hid (see <see cref="SetTextNode.Reveal"/>)</summary>.
        public Action<EventContext, string, ValueBox, bool> OnSetText = (context, thing, value, reveal) => { };
        /// <summary>Hover text for a UI control (`set tooltip of`). An empty text clears it.</summary>
        public Action<EventContext, string, string> OnSetTooltip = (context, thing, text) => { };
        /// <summary>Play a step sound: <paramref name="material"/> is the surface name (e.g.
        /// "Grass"), <paramref name="clipName"/> is the resolved clip to play. The bridge
        /// wires this to actual audio playback.</summary>
        public Action<EventContext, string, string> OnPlayStepSound = (context, material, clipName) => { };
        /// <summary>Set a UI Button enabled/disabled.</summary>
        public Action<EventContext, string, bool> OnSetButtonEnabled = (context, thing, enabled) => { };
        /// <summary>Swap a UI Image's brush to the named sprite.</summary>
        public Action<EventContext, string, string> OnSetImageBrush = (context, thing, sprite) => { };
        /// <summary>Tint a UI control to the named color ("r g b" or "r g b a").</summary>
        public Action<EventContext, string, string> OnSetControlColor = (context, thing, color) => { };
        /// <summary>Fill a UI ProgressBar: the value is 0-1 or 0-100.</summary>
        public Action<EventContext, string, ValueBox, bool> OnSetProgress = (context, thing, value, reveal) => { };
        /// <summary>Move a UI Slider: the value is 0-1 or 0-100.</summary>
        public Action<EventContext, string, ValueBox> OnSetSlider = (context, thing, value) => { };
        /// <summary>Swap a dialogue portrait's art (Task 35 Part B): the same resolver and Image
        /// swap as <c>set image of</c>, deliberately separate from the speaker text.</summary>
        public Action<EventContext, string, string> OnSetPortrait = (context, thing, sprite) => { };
        /// <summary>Write the speaker's name into the scene's <c>SpeakerLabel</c> (Task 35 Part B).</summary>
        public Action<EventContext, string> OnSetSpeaker = (context, name) => { };
        /// <summary>Show or hide one of the numbered choice buttons (Task 35 Part C).</summary>
        public Action<EventContext, string, bool> OnSetChoiceVisible = (context, thing, visible) => { };
        /// <summary>Repaint the dialogue history after `add to backlog`, and when a scene loads
        /// (Task 35 Part D). The lines are the argument so the bridge needs no sheet context.</summary>
        public Action<IReadOnlyList<BacklogLine>> OnBacklogChanged = lines => { };
        /// <summary>Paint one runtime list into the scene's authored rows after a list word, and
        /// when a scene loads (Task 34 Part A). The rows are the argument, so the bridge needs no
        /// sheet context and a scene that authors no rows simply warns once.</summary>
        public Action<string, IReadOnlyList<string>> OnListChanged = (name, rows) => { };
        /// <summary>Paint one runtime grid into the scene's authored slots after a grid word, and
        /// when a scene loads (Task 34 Part B).</summary>
        public Action<string, IReadOnlyList<GridSlot>> OnGridChanged = (name, slots) => { };
        /// <summary>Repaint one actor's inventory grid after a cell changed (Task_FPS Phase 6
        /// Part B). Part C's bridge handler paints the authored slot actors; the runtime only says
        /// whose grid changed.</summary>
        public Action<object> OnInventoryChanged = actor => { };

        private readonly List<SheetInstance> sheets = new List<SheetInstance>();
        private readonly HashSet<string> warnedLines = new HashSet<string>();
        /// <summary>actor -> the prefab / scene / template that spawned it (`my spawnedFrom`).</summary>
        private readonly Dictionary<object, string> spawnSources = new Dictionary<object, string>();
        /// <summary>
        /// actor -> <c>prefab</c> / <c>scene</c> / <c>clone</c> for a spawned root (Task 30 Part D).
        /// Only a root is recorded here: a scene's whole tree is restored through the scene
        /// section, and a prefab's children come back with the prefab.
        /// </summary>
        private readonly Dictionary<object, string> spawnKinds = new Dictionary<object, string>();
        private readonly Dictionary<object, Dictionary<string, int>> bags = new Dictionary<object, Dictionary<string, int>>();
        /// <summary>
        /// owner -> item name -> the actors that were put in the bag, in pickup order (Task 9 E7).
        /// The bag itself still counts by name, so `my bag` reads `Ring x2`; this list is what
        /// lets `equip Ring` apply the affix roll of one specific dropped ring instead of guessing.
        /// </summary>
        private readonly Dictionary<object, Dictionary<string, List<object>>> bagItems =
            new Dictionary<object, Dictionary<string, List<object>>>();
        /// <summary>wearer -> set of item names currently equipped on that wearer.</summary>
        private readonly Dictionary<object, HashSet<string>> equipped = new Dictionary<object, HashSet<string>>();
        /// <summary>Slot variable → item name, per wearer (Task 37 F9), so `equip` knows what it is
        /// about to replace and `unequip` knows which slot to empty.</summary>
        private readonly Dictionary<object, Dictionary<string, string>> slotItems =
            new Dictionary<object, Dictionary<string, string>>();
        /// <summary>Per-player join/die/score edges behind the Part F triggers, indexed 1..2.</summary>
        private readonly PlayerWatch[] playerWatches = new PlayerWatch[Players.MaxPlayers + 1];
        /// <summary>victim -> the attacker whose `"damage"` last landed on it, for deathmatch credit.</summary>
        private readonly Dictionary<object, object> lastAttacker = new Dictionary<object, object>();
        private bool allPlayersDeadRaised;
        /// <summary>The sheet waiting for a key press (`rebind player &lt;n&gt; &lt;action&gt;`).</summary>
        private SheetInstance rebindSheet;
        private int rebindPlayer;
        private string rebindAction = "";

        public EventRuntime()
        {
            Variables.OnWarning = message => OnRuntimeWarning(message);
            Selection = new Selection(this);
            ClearArrivalContact = ClearArrivalContactForSubjectTarget;
        }

        private void ClearArrivalContactForSubjectTarget(object subject, object target)
        {
            foreach (var sheet in sheets)
            {
                if (ReferenceEquals(sheet.Actor, subject))
                {
                    for (int i = 0; i < sheet.Contacts.Length; i++)
                        sheet.Contacts[i].Remove(target);
                }
            }
        }

        public IReadOnlyList<SheetInstance> Sheets => sheets;

        public SheetInstance AddSheet(object actor, ProgramFile program)
        {
            return AddSheet(actor, program, actor == null ? "" : actor.ToString());
        }

        public SheetInstance AddSheet(object actor, ProgramFile program, string sourceName, bool selfTest = false)
        {
            string actorName = World.NameOf(actor);
            var sheet = new SheetInstance
            {
                Actor = actor,
                ActorName = actorName,
                Player = Players.TryReadNumber(actorName, out int playerNumber) ? playerNumber : 0,
                SourceName = sourceName ?? "",
                IsSelfTest = selfTest,
                Program = program,
                AnchorTime = Time,
            };
            ReadyTree(sheet, program);
            sheets.Add(sheet);
            sheet.PushQueue.Enqueue(new PushSignal { Kind = TriggerKind.Appears });
            return sheet;
        }

        public void SwapSheetProgram(SheetInstance sheet, ProgramFile replacement)
        {
            if (sheet == null || replacement == null)
                return;
            ReadyTree(sheet, replacement);
            sheet.PushQueue.Clear();
            sheet.Waiting.Clear();
        }

        private void ReadyTree(SheetInstance sheet, ProgramFile program)
        {
            sheet.Program = program;
            int count = program.Events.Count;
            sheet.FiredThisTick = new bool[count];
            sheet.LastFire = new double[count];
            sheet.Watches = new WatchState[count];
            sheet.Contacts = new HashSet<object>[count];
            sheet.PolledContacts = new HashSet<object>[count];
            sheet.InSight = new HashSet<object>[count];
            sheet.Heard = new HashSet<int>[count];
            sheet.ReloadSeen = new int[count];
            sheet.CooldownSeen = new int[count];
            sheet.AnimPlays = new int[count];
            sheet.AnimReached = new bool[count];
            sheet.Triggers.Clear();
            sheet.CurrentState = "default";
            sheet.LastState = "default";
            for (int i = 0; i < count; i++)
            {
                sheet.LastFire[i] = Time;
                sheet.Watches[i] = new WatchState();
                sheet.Contacts[i] = new HashSet<object>();
                sheet.PolledContacts[i] = new HashSet<object>();
                sheet.InSight[i] = new HashSet<object>();
                sheet.Heard[i] = new HashSet<int>();
                sheet.Triggers.Add(TriggerClassifier.Classify(program.Events[i]));
            }
            // Task 51: discover the self-test cases on this sheet — every `when` block whose
            // body carries an `expect`. A `pass`-only block is not a case (`pass` closes a case
            // that `expect` opened). A sheet with none behaves exactly as before.
            sheet.CasesByEvent.Clear();
            int caseOrder = 0;
            for (int i = 0; i < count; i++)
            {
                CaseRecord caseRecord = null;
                foreach (var line in program.Events[i].Body)
                {
                    if (line.Statement is ExpectNode)
                    {
                        caseRecord = new CaseRecord { Label = "", Line = program.Events[i].Line };
                        break;
                    }
                }
                if (caseRecord != null)
                {
                    caseOrder++;
                    caseRecord.Label = $"case {caseOrder}";
                    // an explicit `test "<label>"` overrides the default label
                    foreach (var line in program.Events[i].Body)
                        if (line.Statement is TestNode test && test.Label.Length > 0)
                        { caseRecord.Label = test.Label; break; }
                    // the `when` trigger text is the gate that must open for the case to run
                    caseRecord.GateText = string.Join(" ", program.Events[i].Trigger.Select(t => t.Text));
                    sheet.CasesByEvent[i] = caseRecord;
                    SelfTest.Register(caseRecord);
                }
            }
        }

        public void RemoveAllSheets()
        {
            sheets.Clear();
            Typing.Clear();
            Choices.Clear();
            Runner.Clear();
            Voice.Clear();
            Dialogue.Clear();
            Skills.Clear();
            spawnSources.Clear();
            spawnKinds.Clear();
            // Cursor modes belong to the scene that set them (Task 48 Part E): a new scene starts
            // on the default pointer instead of inheriting a `hide cursor` from the last one.
            CursorStack.Clear();
            CursorName = "";
            CursorHidden = false;
            CursorLocked = false;
        }

        public void RemoveActorSheet(object actor)
        {
            for (int i = sheets.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(sheets[i].Actor, actor))
                    sheets.RemoveAt(i);
            }
            if (equipped.TryGetValue(actor, out var _))
                equipped.Remove(actor);
            slotItems.Remove(actor);
            Typing.ClearActor(actor);
            Choices.ClearActor(actor);
            Runner.ClearActor(actor);
            CutVoice(actor);
            Dialogue.Forget(actor);
            Skills.Forget(actor);
            ForgetSpawned(actor);
            Fog.RemoveActor(actor);
        }

        public void SessionStarted()
        {
            // Task 57 Part B: the factory keys are data. Run Keyboard.events into the globals
            // first, then read every binding, so a saved rebind still wins over the shipped
            // value and a fresh project starts on exactly the keys the file names.
            LoadKeyboardDefaults();
            // Bindings saved by the options menu come back before any gameplay key is polled.
            Input.LoadFrom(Variables);
            // The player's own overrides come last, so an in-game rebind beats both sources
            // above (Task 57 Part C).
            LoadKeyboardOverrides();
            foreach (var sheet in sheets)
                sheet.PushQueue.Enqueue(new PushSignal { Kind = TriggerKind.GameStart });
        }

        /// <summary>
        /// Applies the shipped factory key table once per session (Task 57 Part B). A missing
        /// folder, a missing file or a broken one warns once and leaves the map empty: keys
        /// simply start unbound until `rebind` or `save bindings`, instead of the session
        /// failing to start.
        /// </summary>
        private void LoadKeyboardDefaults()
        {
            if (keyboardDefaultsSettled)
                return;
            keyboardDefaultsSettled = true;
            string folder = GameFilesFolder;
            if (string.IsNullOrEmpty(folder))
                folder = EventFiles.LocateGameFiles(Directory.GetCurrentDirectory()) ??
                         EventFiles.LocateGameFiles(AppContext.BaseDirectory);
            ProgramFile keyboard = KeyboardDefaults.Load(folder, out string error);
            if (keyboard == null)
            {
                OnRuntimeWarning(error);
                return;
            }
            if (KeyboardDefaults.Apply(keyboard, Variables) == 0)
                OnRuntimeWarning(
                    $"`{KeyboardDefaults.FileName}.events` has no `set PlayerN <Action>Key` lines, " +
                    "so player keys start unbound until `rebind` or `save bindings`.");
        }

        /// <summary>
        /// Applies `keyboard.ini` over the factory and saved bindings once per session, so a key
        /// a player changed in game is back on the next run (Task 57 Part C). A missing file is
        /// no overrides; each bad line warns and is skipped. Applied keys also go back to the
        /// `PlayerN <Action>Key` globals, so a later `load bindings` (the options menu runs one
        /// on scene start) reads the same keys instead of undoing a hand-edited file.
        /// </summary>
        private void LoadKeyboardOverrides()
        {
            if (keyboardOverridesSettled)
                return;
            keyboardOverridesSettled = true;
            string path = KeyboardOverridePath();
            if (string.IsNullOrEmpty(path))
                return;
            foreach (string warning in KeyboardFile.Load(path, Input, Variables))
                OnRuntimeWarning(warning);
        }

        /// <summary>Where `keyboard.ini` is read from and written to (Task 57 Part C).</summary>
        private string KeyboardOverridePath()
        {
            string project = SaveProjectFolder;
            if (string.IsNullOrEmpty(project) && !string.IsNullOrEmpty(GameFilesFolder))
                project = EventFiles.LocateProjectFolder(GameFilesFolder) ?? "";
            return KeyboardFile.Locate(project, GameFilesFolder);
        }

        /// <summary>Writes the current map to `keyboard.ini` after a rebind (Task 57 Part C), so
        /// the choice survives a relaunch without the settings menu.</summary>
        private void PersistKeyboardOverrides()
        {
            string path = KeyboardOverridePath();
            if (string.IsNullOrEmpty(path))
                return;
            string error = KeyboardFile.Save(path, Input);
            if (!string.IsNullOrEmpty(error))
                OnRuntimeWarning(error);
        }

        /// <summary>
        /// A scene finished loading. A level is a scene (Task 16 Part G), so this is also
        /// where the level name/number and this level's clock are recorded; `when scene
        /// starts` and `when level starts` both answer it. Statistics survive (a run spans
        /// levels) — only <c>Time Elapsed</c> restarts.
        /// </summary>
        public void SceneStarted(string levelName = "")
        {
            Levels.Start(levelName, Variables, Time);
            enemiesSeen = false;
            allEnemiesDeadRaised = false;
            pendingLevel = "";
            Fog.Reset();
            Targeting.Clear();
            Buffs.Reset(Variables);
            Cooldowns.Reset();
            boundTexts.Clear();
            // Slot occupancy is rebuilt from the wearer's own variables when needed, so a scene
            // starts from what the actors actually hold (Task 37 F9).
            slotItems.Clear();
            LiftOff.Reset();
            foreach (var sheet in sheets)
                sheet.PushQueue.Enqueue(new PushSignal { Kind = TriggerKind.SceneStart });
            // A scene that authors backlog rows shows the history it already has (Task 35 Part D).
            OnBacklogChanged(Backlog.Lines);
            // Lists are runtime state too, so a scene that authors rows shows what was filled
            // before it loaded (Task 34 Part A).
            foreach (string listName in Lists.Names())
                OnListChanged(listName, Lists.RowsFor(listName));
            // The objective tracker is derived from quest state (Task_FPS Phase 7), so a scene
            // that reloads after a save repaints the objectives the run already staged.
            RefreshObjectives();
            // Grids repaint the same way, so a bag window comes back after a scene change
            // (Task 34 Part B).
            foreach (string gridName in Grids.Names())
                OnGridChanged(gridName, Grids.SlotsFor(gridName));
            // The 2-D inventory repaints the same way, so a bag window comes back with its items
            // in their own cells after a scene change (Task_FPS Phase 6 Part C).
            foreach (object owner in new List<object>(inventories.Keys))
                OnInventoryChanged(owner);
        }

        /// <summary>Pushes <c>when scene starts</c> to the sheets of the actors that just arrived
        /// with a newly loaded scene (`add scene`), without re-running it for the level that was
        /// already playing.</summary>
        public void SceneStartedFor(IEnumerable<object> actors)
        {
            var wanted = new HashSet<object>();
            foreach (var actor in actors)
                if (actor != null)
                    wanted.Add(actor);
            if (wanted.Count == 0)
                return;
            foreach (var sheet in sheets)
                if (wanted.Contains(sheet.Actor))
                    sheet.PushQueue.Enqueue(new PushSignal { Kind = TriggerKind.SceneStart });
        }

        public void RaisePush(object actor, PushSignal signal)
        {
            foreach (var sheet in sheets)
                if (ReferenceEquals(sheet.Actor, actor))
                    sheet.PushQueue.Enqueue(signal);
        }

        public void RaisePushAll(PushSignal signal)
        {
            foreach (var sheet in sheets)
                sheet.PushQueue.Enqueue(signal);
        }

        /// <summary>A click on an actor is a world event: the clicked actor's own sheet gets
        /// `when me is clicked`, and any other sheet can listen by name with
        /// `when Ground is clicked`. Broadcast it and let <see cref="Matches"/> filter by name.</summary>
        public void RaiseClick(object actor, TriggerKind kind)
        {
            if (actor == null)
                return;
            // A numbered choice button is a dialogue pick, not an ordinary click (Task 35
            // Part C): it records the index, clears the choices and answers `when choice
            // picked`. A button no choice set is using keeps its old click behaviour.
            if (kind == TriggerKind.Clicked && PickChoice(NameOf(actor)))
                return;
            var signal = new PushSignal { Kind = kind, Name = NameOf(actor), Other = actor };
            foreach (var sheet in sheets)
                sheet.PushQueue.Enqueue(signal);
        }

        /// <summary>Select one actor (used by the bridge's click/box select and by
        /// <c>select me</c>). Returns true when the selection changed.</summary>
        public bool SelectActor(object actor)
        {
            return Selection.Select(actor);
        }

        /// <summary>Deselect one actor. Returns true when the selection changed.</summary>
        public bool DeselectActor(object actor)
        {
            return Selection.Deselect(actor);
        }

        /// <summary>
        /// The default left click (Task 29 Part A): select the clicked actor, add/remove it with
        /// Shift held, or clear the selection when nothing selectable was clicked. The decision
        /// itself is <see cref="ClickSelect"/>; this applies it to the live selection. Returns
        /// what the click did, so the bridge can tell "clicked a unit" from "clicked the ground".
        /// </summary>
        public ClickSelectMode SelectOnClick(object actor, bool shift)
        {
            bool hasSheet = actor != null && FindSheetFor(actor) != null;
            bool selectable = ClickSelect.IsSelectable(Variables, actor, hasSheet);
            ClickSelectMode mode = ClickSelect.Resolve(hasSheet, selectable, Selection.IsSelected(actor), shift);
            switch (mode)
            {
                case ClickSelectMode.Replace:
                    Selection.ReplaceSelection(new[] { actor });
                    break;
                case ClickSelectMode.Add:
                    Selection.Select(actor);
                    break;
                case ClickSelectMode.Remove:
                    Selection.Deselect(actor);
                    break;
                default:
                    if (ClickSelect.ClearsOnGround(shift))
                        Selection.Clear();
                    break;
            }
            return mode;
        }

        /// <summary>
        /// Replace the selection with every selectable actor driven by <paramref name="reference"/>'s
        /// own <c>.events</c> file (StarCraft's double click), adding to the selection when Shift is
        /// held. <paramref name="onScreen"/> is the bridge's camera test; a null list means every
        /// actor in the scene.
        /// </summary>
        public bool SelectSameKind(object reference, IEnumerable<object> candidates, bool shift)
        {
            SheetInstance referenceSheet = FindSheetFor(reference);
            if (referenceSheet == null || candidates == null)
                return false;
            var wanted = new List<object>();
            if (shift)
                wanted.AddRange(Selection.Selected);
            foreach (object candidate in candidates)
            {
                SheetInstance sheet = FindSheetFor(candidate);
                if (sheet == null)
                    continue;
                if (!ClickSelect.SameKind(referenceSheet.SourceName, sheet.SourceName))
                    continue;
                if (!ClickSelect.IsSelectable(Variables, candidate, true))
                    continue;
                if (!wanted.Contains(candidate))
                    wanted.Add(candidate);
            }
            if (wanted.Count == 0)
                return false;
            Selection.ReplaceSelection(wanted);
            return true;
        }

        /// <summary>Recall a control group (pressing 1–0 in the engine bridge).</summary>
        public bool SelectControlGroup(int group)
        {
            return Selection.SelectControlGroup(group);
        }

        /// <summary>
        /// Box (drag) select (Task 29 Part B): replaces the selection with the actors the released
        /// marquee covers, or extends the current selection when Shift is held. The decision is
        /// <see cref="BoxSelect"/>; the bridge projects the actors and draws the rectangle. Goes
        /// through one <see cref="Selection.ReplaceSelection"/>, so rings, labels and
        /// <c>when selection changes</c> fire once for the whole drag.
        /// Returns how many actors the rectangle ends up selecting.
        /// </summary>
        public int SelectInBox(BoxScreenRect marquee, IEnumerable<BoxSelectCandidate> candidates, bool shift)
        {
            var keep = shift ? new List<object>(Selection.Selected) : null;
            var wanted = BoxSelect.Resolve(marquee, candidates, keep);
            Selection.ReplaceSelection(wanted);
            return wanted.Count;
        }

        /// <summary>
        /// Assign the current selection to a control group (Ctrl+1–0 in the engine bridge,
        /// the same thing a global sheet's <c>set my control group to &lt;n&gt;</c> does).
        /// An empty selection assigns nothing rather than wiping the group.
        /// </summary>
        public bool AssignControlGroup(int group)
        {
            if (group < 0 || group >= Selection.ControlGroupCount || Selection.Count == 0)
                return false;
            Selection.SetControlGroup(group, Selection.Selected);
            return true;
        }

        // ---------------- RTS target-pick mode (Task 27 Part A) ----------------
        // The bridge turns a left click into one of these; the pick then fires
        // `when my aim picks a target` on the caster's own sheet, in the same tick.

        /// <summary>A click landed on a unit while aiming. False when the aim refused it
        /// (wrong kind, out of reach, or the bridge's validity rule said no).</summary>
        public bool PickAimActor(object actor, double x, double z)
        {
            TargetingSession aiming = Targeting.Aiming;
            if (aiming == null)
                return false;
            TargetingSession picked = Targeting.TryPick(aiming.Caster, actor, x, z);
            if (picked == null)
                return false;
            RaisePush(picked.Caster, new PushSignal
            {
                Kind = TriggerKind.AimPicked,
                Name = picked.Ability,
                Other = actor,
            });
            return true;
        }

        /// <summary>A click landed on bare ground while aiming.</summary>
        public bool PickAimPoint(double x, double z)
        {
            TargetingSession aiming = Targeting.Aiming;
            if (aiming == null)
                return false;
            TargetingSession picked = Targeting.TryPick(aiming.Caster, x, z);
            if (picked == null)
                return false;
            RaisePush(picked.Caster, new PushSignal
            {
                Kind = TriggerKind.AimPicked,
                Name = picked.Ability,
            });
            return true;
        }

        /// <summary><c>cancel aim</c>, a right click or Escape while aiming.</summary>
        public bool CancelAim()
        {
            TargetingSession aiming = Targeting.Aiming;
            if (aiming == null)
                return false;
            return Targeting.Cancel(aiming.Caster);
        }

        // ---------------- RTS state queries (Task 18 Part H) ----------------
        // The event language reads this state directly; the world exposes it to bridge code,
        // tools and AI through IEventWorld (see FlaxWorld), which forwards here.

        /// <summary>The actors currently selected, in click order.</summary>
        public IReadOnlyList<object> SelectedActors => Selection.Selected;

        /// <summary>How many actors are selected.</summary>
        public int SelectedCount => Selection.Selected.Count;

        /// <summary>
        /// True for an actor the RTS treats as a building: one the build registry placed, one that
        /// lifted off, one with a production queue, or one whose sheet wrote `set my Building to
        /// 1` — the last is how a scene-authored building (dropped in by hand, never placed) joins
        /// in. The command-card words (`selected buildings`, `selection is all buildings`, `my
        /// selected building`) and the right-click rally all ask this one question, so "is this a
        /// building" has a single answer.
        /// </summary>
        public bool IsBuildingActor(object actor)
        {
            if (actor == null || actor is GlobalHost)
                return false;
            return Construction.IsBuilding(actor) ||
                   LiftOff.BuildingOf(actor).Length > 0 ||
                   Production.HasQueue(actor) ||
                   ConstructionManager.IsMarkedBuilding(Variables, actor);
        }

        /// <summary>
        /// An actor's kind for the selection words: the `.events` file driving it, so every Marine
        /// instance reads `Marine` however the scene named it. An actor with no sheet reads its
        /// own name.
        /// </summary>
        public string KindOfActor(object actor)
        {
            SheetInstance sheet = FindSheetFor(actor);
            if (sheet != null && !string.IsNullOrEmpty(sheet.SourceName))
                return sheet.SourceName;
            return NameOfActor(actor);
        }

        /// <summary>`selection is all units` — something is selected and none of it is a building.</summary>
        public bool SelectionAllUnits => SelectionInfo.AllUnits(Selection.Selected, IsBuildingActor);

        /// <summary>`selection is all buildings` — something is selected and all of it is buildings.</summary>
        public bool SelectionAllBuildings => SelectionInfo.AllBuildings(Selection.Selected, IsBuildingActor);

        /// <summary>
        /// `selection is all Marine` — every selected actor is one kind, matched by the `.events`
        /// file (a trailing `.events` is optional and case does not matter).
        /// </summary>
        public bool SelectionAllKind(string kind)
            => SelectionInfo.AllKind(Selection.Selected, KindOfActor, kind);

        /// <summary>One RTS resource's value; an unset resource reads as 0.</summary>
        public double ResourceValue(string name) => ResourceManager.ReadNumber(Variables, name);

        /// <summary>True when <paramref name="playerId"/> can see <paramref name="actor"/>
        /// in the fog grid. Player 0 is the local player's grid.</summary>
        public bool IsRevealedFor(object actor, int playerId) => Fog.IsVisibleTo(playerId, actor);

        /// <summary>Explicitly reveals a world circle for one player.</summary>
        public bool RevealArea(int playerId, double x, double z, double radius)
            => Fog.RevealArea(playerId, x, z, radius);

        /// <summary>Explicitly hides a world circle for one player.</summary>
        public bool HideArea(int playerId, double x, double z, double radius)
            => Fog.HideArea(playerId, x, z, radius);

        /// <summary>Construction progress 0–100, or 0 when the actor is not building.</summary>
        public double BuildProgressOf(object building) => Construction.ProgressOf(building);

        /// <summary>The unit's order names, active order first.</summary>
        public IReadOnlyList<string> OrderQueueOf(object unit) => Orders.OrderNames(unit);

        public void PushContact(TriggerKind kind, object a, object b)
        {
            foreach (var sheet in sheets)
            {
                if (ReferenceEquals(sheet.Actor, a))
                    sheet.PushQueue.Enqueue(new PushSignal { Kind = kind, Other = b, Name = NameOf(b), Material = World.MaterialOf(b) });
                if (ReferenceEquals(sheet.Actor, b))
                    sheet.PushQueue.Enqueue(new PushSignal { Kind = kind, Other = a, Name = NameOf(a), Material = World.MaterialOf(a) });
            }
        }

        public void SendRawMessage(PushSignal signal, string toName)
        {
            if (string.IsNullOrEmpty(toName))
            {
                RaisePushAll(signal);
                return;
            }
            // Local multiplayer targets (Task 16 Part F): `to player 2` reaches one player,
            // `to all players` both, `to nearest player` whichever is closest to the sender.
            if (Players.IsAllReference(toName))
            {
                bool delivered = false;
                for (int number = 1; number <= Players.MaxPlayers; number++)
                {
                    SheetInstance sheet = FindSheetFor(FindPlayer(number));
                    if (sheet == null)
                        continue;
                    DeliverToSheet(sheet, signal);
                    delivered = true;
                }
                if (!delivered)
                    DeliverToSheet(FindSheetFor(FindNamedActor("Player")), signal);
                return;
            }
            if (Players.TryReadNumber(toName, out int playerNumber))
            {
                DeliverToSheet(FindSheetFor(FindPlayer(playerNumber)), signal);
                return;
            }
            if (Players.IsNearestReference(toName))
            {
                DeliverToSheet(FindSheetFor(NearestPlayer(signal.Other)), signal);
                return;
            }
            foreach (var sheet in sheets)
                if (sheet.ActorName == toName)
                    DeliverToSheet(sheet, signal);
        }

        /// <summary>Queues a message for one sheet, and remembers where a damage landed.</summary>
        private void DeliverToSheet(SheetInstance sheet, PushSignal signal)
        {
            if (sheet == null)
                return;
            // A mismatched attack does nothing at all (Task 23 Part B): damage between two unit
            // types the matchup table says cannot fight never reaches the target's sheet.
            if (signal.Kind == TriggerKind.Message && IsDamageMessage(signal.Name) &&
                !Matchups.CanAttackBetween(Variables, signal.Other, sheet.Actor))
                return;
            sheet.PushQueue.Enqueue(signal);
            if (signal.Kind == TriggerKind.Message && IsDamageMessage(signal.Name))
            {
                NoteDamage(sheet.Actor, signal.Other);
                // A landed shot on an enemy feeds `accuracy` (Task 16 Part G).
                if (IsEnemy(sheet.Actor))
                    Levels.CountHit(Variables);
            }
        }

        /// <summary>Remembers what produced a spawned actor, so `my spawnedFrom` can name it
        /// and the bridge can find the right .events file when the instance was renamed.</summary>
        public void MarkSpawned(object actor, string source)
        {
            if (actor == null || string.IsNullOrEmpty(source))
                return;
            spawnSources[actor] = source;
        }

        /// <summary>
        /// Marks a spawned root and what kind of thing made it (Task 30 Part D). The source is
        /// still <c>my spawnedFrom</c>; the kind is what a save uses to recreate it — a prefab is
        /// spawned from its asset, a clone from its template actor, and a scene is already covered
        /// by the scene section. Children are not roots: a prefab's or scene's tree comes back with
        /// its root.
        /// </summary>
        public void MarkSpawnedRoot(object actor, string source, string kind)
        {
            if (actor == null || string.IsNullOrEmpty(source) || string.IsNullOrEmpty(kind))
                return;
            MarkSpawned(actor, source);
            spawnKinds[actor] = kind.Trim().ToLowerInvariant();
        }

        /// <summary>The spawn kind recorded for a root, or "" for an actor that was not a root.</summary>
        public string SpawnKindOf(object actor)
        {
            if (actor == null)
                return "";
            return spawnKinds.TryGetValue(actor, out string kind) ? kind : "";
        }

        /// <summary>Every actor currently marked as a spawned root, in no particular order.</summary>
        public IReadOnlyList<object> SpawnedRoots()
        {
            var roots = new List<object>();
            foreach (var pair in spawnKinds)
            {
                if (pair.Key != null)
                    roots.Add(pair.Key);
            }
            return roots;
        }

        /// <summary>Forgets both spawn markers for an actor that left the scene.</summary>
        public void ForgetSpawned(object actor)
        {
            if (actor == null)
                return;
            spawnSources.Remove(actor);
            spawnKinds.Remove(actor);
        }

        /// <summary>The prefab / scene / template that spawned this actor, or "" for an
        /// actor that was authored into the scene.</summary>
        public string SpawnedFrom(object actor)
        {
            if (actor == null)
                return "";
            return spawnSources.TryGetValue(actor, out string source) ? source : "";
        }

        public object FindNamedActor(string name)
        {
            foreach (var sheet in sheets)
                if (sheet.ActorName == name)
                    return sheet.Actor;
            // A waypoint, guard post or arena marker is usually a bare EmptyActor with no sheet of
            // its own — and it is still a thing the sheet language has to measure against
            // (`me is near GuardPost by 420`). Triggers already match names against every scene
            // actor (`PollArrival`), so the condition path reads the same actor list instead of
            // claiming a post that is right there is missing.
            foreach (object actor in World.Actors())
                if (actor != null && World.NameOf(actor) == name)
                    return actor;
            return null;
        }

        /// <summary>
        /// Resolves a name the way triggers do (Task 7 G3): <c>player</c> / <c>nearest player</c>
        /// mean the closest player to <paramref name="from"/>, <c>player 2</c> / <c>Player2</c>
        /// name one local player, and every other name is an ordinary actor lookup.
        /// Conditions used to look names up literally, so the portable lowercase <c>player</c>
        /// worked in `when me is near player by 1.5` but silently found nothing in
        /// `me is near player by 60`.
        /// </summary>
        public object FindThing(string name, object from)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            if (Players.IsNearestReference(name))
                return NearestPlayer(from);
            if (Players.TryReadNumber(name, out int number))
            {
                object player = FindPlayer(number);
                if (player != null)
                    return player;
            }
            return FindNamedActor(name);
        }

        public SheetInstance FindActorSheet(string name)
        {
            foreach (var sheet in sheets)
                if (!(sheet.Actor is GlobalHost) && sheet.ActorName == name)
                    return sheet;
            return null;
        }

        // ---------------- local multiplayer (Task 16 Part F) ----------------

        /// <summary>The actor named <c>Player&lt;n&gt;</c> that carries a sheet, or null.</summary>
        public object FindPlayer(int number)
        {
            if (!Players.IsValidNumber(number))
                return null;
            string name = Players.ActorName(number);
            foreach (var sheet in sheets)
                if (string.Equals(sheet.ActorName, name, StringComparison.OrdinalIgnoreCase))
                    return sheet.Actor;
            return null;
        }

        /// <summary>
        /// The closest player to <paramref name="from"/> — what a bare <c>player</c> /
        /// <c>nearest player</c> resolves to in a target position. A living player wins over a
        /// dead one, so an enemy chases the player still in the fight; a single-player scene
        /// whose hero is named <c>Player</c> still answers.
        /// </summary>
        public object NearestPlayer(object from)
        {
            object best = null;
            double bestDistance = double.MaxValue;
            object anyPlayer = null;
            double anyDistance = double.MaxValue;
            for (int number = 1; number <= Players.MaxPlayers; number++)
            {
                object player = FindPlayer(number);
                if (player == null || ReferenceEquals(player, from))
                    continue;
                double distance = from == null ? 0 : World.Distance(from, player);
                if (distance < anyDistance)
                {
                    anyDistance = distance;
                    anyPlayer = player;
                }
                if (HealthOf(player) > 0 && distance < bestDistance)
                {
                    bestDistance = distance;
                    best = player;
                }
            }
            if (best != null)
                return best;
            if (anyPlayer != null)
                return anyPlayer;
            object single = FindNamedActor("Player");
            return ReferenceEquals(single, from) ? null : single;
        }

        /// <summary>
        /// A player is dead when its <c>my Health</c> has reached 0 (TK_Player leaves the body
        /// for the gibs) or when its sheet is gone. A player that never set Health is alive.
        /// </summary>
        public bool IsPlayerAlive(int number)
        {
            object player = FindPlayer(number);
            return player != null && HealthOf(player) > 0;
        }

        /// <summary>True once every player in the scene is dead. No player at all is not "all dead".</summary>
        public bool AllPlayersDead
        {
            get
            {
                bool sawPlayer = false;
                for (int number = 1; number <= Players.MaxPlayers; number++)
                {
                    if (FindPlayer(number) == null)
                        continue;
                    sawPlayer = true;
                    if (IsPlayerAlive(number))
                        return false;
                }
                object single = FindNamedActor("Player");
                if (single != null)
                {
                    sawPlayer = true;
                    if (HealthOf(single) > 0)
                        return false;
                }
                return sawPlayer;
            }
        }

        /// <summary>The number of the player <paramref name="actor"/> is, or 0 for anybody else.</summary>
        public int PlayerNumberOf(object actor)
        {
            if (actor == null)
                return 0;
            for (int number = 1; number <= Players.MaxPlayers; number++)
                if (ReferenceEquals(FindPlayer(number), actor))
                    return number;
            return 0;
        }

        /// <summary>The actor's real name — the bridge uses it to stamp `my shooter` on bullets.</summary>
        public string NameOfActor(object actor)
        {
            return World.NameOf(actor);
        }

        // ---------------- per-player input (Task 16 input follow-ups) ----------------

        /// <summary>Which player owns a physical key, or 0 when the key is global (`P`, `Escape`).</summary>
        public int PlayerForKey(string physicalKey)
        {
            return Input.OwnerOf(physicalKey);
        }

        /// <summary>
        /// The physical key this sheet reads for a written key. A player's sheet turns
        /// <c>Left Arrow</c> / <c>turn left</c> into that player's binding; any other sheet keeps
        /// the written key, so menus and single-player scenes behave exactly as before.
        /// </summary>
        public string ResolveKeyForSheet(SheetInstance sheet, string writtenKey)
        {
            return Input.Resolve(sheet == null ? 0 : sheet.Player, writtenKey);
        }

        /// <summary>
        /// True while the sheet's player holds the written key or the gamepad button bound to it.
        /// <c>when Left Arrow is held</c> on Player2 asks about A, and the left stick works too.
        /// </summary>
        public bool IsKeyHeldFor(SheetInstance sheet, string writtenKey)
        {
            if (string.IsNullOrEmpty(writtenKey))
                return false;
            if (World.IsKeyHeld(ResolveKeyForSheet(sheet, writtenKey)))
                return true;
            int player = sheet == null ? 0 : sheet.Player;
            if (player <= 0 || !Input.TryActionFor(writtenKey, out string action))
                return false;
            string button = Input.ButtonFor(player, action);
            return button.Length > 0 && World.IsGamepadButtonHeld(PlayerInput.GamepadFor(player), button);
        }

        /// <summary>True while the options menu is waiting for the next key or button.</summary>
        public bool IsCapturingKey
        {
            get { return rebindSheet != null && rebindAction.Length > 0; }
        }

        /// <summary>
        /// <c>rebind player 2 Shoot</c> — arms the capture: the next key press (or gamepad
        /// button) on that sheet's watch is stored as player 2's Shoot binding and persisted.
        /// </summary>
        public void BeginRebind(EventContext context, int player, string action)
        {
            if (!Players.IsValidNumber(player) || !PlayerInput.TryReadAction(action, out string canonical))
            {
                OnRuntimeWarning($"I can't rebind \u201C{action}\u201D for player {player} \u2014 the actions are {PlayerInput.ActionNames()}.");
                return;
            }
            rebindSheet = context == null ? null : context.Sheet;
            rebindPlayer = player;
            rebindAction = canonical;
            Variables.SetLocal(context == null ? null : context.Me, "LastBoundKey", ValueBox.OfText(""));
            Variables.SetLocal(context == null ? null : context.Me, "LastBoundAction", ValueBox.OfText(canonical));
            Variables.SetLocal(context == null ? null : context.Me, "LastBoundPlayer", ValueBox.OfNumber(player));
        }

        /// <summary>
        /// Finishes an armed capture with the key (<paramref name="key"/>) or gamepad button
        /// (<paramref name="button"/>) that was just pressed. Returns false when nothing is armed.
        /// </summary>
        public bool TryCompleteCapture(string key, string button)
        {
            if (!IsCapturingKey)
                return false;
            if (!string.IsNullOrEmpty(key))
                Input.SetBinding(rebindPlayer, rebindAction, key);
            else if (!string.IsNullOrEmpty(button))
                Input.SetButton(rebindPlayer, rebindAction, button);
            else
                return false;

            // Persist immediately, so a `bind` label on the options menu refreshes itself.
            Input.SaveTo(Variables);
            PersistKeyboardOverrides();
            string shown = !string.IsNullOrEmpty(key) ? key : button;
            Variables.SetLocal(rebindSheet.Actor, "LastBoundKey", ValueBox.OfText(shown));
            Variables.SetLocal(rebindSheet.Actor, "LastBoundAction", ValueBox.OfText(rebindAction));
            Variables.SetLocal(rebindSheet.Actor, "LastBoundPlayer", ValueBox.OfNumber(rebindPlayer));
            string action = rebindAction;
            rebindSheet = null;
            rebindPlayer = 0;
            rebindAction = "";
            RaisePushAll(new PushSignal { Kind = TriggerKind.BindingChanges, Name = action });
            return true;
        }

        private double HealthOf(object actor)
        {
            return Variables.HasLocal(actor, "Health") ? Variables.GetLocal(actor, "Health").AsNumber() : 1;
        }

        /// <summary>
        /// Polls the two player slots once a tick and pushes the edges: a player already in the
        /// scene has "joined" on the first poll, a health drop to 0 (or a lost sheet) is a death,
        /// and a changed <c>Player&lt;n&gt; Score</c> global is a score change. A death credits a
        /// kill when the last <c>"damage"</c> on that player came from the other player's bullet.
        /// </summary>
        private void TickPlayers()
        {
            for (int number = 1; number <= Players.MaxPlayers; number++)
            {
                PlayerWatch watch = playerWatches[number];
                if (watch == null)
                    watch = playerWatches[number] = new PlayerWatch();

                bool alive = IsPlayerAlive(number);
                string scoreName = Players.VariableName(number, "Score");
                double score = Variables.HasGlobal(scoreName) ? Variables.GetGlobal(scoreName).AsNumber() : 0;

                if (!watch.Initialized)
                {
                    if (alive)
                        RaisePlayer(TriggerKind.PlayerJoins, number);
                }
                else
                {
                    if (alive && !watch.Alive)
                        RaisePlayer(TriggerKind.PlayerJoins, number);
                    if (!alive && watch.Alive)
                        PlayerDied(number);
                }
                if (watch.ScoreKnown && score != watch.Score)
                    RaisePlayer(TriggerKind.PlayerScoreChanges, number);

                watch.Alive = alive;
                watch.Score = score;
                watch.ScoreKnown = true;
                watch.Initialized = true;
            }

            bool allDead = AllPlayersDead;
            if (allDead && !allPlayersDeadRaised)
            {
                allPlayersDeadRaised = true;
                RaisePushAll(new PushSignal { Kind = TriggerKind.AllPlayersDead });
            }
            else if (!allDead)
            {
                allPlayersDeadRaised = false;
            }
        }

        private void RaisePlayer(TriggerKind kind, int number)
        {
            RaisePushAll(new PushSignal
            {
                Kind = kind,
                PlayerA = number,
                Other = FindPlayer(number),
            });
        }

        private void PlayerDied(int number)
        {
            RaisePlayer(TriggerKind.PlayerDies, number);
            object victim = FindPlayer(number);
            if (victim == null || !lastAttacker.TryGetValue(victim, out object attacker))
                return;
            lastAttacker.Remove(victim);
            int killer = PlayerNumberOf(attacker);
            if (killer == 0 || killer == number)
                return;
            RaisePushAll(new PushSignal
            {
                Kind = TriggerKind.PlayerKills,
                PlayerA = killer,
                PlayerB = number,
                Other = victim,
            });
        }

        /// <summary>Remembers who hit what, so a player death can be credited to the other player.</summary>
        private void NoteDamage(object target, object sender)
        {
            if (target == null || sender == null)
                return;
            lastAttacker[target] = ResolveAttacker(sender);
        }

        private static bool IsDamageMessage(string message)
        {
            return string.Equals(message, "damage", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(message, "hurt", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Turns the sender of a damage message into the player who should be credited: a
        /// projectile carries <c>my shooter</c> (stamped by `spawn`), so a bullet from Player1
        /// credits Player1 rather than the bullet clone. Anything else is its own attacker.
        /// </summary>
        private object ResolveAttacker(object sender)
        {
            if (sender == null)
                return null;
            if (Variables.HasLocal(sender, "shooter"))
            {
                string name = Variables.GetLocal(sender, "shooter").AsText();
                if (name.Length > 0)
                {
                    object shooter = FindNamedActor(name);
                    if (shooter != null)
                        return shooter;
                }
            }
            return sender;
        }

        /// <summary>The sheet bound to this exact object, or null. The global Game host never matches.</summary>
        public SheetInstance FindSheetFor(object actor)
        {
            if (actor == null)
                return null;
            foreach (var sheet in sheets)
                if (ReferenceEquals(sheet.Actor, actor) && !(sheet.Actor is GlobalHost))
                    return sheet;
            return null;
        }

        /// <summary>Every sheet driven by one .events file (several actor instances can share it).</summary>
        public List<SheetInstance> SheetsUsingSource(string sourceName)
        {
            var found = new List<SheetInstance>();
            foreach (var sheet in sheets)
                if (sheet.SourceName == sourceName)
                    found.Add(sheet);
            return found;
        }

        public void RemoveSheet(SheetInstance sheet)
        {
            for (int i = sheets.Count - 1; i >= 0; i--)
                if (ReferenceEquals(sheets[i], sheet))
                    sheets.RemoveAt(i);
        }

        public void BagAdd(object owner, string thing)
        {
            BagAdd(owner, thing, null);
        }

        /// <summary><c>add &lt;thing&gt; to my bag</c>. <paramref name="item"/> is the actor the
        /// name came from when one was resolved, so a rolled item keeps its own affixes; pass
        /// null for a plain name (hand-authored items work exactly as before).
        /// <paramref name="placeInGrid"/> is false only for the one caller that placed the item
        /// itself (`add … to my inventory at x,y`), so an item lands in one set of cells, not
        /// two.</summary>
        public void BagAdd(object owner, string thing, object item, bool placeInGrid = true)
        {
            var bag = BagOf(owner);
            bag.TryGetValue(thing, out int count);
            bag[thing] = count + 1;
            if (item != null)
            {
                if (!bagItems.TryGetValue(owner, out var carried))
                {
                    carried = new Dictionary<string, List<object>>(StringComparer.OrdinalIgnoreCase);
                    bagItems[owner] = carried;
                }
                if (!carried.TryGetValue(thing, out var list))
                {
                    list = new List<object>();
                    carried[thing] = list;
                }
                list.Add(item);
            }
            // The bag is the store and the grid is its view, so the placement happens at this one
            // seam (Task_FPS Phase 6 Part B decision) instead of in every sheet that picks
            // something up.
            if (placeInGrid)
                PlaceInInventory(owner, thing);
        }

        public void BagRemove(object owner, string thing)
        {
            TakeBagItem(owner, thing, out _);
        }

        /// <summary>
        /// The actors carried under one bag name, in pickup order, as the names a save writes and
        /// a load resolves (Task 37 F14). Only the instances are named; the count stays with the
        /// bag itself.
        /// </summary>
        public IEnumerable<string> BagInstances(object owner, string thing)
        {
            if (!bagItems.TryGetValue(owner, out var carried) ||
                !carried.TryGetValue(thing, out var list) || list.Count == 0)
                return Array.Empty<string>();
            var names = new List<string>();
            foreach (object item in list)
                names.Add(NameOfActor(item));
            return names;
        }

        /// <summary>
        /// Puts one carried instance back under a bag name without touching the count, which the
        /// save restored from its own stack record (Task 37 F14). Unlike
        /// <see cref="BagAdd(object, string, object, bool)"/> this
        /// is not a pickup: it must not increment anything.
        /// </summary>
        public void RegisterBagItem(object owner, string thing, object item)
        {
            if (owner == null || string.IsNullOrEmpty(thing) || item == null)
                return;
            if (!bagItems.TryGetValue(owner, out var carried))
            {
                carried = new Dictionary<string, List<object>>(StringComparer.OrdinalIgnoreCase);
                bagItems[owner] = carried;
            }
            if (!carried.TryGetValue(thing, out var list))
            {
                list = new List<object>();
                carried[thing] = list;
            }
            list.Add(item);
        }

        /// <summary>
        /// Takes one <paramref name="thing"/> out of the bag (count and carried instance), reporting
        /// whether the bag had one and which actor it came from. <c>equip</c> uses this so the
        /// wearer gets the stats of the ring that was actually picked up.
        /// </summary>
        public bool TakeBagItem(object owner, string thing, out object item)
        {
            return TakeBagItem(owner, thing, 0, out item);
        }

        /// <summary>
        /// Takes the <paramref name="index"/>-th (0-based) <paramref name="thing"/> out of the bag and
        /// reports the actor that carried that instance — `equip Ring 2` asks for index 1, so two
        /// rings are told apart (Task 37 F11). A bag count above the carried actors' count (items
        /// added by name only) still decrements, with no actor at that place to report.
        /// </summary>
        public bool TakeBagItem(object owner, string thing, int index, out object item,
            bool syncGrid = true)
        {
            item = null;
            if (!bags.TryGetValue(owner, out var bag) || !bag.TryGetValue(thing, out int count))
                return false;
            if (index < 0)
                index = 0;
            count--;
            if (count <= 0)
                bag.Remove(thing);
            else
                bag[thing] = count;
            if (bagItems.TryGetValue(owner, out var carried) && carried.TryGetValue(thing, out var list) && list.Count > 0 &&
                index < list.Count)
            {
                item = list[index];
                list.RemoveAt(index);
                if (list.Count == 0)
                    carried.Remove(thing);
            }
            // Hand-authored items are often only a name in the bag; fall back to the actor that
            // carries that name so its `gets equipped` sheet (and any roll) still resolves.
            if (item == null)
                item = FindNamedActor(thing);
            // The other half of the bag/grid seam: a take leaves the grid too, unless the caller
            // already took the item off a named cell (`remove … from my inventory slot <n>`).
            if (syncGrid)
                RemoveFromInventory(owner, thing);
            return true;
        }

        /// <summary>The actor a bag name refers to right now, or null.</summary>
        public object BagItemFor(EventContext context, string thing)
        {
            if (context == null || string.IsNullOrEmpty(thing))
                return null;
            if (string.Equals(thing, "other", StringComparison.OrdinalIgnoreCase))
                return context.Other;
            if (string.Equals(thing, "me", StringComparison.OrdinalIgnoreCase))
                return context.Me;
            return FindThing(thing, context.Me);
        }

        public bool BagHas(object owner, string thing)
        {
            return bags.TryGetValue(owner, out var bag) && bag.TryGetValue(thing, out int count) && count > 0;
        }

        public int BagCount(object owner, string thing)
        {
            return bags.TryGetValue(owner, out var bag) && bag.TryGetValue(thing, out int count) ? count : 0;
        }

        /// <summary>
        /// The item-name half of `my bag count of` (Task_FPS Phase 6 Part A): the parser
        /// stores the read as this prefix plus the item name, and
        /// <see cref="EventContext.ReadMy"/> turns it back into <see cref="BagCount"/>.
        /// </summary>
        public const string BagCountPrefix = "bag count of ";

        /// <summary>A fresh inventory's size, from these two globals (Task_FPS Phase 6 Part B);
        /// the defaults are the 8x5 block Part C authors.</summary>
        public const string InventoryWidthVariable = "InventoryWidth";
        public const string InventoryHeightVariable = "InventoryHeight";
        public const int DefaultInventoryWidth = 8;
        public const int DefaultInventoryHeight = 5;

        /// <summary>
        /// This actor's inventory grid, created on first use at `InventoryWidth` x
        /// `InventoryHeight` (8x5 when the project sets neither). The size is read once, when the
        /// grid is made, so a word that changes the globals later cannot reshape a grid items are
        /// already sitting in.
        /// </summary>
        public GridInventory InventoryOf(object owner)
        {
            if (inventories.TryGetValue(owner, out GridInventory grid))
                return grid;
            // A grid size nobody set is not a missing value worth warning about, so the globals
            // are only read when they exist.
            int width = Variables.HasGlobal(InventoryWidthVariable)
                ? (int)Math.Round(Variables.GetGlobal(InventoryWidthVariable).AsNumber())
                : 0;
            int height = Variables.HasGlobal(InventoryHeightVariable)
                ? (int)Math.Round(Variables.GetGlobal(InventoryHeightVariable).AsNumber())
                : 0;
            grid = new GridInventory(
                width > 0 ? width : DefaultInventoryWidth,
                height > 0 ? height : DefaultInventoryHeight);
            inventories[owner] = grid;
            return grid;
        }

        /// <summary>The grid this actor already has, or null — so merely painting a window never
        /// creates one.</summary>
        public GridInventory InventoryFor(object owner)
        {
            return owner != null && inventories.TryGetValue(owner, out GridInventory grid) ? grid : null;
        }

        /// <summary>The authored cell block the 2-D inventory paints onto (Task_FPS Phase 6 Part
        /// C), from the `InventoryGrid` global so a project can rename its panel; `BagGrid` when
        /// the project sets nothing. Read without a read-before-set warning, like the grid size.</summary>
        public const string InventoryGridVariable = "InventoryGrid";
        /// <summary>The 2-D block's own name, deliberately not `BagGrid`: that one belongs to the
        /// flat stack list `fill grid … from my bag` paints (`Bag.events`), so a scene can load
        /// both sheets without two painters on one block (Task_FPS Phase 6 Part C decision).</summary>
        public const string DefaultInventoryGrid = "InventoryGrid";

        public string InventoryGridName
        {
            get
            {
                if (!Variables.HasGlobal(InventoryGridVariable))
                    return DefaultInventoryGrid;
                string name = Variables.GetGlobal(InventoryGridVariable).AsText();
                return string.IsNullOrWhiteSpace(name) ? DefaultInventoryGrid : name.Trim();
            }
        }

        /// <summary>
        /// The money pool's name (Task_FPS Phase 6 Part D): `my Credits` unless the project sets the
        /// `CurrencyName` global, so a game about gold, caps or credits renames it once. Read
        /// without a read-before-set warning, like the grid's size and block name.
        /// </summary>
        public const string CurrencyVariable = "CurrencyName";
        public const string DefaultCurrency = "Credits";

        public string CurrencyName
        {
            get
            {
                if (!Variables.HasGlobal(CurrencyVariable))
                    return DefaultCurrency;
                string name = Variables.GetGlobal(CurrencyVariable).AsText();
                return string.IsNullOrWhiteSpace(name) ? DefaultCurrency : name.Trim();
            }
        }

        /// <summary>This actor's money, 0 when the pool was never written — a fresh player is
        /// broke, not missing a variable, so no warning fires.</summary>
        public double MoneyOf(object actor)
        {
            string currency = CurrencyName;
            if (actor == null || !Variables.HasLocal(actor, currency))
                return 0;
            return Variables.GetLocal(actor, currency).AsNumber();
        }

        public void SetMoney(object actor, double amount)
        {
            if (actor == null)
                return;
            Variables.SetLocal(actor, CurrencyName, ValueBox.OfNumber(amount < 0 ? 0 : amount));
        }

        /// <summary>
        /// How many of an item the vendor still has: its `Stock` row, -1 for unlimited. The shelf
        /// is remembered per runtime, so one purchase stays bought — until `VendorData.events`
        /// loads again, which drops every remembered shelf back to the file's numbers.
        /// </summary>
        public int VendorStock(string item)
        {
            SyncVendorStock();
            if (string.IsNullOrEmpty(item))
                return -1;
            if (vendorStock.TryGetValue(item, out int known))
                return known;
            int stock = VendorData.TryGet(Variables, item, out VendorRow row) ? row.Stock : -1;
            vendorStock[item] = stock;
            return stock;
        }

        /// <summary>Drops the remembered shelves when `VendorData.events` was reloaded, so the
        /// numbers come from the file again instead of from the last shopping trip.</summary>
        private void SyncVendorStock()
        {
            if (vendorStockVersion == VendorData.Version)
                return;
            vendorStock.Clear();
            vendorStockVersion = VendorData.Version;
        }

        /// <summary>The cell this actor is holding (Task_FPS Phase 6 Part C), 1-based, or 0.</summary>
        public int HeldCell(object owner)
        {
            return owner != null && heldCells.TryGetValue(owner, out int cell) ? cell : 0;
        }

        /// <summary>
        /// Paints this actor's 2-D inventory into the authored cell block: one slot per cell, the
        /// item's top-left carrying the name and every covered cell tinted (Task_FPS Phase 6 Part
        /// C). Returns the block's slots for the bridge, or null when the actor has no grid, so
        /// merely opening a window never builds one.
        /// </summary>
        public IReadOnlyList<GridSlot> PaintInventory(object owner)
        {
            GridInventory grid = InventoryFor(owner);
            if (grid == null)
                return null;
            Grids.FillCells(InventoryGridName, GridManager.CellsOf(grid));
            return Grids.SlotsFor(InventoryGridName);
        }

        /// <summary>Forgets an actor's grid. A load rebuilds it by auto-place from the bag, which
        /// is the save hand-off Phase 6 Part B decided (see Phase 8).</summary>
        public void ForgetInventory(object owner)
        {
            inventories.Remove(owner);
        }

        /// <summary>
        /// Rebuilds an actor's grid from the bag by auto-place, which is what a load does
        /// (Task_FPS Phase 6 Part B decision): the old cells are dropped, then one instance of
        /// each bag stack is placed in sorted name order, so the same bag always lands in the
        /// same cells. Cells are never saved — this is the other half of that hand-off.
        /// </summary>
        public void RebuildInventory(object owner)
        {
            if (owner == null)
                return;
            ForgetInventory(owner);
            GridInventory grid = InventoryOf(owner);
            foreach (string name in BagNames(owner))
            {
                int count = BagCount(owner, name);
                ItemData.Footprint(Variables, name, out int width, out int height, out int maxStack);
                for (int i = 0; i < count; i++)
                    grid.TryAutoPlace(name, width, height, maxStack, out _);
            }
            OnInventoryChanged(owner);
        }

        /// <summary>
        /// Puts one just-carried item into this actor's grid (Task_FPS Phase 6 Part B decision):
        /// the bag is the truth and the grid is a 2-D view of it, so the placement lives beside
        /// the bag write rather than in every pickup block. Only an actor that paints a grid pays
        /// for it — one that already has a grid, or a player, whose inventory window always
        /// exists — so an enemy or NPC pickup neither builds an 8x5 grid nor wakes the painter.
        /// A grid with no room never refuses the bag — the item is still carried, and one warning
        /// says it is not shown yet — because loot must not be lost to an invisible full grid.
        /// </summary>
        private void PlaceInInventory(object owner, string thing)
        {
            if (owner == null || string.IsNullOrEmpty(thing))
                return;
            GridInventory grid = InventoryFor(owner);
            if (grid == null)
            {
                // Nothing paints this actor's cells, so there is nothing to place into: an
                // enemy's `add … to my bag` stays a bag write. A player is the exception,
                // because the one window the game always has is theirs.
                if (!Players.IsPlayerActorName(NameOfActor(owner)))
                    return;
                grid = InventoryOf(owner);
            }
            ItemData.Footprint(Variables, thing, out int width, out int height, out int maxStack);
            if (grid.TryAutoPlace(thing, width, height, maxStack, out _))
            {
                OnInventoryChanged(owner);
                return;
            }
            OnRuntimeWarning(
                $"`add {thing} to my bag` carried it, but it has no cell in my inventory — " +
                $"{GridInventory.Describe(grid.LastRefusal)}. It appears when a cell frees up.");
        }

        /// <summary>The take half of the bag/grid seam: drops one instance of the name, if the
        /// actor's grid has one. A grid that was never made has nothing to drop.</summary>
        private void RemoveFromInventory(object owner, string thing)
        {
            GridInventory grid = InventoryFor(owner);
            if (grid == null || !grid.RemoveOne(thing))
                return;
            OnInventoryChanged(owner);
        }

        /// <summary>Record that <paramref name="wearer"/> is now wearing <paramref name="thing"/>.</summary>
        public void EquipItem(object wearer, string thing)
        {
            EquipItem(wearer, thing, null);
        }

        /// <summary>
        /// Wears <paramref name="thing"/>, applying any rolled affixes from the item actor
        /// <paramref name="item"/> (Task 9 E7). Hand-authored items pass null and keep doing their
        /// stat push in their own `when me gets equipped` sheet.
        /// </summary>
        public void EquipItem(object wearer, string thing, object item)
        {
            if (!equipped.TryGetValue(wearer, out var set))
            {
                set = new HashSet<string>();
                equipped[wearer] = set;
            }
            set.Add(thing);
            if (item != null)
                Affixes.Apply(Variables, wearer, thing, item);
        }

        /// <summary>Record that <paramref name="wearer"/> is no longer wearing <paramref name="thing"/>.</summary>
        public void UnequipItem(object wearer, string thing)
        {
            if (equipped.TryGetValue(wearer, out var set))
            {
                set.Remove(thing);
                if (set.Count == 0)
                    equipped.Remove(wearer);
            }
            // Take back exactly the stats this item added, never a recomputed guess.
            Affixes.Remove(Variables, wearer, thing);
            // ...and empty the slot it was in (Task 37 F9), so `my RingSlot` never names a ring
            // that is no longer worn.
            ClearEquippedSlot(wearer, thing);
        }

        public bool IsEquipped(object wearer, string thing)
        {
            return equipped.TryGetValue(wearer, out var set) && set.Contains(thing);
        }

        /// <summary>
        /// The slot an item goes in, as the wearer variable that holds it — `my RingSlot` for a ring
        /// (Task 37 F9). "" for an item with no `ItemData.events` base, which keeps a hand-authored
        /// item's pre-F9 behaviour.
        /// </summary>
        public string SlotOf(string thing)
        {
            return EquipSlots.VariableFor(Variables, thing);
        }

        /// <summary>
        /// What <paramref name="wearer"/> has in that slot right now, or "". The recorded slot is
        /// checked first, then the variable a `my &lt;Slot&gt;Slot` write (or a restored save) left behind.
        /// </summary>
        public string EquippedInSlot(object wearer, string slotVariable)
        {
            if (string.IsNullOrEmpty(slotVariable))
                return "";
            if (slotItems.TryGetValue(wearer, out var map) &&
                map.TryGetValue(slotVariable, out string held) && !string.IsNullOrEmpty(held))
                return held;
            // The slot variable is only written once something is worn, so a fresh actor reading
            // its own `my WeaponSlot` here is empty rather than a read-before-set mistake — which
            // is what the first `equip` would otherwise warn about (Task_FPS Phase 6 Part F).
            return Variables.HasLocal(wearer, slotVariable)
                ? Variables.GetLocal(wearer, slotVariable).AsText()
                : "";
        }

        /// <summary>Records what the wearer now wears in a slot and writes `my &lt;Slot&gt;Slot`.</summary>
        public void SetEquippedSlot(object wearer, string slotVariable, string thing)
        {
            if (string.IsNullOrEmpty(slotVariable))
                return;
            if (!slotItems.TryGetValue(wearer, out var map))
            {
                map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                slotItems[wearer] = map;
            }
            map[slotVariable] = thing;
            Variables.SetLocal(wearer, slotVariable, ValueBox.OfText(thing));
        }

        /// <summary>
        /// Clears a slot variable that still holds <paramref name="thing"/> — `unequip` and `drop`
        /// call it, so a ring taken off leaves `my RingSlot` empty. A slot already holding another
        /// item is left alone.
        /// </summary>
        public void ClearEquippedSlot(object wearer, string thing)
        {
            string slotVariable = SlotOf(thing);
            if (slotVariable.Length == 0)
                return;
            if (!string.Equals(EquippedInSlot(wearer, slotVariable), thing, StringComparison.OrdinalIgnoreCase))
                return;
            if (slotItems.TryGetValue(wearer, out var map))
                map.Remove(slotVariable);
            Variables.SetLocal(wearer, slotVariable, ValueBox.OfText(""));
        }

        /// <summary>
        /// Equips a name from the bag (Task 37 F9): the item's `&lt;Base&gt;Slot` decides the wearer's slot,
        /// and an item already in it is swapped out — its stats taken back exactly, its `gets
        /// unequipped` raised on the wearer's behalf, and the item itself returned to the bag — so a
        /// second ring replaces the first instead of stacking. Returns the displaced item's name, or
        /// "" when the slot was free. Items with no base row keep the pre-F9 behaviour.
        /// </summary>
        public string EquipFromBag(object wearer, string thing)
        {
            return EquipFromBag(wearer, thing, 0);
        }

        /// <summary>
        /// Equips the <paramref name="index"/>-th (0-based) carried instance of a name — `equip Ring 2`
        /// wears the second ring in the bag (Task 37 F11) — so the player picks between same-named
        /// items. An index the bag does not have changes nothing, like `equip` on a name it lacks.
        /// </summary>
        public string EquipFromBag(object wearer, string thing, int index)
        {
            if (index < 0)
                index = 0;
            if (BagCount(wearer, thing) <= index)
                return "";
            if (!TakeBagItem(wearer, thing, index, out object item))
                return "";
            string slotVariable = SlotOf(thing);
            string displaced = slotVariable.Length == 0 ? "" : DisplaceSlot(wearer, slotVariable, thing, item);
            EquipItem(wearer, thing, item);
            if (slotVariable.Length > 0)
                SetEquippedSlot(wearer, slotVariable, thing);
            // the item's `gets equipped` event runs with the wearer as `me`
            foreach (var sheet in SheetsUsingSource(thing))
                sheet.PushQueue.Enqueue(new PushSignal { Kind = TriggerKind.Equipped, MeOverride = wearer });
            return displaced;
        }

        /// <summary>
        /// Takes whatever is in a slot off before the new item goes on: the stats it added come back
        /// exactly (`ItemAffixes`), the item returns to the bag with the actor that carried its roll,
        /// and its `gets unequipped` is queued as a normal push on the wearer's behalf.
        /// </summary>
        private string DisplaceSlot(object wearer, string slotVariable, string incoming, object incomingItem)
        {
            string previous = EquippedInSlot(wearer, slotVariable);
            if (previous.Length == 0)
                return "";
            // Two rings are both called "Ring", so the name only says which slot is busy; the
            // instance decides whether this is a re-equip of the same ring or a real swap.
            object previousItem = Affixes.WornActor(wearer, previous);
            if (previousItem != null && ReferenceEquals(previousItem, incomingItem))
                return "";
            if (previousItem == null && incomingItem == null &&
                string.Equals(previous, incoming, StringComparison.OrdinalIgnoreCase))
            {
                // Two hand-authored props of the same name are indistinguishable, so this is the
                // old "already wearing it" case; anything else in the slot is a real swap.
                return "";
            }
            UnequipItem(wearer, previous);
            BagAdd(wearer, previous, previousItem);
            foreach (var sheet in SheetsUsingSource(previous))
                sheet.PushQueue.Enqueue(new PushSignal { Kind = TriggerKind.Unequipped, MeOverride = wearer });
            return previous;
        }

        public void Tick(double time)
        {
            Time = time;
            // `aim` lapses when its timeout runs out (Task 27 Part A). Advanced before the
            // push queues are drained so a lapse lands in the same tick.
            double aimDelta = time - lastTargetingTick;
            if (aimDelta > 0)
                Targeting.Tick(aimDelta > 1 ? 1 : aimDelta);
            lastTargetingTick = time;
            // Buffs count down here too (Task 27 Part C), and each expiry is pushed before the
            // drain below so `when buff "stim" ends` runs in the tick it ran out.
            double buffDelta = time - lastBuffTick;
            if (buffDelta > 0)
            {
                foreach (BuffEnd end in Buffs.Tick(Variables, buffDelta > 1 ? 1 : buffDelta))
                    RaisePush(end.Actor, new PushSignal
                    {
                        Kind = TriggerKind.BuffEnds,
                        Name = end.Name,
                        Other = end.Source,
                    });
            }
            lastBuffTick = time;
            // Shared ability timers advance in one loop here (Task 27 Part E), with the same
            // one-second clamp so a hitched frame cannot drain every cooldown at once.
            double cooldownDelta = time - lastCooldownTick;
            if (cooldownDelta > 0)
                Cooldowns.Tick(cooldownDelta > 1 ? 1 : cooldownDelta);
            lastCooldownTick = time;
            // Typewriter lines advance before the push queues are drained, so a line that
            // finishes this tick answers `when text finishes` in the same tick (Task 35 Part A).
            double typingDelta = time - lastTypingTick;
            if (typingDelta > 0)
                AdvanceTyping(typingDelta > 1 ? 1 : typingDelta);
            lastTypingTick = time;
            // A dialogue line that finished typing pushes its conversation's cursor on before the
            // push queues are drained, so the next line types (or `when dialogue ends` runs) in
            // the same tick the line finished (Task 50 Part B).
            Runner.Tick(this);
            // Sounds are momentary: drop the ones older than the bus's memory before this tick's
            // actions can add new ones, so a shot fired now is heard now and not a minute later.
            Sounds.Expire(Time);
            // Control group keys are global input: raise ControlGroupPressed on the enter
            // edge before the push queues are drained so the event runs this same tick.
            Selection.PollControlGroupKeys(World);
            // Production completions are pushed before the drain below, so a
            // `when <building> finishes training <unit>` event runs this same tick.
            Production.Tick(this, Time);
            // Research completions are pushed before the drain too, so `when research finishes`
            // (and its named forms) run in the tick the upgrade landed.
            Research.Tick(this, Time);
            // Construction completions are pushed before the drain below, so a
            // `when construction completes` event runs this same tick.
            Construction.Tick(this);
            // Fog edges (`when area becomes revealed`, `when <unit> enters fog`) are pushed
            // before the drain too, so they run in the tick the vision changed (Task 18 Part F).
            Fog.Tick(this);
            // Player joins/deaths/score edges (Task 16 Part F) are pushed before the drain too,
            // so `when player 1 dies` runs in the same tick its health reached 0.
            TickPlayers();
            // Level clock, accuracy and `when all enemies dead` (Task 16 Part G).
            TickLevel(time);
            var snapshot = sheets.ToArray();
            foreach (var sheet in snapshot)
            {
                for (int i = 0; i < sheet.FiredThisTick.Length; i++)
                    sheet.FiredThisTick[i] = false;
            }

            foreach (var sheet in snapshot)
            {
                if (sheet.Waiting.Count == 0)
                    continue;
                var pendingSnapshot = new List<PendingRun>(sheet.Waiting);
                sheet.Waiting.Clear();
                foreach (var pending in pendingSnapshot)
                {
                    if (pending.ResumeAt <= Time)
                    {
                        int pendingEventIndex = sheet.Program.Events.IndexOf(pending.Event);
                        CaseRecord pendingCase = null;
                        if (sheet.CasesByEvent != null)
                            sheet.CasesByEvent.TryGetValue(pendingEventIndex, out pendingCase);
                        var prevCase = sheet.CurrentCase;
                        sheet.CurrentCase = pendingCase;
                        if (pendingCase != null)
                        {
                            if (pendingCase.State == CaseState.Idle)
                                pendingCase.StartedAt = Time;
                            pendingCase.State = CaseState.Running;
                        }
                        bool suspended = RunBody(pending.Sheet, pending.Event, pending.Context, pending.LineIndex, pending.Gate, pending.ConditionGate);
                        sheet.CurrentCase = suspended ? pendingCase : prevCase;
                        if (!suspended && pendingCase != null && pendingCase.State == CaseState.Running)
                        {
                            if (pendingCase.Entered)
                                SelfTest.Pass(pendingCase);
                            else
                                pendingCase.State = CaseState.Skipped;
                        }
                    }
                    else
                        sheet.Waiting.Add(pending);
                }
            }

            foreach (var sheet in snapshot)
            {
                while (sheet.PushQueue.Count > 0)
                {
                    var signal = sheet.PushQueue.Dequeue();
                    for (int eventIndex = 0; eventIndex < sheet.Program.Events.Count; eventIndex++)
                    {
                        if (sheet.FiredThisTick[eventIndex])
                            continue;
                        if (!Matches(sheet, sheet.Triggers[eventIndex], signal))
                            continue;
                        var pushEv = sheet.Program.Events[eventIndex];
                        if (pushEv.RequiredState.Length > 0 && sheet.CurrentState != pushEv.RequiredState)
                            continue;
                        // A pattern message hands its captured numbers to the sheet before the
                        // body runs: `my amount` (the slot's name) and `my DamageTaken`.
                        if (sheet.Triggers[eventIndex].MessagePattern)
                            BindMessageCaptures(sheet, sheet.Triggers[eventIndex], signal);
                        // A row/slot click hands the cell's value to the body as `my ClickedRow`
                        // / `my ClickedSlot` (Task 34 Part C).
                        if (sheet.Triggers[eventIndex].Cell != ClickedCell.None)
                            BindClickedCell(sheet, sheet.Triggers[eventIndex]);
                        if (IsContactKind(signal.Kind) && signal.Other != null)
                        {
                            // A distance poll already fired this pair: ignore the collider's echo.
                            if (sheet.PolledContacts[eventIndex].Contains(signal.Other))
                                continue;
                            // A name match locks to enter-edge; a material-only match fires
                            // continuously, so don't let Contacts suppress a later poll.
                            var desc = sheet.Triggers[eventIndex];
                            bool pushMatchedByName = desc.RequireName.Length == 0 || desc.RequireName == "me" || signal.Name == desc.RequireName;
                            if (pushMatchedByName)
                                sheet.Contacts[eventIndex].Add(signal.Other); // and don't let a later poll refire it
                        }
                        RunEvent(sheet, eventIndex, signal.Other, signal.MeOverride);
                    }
                }
            }

            foreach (var sheet in snapshot)
            {
                for (int eventIndex = 0; eventIndex < sheet.Program.Events.Count; eventIndex++)
                {
                    if (sheet.FiredThisTick[eventIndex])
                        continue;
                    TryPolled(sheet, eventIndex);
                }
            }

            // Task 51 Part B: once no self-test case is actively running, the round is over —
            // time out stuck cases, mark idle ones Skipped, sync the counters to globals and
            // raise `when self test ends` exactly once.
            TrySettleSelfTest();

            foreach (var sheet in snapshot)
                sheet.LastState = sheet.CurrentState;

            // `next level` asked for a scene: load it only now, so the events queued with the
            // signal (`when level completes`) have had their run this tick.
            if (pendingLevel.Length > 0)
            {
                string next = pendingLevel;
                pendingLevel = "";
                OnLevelAdvance(next);
            }
        }

        /// <summary>
        /// Task 51 Part B: settle the self-test round once no case is actively running. Cases
        /// past their deadline fail with a timeout; any case still Idle is Skipped. Then
        /// `when self test ends` is raised exactly once and one PASS/FAIL/SKIP line is printed
        /// per case.
        /// </summary>
        private void TrySettleSelfTest()
        {
            if (SelfTest.Cases.Count == 0 || SelfTest.SelfTestEndsRaises > 0)
                return;
            // Time out any case that has been running past its deadline.
            foreach (var c in SelfTest.Cases)
            {
                if (c.State == CaseState.Running && Time - c.StartedAt >= SelfTest.TimeoutSeconds)
                {
                    string stuck = c.LastStatement.Length > 0 ? c.LastStatement : "<line>";
                    SelfTest.Fail(c, $"timed out after {SelfTest.TimeoutSeconds}s; stuck on \"{stuck}\"");
                }
            }
            // If a case is still running (suspended on a wait), the round is not over yet.
            if (SelfTest.Cases.Any(c => c.State == CaseState.Running))
                return;
            // Mark idle cases Skipped (their gate never opened).
            foreach (var c in SelfTest.Cases)
                if (c.State == CaseState.Idle)
                    c.State = CaseState.Skipped;
            // Sync the counters to globals so bare `TestPassed` / `TestFailed` work in conditions.
            Variables.SetGlobal("TestPassed", ValueBox.OfNumber(SelfTest.TestPassed));
            Variables.SetGlobal("TestFailed", ValueBox.OfNumber(SelfTest.TestFailed));
            SelfTest.SelfTestEndsRaises++;
            RaisePushAll(new PushSignal { Kind = TriggerKind.SelfTestEnds });
            PrintSelfTestReport();
        }

        private void PrintSelfTestReport()
        {
            foreach (var c in SelfTest.Cases)
            {
                switch (c.State)
                {
                    case CaseState.Passed:
                        Console.WriteLine($"PASS {c.Label}");
                        break;
                    case CaseState.Failed:
                        Console.WriteLine($"FAIL {c.Label} {c.FailureReason}");
                        break;
                    case CaseState.Skipped:
                        Console.WriteLine($"SKIP {c.Label} {c.GateText}");
                        break;
                }
            }
            // The count the play-check reads: one line, after the case lines, so "PASS 12 /
            // FAIL 1" is the answer to the editor run rather than something to tally by hand.
            Console.WriteLine($"self test: PASS {SelfTest.TestPassed} / FAIL {SelfTest.TestFailed} / SKIP {SelfTest.SkippedCount()}");
        }

        /// <summary>
        /// Once a tick: refreshes the level clock and accuracy, and raises
        /// <c>when all enemies dead</c> on the edge from "some enemy alive" to "none". An
        /// enemy is any actor whose sheet carries `my Type` (what `enemy type` writes).
        /// </summary>
        private void TickLevel(double time)
        {
            Levels.Tick(time, Variables);
            bool living = false;
            foreach (var sheet in sheets)
            {
                if (!IsEnemy(sheet.Actor))
                    continue;
                enemiesSeen = true;
                if (EnemyHealthOf(sheet.Actor) > 0)
                    living = true;
            }
            bool allDead = enemiesSeen && !living;
            if (allDead && !allEnemiesDeadRaised)
            {
                allEnemiesDeadRaised = true;
                RaisePushAll(new PushSignal { Kind = TriggerKind.AllEnemiesDead });
            }
            else if (!allDead)
            {
                allEnemiesDeadRaised = false;
            }
        }

        /// <summary>An enemy is an actor whose sheet was given a type by `enemy type`.</summary>
        /// <summary>
        /// Whether an actor counts as an enemy for level completion and run statistics: it has a
        /// type and has not declared itself a bystander. A type can opt out with `my Hostile
        /// false` (the Civilian, Task 16 Part I), so a cleared level does not wait on civilians
        /// and shooting one spoils nobody's accuracy.
        /// </summary>
        private bool IsEnemy(object actor)
        {
            if (actor == null || actor is GlobalHost)
                return false;
            if (TypeOf(actor).Length == 0)
                return false;
            if (Variables.HasLocal(actor, "Hostile"))
                return Variables.GetLocal(actor, "Hostile").AsBoolean();
            return true;
        }

        private string TypeOf(object actor)
        {
            return Variables.HasLocal(actor, "Type") ? Variables.GetLocal(actor, "Type").AsText() : "";
        }

        /// <summary>
        /// The enemy's remaining hit points. The enemy sheets in this project spell the stat
        /// lowercase (`my health`), while `enemy type` seeds the capitalised `my Health`; either
        /// spelling answers here, and an enemy with neither counts as alive.
        /// </summary>
        private double EnemyHealthOf(object actor)
        {
            if (Variables.HasLocal(actor, "health"))
                return Variables.GetLocal(actor, "health").AsNumber();
            if (Variables.HasLocal(actor, "Health"))
                return Variables.GetLocal(actor, "Health").AsNumber();
            return 1;
        }

        private string NameOf(object actor)
        {
            return World.NameOf(actor);
        }

        private static bool IsContactKind(TriggerKind kind)
        {
            return kind == TriggerKind.Touches || kind == TriggerKind.Overlaps;
        }

        private static bool IsBuildingKind(TriggerKind kind)
        {
            return kind == TriggerKind.BuildingPlaced ||
                   kind == TriggerKind.ConstructionCompleted ||
                   kind == TriggerKind.BuildingDestroyed ||
                   kind == TriggerKind.LiftOff ||
                   kind == TriggerKind.Lands;
        }

        private static bool IsProductionKind(TriggerKind kind)
        {
            return kind == TriggerKind.TrainingStarted ||
                   kind == TriggerKind.TrainingFinished ||
                   kind == TriggerKind.ProductionQueueEmpty;
        }

        private static bool IsResearchKind(TriggerKind kind)
        {
            return kind == TriggerKind.ResearchStarted ||
                   kind == TriggerKind.ResearchFinished ||
                   kind == TriggerKind.ResearchQueueEmpty;
        }

        private static bool IsOrderKind(TriggerKind kind)
        {
            return kind == TriggerKind.OrderCompletes ||
                   kind == TriggerKind.OrderStarts ||
                   kind == TriggerKind.PathBlocked;
        }

        private Dictionary<string, int> BagOf(object owner)
        {
            if (!bags.TryGetValue(owner, out var bag))
            {
                // Every bag word matches an item name however it is cased (Task_FPS Phase 6
                // Part A), so `add Sword to my bag` is the one stack `my bag has sword`,
                // `my bag count of sword` and `remove sword from my bag` all mean. The first
                // spelling a stack was added under stays the name `my bag` shows.
                bag = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                bags[owner] = bag;
            }
            return bag;
        }

        /// <summary>
        /// The item names in this owner's bag with a positive count, sorted so a save is stable
        /// (Task 30 Part C). The counts themselves come from <see cref="BagCount"/>.
        /// </summary>
        public IEnumerable<string> BagNames(object owner)
        {
            Dictionary<string, int> bag;
            if (!bags.TryGetValue(owner, out bag) || bag.Count == 0)
                return Array.Empty<string>();
            var names = new List<string>();
            foreach (var pair in bag)
            {
                if (pair.Value > 0)
                    names.Add(pair.Key);
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        /// <summary>
        /// Empties a bag for a save restore (Task 30 Part C). The bag is replaced rather than
        /// merged: an item picked up after the save must not survive the load.
        /// </summary>
        public void ClearBag(object owner)
        {
            bags.Remove(owner);
            bagItems.Remove(owner);
        }

        /// <summary>Writes one bag stack during a save restore; a count of 0 removes the name.</summary>
        public void SetBagCount(object owner, string thing, int count)
        {
            if (string.IsNullOrEmpty(thing))
                return;
            var bag = BagOf(owner);
            if (count > 0)
                bag[thing] = count;
            else
                bag.Remove(thing);
        }

        /// <summary>The item names this wearer has equipped, sorted for a stable save (Task 30 Part C).</summary>
        public IEnumerable<string> EquippedNames(object wearer)
        {
            HashSet<string> set;
            if (!equipped.TryGetValue(wearer, out set) || set.Count == 0)
                return Array.Empty<string>();
            var names = new List<string>(set);
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        /// <summary>
        /// Clears a wearer's equipment for a save restore (Task 30 Part C). Like the bag, the set
        /// is replaced: equipment put on after the save must not survive the load. The stats the
        /// items pushed live in the actor's locals and are restored with them.
        /// </summary>
        public void ClearEquipment(object wearer)
        {
            equipped.Remove(wearer);
            // The slot variables themselves are ordinary locals and were restored from the save
            // above this call, so only the table this session built is dropped (Task 37 F9).
            slotItems.Remove(wearer);
        }

        public bool Matches(SheetInstance sheet, TriggerDescriptor descriptor, PushSignal signal)
        {
            if (descriptor.Kind != signal.Kind)
                return false;
            // `when row <n> of list <thing> is clicked` / `when slot <n> of grid <thing> is clicked`
            // (Task 34 Part C): the click must land on the actor the bridge paints for that index,
            // and only while that row/slot still holds a value — a blank row or an empty slot
            // never fires, so a selection cannot land on nothing.
            if (descriptor.Cell != ClickedCell.None)
                return CellClickMatches(descriptor, signal);
            // ---- local multiplayer (Task 16 Part F) ----
            // Player signals are broadcast with the number in the signal, so the filter is a
            // number, not a name. `when all players dead` has no number to match.
            if (descriptor.Kind == TriggerKind.PlayerJoins ||
                descriptor.Kind == TriggerKind.PlayerDies ||
                descriptor.Kind == TriggerKind.PlayerScoreChanges)
                return descriptor.Player == signal.PlayerA;
            if (descriptor.Kind == TriggerKind.PlayerKills)
                return descriptor.Player == signal.PlayerA && descriptor.Player2 == signal.PlayerB;
            // ---- fog of war (Task 18 Part F) ----
            // Area edges are broadcast per player; the bare trigger listens to the local
            // player (0), which is the view the bridge renders.
            if (descriptor.Kind == TriggerKind.AreaRevealed || descriptor.Kind == TriggerKind.AreaHidden)
                return descriptor.Player == signal.PlayerA;
            // `when <unit> enters fog` carries the unit in `Other` and its name in `Name`.
            if (descriptor.Kind == TriggerKind.EntersFog)
                return descriptor.RequireName == "me" || descriptor.RequireName == "my"
                    ? ReferenceEquals(signal.Other, sheet.Actor)
                    : string.Equals(signal.Name, descriptor.RequireName, StringComparison.OrdinalIgnoreCase);
            // `when message "damage <amount>" arrives` — the quoted text is a template whose
            // `<slot>` parts capture a number from the message (Task 18 Part G). The capture is
            // written onto the receiving sheet's actor by BindMessageCaptures before the event runs.
            if (descriptor.Kind == TriggerKind.Message && descriptor.MessagePattern)
                return MessagePattern.TryMatch(descriptor.RequireName, signal.Name, out _);
            // `when cast fails "<spell>"` (Task 37 F7): the caster's own sheet, matched by the spell
            // name however the sheet cases it — a timer keeps the data file's spelling, a sheet
            // should not have to.
            if (descriptor.Kind == TriggerKind.CastFailed)
                return string.Equals(signal.Name, descriptor.RequireName, StringComparison.OrdinalIgnoreCase) &&
                       ExtraConditionsMatch(descriptor, sheet, signal.Other);
            // `when skill learned "Fire Mastery"` (Task 54 Part B): the bridge raises the data
            // row's spelling (`FireMastery`) while a sheet writes the display name, so spacing is
            // ignored — `Fire Mastery` and `FireMastery` are the same skill, like `is learned`.
            if (descriptor.Kind == TriggerKind.SkillLearned)
                return string.Equals(SkillTriggerName(signal.Name), SkillTriggerName(descriptor.RequireName),
                    StringComparison.OrdinalIgnoreCase);
            // `when objective "<id>" is completed` / `... is failed` (Task_FPS Phase 7): the id
            // matches ignoring case, spaces and punctuation, like every other objective id. Each
            // edge has its own kind, so a failure never reaches a completion handler. `when all
            // objectives are completed` has no name, so the generic name check below answers it.
            if (descriptor.Kind == TriggerKind.ObjectiveCompleted ||
                descriptor.Kind == TriggerKind.ObjectiveFailed)
                return Quests.SameId(signal.Name, descriptor.RequireName);
            // `when me is hovered` on a UI control (Task_FPS Phase 11): the bridge broadcasts a
            // hover with the control in `Other`, so the bare form answers for this sheet's own
            // control instead of every hover in the scene.
            if (descriptor.Kind == TriggerKind.Hovered && descriptor.RequireName.Length == 0)
                return ReferenceEquals(signal.Other, sheet.Actor);
            if (descriptor.RequireName.Length == 0)
                return true;
            // `when me is selected` / `when me is deselected`: the signal is broadcast, so
            // filter it to the sheet's own actor. A named form (`when Marine is selected`)
            // matches on the signal name below.
            if (descriptor.Kind == TriggerKind.Selected || descriptor.Kind == TriggerKind.Deselected)
            {
                return descriptor.RequireName == "me"
                    ? ReferenceEquals(signal.Other, sheet.Actor)
                    : signal.Name == descriptor.RequireName;
            }
            // Building signals are broadcast with the template name in `Name` and the
            // placed actor in `Other`; `when me is placed` belongs to that actor's sheet.
            if (IsBuildingKind(descriptor.Kind))
            {
                return descriptor.RequireName == "me" || descriptor.RequireName == "my"
                    ? ReferenceEquals(signal.Other, sheet.Actor)
                    : signal.Name == descriptor.RequireName;
            }
            // Production signals carry the unit in `Name`, the building actor in `Other`
            // and the building template in `Material`. The trigger names both parts.
            if (IsProductionKind(descriptor.Kind))
            {
                if (descriptor.Kind == TriggerKind.ProductionQueueEmpty)
                {
                    if (descriptor.RequireName.Length == 0)
                        return true;
                    return descriptor.RequireName == "me" || descriptor.RequireName == "my"
                        ? ReferenceEquals(signal.Other, sheet.Actor)
                        : signal.Name == descriptor.RequireName;
                }
                if (descriptor.RequireUnit.Length > 0 &&
                    !string.Equals(signal.Name, descriptor.RequireUnit, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (descriptor.RequireName.Length == 0)
                    return true;
                if (descriptor.RequireName == "me" || descriptor.RequireName == "my")
                    return ReferenceEquals(signal.Other, sheet.Actor);
                return signal.Material == descriptor.RequireName || NameOf(signal.Other) == descriptor.RequireName;
            }
            // Research signals mirror production: the upgrade in `Name`, the building actor in
            // `Other`, the building template in `Material` (Task 27 Part D).
            if (IsResearchKind(descriptor.Kind))
            {
                if (descriptor.Kind == TriggerKind.ResearchQueueEmpty)
                {
                    if (descriptor.RequireName.Length == 0)
                        return true;
                    return descriptor.RequireName == "me" || descriptor.RequireName == "my"
                        ? ReferenceEquals(signal.Other, sheet.Actor)
                        : signal.Name == descriptor.RequireName;
                }
                if (descriptor.RequireUnit.Length > 0 &&
                    !string.Equals(signal.Name, descriptor.RequireUnit, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (descriptor.RequireName.Length == 0)
                    return true;
                if (descriptor.RequireName == "me" || descriptor.RequireName == "my")
                    return ReferenceEquals(signal.Other, sheet.Actor);
                return signal.Material == descriptor.RequireName || NameOf(signal.Other) == descriptor.RequireName;
            }
            // Order signals carry the order name in `Name` and its target in `Other`; the
            // bare trigger listens to the acting unit, the named form filters by order.
            if (IsOrderKind(descriptor.Kind))
            {
                if (descriptor.RequireName.Length == 0)
                    return true;
                if (descriptor.RequireName == "me" || descriptor.RequireName == "my")
                    return true;
                return string.Equals(signal.Name, descriptor.RequireName, StringComparison.OrdinalIgnoreCase);
            }
            // `when other touches me` / `when other overlaps me` means "any toucher".
            if (descriptor.RequireName == "me" && IsContactKind(descriptor.Kind))
                return true;
            // `when me is clicked` means "the actor this sheet is attached to was clicked".
            // Clicks are broadcast (so `when Ground is clicked` can live on the Player sheet),
            // which is why the name alone is not enough for the `me` form. TextBox edits/focus
            // and submits are broadcast the same way (Task 15 Part C).
            if (descriptor.RequireName == "me" && IsUiKind(descriptor.Kind))
                return ReferenceEquals(signal.Other, sheet.Actor);
            // Clip names are matched loosely: `play anim "Walk"` answers `when anim "walk" ends`.
            // Particle names match the same way: `play particle "Smoke"` answers `when particle "smoke" ends`.
            // `when anim "<name>" hits "<marker>"` (Task 33 Part B): the clip's name as written in
            // the event plus the authored marker, both matched loosely.
            if (descriptor.Kind == TriggerKind.AnimMarker)
                return string.Equals(signal.Name, descriptor.RequireName, StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(signal.Marker, descriptor.RequireMarker, StringComparison.OrdinalIgnoreCase);
            if (descriptor.Kind == TriggerKind.AnimEnd || descriptor.Kind == TriggerKind.AnimStart ||
                descriptor.Kind == TriggerKind.ParticleEnd)
                return string.Equals(signal.Name, descriptor.RequireName, StringComparison.OrdinalIgnoreCase);
            // `when music ends`: any track, or the one the trigger names. Music is global, so the
            // signal is broadcast and a name-less trigger answers every sheet (Task 31).
            if (descriptor.Kind == TriggerKind.MusicEnd)
                return descriptor.RequireName.Length == 0 ||
                       string.Equals(signal.Name, descriptor.RequireName, StringComparison.OrdinalIgnoreCase);
            // `when tween me ends` belongs to the tweened actor's own sheet; a named form
            // (`when tween PausePanel ends`) may live on any sheet because the signal is broadcast.
            if (descriptor.Kind == TriggerKind.TweenEnd)
                return descriptor.RequireName == "me"
                    ? ReferenceEquals(signal.Other, sheet.Actor)
                    : signal.Name == descriptor.RequireName;
            // `when text finishes`: the line is broadcast, so the bare trigger answers every
            // finished line and `when text of <thing> finishes` names one label (Task 35 Part A).
            if (descriptor.Kind == TriggerKind.TextFinishes)
                return descriptor.RequireName.Length == 0 ||
                       string.Equals(signal.Name, descriptor.RequireName, StringComparison.Ordinal);
            // Number keys: `when 1 is pressed` must answer the input layer's `D1` signal (and
            // tests/manual pushes of plain `1`). A player's sheet listens only to its own keys:
            // the signal carries the owning player (0 = a key nobody bound, e.g. P or Escape),
            // and the written key resolves through that player's binding before comparing.
            if (IsKeyKind(descriptor.Kind))
            {
                // Only a *player* sheet filters: global sheets (menus, the Game host) still hear
                // every key, so a menu can answer `when 1 is pressed`.
                if (sheet.Player != 0 && signal.PlayerA != 0 && signal.PlayerA != sheet.Player)
                    return false;
                return KeyNameMatches(ResolveKeyForSheet(sheet, descriptor.RequireName), signal.Name) &&
                       ExtraConditionsMatch(descriptor, sheet, signal.Other);
            }
            // Name match, or material match for `when me touches <material>`.
            if (signal.Name == descriptor.RequireName && ExtraConditionsMatch(descriptor, sheet, signal.Other))
                return true;
            if (descriptor.RequireMaterial.Length > 0 && signal.Material == descriptor.RequireMaterial && ExtraConditionsMatch(descriptor, sheet, signal.Other))
                return true;
            return false;
        }

        /// <summary>
        /// True when a <c>set</c> / <c>add</c> / <c>deduct</c> statement addresses a
        /// per-unit health stat (Task 18 Part G): either <c>my Health</c>, or the bare
        /// <c>Health</c> / <c>Shield</c> / <c>Armor</c> form on an actor's own sheet. A global
        /// sheet keeps writing the global variable of that name.
        /// </summary>
        private static bool IsOwnHealthTarget(EventContext context, VariableValue target)
        {
            if (target == null || !HealthManager.IsStat(target.Name))
                return false;
            if (context.Me == null || context.Me is GlobalHost)
                return false;
            return target.Owner == "my" || target.Owner == "me" || target.Owner.Length == 0;
        }

        /// <summary>
        /// True when a click addresses row/slot <c>CellIndex</c> of the named runtime model and
        /// that cell still holds a value (Task 34 Part C). "Holds a value" is the model's own
        /// text: a blank `add row` or a `set slot … empty` leaves the frame on screen but never
        /// fires, which is what stops a click on nothing from selecting nothing.
        /// </summary>
        private bool CellClickMatches(TriggerDescriptor descriptor, PushSignal signal)
        {
            string prefix = descriptor.Cell == ClickedCell.List ? "Row" : "Slot";
            if (!IsCellActor(signal.Other, descriptor.RequireName, prefix, descriptor.CellIndex))
                return false;
            // A 2-D inventory cell answers even when it is blank, because a blank cell is where a
            // move lands (Task_FPS Phase 6 Part C). A bag grid still needs text: there an empty
            // cell is a gap, not a cell.
            if (descriptor.Cell == ClickedCell.Grid &&
                Grids.CellsAuthored(descriptor.RequireName) &&
                descriptor.CellIndex <= Grids.CountOf(descriptor.RequireName))
                return true;
            return CellValue(descriptor).Length > 0;
        }

        /// <summary>The value a row/slot click names, or "" when that cell holds nothing.</summary>
        private string CellValue(TriggerDescriptor descriptor)
        {
            if (descriptor.Cell == ClickedCell.List)
            {
                var rows = Lists.RowsFor(descriptor.RequireName);
                return descriptor.CellIndex <= rows.Count ? rows[descriptor.CellIndex - 1] ?? "" : "";
            }
            var slots = Grids.SlotsFor(descriptor.RequireName);
            if (descriptor.Cell != ClickedCell.Grid || descriptor.CellIndex > slots.Count)
                return "";
            return slots[descriptor.CellIndex - 1].Text ?? "";
        }

        /// <summary>
        /// True when <paramref name="clicked"/> is row/slot <c>index</c> of <c>thing</c>: the actor
        /// named `&lt;Thing&gt;Row1` / `&lt;Thing&gt;Slot1`, a `Row1` / `Slot1` child of an actor named
        /// after the list/grid, or anything inside one (the slot's `Icon`), which is why the walk
        /// goes up the hierarchy rather than only comparing the clicked actor's own name (Task 34
        /// Part C).
        /// </summary>
        private bool IsCellActor(object clicked, string thing, string prefix, int index)
        {
            string direct = thing + prefix + index;
            string child = prefix + index;
            object node = clicked;
            for (int depth = 0; node != null && depth < 8; depth++)
            {
                string name = NameOf(node);
                if (string.Equals(name, direct, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (string.Equals(name, child, StringComparison.OrdinalIgnoreCase))
                {
                    object parent = World.ParentOf(node);
                    if (parent != null &&
                        string.Equals(NameOf(parent), thing, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                node = World.ParentOf(node);
            }
            return false;
        }

        /// <summary>
        /// Writes the clicked cell's value onto the sheet that answers the click, so its body can
        /// read <c>my ClickedRow</c> / <c>my ClickedSlot</c> (Task 34 Part C). The value is the
        /// text the row/slot shows, not the index — the trigger line already names the index.
        /// </summary>
        private void BindClickedCell(SheetInstance sheet, TriggerDescriptor descriptor)
        {
            string name = descriptor.Cell == ClickedCell.List ? "ClickedRow" : "ClickedSlot";
            Variables.SetLocal(sheet.Actor, name, ValueBox.OfText(CellValue(descriptor)));
        }

        /// <summary>
        /// Writes a pattern message's captured numbers onto the receiving sheet's actor, under
        /// each slot's own name, plus <c>my DamageTaken</c> for the last one (Task 18 Part G).
        /// </summary>
        private void BindMessageCaptures(SheetInstance sheet, TriggerDescriptor descriptor, PushSignal signal)
        {
            object actor = signal.MeOverride ?? sheet.Actor;
            if (actor == null || actor is GlobalHost)
                return;
            if (!MessagePattern.TryMatch(descriptor.RequireName, signal.Name, out var captures) || captures.Count == 0)
                return;
            double last = 0;
            foreach (var capture in captures)
            {
                Variables.SetLocal(actor, capture.Key, ValueBox.OfNumber(capture.Value));
                last = capture.Value;
            }
            Variables.SetLocal(actor, HealthManager.DamageTakenVariable, ValueBox.OfNumber(last));
        }

        /// <summary>Resolves the optional <c>of &lt;building&gt;</c> target for a build-progress
        /// statement. No target means the acting sheet's actor.</summary>
        private object ResolveBuildProgressTarget(EventContext context, string thing)
        {
            if (string.IsNullOrEmpty(thing) || thing == "me")
                return context.Me is GlobalHost ? null : context.Me;
            if (thing == "other")
                return context.Other is GlobalHost ? null : context.Other;
            object found = FindNamedActor(thing);
            return found is GlobalHost ? null : found;
        }

        /// <summary>Warns once per sheet when a build-progress line has no resolvable building.</summary>
        private void WarnBuildProgressTarget(EventContext context, string thing)
        {
            string key = "build-progress:" + (string.IsNullOrEmpty(thing) ? "me" : thing);
            if (context.Sheet != null && !context.Sheet.StepWarned.Add(key))
                return;
            if (string.IsNullOrEmpty(thing))
                OnRuntimeWarning("`set build progress` / `add to build progress` need an acting building — on a global sheet use `of <building>`.");
            else
                OnRuntimeWarning($"I couldn't find the building \"{thing}\" to change build progress.");
        }

        /// <summary>Warns once per sheet when `set build time` has no resolvable building.</summary>
        private void WarnBuildTimeTarget(EventContext context, string thing)
        {
            string key = "build-time:" + (string.IsNullOrEmpty(thing) ? "me" : thing);
            if (context.Sheet != null && !context.Sheet.StepWarned.Add(key))
                return;
            if (string.IsNullOrEmpty(thing))
                OnRuntimeWarning("`set build time` needs an acting building — on a global sheet use `of <building>`.");
            else
                OnRuntimeWarning($"I couldn't find the building \"{thing}\" to change build time.");
        }

        /// <summary>The template name stored for a placed building, falling back to the actor name.</summary>
        private string BuildingNameOf(object actor)
        {
            string name = Construction.BuildingOf(actor);
            return string.IsNullOrEmpty(name) ? NameOf(actor) : name;
        }

        /// <summary>The last text each bound label was painted with, per sheet, so a watch on a
        /// per-tick value stops rewriting the same words 60 times a second (Task 37 F7 follow-up).</summary>
        private readonly Dictionary<object, Dictionary<string, string>> boundTexts =
            new Dictionary<object, Dictionary<string, string>>();

        /// <summary>
        /// Writes a `set text of` value. A bind rounds a cooldown readout to whole seconds for the
        /// label and skips a write whose text has not changed, so the label repaints once a second
        /// while the readout itself stays exact for gates and progress bars.
        /// </summary>
        private void ExecuteSetText(EventContext context, SetTextNode setText)
        {
            var value = context.Evaluate(setText.Value);
            if (setText.WholeSeconds)
                value = ValueBox.OfNumber(Cooldowns.DisplaySeconds(value.AsNumber()));
            if (setText.Bound && !BoundTextChanged(context, setText.Target, value.AsText()))
                return;
            OnSetText(context, setText.Target, value, setText.Reveal);
        }

        /// <summary>True when a bound label's text differs from the last text written to it; records
        /// the new text as the one now on screen.</summary>
        private bool BoundTextChanged(EventContext context, string target, string text)
        {
            object owner = context.Sheet != null ? context.Sheet.Actor : context.Me;
            if (!boundTexts.TryGetValue(owner, out Dictionary<string, string> texts))
            {
                texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                boundTexts[owner] = texts;
            }
            if (texts.TryGetValue(target, out string previous) && previous == text)
                return false;
            texts[target] = text;
            return true;
        }

        private bool ExtraConditionsMatch(TriggerDescriptor descriptor, SheetInstance sheet, object other)
        {
            if (descriptor.ExtraConditions.Count == 0)
                return true;
            var ctx = new EventContext { Variables = Variables, World = World, Me = sheet.Actor, Other = other, Runtime = this, Sheet = sheet };
            foreach (var cond in descriptor.ExtraConditions)
                if (!Conditions.Evaluate(cond, ctx))
                    return false;
            return true;
        }

        /// <summary>A skill name with its spaces removed, so a data row's `FireMastery` matches a
        /// sheet's `Fire Mastery` (Task 54 Part B / Task 55).</summary>
        private static string SkillTriggerName(string name)
            => (name ?? "").Replace(" ", "");

        private static bool IsClickKind(TriggerKind kind)
        {
            return kind == TriggerKind.Clicked ||
                   kind == TriggerKind.RightClicked ||
                   kind == TriggerKind.MiddleClicked ||
                   kind == TriggerKind.DoubleClicked ||
                   kind == TriggerKind.ButtonPressed ||
                   kind == TriggerKind.ButtonReleased;
        }

        /// <summary>UI signals broadcast by name (clicks, text edits, focus, submit). The
        /// <c>me</c> form matches the sheet's own actor; a named form matches the signal name.</summary>
        private static bool IsUiKind(TriggerKind kind)
        {
            return IsClickKind(kind) ||
                   kind == TriggerKind.TextChanged ||
                   kind == TriggerKind.Focused ||
                   kind == TriggerKind.LostFocus ||
                   kind == TriggerKind.Submitted;
        }

        private static bool IsKeyKind(TriggerKind kind)
        {
            return kind == TriggerKind.KeyPressed ||
                   kind == TriggerKind.KeyReleased ||
                   kind == TriggerKind.KeyHeld;
        }

        /// <summary>Compares key names after mapping `1` → `D1`, case-insensitively.</summary>
        private static bool KeyNameMatches(string required, string signal)
        {
            if (signal == null)
                return false;
            return string.Equals(
                ActionWords.NormalizeKeyName(required),
                ActionWords.NormalizeKeyName(signal),
                StringComparison.OrdinalIgnoreCase);
        }

        private void RunEvent(SheetInstance sheet, int eventIndex, object other, object meOverride = null)
        {
            var ev = sheet.Program.Events[eventIndex];
            var context = new EventContext
            {
                Variables = Variables,
                World = World,
                Me = meOverride ?? sheet.Actor,
                Other = other,
                Runtime = this,
                Sheet = sheet,
            };
            sheet.FiredThisTick[eventIndex] = true;
            var prevCase = sheet.CurrentCase;
            CaseRecord caseForEvent = null;
            if (sheet.CasesByEvent != null && sheet.CasesByEvent.TryGetValue(eventIndex, out caseForEvent))
            {
                // Task 51 Part D: a case the current tier cannot evaluate is SKIP, and its body
                // never runs — the headless suite excludes the `(editor only)` cases this way.
                if (SelfTest.IsExcluded(caseForEvent.Label))
                {
                    caseForEvent.State = CaseState.Skipped;
                    return;
                }
                sheet.CurrentCase = caseForEvent;
                if (caseForEvent.State == CaseState.Idle)
                    caseForEvent.StartedAt = Time;
                caseForEvent.State = CaseState.Running;
            }
            bool suspended = RunBody(sheet, ev, context, 0, true);
            sheet.CurrentCase = suspended ? caseForEvent : prevCase;
            if (!suspended && caseForEvent != null && caseForEvent.State == CaseState.Running)
            {
                // The body ran to completion without `pass`/failed `expect`. A case whose
                // `test` ran had its `expect`(s) pass; a case gated out before `test` never
                // opened, so it is Skipped rather than left stuck in Running.
                if (caseForEvent.Entered)
                    SelfTest.Pass(caseForEvent);
                else
                    caseForEvent.State = CaseState.Skipped;
            }
        }

        private bool RunBody(SheetInstance sheet, EventNode ev, EventContext context, int startLine, bool startGate, bool startConditionGate = false)
        {
            bool gate = startGate;
            // Gate of the nearest condition line, so `otherwise` can invert exactly that block.
            bool conditionGate = startConditionGate;
            // Conditions written one under another are one block and must all pass, so they
            // stack with AND. A statement or an `otherwise` closes the run, and the next
            // condition opens a fresh block (the pairs in a body stay independent).
            bool stacking = false;
            for (int i = startLine; i < ev.Body.Count; i++)
            {
                var line = ev.Body[i];
                if (line.IsCondition)
                {
                    var node = Conditions.Parse(line.Words);
                    if (node.Kind == ConditionKind.Unknown)
                        WarnUnknownCondition(sheet, line);
                    bool result = Conditions.Evaluate(node, context);
                    bool inverted = line.Words[0].Type == TokenType.Word && line.Words[0].Text == "unless";
                    conditionGate = inverted ? !result : result;
                    gate = stacking ? gate && conditionGate : conditionGate;
                    stacking = true;
                    continue;
                }
                if (line.IsOtherwise)
                {
                    gate = !conditionGate;
                    stacking = false;
                    continue;
                }
                if (!gate)
                {
                    stacking = false;
                    continue;
                }
                stacking = false;
                _warningCase = sheet.CurrentCase;
                var cc = sheet.CurrentCase;
                if (cc != null)
                {
                    cc.StatementIndex = i;
                    cc.LastStatement = string.Join(" ", line.Words.Select(w => w.Text));
                }
                var statement = line.Statement;
                if (statement is CursorNode cursor)
                {
                    ExecuteCursor(cursor);
                }
                else if (statement is SetGameFileNode setGameFile)
                {
                    ExecuteSetGameFile(context, setGameFile);
                }
                else if (statement is SetNode set)
                {
                    ExecuteSet(context, set);
                }
                else if (statement is AddNode add)
                {
                    ExecuteAdd(context, add);
                }
                else if (statement is AddInventoryNode addInventory)
                {
                    ExecuteAddInventory(context, addInventory);
                }
                else if (statement is AddKillNode addKill)
                {
                    ExecuteAddKill(context, addKill);
                }
                else if (statement is DeductNode deduct)
                {
                    ExecuteDeduct(context, deduct);
                }
                else if (statement is BagRemoveNode bagRemove)
                {
                    ExecuteBagRemove(context, bagRemove);
                }
                else if (statement is RemoveInventoryNode removeInventory)
                {
                    ExecuteRemoveInventory(context, removeInventory);
                }
                else if (statement is HoldInventoryNode holdInventory)
                {
                    ExecuteHoldInventory(context, holdInventory);
                }
                else if (statement is MoveHeldItemNode moveHeld)
                {
                    ExecuteMoveHeldItem(context, moveHeld);
                }
                else if (statement is BuyNode buy)
                {
                    ExecuteBuy(context, buy);
                }
                else if (statement is SellNode sell)
                {
                    ExecuteSell(context, sell);
                }
                else if (statement is CombineNode combine)
                {
                    ExecuteCombine(context, combine);
                }
                else if (statement is EquipNode equip)
                {
                    ExecuteEquip(context, equip);
                }
                else if (statement is DropNode drop)
                {
                    ExecuteDrop(context, drop);
                }
                else if (statement is SetTextNode setText)
                {
                    ExecuteSetText(context, setText);
                }
                else if (statement is SetTooltipNode tooltip)
                {
                    OnSetTooltip(context, tooltip.Thing, context.Evaluate(tooltip.Value).AsText());
                }
                else if (statement is TypeTextNode typeText)
                {
                    ExecuteTypeText(context, typeText);
                }
                else if (statement is SetButtonEnabledNode setButton)
                {
                    OnSetButtonEnabled(context, setButton.Thing, setButton.Enabled);
                }
                else if (statement is SetImageBrushNode setImage)
                {
                    OnSetImageBrush(context, setImage.Thing, setImage.Sprite);
                }
                else if (statement is SetPortraitNode setPortrait)
                {
                    OnSetPortrait(context, setPortrait.Thing, setPortrait.Sprite);
                }
                else if (statement is ShowChoiceNode showChoice)
                {
                    ExecuteShowChoice(context, showChoice);
                }
                else if (statement is TalkNode talk)
                {
                    // `talk to "<name>"` — the conversation runs on this sheet (Task 50 Part B).
                    TalkTo(context, context.Evaluate(talk.Value).AsText());
                }
                else if (statement is PlayVoiceNode playVoice)
                {
                    // A dialogue file's `@voice` — one channel, cut by a skip or the close
                    // (Task 50 Part C).
                    PlayVoice(context, context.Evaluate(playVoice.Value).AsText());
                }
                else if (statement is AddBacklogNode addBacklog)
                {
                    ExecuteAddBacklog(context, addBacklog);
                }
                else if (statement is ClearDialogueNode)
                {
                    ExecuteClearDialogue(context);
                }
                else if (statement is ClearListNode clearList)
                {
                    ExecuteClearList(clearList);
                }
                else if (statement is AddListRowNode addListRow)
                {
                    ExecuteAddListRow(context, addListRow);
                }
                else if (statement is SetListRowNode setListRow)
                {
                    ExecuteSetListRow(context, setListRow);
                }
                else if (statement is FillListNode fillList)
                {
                    ExecuteFillList(context, fillList);
                }
                else if (statement is SetObjectiveNode setObjective)
                {
                    ExecuteSetObjective(context, setObjective);
                }
                else if (statement is ObjectiveNode objective)
                {
                    ExecuteObjective(objective);
                }
                else if (statement is ClearGridNode clearGrid)
                {
                    ExecuteClearGrid(clearGrid);
                }
                else if (statement is SetGridSlotNode setGridSlot)
                {
                    ExecuteSetGridSlot(context, setGridSlot);
                }
                else if (statement is FillGridNode fillGrid)
                {
                    ExecuteFillGrid(context, fillGrid);
                }
                // Task 51 Part A: `expect` evaluates its parsed condition against the running
                // case; `pass` closes the current case as passed. Both are no-ops (with a
                // friendly warning) when no case is currently running.
                else if (statement is ExpectNode expect)
                {
                    bool ok = Conditions.Evaluate(expect.Condition, context);
                    var currentCase = sheet.CurrentCase;
                    if (currentCase == null)
                        OnRuntimeWarning("`expect` outside a `test` case — there is no case to assert against.");
                    else if (!ok)
                        SelfTest.Fail(currentCase, $"expect failed: {expect.ConditionText}");
                }
                else if (statement is PassNode)
                {
                    var currentCase = sheet.CurrentCase;
                    if (currentCase == null)
                        OnRuntimeWarning("`pass` outside a `test` case — `pass` closes a case that `expect` started.");
                    else
                        SelfTest.Pass(currentCase);
                }
                // Task 51 Part B: `test "<label>"` is a no-op at runtime — the label was already
                // captured onto the case by ReadyTree. Mark the case as entered so a stuck case
                // can be told apart from one whose gate never opened.
                else if (statement is TestNode test)
                {
                    var currentCase = sheet.CurrentCase;
                    if (currentCase != null)
                        currentCase.Entered = true;
                }
                // Task 51 Part B: `self test timeout <n> seconds` sets the self-test deadline
                // for every case (last sheet to run it wins).
                else if (statement is TimeoutNode timeout)
                {
                    SelfTest.TimeoutSeconds = timeout.Seconds;
                }
                else if (statement is SetSpeakerNode setSpeaker)
                {
                    // The speaker is state as well as text: the name is recorded first, so a
                    // backlog line or a bind reading `Speaker` sees it even when the scene has
                    // no speaker label yet (Task 35 Part B).
                    ValueBox speaker = context.Evaluate(setSpeaker.Value);
                    context.WriteGlobal(SpeakerGlobal, speaker);
                    OnSetSpeaker(context, speaker.AsText());
                    Dialogue.MarkSpeaker(context.Me);
                }
                else if (statement is SetControlColorNode setColor)
                {
                    OnSetControlColor(context, setColor.Thing, setColor.Color);
                }
                else if (statement is SetProgressNode setProgress)
                {
                    OnSetProgress(context, setProgress.Thing, context.Evaluate(setProgress.Value), setProgress.Reveal);
                }
                else if (statement is SetSliderNode setSlider)
                {
                    OnSetSlider(context, setSlider.Thing, context.Evaluate(setSlider.Value));
                }
                else if (statement is SetStateNode setState)
                {
                    ExecuteSetState(context, setState);
                }
                else if (statement is SetControlGroupNode setControlGroup)
                {
                    ExecuteSetControlGroup(context, setControlGroup);
                }
                else if (statement is SetBuildProgressNode setBuildProgress)
                {
                    object target = ResolveBuildProgressTarget(context, setBuildProgress.Thing);
                    if (target == null)
                        WarnBuildProgressTarget(context, setBuildProgress.Thing);
                    else
                        Construction.SetProgress(context.Variables, target,
                            context.Evaluate(setBuildProgress.Value).AsNumber());
                }
                else if (statement is AddBuildProgressNode addBuildProgress)
                {
                    object target = ResolveBuildProgressTarget(context, addBuildProgress.Thing);
                    if (target == null)
                        WarnBuildProgressTarget(context, addBuildProgress.Thing);
                    else
                        Construction.AddProgress(context.Variables, target,
                            context.Evaluate(addBuildProgress.Amount).AsNumber());
                }
                else if (statement is SetBuildTimeNode setBuildTime)
                {
                    object target = ResolveBuildProgressTarget(context, setBuildTime.Thing);
                    if (target == null)
                        WarnBuildTimeTarget(context, setBuildTime.Thing);
                    else
                        Production.SetBuildTime(context.Variables, target, BuildingNameOf(target),
                            context.Evaluate(setBuildTime.Value).AsNumber());
                }
                else if (statement is PlayStepSoundNode step)
                {
                    ExecutePlayStepSound(context, step);
                }
                else if (statement is SetWeaponNode setWeapon)
                {
                    ExecuteSetWeapon(context, setWeapon);
                }
                else if (statement is SetAmmoNode setAmmo)
                {
                    string weapon = ResolveWeaponName(context, setAmmo.Weapon, setAmmo.WeaponVariable, "set ammo");
                    if (weapon.Length > 0)
                        WeaponData.WriteAmmo(context, weapon, context.Evaluate(setAmmo.Value).AsNumber());
                }
                else if (statement is AddAmmoNode addAmmo)
                {
                    string weapon = ResolveWeaponName(context, addAmmo.Weapon, addAmmo.WeaponVariable, "add to ammo");
                    if (weapon.Length > 0)
                    {
                        double held = WeaponData.ReadAmmo(context, weapon);
                        WeaponData.WriteAmmo(context, weapon, held + context.Evaluate(addAmmo.Amount).AsNumber());
                    }
                }
                else if (statement is ReloadNode reload)
                {
                    ExecuteReload(context, reload);
                }
                else if (statement is RawActionNode raw)
                {
                    // `enemy type "Zombie"` — Task 16 Part D. The typed stats are plain variables,
                    // so this stays in the engine-independent runtime and needs no engine action.
                    if (raw.Words.Count >= 3 && raw.Words[0].Text == "enemy" && raw.Words[1].Text == "type")
                    {
                        // `enemy type "Zombie"` names the type; `enemy type my name` takes it from
                        // a variable, so one shared sheet can serve every armed type (TK_Gunner).
                        string typeName = raw.Words[2].Text == "my" && raw.Words.Count >= 4
                            ? context.ReadMy(raw.Words[3].Text).AsText()
                            : raw.Words[2].Text;
                        // A name can carry a suffix a spawned copy picks up ("Pistolboy 2"), so
                        // fall back to matching the actor name against the known types.
                        string resolved = EnemyTypes.CanonicalFor(context.Variables, typeName) ??
                                          EnemyTypes.TypeForActorName(context.Variables, typeName) ?? typeName;
                        if (!EnemyTypes.Apply(context, resolved))
                            OnRuntimeWarning($"I don't know the enemy type \u201C{typeName}\u201D \u2014 the built-in types are {EnemyTypes.KnownTypeNames()}, and a new type needs its own `<Type><Stat>` variables (see EnemyTypes.events).");
                        continue;
                    }
                    // ---- level progression & statistics (Task 16 Part G) ----
                    // All engine-free, so the stats and the level hand-off are the same code the
                    // tests drive; only the actual scene load is the bridge's job.
                    if (raw.Words.Count >= 2 && raw.Words[0].Text == "next" && raw.Words[1].Text == "level")
                    {
                        ExecuteNextLevel();
                        continue;
                    }
                    if (raw.Words.Count >= 3 && raw.Words[0].Text == "set" && raw.Words[1].Text == "level" &&
                        raw.Words[2].Text == "to")
                    {
                        ExecuteSetLevel(context, raw.Words);
                        continue;
                    }
                    if (raw.Words.Count >= 2 && raw.Words[0].Text == "save" && raw.Words[1].Text == "stats")
                    {
                        Variables.SaveStats();
                        continue;
                    }
                    if (raw.Words.Count >= 2 && raw.Words[0].Text == "load" && raw.Words[1].Text == "stats")
                    {
                        if (!Variables.LoadStats())
                            OnRuntimeWarning("`load stats` found nothing saved yet — `save stats` first.");
                        continue;
                    }
                    if (raw.Words.Count >= 2 && raw.Words[0].Text == "wipe" && raw.Words[1].Text == "game")
                    {
                        Variables.WipeGlobals();
                        Levels.Reseed(Variables);
                        // Every objective was a global, so the tracker is empty now.
                        RefreshObjectives();
                        continue;
                    }
                    // A `spawn Bullet` on a player's sheet is a shot fired — the accuracy
                    // denominator. Enemy sheets shooting (`Turret.events`) don't count.
                    if (raw.Words.Count >= 2 && raw.Words[0].Text == "spawn" && raw.Words[1].Text == "Bullet" &&
                        context.Sheet != null && Players.IsPlayerActorName(context.Sheet.ActorName))
                        Levels.CountShot(Variables);
                    if (IsStopThisEvent(raw))
                    {
                        context.Stopped = true;
                        return false;
                    }
                    if (raw.Words.Count >= 2 && raw.Words[0].Text == "wait")
                    {
                        if (TryReadWaitSeconds(raw.Words, out double seconds))
                        {
                            sheet.Waiting.Add(new PendingRun
                            {
                                Sheet = sheet,
                                Event = ev,
                                Context = context,
                                LineIndex = i + 1,
                                Gate = gate,
                                ConditionGate = conditionGate,
                                ResumeAt = Time + seconds,
                            });
                            _warningCase = null;
                            return true;
                        }
                    }
                    if (IsSend(raw))
                    {
                        ExecuteSend(context, raw.Words);
                        continue;
                    }
                    // Per-player input (Task 16 input follow-ups): all engine-free, so the
                    // capture and persistence paths are the same ones the tests drive.
                    if (raw.Words.Count >= 2 && raw.Words[0].Text == "rebind")
                    {
                        ExecuteRebind(context, raw.Words);
                        continue;
                    }
                    if (raw.Words.Count >= 2 && raw.Words[0].Text == "save" && raw.Words[1].Text == "bindings")
                    {
                        Input.SaveTo(Variables);
                        continue;
                    }
                    if (raw.Words.Count >= 2 && raw.Words[0].Text == "load" && raw.Words[1].Text == "bindings")
                    {
                        Input.LoadFrom(Variables);
                        continue;
                    }
                    OnRawAction(context, raw.Words);
                }
            }
            _warningCase = null;
            return false;
        }

        /// <summary>
        /// The five cursor words (Task 48 Part E). They write game-wide state, not an actor's
        /// variables: the pointer belongs to the game, and a pushed mode is restored by
        /// <see cref="CursorStack"/> even when the sheet that pushed it never pops.
        /// </summary>
        private void ExecuteCursor(CursorNode node)
        {
            switch (node.Op)
            {
                case CursorOp.Set:
                    CursorName = string.IsNullOrWhiteSpace(node.Name) ? "" : node.Name.Trim();
                    CursorHidden = false;
                    break;
                case CursorOp.Push:
                    CursorStack.Push(node.Name);
                    break;
                case CursorOp.Pop:
                    CursorStack.Pop();
                    break;
                case CursorOp.Hide:
                    CursorHidden = true;
                    break;
                case CursorOp.Show:
                    CursorHidden = false;
                    break;
                case CursorOp.Lock:
                    // Capturing the pointer is the opposite of needing a drawn one: no art, no
                    // OS pointer, just the engine centring the mouse for look control.
                    CursorLocked = true;
                    CursorHidden = false;
                    break;
                case CursorOp.Unlock:
                    CursorLocked = false;
                    break;
                case CursorOp.Toggle:
                    // `toggle cursor lock`: capture is the only thing flipped, and capturing also
                    // dismisses any drawn cursor art — exactly what `lock cursor` does.
                    CursorLocked = !CursorLocked;
                    if (CursorLocked)
                        CursorHidden = false;
                    break;
            }
        }

        /// <summary>
        /// <c>set objective "&lt;id&gt;" to "&lt;text&gt;"</c> (Task_FPS Phase 7): stages the
        /// objective and repaints the tracker. The text is a value, so `set objective "find_key" to
        /// my ObjectiveText` works like any other `set`.
        /// </summary>
        private void ExecuteSetObjective(EventContext context, SetObjectiveNode node)
        {
            string id = Quests.Canonical(node.Id);
            if (id.Length == 0)
            {
                OnRuntimeWarning($"`set objective \"{node.Id}\"` has no usable id — an id needs at least one letter or digit, like `set objective \"reach_lab\" to \"Reach the lab\"`.");
                return;
            }
            Quests.Set(Variables, id, context.Evaluate(node.Value).AsText());
            RefreshObjectives();
        }

        /// <summary>
        /// <c>complete objective "&lt;id&gt;"</c> / <c>fail objective "&lt;id&gt;"</c> (Task_FPS
        /// Phase 7): the one transition an objective accepts. Only a real change raises a trigger,
        /// so a block a held key re-enters cannot complete (or fail) the same objective twice.
        /// Completion raises <c>when objective … is completed</c> and may raise
        /// <c>when all objectives are completed</c>; failure raises <c>when objective … is failed</c>
        /// and nothing else, so the two banners stay on their own edges.
        /// </summary>
        private void ExecuteObjective(ObjectiveNode node)
        {
            string id = Quests.Canonical(node.Id);
            string shape = node.Failed ? "fail" : "complete";
            if (!Quests.Exists(Variables, id))
            {
                if (objectiveWarned.Add(id))
                    OnRuntimeWarning($"I don't know the objective \u201C{node.Id}\u201D \u2014 `{shape} objective` needs one that was staged first, like `set objective \"{id}\" to \"…\"`. The staged objectives are {(Quests.Ids(Variables).Count == 0 ? "none yet" : "" + string.Join(", ", Quests.Ids(Variables)))}.");
                return;
            }
            bool changed = node.Failed ? Quests.Fail(Variables, id) : Quests.Complete(Variables, id);
            if (!changed)
                return;
            RefreshObjectives();
            // Every sheet hears the edge, so a mission sheet and a HUD can both react; the id is
            // in the signal and matches however the trigger cases it. A failure has its own edge
            // so a "mission complete" banner can never hang off one.
            RaisePushAll(new PushSignal
            {
                Kind = node.Failed ? TriggerKind.ObjectiveFailed : TriggerKind.ObjectiveCompleted,
                Name = id,
            });
            if (node.Failed)
                return;
            if (Quests.AllCompleted(Variables))
                RaisePushAll(new PushSignal { Kind = TriggerKind.AllObjectivesCompleted });
        }

        /// <summary>
        /// Repaints the objective tracker from quest state (Task_FPS Phase 7). The rows are the
        /// pending objectives' text in id order, so a completed or failed objective leaves the
        /// tracker with no per-sheet bookkeeping. A game that never stages an objective never
        /// touches the list — and so never warns about missing row actors in every other scene.
        /// </summary>
        private void RefreshObjectives()
        {
            var rows = Quests.PendingTexts(Variables);
            if (rows.Count == 0 && Lists.CountOf(Quests.TrackerList) == 0)
                return;
            Lists.Fill(Quests.TrackerList, rows);
            OnListChanged(Quests.TrackerList, Lists.RowsFor(Quests.TrackerList));
        }

        /// <summary><c>clear list &lt;thing&gt;</c> — Task 34 Part A. Forgets the rows; the bridge
        /// hides the list's authored row actors.</summary>
        private void ExecuteClearList(ClearListNode node)
        {
            Lists.Clear(node.Thing);
            OnListChanged(node.Thing, Lists.RowsFor(node.Thing));
        }

        /// <summary><c>add row to list &lt;thing&gt; with &lt;value&gt;</c> — Task 34 Part A.</summary>
        private void ExecuteAddListRow(EventContext context, AddListRowNode node)
        {
            Lists.Add(node.Thing, context.Evaluate(node.Value).AsText());
            OnListChanged(node.Thing, Lists.RowsFor(node.Thing));
        }

        /// <summary><c>set row &lt;n&gt; of list &lt;thing&gt; to &lt;value&gt;</c> — Task 34 Part A.
        /// Writing past the end pads blank rows, so the row keeps the index the sheet wrote.</summary>
        private void ExecuteSetListRow(EventContext context, SetListRowNode node)
        {
            if (!Lists.Set(node.Thing, node.Index, context.Evaluate(node.Value).AsText()))
            {
                OnRuntimeWarning($"rows are numbered from 1 — `set row {node.Index} of list {node.Thing}` was ignored.");
                return;
            }
            OnListChanged(node.Thing, Lists.RowsFor(node.Thing));
        }

        /// <summary>
        /// <c>fill list &lt;thing&gt; from my bag</c> — Task 34 Part A's one fill word. Replaces the
        /// list with one row per carried name, a count when there is more than one, so a bag
        /// window mirrors the bag on every refill instead of growing duplicate rows. The order is
        /// the bag's own stable order (`Sword` before `Potion` by name), the same one `my bag` and
        /// the save file use.
        /// </summary>
        private void ExecuteFillList(EventContext context, FillListNode node)
        {
            var values = new List<string>();
            foreach (string name in BagNames(context.Me))
            {
                int count = BagCount(context.Me, name);
                values.Add(count > 1 ? name + " x" + count : name);
            }
            Lists.Fill(node.Thing, values);
            OnListChanged(node.Thing, Lists.RowsFor(node.Thing));
        }

        /// <summary>
        /// True when a sheet word names the 2-D inventory's block, which <see cref="PaintInventory"/>
        /// owns: writing it would be undone by the next bag change, so the word is refused once with
        /// a warning that names the fix (Task_FPS Phase 6 Part C decision). The test is the block's
        /// name, not whether it has been painted yet — ownership exists before the first paint, or a
        /// sheet could write the block once and have it silently overwritten later.
        /// </summary>
        private bool RefuseInventoryGridWrite(string shape, string thing)
        {
            if (string.IsNullOrEmpty(thing) ||
                !string.Equals(thing.Trim(), InventoryGridName, StringComparison.OrdinalIgnoreCase))
                return false;
            OnRuntimeWarning(
                $"`{shape}` cannot write the grid \u201C{thing}\u201D \u2014 it is the 2-D inventory's block, painted from `my bag` on every change. Give the sheet its own grid name, or move items with `add \u2026 to my inventory`.");
            return true;
        }

        /// <summary><c>clear grid &lt;thing&gt;</c> — Task 34 Part B. Empties every slot; the
        /// bridge paints the authored slots empty but keeps their frames on screen.</summary>
        private void ExecuteClearGrid(ClearGridNode node)
        {
            if (RefuseInventoryGridWrite($"clear grid {node.Thing}", node.Thing))
                return;
            Grids.Clear(node.Thing);
            OnGridChanged(node.Thing, Grids.SlotsFor(node.Thing));
        }

        /// <summary>
        /// <c>set slot &lt;n&gt; of grid &lt;thing&gt; to &lt;value&gt;</c> / <c>… empty</c> —
        /// Task 34 Part B. Writing past the end pads empty slots. A bare item name is kept as
        /// written, like <c>set image of</c>: `to Sword` names the item even though no variable
        /// called `Sword` exists, while a global that does exist still reads its value.
        /// </summary>
        private void ExecuteSetGridSlot(EventContext context, SetGridSlotNode node)
        {
            if (RefuseInventoryGridWrite($"set slot {node.Index} of grid {node.Thing}", node.Thing))
                return;
            if (node.IsEmpty)
            {
                if (!Grids.Empty(node.Thing, node.Index))
                {
                    OnRuntimeWarning($"slots are numbered from 1 — `set slot {node.Index} of grid {node.Thing} empty` was ignored.");
                    return;
                }
            }
            else
            {
                // `to Sword` names an item even though no variable called `Sword` exists, while
                // `to Gold` still reads a Gold that was really set. An undefined bare word is kept
                // as written without evaluating it, so the ordinary "read before set" warning
                // never fires for a slot that simply shows an item's name.
                string text;
                if (node.Value is VariableValue bare && bare.Owner.Length == 0 &&
                    !context.Variables.HasGlobal(bare.Name))
                {
                    text = bare.Name;
                }
                else
                {
                    text = context.Evaluate(node.Value).AsText();
                }
                if (!Grids.Set(node.Thing, node.Index, text, text))
                {
                    OnRuntimeWarning($"slots are numbered from 1 — `set slot {node.Index} of grid {node.Thing}` was ignored.");
                    return;
                }
            }
            OnGridChanged(node.Thing, Grids.SlotsFor(node.Thing));
        }

        /// <summary>
        /// <c>fill grid &lt;thing&gt; from my bag</c> — Task 34 Part B's fill word. One slot per
        /// carried stack in the bag's stable order, the text carrying the count (`Sword x2`) while
        /// the icon keeps the bare name, so the picture still resolves. Replaces the grid, so an
        /// empty bag leaves no stale slots.
        /// </summary>
        private void ExecuteFillGrid(EventContext context, FillGridNode node)
        {
            if (RefuseInventoryGridWrite($"fill grid {node.Thing} from my bag", node.Thing))
                return;
            var slots = new List<GridSlot>();
            foreach (string name in BagNames(context.Me))
            {
                int count = BagCount(context.Me, name);
                slots.Add(new GridSlot
                {
                    Text = count > 1 ? name + " x" + count : name,
                    Icon = name,
                });
            }
            Grids.Fill(node.Thing, slots);
            OnGridChanged(node.Thing, Grids.SlotsFor(node.Thing));
        }

        /// <summary>
        /// <c>add to backlog "…"</c> — Task 35 Part D. The line joins the game's history (nothing
        /// is written when it is blank), and the bridge repaints the scene's row labels.
        /// </summary>
        private void ExecuteAddBacklog(EventContext context, AddBacklogNode node)
        {
            string text = context.Evaluate(node.Value).AsText();
            if (string.IsNullOrWhiteSpace(text))
                return;
            Backlog.Add(Variables, context.Me, text);
            OnBacklogChanged(Backlog.Lines);
        }

        /// <summary>
        /// <c>clear dialogue</c> — Task 35 Part D. Dismisses this sheet's dialogue: the line being
        /// typed goes without answering `when text finishes` (it did not finish, it was closed),
        /// its labels empty, its numbered choices hide, and the speaker it wrote clears. The
        /// backlog is history, so it survives.
        /// </summary>
        private void ExecuteClearDialogue(EventContext context)
        {
            object owner = context.Me;
            Typing.TakeActor(owner);
            CutVoice(owner);
            foreach (string label in Dialogue.LabelsFor(owner))
                OnSetText(context, label, ValueBox.OfText(""), false);
            var set = Choices.Take(owner);
            if (set != null)
            {
                foreach (var option in set.Options)
                    OnSetChoiceVisible(set.Context, option.Button, false);
            }
            // Only a sheet that wrote the speaker clears it, so another NPC's line survives.
            if (Dialogue.Spoke(owner))
            {
                context.WriteGlobal(SpeakerGlobal, ValueBox.OfText(""));
                OnSetSpeaker(context, "");
            }
            Dialogue.Forget(owner);
        }

        /// <summary>
        /// <c>show choice "…"</c> — Task 35 Part C. Numbers the next authored button slot
        /// (`Choice1`, or `ChoiceA`), writes the number and the words on it, and shows it. A set
        /// that is still on screen grows, so two lines are two choices; a pick empties it, so
        /// the next line starts again at 1.
        /// </summary>
        private void ExecuteShowChoice(EventContext context, ShowChoiceNode node)
        {
            string text = context.Evaluate(node.Value).AsText();
            var set = Choices.For(context.Me);
            int next = set == null ? 1 : set.Options.Count + 1;
            var option = Choices.Add(context.Me, context, World, text);
            if (option == null)
            {
                if (next > ChoiceManager.MaxChoices)
                    OnRuntimeWarning($"`show choice` already shows {ChoiceManager.MaxChoices} choices — that is the limit; pick one before showing another.");
                else
                    OnRuntimeWarning($"`show choice` needs a scene button for choice {next}. Create a UIControl actor named \u201C{ChoiceManager.SlotName(next)}\u201D (or \u201CChoice{(char)('A' + Math.Min(next - 1, 25))}\u201D) with a Button on it.");
                return;
            }
            // The number is part of the label, so the picker can see which key answers which
            // choice; the button's art and layout stay the scene's.
            OnSetText(context, option.Button, ValueBox.OfText(option.Label), true);
            OnSetChoiceVisible(context, option.Button, true);
        }

        /// <summary>
        /// A click on a button a choice set is using: records the index in `my picked choice`,
        /// hides every button of that set and answers `when choice picked` with the same
        /// message a hand-wired button would send (Task 35 Part C).
        /// </summary>
        private bool PickChoice(string button)
        {
            if (!Choices.TryFind(button, out ChoiceOption option, out ChoiceSet set))
                return false;
            Choices.Remove(set);
            foreach (var each in set.Options)
                OnSetChoiceVisible(set.Context, each.Button, false);
            Variables.SetLocal(set.Owner, ChoiceManager.PickedVariable, ValueBox.OfNumber(option.Index));
            // A conversation listening to this pick jumps its tree to that choice's target; a
            // hand-written sheet has no conversation here and nothing happens (Task 50 Part B).
            Runner.Picked(this, set.Owner, option.Index);
            RaisePush(set.Owner, new PushSignal
            {
                Kind = TriggerKind.Message,
                Name = ChoiceManager.PickedMessage,
                Other = set.Owner,
            });
            return true;
        }

        /// <summary>
        /// <c>type text "…" into &lt;thing&gt; speed &lt;n&gt;</c> — Task 35 Part A. Clears the label
        /// and lets <see cref="Typewriter"/> reveal it; a speed of 0 (or an empty line) shows it
        /// at once and answers `when text finishes` straight away.
        /// </summary>
        private void ExecuteTypeText(EventContext context, TypeTextNode node)
        {
            string text = context.Evaluate(node.Value).AsText();
            double speed = context.Evaluate(node.Speed).AsNumber();
            if (speed < 0)
                speed = 0;
            var session = Typing.Start(context.Me, context, node.Target, text, speed);
            // Remembered so `clear dialogue` can empty every label this sheet's dialogue wrote.
            Dialogue.RememberLabel(context.Me, node.Target);
            if (session.Done)
            {
                AnnounceTyping(session);
                return;
            }
            // Clear the old line before the first character arrives, so the last thing the
            // speaker said does not sit under the new one while it types.
            OnSetText(context, node.Target, ValueBox.OfText(""), true);
        }

        /// <summary>Advances every typing line and writes what is showing; a line that just
        /// finished gets its full text and one `when text finishes` signal.</summary>
        private void AdvanceTyping(double deltaSeconds)
        {
            foreach (var session in Typing.Tick(deltaSeconds))
            {
                if (session.Done && !session.Announced)
                    AnnounceTyping(session);
                else
                    OnSetText(session.Context, session.Thing, ValueBox.OfText(session.Visible), true);
            }
        }

        /// <summary>Shows a line in full and broadcasts its completion exactly once.</summary>
        private void AnnounceTyping(TypingSession session)
        {
            if (session.Announced)
                return;
            session.Announced = true;
            OnSetText(session.Context, session.Thing, ValueBox.OfText(session.Text), true);
            RaisePushAll(new PushSignal
            {
                Kind = TriggerKind.TextFinishes,
                Name = session.Thing,
                Other = session.Actor,
            });
        }

        /// <summary>
        /// `click to skip` (Task 35 Part A): a click while a line is revealing shows the rest of
        /// it instead of pressing whatever sits under the pointer. True when something was
        /// skipped, so the bridge can consume the click.
        /// </summary>
        public bool SkipTyping()
        {
            var skipped = Typing.Skip();
            if (skipped.Count == 0)
                return false;
            foreach (var session in skipped)
            {
                // A skip is the player moving on, so that sheet's voice-over stops with its line
                // (Task 50 Part C).
                CutVoice(session.Actor);
                AnnounceTyping(session);
            }
            return true;
        }

        private void ExecuteSet(EventContext context, SetNode set)
        {
            // A two- or three-operator line (Task 29 Part A) folds through Expressions, which
            // keeps `* /` ahead of `+ -` and the same text-joining rule as the one-op path below.
            ValueBox value = set.Value is ExpressionValue expression
                ? Expressions.Fold(expression, context.Evaluate)
                : context.Evaluate(set.Value);
            bool healthTarget = IsOwnHealthTarget(context, set.Target);
            if (set.Op != '\0' && set.Right != null)
            {
                ValueBox right = context.Evaluate(set.Right);
                ValueBox result;
                if (set.Op == '+' && (value.Kind == ValueKind.Text || right.Kind == ValueKind.Text))
                    result = ValueBox.OfText(value.AsText() + right.AsText());
                else
                {
                    double leftNumber = value.AsNumber();
                    double rightNumber = right.AsNumber();
                    switch (set.Op)
                    {
                        case '+': result = ValueBox.OfNumber(leftNumber + rightNumber); break;
                        case '-': result = ValueBox.OfNumber(leftNumber - rightNumber); break;
                        case '*': result = ValueBox.OfNumber(leftNumber * rightNumber); break;
                        case '/': result = ValueBox.OfNumber(rightNumber == 0 ? 0 : leftNumber / rightNumber); break;
                        default: result = ValueBox.OfNumber(0); break;
                    }
                }
                value = result;
            }
            // Per-unit health (Task 18 Part G): `set my Health to 60` clamps to MaxHealth,
            // and the bare `set Health to 60` form addresses the acting unit's own health.
            if (healthTarget && HealthManager.IsStat(set.Target.Name))
                HealthManager.Set(context.Variables, context.Me, set.Target.Name, value.AsNumber());
            else if (set.Target.Owner == "my")
            {
                context.WriteMy(set.Target.Name, value);
                // A typo must not quietly turn an air unit into a ground one (Task 22 Part A).
                // The write still happens: the sheet may correct itself later.
                if (UnitTypes.IsVariableName(set.Target.Name) && !UnitTypes.IsKnown(value.AsText()))
                    OnRuntimeWarning($"I don't know the unit type \u201C{value.AsText()}\u201D \u2014 units are {UnitTypes.KnownNames()}, and a sheet that writes none counts as {UnitTypes.Default}.");
                if (AttackTypes.IsVariableName(set.Target.Name) && !AttackTypes.IsKnown(value.AsText()))
                    OnRuntimeWarning($"I don't know the attack type \u201C{value.AsText()}\u201D \u2014 attacks are {AttackTypes.KnownNames()}, and a sheet that writes none counts as {AttackTypes.Default}.");
            }
            else if (set.Target.Owner.Length == 0 && GameFile.IsVariableName(set.Target.Name))
                context.WriteGlobal(GameFile.Variable, ValueBox.OfText(GameFile.Normalize(value.AsText())));
            else
                context.WriteGlobal(set.Target.Name, value);
        }

        /// <summary>
        /// <c>set game file to "&lt;name&gt;"</c> (Task 23): records which <c>.events</c> file is the
        /// scene-wide global sheet. The suffix is optional, so a sheet may write the file name it
        /// sees on disk. The bridge notices the change after the tick and attaches that file to the
        /// global host, giving it the scene's start signals so its own setup still runs.
        /// </summary>
        private static void ExecuteSetGameFile(EventContext context, SetGameFileNode node)
        {
            string name = GameFile.Normalize(context.Evaluate(node.Value).AsText());
            context.WriteGlobal(GameFile.Variable, ValueBox.OfText(name));
        }

        /// <summary>
        /// <c>set weapon to &lt;name&gt;</c> / <c>weapon &lt;name&gt;</c> — Task 16 Part C. The name is
        /// stored in <c>my Weapon</c>; switching drops a reload in progress so the new weapon
        /// starts ready. An unknown name is still recorded (the sheet may define it later) but
        /// warns once, like `enemy type`.
        /// </summary>
        private void ExecuteSetWeapon(EventContext context, SetWeaponNode node)
        {
            string name = context.Evaluate(node.Value).AsText();
            if (string.IsNullOrEmpty(name))
            {
                OnRuntimeWarning("`set weapon` needs a weapon name, like `set weapon to \"Pistol\"`.");
                return;
            }
            string canonical = WeaponData.CanonicalFor(context.Variables, name);
            if (canonical == null)
                OnRuntimeWarning($"I don't know the weapon \u201C{name}\u201D \u2014 the built-in weapons are {WeaponData.KnownNames()}, and a new one needs its own `<Weapon><Field>` variables (see WeaponData.events).");
            Cooldowns.Forget(context.Me, Cooldowns.ReloadTimer);
            context.WriteMy(WeaponData.CurrentWeaponVariable, ValueBox.OfText(canonical ?? name));
        }

        /// <summary>
        /// <c>reload</c> — starts the current weapon's reload timer. The timer is what makes
        /// `reloading` true and later raises `when reload completes`.
        /// </summary>
        private void ExecuteReload(EventContext context, ReloadNode node)
        {
            // A bare `reload` reloads whatever is held; `reload Shotgun` names one.
            string weapon = string.IsNullOrEmpty(node.Weapon) && string.IsNullOrEmpty(node.WeaponVariable)
                ? context.ReadMy(WeaponData.CurrentWeaponVariable).AsText()
                : ResolveWeaponName(context, node.Weapon, node.WeaponVariable, "reload");
            double seconds = WeaponData.DefaultReload;
            if (weapon.Length > 0 && WeaponData.TryGet(context.Variables, weapon, out WeaponStats stats))
                // The reload is the holder's too (Task 27 Part B), so a per-player reload upgrade
                // only shortens the reloading side's guns.
                seconds = Tech.Scale(context.Variables, Tech.PlayerIndexOf(context),
                    stats.Name + "Reload", stats.Reload);
            else if (weapon.Length > 0)
                OnRuntimeWarning($"I don't know the weapon \u201C{weapon}\u201D, so `reload` uses {WeaponData.DefaultReload} seconds.");
            Cooldowns.Start(context.Me, Cooldowns.ReloadTimer, seconds);
        }

        /// <summary>
        /// The weapon an ammo line names. A blank name means `my Weapon` (whatever is held), and
        /// a sheet that has not set one gets a warning instead of silently writing `Ammo`.
        /// </summary>
        private string ResolveWeaponName(EventContext context, string weapon, string variable, string line)
        {
            if (!string.IsNullOrEmpty(variable))
                weapon = context.ReadMy(variable).AsText();
            if (string.IsNullOrEmpty(weapon))
            {
                OnRuntimeWarning($"`{line}` needs a weapon \u2014 set one first with `set weapon to \"Pistol\"`.");
                return "";
            }
            return weapon;
        }

        private void ExecuteSetState(EventContext context, SetStateNode setState)
        {
            var sheet = context.Sheet;
            sheet.LastState = sheet.CurrentState;
            sheet.CurrentState = setState.State;
            // Entry edge: fire every StateIs trigger on this sheet that matches the new state.
            for (int eventIndex = 0; eventIndex < sheet.Program.Events.Count; eventIndex++)
            {
                if (sheet.FiredThisTick[eventIndex])
                    continue;
                var desc = sheet.Triggers[eventIndex];
                if (desc.Kind == TriggerKind.StateIs && desc.RequireName == setState.State)
                    RunEvent(sheet, eventIndex, context.Me);
            }
        }

        /// <summary>
        /// <c>set my control group to &lt;n&gt;</c>. On a unit's own sheet it adds that unit
        /// to the group; on the global sheet it stores the current selection as the group.
        /// </summary>
        private void ExecuteSetControlGroup(EventContext context, SetControlGroupNode node)
        {
            if (!Selection.IsValidGroup(node.Group))
            {
                OnRuntimeWarning($"control groups are 1 to 0 (ten groups) — {node.Group} was skipped.");
                return;
            }
            if (context.Me == null || context.Me is GlobalHost)
                Selection.SetControlGroup(node.Group, Selection.Selected);
            else
                Selection.AddToControlGroup(node.Group, context.Me);
        }

        /// <summary>
        /// <c>add 1 to kills &lt;type&gt;</c> — one kill for that enemy type and for
        /// <c>Kills Total</c> (Task 16 Part G). <c>add 1 to kills my Type</c> reads the type
        /// from the actor, so one sheet can serve every enemy type.
        /// </summary>
        private void ExecuteAddKill(EventContext context, AddKillNode node)
        {
            string type = node.TypeVariable.Length > 0
                ? context.ReadMy(node.TypeVariable).AsText()
                : node.EnemyType;
            if (string.IsNullOrEmpty(type))
            {
                OnRuntimeWarning("`add ... to kills my Type` needs `enemy type <name>` to have run first — nothing was counted.");
                return;
            }
            string canonical = EnemyTypes.CanonicalFor(context.Variables, type) ?? type;
            Levels.CountKill(canonical, context.Evaluate(node.Amount).AsNumber(), Variables);
        }

        /// <summary>
        /// <c>next level</c>: raises <c>when level completes</c> and asks the bridge for the
        /// next scene in the level order. The load itself happens at the end of the tick, so
        /// the events queued with the signal still run (see <see cref="Tick"/>).
        /// </summary>
        private void ExecuteNextLevel()
        {
            RaisePushAll(new PushSignal { Kind = TriggerKind.LevelComplete });
            string next = Levels.NextName();
            if (string.IsNullOrEmpty(next))
            {
                OnRuntimeWarning(Levels.Order.Count == 0
                    ? "`next level` needs a level order — the bridge fills it from the project's scenes; on a level that is not in it, use `load scene \"<name>\"`."
                    : $"\u201C{Levels.Current}\u201D is the last level, so `next level` has nowhere to go.");
                return;
            }
            pendingLevel = next;
        }

        /// <summary><c>set level to &lt;n&gt;</c>: records the run's level without loading it.</summary>
        private void ExecuteSetLevel(EventContext context, List<Token> words)
        {
            if (words.Count < 4)
            {
                OnRuntimeWarning("`set level` looks like this: `set level to 2`");
                return;
            }
            double value;
            if (words[3].Type == TokenType.Number)
                value = words[3].Number;
            else if (words[3].Type == TokenType.Word)
                value = context.ReadGlobal(words[3].Text).AsNumber();
            else
            {
                OnRuntimeWarning("`set level` takes a level number, like `set level to 2`");
                return;
            }
            Levels.SetNumber(value, Variables);
        }

        private void ExecuteAdd(EventContext context, AddNode add)
        {
            // `add Sword to my bag` puts a named item in the bag (counted). The amount names
            // the item — it is not read as a numeric value. Anything else is a normal variable add.
            if (add.Target.Owner == "my" && add.Target.Name == "bag")
            {
                string thing = add.Amount switch
                {
                    VariableValue vv => vv.Name,
                    TextValue tv => tv.Text,
                    _ => null,
                };
                if (thing != null && thing.Length > 0)
                    context.Runtime.BagAdd(context.Me, thing,
                        context.Runtime.BagItemFor(context, thing));
                return;
            }
            double amount = context.Evaluate(add.Amount).AsNumber();
            // Per-unit health (Task 18 Part G): `add -10 to Health` / `add 20 to Shield` go
            // through the health bounds (and a negative Health add is the damage path).
            if (IsOwnHealthTarget(context, add.Target))
            {
                HealthManager.Add(context.Variables, context.Me, add.Target.Name, amount);
                return;
            }
            ValueBox current = add.Target.Owner == "my"
                ? context.ReadMy(add.Target.Name)
                : context.ReadGlobal(add.Target.Name);
            ValueBox updated = ValueBox.OfNumber(current.AsNumber() + amount);
            if (add.Target.Owner == "my")
                context.WriteMy(add.Target.Name, updated);
            else
                context.WriteGlobal(add.Target.Name, updated);
        }

        /// <summary><c>deduct &lt;n&gt; from &lt;resource&gt;</c>: a normal subtraction that
        /// never goes below 0 (spending can't leave a negative stockpile).</summary>
        private void ExecuteDeduct(EventContext context, DeductNode deduct)
        {
            double amount = context.Evaluate(deduct.Amount).AsNumber();
            // `deduct 10 from Health` is damage like `add -10 to Health` (Task 18 Part G).
            if (IsOwnHealthTarget(context, deduct.Target))
            {
                HealthManager.Add(context.Variables, context.Me, deduct.Target.Name, -amount);
                return;
            }
            ValueBox current = deduct.Target.Owner == "my"
                ? context.ReadMy(deduct.Target.Name)
                : context.ReadGlobal(deduct.Target.Name);
            double updated = Math.Max(0, current.AsNumber() - amount);
            if (deduct.Target.Owner == "my")
                context.WriteMy(deduct.Target.Name, ValueBox.OfNumber(updated));
            else
                context.WriteGlobal(deduct.Target.Name, ValueBox.OfNumber(updated));
        }

        private void ExecuteBagRemove(EventContext context, BagRemoveNode node)
        {
            context.Runtime.BagRemove(context.Me, node.Thing);
        }

        /// <summary>
        /// <c>add &lt;thing&gt; to my inventory [at &lt;x&gt;,&lt;y&gt;]</c> (Task_FPS Phase 6
        /// Part B): one item into the actor's grid, then into the bag, because the bag stays the
        /// store and the cells are a view of it. A refusal — the cell is taken, the footprint runs
        /// off the grid, there is no room — warns once and changes nothing at all, the bag
        /// included, so the two can never disagree.
        /// </summary>
        private void ExecuteAddInventory(EventContext context, AddInventoryNode node)
        {
            GridInventory grid = InventoryOf(context.Me);
            ItemData.Footprint(Variables, node.Thing, out int width, out int height, out int maxStack);
            bool placed = node.HasPoint
                ? grid.TryPlace(node.Thing, node.PointX - 1, node.PointY - 1, width, height, maxStack, out _)
                : grid.TryAutoPlace(node.Thing, width, height, maxStack, out _);
            if (!placed)
            {
                string shape = node.HasPoint
                    ? $"add {node.Thing} to my inventory at {node.PointX},{node.PointY}"
                    : $"add {node.Thing} to my inventory";
                OnRuntimeWarning($"`{shape}` was refused — {GridInventory.Describe(grid.LastRefusal)}.");
                return;
            }
            // The cell was chosen here, so the bag add must not auto-place a second time.
            BagAdd(context.Me, node.Thing, BagItemFor(context, node.Thing), false);
            OnInventoryChanged(context.Me);
        }

        /// <summary>
        /// <c>remove &lt;thing&gt; from my inventory slot &lt;n&gt;</c> (Task_FPS Phase 6 Part B):
        /// takes one item off the cell `n` names — any cell of a 2x2 item answers the whole item —
        /// and the same stack out of the bag. A slot that holds another item, or nothing, warns
        /// once and changes nothing, so a mistyped slot can never eat an item.
        /// </summary>
        /// <summary>
        /// <c>hold inventory slot 3</c> (Task_FPS Phase 6 Part C): remembers the cell the click
        /// started on, so the next click on a slot can move what is there. An empty cell holds
        /// nothing and says so once — the click trigger already refuses blank slots, but a sheet
        /// can also write this line by hand.
        /// </summary>
        private void ExecuteHoldInventory(EventContext context, HoldInventoryNode node)
        {
            GridInventory grid = InventoryOf(context.Me);
            GridItem item = grid.ItemAt(node.Slot - 1);
            if (item == null)
            {
                OnRuntimeWarning($"slot {node.Slot} of my inventory is empty \u2014 nothing to hold.");
                return;
            }
            heldCells[context.Me] = node.Slot;
        }

        /// <summary>
        /// <c>move held item to slot 9</c> (Task_FPS Phase 6 Part C): the second click. The move
        /// is <see cref="GridInventory.Move"/>, so a taken cell warns once and keeps holding,
        /// while a success clears `my HeldCell` and repaints. The bag is never touched — a move
        /// changes cells, not counts.
        /// </summary>
        private void ExecuteMoveHeldItem(EventContext context, MoveHeldItemNode node)
        {
            GridInventory grid = InventoryOf(context.Me);
            int held = HeldCell(context.Me);
            if (held < 1)
            {
                OnRuntimeWarning(
                    $"`move held item to slot {node.Slot}` needs a held item first \u2014 `hold inventory slot 3`.");
                return;
            }
            if (!grid.Move(held - 1, node.Slot - 1))
            {
                OnRuntimeWarning(
                    $"`move held item to slot {node.Slot}` was refused \u2014 {GridInventory.Describe(grid.LastRefusal)}. It stays in slot {held}.");
                return;
            }
            heldCells.Remove(context.Me);
            OnInventoryChanged(context.Me);
        }

        /// <summary>
        /// <c>buy Sword</c> / <c>buy Sword for 120 credits</c> (Task_FPS Phase 6 Part D): the price is
        /// the line's `for`, else the vendor row's `Buy`, else the item's `&lt;Base&gt;Value`; the
        /// money comes from `my Credits` and the item goes in with the inventory's auto-place. Every
        /// refusal — no price, an empty stock, too little money, no room — happens before anything
        /// changes, so a refused purchase costs nothing.
        /// </summary>
        private void ExecuteBuy(EventContext context, BuyNode node)
        {
            string item = node.Thing;
            double price;
            if (node.HasPrice)
            {
                price = node.Price;
            }
            else if (!TryDataPrice(item, true, out price))
            {
                OnRuntimeWarning(
                    $"`buy {item}` has no price — set `{item}Buy` in `VendorData.events`, give the base a `{item}Value`, or write `buy {item} for 120 credits`.");
                return;
            }
            int stock = VendorStock(item);
            if (stock == 0)
            {
                OnRuntimeWarning($"`buy {item}` was refused — the vendor has none left.");
                return;
            }
            string currency = CurrencyName;
            double money = MoneyOf(context.Me);
            if (money < price)
            {
                OnRuntimeWarning(
                    $"`buy {item}` costs {DescribeMoney(price)} {currency} and I have {DescribeMoney(money)} — nothing was bought.");
                return;
            }
            GridInventory grid = InventoryOf(context.Me);
            ItemData.Footprint(Variables, item, out int width, out int height, out int maxStack);
            if (!grid.TryAutoPlace(item, width, height, maxStack, out _))
            {
                OnRuntimeWarning(
                    $"`buy {item}` was refused — {GridInventory.Describe(grid.LastRefusal)}. Nothing was paid.");
                return;
            }
            // The cell was chosen here, so the bag add must not auto-place a second time.
            BagAdd(context.Me, item, BagItemFor(context, item), false);
            SetMoney(context.Me, money - price);
            if (stock > 0)
                vendorStock[item] = stock - 1;
            OnInventoryChanged(context.Me);
        }

        /// <summary>
        /// <c>sell Sword</c> (Task_FPS Phase 6 Part D): one carried item leaves the bag and its cell
        /// and the price is paid into `my Credits`. The price is the line's `for`, else the vendor
        /// row's `Sell`, else the base's `Value`; nothing carried means nothing paid.
        /// </summary>
        private void ExecuteSell(EventContext context, SellNode node)
        {
            string item = node.Thing;
            double price;
            if (node.HasPrice)
            {
                price = node.Price;
            }
            else if (!TryDataPrice(item, false, out price))
            {
                OnRuntimeWarning(
                    $"`sell {item}` has no price — set `{item}Sell` in `VendorData.events`, give the base a `{item}Value`, or write `sell {item} for 55 credits`.");
                return;
            }
            if (!BagHas(context.Me, item))
            {
                OnRuntimeWarning($"`sell {item}` was refused — I am not carrying one.");
                return;
            }
            // One take removes the bag stack and its grid cell together.
            TakeBagItem(context.Me, item, 0, out _);
            SetMoney(context.Me, MoneyOf(context.Me) + price);
        }

        /// <summary>
        /// The price a vendor row or an item base names (Task_FPS Phase 6 Part D): the row's `Buy` /
        /// `Sell`, then the base's `Value`. False when neither exists, so the word can say what to
        /// write instead of silently trading for nothing.
        /// </summary>
        private bool TryDataPrice(string item, bool buying, out double price)
        {
            price = 0;
            if (VendorData.TryGet(Variables, item, out VendorRow row))
            {
                double named = buying ? row.Buy : row.Sell;
                if (named > 0)
                {
                    price = named;
                    return true;
                }
            }
            if (ItemData.TryGet(Variables, item, out ItemBase basis) && basis.Value > 0)
            {
                price = basis.Value;
                return true;
            }
            return false;
        }

        /// <summary>
        /// <c>combine Ring with Amulet</c> / <c>combine Ring with Amulet into Crate</c>
        /// (Task_FPS Phase 6 Part E): the recipe comes from `RecipeData.events`, the ingredients
        /// leave the bag and the grid, and the output is placed by the inventory's auto-place. Room
        /// is checked on <see cref="GridInventory.Copy"/>, so a refusal — an unknown pair, a
        /// mismatch with the row, a missing ingredient, no room — leaves every item exactly where
        /// it was. A named `into` may only confirm the row's `Output`.
        /// </summary>
        private void ExecuteCombine(EventContext context, CombineNode node)
        {
            string first = node.First;
            string second = node.Second;
            if (!RecipeData.TryFind(Variables, first, second, out RecipeRow recipe))
            {
                WarnCombineOnce(context,
                    $"`combine {first} with {second}` isn't a recipe — {RecipeData.DescribeMissing(Variables, first, second)}");
                return;
            }
            string output = recipe.Output;
            if (string.IsNullOrEmpty(output))
            {
                WarnCombineOnce(context,
                    $"`{recipe.Name}With` in `{RecipeData.FileName}.events` names no `{recipe.Name}Output`, so `combine {first} with {second}` makes nothing.");
                return;
            }
            if (node.HasTarget && !string.Equals(node.Target, output, StringComparison.OrdinalIgnoreCase))
            {
                WarnCombineOnce(context,
                    $"`combine {first} with {second} into {node.Target}` doesn't match `{RecipeData.FileName}.events` — {first} with {second} makes {output}. Nothing was combined.");
                return;
            }
            int need = recipe.Count < 1 ? 1 : recipe.Count;
            int made = recipe.OutputCount < 1 ? 1 : recipe.OutputCount;
            int have = BagCount(context.Me, first);
            int haveSecond = BagCount(context.Me, second);
            if (have < need || haveSecond < 1)
            {
                WarnCombineOnce(context,
                    $"`combine {first} with {second}` needs {need} {first} and 1 {second}; I have {have} {first} and {haveSecond} {second}. Nothing was combined.");
                return;
            }
            ItemData.Footprint(Variables, output, out int width, out int height, out int maxStack);
            GridInventory grid = InventoryOf(context.Me);
            GridInventory trial = grid.Copy();
            for (int i = 0; i < need; i++)
                trial.RemoveOne(first);
            trial.RemoveOne(second);
            for (int i = 0; i < made; i++)
            {
                if (trial.TryAutoPlace(output, width, height, maxStack, out _))
                    continue;
                WarnCombineOnce(context,
                    $"`combine {first} with {second}` was refused — {GridInventory.Describe(trial.LastRefusal)} for {output}. Nothing was combined.");
                return;
            }
            for (int i = 0; i < need; i++)
                TakeBagItem(context.Me, first, 0, out _);
            TakeBagItem(context.Me, second, 0, out _);
            for (int i = 0; i < made; i++)
            {
                grid.TryAutoPlace(output, width, height, maxStack, out _);
                // The cells were chosen here, so the bag add must not auto-place a second time.
                BagAdd(context.Me, output, BagItemFor(context, output), false);
            }
            OnInventoryChanged(context.Me);
        }

        /// <summary>One warning per refusal on a sheet: a key held down, or two lines that write
        /// the same `combine`, say it once — the message already names the line's words.</summary>
        private void WarnCombineOnce(EventContext context, string message)
        {
            string key = (context.Sheet == null ? "" : context.Sheet.ActorName) + " " + message;
            if (!combineWarned.Add(key))
                return;
            OnRuntimeWarning(message);
        }

        /// <summary>`120` rather than `120.0000001` in a warning, and `12.5` when a row prices
        /// something in halves.</summary>
        private static string DescribeMoney(double amount)
        {
            return Math.Abs(amount - Math.Round(amount)) < 1e-9
                ? Math.Round(amount).ToString("0")
                : amount.ToString("0.##");
        }

        private void ExecuteRemoveInventory(EventContext context, RemoveInventoryNode node)
        {
            GridInventory grid = InventoryOf(context.Me);
            GridItem item = grid.ItemAt(node.Slot - 1);
            if (item == null)
            {
                OnRuntimeWarning(
                    $"slot {node.Slot} of my inventory is empty — `remove {node.Thing} from my inventory slot {node.Slot}` changed nothing.");
                return;
            }
            if (!string.Equals(item.Name, node.Thing, StringComparison.OrdinalIgnoreCase))
            {
                OnRuntimeWarning(
                    $"slot {node.Slot} of my inventory holds {item.Name}, not {node.Thing} — nothing was removed.");
                return;
            }
            grid.RemoveAt(node.Slot - 1);
            // The named cell already lost the item, so the take must not remove another one.
            TakeBagItem(context.Me, node.Thing, 0, out _, false);
            OnInventoryChanged(context.Me);
        }

        private void ExecuteEquip(EventContext context, EquipNode node)
        {
            // `equip <thing>` takes the item from the bag, swaps out whatever occupies its slot and
            // links the item's sheet to me. The actor carried out with it is the one whose affix roll
            // applies (Task 9 E7); the slot comes from the base's `&lt;Base&gt;Slot` data (Task 37 F9).
            context.Runtime.EquipFromBag(context.Me, node.Thing, node.Index);
        }

        private void ExecuteDrop(EventContext context, DropNode node)
        {
            string thing = node.Thing;
            bool hadIt = context.Runtime.IsEquipped(context.Me, thing) || context.Runtime.BagHas(context.Me, thing);
            if (!hadIt)
                return;
            // unequip if worn: `gets unequipped` runs with the wearer as `me`
            if (context.Runtime.IsEquipped(context.Me, thing))
            {
                context.Runtime.UnequipItem(context.Me, thing);
                foreach (var sheet in context.Runtime.SheetsUsingSource(thing))
                    sheet.PushQueue.Enqueue(new PushSignal { Kind = TriggerKind.Unequipped, MeOverride = context.Me });
            }
            // take it from the bag if it's still there
            if (context.Runtime.BagHas(context.Me, thing))
                context.Runtime.BagRemove(context.Me, thing);
            // spawn the item at my feet happens on the engine side; here we raise the item's
            // `gets dropped` event so its sheet runs with `me` = the item itself again
            foreach (var sheet in context.Runtime.SheetsUsingSource(thing))
                sheet.PushQueue.Enqueue(new PushSignal { Kind = TriggerKind.Dropped });
        }

        private void ExecutePlayStepSound(EventContext context, PlayStepSoundNode step)
        {
            var sheet = context.Sheet;
            if (sheet == null)
                return;
            string material = step.Material;
            if (!sheet.StepSoundMap.TryGetValue(material, out string clipName) || string.IsNullOrEmpty(clipName))
            {
                // Warn once per missing material, then skip.
                string key = sheet.ActorName + ": step sound " + material;
                if (!sheet.StepWarned.Contains(key))
                {
                    sheet.StepWarned.Add(key);
                    OnRuntimeWarning($"\"{sheet.ActorName}\": no clip mapped for material \"{material}\" — `play step sound \"{material}\"` skipped.");
                }
                return;
            }
            // Cooldown: at most one step sound per material per StepCooldown seconds.
            double now = Time;
            double last = sheet.StepLastPlay.TryGetValue(material, out double v) ? v : double.MinValue;
            if (now - last < sheet.StepCooldown)
                return;
            sheet.StepLastPlay[material] = now;
            OnPlayStepSound(context, material, clipName);
        }

        /// <summary>Renders a bag's contents as text: "Sword x2, Potion" (count 1 shows bare).</summary>
        public string BagText(object owner)
        {
            if (!bags.TryGetValue(owner, out var bag) || bag.Count == 0)
                return "";
            var parts = new List<string>();
            foreach (var pair in bag)
                parts.Add(pair.Value == 1 ? pair.Key : pair.Key + " x" + pair.Value);
            return string.Join(", ", parts);
        }

        /// <summary>
        /// `my bag items` (Task 37 F11): every carried instance by the name the player knows it by —
        /// a rolled ring's display name (`Fiery Ring`) instead of the stack name — with repeats
        /// collapsed to `x2` the way `my bag` does, and in the same bag order. An instance added by
        /// name only (no actor behind it) shows the name it was added under.
        /// </summary>
        public string BagItemsText(object owner)
        {
            if (!bags.TryGetValue(owner, out var bag) || bag.Count == 0)
                return "";
            var names = new List<string>();
            foreach (var pair in bag)
            {
                if (pair.Value <= 0)
                    continue;
                int placed = 0;
                if (bagItems.TryGetValue(owner, out var carried) &&
                    carried.TryGetValue(pair.Key, out var list) && list.Count > 0)
                {
                    for (int i = 0; i < list.Count && placed < pair.Value; i++, placed++)
                        names.Add(Affixes.DisplayName(pair.Key, list[i]));
                }
                for (; placed < pair.Value; placed++)
                    names.Add(pair.Key);
            }
            // Collapse repeats (two plain Swords) while keeping first-seen order, so a bag window
            // reads "Fiery Ring, Strong Ring, Sword x2".
            var order = new List<string>();
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in names)
            {
                if (!counts.ContainsKey(name))
                    order.Add(name);
                counts[name] = (counts.TryGetValue(name, out int seen) ? seen : 0) + 1;
            }
            var parts = new List<string>();
            foreach (string name in order)
                parts.Add(counts[name] == 1 ? name : name + " x" + counts[name]);
            return string.Join(", ", parts);
        }

        private void ExecuteSend(EventContext context, List<Token> words)
        {
            if (words.Count < 3 || words[2].Type != TokenType.Str)
                return;
            string message = words[2].Text;
            string targetName = "";
            if (words.Count >= 5 && words[3].Type == TokenType.Word && words[3].Text == "to")
            {
                // A target can be several words now: `player 2`, `all players`, `nearest player`.
                var parts = new System.Text.StringBuilder();
                for (int i = 4; i < words.Count; i++)
                {
                    if (parts.Length > 0)
                        parts.Append(' ');
                    parts.Append(words[i].Text);
                }
                targetName = parts.ToString();
            }
            var signal = new PushSignal { Kind = TriggerKind.Message, Name = message, Other = context.Me };
            if (targetName == "me")
            {
                FindSheetFor(context.Me)?.PushQueue.Enqueue(signal);
                return;
            }
            if (targetName == "other")
            {
                DeliverToSheet(FindSheetFor(context.Other), signal);
                return;
            }
            SendRawMessage(signal, targetName);
        }

        private static bool IsStopThisEvent(RawActionNode raw)
        {
            return raw.Words.Count >= 3 && raw.Words[0].Text == "stop" &&
                   raw.Words[1].Text == "this" && raw.Words[2].Text == "event";
        }

        /// <summary><c>rebind player &lt;n&gt; &lt;action&gt;</c> — arms a capture (see <see cref="BeginRebind"/>).</summary>
        private void ExecuteRebind(EventContext context, List<Token> words)
        {
            if (words.Count < 4 || words[1].Text != "player" || words[2].Type != TokenType.Number)
            {
                OnRuntimeWarning("`rebind` looks like this: `rebind player 2 Shoot`");
                return;
            }
            var parts = new System.Text.StringBuilder();
            for (int i = 3; i < words.Count; i++)
            {
                if (parts.Length > 0)
                    parts.Append(' ');
                parts.Append(words[i].Text);
            }
            BeginRebind(context, (int)words[2].Number, parts.ToString());
        }

        private static bool IsSend(RawActionNode raw)
        {
            return raw.Words.Count >= 2 && raw.Words[0].Text == "send" && raw.Words[1].Text == "message";
        }

        private static bool TryReadWaitSeconds(List<Token> words, out double seconds)
        {
            seconds = 0;
            if (words.Count >= 2 && words[1].Type == TokenType.Number)
            {
                seconds = words[1].Number;
                return true;
            }
            if (words.Count >= 5 && words[1].Text == "random" && words[2].Type == TokenType.Number &&
                words[3].Text == "to" && words[4].Type == TokenType.Number)
            {
                var range = new RandomRangeValue
                {
                    Min = new NumberValue { Value = words[2].Number },
                    Max = new NumberValue { Value = words[4].Number },
                };
                seconds = ValueEvaluator.Evaluate(range, null).AsNumber();
                return true;
            }
            return false;
        }

        private void TryPolled(SheetInstance sheet, int eventIndex)
        {
            var descriptor = sheet.Triggers[eventIndex];
            var ev = sheet.Program.Events[eventIndex];
            if (ev.RequiredState.Length > 0 && sheet.CurrentState != ev.RequiredState)
                return;
            switch (descriptor.Kind)
            {
                case TriggerKind.KeyHeld:
                    if (IsKeyHeldFor(sheet, descriptor.RequireName))
                        RunEvent(sheet, eventIndex, null);
                    break;
                case TriggerKind.ControlGroupHeld:
                    if (World.IsKeyHeld(descriptor.Key))
                        RunEvent(sheet, eventIndex, null);
                    break;
                case TriggerKind.Every:
                {
                    if (Time - sheet.LastFire[eventIndex] >= descriptor.Seconds)
                    {
                        sheet.LastFire[eventIndex] = Time;
                        RunEvent(sheet, eventIndex, null);
                    }
                    break;
                }
                case TriggerKind.Touches:
                    if (PollTouches)
                        PollContact(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.Overlaps:
                    if (PollOverlaps)
                        PollContact(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.WatchBecomes:
                case TriggerKind.WatchBecomesNot:
                case TriggerKind.WatchChanges:
                    TickWatch(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.ResourceChanges:
                    TickResourceChanges(sheet, eventIndex);
                    break;
                case TriggerKind.Arrives:
                    PollArrival(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.Sees:
                case TriggerKind.StopsSeeing:
                    PollSight(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.Hears:
                    PollHearing(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.HealthLow:
                    TickHealthLow(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.ReloadComplete:
                {
                    int completed = Cooldowns.Completion(sheet.Actor, Cooldowns.ReloadTimer);
                    if (completed <= sheet.ReloadSeen[eventIndex])
                        break;
                    sheet.ReloadSeen[eventIndex] = completed;
                    RunEvent(sheet, eventIndex, null);
                    break;
                }
                case TriggerKind.CooldownReady:
                {
                    // `when "<name>" is ready` (Task 37 F5): the named timer's expiry edge, from
                    // the same table `reload`, `cast` and `put ... on cooldown` write.
                    int completed = Cooldowns.Completion(sheet.Actor, descriptor.RequireName);
                    if (completed <= sheet.CooldownSeen[eventIndex])
                        break;
                    sheet.CooldownSeen[eventIndex] = completed;
                    RunEvent(sheet, eventIndex, null);
                    break;
                }
                case TriggerKind.Near:
                    PollNear(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.Hovered:
                    PollHover(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.AnimReaches:
                    PollAnimReaches(sheet, eventIndex, descriptor);
                    break;
                case TriggerKind.StateIs:
                    if (sheet.CurrentState == descriptor.RequireName && sheet.LastState != descriptor.RequireName)
                        RunEvent(sheet, eventIndex, null);
                    break;
            }
        }

        /// <summary>
        /// <c>when anim "&lt;name&gt;" reaches &lt;n&gt;%</c> (Task 33 Part B): poll the clip's own
        /// progress and fire on the crossing edge, once per play. The play token changes whenever
        /// the clip starts, so a second <c>play anim</c> re-arms the trigger; a clip that stopped
        /// playing is simply not reported, so nothing fires at a stale percent.
        /// </summary>
        private void PollAnimReaches(SheetInstance sheet, int eventIndex, TriggerDescriptor descriptor)
        {
            if (!World.TryGetAnimProgress(sheet.Actor, descriptor.RequireName, out double progress, out int play))
                return;
            if (sheet.AnimPlays[eventIndex] != play)
            {
                sheet.AnimPlays[eventIndex] = play;
                sheet.AnimReached[eventIndex] = false;
            }
            if (sheet.AnimReached[eventIndex] || !AnimPlayback.Crossed(progress, descriptor.Percent))
                return;
            sheet.AnimReached[eventIndex] = true;
            RunEvent(sheet, eventIndex, null);
        }

        /// <summary>Sight triggers: distance check + line of sight, both edge triggers.
        /// <c>Sees</c> fires once when a matching target comes into sight; <c>StopsSeeing</c>
        /// fires once when a seen target leaves sight or range. A distance-less
        /// <c>StopsSeeing</c> reuses the last range a <c>Sees</c> sighted that target at.</summary>
        private void PollSight(SheetInstance sheet, int eventIndex, TriggerDescriptor descriptor)
        {
            var inSight = sheet.InSight[eventIndex];
            var seeing = new List<object>();
            // `when me sees Player by my SightDistance` / `by SightRange`: the sheet actor's own
            // stat, or a global (Task 37 F3). A missing local still reads as no limit.
            double range = TriggerRange(descriptor, sheet, double.MaxValue);
            if (descriptor.Kind == TriggerKind.StopsSeeing && range < 0)
                range = sheet.LastSeenRange.GetValueOrDefault(descriptor.RequireName, double.MaxValue);
            foreach (object other in World.Actors())
            {
                if (other == null || ReferenceEquals(other, sheet.Actor))
                    continue;
                if (!NameMatches(descriptor, other))
                    continue;
                if (range >= 0 && World.Distance(sheet.Actor, other) > range)
                    continue;
                if (!World.HasLineOfSight(sheet.Actor, other))
                    continue;
                seeing.Add(other);
            }
            if (descriptor.Kind == TriggerKind.Sees)
            {
                if (range >= 0 && descriptor.RequireName.Length > 0)
                    sheet.LastSeenRange[descriptor.RequireName] = range;
                foreach (object other in seeing)
                {
                    if (inSight.Contains(other))
                        continue; // still in sight — the enter edge fired already
                    if (sheet.FiredThisTick[eventIndex])
                        continue; // one sighting per tick, try the rest next tick
                    inSight.Add(other);
                    RunEvent(sheet, eventIndex, other);
                }
                inSight.RemoveWhere(other => !seeing.Contains(other));
                return;
            }
            // StopsSeeing — falling edge: fire once per target that was seen and isn't anymore.
            var stillSeeing = new HashSet<object>(seeing);
            var lostSight = new List<object>();
            foreach (object other in inSight)
                if (!stillSeeing.Contains(other))
                    lostSight.Add(other);
            foreach (object other in lostSight)
            {
                if (sheet.FiredThisTick[eventIndex])
                    continue;
                inSight.Remove(other);
                RunEvent(sheet, eventIndex, other);
            }
            foreach (object other in seeing)
                if (!inSight.Contains(other))
                    inSight.Add(other); // (re)sighted — arms a future exit edge
        }

        /// <summary>
        /// <c>when me hears &lt;sound&gt; by &lt;dist&gt;</c> — Task 16 Part B. Sounds come off the
        /// <see cref="SoundBus"/>, so the same tick can serve several sheets. Each sound fires a
        /// trigger once: its id is remembered in <see cref="SheetInstance.Heard"/>, and forgotten
        /// when the sound falls off the bus. The sound's source actor arrives as `other`, which is
        /// what makes `goto other` walk toward the shot.
        /// </summary>
        private void PollHearing(SheetInstance sheet, int eventIndex, TriggerDescriptor descriptor)
        {
            var heard = sheet.Heard[eventIndex];
            var live = new HashSet<int>();
            foreach (HeardSound sound in Sounds.Recent)
                live.Add(sound.Id);
            heard.RemoveWhere(id => !live.Contains(id));

            // `by <dist>` narrows the sound's own radius; `by my Hearing` / `by Hearing` reads
            // the actor's stat or the global (Task 37 F3).
            double range = TriggerRange(descriptor, sheet, 0);

            foreach (HeardSound sound in Sounds.Audible(descriptor.RequireName, sheet.Actor, World, range))
            {
                if (heard.Contains(sound.Id))
                    continue;
                if (sheet.FiredThisTick[eventIndex])
                    return; // one hearing per tick — the next sound is still on the bus tomorrow
                heard.Add(sound.Id);
                RunEvent(sheet, eventIndex, sound.Source);
            }
        }

        /// <summary>Enter-edge distance contact: fires once per pair, again only after separation.</summary>
        private void PollContact(SheetInstance sheet, int eventIndex, TriggerDescriptor descriptor)
        {
            HashSet<object> contacts = sheet.Contacts[eventIndex];
            HashSet<object> polled = sheet.PolledContacts[eventIndex];
            var touching = new List<object>();
            foreach (object other in World.Actors())
            {
                if (other == null || World.IsDescendantOf(other, sheet.Actor))
                    continue;
                if (!NameMatches(descriptor, other) && !MaterialMatches(descriptor, other))
                    continue;
                if (!World.IsTouching(sheet.Actor, other))
                    continue;
                touching.Add(other);
            }
            contacts.RemoveWhere(other => !touching.Contains(other));
            polled.RemoveWhere(other => !touching.Contains(other));
            foreach (object other in touching)
            {
                if (sheet.FiredThisTick[eventIndex])
                    continue; // this event already ran this tick; try the pair next tick
                // A name match (bumping an actor, `when other touches me`) is an event:
                // enter-edge — fire once per pair, re-arm after separation. A material-only
                // match (standing on a surface, `when me touches Grass`) is a continuous
                // state: fire every tick so `play step sound` can repeat with its cooldown
                // and the `me is moving` condition (re-checked each tick) gates silence.
                bool matchedByName = NameMatches(descriptor, other);
                if (descriptor.ExtraConditions.Count > 0)
                {
                    var ctx = new EventContext { Variables = Variables, World = World, Me = sheet.Actor, Other = other, Runtime = this, Sheet = sheet };
                    bool allMatch = true;
                    foreach (var cond in descriptor.ExtraConditions)
                        if (!Conditions.Evaluate(cond, ctx)) { allMatch = false; break; }
                    if (!allMatch) continue;
                }
                if (matchedByName)
                {
                    if (contacts.Contains(other))
                        continue; // still touching the same pair — enter edge only
                    contacts.Add(other);
                    polled.Add(other);
                }
                RunEvent(sheet, eventIndex, other);
            }
        }

        /// <summary>`by 12` / `by my Reach` / `by Reach` - the range a trigger watches with
        /// (Task 37 F3). <paramref name="missing"/> is what an unset local variable reads as,
        /// so each trigger keeps the fallback it always had; a global always reads (0 when unset).
        /// </summary>
        private double TriggerRange(TriggerDescriptor descriptor, SheetInstance sheet, double missing)
        {
            if (string.IsNullOrEmpty(descriptor.DistanceVariable))
                return descriptor.Distance;
            if (descriptor.DistanceVariableOwner == "global")
                return Variables.GetGlobal(descriptor.DistanceVariable).AsNumber();
            return Variables.HasLocal(sheet.Actor, descriptor.DistanceVariable)
                ? Variables.GetLocal(sheet.Actor, descriptor.DistanceVariable).AsNumber()
                : missing;
        }

        /// <summary>Enter-edge distance near: fires once per target that comes within
        /// <c>descriptor.Distance</c>, then re-arms after the target leaves that range.</summary>
        private void PollNear(SheetInstance sheet, int eventIndex, TriggerDescriptor descriptor)
        {
            double range = TriggerRange(descriptor, sheet, -1);
            if (descriptor.RequireName.Length == 0 || range < 0)
                return;
            var contacts = sheet.Contacts[eventIndex];
            var inRange = new List<object>();
            foreach (object other in World.Actors())
            {
                if (other == null || ReferenceEquals(other, sheet.Actor))
                    continue;
                if (!NameMatches(descriptor, other))
                    continue;
                if (World.Distance2D(sheet.Actor, other) <= range)
                {
                    inRange.Add(other);
                }
            }
            contacts.RemoveWhere(other => !inRange.Contains(other));
            foreach (object other in inRange)
            {
                if (contacts.Contains(other))
                    continue; // still in range — enter edge fired already
                if (sheet.FiredThisTick[eventIndex])
                    continue; // one near firing per tick
                contacts.Add(other);
                RunEvent(sheet, eventIndex, other);
            }
        }

        /// <summary>Steady hover: fires once per tick while the cursor is over <c>me</c>.
        /// A hotspot shows its hint text for as long as the cursor pauses on it.</summary>
        private void PollHover(SheetInstance sheet, int eventIndex, TriggerDescriptor descriptor)
        {
            if (sheet.Actor == null)
                return;
            // A hover that names SOMEBODY ELSE (`when Marker_SarifHQ is hovered` on the player's
            // sheet) is answered by the bridge's push, which carries the hovered control in
            // `Other`. Polling `me` here would fire it whenever the sheet's own actor is under the
            // cursor and ignore the name. A name that is the sheet's own actor still polls, so a
            // hotspot can spell `when Hotspot is hovered` on Hotspot's own sheet.
            if (descriptor.RequireName.Length > 0 && descriptor.RequireName != "me" &&
                descriptor.RequireName != World.NameOf(sheet.Actor))
                return;
            if (!World.IsHovered(sheet.Actor))
                return;
            RunEvent(sheet, eventIndex, null);
        }

        private bool NameMatches(TriggerDescriptor descriptor, object other)
        {
            if (descriptor.RequireName.Length == 0)
                return true;
            if (descriptor.RequireName == "me")
                return true; // `other touches me` = any toucher
            // `when me sees player` means any of the player actors (Player, Player1, Player2), so
            // one enemy sheet serves a two-player scene (Task 16 Part F).
            if (Players.IsNearestReference(descriptor.RequireName) &&
                Players.IsPlayerActorName(World.NameOf(other)))
                return true;
            return World.NameOf(other) == descriptor.RequireName;
        }

        private bool MaterialMatches(TriggerDescriptor descriptor, object other)
        {
            if (descriptor.RequireMaterial.Length == 0)
                return false;
            return World.MaterialOf(other) == descriptor.RequireMaterial;
        }

        /// <summary>Enter-edge arrival: fires once when <c>me</c> reaches any actor matching
        /// <paramref name="descriptor"/>'s name (path done or close enough), then re-arms
        /// after leaving that actor's range again.</summary>
        private void PollArrival(SheetInstance sheet, int eventIndex, TriggerDescriptor descriptor)
        {
            if (descriptor.RequireName.Length == 0)
                return;
            HashSet<object> contacts = sheet.Contacts[eventIndex];
            var arriving = new List<object>();
            foreach (object other in World.Actors())
            {
                if (other == null || ReferenceEquals(other, sheet.Actor))
                    continue;
                if (!NameMatches(descriptor, other))
                    continue;
                double dist = World.Distance2D(sheet.Actor, other);
                if (dist <= ArrivalSlack)
                    arriving.Add(other);
            }
            contacts.RemoveWhere(other => !arriving.Contains(other));
            foreach (object other in arriving)
            {
                if (contacts.Contains(other))
                    continue; // already arrived — still here, no refire
                if (sheet.FiredThisTick[eventIndex])
                    continue;
                contacts.Add(other);
                OnRuntimeWarning($"[NavBridge] {World.NameOf(sheet.Actor)} ARRIVED at {World.NameOf(other)} — firing event");
                RunEvent(sheet, eventIndex, other);
            }
        }

        private void TickWatch(SheetInstance sheet, int eventIndex, TriggerDescriptor descriptor)
        {
            var context = new EventContext
            {
                Variables = Variables,
                World = World,
                Me = sheet.Actor,
                Runtime = this,
            };
            ValueBox target = descriptor.WatchTarget == null ? new ValueBox() : context.Evaluate(descriptor.WatchTarget);
            ValueBox current = descriptor.WatchOwner == "my"
                ? context.ReadMy(descriptor.WatchName)
                : context.ReadGlobal(descriptor.WatchName);
            WatchState state = sheet.Watches[eventIndex];
            if (!state.Initialized)
            {
                state.Last = ValueBox.Copy(current);
                state.Initialized = true;
                return;
            }
            bool changed = ValuesChanged(state.Last, current);
            bool matchesTarget = Conditions.CompareEqual(current, target);
            bool lastMatchesTarget = Conditions.CompareEqual(state.Last, target);
            bool fires;
            switch (descriptor.Kind)
            {
                case TriggerKind.WatchChanges:
                    fires = changed;
                    break;
                case TriggerKind.WatchBecomes:
                    // an equality edge, or a numeric transition that passes through the target
                    // from above (health counting down from unset crosses 0 on the first hit —
                    // an unset value reads as its numeric default, 0)
                    double lastNumber = state.Last.Kind == ValueKind.Number ? state.Last.Number
                        : state.Last.Kind == ValueKind.None ? 0 : double.NaN;
                    fires = matchesTarget && !lastMatchesTarget ||
                            (target.Kind == ValueKind.Number && current.Kind == ValueKind.Number &&
                             !double.IsNaN(lastNumber) &&
                             lastNumber >= target.Number && current.Number < target.Number);
                    break;
                default:
                    fires = !matchesTarget && lastMatchesTarget;
                    break;
            }
            state.Last = ValueBox.Copy(current);
            if (fires)
                RunEvent(sheet, eventIndex, null);
        }

        /// <summary>
        /// <c>when my Health is lower than &lt;n&gt;</c> (Task 18 Part G): a downward edge on a
        /// per-unit health stat. The first tick establishes the baseline like the other
        /// watchers, so loading a scene with a wounded unit does not fire it; it re-arms when
        /// the stat comes back above the threshold.
        /// </summary>
        private void TickHealthLow(SheetInstance sheet, int eventIndex, TriggerDescriptor descriptor)
        {
            double current = HealthManager.Read(Variables, sheet.Actor, descriptor.WatchName);
            WatchState state = sheet.Watches[eventIndex];
            if (!state.Initialized)
            {
                state.Last = ValueBox.OfNumber(current);
                state.Initialized = true;
                return;
            }
            double last = state.Last.AsNumber();
            state.Last = ValueBox.OfNumber(current);
            if (last >= descriptor.Threshold && current < descriptor.Threshold)
                RunEvent(sheet, eventIndex, null);
        }

        /// <summary>Fires when any RTS resource changes. The first tick establishes the
        /// baseline (like <c>when &lt;var&gt; changes</c>), so loading a scene does not fire it.</summary>
        private void TickResourceChanges(SheetInstance sheet, int eventIndex)
        {
            string signature = ResourceManager.Snapshot(Variables);
            WatchState state = sheet.Watches[eventIndex];
            if (!state.Initialized)
            {
                state.Last = ValueBox.OfText(signature);
                state.Initialized = true;
                return;
            }
            bool changed = state.Last.Kind != ValueKind.Text || state.Last.Text != signature;
            state.Last = ValueBox.OfText(signature);
            if (changed)
                RunEvent(sheet, eventIndex, null);
        }

        private static bool ValuesChanged(ValueBox previous, ValueBox current)
        {
            if (previous.Kind != current.Kind)
                return !(previous.Kind == ValueKind.None && current.Kind == ValueKind.None);
            switch (current.Kind)
            {
                case ValueKind.Number:
                    return previous.Number != current.Number;
                case ValueKind.Text:
                    return previous.Text != current.Text;
                case ValueKind.Boolean:
                    return previous.Boolean != current.Boolean;
                default:
                    return false;
            }
        }

        private void WarnUnknownCondition(SheetInstance sheet, BodyLineNode line)
        {
            var parts = new System.Text.StringBuilder();
            foreach (var word in line.Words)
            {
                if (parts.Length > 0)
                    parts.Append(' ');
                parts.Append(word.Text);
            }
            string key = sheet.ActorName + " L" + line.Line + ": " + parts;
            if (warnedLines.Contains(key))
                return;
            warnedLines.Add(key);
            OnRuntimeWarning($"I don't understand the condition \u201C{parts}\u201D yet — it never blocks. The line was skipped as always false.");
        }
    }
}
