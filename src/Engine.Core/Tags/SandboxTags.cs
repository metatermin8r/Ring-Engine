using System.Numerics;

namespace Engine.Core.Tags;

[Flags]
public enum BipedFlags
{
    None = 0,
    /// <summary>However far it falls, landing does it no harm.</summary>
    ImmuneToFallingDamage = 1 << 0,
    /// <summary>A melee from behind hurts it like any other, and does not kill it outright.</summary>
    NotInstantlyKilledByMelee = 1 << 1,
    /// <summary>It only flinches or staggers at damage that says it pings resistant units. The name is Halo's.</summary>
    ResistsPings = 1 << 2,
    /// <summary>A door that opens by itself does not open for it. The name is Halo's.</summary>
    CannotOpenDoorsAutomatically = 1 << 3,
    /// <summary>It never works a switch: not to open a gate in its way, not at a lift, and not as a player. This one is ours.</summary>
    CannotUseSwitches = 1 << 4,
    /// <summary>It flies, by its flying settings. It has no weight while it lives, and goes straight to where it is going. The name is Halo's.</summary>
    Flying = 1 << 5,
    /// <summary>Nothing helps anyone aim at it: no shot bends towards it and no view is drawn to it. The name is Halo's.</summary>
    IgnoredByAutoaiming = 1 << 6,
    /// <summary>It casts no shadow. Halo has the same flag on every object.</summary>
    NoShadow = 1 << 7,
}

/// <summary>Something that walks: the player, and later everyone else.</summary>
[Tag("biped", 1)]
public sealed class BipedTag : Tag, IAppearance
{
    [TagField("What it looks like. With no model, it is drawn as a capsule.", Group = "Looks and size")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("The color it is drawn in. Not used with a model.", Group = "Looks and size")]
    public TagColor Color { get; private set; } = new(0.4f, 0.5f, 0.4f);

    [TagField("From its feet to the top of its head.", Unit = "m", Min = 0.5f, Max = 10, Group = "Looks and size")]
    public float Height { get; private set; } = 1.9f;

    [TagField("Half as wide as it is.", Unit = "m", Min = 0.1f, Max = 3, Group = "Looks and size")]
    public float Radius { get; private set; } = 0.35f;

    [TagField("How big it is to anyone on foot who finds it in their way. One that is large or huge is also left out when the level's walkable area is sized, so it does not shut everyone else out of narrow places. The name is Halo 2's.", Group = "Looks and size")]
    public AiSize AiSize { get; private set; }

    [TagField("How far a shot that is helped towards it may land from its middle line: the width of what Halo calls its autoaim pill.", Unit = "m", Min = 0, Max = 5, Group = "Looks and size")]
    public float AutoaimWidth { get; private set; } = 0.2f;

    [TagField("Whose side it is on. A player's biped is always on the player's side.", Group = "Who it is")]
    public Team DefaultTeam { get; private set; }

    [TagField("Things to turn on.", Group = "Who it is")]
    public BipedFlags Flags { get; private set; }

    [TagField("How loudly it moves when it runs.", Group = "Who it is")]
    public NoiseVolume ConstantSoundVolume { get; private set; } = NoiseVolume.Quiet;

    [TagField("How far its eyes are from the ground.", Unit = "m", Min = 0.1f, Max = 10, Group = "Eyes and crouching")]
    public float EyeHeight { get; private set; } = 1.7f;

    [TagField("How tall it is crouched: to shots and blows, and to whatever it bumps into, so it fits under what is lower than it stands. 0 for one that cannot crouch. As tall as it stands for one that crouching only slows, as in Halo.", Unit = "m", Min = 0, Max = 10, Group = "Eyes and crouching")]
    public float CrouchingHeight { get; private set; } = 1.3f;

    [TagField("How far its eyes are from the ground when it is crouched.", Unit = "m", Min = 0.1f, Max = 10, Group = "Eyes and crouching")]
    public float CrouchingEyeHeight { get; private set; } = 1.15f;

    [TagField("Top speed crouched.", Unit = "m/s", Min = 0, Max = 30, Group = "Eyes and crouching")]
    public float CrouchSpeed { get; private set; } = 2.2f;

    [TagField("How long it takes to get down, or back up.", Unit = "s", Min = 0, Max = 10, Group = "Eyes and crouching")]
    public float CrouchTransitionTime { get; private set; } = 0.2f;

    [TagField("How heavy it is. Heavier bipeds are pushed around less.", Unit = "kg", Min = 1, Max = 10_000, Group = "Moving")]
    public float Mass { get; private set; } = 90;

    [TagField("How hard it can shove loose objects out of its way.", Unit = "N", Min = 0, Max = 100_000, Group = "Moving")]
    public float PushForce { get; private set; } = 400;

    [TagField("Top speed on foot.", Unit = "m/s", Min = 0, Max = 30, Group = "Moving")]
    public float RunSpeed { get; private set; } = 5.5f;

    [TagField("How quickly it gets up to speed on the ground.", Unit = "m/s²", Min = 1, Max = 500, Group = "Moving")]
    public float Acceleration { get; private set; } = 45;

    [TagField("How quickly it can turn. Players turn as fast as they like.", Unit = "°/s", Min = 1, Max = 10_000, Group = "Moving")]
    public float TurnSpeed { get; private set; } = 570;

    [TagField("How quickly it can change direction in the air.", Unit = "m/s²", Min = 0, Max = 500, Group = "Moving")]
    public float AirAcceleration { get; private set; } = 9;

    // ---- Flying. Only a biped flagged as flying uses these. They are Halo: Combat Evolved's, under its names. ----

    [TagField("For a flyer: its top speed forwards and back.", Unit = "m/s", Min = 0, Max = 100, Group = "Flying")]
    public float FlyingMaxVelocity { get; private set; } = 7;

    [TagField("And sideways, and also up and down.", Unit = "m/s", Min = 0, Max = 100, Group = "Flying")]
    public float FlyingMaxSidestepVelocity { get; private set; } = 4;

    [TagField("How quickly it picks up speed.", Unit = "m/s²", Min = 0, Max = 500, Group = "Flying")]
    public float FlyingAcceleration { get; private set; } = 12;

    [TagField("And how quickly it loses it.", Unit = "m/s²", Min = 0, Max = 500, Group = "Flying")]
    public float FlyingDeceleration { get; private set; } = 12;

    [TagField("How far it tips over into a slide at full speed.", Unit = "°", Min = 0, Max = 60, Group = "Flying")]
    public float FlyingBankAngle { get; private set; } = 15;

    [TagField("How long it takes to tip over that far.", Unit = "s", Min = 0, Max = 10, Group = "Flying")]
    public float FlyingBankApplyTime { get; private set; } = 0.4f;

    [TagField("And to come level again.", Unit = "s", Min = 0, Max = 10, Group = "Flying")]
    public float FlyingBankDecayTime { get; private set; } = 0.6f;

