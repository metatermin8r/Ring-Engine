using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>One dot on the motion tracker.</summary>
/// <param name="Position">Where it is in the level.</param>
/// <param name="IsEnemy">True if it would fight whoever is looking.</param>
/// <param name="IsVehicle">True for a vehicle, which is drawn larger.</param>
public readonly record struct Blip(Vector3 Position, bool IsEnemy, bool IsVehicle);

/// <summary>
/// Works out what a motion tracker shows, by Halo: Combat Evolved's rules: living
/// units near the viewer that are moving, firing or throwing. Nothing is kept. The
/// display asks again whenever it wants a fresh picture, so this is the same from
/// a checkpoint or a replay as it was the first time.
/// </summary>
public static class MotionTracker
{
    /// <summary>The most dots at once, as in Halo. Past this, the ones in later object slots are left out.</summary>
    public const int MaxBlips = 16;

    /// <summary>How long after a shot or a throw a unit still shows, in seconds.</summary>
    private const float SecondsOfNoise = 0.5f;

    /// <summary>
    /// Fills in the dots for one viewer, in object order. Bipeds on foot show
    /// themselves. A vehicle shows for whoever rides in it, on their side, and one
    /// with nobody in it counts as a friend, as in Halo. Height is ignored.
    /// </summary>
    /// <param name="viewer">The biped whose tracker it is.</param>
    /// <returns>How many were filled in.</returns>
    public static int FindBlips(World world, DatumHandle viewer, Span<Blip> blips)
    {
        if (!world.Bipeds.IsAlive(viewer))
        {
            return 0;
        }

        GlobalsTag globals = world.Level.Globals;
        BipedData self = world.Bipeds.Get(viewer);
        Vector3 from = world.Objects.Get(viewer).Position;
        float fastEnough = globals.MotionSensorSpeed * globals.MotionSensorSpeed;
        int count = 0;
        foreach (DatumHandle handle in world.Objects)
        {
            if (count == blips.Length || count == MaxBlips)
            {
                break;
            }

            ObjectData data = world.Objects.Get(handle);
            Vector3 away = data.Position - from;
            if (handle == viewer || away.X * away.X + away.Z * away.Z > globals.MotionSensorRange * globals.MotionSensorRange)
            {
                continue;
            }

            if (data.Type == ObjectType.Biped)
            {
                BipedData biped = world.Bipeds.Get(handle);
                // Someone more camouflaged than not does not show, as in Halo's campaign. Moving is moving over what
                // they stand on: someone standing still on a deck that carries them along is standing still.
                if (!biped.IsDead && !biped.IsSeated && BipedSystem.FindVisibility(biped) >= 0.5f
                    && (biped.Walking.LengthSquared() >= fastEnough || IsNoisy(world, handle, biped)))
                {
                    blips[count++] = new Blip(data.Position, world.Actors.Allegiances.AreEnemies(self.Team, biped.Team), false);
                }
            }
            else if (data.Type == ObjectType.Vehicle && !(self.IsSeated && self.Vehicle == handle))
            {
                VehicleData vehicle = world.Vehicles.Get(handle);
                if (vehicle.DestroyedAt != 0)
                {
                    continue;
                }

                // Whoever is in it decides whose it is, the earliest seat first, and whether it is heard.
                bool isShown = vehicle.Velocity.LengthSquared() >= fastEnough;
                Team team = Team.None;
                for (int seat = 0; seat < GameState.MaxSeats; seat++)
                {
                    if (world.Bipeds.IsAlive(vehicle.Riders[seat]))
                    {
                        BipedData rider = world.Bipeds.Get(vehicle.Riders[seat]);
                        team = team == Team.None ? rider.Team : team;
                        isShown |= IsNoisy(world, vehicle.Riders[seat], rider);
                    }
                }

                if (isShown)
                {
                    blips[count++] = new Blip(data.Position, world.Actors.Allegiances.AreEnemies(self.Team, team), true);
                }
            }
        }

        return count;
    }

    /// <summary>True if a biped has just fired or thrown something.</summary>
    private static bool IsNoisy(World world, DatumHandle handle, in BipedData biped)
    {
        int recent = EngineInfo.ToTicks(SecondsOfNoise);
        if (biped.NextGrenade != 0 && world.Tick - (biped.NextGrenade - EngineInfo.ToTicks(BipedSystem.SecondsBetweenGrenades)) < recent)
        {
            return true;
        }

        return world.Bipeds.GetWeaponInUse(handle) is var (weapon, tag, _) && weapon.NextShot != 0
            && world.Tick - (weapon.NextShot - Math.Max(EngineInfo.ToTicks(1 / tag.ShotsPerSecond), 1)) < recent;
    }
}
