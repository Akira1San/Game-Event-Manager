using Game;

// Test doubles used by the EventManager test suite: a stand-in scene node, a plain actor
// and an actor whose ToString() looks like a real Flax actor.

class FakeControlNode
{
    public string Name;
    public List<FakeControlNode> Children = new List<FakeControlNode>();

    public FakeControlNode(string name)
    {
        Name = name;
    }
}

class FakeActor
{
    public FakeActor(string name)
    {
        Name = name;
    }

    public string Name;
    /// <summary>The scene parent, so a test can author `Row1` / `Slot1` children of a container
    /// like the bridge's row/slot lookup does (Task 34 Part C).</summary>
    public object Parent;

    public override string ToString()
    {
        return Name;
    }
}

/// <summary>Mimics Flax's Actor.ToString() shape: the real name plus type/id decoration.</summary>
class DecoratedActor
{
    public DecoratedActor(string name)
    {
        Name = name;
    }

    public string Name;

    public override string ToString()
    {
        return $"{Name} (FlaxEngine.StaticModel; {Guid.NewGuid():N})";
    }
}
