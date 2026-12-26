using System.Collections.Immutable;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// What scripts can do with vehicles and their seats. The names and meanings are
/// Halo: Combat Evolved's. A seat is named by any part of its label, whatever the
/// case, and an empty name means every seat.
/// </summary>
internal static class VehicleVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("unit_enter_vehicle", ScriptType.Void, [ScriptType.Object, ScriptType.Object, ScriptType.String],
            "Puts a unit straight into a vehicle, in the first empty seat with that name.",
            (context, arguments) =>
            {
                context.World.Vehicles.Load(context.GetObject(arguments[1]), context.GetString(arguments[2]), context.GetObject(arguments[0]));
                return ScriptValue.Void;
            }),
        new("unit_exit_vehicle", ScriptType.Void, [ScriptType.Object], "Gets a unit out of the vehicle it is in.",
            (context, arguments) =>
            {
                context.World.Vehicles.Exit(context.GetObject(arguments[0]));
                return ScriptValue.Void;
            }),
        new("vehicle_load_magic", ScriptType.Short, [ScriptType.Object, ScriptType.String, ScriptType.ObjectList],
            "Puts the units of a list straight into a vehicle's empty seats with that name. Gives how many got a seat.",
            (context, arguments) =>
            {
                Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
                int seated = 0;
                foreach (DatumHandle item in items[..context.ReadList(arguments[2], items)])
                {
                    seated += context.World.Vehicles.Load(context.GetObject(arguments[0]), context.GetString(arguments[1]), item) ? 1 : 0;
                }

                return new ScriptValue(seated, ScriptType.Short);
            }),
        new("vehicle_unload", ScriptType.Short, [ScriptType.Object, ScriptType.String],
            "Gets everyone out of a vehicle's seats with that name. Gives how many got out.",
            (context, arguments) => new ScriptValue(
                context.World.Vehicles.Unload(context.GetObject(arguments[0]), context.GetString(arguments[1])), ScriptType.Short)),
        new("unit_open", ScriptType.Void, [ScriptType.Object], "Opens a unit's hatch, as in Halo: a dropship's ramp.",
            (context, arguments) =>
            {
                if (!context.World.Vehicles.SetHatch(context.GetObject(arguments[0]), isOpen: true))
                {
                    context.Output.Print("unit_open was ignored, because that is not a vehicle with a hatch.");
                }

                return ScriptValue.Void;
            }),
        new("unit_close", ScriptType.Void, [ScriptType.Object], "Shuts a unit's hatch.",
            (context, arguments) =>
            {
                if (!context.World.Vehicles.SetHatch(context.GetObject(arguments[0]), isOpen: false))
                {
                    context.Output.Print("unit_close was ignored, because that is not a vehicle with a hatch.");
                }

                return ScriptValue.Void;
            }),
        new("vehicle_hover", ScriptType.Void, [ScriptType.Object, ScriptType.Boolean],
            "Switches a flyer to the simple way of flying, as in Halo: no weight, and the speed its pilot asks for. Or back.",
            (context, arguments) =>
            {
                if (!context.World.Vehicles.SetHovering(context.GetObject(arguments[0]), arguments[1].AsBoolean))
                {
                    context.Output.Print("vehicle_hover was ignored, because that is not a vehicle that flies.");
                }

                return ScriptValue.Void;
            }),
        new("vehicle_driver", ScriptType.Object, [ScriptType.Object], "Whoever is driving a vehicle, or none.",
            (context, arguments) => ScriptValue.FromObject(context.World.Vehicles.FindRider(context.GetObject(arguments[0]), VehicleSeatType.Driver))),
        new("vehicle_gunner", ScriptType.Object, [ScriptType.Object], "Whoever is in a vehicle's gunner's seat, or none.",
            (context, arguments) => ScriptValue.FromObject(context.World.Vehicles.FindRider(context.GetObject(arguments[0]), VehicleSeatType.Gunner))),
        new("vehicle_riders", ScriptType.ObjectList, [ScriptType.Object], "A list of everyone in a vehicle, in the order of its seats.",
            (context, arguments) =>
            {
                DatumHandle vehicle = context.GetObject(arguments[0]);
                if (vehicle.IsNone || context.Objects.Get(vehicle).Type != ObjectType.Vehicle)
                {
                    return ScriptValue.FromList(DatumHandle.None);
                }

                ScriptValue list = context.NewList();
                VehicleData data = context.World.Vehicles.Get(vehicle);
                for (int i = 0; i < GameState.MaxSeats; i++)
                {
                    if (context.Objects.Exists(data.Riders[i]))
                    {
                        context.AddToList(list, data.Riders[i]);
                    }
                }

                return list;
            }),
        new("vehicle_test_seat", ScriptType.Boolean, [ScriptType.Object, ScriptType.String, ScriptType.Object],
            "True if a unit is in a seat of a vehicle with that name.",
            (context, arguments) => ScriptValue.FromBoolean(context.World.Vehicles.IsInSeat(
                context.GetObject(arguments[0]), context.GetString(arguments[1]), context.GetObject(arguments[2])))),
        new("vehicle_test_seat_list", ScriptType.Boolean, [ScriptType.Object, ScriptType.String, ScriptType.ObjectList],
            "True if any unit of a list is in a seat of a vehicle with that name.",
            (context, arguments) =>
            {
                Span<DatumHandle> items = stackalloc DatumHandle[ScriptLimits.ObjectListItems];
                foreach (DatumHandle item in items[..context.ReadList(arguments[2], items)])
                {
                    if (context.World.Vehicles.IsInSeat(context.GetObject(arguments[0]), context.GetString(arguments[1]), item))
                    {
                        return ScriptValue.FromBoolean(true);
                    }
                }

                return ScriptValue.FromBoolean(false);
            }),
        new("ai_go_to_vehicle", ScriptType.Void, [ScriptType.Ai, ScriptType.Object, ScriptType.String],
            "Sends actors to get into a vehicle's seats with that name. Any already on their way to a vehicle carry on.",
            (context, arguments) =>
            {
                context.World.Actors.Riding.Order(arguments[0].Bits, context.GetObject(arguments[1]), context.GetString(arguments[2]), overrides: false);
                return ScriptValue.Void;
            }),
        new("ai_go_to_vehicle_override", ScriptType.Void, [ScriptType.Ai, ScriptType.Object, ScriptType.String],
            "The same, but any already on their way to a vehicle go to this one instead.",
            (context, arguments) =>
            {
                context.World.Actors.Riding.Order(arguments[0].Bits, context.GetObject(arguments[1]), context.GetString(arguments[2]), overrides: true);
                return ScriptValue.Void;
            }),
        new("ai_going_to_vehicle", ScriptType.Short, [ScriptType.Object],
            "How many actors are still on their way to get into a vehicle. 0 straight after sending some means it is tipped over.",
            (context, arguments) => new ScriptValue(context.World.Actors.Riding.CountGoing(context.GetObject(arguments[0])), ScriptType.Short)),
        new("ai_exit_vehicle", ScriptType.Void, [ScriptType.Ai], "Has actors get out of whatever they are in, and give up getting into anything.",
            (context, arguments) =>
            {
                context.World.Actors.Riding.ExitAll(arguments[0].Bits);
                return ScriptValue.Void;
            }),
        new("ai_vehicle_enterable_distance", ScriptType.Void, [ScriptType.Object, ScriptType.Real],
            "Lets actors get into a vehicle by themselves when they are this near, in meters.",
            (context, arguments) =>
            {
                context.World.Vehicles.SetEnterable(context.GetObject(arguments[0]), true, distance: Math.Max(arguments[1].AsReal, 0));
                return ScriptValue.Void;
            }),
        new("ai_vehicle_enterable_team", ScriptType.Void, [ScriptType.Object, ScriptType.Team],
            "Lets actors of one side get into a vehicle by themselves.",
            (context, arguments) =>
            {
                context.World.Vehicles.SetEnterable(context.GetObject(arguments[0]), true, team: (Team)arguments[1].Bits);
                return ScriptValue.Void;
            }),
        new("ai_vehicle_enterable_actors", ScriptType.Void, [ScriptType.Object, ScriptType.Ai],
            "Lets the actors of one encounter or squad get into a vehicle by themselves.",
            (context, arguments) =>
            {
                context.World.Vehicles.SetEnterable(context.GetObject(arguments[0]), true, ai: arguments[1].Bits);
                return ScriptValue.Void;
            }),
        new("ai_vehicle_enterable_actor_type", ScriptType.Void, [ScriptType.Object, ScriptType.Short],
            "Lets one kind of actor get into a vehicle by itself: an entry of the level's actor palette, counting from 0. "
            + "Halo's takes one of its own fixed kinds of actor.",
            (context, arguments) =>
            {
                context.World.Vehicles.SetEnterable(context.GetObject(arguments[0]), true, actor: arguments[1].AsInteger);
                return ScriptValue.Void;
            }),
        new("ai_vehicle_encounter", ScriptType.Void, [ScriptType.Object, ScriptType.Ai],
            "Makes a vehicle belong to an encounter or squad, as in Halo: actors who get into it join that. "
            + "A vehicle that more than one side may drive needs an encounter of its own.",
            (context, arguments) =>
            {
                context.World.Vehicles.SetEncounter(context.GetObject(arguments[0]), arguments[1].Bits);
                return ScriptValue.Void;
            }),
        new("ai_vehicle_enterable_disable", ScriptType.Void, [ScriptType.Object],
            "Stops actors getting into a vehicle by themselves, which is how every vehicle starts.",
            (context, arguments) =>
            {
                context.World.Vehicles.SetEnterable(context.GetObject(arguments[0]), false);
                return ScriptValue.Void;
            }),
    ];
}
