using Game;
using System.Text;
using System.Text.Json;

// The drag rectangle and selection boxes as authored scene content.
partial class Program
{
    static void RunMarqueeTests()
    {
// ------------------------------------------------------------------
// RTS Task 32 Part A: the drag rectangle is authored content
// ------------------------------------------------------------------
// The Marquee actor is written into the scene by hand, so a typo in the control type, a
// missing entry or an active one would only show up as a play-check that draws nothing.
// These checks read the scene the way the engine will: the actor exists, it is parented to
// the canvas, its control type is the script control, it is authored inactive, and it comes
// before the card's buttons so the rectangle draws underneath them.
{
    string sceneFile = FindUpward(Path.Combine("Content", "scenes", "RTS_Test_0.scene"));
    string canvasId = null;
    string marqueeId = null;
    string marqueeParent = null;
    string marqueeControl = null;
    bool marqueeInactive = false;
    bool parsed = true;
    int marqueeOrder = -1;
    int firstButtonOrder = -1;
    int actorOrder = 0;
    try
    {
        using var scene = JsonDocument.Parse(File.ReadAllText(sceneFile));
        foreach (var actor in scene.RootElement.GetProperty("Data").EnumerateArray())
        {
            string name = actor.TryGetProperty("Name", out var nameValue) ? nameValue.GetString() : null;
            string id = actor.TryGetProperty("ID", out var idValue) ? idValue.GetString() : null;
            string control = actor.TryGetProperty("Control", out var controlValue) ? controlValue.GetString() : null;
            if (name == "ui canvas")
                canvasId = id;
            if (name == "Marquee")
            {
                marqueeId = id;
                marqueeOrder = actorOrder;
                marqueeParent = actor.TryGetProperty("ParentID", out var parentValue) ? parentValue.GetString() : null;
                marqueeControl = control;
                marqueeInactive = actor.TryGetProperty("IsActive", out var activeValue) && !activeValue.GetBoolean();
            }
            if (control == "FlaxEngine.GUI.Button" && firstButtonOrder < 0)
                firstButtonOrder = actorOrder;
            actorOrder++;
        }
    }
    catch (Exception e) when (e is JsonException or IOException or KeyNotFoundException or InvalidOperationException)
    {
        parsed = false;
        Console.WriteLine($"FAIL  RTS_Test_0.scene did not read as a scene -> {e.Message}");
    }

    Check(parsed && canvasId != null && marqueeId != null,
        "the RTS test scene parses and authors a Marquee actor");
    Check(marqueeParent == canvasId && marqueeControl == "Game.MarqueePanel" && marqueeInactive,
        "the Marquee is an inactive Game.MarqueePanel under the ui canvas");
    Check(marqueeOrder >= 0 && firstButtonOrder >= 0 && marqueeOrder < firstButtonOrder,
        "the Marquee is created before the command card, so the drag rectangle draws under it");
}

// ------------------------------------------------------------------
// RTS Task 32 Part B: one box per selected actor
// ------------------------------------------------------------------

BoxSelectCandidate BoxCandidate(double x, double y, bool building = false,
    bool hasBounds = false, BoxScreenRect bounds = default, bool selectable = true,
    bool friendly = true, bool onScreen = true)
{
    return new BoxSelectCandidate
    {
        Actor = new object(),
        X = x,
        Y = y,
        Building = building,
        HasBounds = hasBounds,
        Bounds = bounds,
        Selectable = selectable,
        Friendly = friendly,
        OnScreen = onScreen,
    };
}

{
    var unitBoxes = SelectionBoxes.Boxes(new[] { BoxCandidate(400, 300) }, 1920, 1080);
    double half = SelectionBoxes.MinimumSize / 2;
    Check(unitBoxes.Count == 1 && unitBoxes[0].Width == SelectionBoxes.MinimumSize &&
          unitBoxes[0].MinX == 400 - half && unitBoxes[0].MaxY == 300 + half,
        "a unit's box is the minimum size, centred on its projected centre");

    var building = BoxCandidate(150, 140, building: true, hasBounds: true,
        bounds: BoxScreenRect.FromCorners(100, 100, 200, 180));
    var buildingBoxes = SelectionBoxes.Boxes(new[] { building }, 1920, 1080);
    Check(buildingBoxes.Count == 1 &&
          buildingBoxes[0].MinX == 100 - SelectionBoxes.Margin &&
          buildingBoxes[0].MaxX == 200 + SelectionBoxes.Margin &&
          buildingBoxes[0].MinY == 100 - SelectionBoxes.Margin &&
          buildingBoxes[0].MaxY == 180 + SelectionBoxes.Margin,
        "a building's box is its whole projected bounds plus the margin");

    var smallBuilding = BoxCandidate(101, 101, building: true, hasBounds: true,
        bounds: BoxScreenRect.FromCorners(100, 100, 102, 102));
    var smallBoxes = SelectionBoxes.Boxes(new[] { smallBuilding }, 1920, 1080);
    Check(smallBoxes.Count == 1 && smallBoxes[0].Width == SelectionBoxes.MinimumSize &&
          smallBoxes[0].MinX == 101 - half,
        "a tiny building is grown to the minimum around its own centre");

    var measuredUnit = BoxCandidate(400, 300, hasBounds: true,
        bounds: BoxScreenRect.FromCorners(380, 280, 420, 320));
    Check(SelectionBoxes.Boxes(new[] { measuredUnit }, 1920, 1080)[0].Width ==
          SelectionBoxes.MinimumSize,
        "a unit is boxed by its centre even when bounds were measured");

    Check(SelectionBoxes.Boxes(new[] { BoxCandidate(400, 300, onScreen: false) }, 1920, 1080).Count == 0 &&
          SelectionBoxes.Boxes(new[] { BoxCandidate(400, 300, selectable: false) }, 1920, 1080).Count == 0 &&
          SelectionBoxes.Boxes(new[] { BoxCandidate(400, 300, friendly: false) }, 1920, 1080).Count == 0,
        "an off-screen, unselectable or non-friendly actor gets no box");

    var edgeBoxes = SelectionBoxes.Boxes(new[] { BoxCandidate(5, 5) }, 1920, 1080);
    Check(edgeBoxes.Count == 1 && edgeBoxes[0].MinX == 0 && edgeBoxes[0].MinY == 0,
        "a box at the screen edge is clamped into the viewport");

    var hugeBoxes = SelectionBoxes.Boxes(new[]
    {
        BoxCandidate(0, 0, building: true, hasBounds: true,
            bounds: BoxScreenRect.FromCorners(-500, -500, 5000, 5000)),
    }, 800, 600);
    Check(hugeBoxes.Count == 1 && hugeBoxes[0].MinX == 0 && hugeBoxes[0].MaxX == 800 &&
          hugeBoxes[0].MinY == 0 && hugeBoxes[0].MaxY == 600,
        "a box larger than the viewport clamps to the whole viewport");

    var ordered = SelectionBoxes.Boxes(new[]
    {
        BoxCandidate(700, 300), BoxCandidate(100, 300), BoxCandidate(400, 300),
    }, 1920, 1080);
    Check(ordered.Count == 3 && ordered[0].MinX == 700 - half && ordered[1].MinX == 100 - half &&
          ordered[2].MinX == 400 - half,
        "the boxes follow the candidate order, so two runs match");

    Check(SelectionBoxes.Boxes(Array.Empty<BoxSelectCandidate>(), 1920, 1080).Count == 0 &&
          SelectionBoxes.Boxes(new[] { BoxCandidate(400, 300) }, 0, 1080).Count == 0,
        "no candidates, or a viewport with no size, yields no boxes");
}

// ------------------------------------------------------------------
// RTS Task 32 Part D: the test scene shows selection with boxes only
// ------------------------------------------------------------------
// Part D chose the screen-space boxes over a ground ring: Content has no ring mesh and no
// unlit/transparent material (every material is a binary asset), so the only ring a hand edit
// could author is an opaque default-material tile. The scene must therefore author no
// SelectionRing at all - a selected unit would otherwise get two looks at once - and must still
// author the SelectionBox panel that is the one look it uses.
{
    string sceneFile = FindUpward(Path.Combine("Content", "scenes", "RTS_Test_0.scene"));
    int rings = 0;
    string canvasId = null;
    string boxParent = null;
    string boxControl = null;
    bool boxInactive = false;
    bool parsed = true;
    try
    {
        using var scene = JsonDocument.Parse(File.ReadAllText(sceneFile));
        foreach (var actor in scene.RootElement.GetProperty("Data").EnumerateArray())
        {
            string name = actor.TryGetProperty("Name", out var nameValue) ? nameValue.GetString() : null;
            if (name == "SelectionRing")
                rings++;
            if (name == "ui canvas")
                canvasId = actor.TryGetProperty("ID", out var idValue) ? idValue.GetString() : null;
            if (name == "SelectionBox")
            {
                boxParent = actor.TryGetProperty("ParentID", out var parentValue) ? parentValue.GetString() : null;
                boxControl = actor.TryGetProperty("Control", out var controlValue) ? controlValue.GetString() : null;
                boxInactive = actor.TryGetProperty("IsActive", out var activeValue) && !activeValue.GetBoolean();
            }
        }
    }
    catch (Exception e) when (e is JsonException or IOException or KeyNotFoundException or InvalidOperationException)
    {
        parsed = false;
        Console.WriteLine($"FAIL  RTS_Test_0.scene did not read as a scene -> {e.Message}");
    }

    Check(parsed && rings == 0,
        "the RTS test scene authors no SelectionRing, so a unit is shown by its box alone");

    Check(canvasId != null && boxParent == canvasId && boxControl == "Game.SelectionBoxPanel" && boxInactive,
        "the SelectionBox panel is still the scene's one selection look, under the ui canvas");
}
    }
}
