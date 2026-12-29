using System.Numerics;
using Engine.Core.Editor;
using Hexa.NET.ImGui;

namespace Tests;

/// <summary>How the editors arrange their panels, and remember it. ImGui lays them out without a window to draw in.</summary>
[Collection("ImGui")]
public sealed class PanelLayoutTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ring-layout-").FullName;
    private ImGuiContextPtr _context;

    public void Dispose()
    {
        End();
        Directory.Delete(_folder, recursive: true);
    }

    private static readonly string[] Names = ["list", "level", "details", "assets", "console"];

    private PanelLayout Start(string? file, PanelShares? shares = null)
    {
        End();
        _context = ImGui.CreateContext();
        ImGuiIOPtr io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1000, 800);
        io.DeltaTime = 0.1f;
        io.BackendFlags |= ImGuiBackendFlags.RendererHasTextures;
        unsafe
        {
            io.IniFilename = null;
        }

        PanelLayout.Prepare();
        return new PanelLayout(
            file, ("list", PanelSide.Left), ("level", PanelSide.Middle), ("details", PanelSide.Right),
            ("assets", PanelSide.Bottom), ("console", PanelSide.Bottom))
        {
            Shares = shares ?? new PanelShares(0.24f, 0.23f, 0.31f),
        };
    }

    private void End()
    {
        if (!_context.IsNull)
        {
            ImGui.DestroyContext(_context);
            _context = default;
        }
    }

    /// <summary>Draws some frames, and gives where each panel ended up. Panels behind another are left out.</summary>
    private static Dictionary<string, (Vector2 Position, Vector2 Size)> Draw(PanelLayout layout, int frames = 6)
    {
        Dictionary<string, (Vector2, Vector2)> places = [];
        for (int i = 0; i < frames; i++)
        {
            places.Clear();
            ImGui.NewFrame();
            layout.SetRoom(new Vector2(0, 50), new Vector2(1000, 700));
            foreach (string name in Names)
            {
                if (layout.Begin(name, $"{name} {i}"))
                {
                    places.Add(name, (ImGui.GetWindowPos(), ImGui.GetWindowSize()));
                }

                ImGui.End();
            }

            ImGui.Render();
        }

        return places;
    }

    [Fact]
    public void ATallLeft_GoesAllTheWayDown_AndTheRightStopsAboveTheBottom()
    {
        var places = Draw(Start(null, new PanelShares(0.2f, 0.4f, 0.2f, IsLeftTall: true)));
        Assert.Equal(700, places["list"].Size.Y);
        Assert.True(places["details"].Size.Y < 600);
        Assert.Equal(places["level"].Position.X, places["assets"].Position.X);
        Assert.Equal(1000, places["assets"].Position.X + places["assets"].Size.X);
    }

    [Fact]
    public void ToBeginWith_PanelsFillTheRoom_EachOnItsSide()
    {
        var places = Draw(Start(null));
        Assert.Equal(new Vector2(0, 50), places["list"].Position);
        Assert.True(places["level"].Position.X > places["list"].Size.X);
        Assert.Equal(1000, places["details"].Position.X + places["details"].Size.X);
        Assert.Equal(750, places["details"].Position.Y + places["details"].Size.Y);
        Assert.Equal(750, places["assets"].Position.Y + places["assets"].Size.Y);
        Assert.DoesNotContain("console", places.Keys);
    }

    [Fact]
    public void Show_BringsAPanelToTheFront()
    {
        PanelLayout layout = Start(null);
        Draw(layout);
        layout.Show("console");
        var places = Draw(layout);
        Assert.Contains("console", places.Keys);
        Assert.DoesNotContain("assets", places.Keys);
    }

    [Fact]
    public void AChangedArrangement_IsThereNextTime_UntilItIsReset()
    {
        string file = Path.Combine(_folder, "panels.ini");
        PanelLayout first = Start(file);
        var usual = Draw(first);
        ImGuiP.DockBuilderDockWindow("###list", 0);
        Draw(first, 30);
        var changed = Draw(first);
        Assert.NotEqual(usual["level"], changed["level"]);

        PanelLayout second = Start(file);
        Assert.Equal(changed["level"], Draw(second)["level"]);
        second.Reset();
        Assert.Equal(usual["level"], Draw(second)["level"]);
    }

    [Fact]
    public void TheTabInFront_IsThereNextTime()
    {
        string file = Path.Combine(_folder, "panels.ini");
        PanelLayout first = Start(file);
        Draw(first);
        first.Show("assets");
        Draw(first, 30);
        Assert.Contains("assets", Draw(Start(file)).Keys);

        PanelLayout third = Start(file);
        Draw(third);
        third.Show("console");
        Draw(third, 30);
        Assert.Contains("console", Draw(Start(file)).Keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nonsense [ ] = \n[Docking][Data]\nDockSpace")]
    [InlineData("; list, level\n[Docking][Data]\nDockSpace ID=0x1\n")]
    public void AFileThatIsBrokenOrForOtherPanels_IsNotUsed(string text)
    {
        string file = Path.Combine(_folder, "panels.ini");
        var usual = Draw(Start(null));
        File.WriteAllText(file, text);
        Assert.Equal(usual["level"], Draw(Start(file))["level"]);
    }

    [Fact]
    public void AskingForAPanelThatDoesNotExist_IsAMistake()
    {
        Assert.Throws<ArgumentException>(() => Start(null).Show("missing"));
    }
}
