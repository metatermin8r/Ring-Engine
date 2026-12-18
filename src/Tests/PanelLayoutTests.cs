using Engine.Core.Editor;

namespace Tests;

/// <summary>How the editors remember where their windows are. Drawing them needs a real window, so that part is not here.</summary>
public sealed class PanelLayoutTests : IDisposable
{
    private static readonly PanelPlace Left = new(0, 0, 0.6f, 1);
    private static readonly PanelPlace Right = new(0.6f, 0, 0.4f, 1);

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-layout-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static PanelLayout NewLayout(string? file = null) => new(file, ("view", Left), ("details", Right));

    [Fact]
    public void WhatIsWritten_ReadsBackTheSame()
    {
        PanelLayout first = NewLayout();
        first.Read("details = 0.25, 0.5, 0.5, 0.25");
        PanelLayout second = NewLayout();
        second.Read(first.Write());
        Assert.Equal(new PanelPlace(0.25f, 0.5f, 0.5f, 0.25f), second.Get("details"));
        Assert.Equal(Left, second.Get("view"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("details = 0.1, 0.1, 0.5")]
    [InlineData("details = 0.1, 0.1, 0.5, wide")]
    [InlineData("details = 0.1, 0.1, 0.5, NaN")]
    [InlineData("somewhere else = 0.1, 0.1, 0.5, 0.5")]
    [InlineData("details = 0.1 = 0.2")]
    public void LinesThatMakeNoSense_ChangeNothing(string text)
    {
        PanelLayout layout = NewLayout();
        layout.Read(text);
        Assert.Equal(Right, layout.Get("details"));
    }

    [Fact]
    public void OneBadLine_DoesNotSpoilTheRest()
    {
        PanelLayout layout = NewLayout();
        layout.Read("view = broken\r\ndetails = 0.5, 0.5, 0.5, 0.5\r\n");
        Assert.Equal(Left, layout.Get("view"));
        Assert.Equal(new PanelPlace(0.5f, 0.5f, 0.5f, 0.5f), layout.Get("details"));
    }

    [Theory]
    [InlineData(-3, 0.5f, 0.2f, 0.2f, 0, 0.5f, 0.2f, 0.2f)]
    [InlineData(0.9f, 0.9f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f)]
    [InlineData(0, 0, 7, 9, 0, 0, 1, 1)]
    [InlineData(0.5f, 0.5f, 0, -1, 0.5f, 0.5f, PanelPlace.Smallest, PanelPlace.Smallest)]
    public void PlacesOutsideTheRoom_AreBroughtInside(
        float x, float y, float width, float height, float fitX, float fitY, float fitWidth, float fitHeight)
    {
        Assert.Equal(new PanelPlace(fitX, fitY, fitWidth, fitHeight), new PanelPlace(x, y, width, height).Fit());
        PanelLayout layout = NewLayout();
        layout.Read(FormattableString.Invariant($"view = {x}, {y}, {width}, {height}"));
        Assert.Equal(new PanelPlace(fitX, fitY, fitWidth, fitHeight), layout.Get("view"));
    }

    [Fact]
    public void Reset_GoesBackToTheUsualArrangement()
    {
        PanelLayout layout = NewLayout();
        layout.Read("view = 0.2, 0.2, 0.2, 0.2");
        layout.Reset();
        Assert.Equal(Left, layout.Get("view"));
    }

    [Fact]
    public void AFileFromLastTime_IsUsed_AndAMissingOrBrokenOneIsNot()
    {
        string file = Path.Combine(_folder, "layout.txt");
        Assert.Equal(Left, NewLayout(file).Get("view"));

        File.WriteAllText(file, "view = 0.1, 0.2, 0.3, 0.4\n");
        Assert.Equal(new PanelPlace(0.1f, 0.2f, 0.3f, 0.4f), NewLayout(file).Get("view"));

        File.WriteAllBytes(file, [0, 255, 13, 61, 61, 0]);
        Assert.Equal(Left, NewLayout(file).Get("view"));
    }

    [Fact]
    public void AskingForAPanelThatDoesNotExist_IsAMistake()
    {
        Assert.Throws<ArgumentException>(() => NewLayout().Get("missing"));
    }
}
