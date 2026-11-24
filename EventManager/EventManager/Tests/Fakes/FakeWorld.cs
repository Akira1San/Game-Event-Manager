using Game;

// The in-memory IEventWorld the suite drives the runtime with.

class FakeWorld : IEventWorld
{
    private readonly HashSet<string> held = new HashSet<string>();
    private readonly Dictionary<(object, object), double> distances = new Dictionary<(object, object), double>();
    private readonly HashSet<(object, string)> tags = new HashSet<(object, string)>();
    private readonly HashSet<object> hidden = new HashSet<object>();
    private readonly HashSet<object> moving = new HashSet<object>();
    private readonly List<object> actors = new List<object>();
    private readonly HashSet<(object, object)> touching = new HashSet<(object, object)>();
    private readonly HashSet<object> hovered = new HashSet<object>();
    private readonly HashSet<object> buttonPressed = new HashSet<object>();
    private readonly HashSet<object> buttonDisabled = new HashSet<object>();
    private readonly Dictionary<object, double> progress = new Dictionary<object, double>();
    private readonly Dictionary<object, double> sliders = new Dictionary<object, double>();
    private readonly Dictionary<object, string> materials = new Dictionary<object, string>();
    private readonly HashSet<object> focused = new HashSet<object>();
    private readonly Dictionary<object, string> texts = new Dictionary<object, string>();

    public void SetHeld(string key, bool on)
    {
        if (on)
            held.Add(key);
        else
            held.Remove(key);
    }

    public void SetDistance(object a, object b, double d)
    {
        distances[(a, b)] = d;
    }

    public void SetTag(object target, string tag)
    {
        tags.Add((target, tag));
    }

    /// <summary>Mimics the bridge hiding an actor: <see cref="Actors"/> stops seeing it, while
    /// <see cref="ActorsWithTag"/> still does, which is what `show group` needs.</summary>
    public void SetHidden(object actor, bool on)
    {
        if (on)
            hidden.Add(actor);
        else
            hidden.Remove(actor);
    }

    public void AddActor(object actor)
    {
        if (!actors.Contains(actor))
            actors.Add(actor);
    }

    public void SetTouching(object a, object b, bool on)
    {
        if (on)
            touching.Add((a, b));
        else
            touching.Remove((a, b));
    }

    public void SetMaterial(object actor, string material)
    {
        materials[actor] = material;
    }

    public void SetHovered(object actor, bool on)
    {
        if (on)
            hovered.Add(actor);
        else
            hovered.Remove(actor);
    }

    public void SetButtonPressed(object actor, bool on)
    {
        if (on)
            buttonPressed.Add(actor);
        else
            buttonPressed.Remove(actor);
    }

    public void SetButtonDisabled(object actor, bool on)
    {
        if (on)
            buttonDisabled.Add(actor);
        else
            buttonDisabled.Remove(actor);
    }

    public void SetProgress(object actor, double value)
    {
        progress[actor] = value;
    }

    public void SetSlider(object actor, double value)
    {
        sliders[actor] = value;
    }

    public void SetFocused(object actor, bool on)
    {
        if (on)
            focused.Add(actor);
        else
            focused.Remove(actor);
    }

    public void SetText(object actor, string text)
    {
        texts[actor] = text;
    }

    public void SetMoving(object actor, bool on)
    {
        if (on)
            moving.Add(actor);
        else
            moving.Remove(actor);
    }

    private readonly Dictionary<object, (double X, double Z)> positions = new Dictionary<object, (double X, double Z)>();
    private readonly HashSet<(object, double, double)> blockedPoints = new HashSet<(object, double, double)>();
    private readonly Dictionary<object, double> heights = new Dictionary<object, double>();

    /// <summary>Puts an actor at a height, which is what `me is above <thing> by <n>` reads.</summary>
    public void SetHeight(object actor, double y)
    {
        heights[actor] = y;
    }

    public double Height(object actor)
    {
        return heights.TryGetValue(actor, out double y) ? y : 0.0;
    }

