using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>
/// Gets actors into vehicles: on a script's orders, or by themselves into one a
/// script has opened to them. Each keeps the vehicle and the seat it is making for
/// on its own record in the state block, as Halo 3 does, so that being stopped on
/// the way loses nothing and a checkpoint keeps it. Driving is not here: a driver
/// goes where it would have walked, and navigation works the vehicle to get it there.
/// </summary>
internal sealed class Riding(World world, Squads squads)
{
    /// <summary>How often an actor with nothing to do looks for a vehicle it may get into.</summary>
    internal const int TicksBetweenLooks = 30;

    /// <summary>With less of its health left than this, a vehicle is not worth being in: actors get out of it, and do not get in.</summary>
    internal const float HealthToAbandon = 0.25f;

    /// <summary>How far the vehicle may have moved before an actor on its way to it looks for a new way.</summary>
    private const float Moved = 1.5f;

    /// <summary>How far from a vehicle's side an actor stands to get in, and how near its middle line a seat is reached from an end.</summary>
    private const float StandOff = 0.9f;
    private const float OnTheMiddleLine = 0.25f;

    private Span<ActorData> Actors => world.State.Actors.Items;

    // ---- What scripts ask ----

    /// <summary>
    /// Sends the actors of an encounter or squad to get into a vehicle, each to an
    /// empty seat whose label has some text in it that nobody else is making for.
    /// One already on its way to a vehicle carries on, unless this overrides that.
    /// A vehicle that is tipped over is not gone to.
    /// </summary>
    internal void Order(int ai, DatumHandle vehicle, string label, bool overrides)
    {
        if (!world.Vehicles.IsUpright(vehicle))
        {
            return;
        }

        var tag = (VehicleTag)world.Objects.GetDefinition(vehicle);
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            ref readonly BipedData biped = ref world.State.Bipeds.Get(details);
            if (!squads.IsIn(actor, ai) || biped.IsSeated || (!actor.VehicleGoal.IsNone && !overrides))
            {
                continue;
            }

            actor.VehicleGoal = DatumHandle.None;
            for (int seat = 0; seat < tag.Seats.Count; seat++)
            {
                if ((label.Length == 0 || tag.Seats[seat].Label.Contains(label, StringComparison.OrdinalIgnoreCase)) && IsFree(vehicle, seat))
                {
                    (actor.VehicleGoal, actor.SeatGoal) = (vehicle, seat + 1);
                    break;
                }
            }
        }
    }

    /// <summary>How many actors are on their way to get into a vehicle.</summary>
    internal int CountGoing(DatumHandle vehicle)
    {
        int count = 0;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            count += Actors[details.Index] is { IsActive: true } actor && actor.VehicleGoal == vehicle && !vehicle.IsNone ? 1 : 0;
        }

        return count;
    }

    /// <summary>Has the actors of an encounter or squad get out of whatever they are in, and give up getting into anything.</summary>
    internal void ExitAll(int ai)
    {
        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref ActorData actor = ref Actors[details.Index];
            if (squads.IsIn(actor, ai))
            {
                actor.VehicleGoal = DatumHandle.None;
                world.Vehicles.Exit(world.State.Bipeds.Get(details).Object);
            }
        }
    }

    /// <summary>True if an actor is on its way to a seat.</summary>
    internal bool IsClaimed(DatumHandle vehicle, int seat) => world.Vehicles.Get(vehicle).Riders[seat].IsNone && !IsFree(vehicle, seat);

    /// <summary>True if a seat is empty and no actor is on its way to it.</summary>
    private bool IsFree(DatumHandle vehicle, int seat)
    {
        if (!world.Vehicles.Get(vehicle).Riders[seat].IsNone)
        {
            return false;
        }

        foreach (DatumHandle details in world.State.Bipeds)
        {
            ref readonly ActorData other = ref Actors[details.Index];
            if (other.IsActive && other.VehicleGoal == vehicle && other.SeatGoal == seat + 1)
            {
                return false;
            }
        }

        return true;
    }

    // ---- What an actor does about it ----

    /// <summary>
    /// Gets an actor out of a vehicle that is about to be destroyed, as Halo 2's
    /// get out when danger comes near. It will not get back into it.
    /// </summary>
    internal void Abandon(ref ActorData actor, in BipedData biped)
    {
        if (biped.IsSeated && world.Vehicles.FindHealth(biped.Vehicle) < HealthToAbandon)
        {
            actor.VehicleGoal = DatumHandle.None;
            world.Bipeds.LeaveSeat(biped.Object);
        }
    }

    /// <summary>
    /// Takes an actor that is on its way to a vehicle a step nearer, and gets it in
    /// once it is within reach of its seat. Returns true if that is all it does this
    /// tick. It gives up if the vehicle goes, tips over or fills, or there is no way there.
    /// </summary>
    internal bool Board(ref ActorData actor, ref BipedData biped)
    {
        if (actor.VehicleGoal.IsNone)
        {
            return false;
        }

        DatumHandle vehicle = actor.VehicleGoal;
        int seat = actor.SeatGoal - 1;
        if (biped.IsSeated || !world.Vehicles.IsUpright(vehicle) || world.Vehicles.FindHealth(vehicle) < HealthToAbandon
            || (uint)seat >= (uint)((VehicleTag)world.Objects.GetDefinition(vehicle)).Seats.Count
            || !world.Vehicles.Get(vehicle).Riders[seat].IsNone)
        {
            actor.VehicleGoal = DatumHandle.None;
            return false;
        }

        var tag = (VehicleTag)world.Objects.GetDefinition(vehicle);
        ObjectData body = world.Objects.Get(vehicle);
        Vector3 place = world.Objects.Get(biped.Object).Position;
        Vector3 at = world.Vehicles.FindSeat(vehicle, seat).Position;
        if (Vector3.Distance(place, at) <= tag.Seats[seat].EntryDistance * 0.9f)
        {
            actor.VehicleGoal = DatumHandle.None;
            world.Vehicles.Enter(biped.Object, vehicle, seat);
            return true;
        }

        // It walks to the ground beside its seat, on the seat's own side of the vehicle.
        // A seat on the middle line, such as a gunner's at the back, is reached from that end.
        Vector3 offset = tag.Seats[seat].Position;
        float aside = tag.Size.X / 2 + StandOff;
        float beyond = tag.Size.Z / 2 + StandOff;
        Vector3 from = MathF.Abs(offset.X) < OnTheMiddleLine
            ? new Vector3(offset.X, -tag.Size.Y / 2, offset.Z < 0 ? -beyond : beyond)
            : new Vector3(offset.X < 0 ? -aside : aside, -tag.Size.Y / 2, offset.Z);
        Vector3 beside = body.Position + Vector3.Transform(from, body.Rotation);
        WalkData walk = world.Navigation.Get(biped.Object);
        if (walk.State == WalkState.GaveUp && Vector3.Distance(world.At(walk.Goal), beside) < Moved)
        {
            // There is no way there.
            actor.VehicleGoal = DatumHandle.None;
            return false;
        }

        if ((walk.State != WalkState.Walking || Vector3.Distance(world.At(walk.Goal), beside) > Moved) && !world.Navigation.Walk(biped.Object, beside))
        {
            actor.VehicleGoal = DatumHandle.None;
            return false;
        }

        actor.Action = ActorAction.Return;
        return true;
    }

    /// <summary>
    /// Has an actor with nothing else to do make for a vehicle that a script has
    /// opened to it, as Halo's actors get into vehicles on impulse. One on the
    /// player's side leaves the driver's seat for the player and only rides along,
    /// and only once there is a driver. Anyone else takes the driver's seat if it is
    /// empty, and otherwise rides with whoever has it or is on the way to it.
    /// </summary>
    internal void LookForRide(ref ActorData actor, in BipedData biped)
    {
        if (!actor.VehicleGoal.IsNone || biped.IsSeated)
        {
            return;
        }

        Vector3 place = world.Objects.Get(biped.Object).Position;
        bool isPlayersFriend = !world.Actors.Allegiances.AreEnemies(biped.Team, Team.Player);
        foreach (DatumHandle details in world.State.Vehicles)
        {
            ref readonly VehicleData data = ref world.State.Vehicles.Get(details);
            float reach = data.EnterableDistance > 0 ? data.EnterableDistance : VehicleSystem.UsualEnterableDistance;
            if (data.IsEnterable == 0 || !world.Vehicles.IsUpright(data.Object) || world.Vehicles.FindHealth(data.Object) < HealthToAbandon
                || (data.EnterableTeam != Team.None && data.EnterableTeam != biped.Team)
                || (data.EnterableAi != 0 && !squads.IsIn(actor, data.EnterableAi - 1))
                || (data.EnterableActor != 0 && data.EnterableActor != actor.Variant)
                || Vector3.Distance(place, world.Objects.Get(data.Object).Position) > reach)
            {
                continue;
            }

            var tag = (VehicleTag)world.Objects.GetDefinition(data.Object);
            int driving = -1;
            for (int seat = 0; seat < tag.Seats.Count && driving < 0; seat++)
            {
                driving = tag.Seats[seat].Type == VehicleSeatType.Driver ? seat : -1;
            }

            if (driving >= 0 && IsFree(data.Object, driving))
            {
                // Nobody rides in a vehicle that nobody is driving.
                if (!isPlayersFriend)
                {
                    (actor.VehicleGoal, actor.SeatGoal) = (data.Object, driving + 1);
                    return;
                }

                continue;
            }

            // The gunner's seat first, since that is where it can do the most good, then any other.
            int best = -1;
            for (int seat = 0; seat < tag.Seats.Count; seat++)
            {
                if (seat != driving && IsFree(data.Object, seat) && (best < 0 || tag.Seats[seat].Type == VehicleSeatType.Gunner))
                {
                    best = seat;
                    if (tag.Seats[seat].Type == VehicleSeatType.Gunner)
                    {
                        break;
                    }
                }
            }

            if (best >= 0)
            {
                (actor.VehicleGoal, actor.SeatGoal) = (data.Object, best + 1);
                return;
            }
        }
    }
}
