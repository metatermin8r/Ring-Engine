using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Evergine.Bindings.JoltPhysics;

namespace Engine.Core.Physics;

/// <summary>
/// Wraps Jolt, the physics library. Nothing else may use it directly.
///
/// Jolt keeps its own state, so this saves and restores all of it as part of the
/// state block (Law 2). Which bodies exist is never saved, because it follows from
/// the objects: each body's ID comes from its object's handle. Before restoring,
/// the same bodies are put back, and then Jolt's state is poured into them.
///
/// Bodies are always visited in slot order, never in the order Jolt finds them,
/// because that can depend on things that are not saved.
/// </summary>
internal sealed unsafe class PhysicsSystem : IStateSection, IDisposable
{
    /// <summary>The most crates and dropped weapons that can move at once.</summary>
    public const int MaxMoving = 512;

    /// <summary>
    /// Space for Jolt's state. A tight pile of 512 crates was measured at 205 KB.
    /// This also has to fit up to 2,048 bodies that are not moving, and the 256 pieces of a level that can break.
    /// </summary>
    private const int Capacity = 672 * 1024;

    /// <summary>
    /// How near the end of that space Jolt's state may get before loose things are
    /// cleared away to shrink it. It has to be more than the state can grow in a tick.
    /// </summary>
    private const int Headroom = 96 * 1024;

    private const int MaxBodyPairs = 8192;

    /// <summary>A biped may stand up where the top of its standing shape would be this far inside something, and no further.</summary>
    private const float MostOverlap = 0.03f;
    private const int MaxContacts = 4096;
    private const uint SaveEverything = 15;

    private const ushort FixedLayer = 0;
    private const ushort MovingLayer = 1;
    private const ushort BipedLayer = 2;

    /// <summary>Not for bodies: says what a walking biped is stopped by.</summary>
    private const ushort WalkingLayer = 3;

    /// <summary>For a piece of the level that has broken: nothing touches it. Its body stays, so that going back to a checkpoint finds the same bodies.</summary>
    private const ushort BrokenLayer = 4;

    private const int LayerCount = 5;

    /// <summary>The body of the level's walls and floors. Objects' bodies are numbered below this, by their place in the pool.</summary>
    private const uint StructureBody = GameState.MaxObjects;

    /// <summary>The body of one of the level's breakable pieces. They follow the structure's, in the order of the pieces.</summary>
    private static uint SurfaceBody(int surface) => StructureBody + 1 + (uint)surface;

    private readonly World _world;
    private readonly Entry[] _entries = new Entry[GameState.MaxObjects];
    private readonly Dictionary<Tag, IntPtr> _shapes = [];
    private readonly Dictionary<(Tag Tag, int Box), IntPtr> _boxes = [];

    /// <summary>
    /// The shorter shape of each kind of biped that has one, and the part of its standing shape that is above
    /// that: what there must be room for before it can stand. Each is a plain shape moved to where it belongs.
    /// </summary>
    private readonly Dictionary<Tag, CrouchShapes> _crouchShapes = [];
    private readonly byte[] _buffer = new byte[Capacity];
    private readonly uint* _ignoredBody = (uint*)NativeMemory.AllocZeroed(sizeof(uint));

    private IntPtr _memory;
    private IntPtr _jobs;
    private IntPtr _broadLayers;
    private IntPtr _layerPairs;
    private IntPtr _layerFilter;
    private IntPtr _system;
    private IntPtr _walkingBroadFilter;
    private IntPtr _walkingFilter;
    private IntPtr _bodyFilter;
    private IntPtr _shapeFilter;
    private IntPtr _recorder;
    private int _moving;

    // The level's walls and floors. Its shape takes a while to make, so it is kept from one
    // start of the level to the next, for as long as the level's structure is the same tag.
    private StructureTag? _structure;
    private StructureGrid? _structureGrid;
    private IntPtr _structureShape;
    private IntPtr[] _surfaceShapes = [];
    private bool _hasStructureShapes;
    private bool _hasStructureBody;
    private int _surfaceBodies;

    public PhysicsSystem(World world)
    {
        _world = world;
        JoltLibrary.EnsureReady();
        Create();
    }

    ~PhysicsSystem()
    {
        Release();
        ReleaseStructureShape();
    }

    private enum BodyKind
    {
        None,
        Fixed,
        Moving,
        Biped,

        /// <summary>Moved by its own rules, like a biped, and in the way of whatever a biped is in the way of.</summary>
        Vehicle,
    }

    public int SizeInBytes => Capacity + sizeof(long);

    private PhysicsSettingsTag Settings => _world.Level.Physics;

    /// <summary>
    /// Ask for this every time and never keep it. The binding hands every world on
    /// a thread the same one, pointed at whichever world asked last.
    /// </summary>
    private IntPtr Bodies => JoltPhysics.PhysicsSystem_GetBodyInterface(_system);

    public void Dispose()
    {
        Release();
        ReleaseStructureShape();
        GC.SuppressFinalize(this);
    }

    // ---- Objects coming and going ----

    /// <summary>False if there is no room for another moving object of this kind.</summary>
    public bool HasRoomFor(ObjectType type) =>
        type is not (ObjectType.Crate or ObjectType.Weapon) || (_moving < MaxMoving && !IsNearlyFull);

    /// <summary>
    /// True while Jolt's state is within <see cref="Headroom"/> of the room set aside
    /// for it. It is worked out after every tick and whenever the state is restored,
    /// so it follows from the state block alone.
    /// </summary>
    public bool IsNearlyFull { get; private set; }

    /// <summary>The size at which Jolt's state counts as nearly full. Tests lower it, since few levels they can build come close.</summary>
    internal int NearlyFullAt { get; set; } = Capacity - Headroom;

    /// <summary>
    /// Finds how big Jolt's state is now. Call after anything that changes it between
    /// ticks. Measuring takes about a millisecond with everything moving, so it is
    /// only done when the level holds enough bodies that the state could be nearly full.
    /// </summary>
    public void Measure()
    {
        LastSize = CouldBeNearlyFull() ? MeasureSize() : 0;
        IsNearlyFull = LastSize > NearlyFullAt;
    }

    /// <summary>How many bytes Jolt's state took when it was last measured, or 0 if there was too little in the level to need measuring.</summary>
    internal int LastSize { get; private set; }