    /// <summary>Places an actor on the ground plane, so point distances (sound positions) work.</summary>
    public void SetPosition(object actor, double x, double z)
    {
        positions[actor] = (x, z);
    }

    /// <summary>Blocks (a wall) the straight line from an actor to a world point.</summary>
    public void SetPointBlocked(object from, double x, double z, bool on)
    {
        if (on)
            blockedPoints.Add((from, x, z));
        else
            blockedPoints.Remove((from, x, z));
    }

    public bool IsKeyHeld(string key)
    {
        return held.Contains(key);
    }

    /// <summary>"pad button" pairs held on the fake gamepads (player 1 → pad 0).</summary>
    private readonly HashSet<string> gamepad = new HashSet<string>();

    public void SetGamepadButton(int pad, string button, bool on)
    {
        if (on)
            gamepad.Add(pad + " " + button);
        else
            gamepad.Remove(pad + " " + button);
    }

    public bool IsGamepadButtonHeld(int pad, string button)
    {
        return gamepad.Contains(pad + " " + button);
    }

    public double Distance(object from, object to)
    {
        if (distances.TryGetValue((from, to), out double direct))
            return direct;
        if (distances.TryGetValue((to, from), out double reverse))
            return reverse;
        return 100000;
    }

    // The fake stores one scalar per pair, so 2D and 3D distances are the same here.
    // Ground-plane triggers (near/arrives) call Distance2D; tests still drive it via SetDistance.
    public double Distance2D(object from, object to)
    {
        return Distance(from, to);
    }

    public bool HasTag(object target, string tag)
    {
        return tags.Contains((target, tag));
    }

    public string NameOf(object actor)
    {
        if (actor is FakeActor fake)
            return fake.Name;
        if (actor is DecoratedActor decorated)
            return decorated.Name;
        return actor == null ? "" : actor.ToString();
    }

    public bool IsTouching(object a, object b)
    {
        return touching.Contains((a, b)) || touching.Contains((b, a));
    }

    public string MaterialOf(object actor)
    {
        return materials.TryGetValue(actor, out string m) ? m : "";
    }

    public bool IsHovered(object actor)
    {
        return hovered.Contains(actor);
    }

    public bool IsButtonPressed(object actor)
    {
        return buttonPressed.Contains(actor);
    }

    public bool IsButtonDisabled(object actor)
    {
        return buttonDisabled.Contains(actor);
    }

    public bool IsFocused(object actor)
    {
        return focused.Contains(actor);
    }

    public string TextOf(object actor)
    {
        return texts.TryGetValue(actor, out string text) ? text : "";
    }

    public double ProgressOf(object actor)
    {
        double v = progress.TryGetValue(actor, out var raw) ? raw : 0;
        return v > 1 ? v / 100.0 : v; // 0-100 input normalizes to 0-1, matching the Flax bar
    }

    public double SliderOf(object actor)
    {
        double v = sliders.TryGetValue(actor, out var raw) ? raw : 0;
        return v <= 1 ? v * 100.0 : v; // 0-1 input normalizes to 0-100, matching the Flax slider
    }

    public bool IsMoving(object actor)
    {
        return moving.Contains(actor);
    }

    private readonly HashSet<object> grounded = new HashSet<object>();

    public bool IsOnGround(object actor)
    {
        return grounded.Contains(actor);
    }

    /// <summary>Sets the ground answer behind `me is on ground` / `me is airborne`.</summary>
    public void SetGrounded(object actor, bool on)
    {
        if (on)
            grounded.Add(actor);
        else
            grounded.Remove(actor);
    }

    private readonly HashSet<object> climbing = new HashSet<object>();

    public bool IsClimbing(object actor)
    {
        return climbing.Contains(actor);
    }

    /// <summary>Sets the ladder answer behind `me is climbing`.</summary>
    public void SetClimbing(object actor, bool on)
    {
        if (on)
            climbing.Add(actor);
        else
            climbing.Remove(actor);
    }

