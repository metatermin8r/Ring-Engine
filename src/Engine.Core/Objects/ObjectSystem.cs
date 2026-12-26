using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>The only thing that creates and removes objects (Law 5).</summary>
public sealed class ObjectSystem
{
    private readonly World _world;

    /// <summary>Sorts a weapon that nobody has ever held after every one that was dropped: it is part of the level.</summary>
    private const long NeverHeld = 1L << 40;

    /// <summary>The fewest loose things cleared away in one tick while the physics state is nearly too big to save.</summary>
    private const int RemovedPerTick = 8;

    /// <summary>About how many bytes of physics state one loose thing in a pile takes. Measured: 512 crates in a heap took 380 KB more than 512 apart.</summary>
    private const int FreedByEach = 1024;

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
        if (!existing.IsNone || placement >= Level.FirstFreeName)
        {
            // A name that is only given out while the level runs describes nothing to create.
            return existing;
        }

        Placement source = _world.Level.Placements[placement];
        return Create(PickRank(source, out bool isMajor), placement, source.Position, source.Rotation, isMajor);
    }

    /// <summary>Creates what a placement describes once more, whether or not the last one is still there. Returns none if there is no room.</summary>
    internal DatumHandle CreateAnother(int placement)
    {
        if (placement >= Level.FirstFreeName)
        {
            return DatumHandle.None;
        }

        Placement source = _world.Level.Placements[placement];
        return Create(PickRank(source, out bool isMajor), placement, source.Position, source.Rotation, isMajor);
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
            // The same goes for how it is turned. A platform part way along a path that bends has turned from how
            // it was placed, so its home is turned back by as much.
            ref DeviceData device = ref _world.State.Devices.Get(data.Details);
            var machine = (DeviceMachineTag)GetDefinition(handle);
            device.HomeRotation = Quaternion.Normalize(rotation * Quaternion.Conjugate(DeviceSystem.FindTurn(machine, device.Position, device.Track)));
            device.Home = position - (_world.Devices.FindPlace(device, machine) - device.Home);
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

        // A player goes on looking that way, whatever their controls last said.
        _world.Player.FaceView(handle);
    }

    /// <summary>
    /// Gives one of the level's free object names to something, as Halo's conversations do with whoever
    /// they pick. Whoever had it before no longer does.
    /// </summary>
    /// <param name="name">Which of the scenario's object names.</param>
    internal void SetName(int name, DatumHandle handle)
    {
        if (name >= 0 && name < GameState.MaxFreeNames)
        {
            _world.State.FreeNames.Items[name] = handle;
        }
    }

    /// <summary>The live object made from a placement, or the one that has a free object name now. None if there is none.</summary>
    public DatumHandle FindPlaced(int placement)
    {
        if (placement >= Level.FirstFreeName)
        {
            int name = placement - Level.FirstFreeName;
            return name < GameState.MaxFreeNames && _world.State.FreeNames.Items[name] is var named && Exists(named) ? named : DatumHandle.None;
        }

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

    /// <summary>Working space: the crates found destroyed this tick. Not game state.</summary>
    private readonly DatumHandle[] _broken = new DatumHandle[32];

    /// <summary>Removes whatever has fallen out of the level, and crates that have been destroyed. Bipeds die, so the player comes back.</summary>
    internal void RemoveFallen()
    {
        int broken = 0;
        foreach (DatumHandle handle in this)
        {
            ObjectData data = Pool.Get(handle);
            if (data.Type == ObjectType.Crate && GetDefinition(handle) is CrateTag { Health: > 0 } crate
                && _world.State.CrateDamage.Items[handle.Index] >= crate.Health)
            {
                // A crate that has taken all it can goes once everything has been looked at, since its pieces are new
                // objects. More than there is room to note in one tick go in the next.
                if (broken < _broken.Length)
                {
                    _broken[broken++] = handle;
                }

                continue;
            }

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

        for (int i = 0; i < broken; i++)
        {
            Break(_broken[i]);
        }
    }

    /// <summary>How fast the pieces of a destroyed crate are thrown outwards, and upwards.</summary>
    private const float DebrisSpeed = 3;
    private const float DebrisLift = 2;

    /// <summary>
    /// Takes away a crate that has been destroyed. Its tag's effect is made where it
    /// was, and its pieces, if it leaves any, are thrown outwards from a ring inside
    /// where it stood. They are crates like any other, so they are placed and thrown
    /// by rule, with no luck in it, and there may be no room for all of them.
    /// </summary>
    private void Break(DatumHandle handle)
    {
        ObjectData data = Pool.Get(handle);
        var crate = (CrateTag)GetDefinition(handle);
        _world.Effects.Create(crate.DestroyedEffect.Slot, data.Position, Vector3.UnitY);
        _world.State.CrateDamage.Items[handle.Index] = 0;
        Destroy(handle);
        if (crate.Debris.Slot is not TagSlot piece || !_world.Level.HasDefinition(piece))
        {
            return;
        }

        int count = Math.Clamp(crate.DebrisCount, 0, CrateTag.MaxDebris);
        float ring = Math.Min(crate.Size.X, crate.Size.Z) / 4;
        for (int i = 0; i < count; i++)
        {
            (float sin, float cos) = MathF.SinCos((i + 0.5f) * MathF.Tau / count);
            Vector3 outward = Vector3.Transform(new Vector3(cos, 0, sin), data.Rotation);
            DatumHandle made = Create(_world.Level.FindDefinition(piece), data.Position + outward * ring, data.Rotation);
            if (!made.IsNone)
            {
                _world.Physics.SetVelocity(made, outward * DebrisSpeed + new Vector3(0, DebrisLift, 0), Vector3.Zero);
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
                Create(PickRank(source, out bool isMajor), i, source.Position, source.Rotation, isMajor);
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

    /// <summary>
    /// Chooses whether an actor is placed as its own rank or the next one up, as in
    /// Halo: by its squad's setting and the difficulty's share for that. Luck is only
    /// used when the share is neither none nor all, and its rank names a next one.
    /// </summary>
    /// <returns>What to create: an index into <see cref="Level.Definitions"/>.</returns>
    private int PickRank(in Placement source, out bool isMajor)
    {
        isMajor = false;
        if (source.MajorActor < 0 || source.MajorDefinition < 0 || source.Encounter < 0)
        {
            return source.Definition;
        }

        Squad squad = _world.Level.Encounters[source.Encounter].Squads[source.Squad].Source;
        float chance = _world.Level.Globals.FindMajorUpgrade(_world.Difficulty, squad.MajorUpgrade);
        isMajor = chance >= 1 || (chance > 0 && _world.State.Random.NextUnit() < chance);
        return isMajor ? source.MajorDefinition : source.Definition;
    }

    /// <param name="isMajor">True for an actor that is placed as the next rank up from its placement's.</param>
    private DatumHandle Create(int definition, int placement, Vector3 position, Quaternion rotation, bool isMajor = false)
    {
        Tag tag = _world.Level.Definitions[definition].Tag;
        ObjectType type = ObjectTypes.Of(tag);
        if (type == ObjectType.None)
        {
            throw new ArgumentException($"A {tag.GetType().Name} cannot be an object.", nameof(definition));
        }

        DatumHandle handle = TryAllocate(type, tag, definition, placement, position, rotation);
        if (handle.IsNone && MakeRoomFor(type, tag))
        {
            handle = TryAllocate(type, tag, definition, placement, position, rotation);
        }

        if (handle.IsNone)
        {
            // Running out of room for sparks is normal. Running out for anything else is worth knowing.
            if (type != ObjectType.EffectInstance || tag is EffectTag { IsRequired: true })
            {
                _world.Output.Print("There is no room for another object, so it was not created.");
            }

            return DatumHandle.None;
        }

        _world.Physics.Add(handle);
        _world.State.CrateDamage.Items[handle.Index] = 0;
        if (tag is EffectTag { Decal.Tag: DecalTag } marks)
        {
            // An effect that could not be made leaves no mark either.
            _world.Decals.Leave(marks, definition, position, rotation, _world.State.Effects.Get(Pool.Get(handle).Details).Seed);
        }

        if (type == ObjectType.Biped)
        {
            Placement? source = placement < 0 ? null : _world.Level.Placements[placement];
            source = isMajor && source is Placement minor ? minor with { Actor = minor.MajorActor, Definition = minor.MajorDefinition } : source;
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

    /// <summary>Takes a place for an object and for the rest of its state. Returns none, taking nothing, if either has no room.</summary>
    private DatumHandle TryAllocate(ObjectType type, Tag tag, int definition, int placement, Vector3 position, Quaternion rotation)
    {
        if (!_world.Physics.HasRoomFor(type))
        {
            return DatumHandle.None;
        }

        DatumHandle handle = Pool.Allocate(new ObjectData
        {
            Type = type,
            Definition = definition,
            Placement = placement,
            Position = position,
            Rotation = rotation,
        });
        if (handle.IsNone || !AddDetails(handle, tag))
        {
            Pool.Free(handle);
            return DatumHandle.None;
        }

        return handle;
    }

    /// <summary>
    /// What happens when there is no room for a new object. Each kind has its own
    /// rule, as in Halo: Combat Evolved, and every rule goes by the state block alone,
    /// never by what is drawn. An effect the game needs takes the place of one it does
    /// not. A weapon or a crate takes the place of something loose that no player is
    /// near. A biped has made its room already: see <see cref="BipedSystem.RemoveOldestBody"/>.
    /// Anything else is refused.
    /// </summary>
    /// <returns>True if something was removed, so that it is worth trying again.</returns>
    private bool MakeRoomFor(ObjectType type, Tag tag) => type switch
    {
        ObjectType.EffectInstance => tag is EffectTag { IsRequired: true } && _world.Effects.RemoveOneNotNeeded(),
        ObjectType.Weapon => RemoveLoose(onlyWeapons: _world.State.Weapons.Count == GameState.MaxWeapons, evenNearPlayers: false),
        ObjectType.Crate => RemoveLoose(onlyWeapons: false, evenNearPlayers: false),
        _ => false,
    };

    /// <summary>
    /// Clears away one loose thing, to make room for another or to keep the physics
    /// state small enough to save. Weapons go before crates. Of the weapons, the one
    /// that was dropped longest ago goes first, and one that nobody has ever held goes
    /// last. Crates go in the order of their places in the pool. As with bodies, one
    /// that a player is near stays, unless that is asked for.
    /// </summary>
    /// <returns>False if there was nothing to remove.</returns>
    internal bool RemoveLoose(bool onlyWeapons, bool evenNearPlayers)
    {
        DatumHandle oldest = DatumHandle.None;
        long oldestRank = long.MaxValue;
        foreach (DatumHandle details in _world.State.Weapons)
        {
            ref readonly WeaponData weapon = ref _world.State.Weapons.Get(details);
            long rank = weapon.Dropped != 0 ? weapon.Dropped : NeverHeld + details.Index;
            if (weapon.Owner.IsNone && rank < oldestRank && (evenNearPlayers || IsFarFromPlayers(weapon.Object)))
            {
                (oldest, oldestRank) = (weapon.Object, rank);
            }
        }

        if (oldest.IsNone && !onlyWeapons)
        {
            foreach (DatumHandle handle in this)
            {
                if (Pool.Get(handle).Type == ObjectType.Crate && (evenNearPlayers || IsFarFromPlayers(handle)))
                {
                    oldest = handle;
                    break;
                }
            }
        }

        return !oldest.IsNone && Destroy(oldest);
    }

    /// <summary>
    /// Keeps the physics state small enough to save. While it is nearly as big as the
    /// room set aside for it, a few loose things are cleared away each tick: those no
    /// player is near first, and then any. Until it is smaller again nothing new that
    /// moves is made. So a save never fails part way through.
    /// </summary>
    internal void KeepPhysicsSmall()
    {
        // The further over it is, the more go. What they free shows a tick or two later, so this cannot wait and see.
        int most = _world.Physics.IsNearlyFull
            ? Math.Max(RemovedPerTick, (_world.Physics.LastSize - _world.Physics.NearlyFullAt) / FreedByEach) : 0;
        for (int i = 0; i < most; i++)
        {
            if (!RemoveLoose(onlyWeapons: false, evenNearPlayers: false) && !RemoveLoose(onlyWeapons: false, evenNearPlayers: true))
            {
                return;
            }
        }
    }

    /// <summary>True if no player is within the distance that keeps things from being cleared away, which is the one for bodies.</summary>
    private bool IsFarFromPlayers(DatumHandle handle)
    {
        float distance = _world.Level.Globals.BodyGarbageDistance;
        DatumHandle player = _world.State.Player.Biped;
        return distance <= 0 || !Exists(player)
            || Vector3.DistanceSquared(Pool.Get(player).Position, Pool.Get(handle).Position) > distance * distance;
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
                    HomeRotation = data.Rotation,
                });
                if (!data.Details.IsNone)
                {
                    // Whatever stood in this place before may have left damage on its legs.
                    state.MachineDamage.Items.Slice(data.Details.Index * DeviceMachineTag.MaxCollisionBoxes, DeviceMachineTag.MaxCollisionBoxes).Clear();

                    // One that starts open starts at the far end of its travel.
                    DeviceData made = state.Devices.Get(data.Details);
                    data.Position = _world.Devices.FindPlace(made, (DeviceMachineTag)tag);
                    data.Rotation = DeviceSystem.FindRotation(made, (DeviceMachineTag)tag);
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