    [TagField("How far it noses down going forwards, as a share of the bank angle.", Min = 0, Max = 4, Group = "Flying")]
    public float FlyingPitchRatio { get; private set; } = 0.5f;

    /// <summary>True for a biped that flies.</summary>
    public bool Flies => (Flags & BipedFlags.Flying) != 0;

    [TagField("How high it can jump.", Unit = "m", Min = 0, Max = 20, Group = "Jumping and landing")]
    public float JumpHeight { get; private set; } = 1.4f;

    [TagField("The tallest step it can walk up without jumping.", Unit = "m", Min = 0, Max = 2, Group = "Jumping and landing")]
    public float StepHeight { get; private set; } = 0.4f;

    [TagField("The steepest slope it can walk up.", Unit = "°", Min = 0, Max = 89, Group = "Jumping and landing")]
    public float SteepestSlope { get; private set; } = 45;

    [TagField("Hitting the ground at least this fast is a soft landing, which only shows in its clips. 0 for never.", Unit = "m/s", Min = 0, Max = 1_000, Group = "Jumping and landing")]
    public float MinimumSoftLandingVelocity { get; private set; } = 4;

    [TagField("Hitting the ground at least this fast is a hard landing: it stops where it lands and cannot jump until it has recovered. 0 for never.", Unit = "m/s", Min = 0, Max = 1_000, Group = "Jumping and landing")]
    public float MinimumHardLandingVelocity { get; private set; } = 12;

    [TagField("How long the hardest soft landing lasts. Gentler ones are shorter.", Unit = "s", Min = 0, Max = 10, Group = "Jumping and landing")]
    public float MaximumSoftLandingTime { get; private set; } = 0.3f;

    [TagField("How long it takes to recover from a hard landing.", Unit = "s", Min = 0, Max = 10, Group = "Jumping and landing")]
    public float MaximumHardLandingTime { get; private set; } = 0.75f;

    [TagField("Damage it can take once its shield is gone.", Min = 1, Max = 100_000, Group = "Health and shield")]
    public float Health { get; private set; } = 60;

    [TagField("Damage its shield can take. 0 for no shield.", Min = 0, Max = 100_000, Group = "Health and shield")]
    public float Shield { get; private set; } = 100;

    [TagField("How long it must go without being hurt before its shield comes back.", Unit = "s", Min = 0, Max = 60, Group = "Health and shield")]
    public float ShieldDelay { get; private set; } = 4;

    [TagField("How fast its shield comes back.", Unit = "per s", Min = 0, Max = 100_000, Group = "Health and shield")]
    public float ShieldRecharge { get; private set; } = 50;

    [TagField("What its shield is made of, which picks the damage effect's modifier for whatever the shield takes.", Group = "Health and shield")]
    public MaterialType ShieldMaterial { get; private set; } = MaterialType.EnergyShield;

    [TagField("A hit must send at least this much at the shield to hold up its return. A hit on an empty shield always does.", Min = 0, Max = 100_000, Group = "Health and shield")]
    public float MinimumStunDamage { get; private set; }

    [TagField("How much of a hit from its own side its body shrugs off. 1 is all of it.", Min = 0, Max = 1, Group = "Health and shield")]
    public float FriendlyDamageResistance { get; private set; }

    [TagField("Its parts, and how each takes damage. A hit lands on the first part that covers that height. With none, it is flesh all over.", MaxCount = 32, Group = "Health and shield")]
    public TagBlock<BipedMaterial> Materials { get; private set; } = TagBlock<BipedMaterial>.Empty;

    [TagField("The part that takes explosions and anything else that does not land in one place. -1 for flesh, as if it had no parts.", IndexOf = nameof(Materials), Group = "Health and shield")]
    public int IndirectDamageMaterial { get; private set; } = -1;

    [TagField("The weapon it starts with in its hands.", Group = "Weapons and grenades")]
    public TagReference<WeaponTag> Weapon { get; private set; }

    [TagField("The weapon it starts with on its back.", Group = "Weapons and grenades")]
    public TagReference<WeaponTag> SecondWeapon { get; private set; }

    [TagField("Done to what it hits in a melee with nothing in hand, or with a weapon that has no melee damage of its own. With none, it cannot melee then.", Group = "Weapons and grenades")]
    public TagReference<DamageEffectTag> MeleeDamage { get; private set; }

    [TagField("What it throws as a grenade.", Group = "Weapons and grenades")]
    public TagReference<ProjectileTag> Grenade { get; private set; }

    [TagField("How many grenades it starts with.", Min = 0, Max = 99, Group = "Weapons and grenades")]
    public int GrenadeCount { get; private set; } = 4;

    [TagField("How long its flashlight lasts from full, as in Halo: Combat Evolved. 0 for one with no flashlight.", Unit = "s", Min = 0, Max = 3_600, Group = "Flashlight")]
    public float FlashlightTime { get; private set; }

    [TagField("How long its flashlight takes to charge again from empty, while it is off.", Unit = "s", Min = 0.1f, Max = 3_600, Group = "Flashlight")]
    public float FlashlightRechargeTime { get; private set; } = 20;

    [TagField("The light its flashlight shines, from its eyes along the way it looks. With none, a flashlight that is on lights nothing. Halo fixes this light to the unit's model as an attachment.", Group = "Flashlight")]
    public TagReference<LightTag> Flashlight { get; private set; }

    [TagField("Appears where it dies.", Group = "Animation and sound")]
    public TagReference<EffectTag> DeathEffect { get; private set; }

    [TagField("The clips that move its model. With none, the model is drawn stiff.", Group = "Animation and sound")]
    public TagReference<AnimationGraphTag> AnimationGraph { get; private set; }

    [TagField("What its feet do on each kind of surface: an effect appears under a foot each time a clip brings it down, which is how steps are heard, and when it jumps and lands. The name is Halo's.", Group = "Animation and sound")]
    public TagReference<MaterialEffectsTag> Footsteps { get; private set; }

    [TagField("The arms seen when this biped is played, as in Halo. They are moved by the first-person clips of the weapon in hand. With none, the weapon is drawn by itself.", Group = "Animation and sound")]
    public TagReference<ModelTag> FirstPersonHands { get; private set; }

    [TagField("What it says. With none, it is silent.", IsMadeLocally = true, Group = "Animation and sound")]
    public TagReference<DialogueTag> Dialogue { get; private set; }

    [TagField("A number for its voice, as Halo's units have. A conversation line with a sound for this number is said with that sound.", Min = 0, Max = 999, Group = "Animation and sound")]
    public int DialogueVariantNumber { get; private set; }

    [TagField("A hit that takes at least this much of its health makes it flinch, if its character has a clip for that. The names of these four are Halo's.", Min = 0, Max = 10, Group = "Flinching")]
    public float SoftPingThreshold { get; private set; }

    [TagField("How long after a flinch before another hit can make it flinch again.", Unit = "s", Min = 0, Max = 60, Group = "Flinching")]
    public float SoftPingInterruptTime { get; private set; } = 0.2f;

