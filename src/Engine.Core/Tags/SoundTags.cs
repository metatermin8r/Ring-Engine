
namespace Engine.Core.Tags;

/// <summary>What kind of sound something is. The names are Halo's. There is room for more.</summary>
public enum SoundClass
{
    UnitDialog,
    WeaponFire,
    WeaponReady,
    WeaponReload,
    WeaponEmpty,
    ProjectileImpact,
    ProjectileDetonation,
    UnitFootsteps,
    DeviceDoor,
    Music,
    /// <summary>A vehicle hitting something, coming down on its springs, or slipping. The names of this and the next are Halo's.</summary>
    VehicleCollision,
    VehicleEngine,
}

/// <summary>
/// A sound that goes on until it is stopped: music, or a noise that fills a place.
/// The shape is Halo's: a start played once, a loop that goes round, and an end
/// played once when it stops, with a second loop and end to change to. Halo's
/// extra detail sounds are not here.
/// </summary>
[Tag("sound_looping", 1)]
public sealed class SoundLoopingTag : Tag
{
    [TagField("Played once as it starts, before the loop. With none, the loop starts at once.")]
    public TagReference<SoundTag> Start { get; private set; }

    [TagField("Goes round for as long as it plays.")]
    public TagReference<SoundTag> Loop { get; private set; }

    [TagField("Played once when it is stopped.")]
    public TagReference<SoundTag> End { get; private set; }

    [TagField("Goes round in place of the loop while a script has set it to its alternate.")]
    public TagReference<SoundTag> AlternateLoop { get; private set; }

    [TagField("Played once when it is stopped while set to its alternate. With none, the usual end.")]
    public TagReference<SoundTag> AlternateEnd { get; private set; }

    [TagField("How loud it is, from 0 to 1, before a script's own scale.", Min = 0, Max = 1)]
    public float Gain { get; private set; } = 1;

    public override IEnumerable<(string Field, string Message)> FindWarnings()
    {
        if (Loop.Slot is null)
        {
            yield return ("loop", "With no loop it has nothing to play between its start and its end.");
        }
    }
}

/// <summary>
/// One sound, in several versions. A different one is picked each time it plays,
/// which is where the variety in what characters say comes from. Made by Tool from
/// WAV files.
/// </summary>
/// <remarks>
/// Not art: how long each version lasts decides how long whoever says it is
/// busy speaking, and how long a script waits for it, as in Halo. So bringing a
/// sound in again at another length makes old checkpoints unusable.
/// </remarks>
[Tag("sound", 1)]
public sealed class SoundTag : Tag
{
    public const int LowestRate = 8_000;
    public const int HighestRate = 48_000;

    [TagField("The file, or the first of the files, it was imported from.", IsImported = true, Group = "From the file")]
    public string Source { get; private set; } = "";

    [TagField("What kind of sound it is. Speech is never dropped to make room for another sound.", Group = "Playing")]
    public SoundClass SoundClass { get; private set; }

    [TagField("Inside this distance it is heard at its full volume.", Unit = "m", Min = 0, Max = 1_000, Group = "Playing")]
    public float MinimumDistance { get; private set; } = 5;

    [TagField("Beyond this distance it is not heard at all.", Unit = "m", Min = 0, Max = 1_000, Group = "Playing")]
    public float MaximumDistance { get; private set; } = 45;

    [TagField("How much higher or lower it may sound from one time to the next. 1 is as recorded.", Min = 0.5f, Max = 2, Group = "Playing")]
    public TagBounds RandomPitchBounds { get; private set; } = new(0.97f, 1.03f);

    [TagField("How loud it is. 1 is as recorded.", Min = 0, Max = 1, Group = "Playing")]
    public float Gain { get; private set; } = 1;

    [TagField("For a sound that is played to a scale from 0 to 1, such as an engine's by its speed: how loud it is at 0, as a share of its gain. The names of these four are Halo's.", Min = 0, Max = 1, Group = "Changing with strength")]
    public float ZeroGainModifier { get; private set; } = 1;

    [TagField("How much higher or lower it sounds at 0. 1 is as recorded.", Min = 0.5f, Max = 2, Group = "Changing with strength")]
    public float ZeroPitchModifier { get; private set; } = 1;

