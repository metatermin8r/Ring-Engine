using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Actors;

/// <summary>
/// Which sides have agreed not to fight, as in Halo: Combat Evolved. Every side
/// fights every other unless an allegiance joins the two. A player who kills
/// enough friends breaks it for everyone on both sides, until they are forgiven.
/// </summary>
public sealed class Allegiances
{
    private readonly World _world;

    internal Allegiances(World world) => _world = world;

    /// <summary>The agreements there are, used or not.</summary>
    public ReadOnlySpan<AllegianceData> All => _world.State.Allegiances.Items;

    private Span<AllegianceData> Items => _world.State.Allegiances.Items;

    /// <summary>Players and allies start out as friends, so a level needs no script for that.</summary>
    internal void StartLevel() => Add(Team.Player, Team.Ally);

    /// <summary>Whether two sides would fight right now.</summary>
    public bool AreEnemies(Team a, Team b)
    {
        if (a == b || a == Team.None || b == Team.None)
        {
            return false;
        }

        int found = Find(a, b);
        return found < 0 || Items[found].IsBroken != 0;
    }

    /// <summary>True while two sides have an allegiance that a betrayal has broken.</summary>
    public bool IsBroken(Team a, Team b) => Find(a, b) is >= 0 and int found && Items[found].IsBroken != 0;

    /// <summary>
    /// Joins two sides. If they are joined already, anything held against them is
    /// forgotten. Returns false if there is no room for another, or it is not two sides.
    /// </summary>
    internal bool Add(Team a, Team b)
    {
        if (a == b || a == Team.None || b == Team.None)
        {
            return false;
        }

        int slot = Find(a, b);
        for (int i = 0; slot < 0 && i < Items.Length; i++)
        {
            slot = Items[i].IsUsed == 0 ? i : -1;
        }

        if (slot < 0)
        {
            return false;
        }

        Items[slot] = new AllegianceData { IsUsed = 1, First = a, Second = b };
        return true;
    }

    internal void Remove(Team a, Team b)
    {
        if (Find(a, b) is >= 0 and int found)
        {
            Items[found] = default;
        }
    }

    /// <summary>Breaks an allegiance as if a player had killed enough friends, for as long as that many kills take to forgive.</summary>
    internal void Break(Team a, Team b)
    {
        if (Find(a, b) is >= 0 and int found)
        {
            ref AllegianceData allegiance = ref Items[found];
            allegiance.Kills = Math.Max(allegiance.Kills, Math.Max(_world.Level.Globals.BetrayalKills, 1));
            (allegiance.IsBroken, allegiance.ForgivenAt) = (1, _world.Tick + FindWait(allegiance.Kills));
        }
    }

    /// <summary>
    /// Called when one biped hurts or kills another. Only a player is ever blamed,
    /// and only for harm to a side that theirs is joined to.
    /// </summary>
    /// <param name="victim">The side of whoever was harmed.</param>
    internal void NoticeHarm(DatumHandle attacker, Team victim, bool wasKilled, DamageEffectTag? effect)
    {
        if (attacker.IsNone || attacker != _world.Player.Biped || effect?.Has(DamageFlags.CannotCauseBetrayals) == true)
        {
            return;
        }

        int found = Find(_world.Bipeds.Get(attacker).Team, victim);
        if (found < 0)
        {
            return;
        }

        ref AllegianceData allegiance = ref Items[found];
        if (wasKilled)
        {
            allegiance.Kills++;
            int most = _world.Level.Globals.BetrayalKills;
            allegiance.IsBroken = allegiance.IsBroken != 0 || (most > 0 && allegiance.Kills >= most) ? 1 : 0;
        }

        // Each kill is held against them for a while, and so is fighting back once they have been turned on.
        if (wasKilled || allegiance.IsBroken != 0)
        {
            allegiance.ForgivenAt = _world.Tick + FindWait(allegiance.Kills);
        }
    }

    /// <summary>Forgives, once long enough has gone by.</summary>
    internal void Update()
    {
        foreach (ref AllegianceData allegiance in Items)
        {
            if (allegiance.IsUsed != 0 && allegiance.Kills > 0 && _world.Tick >= allegiance.ForgivenAt)
            {
                (allegiance.IsBroken, allegiance.Kills, allegiance.ForgivenAt) = (0, 0, 0);
            }
        }
    }

    private int FindWait(int kills) =>
        EngineInfo.ToTicks(_world.Level.Globals.FindForgivenessTime(_world.Difficulty) * Math.Max(kills, 1));

    private int Find(Team a, Team b)
    {
        Span<AllegianceData> items = Items;
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i].IsUsed != 0 && ((items[i].First == a && items[i].Second == b) || (items[i].First == b && items[i].Second == a)))
            {
                return i;
            }
        }

        return -1;
    }
}