    [TagField("A hit that takes at least this much of its health makes it stagger, and cry out louder. More than 1 for never.", Min = 0, Max = 10, Group = "Flinching")]
    public float HardPingThreshold { get; private set; } = 0.25f;

    [TagField("How long a stagger stops it doing anything but turn. A player is never stopped.", Unit = "s", Min = 0, Max = 60, Group = "Flinching")]
    public float HardPingInterruptTime { get; private set; } = 0.6f;

    [TagField("A blow that takes this much of its health by itself kills it the hard way: with a louder cry, and a clip for being thrown and not for crumpling. The name is Halo's.", Min = 0, Max = 1, Group = "Flinching")]
    public float HardDeathThreshold { get; private set; } = 0.5f;

    public ObjectShape Shape => ObjectShape.Capsule;

    public Vector3 Size => new(Radius * 2, Math.Max(Height, Radius * 2), Radius * 2);

    /// <summary>The part a hit lands on, or null if no part covers that height.</summary>
    /// <param name="height">How far above its feet, in meters.</param>
    public BipedMaterial? FindMaterial(float height)
    {
        for (int i = 0; i < Materials.Count; i++)
        {
            TagBounds heights = Materials[i].Heights;
            if (height >= heights.Min && height <= heights.Max)
            {
                return Materials[i];
            }
        }

        return null;
    }

    /// <summary>The part that takes a hit which lands nowhere in particular, or null.</summary>
    public BipedMaterial? FindIndirectMaterial() =>
        IndirectDamageMaterial >= 0 && IndirectDamageMaterial < Materials.Count ? Materials[IndirectDamageMaterial] : null;
}

/// <summary>What a trigger does once it has been held charged for as long as it can be. The names are Halo's.</summary>
public enum OverchargedAction
{
    /// <summary>Nothing. It stays charged until the trigger is let go.</summary>
    None,

    /// <summary>The weapon blows up, with its detonation effect and damage.</summary>
    Explode,

    /// <summary>It fires, as if the trigger had been let go.</summary>
    Discharge,
}

/// <summary>Things to turn on for one of a weapon's triggers. The names are Halo's, which has more.</summary>
[Flags]
public enum TriggerFlags
{
    None = 0,

    /// <summary>It fires with fewer rounds left than a shot takes, and takes what there is.</summary>
    CanFireWithPartialAmmo = 1 << 0,

    /// <summary>Every projectile of one shot strays the same way, so they fly together.</summary>
    ProjectilesHaveIdenticalError = 1 << 1,

    /// <summary>After it discharges by itself, it fires every tick for its spew time, not at its rate of fire.</summary>
    DischargingSpews = 1 << 2,

    /// <summary>Its shots stray only while the weapon is not zoomed. Zoomed, they go exactly where it is aimed.</summary>
    UseErrorWhenUnzoomed = 1 << 3,

    /// <summary>It works as a switch: one pull turns it on, and it fires as if held until another turns it off.</summary>
    LocksInOnOffState = 1 << 4,

    /// <summary>Its shots start at the end of the barrel, not at the eyes of whoever fires it.</summary>
    ProjectilesUseWeaponOrigin = 1 << 5,

    /// <summary>Dropped, the weapon goes on firing where it lies, whether or not the trigger was held. Only for the first trigger.</summary>
    SticksWhenDropped = 1 << 6,
}

/// <summary>When a weapon's movement penalties apply. The names are Halo's.</summary>
public enum MovementPenalized
{
    /// <summary>All the time it is in hand.</summary>
    Always,

    /// <summary>Only while it is zoomed.</summary>
    WhenZoomed,
}

/// <summary>How a weapon's second trigger goes with its first. The names are Halo's.</summary>
public enum SecondaryTriggerMode
{
    /// <summary>It is fired by a first trigger that has been charged, or by a button of its own.</summary>
    Normal,

    /// <summary>The first trigger's button pulls both.</summary>
    SlavedToPrimary,

    /// <summary>While it is held, the first trigger does nothing.</summary>
    InhibitsPrimary,

    /// <summary>
    /// It fires nothing by itself. Each pull loads one of its shots, and the first trigger fires those before
    /// its own. The name is Halo's. What it does is this engine's reading of the name, since nothing published
    /// says what Halo did with it.
    /// </summary>
    LoadsAlternateAmmunition,

    /// <summary>
    /// It fires nothing by itself. Each pull loads one more of the first trigger's shots, and the next pull of
    /// the first trigger fires them all at once. The name is Halo's, and what it does is this engine's reading.
    /// </summary>
    LoadsMultiplePrimaryAmmunition,
}

/// <summary>
/// A weapon's second trigger. Halo keeps both of a weapon's triggers in one list. Here the
/// first trigger's fields are the weapon's own, and this holds what the second needs.
/// </summary>
public sealed class WeaponTrigger : TagStruct
{
    [TagField("What it fires.")]
    public TagReference<ProjectileTag> Projectile { get; private set; }

    [TagField("How many projectiles come out with each shot.", Min = 1, Max = 32)]
    public int ProjectilesPerShot { get; private set; } = 1;

    [TagField("How fast it can fire.", Unit = "per s", Min = 0.1f, Max = 60)]
    public float ShotsPerSecond { get; private set; } = 2;

    [TagField("Keeps firing, or charging again, for as long as it is held.")]
    public bool IsAutomatic { get; private set; }

    [TagField("How fast it fires once it has been held for the acceleration time. 0 for the same as above.", Unit = "per s", Min = 0, Max = 60)]
    public float FinalShotsPerSecond { get; private set; }

    [TagField("How long it must be held to get from the first rate to the final one. 0 fires at the final rate from the first shot.", Unit = "s", Min = 0, Max = 60)]
    public float AccelerationTime { get; private set; }

    [TagField("How long it takes to fall back to the first rate once it is let go. 0 for at once.", Unit = "s", Min = 0, Max = 60)]
    public float DecelerationTime { get; private set; }

    [TagField("How far its shots can stray from where it is aimed: at first, and after firing for a while.", Unit = "°", Min = 0, Max = 45)]
    public TagBounds ErrorAngle { get; private set; } = new(0, 0);

    [TagField("How many shots each one takes from the magazine. It will not fire with fewer left. The name is Halo's.", Min = 1, Max = 1_000)]
    public int RoundsPerShot { get; private set; } = 1;

    [TagField("How much hotter each shot makes the weapon, where 1 is as hot as it can get.", Min = 0, Max = 1)]
    public float HeatGeneratedPerRound { get; private set; }

    [TagField("How much of the weapon's battery each shot uses, where 1 is all of it.", Min = 0, Max = 1)]
    public float AgeGeneratedPerRound { get; private set; }

    [TagField("How long it must be held before it will fire. Let go sooner and nothing comes out. 0 for one that fires as soon as it is pulled.", Unit = "s", Min = 0, Max = 30)]
    public float ChargingTime { get; private set; }