    [TagField("How loud it is at 1.", Min = 0, Max = 1, Group = "Changing with strength")]
    public float OneGainModifier { get; private set; } = 1;

    [TagField("How much higher or lower it sounds at 1.", Min = 0.5f, Max = 2, Group = "Changing with strength")]
    public float OnePitchModifier { get; private set; } = 1;

    [TagField("How many samples there are in a second.", Unit = "Hz", Min = LowestRate, Max = HighestRate, IsImported = true, Group = "From the file")]
    public int SampleRate { get; private set; } = 22_050;

    [TagField("1 for mono, 2 for stereo.", Min = 1, Max = 2, IsImported = true, Group = "From the file")]
    public int Channels { get; private set; } = 1;

    [TagField("The versions of it. Importing again keeps their volumes.", MaxCount = 32, IsImported = true, Group = "From the file")]
    public TagBlock<SoundPermutation> Permutations { get; private set; } = TagBlock<SoundPermutation>.Empty;

    [TagField("Every version one after another, as 16-bit samples.", IsImported = true, Group = "From the file")]
    public TagData Samples { get; private set; } = TagData.Empty;

    /// <summary>
    /// How long one version lasts at the pitch it was recorded at, in seconds. It
    /// is worked out from what the tag says about the samples, never from the samples.
    /// </summary>
    public float GetSeconds(int version) =>
        (uint)version < (uint)Permutations.Count
            ? Permutations[version].Length / (float)(Math.Max(SampleRate, 1) * Math.Max(Channels, 1) * sizeof(short))
            : 0;

    /// <summary>
    /// Which version is heard. The same tick and source always give the same one,
    /// so the simulation and whoever plays the sound agree without asking each other.
    /// </summary>
    /// <param name="source">A number for whatever made it, so that two things in one tick do not sound alike.</param>
    public static int PickVersion(int count, int tick, uint source) => count <= 0 ? 0 : (int)(Mix(tick, source) % (uint)count);

    /// <summary>Scrambles a tick and a source into a number that looks random but is always the same.</summary>
    public static uint Mix(int tick, uint source)
    {
        uint mixed = (uint)tick * 2654435761 ^ source * 2246822519;
        mixed ^= mixed >> 15;
        mixed *= 2246822519;
        return mixed ^ mixed >> 13;
    }

    /// <summary>The samples of one version. Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<byte> GetSamples(int permutation) =>
        Samples.Bytes.Slice(Permutations[permutation].Start, Permutations[permutation].Length);

    public override string? FindDataProblem()
    {
        int frame = sizeof(short) * Math.Max(Channels, 1);
        foreach (SoundPermutation permutation in Permutations)
        {
            if (permutation.Start < 0 || permutation.Length < 0 || (long)permutation.Start + permutation.Length > Samples.Bytes.Length
                || permutation.Start % frame != 0 || permutation.Length % frame != 0)
            {
                return "A version of the sound does not fit the samples that are stored.";
            }
        }

        return null;
    }
}

public sealed class SoundPermutation : TagStruct
{
    [TagField("What is said, or the name of the file it came from. Shown when speech is drawn on screen.", IsImported = true)]
    public string Name { get; private set; } = "";

    [TagField("How loud this version is, compared with the others.", Min = 0, Max = 1)]
    public float Gain { get; private set; } = 1;

    [TagField("Where it starts in the samples.", Unit = "bytes", IsImported = true)]
    public int Start { get; private set; }

    [TagField("How long it is.", Unit = "bytes", IsImported = true)]
    public int Length { get; private set; }
}

/// <summary>
/// The situations a character can have a line for. The names are those of Halo's
/// dialogue tag. There is room for more: adding one changes no existing tag.
/// </summary>
public enum DialogueSlot
{
    IdleNoncombat,
    IdleCombat,
    NewCombatAlone,
    OldEnemySighted,
    Surprise,
    LostContact,
    SearchStart,
    SearchAbandon,
    PainBodyMinor,
    PainBodyMajor,
    PainShield,
    DeathQuiet,
    DeathViolent,
    GrenadeThrowing,
    GrenadeSighted,
    Cover,
    HidingFinished,
    Advance,
    Retreat,
    Flee,
    FleeLeaderDied,
    Berserk,
    KilledEnemy,
    FriendDied,

