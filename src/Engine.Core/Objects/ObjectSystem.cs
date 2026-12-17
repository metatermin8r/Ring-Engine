using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// The closed set of object types (Law 4). The rest of the list in the
/// constitution joins as each is built; anything beyond it needs an amendment.
/// </summary>
public enum ObjectType
{
    None,
    Scenery,
    Crate,
}

/// <summary>One live object. What never changes about it stays in its tag (Law 1).</summary>
public struct ObjectData
{
    public ObjectType Type;

    /// <summary>Which tag it was made from: an index into <see cref="Level.Definitions"/>.</summary>
    public int Definition;

    /// <summary>Which placement in the level it came from, or -1. An index into <see cref="Level.Placements"/>.</summary>
    public int Placement;

    public Vector3 Position;
    public Quaternion Rotation;
}

/// <summary>The only thing that creates and removes objects (Law 5).</summary>
public sealed class ObjectSystem
{
    private readonly World _world;

    internal ObjectSystem(World world) => _world = world;

    public int Count => Pool.Count;

    private DatumPool<ObjectData> Pool => _world.State.Objects;

    /// <summary>Creates an object. Returns none, and says so, if there is no room left.</summary>
    /// <param name="definition">An index into <see cref="Level.Definitions"/>.</param>
    public DatumHandle Create(int definition, Vector3 position, Quaternion rotation) =>
        Create(definition, -1, position, rotation);

    /// <summary>Creates the object a placement describes. Returns the existing one if it is already there.</summary>
    public DatumHandle CreatePlaced(int placement)
    {
        DatumHandle existing = FindPlaced(placement);
        if (!existing.IsNone)
        {
            return existing;
        }

        Placement source = _world.Level.Placements[placement];
        return Create(source.Definition, placement, source.Position, source.Rotation);
    }

    /// <summary>Removes an object. Returns false if it was already gone.</summary>
    public bool Destroy(DatumHandle handle) => Pool.Free(handle);

    public bool Exists(DatumHandle handle) => Pool.Contains(handle);

    /// <summary>The object's current state. Stale handles stop a debug build, so check <see cref="Exists"/> if unsure.</summary>
    public ObjectData Get(DatumHandle handle) => Pool.Get(handle);

    /// <summary>The tag an object was made from.</summary>
    public Tag GetDefinition(DatumHandle handle) => _world.Level.Definitions[Pool.Get(handle).Definition].Tag;

    public void SetTransform(DatumHandle handle, Vector3 position, Quaternion rotation)
    {
        ref ObjectData data = ref Pool.Get(handle);
        data.Position = position;
        data.Rotation = rotation;
    }

    /// <summary>The live object made from a placement, or none.</summary>
    public DatumHandle FindPlaced(int placement)
    {
        foreach (DatumHandle handle in this)
        {
            if (Pool.Get(handle).Placement == placement)
            {
                return handle;
            }
        }

        return DatumHandle.None;
    }

    /// <summary>Goes through every object in slot order, which is always the same.</summary>
    public Enumerator GetEnumerator() => new(Pool);

    /// <summary>Creates everything placed in the level, in order.</summary>
    internal void CreateLevel()
    {
        for (int i = 0; i < _world.Level.Placements.Length; i++)
        {
            Placement source = _world.Level.Placements[i];
            if (Create(source.Definition, i, source.Position, source.Rotation).IsNone)
            {
                return;
            }
        }
    }

    /// <summary>Brings live objects in line with an edited level. The world has already switched to it.</summary>
    /// <param name="old">The level as it was.</param>
    /// <param name="placements">What each old placement became, or -1 if it was removed.</param>
    internal void ApplyEdit(Level old, int[] placements)
    {
        Level next = _world.Level;
        foreach (DatumHandle handle in this)
        {
            ref ObjectData data = ref Pool.Get(handle);
            int placement = data.Placement < 0 ? -1 : placements[data.Placement];
            int definition = placement < 0
                ? next.Definitions.IndexOf(old.Definitions[data.Definition])
                : next.Placements[placement].Definition;
            if (definition < 0 || (placement < 0 && data.Placement >= 0))
            {
                Destroy(handle);
                continue;
            }

            if (placement >= 0)
            {
                // Only jump if its place was edited. It may have moved since the level started.
                Placement before = old.Placements[data.Placement];
                Placement after = next.Placements[placement];
                if (before.Position != after.Position || before.Rotation != after.Rotation)
                {
                    data.Position = after.Position;
                    data.Rotation = after.Rotation;
                }
            }

            data.Placement = placement;
            data.Definition = definition;
        }

        foreach (int added in Enumerable.Range(0, next.Placements.Length).Except(placements))
        {
            CreatePlaced(added);
        }
    }

    private DatumHandle Create(int definition, int placement, Vector3 position, Quaternion rotation)
    {
        DatumHandle handle = Pool.Allocate(new ObjectData
        {
            Type = _world.Level.Definitions[definition].Tag switch
            {
                SceneryTag => ObjectType.Scenery,
                CrateTag => ObjectType.Crate,
                Tag other => throw new ArgumentException($"A {other.GetType().Name} cannot be an object.", nameof(definition)),
            },
            Definition = definition,
            Placement = placement,
            Position = position,
            Rotation = rotation,
        });
        if (handle.IsNone)
        {
            _world.Output.Print("There is no room for another object, so it was not created.");
        }

        return handle;
    }

    public struct Enumerator
    {
        private readonly DatumPool<ObjectData> _pool;
        private int _index;

        internal Enumerator(DatumPool<ObjectData> pool) => _pool = pool;

        public DatumHandle Current { get; private set; }

        public bool MoveNext()
        {
            while (_index < _pool.Capacity)
            {
                Current = _pool.HandleAt(_index++);
                if (!Current.IsNone)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