    [TagField("How long it can then be held charged before the overcharged action happens.", Unit = "s", Min = 0, Max = 60)]
    public float ChargedTime { get; private set; }

    [TagField("What happens when it has been held charged for that long.")]
    public OverchargedAction OverchargedAction { get; private set; }

    [TagField("Appears when it starts to charge.")]
    public TagReference<EffectTag> ChargingEffect { get; private set; }

    [TagField("Appears at the end of the barrel with each shot.")]
    public TagReference<EffectTag> FiringEffect { get; private set; }

    [TagField("How loud each shot is.")]
    public NoiseVolume FiringNoise { get; private set; } = NoiseVolume.Loud;

    [TagField("Things to turn on.")]
    public TriggerFlags Flags { get; private set; }

    [TagField("After it discharges by itself, it goes on firing for this long whether or not it is held.", Unit = "s", Min = 0, Max = 60)]
    public float SpewTime { get; private set; }
}

/// <summary>
/// Everything about one of a weapon's triggers that firing it needs, whichever trigger it is.
/// Made from the tag each time it is asked for, and never kept.
/// </summary>
public readonly record struct TriggerSpec(
    TagSlot? Projectile, int ProjectilesPerShot, float ShotsPerSecond, bool IsAutomatic, TagBounds ErrorAngle, int RoundsPerShot,
    float HeatGeneratedPerRound, float AgeGeneratedPerRound, float ChargingTime, float ChargedTime, OverchargedAction OverchargedAction,
    TagSlot? ChargingEffect, TagSlot? FiringEffect, NoiseVolume FiringNoise, TriggerFlags Flags, float SpewTime,
    float FinalShotsPerSecond = 0, float AccelerationTime = 0, float DecelerationTime = 0)
{
    /// <summary>How fast it fires when it has spun up this far, from 0 to 1.</summary>
    public float FindShotsPerSecond(float spin) =>
        FinalShotsPerSecond <= 0 ? ShotsPerSecond
        : AccelerationTime <= 0 ? FinalShotsPerSecond
        : ShotsPerSecond + (FinalShotsPerSecond - ShotsPerSecond) * Math.Clamp(spin, 0, 1);

    public bool Has(TriggerFlags flag) => (Flags & flag) != 0;

    /// <summary>True if it has to be held for a while before it fires.</summary>
    public bool Charges => ChargingTime > 0;

    /// <summary>How many ticks it must be held to be charged.</summary>
    public int ChargingTicks => Math.Max(EngineInfo.ToTicks(ChargingTime), 1);
}

/// <summary>Something that can be held and fired.</summary>
[Tag("weapon", 3)]
public sealed class WeaponTag : Tag, IAppearance
{
    [TagField("What it looks like, pointing along negative Z. With no model, it is drawn as a box.", Group = "Looks")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("Width, height and length.", Unit = "m", Min = 0.01f, Max = 10, Group = "Looks")]
    public Vector3 Size { get; private set; } = new(0.08f, 0.2f, 0.8f);

    [TagField("The color it is drawn in. Not used with a model.", Group = "Looks")]
    public TagColor Color { get; private set; } = new(0.25f, 0.27f, 0.3f);

    [TagField("How heavy it is when dropped.", Unit = "kg", Min = 0.01f, Max = 1_000, Group = "Looks")]
    public float Mass { get; private set; } = 4;

    [TagField("Which of a character's clips go with it, such as rifle or pistol. With none, the character's first set is used.", Group = "Looks")]
    public string Label { get; private set; } = "";

    [TagField("The marker on whoever carries it that it is drawn at when it is not in hand, such as back or hip. With none, it is drawn behind them.", Group = "Looks")]
    public string StowMarker { get; private set; } = "";

    [TagField("What it looks like to whoever is holding it, as in Halo. With none, its ordinary model.", Group = "Looks")]
    public TagReference<ModelTag> FirstPersonModel { get; private set; }

    [TagField("The clips that move the arms of whoever is holding it, as in Halo. With none, it is drawn without arms.", Group = "Looks")]
    public TagReference<AnimationGraphTag> FirstPersonAnimations { get; private set; }

    [TagField("What it fires.", Group = "Firing")]
    public TagReference<ProjectileTag> Projectile { get; private set; }

    [TagField("How many projectiles come out with each shot. More than one for a shotgun.", Min = 1, Max = 32, Group = "Firing")]
    public int ProjectilesPerShot { get; private set; } = 1;

    [TagField("How fast it can fire.", Unit = "per s", Min = 0.1f, Max = 60, Group = "Firing")]
    public float ShotsPerSecond { get; private set; } = 10;

    [TagField("Keeps firing for as long as the trigger is held.", Group = "Firing")]
    public bool IsAutomatic { get; private set; } = true;

    [TagField("How fast it fires once the trigger has been held for the acceleration time, as a gun that spins up does. 0 for the same as above. Halo keeps the two as one pair, its maximum rate of fire.", Unit = "per s", Min = 0, Max = 60, Group = "Firing")]
    public float FinalShotsPerSecond { get; private set; }

    [TagField("How long the trigger must be held to get from the first rate to the final one. 0 fires at the final rate from the first shot.", Unit = "s", Min = 0, Max = 60, Group = "Firing")]
    public float AccelerationTime { get; private set; }

    [TagField("How long it takes to fall back to the first rate once the trigger is let go. 0 for at once.", Unit = "s", Min = 0, Max = 60, Group = "Firing")]
    public float DecelerationTime { get; private set; }

    [TagField("How long the trigger must be held to be charged, as in Halo. Charged and let go, it fires the second trigger's shot if the weapon has one, and its own if not. Let go sooner, it fires its own shot if there is a second trigger, and nothing if not. 0 for a weapon that fires as soon as it is pulled.", Unit = "s", Min = 0, Max = 30, Group = "Charging")]
    public float ChargingTime { get; private set; }

    [TagField("How long it can then be held charged before the overcharged action happens.", Unit = "s", Min = 0, Max = 60, Group = "Charging")]
    public float ChargedTime { get; private set; }

    [TagField("What happens when it has been held charged for that long.", Group = "Charging")]
    public OverchargedAction OverchargedAction { get; private set; }

    [TagField("Appears when it starts to charge.", Group = "Charging")]
    public TagReference<EffectTag> ChargingEffect { get; private set; }

    [TagField("Things to turn on for its first trigger.", Group = "Firing")]
    public TriggerFlags TriggerFlags { get; private set; }

    [TagField("After its first trigger discharges by itself, it goes on firing for this long whether or not it is held.", Unit = "s", Min = 0, Max = 60, Group = "Charging")]
    public float SpewTime { get; private set; }

    [TagField("How far shots can stray from where it is aimed: at first, and after firing for a while.",
        Unit = "°", Min = 0, Max = 45, OldNames = ["spread"], Group = "Accuracy")]
    public TagBounds ErrorAngle { get; private set; } = new(1, 1);

