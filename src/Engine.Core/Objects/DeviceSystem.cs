using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// Opens and closes doors. Each has a position from 0, shut, to 1, open, and a
/// position it is heading for, as Halo's devices do. Where its parts are drawn is
/// looked up from that when it is drawn, and never here.
/// </summary>
public sealed class DeviceSystem
{
    /// <summary>
    /// A door blocks the way while it is less open than this. Nothing here collides
    /// bone by bone, so a door is one simple shape that is either in the way or not.
    /// </summary>
    public const float SolidBelow = 0.5f;

    /// <summary>A door looks for someone to open for this often, each on a tick of its own, as in Halo.</summary>
    private const int TicksBetweenLooks = 4;

    /// <summary>What a door's count of ticks spent open starts from when someone sets it off, as in Halo.</summary>
    private const int OpenTicksAtStart = -3;

    /// <summary>Nearer than this to where it is heading, a door is there.</summary>
    private const float Near = 0.002f;

    private readonly World _world;

    internal DeviceSystem(World world) => _world = world;

    private DatumPool<DeviceData> Pool => _world.State.Devices;

    /// <summary>True if an object exists and is a machine.</summary>
    public bool IsDevice(DatumHandle handle) =>
        _world.Objects.Exists(handle) && _world.Objects.Get(handle).Type == ObjectType.DeviceMachine;

    /// <summary>The rest of a machine's state. Check <see cref="IsDevice"/> first.</summary>
    public DeviceData Get(DatumHandle handle) => Pool.Get(_world.Objects.Get(handle).Details);

    /// <summary>Tells a machine how open to be. It goes there at its own speed, or at once.</summary>
    /// <returns>False if that is not a machine.</returns>
    internal bool SetPosition(DatumHandle handle, float position, bool isImmediate)
    {
        if (!IsDevice(handle))
        {
            return false;
        }

        ref DeviceData device = ref Pool.Get(_world.Objects.Get(handle).Details);
        device.DesiredPosition = Math.Clamp(position, 0, 1);
        if (isImmediate)
        {
            (device.Position, device.Speed) = (device.DesiredPosition, 0);
            Block(ref device, (DeviceMachineTag)_world.Objects.GetDefinition(handle));
        }

        return true;
    }

    /// <returns>False if that is not a machine.</returns>
    internal bool SetPower(DatumHandle handle, float power)
    {
        if (!IsDevice(handle))
        {
            return false;
        }

        Pool.Get(_world.Objects.Get(handle).Details).Power = Math.Clamp(power, 0, 1);
        return true;
    }

    /// <summary>Lets a door open and close by itself, or stops it.</summary>
    /// <returns>False if that is not a machine.</returns>
    internal bool SetAutomatic(DatumHandle handle, bool isAutomatic)
    {
        if (!IsDevice(handle))
        {
            return false;
        }

        Pool.Get(_world.Objects.Get(handle).Details).IsAutomatic = isAutomatic ? 1 : 0;
        return true;
    }

    /// <summary>
    /// Lists the machines that nobody should plan a way through right now, as Halo's
    /// flags have it: every one marked as an obstacle, unless it is marked as not one
    /// when open and is open enough to walk through. Returns how many.
    /// </summary>
    /// <param name="margin">How much wider than itself each counts as, so that nobody plans to squeeze past its end.</param>
    internal int ListPathBlocks(Span<Navigation.PathBlock> blocks, float margin)
    {
        int count = 0;
        foreach (DatumHandle details in Pool)
        {
            DeviceData device = Pool.Get(details);
            var tag = (DeviceMachineTag)_world.Objects.GetDefinition(device.Object);
            bool isOpen = device.IsSolid == 0;
            if ((tag.MachineFlags & MachineFlags.PathfindingObstacle) == 0
                || ((tag.MachineFlags & MachineFlags.ButNotWhenOpen) != 0 && isOpen) || count == blocks.Length)
            {
                continue;
            }

            ObjectData placed = _world.Objects.Get(device.Object);
            Vector3 along = Vector3.Transform(Vector3.UnitX, placed.Rotation);
            var across = new Vector2(along.X, along.Z);
            blocks[count++] = new Navigation.PathBlock(
                new Vector2(placed.Position.X, placed.Position.Z),
                across.LengthSquared() < 1e-6f ? Vector2.UnitX : Vector2.Normalize(across),
                tag.Size.X / 2 + margin, tag.Size.Z / 2 + 0.05f,
                placed.Position.Y - tag.Size.Y / 2 - 0.5f, placed.Position.Y + tag.Size.Y / 2);
        }

        return count;
    }

    internal void Update()
    {
        foreach (DatumHandle details in Pool)
        {
            ref DeviceData device = ref Pool.Get(details);
            var tag = (DeviceMachineTag)_world.Objects.GetDefinition(device.Object);
            if (device.Power > 0)
            {
                if (device.IsAutomatic != 0 && tag.MachineType == MachineType.Door)
                {
                    OperateDoor(ref device, tag, (int)details.Index);
                }

                Move(ref device, tag);
                MakeEffects(ref device, tag);
            }

            Block(ref device, tag);
        }
    }

