using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Tool's import-weapon, in a folder of its own for each test.</summary>
public sealed class WeaponImportTests : IDisposable
{
    private static readonly string CrateFile = Path.Combine(Repository.Root, "data", "objects", "crate", "crate.glb");
    private static readonly string ArmsClipsFile = Path.Combine(Repository.Root, "data", "objects", "weapons", "rifle", "first_person.glb");

    private readonly string _folder = Directory.CreateTempSubdirectory("ring-weapon-").FullName;

    public WeaponImportTests()
    {
        // The weapon new ones copy: a rifle with a magazine of 30, carried on the back.
        var workspace = new TagWorkspace(NewLibrary());
        TagDocument template = workspace.Create("template.weapon", out _)!;
        TagStructDefinition definition = template.Slot.Definition.Struct;
        TagStruct tag = template.Slot.Tag;
        tag = TagEdits.Set(definition, tag, "label", "rifle");
        tag = TagEdits.Set(definition, tag, "stow_marker", "back");
        tag = TagEdits.Set(definition, tag, "magazine", 30);
        template.Edit((Tag)tag);
        template.Save();
        Directory.CreateDirectory(Path.Combine(_folder, "gun"));
        File.Copy(CrateFile, Path.Combine(_folder, "gun", "gun.glb"));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string GunFile => Path.Combine(_folder, "gun", "gun.glb");

    private TagLibrary NewLibrary() => new(Path.Combine(_folder, "tags"), TagTypes.Engine);

    private ImportResult Import(string like = "template.weapon") =>
        Importer.ImportWeapon(NewLibrary(), GunFile, "gun/gun", "gun/gun.glb", like);

    private WeaponTag LoadWeapon() => (WeaponTag)NewLibrary().Load("gun/gun.weapon")!.Tag;

    [Fact]
    public void NewWeapon_CopiesTheOneItIsLike_AndFitsItsOwnModel()
    {
        ImportResult result = Import();

        Assert.Contains("gun/gun.model", result.Tags);
        Assert.Contains("gun/gun.weapon", result.Tags);
        Assert.Equal(result.Tags.Count, result.Tags.Distinct().Count());
        WeaponTag weapon = LoadWeapon();
        var model = (ModelTag)NewLibrary().Load("gun/gun.model")!.Tag;
        Assert.Equal("rifle", weapon.Label);
        Assert.Equal("back", weapon.StowMarker);
        Assert.Equal(30, weapon.Magazine);
        Assert.Equal("gun/gun.model", weapon.Model.Slot?.Path);
        Assert.True(weapon.FirstPersonModel.IsNone);
        Assert.Equal(model.Size, weapon.Size);
        Assert.DoesNotContain(NewLibrary().ValidateAll(), issue => issue.IsError);
    }

    [Fact]
    public void AModelWithNoGrip_IsHeldAtItsOrigin()
    {
        ImportResult result = Import();

        var model = (ModelTag)NewLibrary().Load("gun/gun.model")!.Tag;
        ModelMarker grip = model.Markers[model.FindMarker(ModelTag.GripMarker)];
        Assert.Equal(-1, grip.Node);
        Assert.Equal(Vector3.Zero, grip.Position);
        Assert.Equal(Vector3.Zero, grip.Rotation);
        Assert.Contains(result.Warnings, warning => warning.Contains("#grip", StringComparison.Ordinal));
    }

    [Fact]
    public void ImportingAgain_KeepsWhatWasChangedByHand()
    {
        Import();
        var workspace = new TagWorkspace(NewLibrary());
        TagDocument weapon = workspace.Open("gun/gun.weapon", out _)!;
        TagStructDefinition definition = weapon.Slot.Definition.Struct;
        TagStruct tag = TagEdits.Set(definition, weapon.Slot.Tag, "magazine", 99);
        weapon.Edit((Tag)TagEdits.Set(definition, tag, "size", new Vector3(1, 1, 1)));
        weapon.Save();

        Import();

        Assert.Equal(99, LoadWeapon().Magazine);
        Assert.Equal(new Vector3(1, 1, 1), LoadWeapon().Size);
        var model = (ModelTag)NewLibrary().Load("gun/gun.model")!.Tag;
        Assert.Single(model.Markers, marker => marker.Name == ModelTag.GripMarker);
    }

    [Fact]
    public void ArmsClipsBesideTheModel_AreImported_AndUsed()
    {
        File.Copy(ArmsClipsFile, Path.Combine(_folder, "gun", "first_person.glb"));

        ImportResult result = Import();

        Assert.Contains("gun/first_person.animation_graph", result.Tags);
        WeaponTag weapon = LoadWeapon();
        Assert.Equal("gun/first_person.animation_graph", weapon.FirstPersonAnimations.Slot?.Path);
        Assert.True(weapon.FirstPersonAnimations.Tag!.FindFirstPerson(FirstPersonAction.Idle) >= 0);
    }

    [Fact]
    public void AWeaponToCopyThatIsNotThere_WritesNothing()
    {
        Assert.Throws<ImportException>(() => Import(like: "missing.weapon"));

        Assert.False(NewLibrary().Exists("gun/gun.model"));
        Assert.False(NewLibrary().Exists("gun/gun.weapon"));
    }
}