    /// <summary>
    /// False if there are too few bodies for Jolt's state to be nearly full, going by
    /// the most each kind has been seen to take: a pile of 512 crates took 1.3 KB each
    /// as it landed, and something that never moves takes about 130 bytes.
    /// </summary>
    private bool CouldBeNearlyFull()
    {
        const int Empty = 64 * 1024, Still = 192, Moving = 2048, Walking = 4096;
        int most = Empty + _surfaceBodies * Still;
        foreach (ref readonly Entry entry in _entries.AsSpan())
        {
            most += entry.Kind switch
            {
                BodyKind.None => 0,
                BodyKind.Fixed => Still,
                BodyKind.Moving => Moving,
                _ => Walking,
            };
        }

        return most > NearlyFullAt;
    }

    /// <summary>Gives an object a body, if it should have one.</summary>
    public void Add(DatumHandle handle)
    {
        ObjectData data = _world.State.Objects.Get(handle);
        Tag tag = _world.Level.Definitions[data.Definition].Tag;
        BodyKind kind = FindKind(handle, data, tag);
        if (kind == BodyKind.None)
        {
            return;
        }

        BodyCreationSettings settings = default;
        JoltPhysics.BodyCreationSettings_SetDefault(&settings);
        settings.Position = ToJoltPosition(data.Position);
        settings.Rotation = ToJolt(kind == BodyKind.Biped ? Quaternion.Identity : Quaternion.Normalize(data.Rotation));
        // A vehicle that is solid as several boxes has a shape of its own, since its hatch moves.
        // So has a platform with more boxes than its own, such as a walking machine with legs.
        IntPtr ownShape = tag is VehicleTag { CollisionBoxes.Count: > 0 } hollow ? MakeBoxes(hollow)
            : kind == BodyKind.Vehicle && tag is DeviceMachineTag { CollisionBoxes.Count: > 0 } legged ? MakeBoxes(legged)
            : IntPtr.Zero;
        settings.Shape = ownShape != IntPtr.Zero ? ownShape : GetShape(tag);
        settings.Friction = Settings.Friction;
        settings.Restitution = Settings.Bounciness;
        settings.MaxLinearVelocity = Settings.MaxSpeed;
        (settings.MotionType, settings.ObjectLayer) = kind switch
        {
            BodyKind.Fixed => (MotionType.Static, FixedLayer),
            BodyKind.Moving => (MotionType.Dynamic, MovingLayer),
            _ => (MotionType.Kinematic, BipedLayer),
        };
        if (kind == BodyKind.Moving)
        {
            // Checks the whole way between ticks, so that small fast things cannot skip through a thin floor.
            settings.MotionQuality = MotionQuality.LinearCast;
            settings.OverrideMassProperties = OverrideMassProperties.CalcInertia;
            settings.MassPropertiesOverride.Mass = tag switch
            {
                CrateTag crate => crate.Mass,
                WeaponTag weapon => weapon.Mass,
                _ => 1,
            };
            _moving++;
        }

        uint id = BodyId(handle);
        if (JoltPhysics.BodyInterface_CreateBodyWithID(Bodies, id, &settings) == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Jolt would not create a body for object {handle}.");
        }

        JoltPhysics.BodyInterface_AddBody(
            Bodies, id, kind == BodyKind.Fixed ? Activation.DontActivate : Activation.Activate);
        _entries[handle.Index] = new Entry
        {
            Handle = handle,
            Kind = kind,
            Tag = tag,
            Character = kind == BodyKind.Biped ? CreateCharacter((BipedTag)tag, data.Position) : IntPtr.Zero,
            OwnShape = ownShape,
        };
    }

    /// <summary>
    /// The shape of a vehicle that is solid as several boxes: each where its tag puts it,
    /// with the hatch shut. Every such vehicle has one of its own, because each one's
    /// hatch moves by itself. The boxes themselves are shared.
    /// </summary>
    private IntPtr MakeBoxes(VehicleTag tag)
    {
        Span<CompoundShapeSubShape> parts = stackalloc CompoundShapeSubShape[tag.CollisionBoxes.Count];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!_boxes.TryGetValue((tag, i), out IntPtr box))
            {
                Vector3 size = tag.CollisionBoxes[i].Size;
                box = JoltPhysics.BoxShape_Create(ToJolt(size / 2), Math.Min(0.02f, Math.Min(size.X, Math.Min(size.Y, size.Z)) * 0.1f));
                if (box == IntPtr.Zero)
                {
                    throw new InvalidOperationException($"Jolt could not make a box of size {size}.");
                }

                _boxes.Add((tag, i), box);
            }

