using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// What the thing a line hit is made of there. A level's surface says by the material
/// it was given, a biped by the part that was hit, or its shield while that is up, and
/// everything else by its tag. Footsteps, the mark a shot leaves and the sound of a
/// melee are all chosen by this.
/// </summary>
public static class MaterialFinder
{
    /// <summary>What something is made of if nothing says.</summary>
    public const MaterialType Default = MaterialType.Stone;

    public static MaterialType Find(World world, in RayHit hit)
    {
        if (hit.IsStructure)
        {
            return world.Level.Structure?.FindMaterial(hit.Triangle) ?? Default;
        }

        if (!world.Objects.Exists(hit.Handle))
        {
            return Default;
        }

        switch (world.Objects.GetDefinition(hit.Handle))
        {
            case BipedTag biped:
                ObjectData body = world.Objects.Get(hit.Handle);
                ref readonly BipedData data = ref world.State.Bipeds.Get(body.Details);
                float feet = body.Position.Y - biped.Size.Y / 2;
                BipedMaterial? part = biped.FindMaterial((hit.Point.Y - feet) / BipedSystem.FindHeightShare(data, biped));
                bool isShielded = !data.IsDead && data.Shield > 0 && (part?.ShieldLeak ?? 0) < 1;
                return isShielded ? biped.ShieldMaterial : part?.MaterialType ?? MaterialType.Flesh;
            case VehicleTag vehicle:
                return vehicle.Material;
            case SceneryTag scenery:
                return scenery.MaterialType;
            case CrateTag crate:
                return crate.MaterialType;
            case DeviceMachineTag machine:
                return machine.MaterialType;
            default:
                return Default;
        }
    }
}
