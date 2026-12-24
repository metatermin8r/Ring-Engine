using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>The only thing that creates and removes objects (Law 5).</summary>
public sealed class ObjectSystem
{
    private readonly World _world;

    internal ObjectSystem(World world) => _world = world;

    public int Count => Pool.Count;

    private DatumPool<ObjectData> Pool => _world.State.Objects;

    /// <summary>Creates an object. Returns none if there is no room left.</summary>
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

    /// <summary>Creates what a placement describes once more, whether or not the last one is still there. Returns none if there is no room.</summary>
    internal DatumHandle CreateAnother(int placement)
    {
        Placement source = _world.Level.Placements[placement];
        return Create(source.Definition, placement, source.Position, source.Rotation);
    }

    /// <summary>Removes an object, and anything it is carrying. Returns false if it was already gone.</summary>
    public bool Destroy(DatumHandle handle)
    {
        if (!Pool.Contains(handle))
        {
            return false;
        }

        // Its body has to go first, while the object can still say what it was.
        _world.Physics.Remove(handle);
        ObjectData data = Pool.Get(handle);
        switch (data.Type)
        {
            case ObjectType.Biped:
                BipedData biped = _world.State.Bipeds.Get(data.Details);
                _world.State.Bipeds.Free(data.Details);
                _world.State.Walks.Items[data.Details.Index] = default;
                _world.State.Actors.Items[data.Details.Index] = default;
                Destroy(biped.Weapon);
                Destroy(biped.SpareWeapon);
                break;
            case ObjectType.Weapon:
                _world.State.Weapons.Free(data.Details);
                break;
            case ObjectType.Projectile:
                _world.State.Projectiles.Free(data.Details);
                break;
            case ObjectType.EffectInstance:
                _world.State.Effects.Free(data.Details);
                break;
            case ObjectType.DeviceMachine:
                _world.State.Devices.Free(data.Details);
                break;
            case ObjectType.Vehicle:
                _world.Vehicles.Empty(handle);
                DatumHandle mounted = _world.State.Vehicles.Get(data.Details).Weapon;
                _world.State.Vehicles.Free(data.Details);
                Destroy(mounted);
                break;
        }

        return Pool.Free(handle);
    }

    public bool Exists(DatumHandle handle) => Pool.Contains(handle);

    /// <summary>The object's current state. Stale handles stop a debug build, so check <see cref="Exists"/> if unsure.</summary>
    public ObjectData Get(DatumHandle handle) => Pool.Get(handle);

    /// <summary>The tag an object was made from.</summary>
    public Tag GetDefinition(DatumHandle handle) => _world.Level.Definitions[Pool.Get(handle).Definition].Tag;

    /// <summary>Puts an object somewhere else, at rest.</summary>
    public void SetTransform(DatumHandle handle, Vector3 position, Quaternion rotation)
    {
        ref ObjectData data = ref Pool.Get(handle);
        Vector3 from = data.Position;
        data.Position = position;
        data.Rotation = rotation;
        if (data.Type == ObjectType.Biped)
        {
            ref BipedData biped = ref _world.State.Bipeds.Get(data.Details);
            (biped.Yaw, biped.Pitch) = BipedSystem.FindLook(rotation);
            data.Rotation = Quaternion.CreateFromYawPitchRoll(biped.Yaw, 0, 0);
            biped.Velocity = Vector3.Zero;
            _world.Actors.MovePost(handle);
        }
        else if (data.Type == ObjectType.DeviceMachine)
        {
            // Put somewhere else, that is where it now is at the position it has, so its home moves by as much.
            ref DeviceData device = ref _world.State.Devices.Get(data.Details);
            device.Home += position - from;
        }
        else if (data.Type == ObjectType.Vehicle)
        {
            ref VehicleData vehicle = ref _world.State.Vehicles.Get(data.Details);
            (vehicle.Velocity, vehicle.Spin, vehicle.RightingEnd) = (Vector3.Zero, Vector3.Zero, 0);
            _world.Vehicles.Settle(handle);
        }

        _world.Physics.Teleport(handle, from);
    }

