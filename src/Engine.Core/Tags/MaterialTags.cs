namespace Engine.Core.Tags;

/// <summary>
/// The ways something can meet a surface that a <see cref="MaterialEffectsTag"/> has
/// effects for. Halo: Combat Evolved has thirteen. These are the ones there is
/// something here to make: the rest of Halo's are sliding, shuffling, an unhappy
/// biped, an object's impact, and more for a vehicle.
/// </summary>
public enum MaterialEffectType
{
    /// <summary>A foot coming down at a walk.</summary>
    Walk,
    /// <summary>A foot coming down at a run. With no entry for this, a run sounds as a walk does.</summary>
    Run,
    /// <summary>Leaving the ground in a jump.</summary>
    Jump,
    /// <summary>Coming down from a jump or a fall.</summary>
    JumpLand,
    /// <summary>A vehicle's wheel slipping: sliding sideways, spinning, or locked by the brakes.</summary>
    TireSlip,
}

/// <summary>What one way of meeting a surface makes on one material.</summary>
public sealed class MaterialEffectMaterial : TagStruct
{
    [TagField("The material.")]
    public MaterialType Material { get; private set; } = MaterialType.Stone;

    [TagField("Appears where the two meet. Its own sound is what is heard. Halo has a sound here as well: an effect with a sound and nothing to see does the same.")]
    public TagReference<EffectTag> Effect { get; private set; }
}

/// <summary>One way of meeting a surface, and what it makes on each material.</summary>
public sealed class MaterialEffect : TagStruct
{
    [TagField("Which way of meeting a surface this is for. One entry for each.")]
    public MaterialEffectType Type { get; private set; }

    [TagField("Appears on any material that is not listed below. This is our own: Halo lists every material, every time.")]
    public TagReference<EffectTag> DefaultEffect { get; private set; }

    [TagField("What it makes on each material that should differ.", MaxCount = 32)]
    public TagBlock<MaterialEffectMaterial> Materials { get; private set; } = TagBlock<MaterialEffectMaterial>.Empty;
}

/// <summary>
/// What something does to the surfaces it meets, by what each is made of: the puff
/// and the sound of a footstep on dirt, on metal, in water. This is Halo's tag of the
/// same name, which a biped names as its footsteps. Halo's is a fixed table with a
/// row for every way of meeting and a place for every material. Ours lists only what
/// is wanted, with a default for the rest.
/// </summary>
[Tag("material_effects", 1)]
public sealed class MaterialEffectsTag : Tag
{
    [TagField("One for each way of meeting a surface that makes anything.", MaxCount = 16)]
    public TagBlock<MaterialEffect> Effects { get; private set; } = TagBlock<MaterialEffect>.Empty;

    /// <summary>The effect for meeting a material in some way, or null for none.</summary>
    public TagSlot? Find(MaterialEffectType type, MaterialType material)
    {
        for (int i = 0; i < Effects.Count; i++)
        {
            MaterialEffect effect = Effects[i];
            if (effect.Type != type)
            {
                continue;
            }

            for (int at = 0; at < effect.Materials.Count; at++)
            {
                if (effect.Materials[at].Material == material)
                {
                    return effect.Materials[at].Effect.Slot;
                }
            }

            return effect.DefaultEffect.Slot;
        }

        // Nothing is said about running, so a run is a walk.
        return type == MaterialEffectType.Run ? Find(MaterialEffectType.Walk, material) : null;
    }

    public override IEnumerable<(string Field, string Message)> FindProblems()
    {
        for (int i = 0; i < Effects.Count; i++)
        {
            for (int earlier = 0; earlier < i; earlier++)
            {
                if (Effects[earlier].Type == Effects[i].Type)
                {
                    yield return ($"effects[{i}].type", "There is already an entry for this. Only the first is used.");
                }
            }
        }
    }
}

/// <summary>What a projectile does differently when it hits one material. Halo's projectile has one of these for every material.</summary>
public sealed class ProjectileMaterialResponse : TagStruct
{
    [TagField("The material.")]
    public MaterialType Material { get; private set; } = MaterialType.Stone;

    [TagField("Appears where it hits this material, in place of the projectile's impact effect. With none, nothing appears. Halo calls it the default effect.")]
    public TagReference<EffectTag> Effect { get; private set; }

    [TagField("Appears where it goes off against this material, in place of the projectile's detonation effect. With none, the usual one is used.")]
    public TagReference<EffectTag> DetonationEffect { get; private set; }
}

/// <summary>What the game makes of one material, whoever meets it. Halo's globals have one of these for every material.</summary>
public sealed class GlobalsMaterial : TagStruct
{
    [TagField("The material.")]
    public MaterialType Material { get; private set; } = MaterialType.Stone;

    [TagField("Appears where a melee lands on this material, in place of the usual one. Halo has a sound here: an effect brings its own.")]
    public TagReference<EffectTag> MeleeHitEffect { get; private set; }

    [TagField("A vehicle's grip on ground of this material is its own ground friction times this. Low for ice. The names of these five are Halo's.", Min = 0, Max = 10)]
    public float GroundFrictionScale { get; private set; } = 1;

    [TagField("How flat ground of this material must be for a vehicle's engine to push with all it has: the upper of the vehicle's ground normal limits times this.", Min = 0, Max = 10)]
    public float GroundFrictionNormalK1Scale { get; private set; } = 1;

    [TagField("How flat it must be for the engine to push at all: the lower of those limits times this.", Min = 0, Max = 10)]
    public float GroundFrictionNormalK0Scale { get; private set; } = 1;

    [TagField("How far a vehicle sinks into ground of this material: its own ground depth times this, which softens its springs. High for sand and snow.", Min = 0.25f, Max = 1.9f)]
    public float GroundDepthScale { get; private set; } = 1;

    [TagField("How quickly a vehicle's springs settle on ground of this material: its own ground damp fraction times this.", Min = 0, Max = 10)]
    public float GroundDampFractionScale { get; private set; } = 1;
}