    [TagField("Shots can always stray at least this far.", Unit = "°", Min = 0, Max = 45, Group = "Accuracy")]
    public float MinimumError { get; private set; }

    [TagField("How long it must keep firing to become as inaccurate as it gets.", Unit = "s", Min = 0, Max = 60, Group = "Accuracy")]
    public float ErrorAccelerationTime { get; private set; } = 1;

    [TagField("How long it takes to settle again.", Unit = "s", Min = 0, Max = 60, Group = "Accuracy")]
    public float ErrorDecelerationTime { get; private set; } = 0.4f;

    [TagField("Shots before it must be reloaded. 0 for a weapon that needs no ammunition and never runs out, such as a vehicle's.", Min = 0, Max = 1_000, Group = "Ammunition")]
    public int Magazine { get; private set; } = 32;

    [TagField("Shots carried besides those in the magazine.", Min = 0, Max = 10_000, Group = "Ammunition")]
    public int SpareAmmo { get; private set; } = 96;

    [TagField("How long reloading takes.", Unit = "s", Min = 0, Max = 30, Group = "Ammunition")]
    public float ReloadTime { get; private set; } = 1.6f;

    [TagField("How much hotter each shot makes it, where 1 is as hot as it can get. 0 for a weapon that never heats up.", Min = 0, Max = 1, Group = "Heat")]
    public float HeatGeneratedPerRound { get; private set; }

    [TagField("As hot as this, it overheats: it will not fire until it has cooled to the recovery threshold.", Min = 0.01f, Max = 1, Group = "Heat")]
    public float OverheatedThreshold { get; private set; } = 1;

    [TagField("An overheated weapon fires again once it is cooler than this.", Min = 0, Max = 1, Group = "Heat")]
    public float HeatRecoveryThreshold { get; private set; } = 0.3f;

    [TagField("How fast it cools while it is not overheated.", Unit = "per s", Min = 0, Max = 100, Group = "Heat")]
    public float HeatLossPerSecond { get; private set; } = 0.5f;

    [TagField("How fast it cools while it is overheated, as in Halo 3. 0 for the same.", Unit = "per s", Min = 0, Max = 100, Group = "Heat")]
    public float OverheatedHeatLossPerSecond { get; private set; }

    [TagField("Appears when it overheats.", Group = "Heat")]
    public TagReference<EffectTag> OverheatedEffect { get; private set; }

    [TagField("Hotter than this, each shot may blow the weapon up in its holder's hands, as in Halo. Above the overheated threshold it can never be reached. 0 for never.", Min = 0, Max = 1, Group = "Heat")]
    public float HeatDetonationThreshold { get; private set; }

    [TagField("How likely each shot above that is to blow it up.", Min = 0, Max = 1, Group = "Heat")]
    public float HeatDetonationFraction { get; private set; }

    [TagField("Done to everything near a weapon that blows up.", Group = "Heat")]
    public TagReference<DamageEffectTag> DetonationDamageEffect { get; private set; }

    [TagField("Appears where a weapon blows up.", Group = "Heat")]
    public TagReference<EffectTag> DetonationEffect { get; private set; }

    [TagField("How much of its battery each shot uses, where 1 is all of it. Halo calls a battery's wear its age. A drained battery never comes back. 0 for a weapon with no battery.", Min = 0, Max = 1, Group = "Battery")]
    public float AgeGeneratedPerRound { get; private set; }

    [TagField("A drained battery slows cooling by this much of itself, and a half-drained one by half as much.", Min = 0, Max = 1, Group = "Battery")]
    public float AgeHeatRecoveryPenalty { get; private set; }

    [TagField("A drained battery makes the wait between shots longer by this much of itself.", Min = 0, Max = 10, Group = "Battery")]
    public float AgeRateOfFirePenalty { get; private set; }

    [TagField("With more of the battery used than this, a shot may misfire: it costs heat and battery and nothing comes out. 1 for never.", Min = 0, Max = 1, Group = "Battery")]
    public float AgeMisfireStart { get; private set; } = 1;

    [TagField("How likely a misfire is with the battery fully drained. Less before that, down to none at the start above.", Min = 0, Max = 1, Group = "Battery")]
    public float AgeMisfireChance { get; private set; }

    [TagField("How much of their camouflage each shot takes off whoever fires it, where 1 is all of it. It never takes the last of it, and it grows back.", Min = 0, Max = 1, Group = "Firing")]
    public float ActiveCamoDing { get; private set; } = 0.3f;

    [TagField("How loud each shot is.", Group = "Firing")]
    public NoiseVolume FiringNoise { get; private set; } = NoiseVolume.Loud;

    [TagField("An actor firing this weapon fires as this rank does, whatever its own rank says, as in Halo. For a vehicle's weapon. With none, it fires as it always does.", Group = "Firing")]
    public TagReference<ActorVariantTag> ActorFiringParameters { get; private set; }

    [TagField("Done to what a melee with this weapon hits. With none, whoever holds it uses their own.", Group = "Melee")]
    public TagReference<DamageEffectTag> MeleeDamage { get; private set; }

    [TagField("What a player who swings this weapon is shown as they do: a shake of the view, as a rule. The name is Halo's.", Group = "Melee")]
    public TagReference<DamageResponseTag> PlayerMeleeResponse { get; private set; }

    [TagField("What a player who fires this weapon is shown and feels with each shot: a shake of the controller, as a rule. Halo's weapons name a damage effect for this, their firing damage.", Group = "Effects")]
    public TagReference<DamageResponseTag> PlayerFiringResponse { get; private set; }

    [TagField("A player's shots bend towards an enemy this close to where they aim, and the crosshair turns red. Only a controller's shots bend. 0 for none. The names of these five are Halo's.", Unit = "°", Min = 0, Max = 90, Group = "Aim help")]
    public float AutoaimAngle { get; private set; }

    [TagField("And this near.", Unit = "m", Min = 0, Max = 1_000, Group = "Aim help")]
    public float AutoaimRange { get; private set; }

    [TagField("With a controller, the view is slowed and drawn along by an enemy this close to where it points. 0 for none.", Unit = "°", Min = 0, Max = 90, Group = "Aim help")]
    public float MagnetismAngle { get; private set; }

    [TagField("And this near.", Unit = "m", Min = 0, Max = 1_000, Group = "Aim help")]
    public float MagnetismRange { get; private set; }

    [TagField("How many steps of zoom it has. Each press of the zoom button goes to the next, and after the last back to none. 0 for a weapon with no zoom. The names of these two are Halo's.", Min = 0, Max = 8, Group = "Zoom")]
    public int ZoomLevels { get; private set; }

    [TagField("How many times nearer things look at the first step, and at the last. Steps between are spread evenly.", Min = 1, Max = 50, Group = "Zoom")]
    public TagBounds ZoomMagnificationRange { get; private set; } = new(2, 2);

