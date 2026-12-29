using Engine.Core.Editor;

namespace Tests;

/// <summary>Back and Forward in Lifeworker.</summary>
public sealed class VisitHistoryTests
{
    private static VisitHistory<string> Visit(params string[] items)
    {
        var history = new VisitHistory<string>();
        foreach (string item in items)
        {
            history.Visit(item);
        }

        return history;
    }

    [Fact]
    public void BackAndForward_GoThroughWhatWasLookedAt_AndStopAtTheEnds()
    {
        VisitHistory<string> history = Visit("a", "b", "b", "c");
        Assert.Equal("b", history.GoBack());
        Assert.Equal("a", history.GoBack());
        Assert.False(history.CanGoBack);
        Assert.Null(history.GoBack());
        Assert.Equal("b", history.GoForward());
        Assert.Equal("c", history.GoForward());
        Assert.Null(history.GoForward());
    }

    [Fact]
    public void GoingSomewhereNew_ForgetsWhatWasForward_ButArrivingWhereBackWentDoesNot()
    {
        VisitHistory<string> history = Visit("a", "b", "c");
        history.GoBack();
        history.Visit("b");
        Assert.True(history.CanGoForward);
        history.Visit("d");
        Assert.False(history.CanGoForward);
        Assert.Equal("b", history.GoBack());
    }

    [Fact]
    public void Recent_IsNewestFirst_AndEachOnce()
    {
        Assert.Equal(["a", "c", "b"], Visit("a", "b", "c", "a").FindRecent(5));
        Assert.Equal(["c", "b"], Visit("a", "b", "c").FindRecent(2));
    }

    [Fact]
    public void SomethingGone_IsForgottenEverywhere_WithoutLosingThePlace()
    {
        VisitHistory<string> history = Visit("a", "x", "a", "b", "x", "c");
        history.GoBack();
        history.Forget("x");
        Assert.Equal("b", history.Current);
        Assert.Equal("c", history.GoForward());
        Assert.Equal("b", history.GoBack());
        Assert.Equal("a", history.GoBack());
        Assert.False(history.CanGoBack);

        VisitHistory<string> only = Visit("x");
        only.Forget("x");
        Assert.Null(only.Current);
        only.Visit("a");
        Assert.Equal("a", only.Current);
    }

    [Fact]
    public void ALongSession_KeepsTheLatest()
    {
        VisitHistory<string> history = Visit([.. Enumerable.Range(0, 250).Select(i => $"{i}")]);
        Assert.Equal("249", history.Current);
        int steps = 0;
        while (history.GoBack() is not null)
        {
            steps++;
        }

        Assert.Equal(99, steps);
    }
}
