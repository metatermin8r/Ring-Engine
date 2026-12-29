using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Objects;
using Engine.Core.Tags;
using Hexa.NET.ImGui;

namespace Builder;

/// <summary>
/// The Assets tab: everything that can be put in the level, as tiles. A tile can be dragged into the
/// level, or clicked and then placed any number of times.
/// </summary>
public sealed partial class BuilderInterface
{
    /// <summary>What each kind looks like in the list: by the scenario block it goes in, its icon, color and name.</summary>
    private static readonly AssetKind[] AssetKinds =
    [
        new(FindBlock("scenery"), Icons.Scenery, 0xFFDEB88F, "scenery"),
        new(FindBlock("crate"), Icons.Crate, 0xFF5B9AC7, "crate"),
        new(FindBlock("biped"), Icons.Person, 0xFF7AC08F, "biped"),
        new(FindBlock("weapon"), Icons.Target, 0xFFC9C9C9, "weapon"),
        new(FindBlock("device_machine"), Icons.Gear, 0xFFE09AB7, "machine"),
        new(FindBlock("vehicle"), Icons.Car, 0xFF6AC3E0, "vehicle"),
        new(LevelEditor.StartingLocationBlock, Icons.People, 0xFFFFC458, "character"),
        new(LevelEditor.MovePositionBlock, Icons.Walk, 0xFFFFC458, "for a squad"),
        new(LevelEditor.FiringPositionBlock, Icons.Spot, 0xFFFFC458, "for an encounter"),
        new(LevelEditor.DecalBlock, Icons.Palette, 0xFF8F8FD9, "decal"),
        new(LevelEditor.FogBlock, Icons.Cloud, 0xFFC4C4A8, "fog plane"),
        new(LevelEditor.StartBlock, Icons.Pin, 0xFF62E062, "marker"),
        new(LevelEditor.VolumeBlock, Icons.Box, 0xFF3CA2E0, "marker"),
        new(LevelEditor.FlagBlock, Icons.Flag, 0xFF3CA2E0, "marker"),
        new(LevelEditor.JumpBlock, Icons.Up, 0xFF3CA2E0, "marker"),
        new(LevelEditor.FlightPointBlock, Icons.Plane, 0xFF3CA2E0, "marker"),
    ];

    /// <summary>Everything that can be placed, in the order it is shown. Read again when the list of tags is.</summary>
    private List<Asset> _assets = [];

    /// <summary>What is being dragged out of Assets, or null.</summary>
    private string? _carried;

    /// <summary>False once Esc has called off a drag, until the button is pressed again.</summary>
    private bool _canCarry;

    /// <param name="Block">The scenario block it goes in.</param>
    private readonly record struct AssetKind(string Block, char Icon, uint Color, string Name);

    /// <param name="What">A tag's path, or one of the names of things that are not tags.</param>
    /// <param name="Note">What kind it is, or the folder it is in if others of its kind have the same name.</param>
    private readonly record struct Asset(string What, string Name, string Note, AssetKind Kind);

    private void DrawAssets()
    {
        if (_editor is null)
        {
            return;
        }

        ImGui.BeginChild("kinds", Ui.Size(150, 0), ImGuiChildFlags.Borders | ImGuiChildFlags.ResizeX);
        DrawKind(Root);
        foreach (Folder folder in Root.Inside.Where(folder => folder != Conversations))
        {
            DrawKind(folder);
        }

        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.SetNextItemWidth(Ui.Size(220));
        ImGui.InputTextWithHint("##filter", "Search assets", ref _placeFilter, 256);
        ImGui.SameLine();
        DrawSquadChoice();
        ImGui.BeginChild("choices");
        List<Asset> found = [.. _assets.Where(IsFound)];
        List<Asset> shown = [.. found.Where(asset => _folder.Blocks.Contains(asset.Kind.Block))];
        DrawTiles(shown);
        if (shown.Count == 0)
        {
            ImGui.TextDisabled(_placeFilter.Length > 0 ? "Nothing here is called that." : "There are none of these.");
            if (found.Count > 0 && ImGui.Button($"Show {found.Count} of other kinds"))
            {
                _folder = Root;
            }
        }

        ImGui.EndChild();
        ImGui.EndGroup();

        bool IsFound(Asset asset) => SearchText.Matches($"{asset.What} {asset.Kind.Name}", _placeFilter);
    }

    private void DrawKind(Folder folder)
    {
        Vector2 start = ImGui.GetCursorScreenPos();
        float width = ImGui.GetContentRegionAvail().X;
        if (ImGui.Selectable($"###{folder.Name}", folder == _folder))
        {
            _folder = folder;
        }

        ImDrawListPtr lines = ImGui.GetWindowDrawList();
        if (folder != Root)
        {
            AssetKind kind = AssetKinds.First(kind => folder.Blocks.Contains(kind.Block));
            (char icon, uint color) = folder == Markers ? (Icons.Marker, 0xFF3CA2E0) : (kind.Icon, kind.Color);
            lines.AddText(start, color, Theme.IconOr(icon, ""));
        }

        // However many the search finds, so that it shows which kinds are worth a look.
        string count = _assets.Count(asset => folder.Blocks.Contains(asset.Kind.Block)
            && SearchText.Matches($"{asset.What} {asset.Kind.Name}", _placeFilter)).ToString();
        lines.AddText(start + Ui.Size(24, 0), ImGui.GetColorU32(ImGuiCol.Text), folder == Encounters ? "Characters" : folder.Name);
        lines.AddText(start + new Vector2(width - ImGui.CalcTextSize(count).X, 0), ImGui.GetColorU32(ImGuiCol.TextDisabled), count);
    }