    /// <summary>
    /// Halo's rule for a door: it heads for open while a living biped is inside its
    /// radius, and for shut once it has been fully open for its open time.
    /// </summary>
    private void OperateDoor(ref DeviceData device, DeviceMachineTag tag, int slot)
    {
        if ((_world.Tick + slot) % TicksBetweenLooks == 0 && IsSomeoneNear(device, tag.ActivationRadius))
        {
            (device.DesiredPosition, device.OpenTicks) = (1, OpenTicksAtStart);
        }
        else if (device.Position >= 1 && device.DesiredPosition >= 1)
        {
            // While someone stays near, the count is set back before it can get this far.
            device.OpenTicks++;
            if (device.OpenTicks > EngineInfo.ToTicks(tag.DoorOpenTime))
            {
                device.DesiredPosition = 0;
            }
        }
    }

    /// <summary>
    /// Moves position towards where it is heading. The whole way takes the tag's
    /// transition time, of which its acceleration time is spent getting up to speed
    /// and as much again slowing down.
    /// </summary>
    private void Move(ref DeviceData device, DeviceMachineTag tag)
    {
        float gap = device.DesiredPosition - device.Position;
        if (gap == 0 && device.Speed == 0)
        {
            return;
        }

        const float Step = EngineInfo.SecondsPerTick;
        float time = tag.PositionTransitionTime;
        float ease = Math.Min(tag.PositionAccelerationTime, time / 2);
        float next = device.DesiredPosition;
        if (time > Step)
        {
            // The fastest it goes, and the speed from which it can still stop in what is left.
            float top = 1 / (time - ease);
            float push = ease > 0 ? top / ease : float.MaxValue;
            // What is left is measured from where this tick will leave it, or it would always brake a tick late.
            float left = Math.Max(MathF.Abs(gap) - MathF.Abs(device.Speed) * Step, 0);
            float wanted = ease > 0 ? Math.Min(top, MathF.Sqrt(2 * push * left)) : top;
            float most = ease > 0 ? push * Step : float.MaxValue;
            float before = device.Speed;
            device.Speed += Math.Clamp(wanted * MathF.Sign(gap) - device.Speed, -most, most);

            // It covers the average of the speed it had and the speed it has, which keeps the whole way to the tag's time.
            next = device.Position + (before + device.Speed) / 2 * Step;
            if (MathF.Abs(device.DesiredPosition - next) < Near || (device.DesiredPosition - next) * gap < 0)
            {
                next = device.DesiredPosition;
            }
        }

        // It will not shut on someone. It waits, as open as it can be and still be in the way of nobody.
        bool waits = device.IsSolid == 0 && device.Position >= SolidBelow && next < SolidBelow && IsSomeoneInside(device, tag);
        if (waits)
        {
            next = SolidBelow;
        }

        device.Speed = waits || next == device.DesiredPosition ? 0 : device.Speed;
        device.Position = Math.Clamp(next, 0, 1);
    }

    /// <summary>Makes the effect for starting to open, starting to close, or having finished either.</summary>
    private void MakeEffects(ref DeviceData device, DeviceMachineTag tag)
    {
        int motion = MathF.Sign(device.DesiredPosition - device.Position);
        if (motion == device.Motion)
        {
            return;
        }

        TagReference<EffectTag> effect = motion > 0 ? tag.Open : motion < 0 ? tag.Close : device.Motion > 0 ? tag.Opened : tag.Closed;
        _world.Effects.Create(effect.Slot, _world.Objects.Get(device.Object).Position, Vector3.UnitY);
        device.Motion = motion;
    }

    /// <summary>
    /// Puts a door in the way, or takes it out, as it passes <see cref="SolidBelow"/>.
    /// It is never put in the way of a biped that is standing in it.
    /// </summary>
    private void Block(ref DeviceData device, DeviceMachineTag tag)
    {
        bool blocks = device.Position < SolidBelow;
        if (blocks == (device.IsSolid != 0) || (blocks && IsSomeoneInside(device, tag)))
        {
            return;
        }

        // Its body is made from this, so it has to be right before the body is asked for.
        device.IsSolid = blocks ? 1 : 0;
        if (blocks)
        {
            _world.Physics.Add(device.Object);
        }
        else
        {
            _world.Physics.Remove(device.Object);
        }
    }

    private bool IsSomeoneNear(in DeviceData device, float radius)
    {
        Vector3 center = _world.Objects.Get(device.Object).Position;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            // A door does not open for a body, or stay open for one.
            ref readonly BipedData data = ref _world.State.Bipeds.Get(details);
            Vector3 biped = _world.Objects.Get(data.Object).Position;
            if (!data.IsDead && Vector3.DistanceSquared(center, biped) <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True if any biped's body overlaps the machine's shape.</summary>
    private bool IsSomeoneInside(in DeviceData device, DeviceMachineTag tag)
    {
        ObjectData machine = _world.Objects.Get(device.Object);
        Quaternion undo = Quaternion.Conjugate(machine.Rotation);
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            // A body is not in anything's way.
            if (_world.State.Bipeds.Get(details).IsDead)
            {
                continue;
            }

            // Measured in the machine's own space, where its shape is upright and centered.
            DatumHandle handle = _world.State.Bipeds.Get(details).Object;
            var body = (BipedTag)_world.Objects.GetDefinition(handle);
            Vector3 offset = Vector3.Transform(_world.Objects.Get(handle).Position - machine.Position, undo);
            Vector3 reach = tag.Size / 2 + new Vector3(body.Radius, body.Height / 2, body.Radius);
            if (MathF.Abs(offset.X) < reach.X && MathF.Abs(offset.Y) < reach.Y && MathF.Abs(offset.Z) < reach.Z)
            {
                return true;
            }
        }

        return false;
    }
}
