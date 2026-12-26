using Engine.Core.Actors;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Physics;
using Engine.Core.Scripting;
using Engine.Core.Tags;

namespace Engine.Core.Simulation;

/// <summary>
/// A running level. The same level, seed, player input and console commands always
/// give exactly the same result, tick for tick, with or without a window attached
/// (Law 3).
/// </summary>
public sealed class World : IDisposable
{
    /// <param name="difficulty">How hard it is. It stays that way until the level is started again at another.</param>
    public World(Level level, IScriptOutput output, ulong seed = 0, Difficulty difficulty = Difficulty.Normal)
    {
        Level = level;
        Output = output;
        Physics = new PhysicsSystem(this);
        State = new GameState(Physics);
        Objects = new ObjectSystem(this);
        Actors = new ActorSystem(this);
        Navigation = new NavigationSystem(this);
        Bipeds = new BipedSystem(this);
        Projectiles = new ProjectileSystem(this);
        Effects = new EffectSystem(this);
        Decals = new DecalSystem(this);
        Devices = new DeviceSystem(this);
        Vehicles = new VehicleSystem(this);
        Player = new PlayerSystem(this);
        Hud = new HudSystem(this);
        Breakables = new BreakableSystem(this);
        ScriptSounds = new ScriptSoundSystem(this);
        LoopingSounds = new LoopingSoundSystem(this);
        Recordings = new RecordingSystem(this);
        Cinematics = new CinematicSystem(this);
        Scripts = new ScriptSystem(this);
        Saves = new SaveSystem(this);
        Reset(seed, difficulty);
    }

    /// <summary>What the state was built from.</summary>
    public Level Level { get; private set; }

    public GameState State { get; }

    public ObjectSystem Objects { get; }

    public ActorSystem Actors { get; }

    public NavigationSystem Navigation { get; }

    public BipedSystem Bipeds { get; }

    public ProjectileSystem Projectiles { get; }

    public EffectSystem Effects { get; }

    public DecalSystem Decals { get; }

    public DeviceSystem Devices { get; }

    public VehicleSystem Vehicles { get; }

    public PlayerSystem Player { get; }

    public HudSystem Hud { get; }

    public BreakableSystem Breakables { get; }

    public ScriptSoundSystem ScriptSounds { get; }

    /// <summary>The looping sounds scripts have going, such as music.</summary>
    public LoopingSoundSystem LoopingSounds { get; }

    public RecordingSystem Recordings { get; }

    public CinematicSystem Cinematics { get; }

    public ScriptSystem Scripts { get; }

    public SaveSystem Saves { get; }

    /// <summary>
    /// The tick that runs next. It goes back when the level goes back to a
    /// checkpoint: for a count that never does, see <see cref="SaveSystem.Played"/>.
    /// </summary>
    public int Tick => State.Tick;

    /// <summary>Size of a snapshot: the state block and both checkpoints. Always the same.</summary>
    public int SnapshotSize => State.SizeInBytes + Saves.SizeInBytes;

    internal PhysicsSystem Physics { get; }

    /// <summary>Where messages go. Nothing in the simulation can read it back.</summary>
    internal IScriptOutput Output { get; }

    /// <summary>Frees the physics library's memory straight away. Otherwise it goes whenever .NET gets to it.</summary>
    public void Dispose() => Physics.Dispose();

    /// <summary>How hard the level is.</summary>
    public Difficulty Difficulty => State.Difficulty;

    /// <summary>How hard the level will be the next time it starts. Until someone changes this, the same as now.</summary>
    public Difficulty NextDifficulty
    {
        get => (Difficulty)State.WantedDifficulty;
        set => State.WantedDifficulty = (int)value;
    }

    /// <summary>
    /// Starts the level again from the beginning. It is as hard as before, unless
    /// a script has asked for another difficulty with <c>game_difficulty_set</c>.
    /// </summary>
    public void Reset(ulong seed) => Reset(seed, (Difficulty)State.WantedDifficulty);

