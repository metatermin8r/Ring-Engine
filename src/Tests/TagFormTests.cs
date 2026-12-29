using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;
using Hexa.NET.ImGui;

namespace Tests;

/// <summary>Lifeworker's form: its groups, finding fields in it, and drawing it for every type of tag.</summary>
[Collection("ImGui")]
public sealed class TagFormTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ring-form-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static TagStructDefinition Weapon => TagTypes.Engine.Find("weapon")!.Struct;

    private static TagField Field(TagStructDefinition definition, string name) => definition.Fields.First(field => field.Name == name);

    private static List<string> Find(FieldFilter filter, TagStruct tag) =>
        [.. Weapon.Fields.Where(field => filter.Shows(Weapon, tag, field)).Select(field => field.Name)];

    // ---- Groups ----

    [Fact]
    public void ATypeWithManyFields_IsInGroups()
    {
        foreach (TagDefinition type in TagTypes.Engine.All)
        {
            // Imported fields are only there to be read, so they do not make a form long.
            if (type.Struct.Fields.Count(field => !field.IsImported) > 12)
            {
                Assert.True(type.Struct.Groups.Length > 1, $"{type.Name} has many fields and no groups.");
            }
        }
    }

    [Fact]
    public void TheGroups_HaveEveryFieldOnce()
    {
        foreach (TagDefinition type in TagTypes.Engine.All)
        {
            var shown = type.Struct.Groups.SelectMany(group =>
                type.Struct.Fields.Where(field => new FieldFilter(group).Shows(type.Struct, type.Struct.Defaults, field))).ToList();
            Assert.Equal(type.Struct.Fields.Length, shown.Count);
            Assert.Equal(type.Struct.Fields.ToHashSet(), shown.ToHashSet());
        }
    }

    [Fact]
    public void AFieldLeftOutOfTheGroups_IsRefused()
    {
        var problem = Assert.Throws<ArgumentException>(() => new TagTypes(typeof(HalfGroupedTag)));
        Assert.Contains("loose", problem.Message);
    }

    [Tag("half_grouped", 1)]
    private sealed class HalfGroupedTag : Tag
    {
        [TagField("In a group.", Group = "Some")]
        public float Kept { get; private set; }

        [TagField("In none.")]
        public float Loose { get; private set; }
    }

    // ---- Finding fields ----

    [Fact]
    public void ASearch_FindsFieldsInEveryGroup_ByNameGroupOrHelp()
    {
        List<string> found = Find(new FieldFilter("Looks", "heat"), Weapon.Defaults);
        Assert.Contains("heat_loss_per_second", found);
        Assert.Contains("detonation_effect", found);
        Assert.DoesNotContain("model", found);
        Assert.Equal(["shots_per_second", "final_shots_per_second"], Find(new FieldFilter("Looks", "SECOND shots per"), Weapon.Defaults).Where(name => name.Contains("shots_per")));
    }

    [Fact]
    public void ASearchOfSpaces_FindsNothingSpecial_SoTheGroupIsShown()
    {
        Assert.Equal(["magazine", "spare_ammo", "reload_time"], Find(new FieldFilter("Ammunition", "  "), Weapon.Defaults));
    }

    [Fact]
    public void Changed_ShowsOnlyWhatIsNotAtItsDefault()
    {
        Assert.Empty(Find(new FieldFilter("Looks", OnlyChanged: true), Weapon.Defaults));
        TagStruct changed = Weapon.With(Weapon.Defaults, Field(Weapon, "magazine"), 99);
        changed = Weapon.With(changed, Field(Weapon, "label"), "rifle");
        Assert.Equal(["label", "magazine"], Find(new FieldFilter("Looks", OnlyChanged: true), changed));
        Assert.Equal(["magazine"], Find(new FieldFilter("Looks", "ammunition", OnlyChanged: true), changed));
    }

    [Fact]
    public void AList_IsChangedOnceSomethingIsInIt_AndIsFoundByWhatItIsMadeOf()
    {
        TagStructDefinition scenario = TagTypes.Engine.Find("scenario")!.Struct;
        TagField crates = Field(scenario, "crates");
        Assert.False(FieldFilter.IsChanged(scenario, scenario.Defaults, crates));
        TagStruct level = scenario.With(scenario.Defaults, crates, TagEdits.Insert(crates, crates.EmptyBlock!, 0));
        Assert.True(FieldFilter.IsChanged(scenario, level, crates));
        Assert.True(new FieldFilter("Level", "rotation").Shows(scenario, level, crates));
    }

    [Fact]
    public void WhatAnImportFillsIn_DoesNotCountAsChanged()
    {
        TagStructDefinition model = TagTypes.Engine.Find("model")!.Struct;
        TagStruct imported = model.With(model.Defaults, Field(model, "source"), "crate.glb");
        Assert.False(FieldFilter.IsChanged(model, imported, Field(model, "source")));
    }

    // ---- Tag names ----

    [Fact]
    public void SearchingForATag_PutsNamesThatStartWithIt_AndShorterOnes_First()
    {
        string[] paths =
        [
            "effects/rifle_fire.effect", "objects/weapons/rifle/melee.damage_effect", "objects/weapons/rifle/rifle.weapon",
            "objects/weapons/rifle/rifle_bullet.projectile", "sound/ball.sound",
        ];
        Assert.Equal(
            ["objects/weapons/rifle/rifle.weapon", "effects/rifle_fire.effect", "objects/weapons/rifle/rifle_bullet.projectile", "objects/weapons/rifle/melee.damage_effect"],
            TagLabel.Search(paths, "rifle"));
        Assert.Equal(["objects/weapons/rifle/rifle_bullet.projectile"], TagLabel.Search(paths, "rifle bul"));
    }

    [Theory]
    [InlineData("objects/weapons/rifle/rifle.weapon", "rifle", "objects/weapons/rifle", "weapon")]
    [InlineData("top.scenery", "top", "", "scenery")]
    public void APath_IsSplitIntoNameFolderAndType(string path, string name, string folder, string type)
    {
        Assert.Equal((name, folder, type), (TagLabel.FindName(path), TagLabel.FindFolder(path), TagLabel.FindType(path)));
    }

    // ---- Drawing ----

    [Fact]
    public void EveryTypeOfTag_CanBeDrawn_InEveryGroupAndWhileFinding_WithoutBeingChanged()
    {
        var workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
        ImGuiContextPtr context = StartImGui();
        try
        {
            var grid = new TagPropertyGrid(workspace);
            foreach (TagDefinition type in TagTypes.Engine.All)
            {
                TagDocument document = workspace.Create($"test/one.{type.Name}", out _)!;
                document.Edit((Tag)Fill(type.Struct));
                Tag before = document.Slot.Tag;
                foreach (FieldFilter filter in type.Struct.Groups.Select(group => new FieldFilter(group))
                    .Append(new FieldFilter("", "e")).Append(new FieldFilter("", OnlyChanged: true)))
                {
                    DrawFrame(() => Assert.Null(grid.DrawForm(document, filter)));
                    Assert.Same(before, document.Slot.Tag);
                }
            }
        }
        finally
        {
            ImGui.DestroyContext(context);
        }
    }

    [Fact]
    public void AFieldToScrollTo_IsForgottenOnceItHasBeenDrawn_AndNotBefore()
    {
        var workspace = new TagWorkspace(new TagLibrary(_folder, TagTypes.Engine));
        ImGuiContextPtr context = StartImGui();
        try
        {
            var grid = new TagPropertyGrid(workspace) { ScrollTo = "magazine" };
            TagDocument document = workspace.Create("test/one.weapon", out _)!;
            DrawFrame(() => grid.DrawForm(document, new FieldFilter("Looks")));
            Assert.Equal("magazine", grid.ScrollTo);
            DrawFrame(() => grid.DrawForm(document, new FieldFilter("Ammunition")));
            Assert.Null(grid.ScrollTo);
        }
        finally
        {
            ImGui.DestroyContext(context);
        }
    }

    /// <summary>One with an element in each of its lists, and in each of the lists in those.</summary>
    private static TagStruct Fill(TagStructDefinition definition)
    {
        TagStruct filled = definition.Create();
        foreach (TagField field in definition.Fields.Where(field => field.Kind == TagFieldKind.Block))
        {
            filled = definition.With(filled, field, TagEdits.Insert(field, field.EmptyBlock!, 0, Fill(field.Element!)));
        }

        return filled;
    }

    private static ImGuiContextPtr StartImGui()
    {
        ImGuiContextPtr context = ImGui.CreateContext();
        ImGuiIOPtr io = ImGui.GetIO();
        io.DisplaySize = new Vector2(1000, 800);
        io.DeltaTime = 0.1f;
        io.BackendFlags |= ImGuiBackendFlags.RendererHasTextures;
        unsafe
        {
            io.IniFilename = null;
        }

        return context;
    }

    private static void DrawFrame(Action draw)
    {
        ImGui.NewFrame();
        ImGui.SetNextWindowSize(new Vector2(900, 700));
        ImGui.Begin("form");
        draw();
        ImGui.End();
        ImGui.Render();
    }
}