            (Vector3 position, Quaternion rotation) = tag.FindBox(i, 0);
            parts[i] = new CompoundShapeSubShape { Position = ToJolt(position), Rotation = ToJolt(rotation), Shape = box, UserData = (uint)i };
        }

        fixed (CompoundShapeSubShape* first = parts)
        {
            IntPtr shape = JoltPhysics.MutableCompoundShape_Create(first, parts.Length);
            return shape != IntPtr.Zero ? shape : throw new InvalidOperationException("Jolt could not make a vehicle's boxes into one shape.");
        }
    }

    /// <summary>
    /// The shape of a platform that is solid as more than its own box: its own, and each
    /// of the others where its tag puts it. They are fixed to it, so the shape never changes.
    /// </summary>
    private IntPtr MakeBoxes(DeviceMachineTag tag)
    {
        Span<CompoundShapeSubShape> parts = stackalloc CompoundShapeSubShape[tag.CollisionBoxes.Count + 1];
        for (int i = 0; i < parts.Length; i++)
        {
            // The first is the machine's own box, and the rest are the others, in the tag's order.
            (Vector3 position, Vector3 size) = i == 0 ? (Vector3.Zero, tag.Size) : (tag.CollisionBoxes[i - 1].Position, tag.CollisionBoxes[i - 1].Size);
            if (!_boxes.TryGetValue((tag, i), out IntPtr box))
            {
                box = JoltPhysics.BoxShape_Create(ToJolt(size / 2), Math.Min(0.02f, Math.Min(size.X, Math.Min(size.Y, size.Z)) * 0.1f));
                if (box == IntPtr.Zero)
                {
                    throw new InvalidOperationException($"Jolt could not make a box of size {size}.");
                }

                _boxes.Add((tag, i), box);
            }

            parts[i] = new CompoundShapeSubShape { Position = ToJolt(position), Rotation = ToJolt(Quaternion.Identity), Shape = box, UserData = (uint)i };
        }

        fixed (CompoundShapeSubShape* first = parts)
        {
            IntPtr shape = JoltPhysics.MutableCompoundShape_Create(first, parts.Length);
            return shape != IntPtr.Zero ? shape : throw new InvalidOperationException("Jolt could not make a machine's boxes into one shape.");
        }
    }

    /// <summary>Takes away an object's body, if it has one, and wakes whatever was resting on it.</summary>
    public void Remove(DatumHandle handle)
    {
        if (_entries[handle.Index].Handle == handle)
        {
            Vector3 size = ((IAppearance)_entries[handle.Index].Tag).Size;
            RemoveBody(handle.Index);
            WakeNear(_world.State.Objects.Get(handle).Position, size);
        }
    }

    /// <summary>Call when an object has been put somewhere else, not moved there by physics.</summary>
    public void Teleport(DatumHandle handle, Vector3 from)
    {
        ref Entry entry = ref _entries[handle.Index];
        if (entry.Handle != handle)
        {
            return;
        }

        ObjectData data = _world.State.Objects.Get(handle);
        Vector3 size = ((IAppearance)entry.Tag).Size;
        if (entry.Kind == BodyKind.Biped)
        {
            JoltPhysics.CharacterVirtual_SetPosition(entry.Character, ToJoltPosition(data.Position));
        }

        JoltPhysics.BodyInterface_SetPositionAndRotation(
            Bodies,
            BodyId(handle),
            ToJoltPosition(data.Position),
            ToJolt(entry.Kind == BodyKind.Biped ? Quaternion.Identity : Quaternion.Normalize(data.Rotation)),
            entry.Kind == BodyKind.Fixed ? Activation.DontActivate : Activation.Activate);
        if (entry.Kind == BodyKind.Moving)
        {
            JoltPhysics.BodyInterface_SetLinearAndAngularVelocity(Bodies, BodyId(handle), default, default);
        }

        WakeNear(from, size);
        WakeNear(data.Position, size);
    }

    /// <summary>Call once after creating a whole level, to make finding collisions quicker.</summary>
    public void FinishLoading()
    {
        JoltPhysics.PhysicsSystem_OptimizeBroadPhase(_system);
        Measure();
    }

    // ---- Each tick ----

    /// <summary>Moves everything loose, then copies where it all ended up back to the objects.</summary>
    public void Update()
    {
        JoltPhysics.PhysicsSystem_SetGravity(_system, new Vec3 { Y = -Settings.Gravity });
        JoltPhysics.PhysicsSystem_Update(_system, EngineInfo.SecondsPerTick, 1, _memory, _jobs);
        foreach (ref Entry entry in _entries.AsSpan())
        {
            if (entry.Kind == BodyKind.Moving && JoltPhysics.BodyInterface_IsActive(Bodies, BodyId(entry.Handle)))
            {
                RVec3 position;
                Quat rotation;
                JoltPhysics.BodyInterface_GetPositionAndRotation(Bodies, BodyId(entry.Handle), &position, &rotation);
                ref ObjectData data = ref _world.State.Objects.Get(entry.Handle);
                data.Position = new Vector3((float)position.X, (float)position.Y, (float)position.Z);
                data.Rotation = new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W);
            }
        }
    }

    /// <summary>Gives a loose object a shove. Does nothing to anything else.</summary>
    public void Push(DatumHandle handle, Vector3 impulse, Vector3 point)
    {
        if (_entries[handle.Index] is { Kind: BodyKind.Moving } entry && entry.Handle == handle)
        {
            JoltPhysics.BodyInterface_AddImpulseAtPosition(Bodies, BodyId(handle), ToJolt(impulse), ToJoltPosition(point));
        }
    }

    /// <summary>How fast a loose object is going, and how fast it is turning. Nothing for anything else.</summary>
    public (Vector3 Velocity, Vector3 Spin) GetVelocity(DatumHandle handle)
    {
        if (_entries[handle.Index] is { Kind: BodyKind.Moving } entry && entry.Handle == handle)
        {
            return (FromJolt(JoltPhysics.BodyInterface_GetLinearVelocity(Bodies, BodyId(handle))),
                FromJolt(JoltPhysics.BodyInterface_GetAngularVelocity(Bodies, BodyId(handle))));
        }

        return default;
    }

    public void SetVelocity(DatumHandle handle, Vector3 velocity, Vector3 spin)
    {
        if (_entries[handle.Index] is { Kind: BodyKind.Moving } entry && entry.Handle == handle)
        {
            JoltPhysics.BodyInterface_SetLinearAndAngularVelocity(Bodies, BodyId(handle), ToJolt(velocity), ToJolt(spin));
        }
    }

    /// <summary>
    /// Call when a vehicle or a platform has moved itself, so that its body goes with it, shoves what is in the
    /// way, and carries what stands on it.
    /// </summary>
    public void MoveVehicle(DatumHandle handle)
    {
        if (_entries[handle.Index] is { Kind: BodyKind.Vehicle } entry && entry.Handle == handle)
        {
            ObjectData data = _world.State.Objects.Get(handle);
            if (entry.OwnShape != IntPtr.Zero && entry.Tag is VehicleTag { HasHatch: true } tag)
            {
                // Its hatch is wherever the state block says, put there afresh every tick. So nothing about the
                // shape has to be saved: after a restore, the next tick puts it right before anything can touch it.
                float hatch = _world.State.Vehicles.Get(data.Details).Hatch;
                for (int i = 0; i < tag.CollisionBoxes.Count; i++)
                {
                    if ((tag.CollisionBoxes[i].Flags & VehicleBoxFlags.OnHatch) != 0)
                    {
                        (Vector3 position, Quaternion rotation) = tag.FindBox(i, hatch);
                        JoltPhysics.MutableCompoundShape_ModifyShape(entry.OwnShape, (uint)i, ToJolt(position), ToJolt(rotation));
                    }
                }

                JoltPhysics.BodyInterface_NotifyShapeChanged(
                    Bodies, BodyId(handle), JoltPhysics.Shape_GetCenterOfMass(entry.OwnShape), false, Activation.Activate);
            }

            JoltPhysics.BodyInterface_MoveKinematic(
                Bodies, BodyId(handle), ToJoltPosition(data.Position), ToJolt(Quaternion.Normalize(data.Rotation)), EngineInfo.SecondsPerTick);
        }
    }

    // ---- Bipeds ----

    /// <summary>What a biped is standing on is moving this fast.</summary>
    public Vector3 GetGroundVelocity(DatumHandle handle)
    {
        IntPtr character = _entries[handle.Index].Character;
        JoltPhysics.CharacterVirtual_UpdateGroundVelocity(character);
        return FromJolt(JoltPhysics.CharacterVirtual_GetGroundVelocity(character));
    }

    /// <summary>Which way the ground under a biped faces. Only means anything while it is standing on something.</summary>
    public Vector3 GetGroundNormal(DatumHandle handle) =>
        FromJolt(JoltPhysics.CharacterVirtual_GetGroundNormal(_entries[handle.Index].Character));

    /// <summary>
    /// Walks a biped for one tick, sliding along walls and climbing small steps.
    /// Its body follows during <see cref="Update"/>, and pushes loose objects.
    /// </summary>
    /// <param name="sticksToGround">True to follow the ground down steps and slopes. False when jumping.</param>
    /// <returns>Where it got to, and whether it is standing on something.</returns>
    public (Vector3 Position, bool IsOnGround) Walk(DatumHandle handle, Vector3 velocity, bool sticksToGround)
    {
        Entry entry = _entries[handle.Index];
        var tag = (BipedTag)entry.Tag;
        IntPtr character = entry.Character;
        JoltPhysics.CharacterVirtual_SetLinearVelocity(character, ToJolt(velocity));
        var settings = new ExtendedUpdateSettings
        {
            StickToFloorStepDown = new Vec3 { Y = sticksToGround ? -Math.Max(tag.StepHeight, 0.05f) : 0 },
            WalkStairsStepUp = new Vec3 { Y = tag.StepHeight },
            WalkStairsMinStepForward = 0.02f,
            WalkStairsStepForwardTest = 0.15f,
            WalkStairsCosAngleForwardContact = 0.2588f,
        };

        // It must not be stopped by its own body.
        *_ignoredBody = BodyId(handle);
        JoltPhysics.CharacterVirtual_ExtendedUpdate_WithFilters(
            character,
            EngineInfo.SecondsPerTick,
            new Vec3 { Y = -Settings.Gravity },
            &settings,
            _walkingBroadFilter,
            _walkingFilter,
            _bodyFilter,
            _shapeFilter,
            _memory);

        RVec3 position = JoltPhysics.CharacterVirtual_GetPosition(character);
        JoltPhysics.BodyInterface_MoveKinematic(
            Bodies, BodyId(handle), position, new Quat { W = 1 }, EngineInfo.SecondsPerTick);
        return (
            new Vector3((float)position.X, (float)position.Y, (float)position.Z),
            JoltPhysics.CharacterVirtual_GetGroundState(character) == GroundState.OnGround);
    }

    /// <summary>
    /// Gives a biped the shape it has when it is fully crouched, or its standing one
    /// back. Crouched, it is as tall as its tag's crouching height, with its feet where
    /// they were, so it fits under what it could not walk under: Halo's crouching
    /// collision height. Which of the two it should have follows from the state block
    /// alone, so nothing about it is saved: it is put right every tick, and after a restore.
    /// </summary>
    /// <param name="onlyIfItFits">True to leave it as it is where the other shape would be inside something.</param>
    /// <returns>False if it was left as it was, for want of room.</returns>
    public bool SetCrouched(DatumHandle handle, bool isCrouched, bool onlyIfItFits = false)
    {
        ref Entry entry = ref _entries[handle.Index];
        if (entry.Handle != handle || entry.Kind != BodyKind.Biped || entry.IsCrouched == isCrouched)
        {
            return true;
        }

        var tag = (BipedTag)entry.Tag;
        CrouchShapes crouch = GetCrouchShapes(tag);
        if (crouch.Shape == IntPtr.Zero)
        {
            // It is no shorter crouched than standing, as some of Halo's are not.
            return true;
        }

        // Only what is above it can keep it down. A crate pushed up against its legs is no reason to stay crouched.
        *_ignoredBody = BodyId(handle);
        IntPtr character = entry.Character;
        if (onlyIfItFits && !isCrouched && !JoltPhysics.CharacterVirtual_SetShape_WithFilters(
            character, crouch.Above, MostOverlap, _walkingBroadFilter, _walkingFilter, _bodyFilter, _shapeFilter, _memory))
        {
            return false;
        }

        IntPtr shape = isCrouched ? crouch.Shape : GetShape(tag);
        JoltPhysics.CharacterVirtual_SetShape_WithFilters(
            character, shape, float.MaxValue, _walkingBroadFilter, _walkingFilter, _bodyFilter, _shapeFilter, _memory);
        if (onlyIfItFits)
        {
            // What it touches was last found for the part above it. This finds it again for all of it.
            JoltPhysics.CharacterVirtual_RefreshContacts_WithFilters(character, _walkingBroadFilter, _walkingFilter, _bodyFilter, _shapeFilter, _memory);
        }

        JoltPhysics.BodyInterface_SetShape(Bodies, BodyId(handle), shape, false, Activation.Activate);
        entry.IsCrouched = isCrouched;
        return true;
    }

    /// <summary>Gives every biped the shape the state block says it has. For after a restore.</summary>
    private void MatchCrouches()
    {
        for (int i = 0; i < _entries.Length; i++)
        {
            if (_entries[i].Kind == BodyKind.Biped)
            {
                DatumHandle handle = _entries[i].Handle;
                SetCrouched(handle, _world.State.Bipeds.Get(_world.State.Objects.Get(handle).Details).Crouch >= 1);
            }
        }
    }

    // ---- The state block ----

    /// <summary>Starts again with nothing in it, exactly as if it were new.</summary>
    public void Clear()
    {
        Release();
        Create();
        MatchStructure();
        (LastSize, IsNearlyFull) = (0, false);
    }

    public void Write(Span<byte> destination)
    {
        ReadOnlySpan<byte> state = Record();
        MemoryMarshal.Write(destination, (long)state.Length);
        state.CopyTo(destination[sizeof(long)..]);
        destination[(sizeof(long) + state.Length)..].Clear();
    }

    /// <summary>Objects must have been read already, because the bodies follow from them.</summary>
    public void Read(ReadOnlySpan<byte> source)
    {
        MatchBodiesToObjects();
        MatchSurfaces();
        MatchCrouches();
        var length = (int)MemoryMarshal.Read<long>(source);
        fixed (byte* bytes = source[sizeof(long)..])
        {
            JoltPhysics.StateRecorderImpl_SetData(_recorder, bytes, (ulong)length);
        }

        // The same answer as measuring it would give, so that going back to a snapshot changes nothing that follows.
        LastSize = CouldBeNearlyFull() ? length : 0;
        IsNearlyFull = LastSize > NearlyFullAt;
        JoltPhysics.StateRecorderImpl_Rewind(_recorder);
        if (!JoltPhysics.PhysicsSystem_RestoreState(_system, _recorder))
        {
            throw new InvalidOperationException("Jolt refused its own saved state, so the saved bodies must not match the objects.");
        }

        foreach (Entry entry in _entries)
        {
            if (entry.Character != IntPtr.Zero)
            {
                JoltPhysics.CharacterVirtual_RestoreState(entry.Character, _recorder);
            }
        }
    }

    public ulong Checksum() => StateHash.Compute(Record());

    /// <summary>How many bytes Jolt's state takes to save right now.</summary>
    private int MeasureSize()
    {
        JoltPhysics.StateRecorderImpl_Clear(_recorder);
        JoltPhysics.PhysicsSystem_SaveState(_system, _recorder, SaveEverything);
        foreach (Entry entry in _entries)
        {
            if (entry.Character != IntPtr.Zero)
            {
                JoltPhysics.CharacterVirtual_SaveState(entry.Character, _recorder);
            }
        }

        return (int)JoltPhysics.StateRecorderImpl_GetDataSize(_recorder);
    }

    /// <summary>Copies Jolt's state into the buffer and returns the part that was used.</summary>
    private ReadOnlySpan<byte> Record()
    {
        JoltPhysics.StateRecorderImpl_Clear(_recorder);
        JoltPhysics.PhysicsSystem_SaveState(_system, _recorder, SaveEverything);
        foreach (Entry entry in _entries)
        {
            if (entry.Character != IntPtr.Zero)
            {
                JoltPhysics.CharacterVirtual_SaveState(entry.Character, _recorder);
            }
        }

        var length = (int)JoltPhysics.StateRecorderImpl_GetDataSize(_recorder);
        if (length > Capacity)
        {
            throw new InvalidOperationException(
                $"Physics needs {length} bytes to save, but only {Capacity} are set aside. Raise Capacity in PhysicsSystem.");
        }

        fixed (byte* bytes = _buffer)
        {
            JoltPhysics.StateRecorderImpl_CopyData(_recorder, bytes, Capacity);
        }

        return _buffer.AsSpan(0, length);
    }

    /// <summary>Makes again the body of any object whose tag is not the one its body was made from. For editors, between ticks.</summary>
    public void MatchBodies() => MatchBodiesToObjects();

    /// <summary>Removes bodies whose objects are gone or different, then adds any that are missing.</summary>
    private void MatchBodiesToObjects()
    {
        MatchStructure();
        DatumPool<ObjectData> objects = _world.State.Objects;
        for (int i = 0; i < _entries.Length; i++)
        {
            Entry entry = _entries[i];
            if (entry.Kind == BodyKind.None)
            {
                continue;
            }

            bool matches = objects.Contains(entry.Handle);
            if (matches)
            {
                ObjectData data = objects.Get(entry.Handle);
                Tag tag = _world.Level.Definitions[data.Definition].Tag;
                matches = tag == entry.Tag && FindKind(entry.Handle, data, tag) == entry.Kind;
            }

            if (!matches)
            {
                RemoveBody(i);
            }
        }

        foreach (DatumHandle handle in objects)
        {
            if (_entries[handle.Index].Kind == BodyKind.None)
            {
                Add(handle);
            }
        }
    }

    // ---- The level ----

    /// <summary>
    /// Gives the level's walls and floors their one fixed body, or takes it away if the
    /// level has none. It is not an object, so it is here from the moment the level starts
    /// and never comes or goes during play. Its number is past every object's, so the
    /// order bodies are made in is the same whatever is placed.
    /// </summary>
    private void MatchStructure()
    {
        StructureTag? wanted = _world.Level?.Scenario.Structure is { Slot.State: TagState.Loaded, Tag: StructureTag tag }
            && tag.TriangleCount > 0 && tag.FindDataProblem() is null ? tag : null;
        StructureGrid? grid = wanted?.Grid;
        if ((_hasStructureBody || _surfaceBodies > 0) && wanted == _structure && grid == _structureGrid)
        {
            MatchSurfaces();
            return;
        }

        RemoveStructureBodies();
        if (wanted != _structure || grid != _structureGrid)
        {
            ReleaseStructureShape();
            (_structure, _structureGrid) = (wanted, grid);
        }

        if (wanted is null || grid is null)
        {
            return;
        }

        if (!_hasStructureShapes)
        {
            // Everything that never breaks is one shape, and each piece that can is a shape of its own.
            _structureShape = MakeMesh(wanted, grid, -1);
            _surfaceShapes = new IntPtr[grid.Surfaces.Length];
            for (int i = 0; i < _surfaceShapes.Length; i++)
            {
                _surfaceShapes[i] = MakeMesh(wanted, grid, i);
            }

            _hasStructureShapes = true;
        }

        // Always in the same order, so that the bodies are the same ones every time the level starts.
        _hasStructureBody = _structureShape != IntPtr.Zero;
        if (_hasStructureBody)
        {
            AddStructureBody(StructureBody, _structureShape);
        }

        for (int i = 0; i < _surfaceShapes.Length; i++)
        {
            AddStructureBody(SurfaceBody(i), _surfaceShapes[i]);
        }

        _surfaceBodies = _surfaceShapes.Length;
        MatchSurfaces();
    }

    private void AddStructureBody(uint body, IntPtr shape)
    {
        BodyCreationSettings settings = default;
        JoltPhysics.BodyCreationSettings_SetDefault(&settings);
        settings.Position = ToJoltPosition(Vector3.Zero);
        settings.Rotation = ToJolt(Quaternion.Identity);
        settings.Shape = shape;
        settings.Friction = Settings.Friction;
        settings.Restitution = Settings.Bounciness;
        settings.MotionType = MotionType.Static;
        settings.ObjectLayer = FixedLayer;
        if (JoltPhysics.BodyInterface_CreateBodyWithID(Bodies, body, &settings) == IntPtr.Zero)
        {
            throw new InvalidOperationException("Jolt would not create a body for the level's structure.");
        }

        JoltPhysics.BodyInterface_AddBody(Bodies, body, Activation.DontActivate);
    }

    private void RemoveStructureBodies()
    {
        if (_hasStructureBody)
        {
            JoltPhysics.BodyInterface_RemoveBody(Bodies, StructureBody);
            JoltPhysics.BodyInterface_DestroyBody(Bodies, StructureBody);
            _hasStructureBody = false;
        }

        for (int i = 0; i < _surfaceBodies; i++)
        {
            JoltPhysics.BodyInterface_RemoveBody(Bodies, SurfaceBody(i));
            JoltPhysics.BodyInterface_DestroyBody(Bodies, SurfaceBody(i));
        }

        _surfaceBodies = 0;
    }

    /// <summary>
    /// Makes each breakable piece solid or not, as the state block says it is. Jolt's
    /// own saved state does not say which, so this follows every restore.
    /// </summary>
    private void MatchSurfaces()
    {
        ReadOnlySpan<int> broken = _world.State.BrokenSurfaces.Items;
        for (int i = 0; i < _surfaceBodies; i++)
        {
            JoltPhysics.BodyInterface_SetObjectLayer(Bodies, SurfaceBody(i), StructureGrid.IsBroken(broken, i) ? BrokenLayer : FixedLayer);
        }
    }

    /// <summary>
    /// Makes one breakable piece of the level solid, or not. When it breaks, whatever
    /// is lying near it is woken, so that what rested on it falls.
    /// </summary>
    public void SetSurface(int surface, bool isBroken, Vector3 middle, float radius)
    {
        if ((uint)surface >= (uint)_surfaceBodies)
        {
            return;
        }

        JoltPhysics.BodyInterface_SetObjectLayer(Bodies, SurfaceBody(surface), isBroken ? BrokenLayer : FixedLayer);
        float reach = radius + 2;
        foreach (Entry entry in _entries)
        {
            if (isBroken && entry.Kind == BodyKind.Moving
                && Vector3.DistanceSquared(_world.Objects.Get(entry.Handle).Position, middle) <= reach * reach)
            {
                JoltPhysics.BodyInterface_ActivateBody(Bodies, BodyId(entry.Handle));
            }
        }
    }

    /// <summary>
    /// Makes Jolt's shape for part of a structure: its triangles as they are. Only the
    /// front of a triangle stops anything, as in Halo, and Jolt counts corners the same
    /// way round as we do, counter-clockwise seen from the front.
    /// </summary>
    /// <param name="surface">Which breakable piece to make, or -1 for everything that never breaks.</param>
    /// <returns>The shape, or nothing if that part has no triangles.</returns>
    private static IntPtr MakeMesh(StructureTag structure, StructureGrid grid, int surface)
    {
        ReadOnlySpan<Vector3> vertices = structure.Vertices;
        ReadOnlySpan<StructureTriangle> all = structure.Triangles;
        var triangles = new List<StructureTriangle>();
        for (int i = 0; i < all.Length; i++)
        {
            if (grid.FindSurface(i) == surface)
            {
                triangles.Add(all[i]);
            }
        }

        if (triangles.Count == 0)
        {
            return IntPtr.Zero;
        }

        var points = new Vec3[vertices.Length];
        var corners = new IndexedTriangle[triangles.Count];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = ToJolt(vertices[i]);
        }

        for (int i = 0; i < corners.Length; i++)
        {
            corners[i] = new IndexedTriangle { I1 = (uint)triangles[i].A, I2 = (uint)triangles[i].B, I3 = (uint)triangles[i].C };
        }

        IntPtr shape;
        fixed (Vec3* firstPoint = points)
        fixed (IndexedTriangle* firstCorner = corners)
        {
            // Made directly, as every other shape here is. A shape made through the binding's
            // settings is freed along with them, which leaves the body holding nothing.
            shape = JoltPhysics.MeshShape_Create(firstPoint, points.Length, firstCorner, corners.Length);
        }

        return shape != IntPtr.Zero ? shape
            : throw new InvalidOperationException("Jolt could not make a shape from the level's structure. Import the level again.");
    }

    private void ReleaseStructureShape()
    {
        if (_structureShape != IntPtr.Zero)
        {
            JoltPhysics.Shape_Destroy(_structureShape);
            _structureShape = IntPtr.Zero;
        }

        foreach (IntPtr shape in _surfaceShapes)
        {
            JoltPhysics.Shape_Destroy(shape);
        }

        (_surfaceShapes, _hasStructureShapes) = ([], false);
    }

    // ---- Helpers ----

    /// <summary>What sort of body an object should have. This must depend only on saved state and tags.</summary>
    private BodyKind FindKind(DatumHandle handle, in ObjectData data, Tag tag) => tag switch
    {
        SceneryTag scenery => scenery.IsSolid ? BodyKind.Fixed : BodyKind.None,
        CrateTag => BodyKind.Moving,
        // A body that has come to rest is only there to be seen, and a rider goes wherever its seat does.
        BipedTag => _world.State.Bipeds.Get(data.Details) is { IsAtRest: 0, Seat: 0 } ? BodyKind.Biped : BodyKind.None,
        VehicleTag => BodyKind.Vehicle,
        WeaponTag => _world.State.Weapons.Get(data.Details).Owner.IsNone ? BodyKind.Moving : BodyKind.None,
        // A platform is moved by its own rules, as a vehicle is, so that what stands on it can be carried.
        DeviceMachineTag machine => _world.State.Devices.Get(data.Details).IsSolid == 0 ? BodyKind.None
            : machine.MachineType == MachineType.Platform ? BodyKind.Vehicle : BodyKind.Fixed,
        _ => BodyKind.None,
    };

    /// <summary>
    /// Jolt IDs hold a slot in the low bits and a counter above, much like our
    /// handles. The counter only has seven bits: Jolt crashes if the top one is set.
    /// </summary>
    private static uint BodyId(DatumHandle handle) => handle.Index | ((uint)(handle.Salt & 0x7F) << 24);

    private void RemoveBody(int index)
    {
        Entry entry = _entries[index];
        JoltPhysics.BodyInterface_RemoveBody(Bodies, BodyId(entry.Handle));
        JoltPhysics.BodyInterface_DestroyBody(Bodies, BodyId(entry.Handle));
        if (entry.Character != IntPtr.Zero)
        {
            JoltPhysics.CharacterVirtual_Destroy(entry.Character);
        }

        if (entry.OwnShape != IntPtr.Zero)
        {
            JoltPhysics.Shape_Destroy(entry.OwnShape);
        }

        _moving -= entry.Kind == BodyKind.Moving ? 1 : 0;
        _entries[index] = default;
    }

    /// <summary>Things at rest fall asleep, and do not notice when what they rest on goes away.</summary>
    private void WakeNear(Vector3 position, Vector3 size)
    {
        float reach = size.Length() / 2 + 0.2f;
        foreach (Entry entry in _entries)
        {
            if (entry.Kind == BodyKind.Moving)
            {
                float distance = reach + ((IAppearance)entry.Tag).Size.Length() / 2;
                if (Vector3.DistanceSquared(position, _world.State.Objects.Get(entry.Handle).Position) < distance * distance)
                {
                    JoltPhysics.BodyInterface_ActivateBody(Bodies, BodyId(entry.Handle));
                }
            }
        }
    }

    private IntPtr CreateCharacter(BipedTag tag, Vector3 position)
    {
        CharacterVirtualSettings settings = default;
        JoltPhysics.CharacterVirtualSettings_SetDefault(&settings);
        settings.Shape = GetShape(tag);
        settings.Mass = tag.Mass;
        settings.MaxStrength = tag.PushForce;
        settings.MaxSlopeAngle = tag.SteepestSlope * (MathF.PI / 180);

        // Only things touching the rounded bottom of the capsule can hold it up.
        settings.SupportingVolumeNormal = new Vec3 { Y = 1 };
        settings.SupportingVolumeConstant = Math.Max(tag.Size.Y / 2 - tag.Radius, 0);
        return JoltPhysics.CharacterVirtual_Create(&settings, ToJoltPosition(position), new Quat { W = 1 }, 0, _system);
    }

    /// <summary>
    /// The shape of a biped that is fully crouched: its standing capsule made as short as
    /// its crouching height, and moved down so that its feet are where they were. With it,
    /// the part of the standing capsule from the crouched one's top up. Nothing for one
    /// that is no shorter crouched, or that is not a capsule taller than it is wide.
    /// </summary>
    private CrouchShapes GetCrouchShapes(BipedTag tag)
    {
        if (_crouchShapes.TryGetValue(tag, out CrouchShapes made))
        {
            return made;
        }

        Vector3 size = tag.Size;
        float radius = size.X / 2;
        float height = Math.Max(tag.CrouchingHeight, size.X);
        if (tag.Shape == ObjectShape.Capsule && size.X == size.Z && size.Y > size.X && tag.CrouchingHeight > 0 && height < size.Y - 0.01f)
        {
            made.Inside = height - size.X > 0.01f
                ? JoltPhysics.CapsuleShape_Create((height - size.X) / 2, radius)
                : JoltPhysics.SphereShape_Create(radius);
            made.Shape = JoltPhysics.RotatedTranslatedShape_Create(new Vec3 { Y = -(size.Y - height) / 2 }, new Quat { W = 1 }, made.Inside);

            // From the middle of the crouched one's rounded top to the middle of the standing one's.
            made.AboveInside = JoltPhysics.CapsuleShape_Create((size.Y - height) / 2, radius);
            made.Above = JoltPhysics.RotatedTranslatedShape_Create(new Vec3 { Y = height / 2 - radius }, new Quat { W = 1 }, made.AboveInside);
        }

        _crouchShapes.Add(tag, made);
        return made;
    }

    /// <summary>Tags never change, so each needs its shape made only once.</summary>
    private IntPtr GetShape(Tag tag)
    {
        if (_shapes.TryGetValue(tag, out IntPtr shape))
        {
            return shape;
        }

        var look = (IAppearance)tag;
        Vector3 size = look.Size;
        bool isEvenAround = size.X == size.Z;
        if (look.Shape == ObjectShape.Box)
        {
            float rounding = Math.Min(0.02f, Math.Min(size.X, Math.Min(size.Y, size.Z)) * 0.1f);
            shape = JoltPhysics.BoxShape_Create(ToJolt(size / 2), rounding);
        }
        else if (isEvenAround && (look.Shape == ObjectShape.Sphere ? size.X == size.Y : size.Y <= size.X))
        {
            shape = JoltPhysics.SphereShape_Create(size.X / 2);
        }
        else if (isEvenAround && look.Shape == ObjectShape.Capsule)
        {
            shape = JoltPhysics.CapsuleShape_Create((size.Y - size.X) / 2, size.X / 2);
        }
        else
        {
            // Jolt has no squashed spheres, so wrap a solid around the corners of the drawn one.
            ModelVertex[] vertices = ShapeGeometry.Create(look.Shape, size).Vertices;
            Vec3[] points = [.. vertices.Select(vertex => vertex.Position).Distinct().Select(ToJolt)];
            fixed (Vec3* first = points)
            {
                shape = JoltPhysics.ConvexHullShape_Create(first, points.Length, 0.01f);
            }

            if (shape == IntPtr.Zero)
            {
                // It refuses some shapes that are extremely long and thin. A box is as good as any for those.
                shape = JoltPhysics.BoxShape_Create(ToJolt(size / 2), 0);
            }
        }

        if (shape == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Jolt could not make a {look.Shape} of size {size}.");
        }

        _shapes.Add(tag, shape);
        return shape;
    }

    private void Create()
    {
        _memory = JoltPhysics.TempAllocator_Create(16 * 1024 * 1024);

        // One thread is plenty for this many bodies, and leaves one less thing that could vary.
        _jobs = JoltPhysics.JobSystemSingleThreaded_Create(2048);
        _broadLayers = JoltPhysics.BroadPhaseLayerInterfaceTable_Create(LayerCount, 2);
        _layerPairs = JoltPhysics.ObjectLayerPairFilterTable_Create(LayerCount);
        foreach (ushort layer in (ReadOnlySpan<ushort>)[FixedLayer, MovingLayer, BipedLayer, WalkingLayer, BrokenLayer])
        {
            // What is broken sits with what never moves, and is told to touch nothing below.
            JoltPhysics.BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(
                _broadLayers, layer, layer is FixedLayer or BrokenLayer ? (byte)0 : (byte)1);
        }

        JoltPhysics.ObjectLayerPairFilterTable_EnableCollision(_layerPairs, MovingLayer, FixedLayer);
        JoltPhysics.ObjectLayerPairFilterTable_EnableCollision(_layerPairs, MovingLayer, MovingLayer);
        JoltPhysics.ObjectLayerPairFilterTable_EnableCollision(_layerPairs, MovingLayer, BipedLayer);
        JoltPhysics.ObjectLayerPairFilterTable_EnableCollision(_layerPairs, WalkingLayer, FixedLayer);
        JoltPhysics.ObjectLayerPairFilterTable_EnableCollision(_layerPairs, WalkingLayer, MovingLayer);
        JoltPhysics.ObjectLayerPairFilterTable_EnableCollision(_layerPairs, WalkingLayer, BipedLayer);
        _layerFilter = JoltPhysics.ObjectVsBroadPhaseLayerFilterTable_Create(_broadLayers, 2, _layerPairs, LayerCount);

        _system = JoltPhysics.PhysicsSystem_Create();
        JoltPhysics.PhysicsSystem_Init(
            _system, GameState.MaxObjects + 1 + GameState.MaxBreakableSurfaces, 0, MaxBodyPairs, MaxContacts, _broadLayers, _layerFilter, _layerPairs);
        _walkingBroadFilter = JoltPhysics.PhysicsSystem_GetDefaultBroadPhaseLayerFilter(_system, WalkingLayer);
        _walkingFilter = JoltPhysics.PhysicsSystem_GetDefaultLayerFilter(_system, WalkingLayer);
        _bodyFilter = JoltPhysics.BodyFilter_Create(
            (IntPtr)(delegate* unmanaged[Cdecl]<void*, uint, int>)&ShouldCollide,
            (IntPtr)(delegate* unmanaged[Cdecl]<void*, IntPtr, int>)&ShouldCollideLocked,
            _ignoredBody);
        _shapeFilter = JoltPhysics.ShapeFilter_Create(IntPtr.Zero, IntPtr.Zero, null);
        _recorder = JoltPhysics.StateRecorderImpl_Create();
    }

    private void Release()
    {
        if (_system == IntPtr.Zero)
        {
            return;
        }

        for (int i = 0; i < _entries.Length; i++)
        {
            if (_entries[i].Kind != BodyKind.None)
            {
                RemoveBody(i);
            }
        }

        RemoveStructureBodies();
        foreach (IntPtr shape in _shapes.Values)
        {
            JoltPhysics.Shape_Destroy(shape);
        }

        _shapes.Clear();
        foreach (CrouchShapes crouch in _crouchShapes.Values)
        {
            if (crouch.Shape != IntPtr.Zero)
            {
                JoltPhysics.Shape_Destroy(crouch.Shape);
                JoltPhysics.Shape_Destroy(crouch.Inside);
                JoltPhysics.Shape_Destroy(crouch.Above);
                JoltPhysics.Shape_Destroy(crouch.AboveInside);
            }
        }

        _crouchShapes.Clear();
        foreach (IntPtr box in _boxes.Values)
        {
            JoltPhysics.Shape_Destroy(box);
        }

        _boxes.Clear();
        JoltPhysics.StateRecorderImpl_Destroy(_recorder);
        JoltPhysics.ShapeFilter_Destroy(_shapeFilter);
        JoltPhysics.BodyFilter_Destroy(_bodyFilter);
        JoltPhysics.ObjectLayerFilter_Destroy(_walkingFilter);
        JoltPhysics.BroadPhaseLayerFilter_Destroy(_walkingBroadFilter);
        JoltPhysics.PhysicsSystem_Destroy(_system);
        JoltPhysics.ObjectVsBroadPhaseLayerFilter_Destroy(_layerFilter);
        JoltPhysics.ObjectLayerPairFilter_Destroy(_layerPairs);
        JoltPhysics.BroadPhaseLayerInterface_Destroy(_broadLayers);
        JoltPhysics.JobSystem_Destroy(_jobs);
        JoltPhysics.TempAllocator_Destroy(_memory);
        _system = IntPtr.Zero;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ShouldCollide(void* ignoredBody, uint body) => body == *(uint*)ignoredBody ? 0 : 1;

    /// <summary>Jolt asks twice. The first answer is enough.</summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ShouldCollideLocked(void* ignoredBody, IntPtr body) => 1;

    private static Vec3 ToJolt(Vector3 value) => new() { X = value.X, Y = value.Y, Z = value.Z };

    private static RVec3 ToJoltPosition(Vector3 value) => new() { X = value.X, Y = value.Y, Z = value.Z };

    private static Quat ToJolt(Quaternion value) => new() { X = value.X, Y = value.Y, Z = value.Z, W = value.W };

    private static Vector3 FromJolt(Vec3 value) => new(value.X, value.Y, value.Z);

    /// <summary>The Jolt side of one object. Only a convenience: all of it can be worked out again from the state block.</summary>
    private struct Entry
    {
        public DatumHandle Handle;
        public BodyKind Kind;
        public Tag Tag;
        public IntPtr Character;

        /// <summary>True while a biped has its crouched shape.</summary>
        public bool IsCrouched;

        /// <summary>The shape that is this body's alone, or nothing if it uses one that every object of its tag shares.</summary>
        public IntPtr OwnShape;
    }

    /// <summary>The shapes one kind of biped needs for crouching. All nothing for one that is no shorter crouched.</summary>
    private struct CrouchShapes
    {
        public IntPtr Shape;
        public IntPtr Inside;
        public IntPtr Above;
        public IntPtr AboveInside;
    }

    /// <summary>Jolt needs setting up once for the whole program.</summary>
    private static class JoltLibrary
    {
        static JoltLibrary()
        {
            JoltPhysics.RegisterDefaultAllocator();
            JoltPhysics.Init();
            JoltPhysics.CreateFactory();
            JoltPhysics.RegisterTypes();
        }

        /// <summary>Calling anything here runs the setup above, once, whichever thread gets there first.</summary>
        public static void EnsureReady()
        {
        }
    }
}