    [TagField("Appears as it zooms in a step. Halo has a sound here: an effect brings its own.", Group = "Zoom")]
    public TagReference<EffectTag> ZoomInEffect { get; private set; }

    [TagField("Appears as it zooms out to nothing.", Group = "Zoom")]
    public TagReference<EffectTag> ZoomOutEffect { get; private set; }

    [TagField("A player's aim is only helped while it is zoomed, as Halo's sniper rifle's is.", Group = "Aim help")]
    public bool AimAssistsOnlyWhenZoomed { get; private set; }

    [TagField("When the two penalties below apply.", Group = "Slowing the holder")]
    public MovementPenalized MovementPenalized { get; private set; }

    [TagField("How much slower whoever holds it goes forward and back, where 1 is not at all.", Min = 0, Max = 1, Group = "Slowing the holder")]
    public float ForwardMovementPenalty { get; private set; }

    [TagField("How much slower they go from side to side.", Min = 0, Max = 1, Group = "Slowing the holder")]
    public float SidewaysMovementPenalty { get; private set; }

    [TagField("A shot never bends further than this from where it was aimed, or than the autoaim angle if that is more.", Unit = "°", Min = 0, Max = 90, Group = "Aim help")]
    public float DeviationAngle { get; private set; }

    [TagField("The help is at full strength out to this share of each angle and range, and fades to nothing at the whole of it. Halo's own share is disputed: half, or all.", Min = 0, Max = 1, Group = "Aim help")]
    public float AimAssistFullStrength { get; private set; } = 0.5f;

    [TagField("How wide the space in front of the eyes is that a melee can land in.", Unit = "°", Min = 1, Max = 170, Group = "Melee")]
    public float DamagePyramidWidth { get; private set; } = 40;

    [TagField("How tall that space is.", Unit = "°", Min = 1, Max = 170, Group = "Melee")]
    public float DamagePyramidHeight { get; private set; } = 30;

    [TagField("How far that space reaches.", Unit = "m", Min = 0.1f, Max = 20, Group = "Melee")]
    public float DamagePyramidDepth { get; private set; } = 2;

    [TagField("An enemy this near, and close to where it is aimed, is run at while the melee swings. 0 for never.", Unit = "m", Min = 0, Max = 50, Group = "Melee")]
    public float MeleeLungeRange { get; private set; } = 3.5f;

    [TagField("How close to where it is aimed that enemy must be.", Unit = "°", Min = 0, Max = 90, Group = "Melee")]
    public float MeleeLungeAngle { get; private set; } = 20;

    [TagField("Appears at the end of the barrel with each shot.", OldNames = ["fire_effect"], Group = "Effects")]
    public TagReference<EffectTag> FiringEffect { get; private set; }

    [TagField("Appears when the trigger is pulled with nothing left to fire.", Group = "Effects")]
    public TagReference<EffectTag> EmptyEffect { get; private set; }

    [TagField("Appears when reloading starts.", Group = "Effects")]
    public TagReference<EffectTag> ReloadingEffect { get; private set; }

    [TagField("Appears when it is taken in hand: swapped to, or picked up.", Group = "Effects")]
    public TagReference<EffectTag> ReadyEffect { get; private set; }

    [TagField("Its second trigger, if it has one: another way to fire it. It is what a first trigger that charges fires once it is charged.", MaxCount = 1, Group = "Second trigger")]
    public TagBlock<WeaponTrigger> SecondaryTrigger { get; private set; } = TagBlock<WeaponTrigger>.Empty;

    [TagField("How the second trigger goes with the first.", Group = "Second trigger")]
    public SecondaryTriggerMode SecondaryTriggerMode { get; private set; }

    [TagField("The most shots a second trigger that loads ammunition can have loaded at once. The name is Halo's.", Min = 0, Max = 16, Group = "Second trigger")]
    public int MaximumAlternateShotsLoaded { get; private set; }

    [TagField("The grenade button pulls the second trigger, and whoever holds this weapon throws no grenades. The name is Halo's.", Group = "Second trigger")]
    public bool SecondaryTriggerOverridesGrenades { get; private set; }

    public ObjectShape Shape => ObjectShape.Box;

    /// <summary>How many times nearer things look at a step of zoom. 1 for none.</summary>
    /// <param name="level">0 for not zoomed, then 1 for the first step.</param>
    public float FindMagnification(int level)
    {
        if (level <= 0 || ZoomLevels <= 0)
        {
            return 1;
        }

        // The levels are spaced by equal ratios and not equal steps, as in Halo: each is as many times the one before.
        TagBounds range = ZoomMagnificationRange;
        float share = ZoomLevels > 1 ? (Math.Min(level, ZoomLevels) - 1) / (float)(ZoomLevels - 1) : 0;
        (float least, float most) = (Math.Max(range.Min, 1), Math.Max(range.Max, 1));
        return least * MathF.Pow(most / least, share);
    }

    /// <summary>How fast its first trigger fires when it has spun up this far, from 0 to 1.</summary>
    public float FindShotsPerSecond(float spin) => GetTrigger(0).FindShotsPerSecond(spin);

    /// <summary>True if its second trigger loads shots for the first to fire, and fires nothing by itself.</summary>
    public bool LoadsShots => HasSecondaryTrigger
        && SecondaryTriggerMode is SecondaryTriggerMode.LoadsAlternateAmmunition or SecondaryTriggerMode.LoadsMultiplePrimaryAmmunition;

    /// <summary>True if it has a second trigger.</summary>
    public bool HasSecondaryTrigger => SecondaryTrigger.Count > 0;

    /// <summary>True if either trigger heats it up.</summary>
    public bool HeatsUp => HeatGeneratedPerRound > 0 || (HasSecondaryTrigger && SecondaryTrigger[0].HeatGeneratedPerRound > 0);

    /// <summary>True if either trigger wears its battery.</summary>
    public bool HasBattery => AgeGeneratedPerRound > 0 || (HasSecondaryTrigger && SecondaryTrigger[0].AgeGeneratedPerRound > 0);

    /// <summary>What firing one of its triggers needs.</summary>
    /// <param name="index">0 for the first, 1 for the second. The weapon must have a second to be asked for it.</param>
    public TriggerSpec GetTrigger(int index)
    {
        if (index == 0)
        {
            return new TriggerSpec(
                Projectile.Slot, ProjectilesPerShot, ShotsPerSecond, IsAutomatic, ErrorAngle, 1, HeatGeneratedPerRound, AgeGeneratedPerRound,
                ChargingTime, ChargedTime, OverchargedAction, ChargingEffect.Slot, FiringEffect.Slot, FiringNoise, TriggerFlags, SpewTime,
                FinalShotsPerSecond, AccelerationTime, DecelerationTime);
        }

        WeaponTrigger second = SecondaryTrigger[0];
        return new TriggerSpec(
            second.Projectile.Slot, second.ProjectilesPerShot, second.ShotsPerSecond, second.IsAutomatic, second.ErrorAngle, second.RoundsPerShot,
            second.HeatGeneratedPerRound, second.AgeGeneratedPerRound, second.ChargingTime, second.ChargedTime, second.OverchargedAction,
            second.ChargingEffect.Slot, second.FiringEffect.Slot, second.FiringNoise, second.Flags, second.SpewTime,
            second.FinalShotsPerSecond, second.AccelerationTime, second.DecelerationTime);
    }

