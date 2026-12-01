using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public class OngoingMove
    {
        public Actor Subject;
        public Actor Target;
        public double Speed = 5;
        public bool FaceTarget;
        public bool FaceForward;
        public bool Goto;
        /// <summary>NavMesh waypoints from the last <c>FindPath</c> (null = plain target move).</summary>
        public Vector3[] Path;
        /// <summary>Index of the waypoint the subject is walking toward.</summary>
        public int PathIndex;
        /// <summary>World target for <c>goto there</c> (used when Target is null).</summary>
        public Vector3 PositionTarget;
        /// <summary>True when this move walks to a world position (<c>goto there</c>) rather
        /// than to a named actor.</summary>
        public bool HasPositionTarget;
        /// <summary>How this subject moves (transform/character/dynamic/kinematic), resolved
        /// once when the move starts so every tick follows the same body rule.</summary>
        public PhysicsMoveMode Mode = PhysicsMoveMode.Transform;
        /// <summary>True when the body carries the move instead of the transform.</summary>
        public bool UsesPhysics => Mode != PhysicsMoveMode.Transform;
        /// <summary>True when reaching the last waypoint also finishes the unit's active order.</summary>
        public bool CompletesOrder;
        /// <summary>True when arriving also raises <c>when me arrives at there</c>. An attack
        /// that stops at range is a position move but not a click-to-walk arrival.</summary>
        public bool ArrivesAtThere = true;
    }

    /// <summary>A <c>push ... for &lt;n&gt; seconds</c> that is still shoving its target —
    /// TK4 knockback keeps moving the victim for a beat instead of one frame.</summary>
    public class OngoingPush
    {
        public Actor Target;
        public string Dir = "";
        public double Strength = 5;
        /// <summary>Seconds left; counted down each tick in <see cref="FlaxActions.Step"/>.</summary>
        public double Remaining;
    }

    /// <summary>An in-progress <c>climb</c>: the ladder it holds, the ladder's span, the pace and
    /// the direction (+1 up, −1 down). Advanced every tick in <see cref="FlaxActions.Step"/>.</summary>
    public class OngoingClimb
    {
        public Actor Ladder;
        public double Speed = PhysicsMovement.DefaultClimbSpeed;
        public int Direction = 1;
        public double Bottom;
        public double Top;
    }

    /// <summary>A body held by <c>grab</c>: who holds it, the body itself, and the spring's tune
    /// (Task_FPS Phase 9 Part C). Stepped every tick in <see cref="FlaxActions.Step"/>.</summary>
    public class OngoingGrab
    {
        public Actor Holder;
        /// <summary>The actor the sheet named, kept for the warning and the mirror.</summary>
        public Actor Target;
        public RigidBody Body;
        /// <summary>How far in front of the holder the body is held, in cm.</summary>
        public double Distance = GrabSpring.DefaultDistance;
        public double Strength = GrabSpring.DefaultStrength;
        public double Damping = GrabSpring.DefaultDamping;
        /// <summary>How far it may be torn away before the hold ends, in cm.</summary>
        public double Break = GrabSpring.DefaultBreak;
    }

    public static partial class FlaxActions
    {
    public static float DeltaTime;
    public static readonly List<OngoingMove> Moves = new List<OngoingMove>();
    /// <summary>Sustained pushes (<c>push &lt;thing&gt; &lt;dir&gt; strength &lt;n&gt; for &lt;s&gt;
    /// seconds</c>), applied every tick until their time runs out.</summary>
    public static readonly List<OngoingPush> Pushes = new List<OngoingPush>();
    /// <summary>Actors on a ladder, keyed by climber. A climb owns X/Z and Y while it lasts:
    /// every tick locks the actor onto the ladder's axis and drives its height.</summary>
    public static readonly Dictionary<Actor, OngoingClimb> Climbs = new Dictionary<Actor, OngoingClimb>();
    /// <summary>Bodies held by <c>grab</c>, keyed by their holder — one body per actor, and
    /// the pair whose body must not be grabbed twice (Task_FPS Phase 9 Part C).</summary>
    public static readonly Dictionary<Actor, OngoingGrab> Grabs = new Dictionary<Actor, OngoingGrab>();
    /// <summary>In-flight moving platforms, ping-ponging along a world axis. Advanced each
    /// tick in <see cref="Step"/> and applied through each subject's <see cref="PhysicsMoveMode"/>.</summary>
    public static readonly List<PhysicsMovement.OngoingPlatform> Platforms = new List<PhysicsMovement.OngoingPlatform>();
    /// <summary>Actors a <c>move</c> word ran for this tick (transient: cleared at the start of
    /// each <c>Step</c>, so <c>me is moving</c> is true only while motion is actually happening).</summary>
    public static readonly HashSet<Actor> MovedThisTick = new HashSet<Actor>();
    /// <summary>Units whose next queued order should start moving after the current Step's
    /// move loop, so promoting an order cannot disturb the list being iterated.</summary>
    private static readonly List<Actor> PendingOrderMoves = new List<Actor>();
        private static readonly HashSet<string> WarnedOnce = new HashSet<string>();
        public static Action<string> Warn = FlaxActions.WarnOnce;
        /// <summary>Animation state per actor (current/previous clip + the virtual graphs that play them).</summary>
        private static readonly Dictionary<object, AnimState> AnimStates = new Dictionary<object, AnimState>();
        /// <summary>Playback speed per actor (Task 33 Part A). It belongs to the actor, not the
        /// clip, so it survives clip changes; the bridge writes it to
        /// <see cref="AnimatedModel.UpdateSpeed"/>, which Flax applies to the running graph live.</summary>
        private static readonly Dictionary<Actor, float> AnimSpeeds = new Dictionary<Actor, float>();
        /// <summary>The Animation Slot name the authored base graph must carry for the upper-body
        /// layer (Task 33 Part C). The mask, the Blend With Mask node and the slot node are content.
        /// </summary>
        private const string UpperBodySlot = "UpperBody";
        /// <summary>Blend time for the slot's blend in and out, so the layer fades instead of popping.</summary>
        private const float UpperBodyBlend = 0.2f;
        /// <summary>Each actor's running upper-body slot clip, so a held trigger does not restart it
        /// and `when anim "..." ends` still knows when a layered one-shot finished.</summary>
        private static readonly Dictionary<Actor, UpperState> UpperStates = new Dictionary<Actor, UpperState>();
        /// <summary>Monotonic play token per clip start (Task 33 Part B). `when anim ... reaches ...%`
        /// fires once per token, so every `play anim` / `loop anim` re-arms it — restarting the same
        /// clip, changing speed or letting it loop again does not.</summary>
        private static int AnimPlayCounter;
        /// <summary>Per-character motion: the falling speed and, while airborne, the horizontal
        /// speed a `wall jump` left behind. <c>CharacterController.Move</c> carries no velocity
        /// state, so the event runtime keeps both between ticks (Task 12 Part A; the air speed is
        /// Task 21 Part B).</summary>
        private static readonly Dictionary<Actor, PhysicsMovement.CharacterMotion> CharacterMotions =
            new Dictionary<Actor, PhysicsMovement.CharacterMotion>();
        /// <summary>Characters in the air because of `jump`. The floor is still right under them at
        /// take-off, so the ground probe would say "grounded"; this flag is what makes the jump
        /// read as airborne until it lands, and what refuses a second take-off mid-air.</summary>
        private static readonly HashSet<Actor> JumpingCharacters = new HashSet<Actor>();

        /// <summary>A scripted jump arc for an actor with no body (or a kinematic one): height
        /// above the take-off Y, vertical speed, and where the arc started.</summary>
        private sealed class ScriptedJump
        {
            public double BaseY;
            public double Height;
            public double VelocityY;
        }

        /// <summary>In-flight scripted jump arcs, advanced every tick in <see cref="Step"/>.</summary>
        private static readonly Dictionary<Actor, ScriptedJump> ScriptedJumps = new Dictionary<Actor, ScriptedJump>();
        /// <summary>Take-offs spent since the actor last stood on the ground (Task 21 Part A). The
        /// absence of an entry means a whole `my Jumps` is left; landing removes it, so the count
        /// comes back after every touch-down, warp and scene restart.</summary>
        private static readonly Dictionary<Actor, int> JumpsSpent = new Dictionary<Actor, int>();
        /// <summary>Sources spawned by <c>play sound</c>, with the actor whose sheet started them.</summary>
        private static readonly List<(Actor Owner, AudioSource Source)> ActiveSounds = new List<(Actor, AudioSource)>();
        /// <summary>The single music player behind `play music` / `loop music` (Task 31). It is
        /// recreated after a scene change, because a Flax scene unload takes its actors with it.</summary>
        private static AudioSource MusicSource;
        /// <summary>The one dialogue voice-over source (Task 50 Part C): a new line's clip
        /// replaces it, and a skip, `clear dialogue` or the close stops it.</summary>
        private static AudioSource VoiceSource;
        /// <summary>True once the current music source was seen playing: a track that then stops
        /// has ended (rather than never having started), so `when music ends` fires exactly once.</summary>
        private static bool MusicWasPlaying;
        /// <summary>The music level this bridge last wrote to the `MusicVolume` global, so a sheet
        /// (or a settings slider) writing the global directly is noticed as a change.</summary>
        private static double MusicGlobalSeen = -1;

        /// <summary>One in-flight <c>tween</c> plus the control it writes to (UI tweens only).</summary>
        private sealed class LiveTween
        {
            public Actor Subject;
            public UIControl Ui;
            public TweenTrack Track;
        }
        /// <summary>Coroutine-style tween list, advanced every tick in <see cref="Step"/>.</summary>
        private static readonly List<LiveTween> LiveTweens = new List<LiveTween>();
        /// <summary>Clip key (see <see cref="AssetNames"/>) to asset id, built once per play session.</summary>
        private static Dictionary<string, Guid> SoundIndexCache;
        /// <summary>Animation asset key/alias to asset id, built once per play session.</summary>
        private static Dictionary<string, Guid> AnimIndexCache;
        /// <summary>Full animation asset keys (no aliases), for the friendly "I don't know the anim" list.</summary>
        private static List<string> AnimFullNames;
        /// <summary>One tracked particle effect on an actor: the effect, its normalized asset key, the name as
        /// written in the event, whether it is a one-shot (non-looping), and whether it was playing last tick.</summary>
        private sealed class ParticleState
        {
            public ParticleEffect Effect;
            public string Key;
            public string Name;
            public bool OneShot;
            public bool WasPlaying;
        }
        /// <summary>Particles currently playing per actor, used to detect when a one-shot finishes
        /// and raise <c>when particle "&lt;name&gt;" ends</c>.</summary>
        private static readonly Dictionary<object, ParticleState> ParticleStates = new Dictionary<object, ParticleState>();
        /// <summary>The camera state this bridge drives: targets, framing offsets and the running
        /// shake. One <see cref="CameraState"/> per <see cref="EventRuntime"/>, so the camera is
        /// owned by the runtime instead of by static fields on this class — two managers, or a
        /// second play session, can never inherit each other's camera.</summary>
        private static CameraState Cam => EventsManager.Instance?.Runtime?.Camera;
        /// <summary>World position of the last mouse click on bare ground — the <c>goto there</c> target.</summary>
        public static Vector3? LastClickPosition;

        /// <summary>Ground height each flying actor's <c>my Altitude</c> is measured from
        /// (Task 28 Part A). An actor that writes the altitude back to 0 lands on this Y and
        /// leaves the table, so ground actors never appear here.</summary>
        private static readonly Dictionary<Actor, float> AltitudeGrounds = new Dictionary<Actor, float>();

        /// <summary>Current and previous clip for one actor, with the virtual graphs that play them.</summary>
        private sealed class AnimState
        {
            public string Clip;          // normalized asset key, used for "is it already playing?"
            public string Name;          // name as written in the event, pushed to `when anim ... ends`
            public bool Loop;
            public bool OneShot;
            public double EndTime;
            public AnimationGraph Graph;
            public AnimationGraph PreviousGraph;
            public string PreviousClip;
            public string PreviousName;
            public bool PreviousLoop;
            public double StartTime;     // when the current clip started, for re-timing at a new speed
            public double Length;        // clip length in seconds (0 for a loop, which has no end)
            public int Play;             // play token, used to fire a percent trigger once per play
        }

        /// <summary>A clip running in the <see cref="UpperBodySlot"/> slot (Task 33 Part C). The legs
        /// are untouched by it: the slot feeds a Blend With Mask, not the whole pose.</summary>
        private sealed class UpperState
        {
            public string Clip;          // normalized asset key, so a held trigger does not restart it
            public string Name;          // as written in the event, pushed to `when anim ... ends`
            public bool OneShot;
            public double EndTime;
            public double StartTime;     // anchor for re-timing the end at a new speed
            public double Length;
            public int Play;             // play token, so a layered `reaches` fires once per play
        }

        // Fields whose declaration lives further down the old file are kept here, in their
        // original order, so the static initializer order is unchanged by the split
        // (Task 53 Part A: all static fields live in this file, and only in this file).

        /// <summary>Actors whose models are hidden by fog of war (Task 18 Part F).</summary>
        private static readonly HashSet<Actor> FogHiddenActors = new HashSet<Actor>();
        /// <summary>Each model's draw pass before fog hid it, so visibility restores it.</summary>
        private static readonly Dictionary<Actor, DrawPass> FogSavedDrawModes =
            new Dictionary<Actor, DrawPass>();

        /// <summary>How far a wanderer may drift off the baked navmesh before it is steered
        /// back. Small gaps are height/edge noise; a big one means the walk left the walkable
        /// area, where `goto` can no longer path and the enemy effectively gets lost.</summary>
        private const float WanderNavMeshLeash = 50f;

        /// <summary>Extra distance probed ahead of a wander step, so it stops before the wall.</summary>
        private const float WanderProbe = 2f;

#if FLAX_EDITOR
        /// <summary>The eye height the sight ray is drawn from. Mirrors the constant
        /// <see cref="FlaxWorld"/> casts its own sight line from, so the drawn ray ends where the
        /// physics answer comes from (chest height, not the actor's feet).</summary>
        private const float SightRayEyeHeight = 50f;

        /// <summary>Segments in a drawn ground ring; 48 is smooth at a 1200 cm sight range.</summary>
        private const int SightRingSegments = 48;

        /// <summary>How far a ground ring is lifted off the floor. The floor slab's top face sits
        /// at the same height a guard's origin does, so a ring drawn exactly on it is coplanar with
        /// the ground and disappears; 2 cm is invisible at play range and always clears the slab.</summary>
        private const float SightRingLift = 2f;
#endif

        /// <summary>The capsule each actor had before its first crouch, so toggling always comes
        /// back to the authored height. Cleared when the actor stands up.</summary>
        private static readonly Dictionary<Actor, CharacterBodySettings> StandBodies =
            new Dictionary<Actor, CharacterBodySettings>();

        /// <summary>How far each crouched actor was sunk so its feet stayed on the floor.</summary>
        private static readonly Dictionary<Actor, double> StanceSink = new Dictionary<Actor, double>();

        /// <summary>The actors a duct volume has locked into a crawl (Task_FPS Phase 9 Part A):
        /// `stand` is refused while the body is in here, and an exit stands it back up.</summary>
        private static readonly HashSet<Actor> VentLocked = new HashSet<Actor>();

        /// <summary>The actors already told that `stand` does nothing inside a duct.</summary>
        private static readonly HashSet<Actor> VentWarned = new HashSet<Actor>();

        /// <summary>Where each actor was last tick, so a sprint only pays for stamina when the
        /// body actually moved (standing still while holding Shift is free).</summary>
        private static readonly Dictionary<Actor, Vector3> SprintMarks = new Dictionary<Actor, Vector3>();

        /// <summary>One aug manager per actor that carries `my Aug_*` / `my AugEnergy` variables
        /// (Task_FPS Phase 2). Keyed by actor, cleared when the scene goes away.</summary>
        private static readonly Dictionary<Actor, AugManager> AugManagers =
            new Dictionary<Actor, AugManager>();

        /// <summary>The models an active `_Hide` aug is drawing nothing for, with the draw modes
        /// they had before, so the restore gives the scene's own look back.</summary>
        private static readonly Dictionary<Actor, List<KeyValuePair<Actor, DrawPass>>> AugHiddenModels =
            new Dictionary<Actor, List<KeyValuePair<Actor, DrawPass>>>();

        /// <summary>How wide `damage area` is when the line writes no `for radius`.</summary>
        private const double DefaultDamageAreaRadius = 150;

        /// <summary>How far above the victim's origin a damage number pops, in world units.</summary>
        private const double DamageNumberHeightOffset = 2.0;

        /// <summary>The UIControl actors the damage-number pool borrows, resolved once per name.</summary>
        private static readonly Dictionary<string, UIControl> DamageLabelControls = new Dictionary<string, UIControl>();
        private static bool warnedDamageLabels;

        /// <summary>Distance (world units) before a positional `play sound ... at` starts to fade.</summary>
        private const float SpatialMinDistance = 200;

        /// <summary>The actor a scene authors as `BacklogList`, with row labels beneath it.</summary>
        public const string BacklogListActor = "BacklogList";

        /// <summary>The row actors <c>add to backlog</c> fills: `BacklogRow1`, `BacklogRow2`, …</summary>
        public const string BacklogRowPrefix = "BacklogRow";

        /// <summary>The scene actor <c>set speaker to</c> writes (Task 35 Part B). The portrait is
        /// a different actor, so the name and the picture never share a control.</summary>
        public const string SpeakerLabelActor = "SpeakerLabel";

    }
}
