using Engine.Core.Editor;

namespace Tests;

public class SearchTextTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("  ", true)]
    [InlineData("SERG", true)]
    [InlineData("serg trooper", true)]
    [InlineData("trooper  serg ", true)]
    [InlineData("trooper crate", false)]
    public void Matches_NeedsEveryWord_InAnyOrder(string search, bool isFound) =>
        Assert.Equal(isFound, SearchText.Matches("objects/characters/trooper/sergeant.actor_variant", search));
}