    /// <summary>On being hurt by a player who is on its side. Halo's name.</summary>
    HurtFriendPlayer,
    /// <summary>On a friend being killed by a player who is on their side. Halo's name.</summary>
    FriendKilledByFriendlyPlayer,
    /// <summary>On a player having killed one friend too many, so that its side turns on them. Halo's name.</summary>
    FriendBetrayed,
    /// <summary>On its side forgiving a player it had turned on, once it sees them again.</summary>
    Forgiven,

    // What did the damage chooses these, as in Halo. A character with no line for one says the plain line instead.
    PainFalling,
    DeathFalling,
    DeathAgonizing,
    DeathFlying,
    KilledEnemyBullet,
    KilledEnemyEnergy,
    KilledEnemySniper,
    KilledEnemyGrenade,
    KilledEnemyExplosion,
    KilledEnemyMelee,
    KilledEnemyFlame,
    KilledEnemyShotgun,
    KilledEnemyVehicle,
    KilledEnemyMountedWeapon,

    /// <summary>On hurting an enemy without killing them. Halo's name, as the ones after it are, each for one kind of damage.</summary>
    HurtEnemy,
    HurtEnemyBullet,
    HurtEnemyEnergy,
    HurtEnemySniper,
    HurtEnemyGrenade,
    HurtEnemyExplosion,
    HurtEnemyMelee,
    HurtEnemyFlame,
    HurtEnemyShotgun,
    HurtEnemyVehicle,
    HurtEnemyMountedWeapon,
}

/// <summary>What a character says in each situation. A biped names the one it speaks with.</summary>
[Tag("dialogue", 1)]
public sealed class DialogueTag : Tag
{
    [TagField("Said now and then while it suspects nothing.", Group = "Idling and searching")]
    public TagReference<SoundTag> IdleNoncombat { get; private set; }

    [TagField("Said now and then during a fight.", Group = "Idling and searching")]
    public TagReference<SoundTag> IdleCombat { get; private set; }

    [TagField("On seeing an enemy when there was no fight going on.", Group = "Idling and searching")]
    public TagReference<SoundTag> NewCombatAlone { get; private set; }

    [TagField("On seeing an enemy again that it had lost.", Group = "Idling and searching")]
    public TagReference<SoundTag> OldEnemySighted { get; private set; }

    [TagField("On being startled by an enemy close by.", Group = "Idling and searching")]
    public TagReference<SoundTag> Surprise { get; private set; }

    [TagField("On losing sight of its enemy.", Group = "Idling and searching")]
    public TagReference<SoundTag> LostContact { get; private set; }

    [TagField("On setting off to look for them.", Group = "Idling and searching")]
    public TagReference<SoundTag> SearchStart { get; private set; }

    [TagField("On giving up looking.", Group = "Idling and searching")]
    public TagReference<SoundTag> SearchAbandon { get; private set; }

    [TagField("On being hurt a little.", Group = "Pain and dying")]
    public TagReference<SoundTag> PainBodyMinor { get; private set; }

    [TagField("On being hurt a lot.", Group = "Pain and dying")]
    public TagReference<SoundTag> PainBodyMajor { get; private set; }

    [TagField("On a hit that only its shield took.", Group = "Pain and dying")]
    public TagReference<SoundTag> PainShield { get; private set; }

    [TagField("On dying.", Group = "Pain and dying")]
    public TagReference<SoundTag> DeathQuiet { get; private set; }

    [TagField("On dying from far more than it took to kill it.", Group = "Pain and dying")]
    public TagReference<SoundTag> DeathViolent { get; private set; }

    [TagField("On throwing a grenade.", Group = "Grenades and cover")]
    public TagReference<SoundTag> GrenadeThrowing { get; private set; }

    [TagField("On running from a grenade.", Group = "Grenades and cover")]
    public TagReference<SoundTag> GrenadeSighted { get; private set; }

    [TagField("On going for cover.", Group = "Grenades and cover")]
    public TagReference<SoundTag> Cover { get; private set; }

    [TagField("On coming back out of cover.", Group = "Grenades and cover")]
    public TagReference<SoundTag> HidingFinished { get; private set; }

