using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Editor;

/// <summary>
/// What is hidden while a level is edited, to see and click past it. Nothing here is saved, and the level
/// runs just the same, with everything in it.
/// </summary>
/// <remarks>
/// A placement is known by its number, and the numbers move up when one before it is deleted. So this also
/// remembers which element of the scenario each one is, and finds it again whenever the scenario changes.
/// </remarks>
public sealed class HiddenThings(LevelEditor editor)
{
    private readonly HiddenSet _inView = new();
    private Dictionary<PlacedObject, TagStruct> _hidden = [];

    /// <summary>Every element that could be hidden, as the scenario was when it was last looked at.</summary>
    private HashSet<TagStruct> _known = new(ReferenceEqualityComparer.Instance);
    private Tag? _scenario;

    public int Count
    {
        get
        {
            Follow();
            return _hidden.Count;
        }
    }

    /// <summary>True if it is hidden. Both ends of a jump are one thing.</summary>
    public bool Contains(PlacedObject placed)
    {
        Follow();
        return _hidden.ContainsKey(placed with { Part = 0 });
    }

    public void Set(IEnumerable<PlacedObject> things, bool isHidden)
    {
        Follow();
        foreach (PlacedObject thing in things)
        {
            PlacedObject whole = thing with { Part = 0 };
            if (!isHidden)
            {
                _hidden.Remove(whole);
            }
            else if (editor.GetElement(whole) is TagStruct element)
            {
                _hidden[whole] = element;
            }
        }
    }

    public void Clear() => _hidden.Clear();

    /// <summary>What to leave out of the picture and pass through when clicking, or null if nothing is hidden. Good until the next call.</summary>
    public HiddenSet? FindInView()
    {
        Follow();
        if (_hidden.Count == 0)
        {
            return null;
        }

        _inView.Clear();
        foreach (PlacedObject placed in _hidden.Keys)
        {
            if (placed.Block == LevelEditor.DecalBlock)
            {
                _inView.Decals.Add(placed.Index);
            }
            else if (placed.Block == LevelEditor.FogBlock)
            {
                _inView.FogPlanes.Add(placed.Index);
            }
        }

        World world = editor.World;
        foreach (DatumHandle handle in world.Objects)
        {
            if (editor.FindPlaced(handle) is PlacedObject placed && _hidden.ContainsKey(placed))
            {
                _inView.Objects.Add(handle);
            }
        }

        // Whatever somebody hidden is carrying goes with them.
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            if (data.Type == ObjectType.Weapon && _inView.Objects.Contains(world.State.Weapons.Get(data.Details).Owner))
            {
                _inView.Objects.Add(handle);
            }
        }

        return _inView;
    }

    /// <summary>Finds everything hidden again if the scenario has changed.</summary>
    private void Follow()
    {
        if (ReferenceEquals(_scenario, editor.Document.Slot.Tag))
        {
            return;
        }

        _scenario = editor.Document.Slot.Tag;
        var places = new Dictionary<TagStruct, PlacedObject>(ReferenceEqualityComparer.Instance);
        foreach ((PlacedObject placed, _, _) in editor.ListObjects())
        {
            if (placed.Part == 0 && editor.GetElement(placed) is TagStruct element)
            {
                places[element] = placed;
            }
        }

        var found = new Dictionary<PlacedObject, TagStruct>();
        foreach ((PlacedObject before, TagStruct element) in _hidden)
        {
            if (places.TryGetValue(element, out PlacedObject now))
            {
                found[now] = element;
            }
            else if (editor.GetElement(before) is TagStruct changed && !_known.Contains(changed))
            {
                // Something new is in its place, so it was moved or edited. If it had been deleted, this would be its neighbor.
                found[before] = changed;
            }
        }

        _hidden = found;
        _known = new HashSet<TagStruct>(places.Keys, ReferenceEqualityComparer.Instance);
    }
}
