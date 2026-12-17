using System.Security.Cryptography;
using Evergine.Bindings.JoltPhysics;

/// <summary>The fixed scene: always built from code, in the same order.</summary>
internal sealed unsafe class World
{
    public const int CrateCount = 200;
    public const uint StateAll = 15;
    public const uint StatePosesAndVelocities = 3; // global + bodies: no contacts or constraints
    private const float Dt = 1f / 60f;
    private const ushort Static = 0, Moving = 1;

    private readonly IntPtr _temp, _jobs, _system, _bodies;
    private readonly uint[] _crates = new uint[CrateCount];
    private readonly uint _paddle;

    public int Tick { get; private set; }
    public uint UpdateErrors { get; private set; }

    /// <param name="threads">0 = run everything on the calling thread.</param>
    public World(int threads)
    {
        JoltPhysics.RegisterDefaultAllocator();
        JoltPhysics.Init();
        JoltPhysics.CreateFactory();
        JoltPhysics.RegisterTypes();
        _temp = JoltPhysics.TempAllocator_Create(64 * 1024 * 1024);
        _jobs = threads == 0
            ? JoltPhysics.JobSystemSingleThreaded_Create(2048)
            : JoltPhysics.JobSystemThreadPool_Create(2048, 8, threads);

        IntPtr broad = JoltPhysics.BroadPhaseLayerInterfaceTable_Create(2, 2);
        JoltPhysics.BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(broad, Static, 0);
        JoltPhysics.BroadPhaseLayerInterfaceTable_MapObjectToBroadPhaseLayer(broad, Moving, 1);
        IntPtr pairs = JoltPhysics.ObjectLayerPairFilterTable_Create(2);
        JoltPhysics.ObjectLayerPairFilterTable_EnableCollision(pairs, Static, Moving);
        JoltPhysics.ObjectLayerPairFilterTable_EnableCollision(pairs, Moving, Moving);
        IntPtr filter = JoltPhysics.ObjectVsBroadPhaseLayerFilterTable_Create(broad, 2, pairs, 2);

        _system = JoltPhysics.PhysicsSystem_Create();
        JoltPhysics.PhysicsSystem_Init(_system, 1024, 0, 8192, 8192, broad, filter, pairs);
        _bodies = JoltPhysics.PhysicsSystem_GetBodyInterface(_system);

        // A walled arena, so crates stay within reach of the paddle.
        AddBox(new(8, 1, 8), new() { Y = -1 }, MotionType.Static);
        AddBox(new(8, 6, 0.5f), new() { Y = 6, Z = 8 }, MotionType.Static);
        AddBox(new(8, 6, 0.5f), new() { Y = 6, Z = -8 }, MotionType.Static);
        AddBox(new(0.5f, 6, 8), new() { X = 8, Y = 6 }, MotionType.Static);
        AddBox(new(0.5f, 6, 8), new() { X = -8, Y = 6 }, MotionType.Static);

        for (int i = 0; i < CrateCount; i++)
        {
            // Small per-crate offsets make the piles topple instead of stacking neatly.
            _crates[i] = AddBox(new(0.4f, 0.4f, 0.4f), new()
            {
                X = (i % 5 - 2) * 1.1f + (i * 7 % 11) * 0.01f,
                Y = 2 + i / 25 * 1.1f,
                Z = (i / 5 % 5 - 2) * 1.1f + (i * 5 % 13) * 0.01f,
            }, MotionType.Dynamic);
        }

        // A few joints between neighbours, of three kinds.
        for (int i = 0; i < 4; i++)
        {
            uint a = _crates[i * 25], b = _crates[i * 25 + 1];
            RVec3 pa, pb; Quat q;
            JoltPhysics.BodyInterface_GetPositionAndRotation(_bodies, a, &pa, &q);
            JoltPhysics.BodyInterface_GetPositionAndRotation(_bodies, b, &pb, &q);
            var mid = new RVec3 { X = (pa.X + pb.X) / 2, Y = (pa.Y + pb.Y) / 2, Z = (pa.Z + pb.Z) / 2 };

            var point = new PointConstraintSettings { Space = ConstraintSpace.WorldSpace, Point1 = mid, Point2 = mid };
            AddJoint(JoltPhysics.PointConstraint_Create(_system, a, b, &point));

            var distance = new DistanceConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace, Point1 = pa, Point2 = pb, MinDistance = 0.9f, MaxDistance = 1.5f,
            };
            AddJoint(JoltPhysics.DistanceConstraint_Create(_system, _crates[i * 25 + 5], _crates[i * 25 + 6], &distance));

            var up = new Vec3 { Y = 1 };
            var side = new Vec3 { X = 1 };
            RVec3 ha, hb;
            JoltPhysics.BodyInterface_GetPositionAndRotation(_bodies, _crates[i * 25 + 10], &ha, &q);
            JoltPhysics.BodyInterface_GetPositionAndRotation(_bodies, _crates[i * 25 + 11], &hb, &q);
            var hm = new RVec3 { X = (ha.X + hb.X) / 2, Y = (ha.Y + hb.Y) / 2, Z = (ha.Z + hb.Z) / 2 };
            var hinge = new HingeConstraintSettings
            {
                Space = ConstraintSpace.WorldSpace, Point1 = hm, Point2 = hm,
                HingeAxis1 = up, HingeAxis2 = up, NormalAxis1 = side, NormalAxis2 = side,
                LimitsMin = -1, LimitsMax = 1, MaxFrictionTorque = 1,
            };
            AddJoint(JoltPhysics.HingeConstraint_Create(_system, _crates[i * 25 + 10], _crates[i * 25 + 11], &hinge));
        }