    /// <summary>Turns an object where it stands. A biped looks that way; anything else takes the rotation whole.</summary>
    public void SetFacing(DatumHandle handle, Quaternion rotation)
    {
        ref ObjectData data = ref Pool.Get(handle);
        if (data.Type != ObjectType.Biped)
        {
            SetTransform(handle, data.Position, rotation);
            return;
        }

        ref BipedData biped = ref _world.State.Bipeds.Get(data.Details);
        (biped.Yaw, biped.Pitch) = BipedSystem.FindLook(rotation);
        data.Rotation = Quaternion.CreateFromYawPitchRoll(biped.Yaw, 0, 0);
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
    public Enumerator GetEnumerator() => new(Pool.GetEnumerator());

    /// <summary>Removes whatever has fallen out of the level. Bipeds die, so the player comes back.</summary>
    internal void RemoveFallen()
    {
        foreach (DatumHandle handle in this)
        {
            ObjectData data = Pool.Get(handle);
            if (data.Position.Y >= _world.Level.Bottom)
            {
                continue;
            }

            if (data.Type == ObjectType.Biped)
            {
                // It dies, with whatever it says as it does, and no body is left down there.
                _world.Bipeds.Kill(handle);
                Destroy(handle);
            }
            else if (data.Type != ObjectType.Weapon || _world.State.Weapons.Get(data.Details).Owner.IsNone)
            {
                Destroy(handle);
            }
        }
    }

    /// <summary>Creates everything placed in the level, in order.</summary>
    internal void CreateLevel()
    {
        for (int i = 0; i < _world.Level.Placements.Length; i++)
        {
            Placement source = _world.Level.Placements[i];
            if (IsCreatedAtStart(source))
            {
                Create(source.Definition, i, source.Position, source.Rotation);
            }
        }
    }

    /// <summary>
    /// False for what waits for a script: an object marked so, or the actors of an
    /// encounter marked so. And for the members of a squad that this difficulty leaves out.
    /// </summary>
    private bool IsCreatedAtStart(Placement placement)
    {
        if (placement.Encounter < 0)
        {
            return placement.Source is not IObjectPlacement { NotPlaced: not NotPlaced.None };
        }

        EncounterInfo encounter = _world.Level.Encounters[placement.Encounter];
        return (encounter.Source.Flags & EncounterFlags.NotInitiallyCreated) == 0
            && placement.Member < encounter.Squads[placement.Squad].Source.FindSize(_world.Difficulty);
    }

    /// <summary>Brings live objects in line with an edited level. The world has already switched to it.</summary>
    /// <param name="old">The level as it was.</param>
    /// <param name="placements">What each old placement became, or -1 if it was removed.</param>
    internal void ApplyEdit(Level old, int[] placements)
    {
        Level next = _world.Level;

        // First renumber everything, because creating and removing objects needs the numbers to be right.
        var changed = new List<DatumHandle>();
        foreach (DatumHandle handle in this)
        {
            ref ObjectData data = ref Pool.Get(handle);
            TagSlot definition = old.Definitions[data.Definition];
            Placement? before = data.Placement < 0 ? null : old.Placements[data.Placement];
            data.Placement = data.Placement < 0 ? -1 : placements[data.Placement];
            data.Definition = next.Definitions.IndexOf(definition);
            if (data.Definition < 0 || (before is not null && (data.Placement < 0
                || next.Definitions[next.Placements[data.Placement].Definition] != definition
                || IsOtherActor(before.Value, next.Placements[data.Placement])
                || IsMoved(before.Value, next.Placements[data.Placement]))))
            {
                changed.Add(handle);
            }
        }

        _world.Actors.Renumber(old);

        // Removing one can remove others, such as the weapon it was holding.
        foreach (DatumHandle handle in changed.Where(Pool.Contains))
        {
            ObjectData data = Pool.Get(handle);
            if (data.Definition >= 0 && data.Placement >= 0)
            {
                Placement after = next.Placements[data.Placement];
                bool hasSameMind = data.Type != ObjectType.Biped || _world.Actors.Get(handle).Variant == after.Actor + 1;
                if (after.Definition == data.Definition && hasSameMind)
                {
                    // Only its place was edited, so it jumps there.
                    SetTransform(handle, after.Position, after.Rotation);
                    continue;
                }
            }

            // It was removed, or is now made from a different tag.
            Destroy(handle);
            if (data.Placement >= 0)
            {
                CreatePlaced(data.Placement);
            }
        }

        foreach (int added in Enumerable.Range(0, next.Placements.Length).Except(placements))
        {
            if (IsCreatedAtStart(next.Placements[added]))
            {
                CreatePlaced(added);
            }
        }

        bool IsOtherActor(Placement before, Placement after) =>
            (before.Actor < 0 ? null : old.Actors[before.Actor]) != (after.Actor < 0 ? null : next.Actors[after.Actor]);

        static bool IsMoved(Placement before, Placement after) =>
            before.Position != after.Position || before.Rotation != after.Rotation;
    }

    private DatumHandle Create(int definition, int placement, Vector3 position, Quaternion rotation)
    {
        Tag tag = _world.Level.Definitions[definition].Tag;
        ObjectType type = ObjectTypes.Of(tag);
        if (type == ObjectType.None)
        {
            throw new ArgumentException($"A {tag.GetType().Name} cannot be an object.", nameof(definition));
        }

        DatumHandle handle = _world.Physics.HasRoomFor(type)
            ? Pool.Allocate(new ObjectData
            {
                Type = type,
                Definition = definition,
                Placement = placement,
                Position = position,
                Rotation = rotation,
            })
            : DatumHandle.None;
        if (handle.IsNone || !AddDetails(handle, tag))
        {
            Pool.Free(handle);

            // Running out of room for sparks is normal. Running out for anything else is worth knowing.
            if (type is not (ObjectType.EffectInstance or ObjectType.Projectile))
            {
                _world.Output.Print("There is no room for another object, so it was not created.");
            }

            return DatumHandle.None;
        }

        _world.Physics.Add(handle);
        if (type == ObjectType.Biped)
        {
            Placement? source = placement < 0 ? null : _world.Level.Placements[placement];
            var variant = source is { Actor: >= 0 } ? (ActorVariantTag)_world.Level.Actors[source.Value.Actor].Tag : null;
            // What its starting location gives it comes before what its rank does, and that before what its body comes with.
            ScenarioTag scenario = _world.Level.Scenario;
            TagSlot? given = variant is not null && source!.Value.Source is StartingLocation { InitialWeapon: >= 0 } start
                && start.InitialWeapon < scenario.WeaponPalette.Count ? scenario.WeaponPalette[start.InitialWeapon].Weapon.Slot : null;
            _world.Bipeds.Equip(handle, given is not null && _world.Level.HasDefinition(given) ? given : variant?.Weapon.Slot);
            if (variant is not null)
            {
                _world.Actors.Start(handle, source!.Value);
            }
        }
        else if (type == ObjectType.Vehicle)
        {
            _world.Vehicles.Arm(handle);
        }

        return handle;
    }

    /// <summary>Fills in the state that only some types have. Returns false if there is no room for it.</summary>
    private bool AddDetails(DatumHandle handle, Tag tag)
    {
        ref ObjectData data = ref Pool.Get(handle);
        GameState state = _world.State;
        switch (tag)
        {
            case BipedTag biped:
                if (state.Bipeds.Count == GameState.MaxBipeds)
                {
                    // The living come before the dead: the body that has lain longest gives up its place.
                    _world.Bipeds.RemoveOldestBody();
                }

                (float yaw, float pitch) = BipedSystem.FindLook(data.Rotation);
                data.Rotation = Quaternion.CreateFromYawPitchRoll(yaw, 0, 0);
                data.Details = state.Bipeds.Allocate(new BipedData
                {
                    Object = handle,
                    Yaw = yaw,
                    Pitch = pitch,
                    Health = biped.Health,
                    Shield = biped.Shield,
                    Team = biped.DefaultTeam,
                    Grenades = biped.GrenadeCount,
                });
                return !data.Details.IsNone;
            case WeaponTag weapon:
                data.Details = state.Weapons.Allocate(new WeaponData
                {
                    Object = handle,
                    Rounds = weapon.Magazine,
                    SpareRounds = weapon.SpareAmmo,
                });
                return !data.Details.IsNone;
            case ProjectileTag projectile:
                data.Details = state.Projectiles.Allocate(new ProjectileData
                {
                    Object = handle,
                    End = state.Tick + EngineInfo.ToTicks(projectile.Lifetime),
                });
                return !data.Details.IsNone;
            case EffectTag effect:
                data.Details = state.Effects.Allocate(new EffectData
                {
                    Object = handle,
                    Start = state.Tick,

                    // One with only a sound still lasts a tick, so that a front-end gets to hear of it.
                    End = state.Tick + Math.Max(EngineInfo.ToTicks(effect.Duration), 1),
                    Seed = (uint)state.Tick * 2654435761 ^ handle.Index,
                });
                return !data.Details.IsNone;
            case VehicleTag:
                data.Details = state.Vehicles.Allocate(new VehicleData { Object = handle });
                return !data.Details.IsNone;
            case DeviceMachineTag:
                // How it starts out is the level's to say, so one made by a script starts shut, on, and automatic.
                MachinePlacementFlags flags = data.Placement >= 0 && _world.Level.Placements[data.Placement].Source is MachinePlacement placed
                    ? placed.Flags : MachinePlacementFlags.None;
                float position = (flags & MachinePlacementFlags.InitiallyOpen) != 0 ? 1 : 0;
                data.Details = state.Devices.Allocate(new DeviceData
                {
                    Object = handle,
                    Position = position,
                    DesiredPosition = position,
                    Power = (flags & MachinePlacementFlags.InitiallyOff) != 0 ? 0 : 1,
                    IsAutomatic = (flags & MachinePlacementFlags.DoesNotOperateAutomatically) != 0 ? 0 : 1,
                    IsSolid = position < DeviceSystem.SolidBelow || DeviceSystem.IsAlwaysSolid((DeviceMachineTag)tag) ? 1 : 0,
                    Home = data.Position,
                });
                if (!data.Details.IsNone)
                {
                    // One that starts open starts at the far end of its travel.
                    data.Position = _world.Devices.FindPlace(state.Devices.Get(data.Details), (DeviceMachineTag)tag, data.Rotation);
                }

                return !data.Details.IsNone;
            default:
                return true;
        }
    }

    public struct Enumerator
    {
        // Not readonly, because moving on changes it.
        private DatumPool<ObjectData>.Enumerator _inner;

        internal Enumerator(DatumPool<ObjectData>.Enumerator inner) => _inner = inner;

        public readonly DatumHandle Current => _inner.Current;

        public bool MoveNext() => _inner.MoveNext();
    }
}