    /// <summary>Says which squad characters go in, or offers to make one.</summary>
    private void DrawSquadChoice()
    {
        TagBlock<Encounter> encounters = ((ScenarioTag)_editor!.Document.Slot.Tag).Encounters;
        string encounter = _encounter < 0 ? "" : encounters[_encounter].Name.Length > 0 ? encounters[_encounter].Name : $"encounter {_encounter + 1}";
        ImGui.AlignTextToFramePadding();
        if (_squad >= 0)
        {
            ImGui.TextDisabled($"Characters go in {encounter}/{LevelEditor.DescribeSquad(encounters[_encounter].Squads[_squad], _squad)}.");
            return;
        }

        if (_folder != Encounters)
        {
            // Keep the line the same height, so that nothing moves when a kind is chosen.
            ImGui.TextUnformatted("");
            return;
        }

        ImGui.TextDisabled("Characters go in squads. Choose one in Squads, or make one:");
        ImGui.SameLine();
        if (ImGui.Button(_encounter < 0 ? "New encounter and squad" : $"New squad in {encounter}"))
        {
            if (_encounter < 0)
            {
                AddGroup(-1);
            }

            if (_encounter >= 0)
            {
                AddGroup(_encounter);
            }
        }
    }

    private void DrawTiles(List<Asset> assets)
    {
        Vector2 size = Ui.Size(104, 100);
        float gap = Ui.Size(6);
        int columns = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + gap) / (size.X + gap)));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(gap));
        for (int i = 0; i < assets.Count; i++)
        {
            if (i % columns > 0)
            {
                ImGui.SameLine();
            }

            DrawTile(assets[i], size);
        }

        ImGui.PopStyleVar();
    }

    private void DrawTile(Asset asset, Vector2 size)
    {
        bool isPossible = CanPlace(asset.What);
        Vector2 start = ImGui.GetCursorScreenPos();
        bool isPressed = ImGui.InvisibleButton(asset.What, size);
        if (ImGui.IsItemActivated())
        {
            _canCarry = isPossible;
        }

        if (_canCarry && _carried is null && ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
        {
            StartPlacing(null);
            _carried = asset.What;
        }
        else if (isPressed && _carried is null)
        {
            if (isPossible)
            {
                StartPlacing(asset.What == _placing ? null : asset.What);
            }
            else
            {
                // Its squad comes first. That kind has the button for making one.
                _folder = Encounters;
            }
        }

        // Only a tag has a path, and only tags are Lifeworker's.
        bool isTag = asset.What.Contains('/');
        if (isTag && ImGui.BeginPopupContextItem())
        {
            if (ImGui.MenuItem("Edit tag"))
            {
                OpenInLifeworker(asset.What);
            }

            ImGui.EndPopup();
        }

        if (!ImGui.IsItemVisible())
        {
            return;
        }

        bool isHovered = ImGui.IsItemHovered();
        ImDrawListPtr lines = ImGui.GetWindowDrawList();
        bool isChosen = asset.What == _placing || asset.What == _carried;
        lines.AddRectFilled(start, start + size, ImGui.GetColorU32(isChosen ? ImGuiCol.Header : isHovered ? ImGuiCol.ButtonHovered : ImGuiCol.FrameBg), Ui.Size(5));
        lines.AddRect(start, start + size, isChosen ? ImGui.GetColorU32(Theme.Accent) : ImGui.GetColorU32(ImGuiCol.Border), Ui.Size(5));
        uint faint = isPossible ? 0xFFFFFFFF : 0x60FFFFFF;
        Vector2 corner = start + Ui.Size(4, 4);
        var room = new Vector2(size.X - Ui.Size(8), Ui.Size(56));
        if (isTag && Pictures.Find(asset.What, (int)room.X, (int)room.Y) is ImTextureID picture)
        {
            lines.AddImageRounded(new ImTextureRef { TexID = picture }, corner, corner + room, Vector2.Zero, Vector2.One, faint, Ui.Size(3));
        }
        else
        {
            ImGui.PushFont(ImGui.GetFont(), 30);
            Center(Theme.IconOr(asset.Kind.Icon, asset.Kind.Name[..1].ToUpperInvariant()), 14, asset.Kind.Color);
            ImGui.PopFont();
        }

        Center(Shorten(asset.Name, size.X - Ui.Size(8)), 62, ImGui.GetColorU32(ImGuiCol.Text));
        ImGui.PushFont(ImGui.GetFont(), 12);
        Center(Shorten(asset.Note, size.X - Ui.Size(8)), 81, ImGui.GetColorU32(ImGuiCol.TextDisabled));
        ImGui.PopFont();
        if (isHovered && _carried is null)
        {
            string path = isTag ? $"{asset.What}\n" : "";
            ImGui.SetTooltip(path + (isPossible ? "Drag it into the level, or click it and then click where it goes."
                : asset.What == FiringPosition ? "Choose the encounter it is for first, in Squads or Contents."
                : "Choose the squad it is for first, in Squads or Contents."));
        }

        void Center(string text, float down, uint color) => lines.AddText(
            start + new Vector2((size.X - ImGui.CalcTextSize(text).X) / 2, Ui.Size(down)), color & faint, text);
    }

    /// <summary>Cuts a name short, with dots, if it is too wide.</summary>
    private static string Shorten(string text, float width)
    {
        if (ImGui.CalcTextSize(text).X <= width)
        {
            return text;
        }

        int length = text.Length - 1;
        while (length > 1 && ImGui.CalcTextSize($"{text[..length]}...").X > width)
        {
            length--;
        }

        return $"{text[..length]}...";
    }

    /// <summary>Firing positions belong to an encounter, and move positions and characters to one of its squads.</summary>
    private bool CanPlace(string what) => what == FiringPosition ? _encounter >= 0
        : (what != MovePosition && !what.EndsWith(ActorType, StringComparison.Ordinal)) || _squad >= 0;

    /// <summary>Everything that can be placed, kind by kind, then by name.</summary>
    private static List<Asset> FindAssets(List<string> paths)
    {
        ILookup<string, string> tags = paths.ToLookup(path => Path.GetExtension(path) switch
        {
            ActorType => LevelEditor.StartingLocationBlock,
            DecalType => LevelEditor.DecalBlock,
            FogType => LevelEditor.FogBlock,
            string type => LevelEditor.FindBlock(type.TrimStart('.')) ?? "",
        });
        List<Asset> assets = [];
        foreach (AssetKind kind in AssetKinds)
        {
            string? single = kind.Block switch
            {
                LevelEditor.StartBlock => PlayerStart,
                LevelEditor.VolumeBlock => TriggerVolume,
                LevelEditor.FlagBlock => CutsceneFlag,
                LevelEditor.JumpBlock => Jump,
                LevelEditor.FlightPointBlock => FlightPoint,
                LevelEditor.FiringPositionBlock => FiringPosition,
                LevelEditor.MovePositionBlock => MovePosition,
                _ => null,
            };
            assets.AddRange(single is not null ? [new Asset(single, single, kind.Name, kind)]
                : tags[kind.Block].GroupBy(path => Path.GetFileNameWithoutExtension(path)).OrderBy(same => same.Key, StringComparer.Ordinal)
                    .SelectMany(same => same.Select(path => new Asset(
                        path, same.Key, same.Count() > 1 ? Path.GetFileName(Path.GetDirectoryName(path)) ?? "" : kind.Name, kind))));
        }

        return assets;
    }

    /// <summary>Shows what is being dragged beside the mouse, and lets go of it when the button is. Call after every panel.</summary>
    private void DrawCarried()
    {
        if (_carried is null)
        {
            return;
        }

        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            _carried = null;
            return;
        }

        Asset asset = _assets.FirstOrDefault(asset => asset.What == _carried);
        if (asset.What is not null)
        {
            ImGui.SetTooltip(Theme.WithIcon(asset.Kind.Icon, asset.Name));
        }
    }

    /// <summary>Outlines where something would go if it were let go of or clicked here, or marks the spot if it has no size.</summary>
    private void DrawLanding(ImDrawListPtr lines, Matrix4x4 camera, string asset)
    {
        // Not the color of what is selected, which may be right beside it.
        const uint White = 0xE0FFFFFF;
        if (!Aim(camera, out Vector3 origin, out Vector3 direction, out RayHit? hit))
        {
            return;
        }

        if (asset == PlayerStart || AssetKinds.Any(kind => kind.Block == LevelEditor.FindBlock(Path.GetExtension(asset).TrimStart('.')))
            || asset.EndsWith(ActorType, StringComparison.Ordinal))
        {
            TagSlot? what = asset == PlayerStart ? _editor!.World.Level.Scenario.Player.Slot : _workspace.Library.Load(asset);
            Vector3 size = FindPlacedSize(what);
            DrawOutline(lines, camera, FindRest(origin, direction, hit, size), Quaternion.Identity, size, White);
        }
        else if (hit is RayHit ground)
        {
            Vector3 point = asset.EndsWith(DecalType, StringComparison.Ordinal) ? ground.Point : Snap(ground.Point, ground.Normal);
            if (asset == TriggerVolume)
            {
                Vector3 size = new TriggerVolume().Size;
                DrawOutline(lines, camera, point + new Vector3(0, size.Y / 2, 0), Quaternion.Identity, size, White);
            }

            DrawDot(lines, camera, point, ImGui.GetColorU32(Theme.Accent), 6);
        }
    }
}
