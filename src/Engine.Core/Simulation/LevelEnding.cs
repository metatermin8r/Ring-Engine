using Engine.Core.Tags;

namespace Engine.Core.Simulation;

/// <summary>
/// What a front-end does once a level is won. In Halo, <c>game_won</c> ends the level and
/// moves to the next. Here the level stops, says so for a moment, and then the level its
/// scenario names as the next one is started. With none named, it stays ended.
/// <para>
/// This is not game state: it counts real time while a won level is on the screen, and
/// nothing in the level reads it (Law 3).
/// </para>
/// </summary>
public sealed class LevelEnding
{
    /// <summary>How long a won level stays on the screen before the next one starts.</summary>
    public const float SecondsShown = 3;

    private float _seconds;
    private bool _hasFailed;

    // True once the next level has been given for this win. A program that does not start it at once, such
    // as an editor that asks about unsaved changes first, is not given it again.
    private bool _isGiven;

    /// <summary>True if the level is over, and should not be run any further.</summary>
    public static bool IsOver(World world) => world.Saves.IsWon;

    /// <summary>What to put on the screen while a won level waits.</summary>
    public static string Describe(World world) =>
        world.Level.Scenario.NextLevel.Length > 0 ? "Level complete" : "Level complete. Backspace starts it again.";

    /// <summary>Call once a frame. Returns the level to start next, on the frame it is time to.</summary>
    /// <param name="seconds">How long the frame took.</param>
    /// <param name="report">Told why, if the next level cannot be opened.</param>
    /// <param name="asked">A level that a script asked for by name this frame, which is started at once. Null for none.</param>
    public TagSlot? Step(World world, TagLibrary library, float seconds, Action<string> report, string? asked = null)
    {
        if (asked is not null)
        {
            // Halo's map_name takes a tag path, with or without what kind of tag it is.
            string named = asked.EndsWith(".scenario", StringComparison.Ordinal) ? asked : asked + ".scenario";
            if (library.Load(named) is { State: TagState.Loaded, Tag: ScenarioTag } wanted)
            {
                (_seconds, _hasFailed) = (0, false);
                return wanted;
            }

            report($"The level '{named}' cannot be opened.");
        }

        if (!IsOver(world))
        {
            (_seconds, _hasFailed, _isGiven) = (0, false, false);
            return null;
        }

        _seconds += seconds;
        string path = world.Level.Scenario.NextLevel;
        if (path.Length == 0 || _hasFailed || _isGiven || _seconds < SecondsShown)
        {
            return null;
        }

        if (library.Load(path) is { State: TagState.Loaded, Tag: ScenarioTag } next)
        {
            (_seconds, _hasFailed, _isGiven) = (0, false, true);
            return next;
        }

        // Say so once, and leave the won level where it is.
        _hasFailed = true;
        report($"The next level, '{path}', cannot be opened.");
        return null;
    }
}