    private readonly HashSet<object> touchingWall = new HashSet<object>();

    public bool IsTouchingWall(object actor)
    {
        return touchingWall.Contains(actor);
    }

    /// <summary>Sets the wall answer behind `me is touching wall`.</summary>
    public void SetTouchingWall(object actor, bool on)
    {
        if (on)
            touchingWall.Add(actor);
        else
            touchingWall.Remove(actor);
    }

    private readonly HashSet<(object, string)> playingParticles = new HashSet<(object, string)>();

    public void SetParticlePlaying(object actor, string name, bool on)
    {
        if (on)
            playingParticles.Add((actor, name));
        else
            playingParticles.Remove((actor, name));
    }

    public bool IsParticlePlaying(object actor, string name)
    {
        return playingParticles.Contains((actor, name));
    }

    public object FindActor(string name)
    {
        foreach (var actor in actors)
            if (NameOf(actor) == name)
                return actor;
        return null;
    }

    public IReadOnlyList<object> Actors()
    {
        var active = new List<object>();
        foreach (object actor in actors)
            if (!hidden.Contains(actor))
                active.Add(actor);
        return active;
    }

    public IReadOnlyList<object> ActorsWithTag(string tag)
    {
        var found = new List<object>();
        foreach (object actor in actors)
            if (tags.Contains((actor, tag)))
                found.Add(actor);
        return found;
    }

    public bool IsDescendantOf(object child, object root)
    {
        return ReferenceEquals(child, root);
    }

    public object ParentOf(object actor)
    {
        return (actor as FakeActor)?.Parent;
    }

    private readonly Dictionary<(object, string), (double Progress, int Play)> animProgress =
        new Dictionary<(object, string), (double Progress, int Play)>();

    /// <summary>Sets the answer behind `when anim "<clip>" reaches <n>%` (Task 33 Part B).</summary>
    public void SetAnimProgress(object actor, string clip, double progress, int play)
    {
        animProgress[(actor, clip.ToLowerInvariant())] = (progress, play);
    }

    public bool TryGetAnimProgress(object actor, string clip, out double progress, out int play)
    {
        if (animProgress.TryGetValue((actor, clip.ToLowerInvariant()), out var state))
        {
            progress = state.Progress;
            play = state.Play;
            return true;
        }
        progress = 0;
        play = 0;
        return false;
    }

    // Task 18 Part H: the RTS queries are answered by the runtime in these tests, not by the
    // fake world, so the world keeps the same empty defaults as DefaultEventWorld.
    public IReadOnlyList<object> GetSelection() => Array.Empty<object>();
    public int GetSelectedCount() => 0;
    public double GetResource(string name) => 0;
    public bool IsRevealed(object actor, int playerId) => false;
    public void RevealArea(int playerId, double x, double z, double radius) { }
    public void HideArea(int playerId, double x, double z, double radius) { }
    public double GetBuildProgress(object building) => 0;
    public IReadOnlyList<string> GetOrderQueue(object unit) => Array.Empty<string>();

    /// <summary>Blocks (walls) or unblocks the straight line between two actors, both directions.</summary>
    public void SetBlocking(object a, object b, bool on)
    {
        if (on)
            blocking.Add((a, b));
        else
            blocking.Remove((a, b));
    }

    public bool HasLineOfSight(object from, object to)
    {
        return !blocking.Contains((from, to)) && !blocking.Contains((to, from));
    }

    /// <summary>An actor with no recorded position is infinitely far away, so it hears nothing.</summary>
    public double DistanceToPoint(object from, double x, double z)
    {
        if (!positions.TryGetValue(from, out var spot))
            return double.MaxValue;
        double dx = spot.X - x;
        double dz = spot.Z - z;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    public bool HasLineOfSightToPoint(object from, double x, double z)
    {
        return !blockedPoints.Contains((from, x, z));
    }

    private readonly HashSet<(object, object)> blocking = new HashSet<(object, object)>();
}