    /// <summary>Starts the level again from the beginning, at a chosen difficulty.</summary>
    public void Reset(ulong seed, Difficulty difficulty)
    {
        State.Clear(Level.Fingerprint, seed, difficulty);
        Navigation.UseLevel();
        Actors.StartLevel();
        Devices.StartLevel();
        Objects.CreateLevel();
        Player.Start();
        Physics.FinishLoading();
        Scripts.Start();
    }

    /// <summary>Switches to another level, or a newer version of the same one, and starts it.</summary>
    public void Reset(Level level, ulong seed)
    {
        Level = level;
        Reset(seed);
    }

    /// <summary>
    /// Switches to an edited version of the level without starting again. Placed
    /// objects that were changed jump to their new place, new ones appear, removed
    /// ones go, and everything else carries on. For editors only: the result no
    /// longer follows from the level and the seed, so it cannot be replayed.
    /// </summary>
    /// <returns>False if the scripts had to start again, because what they were running has changed.</returns>
    public bool Edit(Level next)
    {
        Level old = Level;
        int[] placements = old.Match(next);
        Level = next;
        State.Adopt(next.Fingerprint);

        // The checkpoints are of the level as it was, and would bring that back.
        Saves.Forget();
        Navigation.UseLevel();
        Objects.ApplyEdit(old, placements);

        // A tag that was read again may give its objects another shape.
        Physics.MatchBodies();
        Physics.Measure();
        if (old.HasSameScript(next) && Scripts.TryRenumber(placements))
        {
            return true;
        }

        Scripts.Restart();
        return false;
    }

    /// <summary>
    /// Advances the simulation by one tick. The order of systems here affects the
    /// result, so changing it means raising the version in <see cref="GameState"/>.
    /// </summary>
    /// <param name="input">What the player is doing, or null if nobody is at the controls.</param>
    public void Update(PlayerInput? input = null)
    {
        Objects.KeepPhysicsSmall();
        Actors.StartTick();
        Scripts.Update();
        Player.Update(input);
        Hud.Update();
        Actors.Update(isPlayed: input is not null);
        Navigation.Update();

        // After everyone has decided what to do and before anything moves, so that a recording has the last word.
        Recordings.Update();
        Devices.Update();

        // Vehicles move before bipeds do, as Halo 2's early movers do, so that riders go with them.
        Vehicles.Update();
        Bipeds.Update();
        Projectiles.Update();
        Collisions.RunCrates(this);
        Physics.Update();
        Effects.Update();
        Objects.RemoveFallen();
        State.Tick++;

        // Last, and after the tick has been counted, so that a checkpoint is of a moment between two ticks.
        Saves.Update();

        // And how big the physics state has got, which the next tick goes by. Going back to a snapshot finds the same.
        Physics.Measure();
    }

    /// <summary>Runs one console expression, between ticks.</summary>
    public ScriptEvaluation Evaluate(string source)
    {
        ScriptEvaluation result = Scripts.Evaluate(source);

        // A command can make or remove things, and what the next tick goes by has to follow from the state as it now is.
        Physics.Measure();
        return result;
    }

    /// <summary>
    /// Writes a snapshot into a buffer of <see cref="SnapshotSize"/> bytes: the state
    /// block, then the two checkpoints, so that what is restored can still go back to them.
    /// </summary>
    public void Save(Span<byte> destination)
    {
        if (destination.Length != SnapshotSize)
        {
            throw new ArgumentException($"The buffer must be exactly {SnapshotSize} bytes.", nameof(destination));
        }

        State.Serialize(destination[..State.SizeInBytes]);
        Saves.Write(destination[State.SizeInBytes..]);
    }

    /// <summary>
    /// Goes back to a snapshot. Returns false, changing nothing, if the data is
    /// damaged or came from a different level.
    /// </summary>
    public bool TryRestore(ReadOnlySpan<byte> source)
    {
        if (source.Length != SnapshotSize || !State.TryDeserialize(source[..State.SizeInBytes], Level.Fingerprint))
        {
            return false;
        }

        Saves.Read(source[State.SizeInBytes..]);
        return true;
    }

    public ulong Checksum() => State.Checksum();
}