        _paddle = AddBox(new(6, 0.5f, 0.2f), new() { Y = 0.6f }, MotionType.Kinematic);
        JoltPhysics.PhysicsSystem_OptimizeBroadPhase(_system);
    }

    public int Bodies => (int)JoltPhysics.PhysicsSystem_GetNumBodies(_system);
    public int Constraints => (int)JoltPhysics.PhysicsSystem_GetNumConstraints(_system);
    public int ActiveBodies => (int)JoltPhysics.PhysicsSystem_GetNumActiveBodies(_system, (BodyType)0);

    public void Step()
    {
        // The paddle's path depends only on the tick number.
        float half = (Tick + 1) * Dt * 1.2f / 2;
        JoltPhysics.BodyInterface_MoveKinematic(_bodies, _paddle, new RVec3 { Y = 0.6f },
            new Quat { Y = MathF.Sin(half), W = MathF.Cos(half) }, Dt);
        UpdateErrors |= JoltPhysics.PhysicsSystem_Update(_system, Dt, 1, _temp, _jobs);
        Tick++;
    }

    public byte[] Save(uint flags = StateAll)
    {
        IntPtr recorder = JoltPhysics.StateRecorderImpl_Create();
        JoltPhysics.PhysicsSystem_SaveState(_system, recorder, flags);
        var data = new byte[JoltPhysics.StateRecorderImpl_GetDataSize(recorder)];
        fixed (byte* p = data) JoltPhysics.StateRecorderImpl_CopyData(recorder, p, (ulong)data.Length);
        JoltPhysics.StateRecorderImpl_Destroy(recorder);
        return data;
    }

    public void Restore(byte[] data, int tick)
    {
        IntPtr recorder = JoltPhysics.StateRecorderImpl_Create();
        fixed (byte* p = data) JoltPhysics.StateRecorderImpl_SetData(recorder, p, (ulong)data.Length);
        JoltPhysics.StateRecorderImpl_Rewind(recorder);
        if (!JoltPhysics.PhysicsSystem_RestoreState(_system, recorder))
            throw new InvalidOperationException("Jolt rejected the snapshot.");
        JoltPhysics.StateRecorderImpl_Destroy(recorder);
        Tick = tick;
    }

    /// <summary>Negative control: a nudge far too small to see.</summary>
    public void Nudge()
    {
        Vec3 v = JoltPhysics.BodyInterface_GetLinearVelocity(_bodies, _crates[100]);
        v.X += 1e-5f;
        JoltPhysics.BodyInterface_SetLinearVelocity(_bodies, _crates[100], v);
    }

    /// <summary>
    /// Adds every crate's exact motion to a hash, read through the normal body
    /// API. This does not rely on Jolt's own state recorder being complete.
    /// </summary>
    public void HashMotion(IncrementalHash hash)
    {
        Span<double> v = stackalloc double[13];
        foreach (uint id in _crates)
        {
            RVec3 p; Quat q; Vec3 l, a;
            JoltPhysics.BodyInterface_GetPositionAndRotation(_bodies, id, &p, &q);
            JoltPhysics.BodyInterface_GetLinearAndAngularVelocity(_bodies, id, &l, &a);
            v[0] = p.X; v[1] = p.Y; v[2] = p.Z;
            v[3] = q.X; v[4] = q.Y; v[5] = q.Z; v[6] = q.W;
            v[7] = l.X; v[8] = l.Y; v[9] = l.Z;
            v[10] = a.X; v[11] = a.Y; v[12] = a.Z;
            hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(v));
        }
    }

    /// <summary>Counts crates still inside the arena and moving noticeably.</summary>
    public (int Inside, int Moving) Census()
    {
        int inside = 0, moving = 0;
        foreach (uint id in _crates)
        {
            RVec3 p; Quat q; Vec3 l, a;
            JoltPhysics.BodyInterface_GetPositionAndRotation(_bodies, id, &p, &q);
            JoltPhysics.BodyInterface_GetLinearAndAngularVelocity(_bodies, id, &l, &a);
            if (Math.Abs(p.X) < 8 && Math.Abs(p.Z) < 8 && p.Y > 0 && p.Y < 12) inside++;
            if (l.X * l.X + l.Y * l.Y + l.Z * l.Z > 0.01f) moving++;
        }
        return (inside, moving);
    }

    private uint AddBox(Vec3Args half, RVec3 position, MotionType motion)
    {
        BodyCreationSettings s = default;
        JoltPhysics.BodyCreationSettings_SetDefault(&s);
        s.Position = position;
        s.Rotation = new Quat { W = 1 };
        s.MotionType = motion;
        s.ObjectLayer = motion == MotionType.Static ? Static : Moving;
        s.Shape = JoltPhysics.BoxShape_Create(new Vec3 { X = half.X, Y = half.Y, Z = half.Z }, 0.05f);
        uint id = JoltPhysics.BodyInterface_CreateBody(_bodies, &s);
        JoltPhysics.BodyInterface_AddBody(_bodies, id, motion == MotionType.Static ? Activation.DontActivate : Activation.Activate);
        return id;
    }

    private void AddJoint(IntPtr joint)
    {
        if (joint == IntPtr.Zero) throw new InvalidOperationException("Joint creation failed.");
        JoltPhysics.PhysicsSystem_AddConstraint(_system, joint);
    }

    private readonly record struct Vec3Args(float X, float Y, float Z);
}
