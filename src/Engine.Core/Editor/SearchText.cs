namespace Engine.Core.Editor;

/// <summary>What the editors' search boxes find.</summary>
public static class SearchText
{
    /// <summary>
    /// True if every word typed is somewhere in the text, in any order and in capitals or not, so that
    /// <c>trooper serg</c> finds <c>objects/characters/trooper/sergeant.actor_variant</c>.
    /// </summary>
    public static bool Matches(string text, string search)
    {
        foreach (Range word in search.AsSpan().Split(' '))
        {
            if (!text.AsSpan().Contains(search.AsSpan(word), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