    [TagField("When its squad switches to attacking.", Group = "Advancing and running")]
    public TagReference<SoundTag> Advance { get; private set; }

    [TagField("When its squad falls back.", Group = "Advancing and running")]
    public TagReference<SoundTag> Retreat { get; private set; }

    [TagField("On panicking.", Group = "Advancing and running")]
    public TagReference<SoundTag> Flee { get; private set; }

    [TagField("On panicking because its leader died.", Group = "Advancing and running")]
    public TagReference<SoundTag> FleeLeaderDied { get; private set; }

    [TagField("On going berserk.", Group = "Advancing and running")]
    public TagReference<SoundTag> Berserk { get; private set; }

    [TagField("On killing an enemy.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemy { get; private set; }

    [TagField("On seeing a friend die.", Group = "Allies")]
    public TagReference<SoundTag> FriendDied { get; private set; }

    [TagField("On being hurt by a player who is on its side.", Group = "Allies")]
    public TagReference<SoundTag> HurtFriendPlayer { get; private set; }

    [TagField("On a friend being killed by a player who is on their side.", Group = "Allies")]
    public TagReference<SoundTag> FriendKilledByFriendlyPlayer { get; private set; }

    [TagField("On a player having killed one friend too many, so that its side turns on them.", Group = "Allies")]
    public TagReference<SoundTag> FriendBetrayed { get; private set; }

    [TagField("On its side forgiving a player it had turned on, once it sees them again.", Group = "Allies")]
    public TagReference<SoundTag> Forgiven { get; private set; }

    [TagField("On being hurt by a fall. With none, its usual line for being hurt.", Group = "Falling")]
    public TagReference<SoundTag> PainFalling { get; private set; }

    [TagField("On dying of a fall. With none of these four, its usual line for dying.", Group = "Falling")]
    public TagReference<SoundTag> DeathFalling { get; private set; }

    [TagField("On dying by fire.", Group = "Falling")]
    public TagReference<SoundTag> DeathAgonizing { get; private set; }

    [TagField("On dying of a hit hard enough to throw it.", Group = "Falling")]
    public TagReference<SoundTag> DeathFlying { get; private set; }

    [TagField("On killing an enemy with a bullet. With none of these ten, its usual line for killing an enemy.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemyBullet { get; private set; }

    [TagField("With an energy weapon, which Halo calls plasma.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemyEnergy { get; private set; }

    [TagField("With a sniper's shot.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemySniper { get; private set; }

    [TagField("With a grenade.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemyGrenade { get; private set; }

    [TagField("With an explosion of another kind.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemyExplosion { get; private set; }

    [TagField("With a blow.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemyMelee { get; private set; }

    [TagField("With fire.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemyFlame { get; private set; }

    [TagField("With a shotgun.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemyShotgun { get; private set; }

    [TagField("By running them over.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemyVehicle { get; private set; }

    [TagField("With a vehicle's gun.", Group = "Killing an enemy")]
    public TagReference<SoundTag> KilledEnemyMountedWeapon { get; private set; }

    [TagField("On hurting an enemy without killing them. The ones after this are said instead for one kind of damage, if the character has one for it.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemy { get; private set; }

    [TagField("With a bullet.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemyBullet { get; private set; }

    [TagField("With an energy weapon.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemyEnergy { get; private set; }

    [TagField("With a sniper's shot.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemySniper { get; private set; }

    [TagField("With a grenade.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemyGrenade { get; private set; }

    [TagField("With an explosion of another kind.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemyExplosion { get; private set; }

    [TagField("With a blow.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemyMelee { get; private set; }

    [TagField("With fire.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemyFlame { get; private set; }

    [TagField("With a shotgun.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemyShotgun { get; private set; }

    [TagField("By running into them.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemyVehicle { get; private set; }

    [TagField("With a vehicle's gun.", Group = "Hurting an enemy")]
    public TagReference<SoundTag> HurtEnemyMountedWeapon { get; private set; }

    /// <summary>The sound for a situation, or null if it has no line for it.</summary>
    public SoundTag? Find(DialogueSlot slot) => slot switch
    {
        DialogueSlot.IdleNoncombat => IdleNoncombat.Tag,
        DialogueSlot.IdleCombat => IdleCombat.Tag,
        DialogueSlot.NewCombatAlone => NewCombatAlone.Tag,
        DialogueSlot.OldEnemySighted => OldEnemySighted.Tag,
        DialogueSlot.Surprise => Surprise.Tag,
        DialogueSlot.LostContact => LostContact.Tag,
        DialogueSlot.SearchStart => SearchStart.Tag,
        DialogueSlot.SearchAbandon => SearchAbandon.Tag,
        DialogueSlot.PainBodyMinor => PainBodyMinor.Tag,
        DialogueSlot.PainBodyMajor => PainBodyMajor.Tag,
        DialogueSlot.PainShield => PainShield.Tag,
        DialogueSlot.DeathQuiet => DeathQuiet.Tag,
        DialogueSlot.DeathViolent => DeathViolent.Tag,
        DialogueSlot.GrenadeThrowing => GrenadeThrowing.Tag,
        DialogueSlot.GrenadeSighted => GrenadeSighted.Tag,
        DialogueSlot.Cover => Cover.Tag,
        DialogueSlot.HidingFinished => HidingFinished.Tag,
        DialogueSlot.Advance => Advance.Tag,
        DialogueSlot.Retreat => Retreat.Tag,
        DialogueSlot.Flee => Flee.Tag,
        DialogueSlot.FleeLeaderDied => FleeLeaderDied.Tag,
        DialogueSlot.Berserk => Berserk.Tag,
        DialogueSlot.KilledEnemy => KilledEnemy.Tag,
        DialogueSlot.FriendDied => FriendDied.Tag,
        DialogueSlot.HurtFriendPlayer => HurtFriendPlayer.Tag,
        DialogueSlot.FriendKilledByFriendlyPlayer => FriendKilledByFriendlyPlayer.Tag,
        DialogueSlot.FriendBetrayed => FriendBetrayed.Tag,
        DialogueSlot.Forgiven => Forgiven.Tag,
        DialogueSlot.PainFalling => PainFalling.Tag,
        DialogueSlot.DeathFalling => DeathFalling.Tag,
        DialogueSlot.DeathAgonizing => DeathAgonizing.Tag,
        DialogueSlot.DeathFlying => DeathFlying.Tag,
        DialogueSlot.KilledEnemyBullet => KilledEnemyBullet.Tag,
        DialogueSlot.KilledEnemyEnergy => KilledEnemyEnergy.Tag,
        DialogueSlot.KilledEnemySniper => KilledEnemySniper.Tag,
        DialogueSlot.KilledEnemyGrenade => KilledEnemyGrenade.Tag,
        DialogueSlot.KilledEnemyExplosion => KilledEnemyExplosion.Tag,
        DialogueSlot.KilledEnemyMelee => KilledEnemyMelee.Tag,
        DialogueSlot.KilledEnemyFlame => KilledEnemyFlame.Tag,
        DialogueSlot.KilledEnemyShotgun => KilledEnemyShotgun.Tag,
        DialogueSlot.KilledEnemyVehicle => KilledEnemyVehicle.Tag,
        DialogueSlot.KilledEnemyMountedWeapon => KilledEnemyMountedWeapon.Tag,
        DialogueSlot.HurtEnemy => HurtEnemy.Tag,
        DialogueSlot.HurtEnemyBullet => HurtEnemyBullet.Tag,
        DialogueSlot.HurtEnemyEnergy => HurtEnemyEnergy.Tag,
        DialogueSlot.HurtEnemySniper => HurtEnemySniper.Tag,
        DialogueSlot.HurtEnemyGrenade => HurtEnemyGrenade.Tag,
        DialogueSlot.HurtEnemyExplosion => HurtEnemyExplosion.Tag,
        DialogueSlot.HurtEnemyMelee => HurtEnemyMelee.Tag,
        DialogueSlot.HurtEnemyFlame => HurtEnemyFlame.Tag,
        DialogueSlot.HurtEnemyShotgun => HurtEnemyShotgun.Tag,
        DialogueSlot.HurtEnemyVehicle => HurtEnemyVehicle.Tag,
        DialogueSlot.HurtEnemyMountedWeapon => HurtEnemyMountedWeapon.Tag,
        _ => null,
    };
}
