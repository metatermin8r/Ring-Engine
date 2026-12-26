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

    /// <summary>The live machine made from one of the level's placements, or none.</summary>
    internal DatumHandle FindPlaced(int placement)
    {
        foreach (DatumHandle details in Pool)
        {
            DatumHandle machine = Pool.Get(details).Object;
            if (_world.Objects.Get(machine).Placement == placement)
            {
                return machine;
            }
        }

        return DatumHandle.None;
    }

    /// <summary>Tells a machine how open to be. It goes there at its own speed, or at once.</summary>
    /// <returns>False if that is not a machine.</returns>
    internal bool SetPosition(DatumHandle handle, float position, bool isImmediate)
    {
        if (!IsDevice(handle))
        {
            return false;
        }

        // One that shares its position with a group tells the group, and everything in the group follows.
        if (FindGroups(handle).Position is >= 0 and int group)
        {
            SetGroup(group, position, isImmediate);
            return true;
        }

        ref DeviceData device = ref Pool.Get(_world.Objects.Get(handle).Details);
        device.DesiredPosition = Math.Clamp(position, 0, 1);
        (device.PaceTop, device.PaceIn, device.PaceOut) = (0, 0, 0);
        if (isImmediate)
        {
            (device.Position, device.Speed) = (device.DesiredPosition, 0);
            Block(ref device, (DeviceMachineTag)_world.Objects.GetDefinition(handle));
        }

        return true;
    }

    /// <summary>
    /// Has a platform go by another of its clips from now on: Halo's position track.
    /// The new clip is measured from where the machine stands at this moment, and it
    /// starts at the beginning of it. So one walk can follow another, each picking up
    /// where the last one left it. The name is the clip's, and <c>device position</c>
    /// goes back to the usual one.
    /// </summary>
    /// <returns>False if that is not a platform, or it has no clip of that name that takes it anywhere.</returns>
    internal bool SetTrack(DatumHandle handle, string name)
    {
        if (!IsDevice(handle) || _world.Objects.GetDefinition(handle) is not DeviceMachineTag { MachineType: MachineType.Platform } tag
            || tag.AnimationGraph.Tag is not AnimationGraphTag graph || graph.FindDeviceTrack(name) is not (>= 0 and int track))
        {
            return false;
        }

        ObjectData body = _world.Objects.Get(handle);
        ref DeviceData device = ref Pool.Get(body.Details);
        (device.Home, device.HomeRotation, device.Track) = (body.Position, body.Rotation, track);
        (device.Position, device.DesiredPosition, device.Speed) = (0, 0, 0);
        (device.PaceTop, device.PaceIn, device.PaceOut) = (0, 0, 0);
        return true;
    }

    /// <summary>
    /// Sends a machine to a position over a time that a script gives, in place of its
    /// tag's: Halo's <c>device_animate_position</c>. The time is for this move, from
    /// wherever it is now. Part of it is spent getting up to speed and part slowing
    /// down. This is how a script walks a machine along a path at a pace of its own
    /// choosing. A machine that takes its position from a device group is moved by
    /// itself all the same, and the group is left as it was.
    /// </summary>
    /// <returns>False if that is not a machine.</returns>
    internal bool Animate(DatumHandle handle, float position, float time, float accelerate, float decelerate)
    {
        if (!IsDevice(handle))
        {
            return false;
        }

        ref DeviceData device = ref Pool.Get(_world.Objects.Get(handle).Details);
        device.DesiredPosition = Math.Clamp(position, 0, 1);
        float gap = MathF.Abs(device.DesiredPosition - device.Position);
        time = Math.Max(time, EngineInfo.SecondsPerTick);
        float rise = Math.Clamp(accelerate, 0, time / 2);
        float fall = Math.Clamp(decelerate, 0, time / 2);
        (device.PaceTop, device.PaceIn, device.PaceOut) = (gap / (time - (rise + fall) / 2), rise, fall);
        return true;
    }

    // ---- Platforms ----

    /// <summary>How far into a platform someone has to be to count as caught by it. Someone it is only pushing along is not this far in.</summary>
    private const float CrushDepth = 0.2f;

    /// <summary>True for a machine that is in the way at every position: a switch, or a platform.</summary>
    internal static bool IsAlwaysSolid(DeviceMachineTag tag) =>
        tag.ControlType != ControlType.None || tag.MachineType == MachineType.Platform;

    /// <summary>
    /// Where a machine is for the position it has: at its home, or for a platform, that far along its travel,
    /// and as far down as it has buckled.
    /// </summary>
    internal Vector3 FindPlace(in DeviceData device, DeviceMachineTag tag) =>
        tag.MachineType == MachineType.Platform
            ? device.Home + Vector3.Transform(FindOffset(tag, device.Position, device.Track), device.HomeRotation) - new Vector3(0, FindSink(device, tag), 0)
            : device.Home;

    /// <summary>How far down a machine that has buckled is now, in meters. It eases into and out of each end.</summary>
    public static float FindSink(in DeviceData device, DeviceMachineTag tag) =>
        device.Buckle <= 0 ? 0 : tag.BuckleDepth * (device.Buckle * device.Buckle * (3 - 2 * device.Buckle));

    // ---- Legs that give way ----

    /// <summary>A shot that lands this near a leg, outside it, still counts as hitting it.</summary>
    private const float LegMargin = 0.3f;

    private Span<float> DamageOf(DatumHandle details) =>
        _world.State.MachineDamage.Items.Slice(details.Index * DeviceMachineTag.MaxCollisionBoxes, DeviceMachineTag.MaxCollisionBoxes);

    /// <summary>
    /// Hurts a machine. Only its extra boxes with health of their own can be hurt, such as the legs of one that
    /// walks, and when one has taken all it can the machine buckles: it sinks, stays down a while and gets
    /// up again whole, as Halo 3's Scarab does when its legs are shot. A hit in one place hurts the box it
    /// landed on or next to. Anything else hurts the nearest.
    /// </summary>
    internal void Hurt(DatumHandle machine, in DamageHit hit)
    {
        if (!_world.Objects.Exists(machine) || _world.Objects.GetDefinition(machine) is not DeviceMachineTag tag || tag.BuckleDepth <= 0)
        {
            return;
        }

        ObjectData body = _world.Objects.Get(machine);
        ref DeviceData device = ref Pool.Get(body.Details);
        if (device.BucklePhase != 0)
        {
            return;
        }

        Vector3 local = Vector3.Transform(hit.Point - body.Position, Quaternion.Conjugate(body.Rotation));
        (int box, float nearest) = (-1, float.MaxValue);
        for (int i = 0; i < tag.CollisionBoxes.Count; i++)
        {
            MachineCollisionBox leg = tag.CollisionBoxes[i];
            Vector3 outside = Vector3.Max(Vector3.Abs(local - leg.Position) - leg.Size / 2, Vector3.Zero);
            float distance = outside.Length();
            if (leg.Health > 0 && distance < nearest && (!hit.IsDirect || distance <= LegMargin))
            {
                (box, nearest) = (i, distance);
            }
        }

        if (box < 0)
        {
            return;
        }

        Span<float> damage = DamageOf(body.Details);
        damage[box] += Math.Max(hit.Amount, 0);
        if (damage[box] >= tag.CollisionBoxes[box].Health)
        {
            StartBuckle(ref device, tag, box);
        }
    }

    /// <summary>Hurts each leg of every machine that an explosion reaches, by how near the leg is to it.</summary>
    internal void Blast(DamageEffectTag effect, Vector3 center, float scale)
    {
        foreach (DatumHandle details in Pool)
        {
            DeviceData device = Pool.Get(details);
            if (_world.Objects.GetDefinition(device.Object) is not DeviceMachineTag { BuckleDepth: > 0 } tag)
            {
                continue;
            }

            ObjectData body = _world.Objects.Get(device.Object);
            for (int i = 0; i < tag.CollisionBoxes.Count; i++)
            {
                MachineCollisionBox leg = tag.CollisionBoxes[i];
                Vector3 middle = body.Position + Vector3.Transform(leg.Position, body.Rotation);
                float distance = Math.Max(Vector3.Distance(middle, center) - Math.Min(leg.Size.X, leg.Size.Z) / 2, 0);
                if (leg.Health > 0 && distance < effect.Radius)
                {
                    Hurt(device.Object, new DamageHit { Effect = effect, Amount = Damage.Pick(_world, effect, 1 - distance / effect.Radius) * scale, Point = middle, IsDirect = true });
                }
            }
        }
    }

    /// <summary>
    /// The nearest leg that can still be shot out of a machine that is standing, as somewhere to shoot: the
    /// middle of the box. False for a machine that cannot buckle, or is down already.
    /// </summary>
    internal bool TryFindLeg(DatumHandle machine, Vector3 from, out Vector3 leg)
    {
        leg = default;
        if (!_world.Objects.Exists(machine) || _world.Objects.GetDefinition(machine) is not DeviceMachineTag { BuckleDepth: > 0 } tag
            || Get(machine).BucklePhase != 0)
        {
            return false;
        }

        ObjectData body = _world.Objects.Get(machine);
        float nearest = float.MaxValue;
        for (int i = 0; i < tag.CollisionBoxes.Count; i++)
        {
            Vector3 middle = body.Position + Vector3.Transform(tag.CollisionBoxes[i].Position, body.Rotation);
            if (tag.CollisionBoxes[i].Health > 0 && Vector3.DistanceSquared(middle, from) < nearest)
            {
                (leg, nearest) = (middle, Vector3.DistanceSquared(middle, from));
            }
        }

        return nearest < float.MaxValue;
    }

    private void StartBuckle(ref DeviceData device, DeviceMachineTag tag, int box)
    {
        // It stops where it is, and goes on from there once it is up.
        (device.BucklePhase, device.BuckleTicks, device.Speed) = (1, 0, 0);
        if (box >= 0 && tag.BuckleEffect.Slot is TagSlot effect)
        {
            ObjectData body = _world.Objects.Get(device.Object);
            _world.Effects.Create(effect, body.Position + Vector3.Transform(tag.CollisionBoxes[box].Position, body.Rotation), Vector3.UnitY);
        }
    }

    /// <summary>Makes a machine buckle as if a leg had given way. False if it is not one that can, or is down already.</summary>
    internal bool Buckle(DatumHandle machine)
    {
        if (!_world.Objects.Exists(machine) || _world.Objects.GetDefinition(machine) is not DeviceMachineTag { BuckleDepth: > 0 } tag)
        {
            return false;
        }

        ref DeviceData device = ref Pool.Get(_world.Objects.Get(machine).Details);
        if (device.BucklePhase != 0)
        {
            return false;
        }

        StartBuckle(ref device, tag, -1);
        return true;
    }

    /// <summary>How far a machine has buckled, from 0 for standing to 1 for all the way down.</summary>
    public float GetBuckle(DatumHandle machine) =>
        _world.Objects.Exists(machine) && _world.Objects.Get(machine).Type == ObjectType.DeviceMachine ? Get(machine).Buckle : 0;

    /// <summary>Moves a machine that has buckled on by a tick: down, then waiting, then up, with its legs whole again at the end.</summary>
    private void StepBuckle(ref DeviceData device, DeviceMachineTag tag, DatumHandle details)
    {
        const float Tick = EngineInfo.SecondsPerTick;
        switch (device.BucklePhase)
        {
            case 1:
                device.Buckle = tag.BuckleLowerTime > Tick ? Math.Min(device.Buckle + Tick / tag.BuckleLowerTime, 1) : 1;
                (device.BucklePhase, device.BuckleTicks) = device.Buckle >= 1 ? (2, 0) : (1, 0);
                break;
            case 2:
                device.BuckleTicks++;
                device.BucklePhase = device.BuckleTicks >= EngineInfo.ToTicks(tag.FindBucklePause(_world.Difficulty)) ? 3 : 2;
                break;
            case 3:
                device.Buckle = tag.BuckleRaiseTime > Tick ? Math.Max(device.Buckle - Tick / tag.BuckleRaiseTime, 0) : 0;
                if (device.Buckle <= 0)
                {
                    (device.BucklePhase, device.BuckleTicks) = (0, 0);
                    DamageOf(details).Clear();
                }

                break;
        }
    }

    /// <summary>How fast a platform is moving through the level now, in meters a second: where it will be a moment on, less where it is.</summary>
    internal Vector3 FindVelocity(in DeviceData device, DeviceMachineTag tag)
    {
        const float Step = 0.001f;
        if (device.Speed == 0 || tag.MachineType != MachineType.Platform)
        {
            return Vector3.Zero;
        }

        float ahead = Math.Clamp(device.Position + MathF.Sign(device.Speed) * Step, 0, 1);
        Vector3 gone = FindOffset(tag, ahead, device.Track) - FindOffset(tag, device.Position, device.Track);
        return ahead == device.Position ? Vector3.Zero : Vector3.Transform(gone, device.HomeRotation) * (MathF.Abs(device.Speed) / MathF.Abs(ahead - device.Position));
    }

    /// <summary>
    /// How far a platform has turned when it is this open, from how it was placed.
    /// Only one that goes where its clip takes it turns at all, and only if the clip
    /// turns its first bone: a machine that walks a path, as Halo 2's Scarab does.
    /// </summary>
    /// <param name="track">Which of its clips it is going by: see <see cref="DeviceData.Track"/>.</param>
    public static Quaternion FindTurn(DeviceMachineTag tag, float position, int track = 0) =>
        tag.MachineType == MachineType.Platform && tag.AnimationGraph.Tag is AnimationGraphTag graph
            ? graph.FindDeviceTurn(position, track)
            : Quaternion.Identity;

    /// <summary>How a machine is turned for the position it has: as it was placed, and then as its path has turned it.</summary>
    internal static Quaternion FindRotation(in DeviceData device, DeviceMachineTag tag) =>
        Quaternion.Normalize(device.HomeRotation * FindTurn(tag, device.Position, device.Track));

    /// <summary>
    /// How far a platform is from where it was placed when it is this open, in its own
    /// directions. As in Halo, it goes where its device position clip takes its first
    /// bone. That comes from a list the importer leaves on the animation graph, so no
    /// clip is read here. One whose clip does not move that bone, or with no clip,
    /// goes in a straight line to the end of its travel.
    /// </summary>
    /// <param name="track">Which of its clips it is going by: see <see cref="DeviceData.Track"/>.</param>
    public static Vector3 FindOffset(DeviceMachineTag tag, float position, int track = 0) =>
        tag.AnimationGraph.Tag is AnimationGraphTag graph && graph.TryFindDeviceOffset(position, out Vector3 offset, track)
            ? offset
            : tag.Travel * Math.Clamp(position, 0, 1);

    /// <summary>True if a machine's model already shows how far it has travelled, because its clip is what it travels by.</summary>
    public static bool FollowsClip(DeviceMachineTag tag) =>
        tag.MachineType == MachineType.Platform && tag.AnimationGraph.Tag is AnimationGraphTag graph && graph.TryFindDeviceOffset(1, out _);

    /// <summary>
    /// Moves a platform to where its position puts it. An early mover does so as a
    /// vehicle does, which carries whoever and whatever stands on it, as in Halo 2.
    /// Any other is simply put there, and leaves them behind. If someone is caught
    /// in its way it does what its tag says, as Halo 2's machines do: it holds
    /// still and hurts them until they are out of the way or dead, or it turns back.
    /// </summary>
    /// <param name="before">The position it had before this tick moved it.</param>
    /// <param name="sunk">How far it had buckled before this tick.</param>
    private void Travel(ref DeviceData device, DeviceMachineTag tag, float before, float sunk)
    {
        ref ObjectData body = ref _world.State.Objects.Get(device.Object);
        Vector3 place = FindPlace(device, tag);
        Quaternion turned = FindRotation(device, tag);
        if (place == body.Position && turned == body.Rotation)
        {
            // An early mover's body is told every tick where to be, or it would coast on at the speed it last had.
            if ((tag.MachineFlags & MachineFlags.EarlyMover) != 0 && device.IsSolid != 0)
            {
                _world.Physics.MoveVehicle(device.Object);
            }

            return;
        }

        if (Crush(tag, body, place))
        {
            // It does not move this tick.
            (device.Position, device.Speed, device.Buckle) = (before, 0, sunk);
            if (tag.CollisionResponse == CollisionResponse.ReverseDirections)
            {
                // Back to whichever end it was coming from, and anything that shares its position goes with it.
                float back = device.DesiredPosition > before ? 0 : 1;
                if (FindGroups(device.Object).Position is >= 0 and int group)
                {
                    SetGroup(group, back, isImmediate: false);
                }

                device.DesiredPosition = back;
            }

            return;
        }

        Vector3 from = body.Position;
        float swing = MathF.IEEERemainder(BipedSystem.FindYaw(turned) - BipedSystem.FindYaw(body.Rotation), MathF.Tau);
        if (swing != 0 && (tag.MachineFlags & MachineFlags.EarlyMover) != 0)
        {
            // Whoever it carries is turned with it, so a rider goes on facing the same way along its deck.
            _world.Bipeds.TurnRiders(body.Position, body.Rotation, tag.Size, null, swing);
        }

        (body.Position, body.Rotation) = (place, turned);
        if ((tag.MachineFlags & MachineFlags.EarlyMover) != 0)
        {
            _world.Physics.MoveVehicle(device.Object);
        }
        else
        {
            _world.Physics.Teleport(device.Object, from);
        }
    }

    /// <summary>
    /// True if a living biped is caught in a platform's way: well inside its shape,
    /// which only happens to someone it has pressed against something, and deeper
    /// still where it is about to be. So it can always back off someone it has
    /// caught. One that pauses deals its crush damage to each of them.
    /// </summary>
    /// <param name="next">Where the platform would be after this tick.</param>
    private bool Crush(DeviceMachineTag tag, in ObjectData body, Vector3 next)
    {
        bool isCaught = false;
        Quaternion undo = Quaternion.Conjugate(body.Rotation);
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            BipedData biped = _world.State.Bipeds.Get(details);
            if (biped.IsDead || biped.IsSeated)
            {
                continue;
            }

            // Caught by its own box, or by any other it is solid as, such as a leg.
            var bipedTag = (BipedTag)_world.Objects.GetDefinition(biped.Object);
            Vector3 place = _world.Objects.Get(biped.Object).Position;
            Vector3 after = Vector3.Transform(place - next, undo);
            Vector3 now = Vector3.Transform(place - body.Position, undo);
            bool isIn = IsDeeper(Vector3.Zero, tag.Size / 2);
            for (int i = 0; i < tag.CollisionBoxes.Count && !isIn; i++)
            {
                isIn = IsDeeper(tag.CollisionBoxes[i].Position, tag.CollisionBoxes[i].Size / 2);
            }

            if (!isIn)
            {
                continue;
            }

            bool IsDeeper(Vector3 middle, Vector3 half)
            {
                float depth = FindDepth(after - middle, half, bipedTag);
                return depth > CrushDepth && depth > FindDepth(now - middle, half, bipedTag);
            }

            isCaught = true;
            if (tag.CollisionResponse == CollisionResponse.PauseUntilCrushed && tag.CrushDamage.Tag is DamageEffectTag damage)
            {
                _world.Bipeds.Hurt(biped.Object, new DamageHit { Effect = damage, Amount = Damage.Pick(_world, damage, 1), Point = place });
            }
        }

        return isCaught;

        // How far inside one of the platform's boxes someone is, by the side they are nearest to getting out of. Negative for outside it.
        static float FindDepth(Vector3 local, Vector3 half, BipedTag caught) => Math.Min(
            half.Y + caught.Size.Y / 2 - MathF.Abs(local.Y),
            Math.Min(half.X + caught.Radius - MathF.Abs(local.X), half.Z + caught.Radius - MathF.Abs(local.Z)));
    }

    // ---- Device groups ----

    /// <summary>How near a switch a player has to be to use it.</summary>
    private const float UseDistance = 2.2f;

    private Span<DeviceGroupData> Groups => _world.State.DeviceGroups.Items;

    /// <summary>Sets every device group to what the level says it starts at.</summary>
    internal void StartLevel()
    {
        Groups.Clear();
        ScenarioTag scenario = _world.Level.Scenario;
        for (int i = 0; i < scenario.DeviceGroups.Count && i < Groups.Length; i++)
        {
            Groups[i] = new DeviceGroupData
            {
                Value = Math.Clamp(scenario.DeviceGroups[i].InitialValue, 0, 1),
                ChangesOnce = (scenario.DeviceGroups[i].Flags & DeviceGroupFlags.CanChangeOnlyOnce) != 0 ? 1 : 0,
            };
        }
    }

    /// <summary>The device groups a machine takes its power and its position from, as its placement says. -1 for none.</summary>
    private (int Power, int Position) FindGroups(DatumHandle handle)
    {
        int placement = _world.Objects.Get(handle).Placement;
        if (placement < 0 || _world.Level.Placements[placement].Source is not MachinePlacement placed)
        {
            return (-1, -1);
        }

        int count = Math.Min(_world.Level.Scenario.DeviceGroups.Count, Groups.Length);
        return ((uint)placed.PowerGroup < (uint)count ? placed.PowerGroup : -1, (uint)placed.PositionGroup < (uint)count ? placed.PositionGroup : -1);
    }

    /// <summary>What a device group is at, from 0 to 1. 0 for one the level does not have.</summary>
    internal float GetGroup(int group) => (uint)group < (uint)Groups.Length ? Groups[group].Value : 0;

    /// <summary>
    /// Changes a device group, as in Halo. Every machine that takes its position
    /// from it heads there, or is there at once. One that takes its power from it
    /// has that much power.
    /// </summary>
    /// <returns>False if the level has no such group, or it may no longer change.</returns>
    internal bool SetGroup(int group, float value, bool isImmediate)
    {
        if ((uint)group >= (uint)Math.Min(_world.Level.Scenario.DeviceGroups.Count, Groups.Length) || Groups[group].ChangesOnce == 2)
        {
            return false;
        }

        value = Math.Clamp(value, 0, 1);
        ref DeviceGroupData data = ref Groups[group];
        data.ChangesOnce = data.ChangesOnce == 1 && value != data.Value ? 2 : data.ChangesOnce;
        data.Value = value;
        if (isImmediate)
        {
            foreach (DatumHandle details in Pool)
            {
                ref DeviceData device = ref Pool.Get(details);
                if (FindGroups(device.Object).Position == group)
                {
                    (device.DesiredPosition, device.Position, device.Speed) = (value, value, 0);
                    Block(ref device, (DeviceMachineTag)_world.Objects.GetDefinition(device.Object));
                }
            }
        }

        return true;
    }

    /// <summary>Says whether a device group may change only once more, as a script can.</summary>
    internal void SetGroupChangesOnce(int group, bool changesOnce)
    {
        if ((uint)group < (uint)Groups.Length)
        {
            Groups[group].ChangesOnce = changesOnce ? 1 : 0;
        }
    }

    /// <summary>The nearest switch a player could use from where a biped stands: one with power, within reach. None if there is none.</summary>
    internal DatumHandle FindControlInReach(DatumHandle biped)
    {
        Vector3 place = _world.Objects.Get(biped).Position;
        DatumHandle nearest = DatumHandle.None;
        float nearestDistance = CanUseSwitches(biped) ? UseDistance : 0;
        foreach (DatumHandle details in Pool)
        {
            ref readonly DeviceData device = ref Pool.Get(details);
            float distance = Vector3.Distance(place, _world.Objects.Get(device.Object).Position);
            if (device.Power > 0 && distance < nearestDistance
                && ((DeviceMachineTag)_world.Objects.GetDefinition(device.Object)).ControlType != ControlType.None)
            {
                (nearest, nearestDistance) = (device.Object, distance);
            }
        }

        return nearest;
    }

    /// <summary>Works a switch as its tag says: the other way, on, off, or to its call value.</summary>
    /// <returns>False if that is not a switch, or it has no power.</returns>
    internal bool Use(DatumHandle handle) =>
        FindUseResult(handle) is float wanted && SetPosition(handle, wanted, isImmediate: false);

    /// <summary>Where using a switch would send it, and so everything that shares its position. Nothing if it is not a switch, or has no power.</summary>
    internal float? FindUseResult(DatumHandle handle)
    {
        if (!IsDevice(handle) || Get(handle).Power <= 0)
        {
            return null;
        }

        var tag = (DeviceMachineTag)_world.Objects.GetDefinition(handle);
        return tag.ControlType switch
        {
            ControlType.ToggleSwitch => Get(handle).DesiredPosition >= 0.5f ? 0 : 1,
            ControlType.OnButton => 1,
            ControlType.OffButton => 0,
            ControlType.CallButton => tag.CallValue,
            _ => null,
        };
    }

    /// <summary>False for a biped whose tag says it never works a switch.</summary>
    internal bool CanUseSwitches(DatumHandle biped) =>
        _world.Objects.GetDefinition(biped) is not BipedTag tag || (tag.Flags & BipedFlags.CannotUseSwitches) == 0;

    /// <summary>How near a switch someone has to be to use it, from their middle to its own.</summary>
    internal const float UseReach = UseDistance;

    /// <summary>
    /// True if a machine shares its position with a switch: then it is worked by its
    /// switches, and by nothing else that a character can do.
    /// </summary>
    /// <param name="mustWork">True to count only switches that have power.</param>
    internal bool HasSwitch(DatumHandle machine, bool mustWork = false)
    {
        int group = FindGroups(machine).Position;
        foreach (DatumHandle details in Pool)
        {
            ref readonly DeviceData other = ref Pool.Get(details);
            if (group >= 0 && other.Object != machine && FindGroups(other.Object).Position == group
                && ((DeviceMachineTag)_world.Objects.GetDefinition(other.Object)).ControlType != ControlType.None
                && (!mustWork || other.Power > 0))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The nearest switch that would send a machine where someone wants it: one that
    /// shares its position, has power, and whose use gives that position. None if
    /// there is none within reach.
    /// </summary>
    /// <param name="wanted">0 for shut or 1 for open.</param>
    /// <param name="from">Where they are, by their middle.</param>
    /// <param name="within">How far off a switch may be.</param>
    internal DatumHandle FindSwitch(DatumHandle machine, float wanted, Vector3 from, float within)
    {
        int group = FindGroups(machine).Position;
        DatumHandle nearest = DatumHandle.None;
        foreach (DatumHandle details in Pool)
        {
            DatumHandle other = Pool.Get(details).Object;
            if (group < 0 || other == machine || FindGroups(other).Position != group || FindUseResult(other) is not float result
                || (result >= 0.5f) != (wanted >= 0.5f))
            {
                continue;
            }

            float distance = Vector3.Distance(from, _world.Objects.Get(other).Position);
            if (distance < within)
            {
                (nearest, within) = (other, distance);
            }
        }

        return nearest;
    }

    /// <summary>Lists every switch that would send a machine where someone wants it, as <see cref="FindSwitch"/> finds the nearest. Returns how many.</summary>
    internal int ListSwitches(DatumHandle machine, float wanted, Span<DatumHandle> switches)
    {
        int group = FindGroups(machine).Position;
        int count = 0;
        foreach (DatumHandle details in Pool)
        {
            DatumHandle other = Pool.Get(details).Object;
            if (group >= 0 && count < switches.Length && other != machine && FindGroups(other).Position == group
                && FindUseResult(other) is float result && (result >= 0.5f) == (wanted >= 0.5f))
            {
                switches[count++] = other;
            }
        }

        return count;
    }

    /// <summary>
    /// Lists the shut doors that are in the way of pathfinding and that a switch would
    /// open: each shares its position with a group, is heading for shut, and is out
    /// of the way once it is open. Returns how many.
    /// </summary>
    internal int ListSwitchedDoors(Span<DatumHandle> doors)
    {
        int count = 0;
        foreach (DatumHandle details in Pool)
        {
            ref readonly DeviceData device = ref Pool.Get(details);
            var tag = (DeviceMachineTag)_world.Objects.GetDefinition(device.Object);
            if (count < doors.Length && tag.MachineType == MachineType.Door && device.IsSolid != 0 && device.DesiredPosition < 0.5f
                && (tag.MachineFlags & MachineFlags.PathfindingObstacle) != 0 && (tag.MachineFlags & MachineFlags.ButNotWhenOpen) != 0
                && FindGroups(device.Object).Position >= 0)
            {
                doors[count++] = device.Object;
            }
        }

        return count;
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
    /// <param name="owners">Filled in with the machine each block is, in step with the blocks. It must be as long as they are.</param>
    internal int ListPathBlocks(Span<Navigation.PathBlock> blocks, float margin, Span<DatumHandle> owners)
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

            // A platform is in the way everywhere between its two ends, at every height it goes through, so
            // that nobody plans a way under a lift that is up. That is one box around where it starts and stops.
            bool isPlatform = tag.MachineType == MachineType.Platform;
            Vector3 gone = isPlatform ? FindOffset(tag, 1) : Vector3.Zero;
            Vector3 middle = isPlatform ? device.Home + Vector3.Transform(gone / 2, placed.Rotation) : placed.Position;
            float reach = MathF.Abs(Vector3.Transform(gone, placed.Rotation).Y) / 2;
            owners[count] = device.Object;
            blocks[count++] = new Navigation.PathBlock(
                new Vector2(middle.X, middle.Z),
                across.LengthSquared() < 1e-6f ? Vector2.UnitX : Vector2.Normalize(across),
                tag.Size.X / 2 + MathF.Abs(gone.X) / 2 + margin, tag.Size.Z / 2 + MathF.Abs(gone.Z) / 2 + 0.05f,
                middle.Y - reach - tag.Size.Y / 2 - 0.5f, middle.Y + reach + tag.Size.Y / 2);
        }

        // And the trigger volumes that keep actors out, such as one laid over ground that hurts. Nothing owns those.
        TagBlock<TriggerVolume> volumes = _world.Level.Scenario.TriggerVolumes;
        int kept = 0;
        for (int i = 0; i < volumes.Count && count < blocks.Length && kept < Navigation.NavigationSystem.MostKeepOuts; i++)
        {
            TriggerVolume volume = volumes[i];
            if (!volume.KeepsActorsOut)
            {
                continue;
            }

            Quaternion turn = Angles.ToQuaternion(volume.Rotation);
            Vector3 middle = volume.Position + Vector3.Transform(volume.Size / 2, turn);
            Vector3 along = Vector3.Transform(Vector3.UnitX, turn);
            var across = new Vector2(along.X, along.Z);
            owners[count] = DatumHandle.None;
            blocks[count++] = new Navigation.PathBlock(
                new Vector2(middle.X, middle.Z), across.LengthSquared() < 1e-6f ? Vector2.UnitX : Vector2.Normalize(across),
                volume.Size.X / 2 + margin, volume.Size.Z / 2 + margin, middle.Y - volume.Size.Y / 2 - 0.5f, middle.Y + volume.Size.Y / 2);
            kept++;
        }

        return count;
    }

    internal void Update()
    {
        foreach (DatumHandle details in Pool)
        {
            ref DeviceData device = ref Pool.Get(details);
            var tag = (DeviceMachineTag)_world.Objects.GetDefinition(device.Object);

            // What it shares with its groups comes first. One that takes its position from a group does not work itself.
            (int power, int position) = FindGroups(device.Object);
            device.Power = power >= 0 ? Groups[power].Value : device.Power;
            device.DesiredPosition = position >= 0 ? Groups[position].Value : device.DesiredPosition;
            if (device.Power > 0)
            {
                if (device.IsAutomatic != 0 && tag.MachineType == MachineType.Door && position < 0)
                {
                    OperateDoor(ref device, tag, (int)details.Index);
                }
                else if (tag.MachineType == MachineType.Platform)
                {
                    OperatePlatform(ref device, tag, position);
                }

                // One that has buckled stays where it was along its way until it is up again.
                float before = device.Position;
                float sunk = device.Buckle;
                if (device.BucklePhase != 0)
                {
                    StepBuckle(ref device, tag, details);
                }
                else
                {
                    Move(ref device, tag);
                }

                if (tag.MachineType == MachineType.Platform)
                {
                    Travel(ref device, tag, before, sunk);
                }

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
    /// Our own rule for a platform, since only Halo's doors work themselves: one with a
    /// return time heads back for shut once it has been fully open that long, whoever
    /// is on it, and takes its device group with it. One that does not operate
    /// automatically stays where it is sent.
    /// </summary>
    private void OperatePlatform(ref DeviceData device, DeviceMachineTag tag, int group)
    {
        if (device.Position < 1 || device.DesiredPosition < 1 || device.IsAutomatic == 0 || tag.ReturnTime <= 0)
        {
            device.OpenTicks = 0;
            return;
        }

        device.OpenTicks++;
        if (device.OpenTicks > EngineInfo.ToTicks(tag.ReturnTime))
        {
            if (group >= 0)
            {
                SetGroup(group, 0, isImmediate: false);
            }

            (device.DesiredPosition, device.OpenTicks) = (0, 0);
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
        bool isPaced = device.PaceTop > 0;
        if (time > Step || isPaced)
        {
            // The fastest it goes, and the speed from which it can still stop in what is left. A script may
            // have set the pace for this move, with its own times for speeding up and for slowing down.
            float top = isPaced ? device.PaceTop : 1 / (time - ease);
            float rise = isPaced ? device.PaceIn : ease;
            float fall = isPaced ? device.PaceOut : ease;
            float pushUp = rise > 0 ? top / rise : float.MaxValue;
            float pushDown = fall > 0 ? top / fall : float.MaxValue;
            // What is left is measured from where this tick will leave it, or it would always brake a tick late.
            float left = Math.Max(MathF.Abs(gap) - MathF.Abs(device.Speed) * Step, 0);
            float wanted = fall > 0 ? Math.Min(top, MathF.Sqrt(2 * pushDown * left)) : top;
            float before = device.Speed;
            float change = wanted * MathF.Sign(gap) - device.Speed;
            float most = MathF.Abs(wanted) > MathF.Abs(before) || change * before < 0
                ? (rise > 0 ? pushUp * Step : float.MaxValue)
                : (fall > 0 ? pushDown * Step : float.MaxValue);
            device.Speed += Math.Clamp(change, -most, most);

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
        if (device.Position == device.DesiredPosition)
        {
            // It has arrived. The next move is at its own pace again unless a script says otherwise.
            (device.PaceTop, device.PaceIn, device.PaceOut) = (0, 0, 0);
        }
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
        // A switch is there whichever way it is thrown, and a platform wherever it has got to. Anything else is only in the way while it is shut.
        bool blocks = device.Position < SolidBelow || IsAlwaysSolid(tag);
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
            // A door does not open for a body, or stay open for one. Nor for whoever's tag says it cannot open doors, as in Halo.
            ref readonly BipedData data = ref _world.State.Bipeds.Get(details);
            Vector3 biped = _world.Objects.Get(data.Object).Position;
            if (!data.IsDead && Vector3.DistanceSquared(center, biped) <= radius * radius
                && (((BipedTag)_world.Objects.GetDefinition(data.Object)).Flags & BipedFlags.CannotOpenDoorsAutomatically) == 0)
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