    /// <summary>
    /// How hot a weapon is now, and whether it is still overheated, given how hot it
    /// was when its heat was last written down and how long ago that was. Heat is
    /// only written down when a shot is fired, so a weapon lying on the ground cools
    /// without anything looking at it.
    /// </summary>
    /// <param name="seconds">How long ago it was written down.</param>
    /// <param name="age">How much of its battery is used, which slows cooling.</param>
    public (float Heat, bool IsOverheated) FindHeat(float heat, bool isOverheated, float seconds, float age = 0)
    {
        // A worn battery cools more slowly, which is the same as less time having gone by.
        seconds *= Math.Max(1 - AgeHeatRecoveryPenalty * age, 0);
        if (isOverheated)
        {
            // It cools at its overheated rate down to where it recovers, and at its usual rate after that.
            float slow = OverheatedHeatLossPerSecond > 0 ? OverheatedHeatLossPerSecond : HeatLossPerSecond;
            float toRecover = slow > 0 ? Math.Max(heat - HeatRecoveryThreshold, 0) / slow : float.MaxValue;
            if (seconds < toRecover)
            {
                return (heat - slow * seconds, true);
            }

            (heat, seconds) = (Math.Min(heat, HeatRecoveryThreshold), seconds - toRecover);
        }

        return (Math.Max(heat - HeatLossPerSecond * seconds, 0), false);
    }
}

public enum ProjectileFuse
{
    /// <summary>Goes off as soon as it hits anything.</summary>
    Impact,
    /// <summary>Bounces until its time runs out, then goes off.</summary>
    Timer,
}

/// <summary>Something fired or thrown.</summary>
[Tag("projectile", 1)]
public sealed class ProjectileTag : Tag, IAppearance
{
    [TagField("What it looks like. With no model, it is drawn as its simple shape.", Group = "Looks")]
    public TagReference<ModelTag> Model { get; private set; }

    [TagField("The simple shape it is drawn as.", Group = "Looks")]
    public ObjectShape Shape { get; private set; } = ObjectShape.Sphere;

    [TagField("Width, height and length it is drawn at.", Unit = "m", Min = 0.001f, Max = 10, Group = "Looks")]
    public Vector3 Size { get; private set; } = new(0.05f, 0.05f, 0.05f);

    [TagField("The color it is drawn in. Not used with a model.", Group = "Looks")]
    public TagColor Color { get; private set; } = new(1, 0.85f, 0.4f);

    [TagField("How far it is from its middle to what it hits. 0 for a bullet.", Unit = "m", Min = 0, Max = 2, Group = "Flying")]
    public float Radius { get; private set; }

    [TagField("How fast it starts.", Unit = "m/s", Min = 0, Max = 2_000, Group = "Flying")]
    public float Speed { get; private set; } = 100;

    [TagField("How much gravity pulls on it. 0 flies straight, 1 falls normally.", Min = 0, Max = 10, Group = "Flying")]
    public float Gravity { get; private set; }

    [TagField("How fast it can turn towards whoever it was fired at, as Halo's needles do. A player's shot follows whoever their aim was on when it was fired, and an actor's follows its target. 0 for a shot that never turns. The name is Halo's.", Unit = "°/s", Min = 0, Max = 3_600, Group = "Flying")]
    public float GuidedAngularVelocity { get; private set; }

    [TagField("What makes it go off.", Group = "Flying")]
    public ProjectileFuse Fuse { get; private set; }

    [TagField("How long it lasts. A timer goes off at the end. Anything else disappears.", Unit = "s", Min = 0.02f, Max = 60, Group = "Flying")]
    public float Lifetime { get; private set; } = 3;

    [TagField("How much speed it keeps when it bounces straight back.", Min = 0, Max = 1, Group = "Flying")]
    public float Bounciness { get; private set; } = 0.4f;

    [TagField("How much sliding speed it loses with each bounce.", Min = 0, Max = 1, Group = "Flying")]
    public float Grip { get; private set; } = 0.3f;

    [TagField("How loud it is when it hits or bounces.", Group = "Noise and warning")]
    public NoiseVolume ImpactNoise { get; private set; } = NoiseVolume.Quiet;

    [TagField("How loud it is when it goes off. Only matters if it has detonation damage or an effect.", Group = "Noise and warning")]
    public NoiseVolume DetonationNoise { get; private set; } = NoiseVolume.Shout;

    [TagField("Enemies can notice it when it flies past this close.", Unit = "m", Min = 0, Max = 100, Group = "Noise and warning")]
    public float AiPerceptionRadius { get; private set; } = 2.5f;

    [TagField("Actors this close may run away from it. 0 for things nobody could run from, such as bullets.", Unit = "m", Min = 0, Max = 100, Group = "Noise and warning")]
    public float DangerRadius { get; private set; }

    [TagField("Done to whatever it hits.", Group = "Hitting")]
    public TagReference<DamageEffectTag> ImpactDamage { get; private set; }

    [TagField("Appears where it hits or bounces.", Group = "Hitting")]
    public TagReference<EffectTag> ImpactEffect { get; private set; }

    [TagField("Done to everything nearby when it goes off.", Group = "Blowing up")]
    public TagReference<DamageEffectTag> DetonationDamage { get; private set; }

    [TagField("Appears when it goes off.", Group = "Blowing up")]
    public TagReference<EffectTag> DetonationEffect { get; private set; }

    [TagField("What it does differently on some materials, as in Halo: sparks from metal, dust from stone. One entry for each material that should differ.", MaxCount = 32, Group = "Hitting")]
    public TagBlock<ProjectileMaterialResponse> MaterialResponses { get; private set; } = TagBlock<ProjectileMaterialResponse>.Empty;

    /// <summary>What appears where it hits a material: that material's own effect if it has an entry, and the usual one if not.</summary>
    public TagSlot? FindImpactEffect(MaterialType material)
    {
        for (int i = 0; i < MaterialResponses.Count; i++)
        {
            if (MaterialResponses[i].Material == material)
            {
                return MaterialResponses[i].Effect.Slot;
            }
        }

        return ImpactEffect.Slot;
    }

    /// <summary>What appears where it goes off against a material: that material's own effect if it names one, and the usual one if not.</summary>
    public TagSlot? FindDetonationEffect(MaterialType material)
    {
        for (int i = 0; i < MaterialResponses.Count; i++)
        {
            if (MaterialResponses[i].Material == material && MaterialResponses[i].DetonationEffect.Slot is TagSlot effect)
            {
                return effect;
            }
        }

        return DetonationEffect.Slot;
    }
}

