using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    /// <summary>
    /// The thin half of Task_FPS Phase 3 Part A/C. Put this on the scene's <c>Game</c> actor (one
    /// per scene) and tick <b>Stealth Aware</b> on every guard's EventSheet.
    ///
    /// Every tick it:
    /// <list type="bullet">
    /// <item>reads each registered guard's <c>my mode</c> and <c>my Zone</c> (no enemy names in
    /// C# — the registration is the contract);</item>
    /// <item>reports the player's position while any guard is <c>alarmed</c> or <c>hostile</c>, and
    /// ages that sighting into <see cref="Awareness"/>;</item>
    /// <item>writes the ordinary globals <c>LastKnownPlayerX/Y/Z</c>, <c>LastKnownPlayerAge</c>,
    /// <c>ZoneAlert</c> and one <c>ZoneAlert_&lt;Zone&gt;</c> per authored zone;</item>
    /// <item>moves the designer-assigned <see cref="Point"/> actor to the last known position, so a
    /// guard's sheet can say <c>goto LastKnown</c> (there is no coordinate form of <c>goto</c>);</item>
    /// <item>asks <see cref="StealthSystem"/> about the tagged shadow zones and writes the player's
    /// <c>my InShadow</c> and each guard's <c>my SightDistance</c> (from a base cached at the first
    /// tick — never re-read from the value it wrote).</item>
    /// </list>
    ///
    /// A guard whose EventSheet does not tick Stealth Aware keeps its typed <c>my SightDistance</c>
    /// untouched. That matters: a missing <c>my SightDistance</c> reads as infinite range in the
    /// sight poll, so silently switching a guard to a variable nobody wrote would blind the wrong
    /// way. Nothing here knows a guard's name, a zone's name or where the player starts.
    /// </summary>
    public class AwarenessRegistry : Script
    {
        [Tooltip("Actor this component moves to the last known player position. Guards `goto` it by name; leave empty and the globals are still written.")]
        public Actor Point;

        [Tooltip("Seconds a sighting stays fresh. 0 keeps it forever; the globals are written either way.")]
        public float MemorySeconds = (float)Awareness.DefaultMemorySeconds;

        [Tooltip("Tag that marks a shadow zone actor. Each zone reads its own `my ShadowRadius` (default 150).")]
        public string ShadowTag = "shadow";

        [Tooltip("What a shadow keeps of a guard's sight (0..1). 0.35 is dusk; 0 is a blackout.")]
        public float ShadowFactor = (float)StealthSystem.DefaultShadowFactor;

        [Tooltip("What a crouched player keeps of a guard's sight (0..1).")]
        public float CrouchFactor = (float)StealthSystem.DefaultCrouchFactor;

        [Tooltip("A shadow zone's radius when its actor never set `my ShadowRadius`.")]
        public float DefaultShadowRadius = (float)StealthSystem.DefaultShadowRadius;

        [Tooltip("Sight distance for a guard that authored neither `my BaseSightDistance` nor `my SightDistance`.")]
        public float DefaultSightDistance = 900f;

        private readonly Awareness _awareness = new Awareness();
        private readonly List<SheetInstance> _watchers = new List<SheetInstance>();
        private readonly Dictionary<Actor, double> _baseSight = new Dictionary<Actor, double>();

        // The names the sheets use. They are the event language's variables, not this class's
        // state — the authoritative alert state is always the guard's `my mode`.
        private const string ModeVariable = "mode";
        private const string ZoneVariable = "Zone";
        private const string InShadowVariable = "InShadow";
        private const string ShadowRadiusVariable = "ShadowRadius";
        private const string SightVariable = "SightDistance";
        private const string BaseSightVariable = "BaseSightDistance";
        private const string StanceVariable = "Stance";

        public override void OnUpdate()
        {
            EventRuntime runtime = EventsManager.Instance?.Runtime;
            if (runtime == null || Actor == null || Actor.Scene == null || !Actor.IsActive)
                return;
            EventVariables variables = runtime.Variables;
            double now = Time.GameTime;

            CollectWatchers(runtime, variables);
            if (_watchers.Count == 0)
                return;

            _awareness.ClearZones();
            bool hunting = false;
            foreach (SheetInstance sheet in _watchers)
            {
                int rank = Awareness.RankOf(TextOf(variables, sheet.Actor, ModeVariable));
                if (rank >= Awareness.AlarmedRank)
                    hunting = true;
                string zone = TextOf(variables, sheet.Actor, ZoneVariable);
                if (zone.Length > 0)
                    _awareness.RaiseZone(zone, rank);
            }

            Actor player = runtime.NearestPlayer(null) as Actor;
            bool playerAlive = player != null && player.Scene != null && player.IsActive;
            if (hunting && playerAlive)
                _awareness.ReportSighting(player.Position.X, player.Position.Y, player.Position.Z, now);
            _awareness.Tick(now, MemorySeconds);

            WriteGlobals(variables);
            if (Point != null && Point.Scene != null && _awareness.HasSighting)
                Point.Position = new Vector3((float)_awareness.X, (float)_awareness.Y, (float)_awareness.Z);

            bool inShadow = ApplyShadow(runtime, variables, playerAlive ? player : null);
            bool crouched = playerAlive &&
                            string.Equals(TextOf(variables, player, StanceVariable), "crouch",
                                StringComparison.OrdinalIgnoreCase);
            foreach (SheetInstance sheet in _watchers)
            {
                Actor guard = sheet.Actor as Actor;
                if (guard == null || !_baseSight.TryGetValue(guard, out double baseSight))
                    continue;
                double sight = StealthSystem.SightRadius(baseSight, inShadow, crouched,
                    ShadowFactor, CrouchFactor);
                variables.SetLocal(guard, SightVariable, ValueBox.OfNumber(sight));
            }
        }

        /// <summary>
        /// The sheets that opted in, with their sight base cached once. Caching on the first sight
        /// of a guard is what keeps the written, narrowed value from becoming next tick's base (a
        /// shadow would otherwise shrink the radius every frame to zero).
        /// </summary>
        private void CollectWatchers(EventRuntime runtime, EventVariables variables)
        {
            _watchers.Clear();
            foreach (SheetInstance sheet in runtime.Sheets)
            {
                if (!sheet.StealthAware)
                    continue;
                Actor guard = sheet.Actor as Actor;
                if (guard == null || guard.Scene == null || !guard.IsActive)
                    continue;
                _watchers.Add(sheet);
                if (_baseSight.ContainsKey(guard))
                    continue;
                double baseSight = DefaultSightDistance;
                if (variables.HasLocal(guard, BaseSightVariable))
                    baseSight = variables.GetLocal(guard, BaseSightVariable).AsNumber();
                else if (variables.HasLocal(guard, SightVariable))
                    baseSight = variables.GetLocal(guard, SightVariable).AsNumber();
                if (!(baseSight > 0))
                    baseSight = DefaultSightDistance;
                _baseSight[guard] = baseSight;
            }
        }

        /// <summary>Writes the LKP, its age and the zone levels as ordinary globals.</summary>
        private void WriteGlobals(EventVariables variables)
        {
            variables.SetGlobal(Awareness.PositionXVariable, ValueBox.OfNumber(_awareness.X));
            variables.SetGlobal(Awareness.PositionYVariable, ValueBox.OfNumber(_awareness.Y));
            variables.SetGlobal(Awareness.PositionZVariable, ValueBox.OfNumber(_awareness.Z));
            variables.SetGlobal(Awareness.AgeVariable, ValueBox.OfNumber(_awareness.Age));
            int highest = Awareness.DownRank;
            foreach (string zone in _awareness.Zones)
            {
                int level = _awareness.ZoneLevel(zone);
                variables.SetGlobal(Awareness.ZonePrefix + zone, ValueBox.OfNumber(level));
                if (level > highest)
                    highest = level;
            }
            variables.SetGlobal(Awareness.ZoneAlertVariable, ValueBox.OfNumber(highest));
        }

        /// <summary>
        /// Marks the player in shadow and returns the answer. The zones are tagged actors; each
        /// reads its own <c>my ShadowRadius</c>, and the union is a plain OR over
        /// <see cref="StealthSystem.InShadow"/> — two overlapping zones are still one shadow.
        /// </summary>
        private bool ApplyShadow(EventRuntime runtime, EventVariables variables, Actor player)
        {
            if (player == null)
                return false;
            bool inShadow = false;
            IReadOnlyList<object> zones = runtime.World == null ? null : runtime.World.ActorsWithTag(ShadowTag);
            if (zones != null)
            {
                for (int i = 0; i < zones.Count && !inShadow; i++)
                {
                    Actor zone = zones[i] as Actor;
                    if (zone == null || zone.Scene == null || !zone.IsActive)
                        continue;
                    double radius = DefaultShadowRadius;
                    if (variables.HasLocal(zone, ShadowRadiusVariable))
                        radius = variables.GetLocal(zone, ShadowRadiusVariable).AsNumber();
                    Vector3 at = player.Position;
                    Vector3 centre = zone.Position;
                    inShadow = StealthSystem.InShadow(at.X, at.Z, centre.X, centre.Z, radius);
                }
            }
            variables.SetLocal(player, InShadowVariable, ValueBox.OfNumber(inShadow ? 1 : 0));
            return inShadow;
        }

        /// <summary>A per-actor text variable, or "" when the sheet has not written it yet.</summary>
        private static string TextOf(EventVariables variables, object actor, string name)
        {
            if (actor == null || variables == null || !variables.HasLocal(actor, name))
                return "";
            return variables.GetLocal(actor, name).AsText();
        }
    }
}