/// <summary>What getting hurt by something does.</summary>
[Tag("damage_effect", 2)]
public sealed class DamageEffectTag : Tag
{
    [TagField("How much it hurts at the edge of an explosion.", Min = 0, Max = 100_000, Group = "Damage")]
    public float DamageLowerBound { get; private set; }

    [TagField("How much it hurts at its worst, before shields. Picked at random each time.", Min = 0, Max = 100_000, OldNames = ["damage"], Group = "Damage")]
    public TagBounds DamageUpperBound { get; private set; } = new(10, 10);

    [TagField("How hard it pushes things away.", Unit = "N·s", Min = 0, Max = 100_000, Group = "Damage")]
    public float Push { get; private set; } = 20;

    [TagField("For explosions: how far it reaches, fading towards the edge.", Unit = "m", Min = 0, Max = 100, Group = "Damage")]
    public float Radius { get; private set; }

    [TagField("The kind of thing that did it.", Group = "Damage")]
    public DamageCategory Category { get; private set; }

    [TagField("Things to turn on.", Group = "Damage")]
    public DamageFlags Flags { get; private set; }

    [TagField("Something more that it does.", Group = "Damage")]
    public DamageSideEffect SideEffect { get; private set; }

    [TagField("What a player hit by it sees and feels, as in Halo 3. With none, the one the globals name.", Group = "What the player feels")]
    public TagReference<DamageResponseTag> DamageResponse { get; private set; }

    [TagField("How much of their camouflage a hit takes off whoever it hurts, where 1 is all of it. It grows back.", Min = 0, Max = 1, Group = "Camouflage and vehicles")]
    public float ActiveCamouflageDamage { get; private set; }

    [TagField("How much of a hit that lands on a vehicle is kept from its riders, where 1 is all of it. What is left is then cut down by the vehicle's own share. The name is Halo's.", Min = 0, Max = 1, Group = "Camouflage and vehicles")]
    public float VehiclePassthroughPenalty { get; private set; }

    [TagField("Jolts the aim of a player it hurts by up to this much, for good, as a big hit does in Halo. It changes where their next shot goes.", Unit = "°", Min = 0, Max = 45, Group = "What the player feels")]
    public float PermanentCameraImpulseAngle { get; private set; }

    [TagField("How much each hit stuns whoever it hurts, where 1 slows them as much as the globals allow. Hits add up, as in Halo.", Min = 0, Max = 1, Group = "What the player feels")]
    public float Stun { get; private set; }

    [TagField("Hits by this never stun anyone more than this, however many land.", Min = 0, Max = 1, Group = "What the player feels")]
    public float MaximumStun { get; private set; } = 1;

    [TagField("How much longer each hit keeps them stunned.", Unit = "s", Min = 0, Max = 30, Group = "What the player feels")]
    public float StunTime { get; private set; }

    [TagField("Materials it does more or less to. Any material not listed takes it as it is.", MaxCount = 32, Group = "Damage")]
    public TagBlock<DamageModifier> Modifiers { get; private set; } = TagBlock<DamageModifier>.Empty;

    public bool Has(DamageFlags flag) => (Flags & flag) != 0;

    /// <summary>What damage to a material is multiplied by. 1 if the material is not listed.</summary>
    public float FindModifier(MaterialType material)
    {
        for (int i = 0; i < Modifiers.Count; i++)
        {
            if (Modifiers[i].Material == material)
            {
                return Modifiers[i].Scale;
            }
        }

        return 1;
    }

    public override IEnumerable<(string Field, string Message)> FindProblems()
    {
        for (int i = 0; i < Modifiers.Count; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (Modifiers[j].Material == Modifiers[i].Material)
                {
                    yield return ($"modifiers[{i}].material", "This material is already listed. Only the first one counts.");
                }
            }
        }
    }
}

[Flags]
public enum EffectFlags
{
    None = 0,
    /// <summary>
    /// The game needs it to be seen or heard, such as an explosion. When there is no room
    /// for it, it takes the place of an effect without this. The name is Halo's.
    /// </summary>
    RequiredForGameplay = 1 << 0,
}

/// <summary>Something brief that is seen and heard, such as sparks or an explosion: bursts of particles, a sound, or both.</summary>
[Tag("effect", 1)]
public sealed class EffectTag : Tag
{
    [TagField("Things to turn on.")]
    public EffectFlags Flags { get; private set; }

    /// <summary>True if the game needs it seen or heard, so that it is never the one left out when room is short.</summary>
    public bool IsRequired => (Flags & EffectFlags.RequiredForGameplay) != 0;

    [TagField("The bursts that make it up. All start together.", MaxCount = 16)]
    public TagBlock<EffectBurst> Bursts { get; private set; } = TagBlock<EffectBurst>.Empty;

    [TagField("Heard where it appears. Actors do not hear this: what they hear is set where the noise is made.")]
    public TagReference<SoundTag> Sound { get; private set; }

    [TagField("A mark it leaves on the level or on solid scenery, if it appears within half a meter of either. Halo lists decals among an effect's parts.")]
    public TagReference<DecalTag> Decal { get; private set; }

    [TagField("A light it gives off where it appears, such as the flash of a shot. Halo lists lights among an effect's parts.")]
    public TagReference<LightTag> Light { get; private set; }

    /// <summary>How long until every particle is gone, in seconds.</summary>
    public float Duration
    {
        get
        {
            float longest = 0;
            for (int i = 0; i < Bursts.Count; i++)
            {
                longest = Math.Max(longest, Bursts[i].Lifetime);
            }

            return longest;
        }
    }
}

public sealed class EffectBurst : TagStruct
{
    [TagField("How many particles.", Min = 1, Max = 200)]
    public int Count { get; private set; } = 12;

    [TagField("Their color at the start.")]
    public TagColor Color { get; private set; } = new(1, 0.8f, 0.3f);

    [TagField("Their color as they fade away.")]
    public TagColor EndColor { get; private set; } = new(0.6f, 0.2f, 0.1f);

    [TagField("How big they start.", Unit = "m", Min = 0.001f, Max = 10)]
    public float Size { get; private set; } = 0.05f;

    [TagField("How big they end.", Unit = "m", Min = 0, Max = 10)]
    public float EndSize { get; private set; }

    [TagField("How fast the quickest ones fly out.", Unit = "m/s", Min = 0, Max = 100)]
    public float Speed { get; private set; } = 4;

    [TagField("How wide they spread. 0 is a jet, 180 goes every way.", Unit = "°", Min = 0, Max = 180)]
    public float Spread { get; private set; } = 60;

    [TagField("How much gravity pulls on them. Negative rises, like smoke.", Min = -10, Max = 10)]
    public float Gravity { get; private set; } = 1;

    [TagField("How long the longest ones last.", Unit = "s", Min = 0.02f, Max = 20)]
    public float Lifetime { get; private set; } = 0.5f;
}
